using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using SeaPower;
using Unity.Collections;

namespace Sest.RuntimeFixes;

// The Bosporus and the Dardanelles (owner, 26 Dec 2026: "map doesn't
// accurately show Dardanelles Straits as well as Istanbul's proper passage").
//
// The game's terrain heights are 1/120 degree apart, and at the narrows of
// both straits they are land. The points that the real shoreline puts in the
// water (integration/straits) are lowered as the game unpacks that one terrain
// tile, before anything reads it, so the game's maps, R.A.T.S. Topographic
// Map, the battle's terrain and its depth and line-of-sight checks all see the
// same open strait. The game's own terrain edit files are not used: they reach
// the map and the ground's picture, not the depth checks or Topographic Map.
//
// A point that is already deeper keeps its depth, and a bank point that is
// already land keeps its height. No file of the game is changed; every other
// tile is left alone. A fault leaves the game's own heights.
//
// Dynamic Campaign Mod reads the coarser lowres.raw for its campaign routes;
// there the passages are "straits" in campaign.json.
internal static class Straits
{
	internal const string HarmonyId = "io.github.sest-hobby.straits";

	internal const int TileSize = 2400;

	private const short BankMetres = 3;

	private struct Point
	{
		internal int Index;
		internal short Metres;
		internal bool Water;
	}

	// By terrain tile ("y3x11"), read by worker threads and never changed.
	private static readonly Dictionary<string, Point[]> tiles = Build();

	private static int failed, told;

	internal static IEnumerable<string> Tiles => tiles.Keys;

	internal static void Start(Assembly game, bool enabled)
	{
		if (!enabled)
		{
			Api.Log("Turkish Straits: switched off (TurkishStraits=0); the game's own terrain heights");
			return;
		}
		Type loader, layers;
		try
		{
			loader = Api.Type(game, "SeaPower.TerrainLoader");
			layers = Api.Type(game, "SeaPower.FileLayerSnapshot");
		}
		catch (Exception error)
		{
			Api.LogFailure("Turkish Straits unavailable; the game's own terrain heights", error);
			return;
		}
		// The heights in a battle. First: a map with a passage that a battle
		// does not have would mislead, so without this one there is neither.
		try
		{
			Api.Postfix(Battle(loader, layers), typeof(Straits), nameof(BattleTile), HarmonyId);
		}
		catch (Exception error)
		{
			Api.LogFailure("Turkish Straits unavailable; the game's own terrain heights", error);
			return;
		}
		try
		{
			Api.Postfix(Map(loader, layers), typeof(Straits), nameof(MapTile), HarmonyId);
			Api.Log("Turkish Straits installed: the Bosporus and the Dardanelles are open on the map and in battle");
		}
		catch (Exception error)
		{
			Api.LogFailure("Turkish Straits: open in battle only, the maps show the game's own heights", error);
		}
	}

	internal static MethodInfo Battle(Type loader, Type layers)
	{
		Type chunk = Api.Type(loader.Assembly, "SeaPower.UncompressedDEMChunk");
		return Api.Method(loader, "LoadDEMCompressed", chunk, typeof(string), typeof(int), layers, chunk);
	}

	internal static MethodInfo Map(Type loader, Type layers)
	{
		Type bytes = typeof(NativeArray<byte>).MakeByRefType();
		return Api.Method(loader, "ReadDEMHeights", typeof(bool), typeof(string), layers, bytes, bytes);
	}

	private static void BattleTile(string key, UncompressedDEMChunk __result)
	{
		if (__result != null) Open(key, __result._data);
	}

	private static void MapTile(string key, bool __result, ref NativeArray<byte> heights)
	{
		if (__result) Open(key, heights);
	}

	private static void Open(string key, NativeArray<byte> heights)
	{
		if (failed != 0 || key == null || !tiles.ContainsKey(key)) return;
		try
		{
			if (!heights.IsCreated || heights.Length < TileSize * TileSize * 2) return;
			int changed = Apply(key, i => heights[i], (i, value) => heights[i] = value);
			if (Interlocked.Exchange(ref told, 1) == 0) Api.Log("Turkish Straits: " + changed + " terrain points set in tile " + key);
		}
		catch (Exception error)
		{
			if (Interlocked.Exchange(ref failed, 1) == 0) Api.LogFailure("Turkish Straits stopped; the game's own terrain heights", error);
		}
	}

	// Heights are 16-bit metres, low byte first, row by row from the north-west.
	internal static int Apply(string key, Func<int, byte> read, Action<int, byte> write)
	{
		if (!tiles.TryGetValue(key, out Point[] points)) return 0;
		int changed = 0;
		foreach (Point point in points)
		{
			short now = (short)(read(point.Index) | (read(point.Index + 1) << 8));
			if (point.Water ? now <= point.Metres : now >= 0) continue;
			write(point.Index, (byte)point.Metres);
			write(point.Index + 1, (byte)(point.Metres >> 8));
			changed++;
		}
		return changed;
	}

	private static Dictionary<string, Point[]> Build()
	{
		var made = new Dictionary<string, List<Point>>();
		for (int i = 0; i < StraitsData.Water.Length; i += 3) Add(made, StraitsData.Water[i], StraitsData.Water[i + 1], (short)StraitsData.Water[i + 2], true);
		for (int i = 0; i < StraitsData.Bank.Length; i += 2) Add(made, StraitsData.Bank[i], StraitsData.Bank[i + 1], BankMetres, false);
		var result = new Dictionary<string, Point[]>();
		foreach (KeyValuePair<string, List<Point>> tile in made) result[tile.Key] = tile.Value.ToArray();
		return result;
	}

	private static void Add(Dictionary<string, List<Point>> made, int column, int row, short metres, bool water)
	{
		// Utils.getDEMFileName: tiles count from 1, the column with two digits.
		string key = "y" + (row / TileSize + 1) + "x" + (column / TileSize + 1).ToString("00");
		if (!made.TryGetValue(key, out List<Point> points)) made[key] = points = new List<Point>();
		points.Add(new Point { Index = 2 * (row % TileSize * TileSize + column % TileSize), Metres = metres, Water = water });
	}
}
