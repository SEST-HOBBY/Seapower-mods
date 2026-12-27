using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using SeaPower;

namespace Sest.RuntimeFixes;

// UNREP handoff, default on (owner, 18-19 Dec 2026, after AGM-114's message
// about [CT] UNREP, Workshop 3817593145, and since 27 Dec 2026 its separate
// [CT] UNREP Beta, 3864104394: MNO stands down where [CT] UNREP
// covers a ship, so a player running both has one supply system, not two).
//
// MNO's SEST Replenishment At Sea turns on the game's own supply system on
// the stock replenishment ships: a [SupplySystem1] in MNO's copy of the unit
// file (vanilla has it commented out) with a load speed, a range, receivers
// and speed limits, so the game tops up nearby ships by itself. [CT] UNREP
// fits out the same stock ships through the game's own #!extend files: an
// ammunition point pool, cargo fuel and, on Sacramento, Kilauea and Boris
// Chilikin, [SupplySystemN] sections it uses as cargo holds, with no load
// speed (its own queues, hoses and VERTREP move the goods). The game reads
// #!extend files before the unit file and keeps the first value of a key,
// so [CT] UNREP's values already win where both write one, but MNO's other
// supply keys stay in the merged file: on Sacramento they would turn
// [CT] UNREP's cargo hold into an automatic supply system again, and on
// Kazbek, the T2 oiler and Delvar MNO's whole block would run beside
// [CT] UNREP's.
//
// While [CT] UNREP is enabled in the Mod Manager, a prefix on the game's
// supply loader looks at each unit as it loads. If the unit file is MNO's and
// [CT] UNREP's own #!extend files make the ship a supplier, the keys MNO's
// file writes in its supply sections and [CT] UNREP's files do not are taken
// out of the merged file (a section of MNO's that [CT] UNREP does not use goes
// whole), through the game's own IniHandler.RemoveKey/RemoveSection, before
// the game builds the supply systems. The ship then loads with exactly the
// supply sections [CT] UNREP gives it on a game without MNO. Everything else
// stays: MNO's other keys on the hull, its reload flags on receiving ships and
// every ship [CT] UNREP only receives on. A supply system a mission gives a
// unit (SupplySystem1_SystemName) is the mission author's, as before.
//
// MNO's eight modern supply ships, which [CT] UNREP does not fit out, carry
// MNO's own fittings in [CT] UNREP's format (vessels_overwrite/
// <unit>_UNREP_SEST.ini: cargo fuel, stores, ammunition pools; no cargo hold).
// They count as [CT] UNREP's side, so while its code runs those ships drop
// MNO's supply sections like the stock ones and supply through [CT] UNREP
// alone. The game ignores the fittings' sections, so without [CT] UNREP they
// change nothing.
//
// Ticked is not enough: [CT] UNREP 0.2.20 is built for 0.9.3-261116 and
// refuses to start on 261216b (Keel: Seapower-Scripts module ID mismatch),
// while the game still merges its #!extend files. Without its code the cargo
// holds it writes move nothing, so MNO's keys are what keep those ships
// supplying. The prefix therefore hands a ship over only while [CT] UNREP's
// code runs, which it takes from Harmony: a patch whose method comes from an
// assembly loaded out of [CT] UNREP's Workshop folder (checked again at most
// every 30 seconds until one is found, once per session after that).
//
// UnrepHandoff=0 in [Runtime] keeps MNO's sections always. UnrepHandoffShips
// limits it to the listed unit ids (blank: every ship [CT] UNREP supplies).
//
// Native path (0.9.3-261130 d3efd98f and 261216 adc9a567, checked by
// UnrepHandoffTests): every unit loader runs ObjectBaseLoader.LoadCommonData,
// which calls ObjectBaseLoader.LoadSupplySystems(ObjectBase,
// ObjectBaseParameters, IniHandler ini) once per unit; it reads
// [SupplySystems] NumberOfSupplySystems and each [SupplySystemN] from ini and
// is the only place they become SupplySystem objects. ini is the game's cached
// merged file (IniHandler.getFilePath() = the unit file the game chose;
// IniHandler.GetModifierFilePaths lists the #!extend files merged into it).
// Binding is checked by reflection first; on a mismatch nothing is patched,
// MNO's sections stay and one log line says so. A file of either mod that uses
// #!repeat, #!copy or #!alias is left alone. Any fault turns the handoff off
// for the session and lets the game load the file as it is. Known limits: the
// change holds for the session's cached file, so a mission editor save of
// that ship would write what was loaded; a save made before [CT] UNREP was
// enabled rebuilds MNO's supply system from SupplySystem1_SystemName until the
// mission is started again.
internal static class UnrepHandoff
{
	private const string HarmonyId = "io.github.sest-hobby.unrep-handoff";

	private static bool active;

	private static string mnoRoot = string.Empty;

	private static List<string> unrepFolders = new List<string>();

	private static HashSet<string> ships = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

	// The game's own end-of-line comment marks (IniHandler.commentsSeparators).
	private static string[] separators = UnrepHandoffRules.DefaultSeparators;

	// Unit file path -> its own keys and [CT] UNREP's for it (null: not a
	// [CT] UNREP supplier in MNO's file, or a file left alone). The files do not
	// change in a session; the merged file is looked at on every load, since the
	// game may read a unit file again.
	private static readonly Dictionary<string, Files> files = new Dictionary<string, Files>(StringComparer.OrdinalIgnoreCase);

	private static readonly HashSet<string> logged = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

	// [CT] UNREP's code seen running (a Harmony patch from its folder); until
	// then the next look is due at nextLook.
	private static bool running;

	private static DateTime nextLook = DateTime.MinValue;

	private static bool waitLogged;

	private sealed class Files
	{
		internal Dictionary<string, HashSet<string>> Mno;

		internal Dictionary<string, HashSet<string>> Unrep;
	}

	internal static void Start(Assembly game, string option, string shipsOption, string usersettingsPath, string packRoot)
	{
		try
		{
			UnrepHandoffRules.Mode mode = UnrepHandoffRules.ParseMode(option);
			List<string> folders = mode != UnrepHandoffRules.Mode.Off && File.Exists(usersettingsPath)
				? UnrepHandoffRules.UnrepFolders(File.ReadAllLines(usersettingsPath))
				: new List<string>();
			UnrepHandoffRules.Decision decision = UnrepHandoffRules.Decide(mode, folders.Count > 0);
			if (!decision.Active)
			{
				Api.Log("UNREP handoff " + decision.Reason);
				return;
			}
			string missing = Bind(game);
			if (missing != null)
			{
				Api.Log("UNREP handoff not installed: " + missing + " not as reviewed; MNO's supply ships keep their own supply system");
				return;
			}
			separators = GameSeparators(game);
			unrepFolders = folders;
			mnoRoot = packRoot ?? string.Empty;
			ships = UnrepHandoffRules.ParseShips(shipsOption);
			files.Clear();
			logged.Clear();
			running = false;
			nextLook = DateTime.MinValue;
			waitLogged = false;
			Api.Hooks(LoaderMethod(game), typeof(UnrepHandoff), "BeforeLoadSupply", null, HarmonyId);
			active = true;
			Api.Log("UNREP handoff on (" + string.Join(", ", folders) + "): " + decision.Reason + (ships.Count == 0 ? "" : " (only " + string.Join(", ", ships) + ")"));
		}
		catch (Exception error)
		{
			active = false;
			Api.LogFailure("UNREP handoff not installed", error);
		}
	}

	internal static MethodInfo LoaderMethod(Assembly game)
	{
		return Api.Method(Api.Type(game, "SeaPower.ObjectBaseLoader"), "LoadSupplySystems", typeof(void),
			Api.Type(game, "SeaPower.ObjectBase"), Api.Type(game, "SeaPower.ObjectBaseParameters"), Api.Type(game, "SeaPower.IniHandler"));
	}

	// Null when the game has what the prefix needs; otherwise what is missing.
	internal static string Bind(Assembly game)
	{
		try
		{
			MethodInfo method = LoaderMethod(game);
			if (!method.IsStatic)
			{
				return "ObjectBaseLoader.LoadSupplySystems (not static)";
			}
			ParameterInfo[] parameters = method.GetParameters();
			if (parameters.Length != 3 || parameters[1].Name != "obp" || parameters[2].Name != "ini")
			{
				return "ObjectBaseLoader.LoadSupplySystems parameters obp, ini";
			}
			Type obp = Api.Type(game, "SeaPower.ObjectBaseParameters");
			FieldInfo name = obp.GetField("_objectIniName", Api.All);
			if (name == null || name.FieldType != typeof(string) || name.IsStatic)
			{
				return "ObjectBaseParameters._objectIniName";
			}
			Type ini = Api.Type(game, "SeaPower.IniHandler");
			BindingFlags instance = BindingFlags.Instance | BindingFlags.Public;
			if (ini.GetMethod("getFilePath", instance, null, Type.EmptyTypes, null)?.ReturnType != typeof(string))
			{
				return "IniHandler.getFilePath()";
			}
			if (ini.GetMethod("getNamesOfAllSections", instance, null, Type.EmptyTypes, null)?.ReturnType != typeof(List<string>))
			{
				return "IniHandler.getNamesOfAllSections()";
			}
			if (ini.GetMethod("GetAllKeysOfSection", instance, null, new[] { typeof(string) }, null)?.ReturnType != typeof(List<string>))
			{
				return "IniHandler.GetAllKeysOfSection(string)";
			}
			if (ini.GetMethod("RemoveKey", instance, null, new[] { typeof(string), typeof(string) }, null) == null)
			{
				return "IniHandler.RemoveKey(string, string)";
			}
			if (ini.GetMethod("RemoveSection", instance, null, new[] { typeof(string) }, null) == null)
			{
				return "IniHandler.RemoveSection(string)";
			}
			Type list = typeof(IReadOnlyList<string>).MakeByRefType();
			if (ini.GetMethod("GetModifierFilePaths", BindingFlags.Static | BindingFlags.Public, null, new[] { typeof(string), list, list }, null) == null)
			{
				return "IniHandler.GetModifierFilePaths(string, out, out)";
			}
			return null;
		}
		catch (Exception error)
		{
			return error is MissingMethodException ? "ObjectBaseLoader.LoadSupplySystems" : (error is MissingMemberException ? error.Message : error.GetType().Name);
		}
	}

	// Harmony prefix: always lets the game's loader run; before it does, takes
	// MNO's supply keys out of a [CT] UNREP supplier's merged file.
	private static bool BeforeLoadSupply(ObjectBaseParameters obp, IniHandler ini)
	{
		if (!active || ini == null)
		{
			return true;
		}
		try
		{
			string unit = obp?._objectIniName;
			if (!UnrepHandoffRules.Listed(unit, ships))
			{
				return true;
			}
			string path = ini.getFilePath();
			if (string.IsNullOrEmpty(path))
			{
				return true;
			}
			if (!files.TryGetValue(path, out Files found))
			{
				found = Read(unit, path);
				files[path] = found;
			}
			if (found == null)
			{
				return true;
			}
			if (!UnrepRunning())
			{
				if (!waitLogged)
				{
					waitLogged = true;
					Api.Log("UNREP handoff waiting: [CT] UNREP is enabled but its code is not running in this game (no patch from its folder), so " + unit + " and the other ships it fits out keep MNO's supply keys");
				}
				return true;
			}
			Dictionary<string, List<string>> merged = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
			foreach (string section in ini.getNamesOfAllSections())
			{
				if (UnrepHandoffRules.IsSupplySection(section))
				{
					merged[section] = ini.GetAllKeysOfSection(section);
				}
			}
			List<UnrepHandoffRules.Removal> removals = UnrepHandoffRules.Plan(found.Mno, found.Unrep, merged);
			if (removals.Count > 0)
			{
				UnrepHandoffRules.Apply(removals, ini.RemoveKey, ini.RemoveSection);
			}
			if (logged.Add(path))
			{
				Api.Log("UNREP handoff: " + unit + (removals.Count > 0
					? " takes [CT] UNREP's supply sections; MNO's left out: " + string.Join(", ", removals)
					: " already has [CT] UNREP's supply sections only"));
			}
			return true;
		}
		catch (Exception error)
		{
			active = false;
			Api.LogFailure("UNREP handoff off for this session", error);
			return true;
		}
	}

	private static bool UnrepRunning()
	{
		if (running)
		{
			return true;
		}
		DateTime now = DateTime.UtcNow;
		if (now < nextLook)
		{
			return false;
		}
		nextLook = now.AddSeconds(30);
		running = UnrepCodeRunning(unrepFolders);
		return running;
	}

	// True when a Harmony patch in the game comes from an assembly loaded out
	// of one of these folders (Keel and Anchor Chain load a mod's DLL from its
	// Workshop folder).
	internal static bool UnrepCodeRunning(IList<string> folders)
	{
		foreach (PatchCensus.Entry entry in PatchCensus.Collect())
		{
			if (UnrepHandoffRules.InFolderNamed(entry.Location, folders))
			{
				return true;
			}
		}
		return false;
	}

	// MNO's own keys and [CT] UNREP's for a unit file, or null when the file is
	// not MNO's, [CT] UNREP does not make the ship a supplier, or a file uses
	// a directive only the game resolves.
	private static Files Read(string unit, string path)
	{
		// MNO steps aside only from its own file: a unit file from vanilla or
		// another mod is left as [CT] UNREP's author met it.
		if (string.IsNullOrEmpty(mnoRoot) || !UnrepHandoffRules.UnderRoot(Path.GetFullPath(path), Path.GetFullPath(mnoRoot)))
		{
			return null;
		}
		IniHandler.GetModifierFilePaths(path, out IReadOnlyList<string> extendFiles, out IReadOnlyList<string> _);
		Dictionary<string, HashSet<string>> unrep = null;
		string root = Path.GetFullPath(mnoRoot);
		foreach (string file in extendFiles)
		{
			// [CT] UNREP's own files, and MNO's fittings in its format for the
			// eight modern supply ships it does not fit out.
			if (!UnrepHandoffRules.UnrepSide(Path.GetFullPath(file), unrepFolders, root))
			{
				continue;
			}
			Dictionary<string, HashSet<string>> own = UnrepHandoffRules.OwnKeys(File.ReadAllLines(file), separators);
			if (own == null)
			{
				Api.Log("UNREP handoff: " + unit + " left as it is (" + Path.GetFileName(file) + " uses #!repeat, #!copy or #!alias)");
				return null;
			}
			unrep = Merge(unrep, own);
		}
		if (!UnrepHandoffRules.IsSupplier(unrep))
		{
			return null;
		}
		Dictionary<string, HashSet<string>> mno = UnrepHandoffRules.OwnKeys(File.ReadAllLines(path), separators);
		if (mno == null)
		{
			Api.Log("UNREP handoff: " + unit + " left as it is (MNO's file uses #!repeat, #!copy or #!alias)");
			return null;
		}
		return new Files { Mno = mno, Unrep = unrep };
	}

	// The build's comment marks, so a file is read as this build reads it;
	// the 261130 set if the field cannot be read.
	internal static string[] GameSeparators(Assembly game)
	{
		try
		{
			if (Api.Type(game, "SeaPower.IniHandler").GetField("commentsSeparators", BindingFlags.Static | BindingFlags.NonPublic)?.GetValue(null) is string[] marks && marks.Length > 0)
			{
				return marks;
			}
		}
		catch (Exception)
		{
		}
		return UnrepHandoffRules.DefaultSeparators;
	}

	private static Dictionary<string, HashSet<string>> Merge(Dictionary<string, HashSet<string>> into, Dictionary<string, HashSet<string>> from)
	{
		into ??= new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
		foreach (KeyValuePair<string, HashSet<string>> section in from)
		{
			if (!into.TryGetValue(section.Key, out HashSet<string> keys))
			{
				into[section.Key] = keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			}
			keys.UnionWith(section.Value);
		}
		return into;
	}
}
