using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace Sest.RuntimeFixes;

// MNO unit rules at load time, default on (owner, 19 Dec 2026: "Self-maintaining
// base first"). UnitRulesRules.cs has the why and the rules; the rules are
// data (UnitRulesData.g.cs from integration/unit-rules/rules.json).
//
// A postfix on SeaPower.IniHandler.open, the door every ini read goes through,
// as the loadout merge does (both postfixes run; neither touches the other's
// keys). For a unit file read with modifiers it applies each rule to the
// game's merged data in place, the same dictionary the game caches, so every
// later read sees it. A rule only adds keys the unit lacks, so a unit MNO's
// build-time patches already cover is left as it is, and so is every unit
// after an author sets the key themselves. What this adds is reach: a hull
// from a mod MNO has never seen, or one an author renamed or rebuilt since
// MNO's last build, gets the same treatment with no MNO update.
//
// A list rule (deck-lists-add-up) works like the loadout merge: the game keeps
// the highest patch's list whole, so SEST Cross-Deck's deck lists froze each
// author's list at MNO's build; the rule keeps the game's list and appends
// every type another list on the same hull names (patches, the winning file's
// own list, prepends, read through the game's GetModifierFilePaths), so an
// author's later additions come through.
//
// Scope per unit is worked out once per modifier registry (dropped with it
// when the Mod Manager list changes): the game's own files are left alone
// unless the rule says otherwise, and the service years come from the unit's
// <id>_variants.ini beside the winning file (a unit without one is taken as
// current; MNO's build-time patches use the full layer stack). Binds on its
// own and fails closed with one log line; UnitRules=0 in [Runtime] turns the
// rules off at load time (the build-time patches still apply).
internal static class UnitRules
{
	internal const string HarmonyId = "io.github.sest-hobby.unit-rules";

	private const int MaxUnitLines = 150;

	private static MethodInfo getData;

	private static MethodInfo getFilePath;

	private static FieldInfo handlerCache;

	private static MethodInfo modifierFilePaths;

	// Full path (lowercase) + list rule id -> merged list, or "" when the unit
	// needs no change: the files are read once per modifier registry.
	private static readonly ConcurrentDictionary<string, string> Lists = new ConcurrentDictionary<string, string>();

	private static UnitRule[] rules = Array.Empty<UnitRule>();

	// Full path (lowercase) + rule id -> null when in scope, else why not.
	private static readonly ConcurrentDictionary<string, string> Scope = new ConcurrentDictionary<string, string>();

	// Units changed this session, for the log (each logged once).
	private static readonly ConcurrentDictionary<string, int> Changed = new ConcurrentDictionary<string, int>();

	private static int lines;

	internal static void Bind(Assembly game)
	{
		Type ini = Api.Type(game, "SeaPower.IniHandler");
		getData = Api.Method(ini, "get_Data", typeof(Dictionary<string, Dictionary<string, string>>));
		getFilePath = Api.Method(ini, "getFilePath", typeof(string));
		handlerCache = ini.GetField("_cacheWithoutExtension", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
		Type list = typeof(IReadOnlyList<string>).MakeByRefType();
		modifierFilePaths = Api.Method(ini, "GetModifierFilePaths", typeof(void), typeof(string), list, list);
		if (!modifierFilePaths.IsStatic)
		{
			throw new MissingMethodException("SeaPower.IniHandler", "static GetModifierFilePaths");
		}
	}

	internal static void Start(Assembly game, bool enabled)
	{
		if (!enabled)
		{
			Api.Log("unit rules off at load time (UnitRules=0): only MNO's build-time patches apply");
			return;
		}
		try
		{
			rules = UnitRulesData.Rules();
			Bind(game);
			MethodInfo target = LoadoutMerge.Target(game);
			MethodInfo reset = Api.Method(Api.Type(game, "SeaPower.IniHandler"), "invalidateModifierRegistry", typeof(void));
			Api.Postfix(target, typeof(UnitRules), "Opened", HarmonyId);
			Api.Postfix(reset, typeof(UnitRules), "Reset", HarmonyId);
			int swept = Sweep();
			Api.Log("unit rules installed (" + UnitRulesData.Format + ", " + UnitRulesData.RulesSha256.Substring(0, 8) + "): "
				+ string.Join("; ", rules.Select(r => r.Id + ": " + r.Summary))
				+ ((swept > 0) ? ("; " + swept + " unit(s) already read changed now") : string.Empty));
		}
		catch (Exception error)
		{
			rules = Array.Empty<UnitRule>();
			Api.LogFailure("unit rules not installed; only MNO's build-time patches apply", error);
		}
	}

	private static void Reset()
	{
		Scope.Clear();
		Lists.Clear();
	}

	// Everything outside the rules' folders leaves at the first test, without
	// a reflection call.
	private static void Opened(object __instance, bool applyModifiers, string ____filePath)
	{
		if (!applyModifiers || __instance == null || !Wanted(____filePath))
		{
			return;
		}
		try
		{
			Work(__instance);
		}
		catch (Exception error)
		{
			Api.LogFailure("unit rules skipped a file", error);
		}
	}

	private static bool Wanted(string path)
	{
		UnitRule[] current = rules;
		for (int i = 0; i < current.Length; i++)
		{
			if (UnitRulesRules.IsUnitFile(current[i], path))
			{
				return true;
			}
		}
		return false;
	}

	private static int Sweep()
	{
		if (!(handlerCache?.GetValue(null) is IDictionary handlers))
		{
			return 0;
		}
		int before = Changed.Count;
		foreach (object handler in handlers.Values.Cast<object>().ToList())
		{
			try
			{
				Work(handler);
			}
			catch (Exception error)
			{
				Api.LogFailure("unit rules skipped a file", error);
			}
		}
		return Changed.Count - before;
	}

	private static void Work(object handler)
	{
		string path = getFilePath.Invoke(handler, null) as string;
		if (!Wanted(path) || !(getData.Invoke(handler, null) is Dictionary<string, Dictionary<string, string>> data))
		{
			return;
		}
		string full = Path.GetFullPath(path).Replace('\\', '/');
		int sections = 0;
		var ids = new List<string>();
		foreach (UnitRule rule in rules)
		{
			if (!UnitRulesRules.IsUnitFile(rule, full))
			{
				continue;
			}
			string key = full.ToLowerInvariant() + "|" + rule.Id;
			string why = Scope.GetOrAdd(key, _ => UnitRulesRules.OutOfScope(rule, full, (rule.InServiceFrom > 0) ? UnitRulesRules.ServiceEnd(Variants(full)) : null));
			if (why != null)
			{
				continue;
			}
			if (rule.IsList)
			{
				if (MergeList(path, key, data, rule))
				{
					sections++;
					ids.Add(rule.Id);
				}
				continue;
			}
			List<string> changed = UnitRulesRules.Apply(data, rule);
			if (changed.Count > 0)
			{
				sections += changed.Count;
				ids.Add(rule.Id);
			}
		}
		if (sections == 0 || !Changed.TryAdd(full.ToLowerInvariant(), sections))
		{
			return;
		}
		int n = System.Threading.Interlocked.Increment(ref lines);
		if (n <= MaxUnitLines)
		{
			Api.Log("unit rules " + Path.GetFileNameWithoutExtension(full) + ": " + string.Join(", ", ids) + " on " + sections + " section(s) the unit leaves unset");
		}
		else if (n == MaxUnitLines + 1)
		{
			Api.Log("unit rules: more units changed; not logged one by one");
		}
	}

	// A list rule: every list the unit's files name, merged once per registry;
	// a cached or reread file gets the known result written back.
	private static bool MergeList(string path, string key, Dictionary<string, Dictionary<string, string>> data, UnitRule rule)
	{
		if (Lists.TryGetValue(key, out string known))
		{
			if (known.Length > 0)
			{
				UnitRulesRules.MergeList(data, rule, new string[1] { known }, out _);
			}
			return false;
		}
		object[] args = new object[3] { path, null, null };
		modifierFilePaths.Invoke(null, args);
		IEnumerable<string> extend = (args[1] as IReadOnlyList<string>) ?? Array.Empty<string>();
		IEnumerable<string> prepend = (args[2] as IReadOnlyList<string>) ?? Array.Empty<string>();
		List<string> lists = UnitRulesRules.ListsFor(extend.Select(Read), Read(path), prepend.Select(Read), rule.ListSection, rule.ListKey);
		string merged = UnitRulesRules.MergeList(data, rule, lists, out List<string> added);
		Lists[key] = merged ?? string.Empty;
		if (merged != null)
		{
			Api.Log("unit rules " + Path.GetFileNameWithoutExtension(path) + ": " + rule.Id + " +" + string.Join(", ", added));
		}
		return merged != null;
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

	// <id>_variants.ini beside the unit file, or null.
	private static string[] Variants(string unitPath)
	{
		try
		{
			string dir = Path.GetDirectoryName(unitPath);
			string file = Path.Combine(dir ?? string.Empty, Path.GetFileNameWithoutExtension(unitPath) + "_variants.ini");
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
