using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using SeaPower;

namespace Sest.RuntimeFixes;

// UNREP handoff, default on (owner, 18 Dec 2026, after AGM-114's message about
// [CT] UNREP, Workshop 3817593145: MNO should stand down where [CT] UNREP
// covers a ship, so a player running both has one supply system, not two).
//
// MNO's SEST Replenishment At Sea turns on the game's own supply system on the
// stock replenishment ships (a [SupplySystem1] block that vanilla ships
// commented out). [CT] UNREP fits out the same stock ships with its own
// inventories, queues, hoses and VERTREP. While [CT] UNREP is enabled in the
// Mod Manager, MNO skips its supply block on the ships in UnrepHandoffShips
// as each one loads, so those hulls come up as the game ships them and
// [CT] UNREP is their only supply system. Nothing else on the hull changes:
// MNO's reload flags on receiving ships, its eight modern supply ships and
// every other supplier keep working as before. A supply system that a mission
// file gives a unit (SupplySystem1_SystemName in the mission) is the mission
// author's and is applied after loading as usual.
//
// UnrepHandoff=0 in [Runtime] keeps MNO's supply on those ships always;
// UnrepHandoff=force skips it even without [CT] UNREP (to see the hulls as
// [CT] UNREP expects them). UnrepHandoffShips overrides the ship list.
//
// Native path (0.9.3-261130 d3efd98f, checked by UnrepHandoffTests): every
// unit loader (VesselLoader and the others) runs ObjectBaseLoader.LoadCommonData,
// which calls ObjectBaseLoader.LoadSupplySystems(ObjectBase,
// ObjectBaseParameters, IniHandler) once per unit, after its weapons and hit
// zones; it is the only place a unit file's [SupplySystemN] becomes a
// SupplySystem. A prefix returns false for a listed ship, which leaves that
// unit exactly as if its file had no supply block (vanilla's state).
// _objectIniName is set from the unit's simple parameters before the loader
// runs. Binding is checked by reflection first; on a mismatch nothing is
// patched, MNO's supply stays on, and one log line says so. Any fault in the
// prefix turns the handoff off for the session and lets the game load the
// block. Known limit: a save made while MNO's supply was on carries
// SupplySystem1_SystemName for that ship, and the game rebuilds it from the
// save; start the mission again to hand the ship over.
internal static class UnrepHandoff
{
	private const string HarmonyId = "io.github.sest-hobby.unrep-handoff";

	private static bool active;

	private static HashSet<string> ships = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

	private static readonly HashSet<string> logged = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

	internal static void Start(Assembly game, string option, string shipsOption, string usersettingsPath)
	{
		try
		{
			UnrepHandoffRules.Mode mode = UnrepHandoffRules.ParseMode(option);
			bool unrepEnabled = mode != UnrepHandoffRules.Mode.Off && File.Exists(usersettingsPath)
				&& UnrepHandoffRules.WorkshopItemEnabled(File.ReadAllLines(usersettingsPath), UnrepHandoffRules.UnrepWorkshopId);
			UnrepHandoffRules.Decision decision = UnrepHandoffRules.Decide(mode, unrepEnabled);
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
			ships = UnrepHandoffRules.ParseShips(shipsOption);
			Api.Hooks(LoaderMethod(game), typeof(UnrepHandoff), "BeforeLoadSupply", null, HarmonyId);
			active = true;
			Api.Log("UNREP handoff on: " + decision.Reason + " (" + string.Join(", ", ships) + ")");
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
			if (parameters.Length != 3 || parameters[1].Name != "obp")
			{
				return "ObjectBaseLoader.LoadSupplySystems parameter obp";
			}
			FieldInfo name = Api.Type(game, "SeaPower.ObjectBaseParameters").GetField("_objectIniName", Api.All);
			if (name == null || name.FieldType != typeof(string) || name.IsStatic)
			{
				return "ObjectBaseParameters._objectIniName";
			}
			return null;
		}
		catch (Exception error)
		{
			return error is MissingMethodException ? "ObjectBaseLoader.LoadSupplySystems" : (error is MissingMemberException ? error.Message : error.GetType().Name);
		}
	}

	// Harmony prefix: false skips the game's loader for this unit only.
	private static bool BeforeLoadSupply(ObjectBaseParameters obp)
	{
		if (!active)
		{
			return true;
		}
		try
		{
			string id = obp?._objectIniName;
			if (!UnrepHandoffRules.StandsDown(id, ships))
			{
				return true;
			}
			if (logged.Add(id))
			{
				Api.Log("UNREP handoff: " + id + " loads without MNO's supply block");
			}
			return false;
		}
		catch (Exception error)
		{
			active = false;
			Api.LogFailure("UNREP handoff off for this session", error);
			return true;
		}
	}
}
