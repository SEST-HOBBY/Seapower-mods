using System;
using System.Collections.Generic;
using System.Linq;

namespace Sest.RuntimeFixes;

// Generated forces: which units a generation slot may draw (owner, 19 Dec
// 2026: the mission editor "fully capable of fully integrated custom-built
// dynamically created Scenarios", with "every single add-on and unit", and no
// need to tell MNO about a mod's update).
//
// The game already draws units at mission start (Dynamic Unit Generation):
// a unit section marked DynamicGenerationSlot=True is replaced by a unit of
// DynamicGenerationAllowedTypes, a new draw every start. What it lacks is a
// way to say "a present-day Chinese escort" other than a list of file names
// someone has to keep. This file is that way, as plain logic over plain data:
//
//   DynamicGenerationMnoForce=Same               another unit like the one placed
//   DynamicGenerationMnoForce=Escort|FastAttack  units of these force groups
//   DynamicGenerationMnoNations=China            a side or nations (commas), or Any;
//                                                left out: the placed unit's side
//   DynamicGenerationMnoYear=2028                left out: the mission's date
//   DynamicGenerationMnoWhatIf=Yes               alternate-history and never-built
//                                                units too; left out: not drawn
//
// A force group is a set of the game's own unit roles; a side is a list of
// the nation names units carry; a unit is in service by its own years, with
// an assumed service life where its author gives no last year.
//
// The years cannot say everything. An alternate-history mod dates its units
// by its own story: Red Storm Arsenal keeps the cruiser Arkansas (retired in
// 1998) at sea and builds an Alaska class that never was, and the first
// generated force played on the PC (24 Dec 2026) drew both for 2028. The
// rules therefore name such mods. A unit is one of theirs when the build
// found it in that mod (its name is in the data, which also covers an MNO
// copy of the file) or when the file the game read lies in that mod's folder
// (which covers a unit the mod added since). Those units, and single units
// the rules name as never built, are drawn only when a slot asks. The data is
// GeneratedForcesData.g.cs, written from integration/generated-forces/
// force-rules.json, and integration/generated-forces/forces.py is the same
// logic in the builder (tools/tests and GeneratedForcesTests keep them in
// step). Nothing here touches the game: GeneratedForces.cs binds it.
internal sealed class ForceGroup
{
	internal readonly string Name;
	internal readonly string[] Kinds, Any, None, NotNamed;
	internal readonly int Civilian;           // 1 civilian only, -1 never, 0 either
	internal readonly double Min, Max;        // tonnes; below zero: no limit

	internal ForceGroup(string name, string[] kinds, string[] any, string[] none, int civilian, double min, double max, string[] notNamed)
	{
		Name = name; Kinds = kinds; Any = any; None = none; Civilian = civilian; Min = min; Max = max; NotNamed = notNamed;
	}
}

internal sealed class ForceHint
{
	internal readonly string Pattern;
	internal readonly int First, Last;

	internal ForceHint(string pattern, int first, int last) { Pattern = pattern; First = first; Last = last; }
}

// An alternate-history mod: its Workshop id and name, the patterns of its
// units that are real all the same, and the names of all its units as the
// build found them.
internal sealed class ForceWhatIfMod
{
	internal readonly string Id, Name;
	internal readonly string[] Real;
	internal readonly HashSet<string> Units;

	internal ForceWhatIfMod(string id, string name, string[] real, string[] units)
	{
		Id = id; Name = name; Real = real; Units = new HashSet<string>(units, StringComparer.OrdinalIgnoreCase);
	}
}

// A class two mods model: the better model, the units it stands in for, and
// the years the class is in service.
internal sealed class ForceStandIn
{
	internal readonly string Use;
	internal readonly string[] InsteadOf;
	internal readonly int First, Last;

	internal ForceStandIn(string use, string[] insteadOf, int first, int last) { Use = use; InsteadOf = insteadOf; First = first; Last = last; }
}

internal sealed class ForceSide
{
	internal readonly string Name;
	internal readonly string[] Nations;

	internal ForceSide(string name, string[] nations) { Name = name; Nations = nations; }
}

internal sealed class ForceVariant
{
	internal readonly string Key, Nation;
	internal readonly int Entry, Exit;

	internal ForceVariant(string key, string nation, int entry, int exit) { Key = key; Nation = nation ?? string.Empty; Entry = entry; Exit = exit; }
}

internal sealed class ForceUnit
{
	internal string Name = string.Empty, Kind = string.Empty;
	internal HashSet<string> Roles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
	internal HashSet<string> Loadouts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
	internal bool Civilian, Hidden;
	internal double Displacement;
	internal List<ForceVariant> Variants = new List<ForceVariant>();
	internal string Path = string.Empty;      // the unit file the game read, where known
	internal int WhatIfState;                 // 0 not asked yet, 1 what-if, -1 not
}

internal sealed class ForcePick
{
	internal readonly ForceUnit Unit;
	internal readonly ForceVariant Variant;

	internal ForcePick(ForceUnit unit, ForceVariant variant) { Unit = unit; Variant = variant; }
}

internal sealed class ForceRequest
{
	internal string Kind = string.Empty, Loadout = string.Empty;
	internal List<string> Groups = new List<string>(), Nations = new List<string>(), Sides = new List<string>();
	internal int Year;
	internal ForceUnit Like;
	internal bool WhatIf;                     // alternate-history and never-built units too
}

internal sealed class ForceRules
{
	internal const string Same = "Same";
	internal const string KeyForce = "DynamicGenerationMnoForce";
	internal const string KeyNations = "DynamicGenerationMnoNations";
	internal const string KeyYear = "DynamicGenerationMnoYear";
	internal const string KeyWhatIf = "DynamicGenerationMnoWhatIf";
	internal static readonly string[] UnitKinds = { "Vessel", "Submarine", "Aircraft", "Helicopter" };

	internal readonly string[] Never;
	internal readonly ForceGroup[] Groups;
	internal readonly double SameFactor;
	internal readonly Dictionary<string, int> LifeYears = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
	internal readonly int CivilianYears, UndatedFrom;
	internal readonly ForceHint[] Hints;
	internal readonly ForceSide[] Sides;
	internal readonly ForceWhatIfMod[] WhatIfMods;
	internal readonly string[] WhatIfUnits;
	internal readonly ForceStandIn[] StandIns;

	// The name a mod folder gives itself (its _info.ini), asked only for a
	// folder that is not named by a Workshop id. Replaced in tests.
	internal Func<string, string> ModName = InfoName;

	private readonly Dictionary<string, ForceWhatIfMod> modOfFolder = new Dictionary<string, ForceWhatIfMod>(StringComparer.OrdinalIgnoreCase);

	internal ForceRules(string[] never, ForceGroup[] groups, double sameFactor, string[] kinds, int[] lifeYears, int civilianYears, int undatedFrom, ForceHint[] hints, ForceSide[] sides,
		ForceWhatIfMod[] whatIfMods, string[] whatIfUnits, ForceStandIn[] standIns)
	{
		Never = never; Groups = groups; SameFactor = sameFactor; CivilianYears = civilianYears; UndatedFrom = undatedFrom; Hints = hints; Sides = sides;
		WhatIfMods = whatIfMods; WhatIfUnits = whatIfUnits; StandIns = standIns;
		for (int i = 0; i < kinds.Length && i < lifeYears.Length; i++)
		{
			LifeYears[kinds[i]] = lifeYears[i];
		}
	}

	// A file-name pattern with * and ?, case ignored (Python's fnmatch
	// without character classes, which no rule uses).
	internal static bool Fits(string name, string pattern)
	{
		string n = (name ?? string.Empty).ToLowerInvariant(), p = (pattern ?? string.Empty).ToLowerInvariant();
		int ni = 0, pi = 0, star = -1, mark = 0;
		while (ni < n.Length)
		{
			if (pi < p.Length && (p[pi] == '?' || p[pi] == n[ni])) { ni++; pi++; }
			else if (pi < p.Length && p[pi] == '*') { star = pi++; mark = ni; }
			else if (star >= 0) { pi = star + 1; ni = ++mark; }
			else { return false; }
		}
		while (pi < p.Length && p[pi] == '*') { pi++; }
		return pi == p.Length;
	}

	internal ForceGroup Group(string name)
	{
		return Groups.FirstOrDefault(g => g.Name.Equals((name ?? string.Empty).Trim(), StringComparison.OrdinalIgnoreCase));
	}

	internal bool InGroup(ForceGroup group, ForceUnit unit)
	{
		if (unit.Hidden || !group.Kinds.Contains(unit.Kind, StringComparer.OrdinalIgnoreCase)) { return false; }
		if (Never.Any(unit.Roles.Contains) || !group.Any.Any(unit.Roles.Contains) || group.None.Any(unit.Roles.Contains)) { return false; }
		if (group.Civilian != 0 && (group.Civilian > 0) != unit.Civilian) { return false; }
		if (group.Min >= 0 && !(unit.Displacement >= group.Min)) { return false; }
		if (group.Max >= 0 && !(unit.Displacement < group.Max)) { return false; }
		return !group.NotNamed.Any(pattern => Fits(unit.Name, pattern));
	}

	internal List<string> GroupsOf(ForceUnit unit)
	{
		return Groups.Where(g => InGroup(g, unit)).Select(g => g.Name).ToList();
	}

	// A variant's first and last year: a hint fills an end the files leave
	// out; a variant with no years in a unit whose others are dated takes
	// their span (open if any of them is). A stand-in has its class's years.
	internal void YearsOf(ForceUnit unit, ForceVariant variant, out int entry, out int exit)
	{
		ForceStandIn standIn = StandIns.FirstOrDefault(s => s.Use.Equals(unit.Name, StringComparison.OrdinalIgnoreCase));
		if (standIn != null) { entry = standIn.First; exit = standIn.Last; return; }
		entry = variant.Entry; exit = variant.Exit;
		if (entry == 0 || exit == 0)
		{
			ForceHint hint = Hints.FirstOrDefault(h => Fits(unit.Name, h.Pattern));
			if (hint != null)
			{
				if (entry == 0 && hint.First != 0) { entry = hint.First; }
				if (exit == 0 && hint.Last != 0) { exit = hint.Last; }
			}
		}
		if (entry == 0 && exit == 0)
		{
			List<ForceVariant> dated = unit.Variants.Where(v => v.Entry > 0).ToList();
			if (dated.Count > 0)
			{
				entry = dated.Min(v => v.Entry);
				exit = dated.Any(v => v.Exit == 0) ? 0 : dated.Max(v => v.Exit);
			}
		}
	}

	internal bool InService(ForceUnit unit, ForceVariant variant, int year)
	{
		YearsOf(unit, variant, out int entry, out int exit);
		if (entry == 0) { return year >= UndatedFrom && (exit == 0 || year <= exit); }
		if (year < entry) { return false; }
		if (exit != 0) { return year <= exit; }
		int life = unit.Civilian ? CivilianYears : (LifeYears.TryGetValue(unit.Kind, out int years) ? years : 40);
		return year - entry <= life;
	}

	// Whether a unit is left out of a draw as alternate history or never
	// built: it comes from a mod the rules name and is not one of that mod's
	// real units, or the rules name the unit itself.
	internal bool WhatIf(ForceUnit unit)
	{
		if (unit.WhatIfState == 0)
		{
			ForceWhatIfMod mod = WhatIfMods.FirstOrDefault(m => m.Units.Contains(unit.Name)) ?? ModOfFile(unit.Path);
			bool whatIf = (mod != null) ? !mod.Real.Any(p => Fits(unit.Name, p)) : WhatIfUnits.Any(p => Fits(unit.Name, p));
			unit.WhatIfState = whatIf ? 1 : -1;
		}
		return unit.WhatIfState > 0;
	}

	// The alternate-history mod a unit file lies in, or null: the folder
	// above its vessels or aircraft folder is named by the mod's Workshop id,
	// or, for a copy kept elsewhere, says the mod's name in its _info.ini.
	internal ForceWhatIfMod ModOfFile(string path)
	{
		if (WhatIfMods.Length == 0 || string.IsNullOrEmpty(path)) { return null; }
		string p = path.Replace('\\', '/');
		int cut = Math.Max(p.LastIndexOf("/vessels/", StringComparison.OrdinalIgnoreCase), p.LastIndexOf("/aircraft/", StringComparison.OrdinalIgnoreCase));
		if (cut <= 0) { return null; }
		string root = p.Substring(0, cut);
		if (!modOfFolder.TryGetValue(root, out ForceWhatIfMod mod))
		{
			string folder = root.Substring(root.LastIndexOf('/') + 1);
			mod = WhatIfMods.FirstOrDefault(m => m.Id.Equals(folder, StringComparison.OrdinalIgnoreCase));
			if (mod == null && !(folder.Length > 0 && folder.All(char.IsDigit)))
			{
				string name = (ModName != null) ? (ModName(root) ?? string.Empty).Trim() : string.Empty;
				mod = (name.Length > 0) ? WhatIfMods.FirstOrDefault(m => m.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) : null;
			}
			modOfFolder[root] = mod;
		}
		return mod;
	}

	// A mod folder's own name: the first Name= line of its _info.ini.
	internal static string InfoName(string root)
	{
		try
		{
			string file = System.IO.Path.Combine(root, "_info.ini");
			if (!System.IO.File.Exists(file)) { return string.Empty; }
			foreach (string line in System.IO.File.ReadLines(file))
			{
				int eq = line.IndexOf('=');
				if (eq > 0 && line.Substring(0, eq).Trim().Equals("Name", StringComparison.OrdinalIgnoreCase)) { return line.Substring(eq + 1).Trim(); }
			}
		}
		catch (Exception)
		{
		}
		return string.Empty;
	}

	// The names a draw leaves out because a better model of the same class is
	// installed.
	internal HashSet<string> Replaced(IEnumerable<ForceUnit> units)
	{
		HashSet<string> installed = new HashSet<string>(units.Select(u => u.Name), StringComparer.OrdinalIgnoreCase);
		return new HashSet<string>(StandIns.Where(s => installed.Contains(s.Use)).SelectMany(s => s.InsteadOf), StringComparer.OrdinalIgnoreCase);
	}

	// The nation names of a side: a side's name or any nation in it brings
	// the whole side; a name in no side stands for itself.
	internal List<string> Side(IEnumerable<string> names)
	{
		List<string> result = new List<string>();
		foreach (string raw in names ?? Enumerable.Empty<string>())
		{
			string name = (raw ?? string.Empty).Trim();
			if (name.Length == 0) { continue; }
			ForceSide side = Sides.FirstOrDefault(s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase) || s.Nations.Contains(name, StringComparer.OrdinalIgnoreCase));
			foreach (string nation in (side != null) ? side.Nations : new[] { name })
			{
				if (!result.Contains(nation, StringComparer.OrdinalIgnoreCase)) { result.Add(nation); }
			}
		}
		return result;
	}

	internal static int Number(string key)
	{
		int end = (key ?? string.Empty).Length, start = end;
		while (start > 0 && char.IsDigit(key[start - 1])) { start--; }
		return (start < end && int.TryParse(key.Substring(start), out int n)) ? n : 0;
	}

	// Every unit and variant the request may draw, by name then variant number.
	internal List<ForcePick> Eligible(IEnumerable<ForceUnit> units, ForceRequest request)
	{
		List<ForceGroup> chosen = request.Groups.Select(Group).Where(g => g != null).ToList();
		HashSet<string> wanted = new HashSet<string>(request.Nations, StringComparer.OrdinalIgnoreCase);
		bool air = request.Kind == "Aircraft" || request.Kind == "Helicopter";
		ForceUnit like = request.Like;
		HashSet<string> poorer = Replaced(units);
		List<ForcePick> result = new List<ForcePick>();
		foreach (ForceUnit unit in units)
		{
			if (poorer.Contains(unit.Name)) { continue; }
			if (!unit.Kind.Equals(request.Kind, StringComparison.OrdinalIgnoreCase) || !chosen.Any(g => InGroup(g, unit))) { continue; }
			if (!request.WhatIf && WhatIf(unit)) { continue; }
			if (air && request.Loadout.Length > 0 && !unit.Loadouts.Contains(request.Loadout)) { continue; }
			if (like != null && SameFactor > 1 && like.Displacement > 0 && unit.Displacement > 0
				&& !(like.Displacement / SameFactor <= unit.Displacement && unit.Displacement <= like.Displacement * SameFactor)) { continue; }
			foreach (ForceVariant variant in unit.Variants)
			{
				if ((wanted.Count == 0 || wanted.Contains(variant.Nation)) && InService(unit, variant, request.Year)) { result.Add(new ForcePick(unit, variant)); }
			}
		}
		return result.OrderBy(p => p.Unit.Name.ToLowerInvariant(), StringComparer.Ordinal).ThenBy(p => Number(p.Variant.Key)).ThenBy(p => p.Variant.Key, StringComparer.Ordinal).ToList();
	}

	// A slot's request from its section name and keys, or null and why not.
	internal ForceRequest Request(IList<ForceUnit> units, string section, IDictionary<string, string> keys, int missionYear, out string why)
	{
		why = null;
		Dictionary<string, string> k = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		foreach (KeyValuePair<string, string> pair in keys) { k[pair.Key] = pair.Value ?? string.Empty; }
		string Get(string key) => k.TryGetValue(key, out string value) ? value.Trim() : string.Empty;
		string force = Get(KeyForce);
		if (force.Length == 0) { why = "no " + KeyForce; return null; }
		string kind = KindOfSection(section);
		if (kind == null) { why = "not a ship, submarine, aircraft or helicopter of a side"; return null; }
		ForceUnit placed = units.FirstOrDefault(u => u.Name.Equals(Get("Type"), StringComparison.OrdinalIgnoreCase));
		ForceRequest request = new ForceRequest { Kind = kind, Year = int.TryParse(Get(KeyYear), out int year) && year > 0 ? year : missionYear };
		List<string> names = force.Split('|', ',').Select(n => n.Trim()).Where(n => n.Length > 0).ToList();
		if (names.Any(n => n.Equals(Same, StringComparison.OrdinalIgnoreCase)))
		{
			if (placed == null) { why = "Same needs the placed unit, and '" + Get("Type") + "' is not installed"; return null; }
			List<string> own = placed.Kind.Equals(kind, StringComparison.OrdinalIgnoreCase) ? GroupsOf(placed) : new List<string>();
			if (own.Count == 0) { why = placed.Name + " is in no force group"; return null; }
			names = new[] { own[0] }.Concat(names.Where(n => !n.Equals(Same, StringComparison.OrdinalIgnoreCase))).ToList();
			request.Like = placed;
		}
		List<string> unknown = names.Where(n => Group(n) == null).ToList();
		if (unknown.Count > 0) { why = "unknown force group " + string.Join(", ", unknown); return null; }
		request.Groups = names.Select(n => Group(n).Name).ToList();
		string nations = Get(KeyNations);
		if (nations.Equals("Any", StringComparison.OrdinalIgnoreCase) || nations == "*")
		{
		}
		else if (nations.Length > 0)
		{
			request.Sides = nations.Split(',').Select(n => n.Trim()).Where(n => n.Length > 0).ToList();
			request.Nations = Side(request.Sides);
		}
		else
		{
			string nation = PlacedNation(placed, k);
			if (nation.Length > 0) { request.Sides = new List<string> { nation }; request.Nations = Side(request.Sides); }
		}
		request.Loadout = (kind == "Aircraft" || kind == "Helicopter") ? Get("LoadoutVariant") : string.Empty;
		string asked = Get(KeyWhatIf);
		request.WhatIf = asked.Equals("Yes", StringComparison.OrdinalIgnoreCase) || asked.Equals("True", StringComparison.OrdinalIgnoreCase) || asked == "1"
			|| (request.Like != null && WhatIf(request.Like));
		return request;
	}

	internal static string KindOfSection(string section)
	{
		string s = section ?? string.Empty;
		int end = s.Length;
		while (end > 0 && char.IsDigit(s[end - 1])) { end--; }
		if (end == s.Length) { return null; }
		string head = s.Substring(0, end);
		foreach (string kind in UnitKinds)
		{
			if (!head.EndsWith(kind, StringComparison.OrdinalIgnoreCase)) { continue; }
			string side = head.Substring(0, head.Length - kind.Length);
			if (side.Equals("Neutral", StringComparison.OrdinalIgnoreCase)) { return kind; }
			if (side.StartsWith("Taskforce", StringComparison.OrdinalIgnoreCase) && side.Length > 9 && side.Substring(9).All(char.IsDigit)) { return kind; }
		}
		return null;
	}

	private static string PlacedNation(ForceUnit placed, Dictionary<string, string> keys)
	{
		if (keys.TryGetValue("Nation", out string given) && given.Trim().Length > 0) { return given.Trim(); }
		if (placed == null) { return string.Empty; }
		string wanted = keys.TryGetValue("VariantReference", out string v) && v.Trim().Length > 0 ? v.Trim()
			: (keys.TryGetValue("SquadronReference", out string s) ? s.Trim() : string.Empty);
		ForceVariant match = placed.Variants.FirstOrDefault(x => x.Key.Equals(wanted, StringComparison.OrdinalIgnoreCase) && x.Nation.Length > 0)
			?? placed.Variants.FirstOrDefault(x => x.Nation.Length > 0);
		return (match != null) ? match.Nation : string.Empty;
	}

	// A bounded draw from an eligible list: at most `types` unit types, in
	// the order `order` gives their names, and the newest `variants` of each.
	internal static List<ForcePick> Capped(List<ForcePick> picks, int types, int variants, Func<string, string> order)
	{
		List<IGrouping<string, ForcePick>> byUnit = picks.GroupBy(p => p.Unit.Name, StringComparer.OrdinalIgnoreCase).ToList();
		IEnumerable<IGrouping<string, ForcePick>> kept = byUnit.OrderBy(g => order(g.Key), StringComparer.Ordinal);
		if (types > 0) { kept = kept.Take(types); }
		List<ForcePick> result = new List<ForcePick>();
		foreach (IGrouping<string, ForcePick> group in kept.OrderBy(g => g.Key.ToLowerInvariant(), StringComparer.Ordinal))
		{
			List<ForcePick> rows = group.ToList();
			result.AddRange((variants > 0 && rows.Count > variants) ? rows.Skip(rows.Count - variants) : rows);
		}
		return result;
	}

	// Capped, with the type cap shared evenly between the named sides, so a
	// small navy is not crowded out of a force by a large ally's long list.
	internal List<ForcePick> Shared(List<ForcePick> picks, IList<string> sides, int types, int variants, Func<string, string> order)
	{
		if (types <= 0 || sides == null || sides.Count < 2) { return Capped(picks, types, variants, order); }
		List<ForcePick> result = new List<ForcePick>();
		HashSet<string> taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (string side in sides)
		{
			HashSet<string> members = new HashSet<string>(Side(new[] { side }), StringComparer.OrdinalIgnoreCase);
			List<ForcePick> part = Capped(picks.Where(p => members.Contains(p.Variant.Nation) && !taken.Contains(p.Unit.Name)).ToList(), types / sides.Count, variants, order);
			foreach (ForcePick pick in part) { taken.Add(pick.Unit.Name); }
			result.AddRange(part);
		}
		int spare = types - taken.Count;
		if (spare > 0) { result.AddRange(Capped(picks.Where(p => !taken.Contains(p.Unit.Name)).ToList(), spare, variants, order)); }
		return result.OrderBy(p => p.Unit.Name.ToLowerInvariant(), StringComparer.Ordinal).ThenBy(p => Number(p.Variant.Key)).ThenBy(p => p.Variant.Key, StringComparer.Ordinal).ToList();
	}

	// The game's allowed-types list: type,variant divided by "|".
	internal static string Selectors(IEnumerable<ForcePick> picks)
	{
		return string.Join("|", picks.Select(p => p.Unit.Name + "," + p.Variant.Key));
	}

	// The year of a mission's [Environment] Date=year,month,day.
	internal static int MissionYear(string date, int fallback)
	{
		string first = (date ?? string.Empty).Split(',')[0].Trim();
		return (int.TryParse(first, out int year) && year > 0) ? year : fallback;
	}

	// ---- a mission: every section that asks is given the game's own keys

	internal const int MaxTypes = 24;

	internal const int MaxVariants = 2;

	private const int MaxSlotLines = 16;

	internal static string Value(IDictionary<string, string> keys, string name)
	{
		if (keys.TryGetValue(name, out string value))
		{
			return (value ?? string.Empty).Trim();
		}
		foreach (KeyValuePair<string, string> pair in keys)
		{
			if (pair.Key.Equals(name, StringComparison.OrdinalIgnoreCase))
			{
				return (pair.Value ?? string.Empty).Trim();
			}
		}
		return string.Empty;
	}

	internal static void Set(IDictionary<string, string> keys, string name, string value)
	{
		string existing = keys.Keys.FirstOrDefault(k => k.Equals(name, StringComparison.OrdinalIgnoreCase));
		keys[existing ?? name] = value;
	}

	// The whole of the work, on a mission's sections and a way to read the
	// loaded units (asked for only when a section wants it). Returns the log.
	internal static List<string> Apply(ForceRules rules, IDictionary<string, Dictionary<string, string>> mission, Func<List<ForceUnit>> readUnits, Random random)
	{
		List<string> log = new List<string>();
		List<string> asking = mission.Where(s => s.Value != null && Value(s.Value, ForceRules.KeyForce).Length > 0).Select(s => s.Key).ToList();
		if (asking.Count == 0)
		{
			return log;
		}
		List<ForceUnit> units = readUnits();
		Dictionary<string, string> environment = mission.FirstOrDefault(s => s.Key.Equals("Environment", StringComparison.OrdinalIgnoreCase)).Value;
		int missionYear = ForceRules.MissionYear((environment != null) ? Value(environment, "Date") : string.Empty, DateTime.UtcNow.Year);
		Dictionary<string, string> salt = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		string Order(string name)
		{
			if (!salt.TryGetValue(name, out string key))
			{
				key = random.Next().ToString("x8") + random.Next().ToString("x8");
				salt[name] = key;
			}
			return key;
		}
		int set = 0;
		foreach (string section in asking)
		{
			Dictionary<string, string> keys = mission[section];
			string note;
			if (Value(keys, "DynamicGenerationRoster").Length > 0)
			{
				note = "has a roster of its own, left alone";
			}
			else
			{
				ForceRequest request = rules.Request(units, section, keys, missionYear, out string why);
				if (request == null)
				{
					note = "left as it is: " + why;
				}
				else
				{
					List<ForcePick> all = rules.Eligible(units, request);
					if (all.Count == 0)
					{
						note = "left as it is: nothing loaded fits (" + Describe(request) + ")";
					}
					else
					{
						salt.Clear();
						List<ForcePick> picks = rules.Shared(all, request.Sides, MaxTypes, MaxVariants, Order);
						Set(keys, "DynamicGenerationSlot", "True");
						Set(keys, "DynamicGenerationAllowedTypes", ForceRules.Selectors(picks));
						set++;
						note = picks.Select(p => p.Unit.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() + " of "
							+ all.Select(p => p.Unit.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() + " type(s) (" + Describe(request) + ")";
					}
				}
			}
			if (log.Count < MaxSlotLines)
			{
				log.Add(section + ": " + note);
			}
		}
		log.Insert(0, set + " of " + asking.Count + " slot(s) set from " + units.Count + " unit(s) loaded, year " + missionYear + "; "
			+ units.Count(rules.WhatIf) + " alternate-history or never-built unit(s) drawn only where a slot asks");
		return log;
	}

	internal static string Describe(ForceRequest request)
	{
		return string.Join("|", request.Groups) + (request.Like != null ? " like " + request.Like.Name : string.Empty) + "; "
			+ (request.Nations.Count > 0 ? string.Join(",", request.Nations) : "any nation") + "; " + request.Year
			+ (request.Loadout.Length > 0 ? "; " + request.Loadout : string.Empty) + (request.WhatIf ? "; what-if units too" : string.Empty);
	}
}
