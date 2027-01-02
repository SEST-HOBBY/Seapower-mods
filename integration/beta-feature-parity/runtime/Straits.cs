using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using SeaPower;
using Unity.Collections;

namespace Sest.RuntimeFixes;

// The Bosporus and the Dardanelles (owner, 26 Dec 2026: "map doesn't
// accurately show Dardanelles Straits as well as Istanbul's proper passage"),
// and the canals and other passages the game's terrain lacks (owner, 27 Dec
// 2026: "a lot of the other major shipping canals are not there or able to be
// traversed"): Panama with Gatun Lake, Kiel, Corinth, and a few points in the
// Little Belt, the Kanmon Strait, the Goulet de Brest and at Suez.
//
// The game's terrain heights are 1/120 degree apart, and at the narrows of
// these they are land. The points that the real shoreline puts in the water
// (integration/straits) are lowered as the game unpacks a terrain tile that
// has any, before anything reads it, so the game's maps, R.A.T.S. Topographic
// Map, the battle's terrain and its depth and line-of-sight checks all see the
// same open strait.
//
// That is not enough for a ship in a battle (owner, 27 Dec 2026: "are we sure
// that they are wide enough for ships to get through"). The game lays a battle's
// ground anew from those heights, 930 m from point to point, turned and
// smoothed, which closes a canal one point wide. Its own terrain edits come on
// top of that, by latitude and longitude; its cut at Suez is one, a single point
// wide, and closes as well. So the canals and the narrow straits are also added
// to the game's edits as it reads them, a kilometre wide (CanalChannels), and the
// narrows of the Bosporus at their real 700 m (StraitChannels).
// integration/straits/check_battle.py measures what that leaves for ships.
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
	private static Dictionary<string, Point[]> tiles = Build(true, true);

	private static readonly HashSet<string> told = new HashSet<string>();

	private static int failed;

	private static int[] channels = StraitsData.StraitChannels.Concat(StraitsData.CanalChannels).ToArray();

	internal static IEnumerable<string> Tiles => tiles.Keys;

	// straits: the Bosporus and the Dardanelles; canals: all the rest.
	internal static void Start(Assembly game, bool straits, bool canals)
	{
		if (!straits) Api.Log("Turkish Straits: switched off (TurkishStraits=0); the game's own terrain heights");
		if (!canals) Api.Log("Shipping canals: switched off (ShippingCanals=0); the game's own terrain heights");
		if (!straits && !canals) return;
		tiles = Build(straits, canals);
		const string Without = "Straits and canals unavailable; the game's own terrain heights";
		Type loader, layers;
		try
		{
			loader = Api.Type(game, "SeaPower.TerrainLoader");
			layers = Api.Type(game, "SeaPower.FileLayerSnapshot");
		}
		catch (Exception error)
		{
			Api.LogFailure(Without, error);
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
			Api.LogFailure(Without, error);
			return;
		}
		try
		{
			Api.Postfix(Map(loader, layers), typeof(Straits), nameof(MapTile), HarmonyId);
			Api.Log("Straits and canals installed: open on the map and in battle in " + tiles.Count + " terrain tiles");
		}
		catch (Exception error)
		{
			Api.LogFailure("Straits and canals: open in battle only, the maps show the game's own heights", error);
		}
		channels = (straits ? StraitsData.StraitChannels : new int[0]).Concat(canals ? StraitsData.CanalChannels : new int[0]).ToArray();
		try
		{
			Api.Postfix(Edits(game, layers), typeof(Straits), nameof(BattleGround), HarmonyId);
			// The game reads its edits as the main menu starts; read again if that has been.
			FieldInfo read = typeof(TerrainEdits).GetField("_global", BindingFlags.Static | BindingFlags.NonPublic);
			if (read != null && read.GetValue(null) != null) TerrainEdits.MountGlobal();
		}
		catch (Exception error)
		{
			Api.LogFailure("Shipping canals: open on the maps, too narrow for ships in a battle", error);
		}
	}

	internal static MethodInfo Edits(Assembly game, Type layers)
	{
		return Api.Method(Api.Type(game, "SeaPower.TerrainEdits"), "LoadGlobal", Api.Type(game, "SeaPower.TerrainEditLayer"), layers);
	}

	private static void BattleGround(ref TerrainEditLayer __result)
	{
		try
		{
			__result = Widened(__result, channels);
			Api.Log("Shipping canals: " + channels.Length / 3 + " points of battle ground set");
		}
		catch (Exception error)
		{
			Api.LogFailure("Shipping canals: too narrow for ships in a battle", error);
		}
	}

	// EditGrid<T>.Builder.Set by a delegate. MNO Loader 1.2.8 looks up every game member a library names
	// before it lets a plugin beside it start, cannot follow this one, and would keep MNO Ground War out.
	private static Action<long, TerrainEdit<T>> Setter<T>(object builder) =>
		(Action<long, TerrainEdit<T>>)Delegate.CreateDelegate(typeof(Action<long, TerrainEdit<T>>), builder, "Set");

	// The edits there are, with water where a canal lies; deeper ones stay.
	internal static TerrainEditLayer Widened(TerrainEditLayer own, int[] channels)
	{
		var made = new TerrainEditLayer.Builder();
		Action<long, TerrainEdit<EditHeight>> heights = Setter<EditHeight>(made.Heights);
		Action<long, TerrainEdit<byte>> splat = Setter<byte>(made.Splat);
		Action<long, TerrainEdit<bool>> green = Setter<bool>(made.VegetationMask);
		foreach (KeyValuePair<long, TerrainEdit<EditHeight>> edit in own.Heights.Edits) heights(edit.Key, edit.Value);
		foreach (KeyValuePair<long, TerrainEdit<byte>> edit in own.Splat.Edits) splat(edit.Key, edit.Value);
		foreach (KeyValuePair<long, TerrainEdit<bool>> edit in own.VegetationMask.Edits) green(edit.Key, edit.Value);
		EquirectGrid grid = TerrainEditLayer.HeightLattice;
		for (int i = 0; i < channels.Length; i += 3)
		{
			long node = grid.Node(channels[i], channels[i + 1]);
			if (own.Heights.TryGet(node, out TerrainEdit<EditHeight> there) && there.Value.Metres <= channels[i + 2]) continue;
			grid.NodeGeo(node, out double latitude, out double longitude);
			heights(node, new TerrainEdit<EditHeight>(latitude, longitude, EditHeight.FromMetres(channels[i + 2])));
		}
		return made.Build();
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
			bool first;
			lock (told) first = told.Add(key);
			if (first) Api.Log("Straits and canals: " + changed + " terrain points set in tile " + key);
		}
		catch (Exception error)
		{
			if (Interlocked.Exchange(ref failed, 1) == 0) Api.LogFailure("Straits and canals stopped; the game's own terrain heights", error);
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

	private static Dictionary<string, Point[]> Build(bool straits, bool canals)
	{
		var made = new Dictionary<string, List<Point>>();
		foreach (int[] water in new[] { straits ? StraitsData.Water : new int[0], canals ? StraitsData.CanalWater : new int[0] })
			for (int i = 0; i < water.Length; i += 3) Add(made, water[i], water[i + 1], (short)water[i + 2], true);
		for (int i = 0; straits && i < StraitsData.Bank.Length; i += 2) Add(made, StraitsData.Bank[i], StraitsData.Bank[i + 1], BankMetres, false);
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
