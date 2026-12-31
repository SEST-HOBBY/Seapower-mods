using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace Sest.RuntimeFixes;

// MNO's whole copies of other authors' unit files step aside when the author
// has changed the unit since (owner, 31 Dec 2026: "There should be a pen
// protection against all updates for all mods"; 19 Dec: MNO must not override
// authors' updates wholesale).
//
// The game takes the highest file of a unit whole, so a copy freezes the
// author's file at MNO's build: Modern Dutch Navy's reworked destroyer of 30
// Dec 2026 kept MNO's old hull file under the author's new model and markings
// until MNO 1.2.21. CopiesData.g.cs records each copy: the Workshop item it
// came from, a fingerprint of the author's file it was made from, and MNO's
// own changes key by key (tools/build_copy_manifest.py).
//
// A postfix on FileManager.GetFile, the game's own answer to "which file is
// this unit": when the answer is MNO's copy and the author's file right below
// it no longer has the recorded fingerprint, the author's file is the answer.
// A postfix on IniHandler.open then puts MNO's changes on the data the game
// read from it, so the unit is the author's new one plus MNO's lines, as a
// key-level patch would give. Everything else (patches, variants, models) is
// the game's own reading. An unchanged author's file costs two small file
// reads per copy, once per mod list.
//
// Keeps MNO's copy, as before: the author's mod is not on, another mod's file
// lies between, the pack is not the one the list was made from, or the new
// file uses #! directives. Binds on its own and fails closed with one log
// line; StaleCopies=0 in [Runtime] turns it off.
internal static class StaleCopies
{
	internal const string HarmonyId = "io.github.sest-hobby.stale-copies";

	private const int MaxLines = 40;

	private static Dictionary<string, StaleCopyRules.Copy> copies = new Dictionary<string, StaleCopyRules.Copy>();

	// Path as asked -> the author's file to read instead, or "" for MNO's copy.
	private static readonly ConcurrentDictionary<string, string> Verdicts = new ConcurrentDictionary<string, string>(StringComparer.Ordinal);

	// The author's file (full path, lowercase, forward slashes) -> the copy it replaces.
	private static readonly ConcurrentDictionary<string, StaleCopyRules.Copy> Replaced = new ConcurrentDictionary<string, StaleCopyRules.Copy>(StringComparer.Ordinal);

	private static MethodInfo allMatching, getData, invalidate;

	private static object allKinds;

	private static PropertyInfo managerInstance;

	private static MethodInfo getFile;

	private static int lines;

	internal static void Bind(Assembly game)
	{
		Type manager = Api.Type(game, "SeaPower.FileManager");
		getFile = manager.GetMethods(BindingFlags.Instance | BindingFlags.Public).SingleOrDefault(m => m.Name == "GetFile" && m.ReturnType == typeof(string)
			&& m.GetParameters().Length == 2 && m.GetParameters()[0].ParameterType == typeof(string) && m.GetParameters()[0].Name == "path" && m.GetParameters()[1].HasDefaultValue);
		allMatching = manager.GetMethods(BindingFlags.Instance | BindingFlags.Public).SingleOrDefault(m => m.Name == "GetAllMatchingFiles" && m.ReturnType == typeof(List<string>)
			&& m.GetParameters().Length == 2 && m.GetParameters()[0].ParameterType == typeof(string) && m.GetParameters()[1].HasDefaultValue);
		if (getFile == null || allMatching == null || getFile.GetParameters()[1].ParameterType != allMatching.GetParameters()[1].ParameterType)
		{
			throw new MissingMethodException("SeaPower.FileManager", "GetFile(string path, kinds) and GetAllMatchingFiles(string, kinds)");
		}
		allKinds = allMatching.GetParameters()[1].DefaultValue;
		if (allKinds != null && allMatching.GetParameters()[1].ParameterType.IsEnum)
		{
			allKinds = Enum.ToObject(allMatching.GetParameters()[1].ParameterType, allKinds);
		}
		for (Type t = manager; t != null && managerInstance == null; t = t.BaseType)
		{
			managerInstance = t.GetProperty("Instance", BindingFlags.Static | BindingFlags.Public | BindingFlags.DeclaredOnly);
		}
		if (managerInstance == null || !managerInstance.PropertyType.IsAssignableFrom(manager))
		{
			throw new MissingMemberException("SeaPower.FileManager", "Instance");
		}
		Type ini = Api.Type(game, "SeaPower.IniHandler");
		getData = Api.Method(ini, "get_Data", typeof(Dictionary<string, Dictionary<string, string>>));
		invalidate = Api.Method(ini, "invalidateCache", typeof(void), typeof(string));
		if (!invalidate.IsStatic)
		{
			throw new MissingMethodException("SeaPower.IniHandler", "static invalidateCache(string)");
		}
	}

	internal static void Start(Assembly game, bool enabled)
	{
		if (!enabled)
		{
			Api.Log("MNO's copies of other mods' unit files stay as built (StaleCopies=0)");
			return;
		}
		try
		{
			copies = StaleCopyRules.Read(CopiesData.Text);
			Bind(game);
			MethodInfo open = LoadoutMerge.Target(game);
			MethodInfo reset = Api.Method(Api.Type(game, "SeaPower.IniHandler"), "invalidateModifierRegistry", typeof(void));
			Api.Postfix(getFile, typeof(StaleCopies), nameof(Resolved), HarmonyId);
			Api.Postfix(open, typeof(StaleCopies), nameof(Opened), HarmonyId);
			Api.Postfix(reset, typeof(StaleCopies), nameof(Reset), HarmonyId);
			int aside = Sweep();
			Api.Log("copies of other mods' unit files watched (" + copies.Count + " copies, list " + CopiesData.Sha256.Substring(0, 8) + "): "
				+ (aside == 0 ? "every author's file is the one MNO's copy was made from" : aside + " stand aside for their author's newer file, with MNO's changes kept on top"));
		}
		catch (Exception error)
		{
			copies = new Dictionary<string, StaleCopyRules.Copy>();
			Api.LogFailure("copies of other mods' unit files not watched; MNO's copies stay as built", error);
		}
	}

	private static void Reset()
	{
		Verdicts.Clear();
		Replaced.Clear();
	}

	// Units the game read before this started: ask for each copy once, and let
	// the game forget what it read of a copy that stands aside.
	private static int Sweep()
	{
		object manager = managerInstance.GetValue(null, null);
		if (manager == null)
		{
			return 0;
		}
		int aside = 0;
		foreach (StaleCopyRules.Copy copy in copies.Values.ToList())
		{
			try
			{
				getFile.Invoke(manager, new object[2] { copy.Path, allKinds });
				if (Verdicts.TryGetValue(copy.Path, out string verdict) && verdict.Length > 0)
				{
					invalidate.Invoke(null, new object[1] { copy.Path.Substring(0, copy.Path.Length - 4) });
					aside++;
				}
			}
			catch (Exception error)
			{
				Api.LogFailure("a copied unit file was not checked (" + copy.Path + ")", error);
			}
		}
		return aside;
	}

	// Postfix on FileManager.GetFile. Every path that is no recorded copy
	// leaves at the dictionary test.
	private static void Resolved(object __instance, string path, ref string __result)
	{
		if (__result == null || path == null || copies.Count == 0 || !path.EndsWith(".ini", StringComparison.OrdinalIgnoreCase))
		{
			return;
		}
		string key = StaleCopyRules.Normal(path);
		if (!copies.TryGetValue(key, out StaleCopyRules.Copy copy))
		{
			return;
		}
		try
		{
			if (!Verdicts.TryGetValue(key, out string verdict))
			{
				verdict = Verdicts[key] = Judge(__instance, copy, path, __result) ?? string.Empty;
			}
			if (verdict.Length > 0)
			{
				__result = verdict;
			}
		}
		catch (Exception error)
		{
			Verdicts[key] = string.Empty;
			Api.LogFailure("a copied unit file was not checked (" + key + "); MNO's copy stays", error);
		}
	}

	private static string Judge(object manager, StaleCopyRules.Copy copy, string path, string winner)
	{
		var candidates = allMatching.Invoke(manager, new object[2] { path, allKinds }) as List<string>;
		if (candidates == null)
		{
			return null;
		}
		string author = StaleCopyRules.Judge(copy, winner, candidates, ReadBytes, out string why);
		if (author != null)
		{
			Replaced[Full(author)] = copy;
			Say(copy.Path + ": its author (Workshop " + copy.Mod + ") has changed this unit since MNO's copy was made; the author's file is read, with MNO's "
				+ copy.Changes.Count + " change(s) on top");
		}
		else if (why != null)
		{
			Say(copy.Path + ": " + why);
		}
		return author;
	}

	// Postfix on IniHandler.open: MNO's changes on the author's file's data.
	private static void Opened(object __instance, bool applyModifiers, string ____filePath)
	{
		if (!applyModifiers || __instance == null || Replaced.IsEmpty || string.IsNullOrEmpty(____filePath))
		{
			return;
		}
		try
		{
			if (Replaced.TryGetValue(Full(____filePath), out StaleCopyRules.Copy copy)
				&& getData.Invoke(__instance, null) is Dictionary<string, Dictionary<string, string>> data)
			{
				StaleCopyRules.Apply(data, copy);
			}
		}
		catch (Exception error)
		{
			Api.LogFailure("MNO's changes were not put on an author's newer unit file", error);
		}
	}

	private static string Full(string path)
	{
		return Path.GetFullPath(path).Replace('\\', '/').ToLowerInvariant();
	}

	private static byte[] ReadBytes(string file)
	{
		try
		{
			return File.Exists(file) ? File.ReadAllBytes(file) : null;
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

	private static void Say(string line)
	{
		int n = System.Threading.Interlocked.Increment(ref lines);
		if (n <= MaxLines)
		{
			Api.Log("copied unit " + line);
		}
		else if (n == MaxLines + 1)
		{
			Api.Log("copied units: more of them; not logged one by one");
		}
	}
}
