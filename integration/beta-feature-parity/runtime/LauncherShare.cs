using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using SeaPower;
using SeapowerUI.ViewModels;

namespace Sest.RuntimeFixes;

// Vertical launchers that are one launcher under several names take each
// other's missiles (owner, 1 Jan 2027: "broad flexibility or swappability",
// for the campaigns, scenarios and the mission editor). LauncherShareRules.cs
// has the why and the table.
//
// 1. The list. The mission editor, the game's Task Force campaigns, the
//    encyclopedia and Dynamic Campaign Mod (GCO) all ask one list of the
//    game's, UnitMetadataProvider.BuildLauncherCompatibleAmmo. It is widened
//    once, as it is made, so the four agree.
// 2. The ship. A missile that must be guided all the way (a semi-active or a
//    radio commanded one) is only offered on a ship with the fire control for
//    that kind of target.
// 3. One launcher alone. The game's editor pools launchers that take their
//    missiles straight from the cells only when there are two or more; a ship
//    with one such launcher could not change it at all. Now one is enough.
// 4. The battle. Cells keep the sensors their author tied to them (the
//    Tomahawk cells of U.S. Navy 2027 have only a stand-in for GPS, the SM-2
//    cells the illuminators). A swapped cell borrows the sensors of a launcher
//    of the same ship that carries that kind of missile as built, and a sensor
//    never guides a kind it does not serve as built.
//
// 5. The uplink. The game offers a missile that is steered by data link only on
//    a ship with a sensor marked DatalinkGuidance. U.S. Navy 2027's destroyers
//    fire SM-2 and SM-6 through an Aegis link without that mark, so their
//    other cells were refused both. A ship whose author gave it such missiles,
//    in a launcher with sensors, can guide them.
//
// Ships as their authors made them are untouched: nothing here acts on a ship
// whose cells were not changed. Nothing is kept in a save. Every part fails
// closed with one log line. LauncherShare=0 in [Runtime] leaves it out.
internal static class LauncherShare
{
    private const string HarmonyId = "io.github.sest-hobby.launcher-share";
    private const string Retained = "launchers take what the game lets them take";

    private static Dictionary<string, HashSet<string>> added = new Dictionary<string, HashSet<string>>();
    private static Dictionary<string, Dictionary<string, int>> list;
    private static readonly Dictionary<string, bool> fireControl = new Dictionary<string, bool>();
    private static readonly Dictionary<string, bool> uplink = new Dictionary<string, bool>();
    private static FieldInfo cached, sop, fixedLoadout;
    private static bool stopped;

    internal static MethodInfo ListTarget() => Api.Method(typeof(UnitMetadataProvider), "BuildLauncherCompatibleAmmo", typeof(Dictionary<string, Dictionary<string, int>>));
    internal static MethodInfo PoolTarget() => Api.Method(typeof(MissionEditorStoresViewModel), "BuildLauncherPools", typeof(void));

    internal static MethodInfo UplinkTarget() => Api.Method(typeof(UnitMetadataProvider), "UnitHasDatalinkGuidanceFcr", typeof(bool), typeof(IniHandler));

    // Every member of the game this holds on to; throws when one is gone.
    internal static void Bind(out MethodInfo campaign, out MethodInfo editor, out MethodInfo cells, out MethodInfo magazine, out MethodInfo guide)
    {
        cached = Field(typeof(UnitMetadataProvider), "_launcherCompatibleAmmo", typeof(Dictionary<string, Dictionary<string, int>>));
        sop = Field(typeof(MissionEditorStoresViewModel), "_sop", typeof(SimpleObjectParameters));
        campaign = typeof(UnitMetadataProvider).GetMethods(Api.All).Single(m => m.Name == "GetCampaignCompatibleAmmo" && m.GetParameters().Length >= 2 && m.GetParameters()[1].ParameterType == typeof(IniHandler));
        editor = Api.Method(typeof(MissionEditorStoresViewModel), "GetCompatibleAmmo", typeof(IReadOnlyCollection<string>), typeof(string));
        cells = Api.Method(typeof(WeaponSystemLauncher), "ApplyLoadoutOverride", typeof(void), typeof(Dictionary<string, int>));
        magazine = Api.Method(typeof(WeaponMagazineSystem), "AddMagazineAmmoType", typeof(void), typeof(string), typeof(int), typeof(int));
        guide = Api.Method(typeof(SensorSystem), "CanGuideAmmo", typeof(bool), typeof(AmmunitionParameters));
    }

    internal static void Start(Assembly game)
    {
        try
        {
            Bind(out var campaign, out var editor, out var cells, out var magazine, out var guide);
            // The battle first: without it nothing more may be offered.
            Api.Hooks(cells, typeof(LauncherShare), nameof(BeforeCells), nameof(AfterCells), HarmonyId);
            Api.Hooks(magazine, typeof(LauncherShare), nameof(BeforeMagazine), nameof(AfterMagazine), HarmonyId);
            Api.Postfix(guide, typeof(LauncherShare), nameof(AfterCanGuide), HarmonyId);
            Api.Postfix(campaign, typeof(LauncherShare), nameof(AfterCampaignList), HarmonyId);
            Api.Postfix(editor, typeof(LauncherShare), nameof(AfterEditorList), HarmonyId);
            Api.Postfix(ListTarget(), typeof(LauncherShare), nameof(AfterList), HarmonyId);
            // A list made before this plugin started is made again.
            if (Singleton<UnitMetadataProvider>.InstanceExists()) cached.SetValue(Singleton<UnitMetadataProvider>.Instance, null);
            Api.Log("launcher share installed: a vertical launcher takes the missiles of the same launcher under its other names");
        }
        catch (Exception ex) { Stop(ex); return; }
        try { Api.Hooks(PoolTarget(), typeof(LauncherShare), null, null, HarmonyId, null, nameof(OneIsEnough)); }
        catch (Exception ex) { Api.LogFailure("launcher share: a ship's only launcher of its kind stays fixed, as in the game", ex); }
        try { Api.Postfix(UplinkTarget(), typeof(LauncherShare), nameof(AfterUplink), HarmonyId); }
        catch (Exception ex) { Api.LogFailure("launcher share: missiles steered by data link are offered only where the game offers them", ex); }
    }

    private static FieldInfo Field(Type type, string name, Type expected)
    {
        var f = type.GetField(name, Api.All);
        if (f == null || f.FieldType != expected) throw new MissingFieldException(type.FullName, name);
        return f;
    }

    private static void Stop(Exception ex)
    {
        if (stopped) return;
        stopped = true;
        Api.LogFailure("launcher share unavailable; " + Retained, ex);
    }

    // ---- the list

    internal static void AfterList(UnitMetadataProvider __instance, Dictionary<string, Dictionary<string, int>> __result)
    {
        if (stopped || __result == null || __result.Count == 0) return;
        try
        {
            var weapons = Utils.openVirtualIniFile("systems", "weapons", "weapons") ?? throw new InvalidOperationException("the game's weapons list could not be read");
            var data = __instance.AmmunitionData;
            lock (fireControl)
            {
                fireControl.Clear();
                uplink.Clear();
                added = LauncherShareRules.Widen(__result, CellsOf(weapons), missile => data.TryGetValue(missile, out var simple) ? simple.DisplayedName : null);
                list = __result;
            }
            Api.Log("launcher share: " + added.Count + " launchers take " + added.Values.Sum(a => a.Count) + " more missiles");
        }
        catch (Exception ex) { Stop(ex); }
    }

    private static Func<string, int> CellsOf(IniHandler weapons) => system => Math.Max(1, weapons.readValue(system, "NumberOfAttachments", 1, performLogging: false));

    internal static void AfterCampaignList(string __0, IniHandler __1, List<string> __result)
    {
        if (stopped || __result == null) return;
        try { if (added.TryGetValue(__0 ?? "", out var extra)) __result.RemoveAll(m => extra.Contains(m) && !Guided(m, __1)); }
        catch (Exception ex) { Stop(ex); }
    }

    internal static void AfterEditorList(MissionEditorStoresViewModel __instance, string __0, ref IReadOnlyCollection<string> __result)
    {
        if (stopped || __result == null || !added.TryGetValue(__0 ?? "", out var extra)) return;
        try
        {
            var ini = (sop.GetValue(__instance) as SimpleObjectParameters)?._ini;
            if (ini != null && __result.Any(extra.Contains)) __result = __result.Where(m => !extra.Contains(m) || Guided(m, ini)).ToList();
        }
        catch (Exception ex) { Stop(ex); }
    }

    // Whether the ship can guide a missile MNO added for it.
    internal static bool Guided(string missile, IniHandler ini)
    {
        string kind = KindOf(missile);
        if (kind == null || ini == null) return true;
        string key = ini.getFileName() + "|" + kind;
        lock (fireControl) if (fireControl.TryGetValue(key, out bool known)) return known;
        bool has = LauncherShareRules.HasFireControl(ini.getNamesOfAllSections(), (s, k) => ini.readValue(s, k, "", performLogging: false),
            m => KindOf(m.StartsWith("DateBased_", StringComparison.Ordinal) ? Utils.ResolveDateBasedAmmo(ini, m) : m), kind);
        lock (fireControl) fireControl[key] = has;
        return has;
    }

    // The game's answer stands when it is yes.
    internal static void AfterUplink(UnitMetadataProvider __instance, IniHandler __0, ref bool __result)
    {
        if (stopped || __result || __0 == null) return;
        try
        {
            string key = __0.getFilePath() ?? "";
            lock (fireControl) if (key.Length > 0 && uplink.TryGetValue(key, out bool known)) { __result = known; return; }
            bool has = LauncherShareRules.HasFireControl(__0.getNamesOfAllSections(), (s, k) => __0.readValue(s, k, "", performLogging: false),
                m => __instance.IsDatalinkMidcourseAmmo(m.StartsWith("DateBased_", StringComparison.Ordinal) ? Utils.ResolveDateBasedAmmo(__0, m) : m) ? "link" : null, "link");
            lock (fireControl) uplink[key] = has;
            __result = has;
        }
        catch (Exception ex) { Stop(ex); }
    }

    private static string KindOf(string missile) =>
        !string.IsNullOrEmpty(missile) && Singleton<UnitMetadataProvider>.Instance.AmmunitionData.TryGetValue(missile, out var a) ? Kind(a._targetType, a._guidanceType, a._midCourseCorrection) : null;

    // What a missile must be guided against by its ship all the way or on the
    // way; null for one that finds its own way.
    private static string Kind(Ammunition.Target target, AmmunitionParameters.GuidanceType guidance, AmmunitionParameters.MidCourseCorrection middle) =>
        guidance == AmmunitionParameters.GuidanceType.SemiActiveRadarHoming || middle == AmmunitionParameters.MidCourseCorrection.RadioCommand || middle == AmmunitionParameters.MidCourseCorrection.Datalink
            ? target.ToString() : null;
    private static string Kind(Ammunition a) => a?._ap == null ? null : Kind(a._ap._targetType, a._ap._guidanceType, a._ap._midCourseCorrection);

    // BuildLauncherPools: "if (sections.Count < 2)" becomes "< 1".
    internal static IEnumerable<CodeInstruction> OneIsEnough(IEnumerable<CodeInstruction> instructions)
    {
        var code = instructions.ToList();
        var at = Enumerable.Range(1, code.Count - 1).Where(i => code[i].opcode == OpCodes.Ldc_I4_2 && (code[i - 1].operand as MethodInfo)?.Name == "get_Count").ToList();
        if (at.Count != 1) throw new InvalidOperationException("BuildLauncherPools has " + at.Count + " places that ask for two launchers, not one");
        code[at[0]].opcode = OpCodes.Ldc_I4_1;
        return code;
    }

    // ---- the battle

    private sealed class AsBuilt
    {
        // Launcher -> the kinds it carries as built; its sensors as built.
        internal readonly Dictionary<WeaponSystem, HashSet<string>> Kinds = new Dictionary<WeaponSystem, HashSet<string>>();
        internal readonly Dictionary<WeaponSystem, (List<SensorSystem> Guide, List<SensorSystem> Search)> Sensors = new Dictionary<WeaponSystem, (List<SensorSystem>, List<SensorSystem>)>();
    }
    private sealed class Serves { internal readonly HashSet<string> Kinds = new HashSet<string>(); }

    private static readonly ConditionalWeakTable<ObjectBase, AsBuilt> ships = new ConditionalWeakTable<ObjectBase, AsBuilt>();
    private static readonly ConditionalWeakTable<SensorSystem, Serves> serves = new ConditionalWeakTable<SensorSystem, Serves>();
    private static bool anyBorrowed;

    private static bool Ship(WeaponSystem w) => w?._baseObject?._obp?._weaponSystems != null && (w._baseObject._type == ObjectBase.ObjectType.Vessel || w._baseObject._type == ObjectBase.ObjectType.Submarine);

    // The first change to any launcher of a ship: all of them are still as built.
    private static void Remember(WeaponSystem changed)
    {
        if (stopped || !Ship(changed) || ships.TryGetValue(changed._baseObject, out _)) return;
        var built = new AsBuilt();
        foreach (var w in changed._baseObject._obp._weaponSystems.OfType<WeaponSystemLauncher>())
        {
            if (w._vwp == null) continue;
            var kinds = new HashSet<string>();
            foreach (var a in Carried(w)) if (Kind(a) is string kind) kinds.Add(kind);
            built.Kinds[w] = kinds;
            built.Sensors[w] = (new List<SensorSystem>(w._vwp._associatedSensors), new List<SensorSystem>(w._vwp._associatedSearchSensors));
        }
        ships.Add(changed._baseObject, built);
    }

    private static IEnumerable<Ammunition> Carried(WeaponSystemLauncher w)
    {
        if (w._ammunitionOnWeapon != null) yield return w._ammunitionOnWeapon;
        foreach (string name in w._loadedAmmunitionCount.Keys.ToList())
            if (w._ammunitionOnWeapon?._ap?._ammunitionFileName != name && w._baseObject.getAmmunitionByName(name) is Ammunition a) yield return a;
        if (w._vwp._associatedMagazine != null) foreach (var a in w._vwp._associatedMagazine._ammunitionList.ToList()) yield return a;
    }

    private static void Lend(WeaponSystem to, string kind)
    {
        if (kind == null || !Ship(to) || !ships.TryGetValue(to._baseObject, out var built) || !built.Kinds.TryGetValue(to, out var own) || own.Contains(kind)) return;
        var givers = built.Kinds.Where(k => k.Key != to && k.Value.Contains(kind) && built.Sensors[k.Key].Guide.Count > 0).Select(k => built.Sensors[k.Key]).ToList();
        if (givers.Count == 0) return;       // nobody aboard to borrow from: as the game does it
        foreach (var s in built.Sensors)
            foreach (var sensor in s.Value.Guide) serves.GetOrCreateValue(sensor).Kinds.UnionWith(built.Kinds[s.Key]);
        foreach (var giver in givers)
        {
            foreach (var sensor in giver.Guide) if (!to._vwp._associatedSensors.Contains(sensor)) to._vwp._associatedSensors.Add(sensor);
            foreach (var sensor in giver.Search) if (!to._vwp._associatedSearchSensors.Contains(sensor)) to._vwp._associatedSearchSensors.Add(sensor);
        }
        anyBorrowed = true;
    }

    internal static void BeforeCells(WeaponSystemLauncher __instance)
    {
        try { Remember(__instance); } catch (Exception ex) { Stop(ex); }
    }

    internal static void AfterCells(WeaponSystemLauncher __instance)
    {
        if (stopped || !Ship(__instance)) return;
        try { foreach (var a in Carried(__instance).ToList()) Lend(__instance, Kind(a)); }
        catch (Exception ex) { Stop(ex); }
    }

    internal static void BeforeMagazine(WeaponMagazineSystem __instance)
    {
        try { Remember(__instance._associatedWeaponSystem); } catch (Exception ex) { Stop(ex); }
    }

    internal static void AfterMagazine(WeaponMagazineSystem __instance, string __0)
    {
        if (stopped || string.IsNullOrEmpty(__0) || !Ship(__instance._associatedWeaponSystem)) return;
        try
        {
            if (!__instance._ammunitionDictionary.TryGetValue(__0, out var a) || a._ap == null) return;
            foreach (var w in __instance._associatedWeaponSystems)
            {
                Lend(w, Kind(a));
                // The editor counts four of these to a cell; the game forgets it in battle.
                if (added.TryGetValue(w._systemName ?? "", out var extra) && extra.Contains(__0) && list.TryGetValue(w._systemName, out var packs) && packs.TryGetValue(__0, out int pack) && pack > a._ap._density) a._ap._density = pack;
            }
        }
        catch (Exception ex) { Stop(ex); }
    }

    // Only for sensors of a ship on which one was lent.
    internal static void AfterCanGuide(SensorSystem __instance, AmmunitionParameters __0, ref bool __result)
    {
        if (!anyBorrowed || !__result || __0 == null || __0._type != Ammunition.Type.Missile || !serves.TryGetValue(__instance, out var built) || built.Kinds.Count == 0) return;
        string kind = Kind(__0._targetType, __0._guidanceType, __0._midCourseCorrection);
        if (kind != null && !built.Kinds.Contains(kind)) __result = false;
    }
}
