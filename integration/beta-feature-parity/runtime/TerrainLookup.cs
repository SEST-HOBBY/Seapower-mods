using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading;
using SeaPower;

namespace Sest.RuntimeFixes;

// Stuttering (owner, 25 Dec 2026). SeaPower.FileLayerSnapshot.GetTerrainFile
// asks the disk for "terrain/data/<name>" in every ticked mod's folder before
// it reaches the game's own, which is where the files are: with MNO's list,
// more than 200 failed file checks for each answer. The game asks once per
// mod list for lowres.raw and up to five times for each terrain tile it
// streams; R.A.T.S. Topographic Map 1.8 asks for lowres.raw on every frame
// (LowresGrid.Poll).
//
// The search below gives the same answer: the same layers in the same order,
// with the same mount and [ReplacedFolders] rules. It only leaves out the file
// check in a folder that had no terrain/data folder when this list of layers
// was first searched. The game makes a new FileLayerSnapshot whenever the mod
// list changes, so the note of which folders have one is kept per snapshot, as
// the game's own SeaPower.LiveMap.LowresHeights does. Layers that can change
// while the game runs (the game's own folder, the user folder, a local mod
// that the terrain editor can write to, a mounted folder) are always checked.
//
// Terrain tiles are asked for from worker threads: the note is immutable and
// swapped whole.
internal static class TerrainLookup
{
	internal const string HarmonyId = "io.github.sest-hobby.terrain-lookup";

	private const string Folder = "terrain/data";

	private sealed class Note
	{
		internal FileLayerSnapshot Snapshot;

		// The layers that can matter, in the snapshot's order.
		internal FileLayer[] Layers;

		// Whether that layer's files are checked, or only its replaced folders.
		internal bool[] Check;
	}

	private static volatile Note note;

	private static int failed;

	internal static MethodInfo Target(Assembly game)
	{
		return Api.Method(Api.Type(game, "SeaPower.FileLayerSnapshot"), "GetTerrainFile", typeof(string), typeof(string));
	}

	internal static void Start(Assembly game, bool enabled)
	{
		if (!enabled)
		{
			Api.Log("terrain lookup off (TerrainLookup=0): the game checks every mod folder for each terrain file");
			return;
		}
		try
		{
			Api.Hooks(Target(game), typeof(TerrainLookup), nameof(Before), null, HarmonyId);
			Api.Log("terrain lookup installed: mod folders without terrain files are no longer checked for each one");
		}
		catch (Exception error)
		{
			Api.LogFailure("terrain lookup not installed; the game checks every mod folder", error);
		}
	}

	public static bool Before(FileLayerSnapshot __instance, string name, ref string __result)
	{
		if (failed != 0)
		{
			return true;
		}
		try
		{
			__result = Find(__instance, name);
			return false;
		}
		catch (Exception error)
		{
			if (Interlocked.Exchange(ref failed, 1) == 0)
			{
				Api.LogFailure("terrain lookup stopped; the game checks every mod folder", error);
			}
			return true;
		}
	}

	internal static string Find(FileLayerSnapshot snapshot, string name)
	{
		Note current = note;
		if (current == null || !ReferenceEquals(current.Snapshot, snapshot))
		{
			current = Read(snapshot);
			note = current;
		}
		string path = Folder + "/" + name;
		for (int i = 0; i < current.Layers.Length; i++)
		{
			FileLayer layer = current.Layers[i];
			if (current.Check[i] && layer.TryMap(path, out string relative))
			{
				string full = new LayerPath(layer, relative).FullPath;
				if (Utils.FileExists(full))
				{
					return full;
				}
			}
			if (layer.Replaces(path))
			{
				break;
			}
		}
		return null;
	}

	private static Note Read(FileLayerSnapshot snapshot)
	{
		var layers = new List<FileLayer>();
		var check = new List<bool>();
		int searched = 0;
		foreach (FileLayer layer in snapshot.Layers)
		{
			if ((layer.Kind & LayerKind.Managed) == 0)
			{
				continue;
			}
			searched++;
			bool has = layer.Kind != LayerKind.Mod || layer.IsWritable || layer.MountPoint.Length != 0
				|| Utils.DirectoryExists(Path.Combine(layer.Root, "terrain", "data"));
			if (has || layer.ReplacedFolders.Count != 0)
			{
				layers.Add(layer);
				check.Add(has);
			}
		}
		int kept = check.FindAll(c => c).Count;
		Api.Log("terrain lookup: " + kept + " of " + searched + " folders are checked for terrain files");
		return new Note { Snapshot = snapshot, Layers = layers.ToArray(), Check = check.ToArray() };
	}
}
