using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Sest.RuntimeFixes;

// Generated forces at mission start, default on. GeneratedForcesRules.cs has
// the why and the logic; the rules are data (GeneratedForcesData.g.cs).
//
// A prefix on the game's DynamicUnitGeneration.ApplyStandalone, which every
// mission start that is not a saved game passes through before any unit is
// created. For each unit section of the mission that carries
// DynamicGenerationMnoForce it works out, from the units loaded at that
// moment (the game's own unit table, the one its generator draws from), which
// of them fit the request, and writes the game's own keys:
//
//   DynamicGenerationSlot=True
//   DynamicGenerationAllowedTypes=<type,variant|...>
//
// The game's generator then draws as it always does. So a mission MNO built
// months ago draws from a ship its author published yesterday, a mission
// made in the editor needs one line in a unit's Campaign Values box, and no
// list of file names has to be kept by hand.
//
// The list is a new draw of at most ForceRules.MaxTypes unit types every start (the
// game tests every loaded unit against every entry, and a force of six needs
// no more), shared between the sides a request names. A slot with a roster
// file of its own (DynamicGenerationRoster) belongs to its author and is
// left alone; so is a slot nothing fits, which then keeps whatever list its
// mission file gave it. Each unit also brings the path of the file the game
// read for it, where the game keeps one, so that the rules can tell a unit of
// an alternate-history mod by the folder it lies in (ForceRules.WhatIf).
// Binds on its own and fails closed with one log line;
// GeneratedForces=0 in [Runtime] turns it off, and missions then draw from
// the lists written into them when they were built.
internal static class GeneratedForces
{
	internal const string HarmonyId = "io.github.sest-hobby.generated-forces";

	private static ForceRules rules;

	private static MethodInfo getData;

	private static MethodInfo providerInstance;

	private static MethodInfo providerStart;

	private static MethodInfo providerUnits;

	private static FieldInfo objectType, hiddenIn, isCivilian, displacement, defaultNation, variants, unitRoles, loadouts;

	// Optional: the unit's own file reader and the path it opened. Without
	// them a unit is told from an alternate-history mod by its name alone.
	private static FieldInfo unitIni, iniPath;

	private static PropertyInfo isLoadoutUnit, variantNation, variantEntry, variantExit;

	internal static MethodInfo Target(Assembly game)
	{
		Type generation = Named(game, "DynamicUnitGeneration");
		MethodInfo[] found = generation.GetMethods(Api.All).Where(m => m.Name == "ApplyStandalone" && m.IsStatic).ToArray();
		if (found.Length != 1 || found[0].GetParameters().Length == 0 || found[0].GetParameters()[0].Name != "missionIni"
			|| found[0].GetParameters()[0].ParameterType.FullName != "SeaPower.IniHandler")
		{
			throw new MissingMethodException(generation.FullName, "static ApplyStandalone(IniHandler missionIni, ...)");
		}
		return found[0];
	}

	internal static Type Named(Assembly game, string name)
	{
		Type[] types;
		try
		{
			types = game.GetTypes();
		}
		catch (ReflectionTypeLoadException partial)
		{
			types = partial.Types.Where(t => t != null).ToArray();
		}
		Type[] found = types.Where(t => t.Name == name && !t.IsNested).ToArray();
		if (found.Length != 1)
		{
			throw new MissingMemberException(name + " (" + found.Length + " found)");
		}
		return found[0];
	}

	internal static void Bind(Assembly game)
	{
		Type ini = Api.Type(game, "SeaPower.IniHandler");
		getData = Api.Method(ini, "get_Data", typeof(Dictionary<string, Dictionary<string, string>>));
		Type provider = Named(game, "UnitMetadataProvider");
		PropertyInfo instance = provider.GetProperty("Instance", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.FlattenHierarchy);
		providerInstance = (instance != null) ? instance.GetGetMethod(nonPublic: true) : null;
		providerStart = provider.GetMethod("Start", Api.All, null, System.Type.EmptyTypes, null);
		PropertyInfo units = provider.GetProperty("UnitData", Api.All);
		providerUnits = (units != null) ? units.GetGetMethod(nonPublic: true) : null;
		if (providerInstance == null || providerStart == null || providerUnits == null || !typeof(IEnumerable).IsAssignableFrom(providerUnits.ReturnType))
		{
			throw new MissingMemberException("UnitMetadataProvider.Instance / Start / UnitData");
		}
		Type sop = Named(game, "SimpleObjectParameters");
		objectType = Field(sop, "_objectType");
		hiddenIn = Field(sop, "_hiddenIn");
		isCivilian = Field(sop, "_isCivilian");
		displacement = Field(sop, "_displacement");
		defaultNation = Field(sop, "_defaultNation");
		variants = Field(sop, "_variants");
		unitRoles = Field(sop, "_unitRoles");
		loadouts = Field(sop, "_loadouts");
		isLoadoutUnit = Property(sop, "IsLoadoutUnit");
		if (!typeof(IDictionary).IsAssignableFrom(variants.FieldType) || !typeof(IDictionary).IsAssignableFrom(loadouts.FieldType)
			|| !typeof(IEnumerable).IsAssignableFrom(unitRoles.FieldType) || !typeof(IEnumerable).IsAssignableFrom(hiddenIn.FieldType))
		{
			throw new MissingFieldException("SimpleObjectParameters", "_variants / _loadouts / _unitRoles / _hiddenIn shape");
		}
		Type variant = variants.FieldType.GetGenericArguments()[1];
		variantNation = Property(variant, "Nation");
		variantEntry = Property(variant, "ServiceEntryYear");
		variantExit = Property(variant, "ServiceExitYear");
		unitIni = sop.GetField("_ini", Api.All);
		iniPath = ini.GetField("_filePath", Api.All);
		if (unitIni == null || iniPath == null || iniPath.FieldType != typeof(string) || !ini.IsAssignableFrom(unitIni.FieldType))
		{
			unitIni = null;
			iniPath = null;
		}
	}

	internal static bool ReadsPaths => unitIni != null && iniPath != null;

	private static FieldInfo Field(Type type, string name)
	{
		return type.GetField(name, Api.All) ?? throw new MissingFieldException(type.FullName, name);
	}

	private static PropertyInfo Property(Type type, string name)
	{
		return type.GetProperty(name, Api.All) ?? throw new MissingMemberException(type.FullName, name);
	}

	internal static void Start(Assembly game, bool enabled)
	{
		if (!enabled)
		{
			Api.Log("generated forces off (GeneratedForces=0): missions draw from the lists written into them");
			return;
		}
		try
		{
			rules = GeneratedForcesData.Rules();
			Bind(game);
			Api.Hooks(Target(game), typeof(GeneratedForces), "Before", null, HarmonyId);
			Api.Log("generated forces installed (" + GeneratedForcesData.Format + ", " + GeneratedForcesData.RulesSha256.Substring(0, 8) + "): "
				+ rules.Groups.Length + " force groups, " + rules.Sides.Length + " sides, " + rules.WhatIfMods.Length
				+ " alternate-history mod(s) told by " + (ReadsPaths ? "name and folder" : "name") + "; a unit with " + ForceRules.KeyForce
				+ " in its Campaign Values is drawn afresh at every start from the units loaded");
		}
		catch (Exception error)
		{
			rules = null;
			Api.LogFailure("generated forces not installed; missions draw from the lists written into them", error);
		}
	}

	// Never stops the game's own generation: whatever happens here, the
	// mission file is at worst left as it was read.
	private static void Before(object missionIni)
	{
		try
		{
			if (rules == null || missionIni == null)
			{
				return;
			}
			Dictionary<string, Dictionary<string, string>> data = getData.Invoke(missionIni, null) as Dictionary<string, Dictionary<string, string>>;
			if (data == null)
			{
				return;
			}
			List<string> lines = ForceRules.Apply(rules, data, ReadUnits, new Random(Guid.NewGuid().GetHashCode()));
			foreach (string line in lines)
			{
				Api.Log("generated forces: " + line);
			}
		}
		catch (Exception error)
		{
			Api.LogFailure("generated forces: this mission keeps the lists written into it", error);
		}
	}

	// The game's unit table as plain units: the same entries, and the same
	// tests, as the game's own catalogue roster (LoadCatalogRoster).
	private static List<ForceUnit> ReadUnits()
	{
		object provider = providerInstance.Invoke(null, null);
		providerStart.Invoke(provider, null);
		List<ForceUnit> result = new List<ForceUnit>();
		FieldInfo keyFolder = null, keyName = null, valueUnit = null;
		PropertyInfo entryKey = null, entryValue = null;
		foreach (object entry in (IEnumerable)providerUnits.Invoke(provider, null))
		{
			if (entryKey == null)
			{
				entryKey = entry.GetType().GetProperty("Key");
				entryValue = entry.GetType().GetProperty("Value");
				keyFolder = entryKey.PropertyType.GetField("Item1");
				keyName = entryKey.PropertyType.GetField("Item2");
				valueUnit = entryValue.PropertyType.GetField("Item2");
			}
			object key = entryKey.GetValue(entry, null);
			string folder = keyFolder.GetValue(key) as string ?? string.Empty;
			object unit = valueUnit.GetValue(entryValue.GetValue(entry, null));
			if (unit == null || (!folder.Equals("vessels", StringComparison.OrdinalIgnoreCase) && !folder.Equals("aircraft", StringComparison.OrdinalIgnoreCase)))
			{
				continue;
			}
			ForceUnit read = Read(keyName.GetValue(key) as string, unit);
			if (read != null)
			{
				result.Add(read);
			}
		}
		return result;
	}

	internal static ForceUnit Read(string name, object unit)
	{
		string kind = Convert.ToString(objectType.GetValue(unit));
		if (string.IsNullOrEmpty(name) || !ForceRules.UnitKinds.Contains(kind) || (bool)isLoadoutUnit.GetValue(unit, null))
		{
			return null;
		}
		IDictionary rows = variants.GetValue(unit) as IDictionary;
		if (rows == null || rows.Count == 0)
		{
			return null;
		}
		ForceUnit read = new ForceUnit { Name = name, Kind = kind, Civilian = (bool)isCivilian.GetValue(unit), Displacement = Convert.ToDouble(displacement.GetValue(unit)) };
		object file = (unitIni != null) ? unitIni.GetValue(unit) : null;
		read.Path = (file != null) ? (iniPath.GetValue(file) as string ?? string.Empty) : string.Empty;
		foreach (object where in (IEnumerable)hiddenIn.GetValue(unit) ?? new object[0])
		{
			read.Hidden |= Convert.ToString(where) == "MissionEditor";
		}
		foreach (object role in (IEnumerable)unitRoles.GetValue(unit) ?? new object[0])
		{
			read.Roles.Add(Convert.ToString(role));
		}
		IDictionary fits = loadouts.GetValue(unit) as IDictionary;
		foreach (object fit in (fits != null) ? fits.Keys : (ICollection)new object[0])
		{
			read.Loadouts.Add(Convert.ToString(fit));
		}
		string home = defaultNation.GetValue(unit) as string ?? string.Empty;
		bool named = rows.Keys.Cast<object>().Any(k => !"Default".Equals(Convert.ToString(k), StringComparison.OrdinalIgnoreCase));
		foreach (DictionaryEntry row in rows)
		{
			string key = Convert.ToString(row.Key);
			if (named && "Default".Equals(key, StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}
			string nation = variantNation.GetValue(row.Value, null) as string;
			read.Variants.Add(new ForceVariant(key, string.IsNullOrWhiteSpace(nation) ? home : nation.Trim(),
				Convert.ToInt32(variantEntry.GetValue(row.Value, null)), Convert.ToInt32(variantExit.GetValue(row.Value, null))));
		}
		return read;
	}
}
