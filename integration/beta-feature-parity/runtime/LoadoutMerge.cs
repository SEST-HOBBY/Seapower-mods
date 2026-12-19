using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace Sest.RuntimeFixes;

// 1.12, default on (owner card, 19 Dec 2026: "Merge every mod's loadouts").
// LoadoutMergeRules.cs has the why and the rules. Here: a postfix on
// SeaPower.IniHandler.open, the one door every ini read goes through (the
// preloader, the unit loaders, the encyclopedia), which for an aircraft file
// read with modifiers appends to [WeaponSystems] AvailableLoadouts every load
// that another list on the same aircraft offers and the aircraft has sections
// for. The lists come from the files themselves: the #!extend and #!prepend
// files the game's own IniHandler.GetModifierFilePaths names for that file,
// and the winning file itself (an #!alias file's own list, never its
// target's: LoadoutMergeRules.ListsFor). The game's merged
// data is changed in place, the same dictionary the game caches, so every
// later read sees the merged list; each file is worked out once per modifier
// registry (the game rebuilds that registry when the Mod Manager list
// changes, and the result is dropped with it). Aircraft already read before
// this plugin started are swept once at start: the postfix goes in first, so
// every read after that is merged, and the sweep works the files the game
// cached before on several threads (as the game's IniPreloader reads them)
// and is finished before Start returns, so before the Mod Manager, the
// encyclopedia, a scenario load or the DCM/GCO start can show or use a list
// (1.13: it took ~3.3 s on one thread on the 19 Dec PC run). Binds on its own and fails
// closed with one log line; LoadoutMerge=0 in [Runtime] keeps the game's
// first-list-wins rule.
internal static class LoadoutMerge
{
	internal const string HarmonyId = "io.github.sest-hobby.loadout-merge";

	private static MethodInfo getData;

	private static MethodInfo getFilePath;

	private static MethodInfo modifierFilePaths;

	private static FieldInfo handlerCache;

	// Full path (lowercase) -> merged list, or "" when the file needs no change.
	private static readonly ConcurrentDictionary<string, string> Results = new ConcurrentDictionary<string, string>();

	private static int merged;

	internal static MethodInfo Target(Assembly game)
	{
		Type ini = Api.Type(game, "SeaPower.IniHandler");
		MethodInfo open = ini.GetMethod("open", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new Type[6]
		{
			typeof(string),
			typeof(bool),
			typeof(bool),
			typeof(bool),
			typeof(bool),
			typeof(bool)
		}, null);
		if (open == null || open.ReturnType != typeof(void) || open.GetParameters()[5].Name != "applyModifiers")
		{
			throw new MissingMethodException("SeaPower.IniHandler.open(string, bool, bool, bool, bool, bool applyModifiers)");
		}
		return open;
	}

	internal static void Bind(Assembly game)
	{
		Type ini = Api.Type(game, "SeaPower.IniHandler");
		getData = Api.Method(ini, "get_Data", typeof(Dictionary<string, Dictionary<string, string>>));
		getFilePath = Api.Method(ini, "getFilePath", typeof(string));
		Type list = typeof(IReadOnlyList<string>).MakeByRefType();
		modifierFilePaths = Api.Method(ini, "GetModifierFilePaths", typeof(void), typeof(string), list, list);
		if (!modifierFilePaths.IsStatic)
		{
			throw new MissingMethodException("SeaPower.IniHandler", "static GetModifierFilePaths");
		}
		handlerCache = ini.GetField("_cacheWithoutExtension", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
	}

	internal static void Start(Assembly game, bool enabled)
	{
		if (!enabled)
		{
			Api.Log("loadout merge off (LoadoutMerge=0): an aircraft offers only the highest mod's loadout list, as the game does");
			return;
		}
		try
		{
			Bind(game);
			MethodInfo target = Target(game);
			MethodInfo reset = Api.Method(Api.Type(game, "SeaPower.IniHandler"), "invalidateModifierRegistry", typeof(void));
			Api.Postfix(target, typeof(LoadoutMerge), "Opened", HarmonyId);
			Api.Postfix(reset, typeof(LoadoutMerge), "Reset", HarmonyId);
			int swept = Sweep();
			Api.Log("loadout merge installed: an aircraft offers every load any ticked mod lists for it (only loads it has sections for)"
				+ ((swept > 0) ? ("; " + swept + " aircraft already read merged now") : string.Empty));
		}
		catch (Exception error)
		{
			Api.LogFailure("loadout merge not installed; an aircraft offers only the highest mod's loadout list", error);
		}
	}

	private static void Reset()
	{
		Results.Clear();
	}

	// ____filePath is the handler's own _filePath field (Harmony injects it):
	// every ini the game opens passes here, and anything outside aircraft/
	// leaves at this test without a reflection call.
	private static void Opened(object __instance, bool applyModifiers, string ____filePath)
	{
		if (!applyModifiers || __instance == null || !LoadoutMergeRules.IsAircraftFile(____filePath))
		{
			return;
		}
		try
		{
			string note = Work(__instance);
			if (note != null)
			{
				Api.Log(note);
			}
		}
		catch (Exception error)
		{
			// One aircraft's files are not worth a session: the game's list stays.
			Api.LogFailure("loadout merge skipped a file", error);
		}
	}

	// Aircraft the game had read before the postfix existed. Each file is
	// worked once on the sweep's threads (Work on another handler's dictionary
	// each time; the game reads these files on several threads itself); a
	// second handler for a file already worked then gets the known result
	// written back here, in order. The log lines come out in the cache's order
	// after the threads are done. Returns only when every file is done.
	private static int Sweep()
	{
		if (!(handlerCache?.GetValue(null) is IDictionary handlers))
		{
			return 0;
		}
		int before = merged;
		List<object> all = handlers.Values.Cast<object>().ToList();
		var aircraft = new List<object>();
		var keys = new List<string>();
		foreach (object handler in all)
		{
			try
			{
				string path = getFilePath.Invoke(handler, null) as string;
				if (LoadoutMergeRules.IsAircraftFile(path))
				{
					aircraft.Add(handler);
					keys.Add(Key(path));
				}
			}
			catch (Exception error)
			{
				Api.LogFailure("loadout merge skipped a file", error);
			}
		}
		List<int> firsts = LoadoutMergeRules.FirstOfEach(keys);
		var first = firsts.Select(i => aircraft[i]).ToList();
		string[] notes = LoadoutMergeRules.RunInOrder(first, Work, LoadoutMergeRules.Workers(Environment.ProcessorCount), out Exception[] errors);
		for (int i = 0; i < first.Count; i++)
		{
			if (errors[i] != null)
			{
				Api.LogFailure("loadout merge skipped a file", errors[i]);
			}
			else if (notes[i] != null)
			{
				Api.Log(notes[i]);
			}
		}
		var done = new HashSet<int>(firsts);
		for (int i = 0; i < aircraft.Count; i++)
		{
			if (done.Contains(i))
			{
				continue;
			}
			try
			{
				string note = Work(aircraft[i]);
				if (note != null)
				{
					Api.Log(note);
				}
			}
			catch (Exception error)
			{
				Api.LogFailure("loadout merge skipped a file", error);
			}
		}
		return merged - before;
	}

	private static string Key(string path)
	{
		return Path.GetFullPath(path).Replace('\\', '/').ToLowerInvariant();
	}

	// The merge for one handler. Returns the log line (null when there is
	// nothing to say) so the sweep's threads can hand theirs back in order.
	private static string Work(object handler)
	{
		string path = getFilePath.Invoke(handler, null) as string;
		if (!LoadoutMergeRules.IsAircraftFile(path))
		{
			return null;
		}
		if (!(getData.Invoke(handler, null) is Dictionary<string, Dictionary<string, string>> data))
		{
			return null;
		}
		string key = Key(path);
		if (Results.TryGetValue(key, out string known))
		{
			// Same file read again (cache hit or a reload): write the known
			// result back; Apply is a no-op when it is already there.
			if (known.Length > 0)
			{
				LoadoutMergeRules.Apply(data, new string[1] { known }, out _, out _);
			}
			return null;
		}
		string result = LoadoutMergeRules.Apply(data, Lists(handler, path), out List<string> added, out int refused);
		// First result for a file stands: a read that re-entered here through
		// get_Data has already stored the merged list for this file.
		Results.TryAdd(key, result ?? string.Empty);
		if (result != null)
		{
			System.Threading.Interlocked.Increment(ref merged);
			return "loadout merge " + Path.GetFileNameWithoutExtension(path) + ": +" + string.Join(", ", added) + " from other mods' lists"
				+ ((refused > 0) ? (" (" + refused + " list(s) written for another version of this aircraft left out)") : string.Empty);
		}
		if (refused > 0)
		{
			return "loadout merge " + Path.GetFileNameWithoutExtension(path) + ": game's list kept; " + refused + " list(s) written for another version of this aircraft left out";
		}
		return null;
	}

	// Every list on this aircraft other than the game's own result: its
	// #!extend files (the game's order, top of the Mod Manager first), the
	// winning file's own list (for an #!alias file, its own, not its
	// target's), then its #!prepend files.
	private static IEnumerable<string> Lists(object handler, string path)
	{
		object[] args = new object[3] { path, null, null };
		modifierFilePaths.Invoke(null, args);
		IEnumerable<string> extend = (args[1] as IReadOnlyList<string>) ?? Array.Empty<string>();
		IEnumerable<string> prepend = (args[2] as IReadOnlyList<string>) ?? Array.Empty<string>();
		return LoadoutMergeRules.ListsFor(extend.Select(Read), Read(path), prepend.Select(Read));
	}

	private static string[] Read(string file)
	{
		if (string.IsNullOrEmpty(file))
		{
			return null;
		}
		try
		{
			return File.Exists(file) ? File.ReadAllLines(file) : null;
		}
		catch (IOException)
		{
			return null;
		}
		catch (UnauthorizedAccessException)
		{
			return null;
		}
	}
}
