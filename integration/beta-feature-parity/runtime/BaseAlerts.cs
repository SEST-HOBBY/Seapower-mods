using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using SeaPower;
using SeapowerUI.ViewModels;

namespace Sest.RuntimeFixes;

// 1.27, default on (owner, 27 Dec 2026: "Alerts for destroyed bases in MNO's
// other campaigns and single missions"). BaseAlerts=0 in [Runtime] turns it
// off. Every mission, Dynamic Campaign Mod battles included.
//
// The game says nothing in text when a base is destroyed, and its reports
// list only the model's name. Here:
// - the mission's alert line says whose base it was and its name, a link to
//   it, also when an air base stands but its runway is out;
// - the closing report's list has a row for each;
// - a Task Force campaign's debrief has them too, kept with the debrief.
// They are also kept in a save made during the mission. Words and the saved
// form are BaseAlertRules.cs. Nothing here changes a score, an objective of
// the mission or a unit.
//
// Native path (both 0.9.3-261116 and -261216b): a weapon's damage goes through
// BaseSystem.AddDamage, which can make an air base's FlightDeck inoperable;
// LandUnit.OnUpdateEveryFrame calls ObjectBase.setDestroyedFlag once the
// damage passes 99%. Each part binds on its own and is left out when a member
// is not as reviewed.
internal static class BaseAlerts
{
    private const string HarmonyId = "io.github.sest-hobby.base-alerts";

    private static bool active, reportTried;

    private static Assembly assembly;

    // LinearCampaignMission is not public in the game.
    private static FieldInfo missionIndex;

    // By side, so a new mission starts empty.
    private static readonly ConditionalWeakTable<Taskforce, List<BaseAlertRules.Hit>> hits = new ConditionalWeakTable<Taskforce, List<BaseAlertRules.Hit>>();

    internal static void Start(Assembly game, bool enabled)
    {
        if (!enabled)
        {
            Api.Log("base alerts off (BaseAlerts=0)");
            return;
        }
        if (!Part("the alert in the mission", () => InstallAlerts(game))) return;
        active = true;
        assembly = game;
        bool save = Part("kept in a save", () => InstallSave(game));
        bool debrief = Part("the campaign debrief", () => InstallDebrief(game));
        Api.Log("base alerts on: a destroyed base is told in the mission and its closing report" + (debrief ? ", in a campaign's debrief" : "") + (save ? ", and kept in a save" : ""));
    }

    private static bool Part(string name, Action install)
    {
        try
        {
            install();
            return true;
        }
        catch (Exception error)
        {
            Api.LogFailure("base alerts: " + name + " not installed", error);
            return false;
        }
    }

    internal static MethodInfo DestroyedTarget(Assembly game) =>
        Api.Method(Api.Type(game, "SeaPower.ObjectBase"), "setDestroyedFlag", typeof(void), typeof(bool), Api.Type(game, "SeaPower.TacView+TCEvent"));

    internal static MethodInfo DamageTarget(Assembly game) =>
        Api.Method(Api.Type(game, "SeaPower.BaseSystem"), "AddDamage", typeof(void), typeof(float));

    internal static MethodInfo SaveTarget(Assembly game) =>
        Api.Method(Api.Type(game, "SeaPower.SaveLoadManager"), "WriteTaskforceAarData", typeof(void), Api.Type(game, "SeaPower.IniHandler"), Api.Type(game, "SeaPower.Taskforce"), typeof(string));

    internal static MethodInfo LoadTarget(Assembly game) =>
        Api.Method(Api.Type(game, "SeaPower.SaveLoadManager"), "LoadTaskforceAarData", typeof(void), Api.Type(game, "SeaPower.IniHandler"), Api.Type(game, "SeaPower.Taskforce"), typeof(string));

    internal static MethodInfo DebriefWriteTarget(Assembly game) =>
        Api.Method(Api.Type(game, "SeapowerUI.ViewModels.LinearCampaignTaskForceDebriefViewModel"), "WriteDebriefNoticeRows", typeof(int),
            Api.Type(game, "SeaPower.IniHandler"), Api.Type(game, "SeaPower.IniHandler"), Api.Type(game, "SeaPower.LinearCampaignMission"));

    internal static MethodInfo DebriefReadTarget(Assembly game) =>
        Api.Method(Api.Type(game, "SeapowerUI.ViewModels.LinearCampaignTaskForceDebriefViewModel"), "ReadUnlockRows", typeof(void), Api.Type(game, "SeaPower.IniHandler"), typeof(int));

    private static void InstallAlerts(Assembly game)
    {
        MethodInfo destroyed = DestroyedTarget(game), damage = DamageTarget(game);
        Api.Hooks(destroyed, typeof(BaseAlerts), "BeforeDestroyed", "AfterDestroyed", HarmonyId);
        Api.Hooks(damage, typeof(BaseAlerts), "BeforeDamage", "AfterDamage", HarmonyId);
    }

    private static void InstallSave(Assembly game)
    {
        MethodInfo save = SaveTarget(game), load = LoadTarget(game);
        Api.Postfix(save, typeof(BaseAlerts), "AfterSave", HarmonyId);
        Api.Postfix(load, typeof(BaseAlerts), "AfterLoad", HarmonyId);
    }

    // Hooked at the first base hit or loaded, not at the start: a hook runs the
    // class's static constructor, and this one needs the game's window library,
    // which is not up yet while plugins start.
    private static void NeedReport()
    {
        if (reportTried) return;
        reportTried = true;
        if (Part("the closing report", () => InstallReport(assembly))) Api.Log("base alerts: the closing report will list them");
    }

    private static void InstallReport(Assembly game)
    {
        ConstructorInfo report = Api.Type(game, "SeapowerUI.ViewModels.MissionDebriefViewModel").GetConstructor(Type.EmptyTypes);
        Api.Hooks(report, typeof(BaseAlerts), null, "AfterReport", HarmonyId);
    }

    private static void InstallDebrief(Assembly game)
    {
        MethodInfo write = DebriefWriteTarget(game), read = DebriefReadTarget(game);
        missionIndex = Api.Type(game, "SeaPower.LinearCampaignMission").GetField("_index", Api.All);
        if (missionIndex == null || missionIndex.FieldType != typeof(int)) throw new MissingFieldException("LinearCampaignMission._index");
        Api.Postfix(write, typeof(BaseAlerts), "AfterDebriefWrite", HarmonyId);
        Api.Postfix(read, typeof(BaseAlerts), "AfterDebriefRead", HarmonyId);
    }

    private static void Try(string what, Action act)
    {
        if (!active) return;
        try
        {
            act();
        }
        catch (Exception error)
        {
            active = false;
            Api.LogFailure("base alerts turned off for this session (" + what + ")", error);
        }
    }

    private static void BeforeDestroyed(ObjectBase __instance, ref bool __state)
    {
        __state = active && __instance is LandUnit && !__instance.IsDestroyed && !__instance.IsDespawned;
    }

    private static void AfterDestroyed(ObjectBase __instance, bool score, TacView.TCEvent eventType, bool __state)
    {
        if (__state && score && eventType == TacView.TCEvent.Destroyed && __instance.IsDestroyed) Try("a destroyed base", () => Tell((LandUnit)__instance, true));
    }

    private static void BeforeDamage(BaseSystem __instance, ref bool __state)
    {
        __state = active && __instance is FlightDeck && !__instance.Inoperable.Value;
    }

    private static void AfterDamage(BaseSystem __instance, bool __state)
    {
        if (__state && __instance.Inoperable.Value && __instance._baseObject is LandUnit field && !field.IsDestroyed) Try("a runway put out", () => Tell(field, false));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Tell(LandUnit unit, bool destroyed)
    {
        Taskforce player = Globals._playerTaskforce, own = unit._taskforce;
        if (player == null || own == null || unit._obp == null || unit._obp._unitRoles.Contains(ObjectBaseParameters.UnitRoles.Deco)
            || !BaseAlertRules.TryKind(unit.LandUnitParams._landUnitSubType.ToString(), out BaseAlertRules.Kind kind)
            || (!destroyed && kind != BaseAlertRules.Kind.AirBase))
        {
            return;
        }
        string name = unit.Name.Value ?? "";
        var hit = new BaseAlertRules.Hit { Kind = kind, Side = SideOf(player, own), Destroyed = destroyed, Name = BaseAlertRules.Plain(name) };
        BaseAlertRules.Add(hits.GetOrCreateValue(own), hit);
        NeedReport();
        if (name.Trim().Length > 0 && BaseAlertRules.SafeInMarkup(name)) Globals._mainGameViewModel?.RaiseAlert(unit, BaseAlertRules.Alert(hit, "${ForcedName}"));
        else Globals._mainGameViewModel?.RaiseAlert(BaseAlertRules.Alert(hit, hit.Name));
        Api.Log("base alert: " + BaseAlertRules.ReportLine(hit));
    }

    private static BaseAlertRules.Side SideOf(Taskforce player, Taskforce own)
    {
        if (own == player) return BaseAlertRules.Side.Ours;
        switch (player.RelationshipTo(own))
        {
            case RelationsState.Friendly: return BaseAlertRules.Side.Allied;
            case RelationsState.Hostile: return BaseAlertRules.Side.Enemy;
            default: return BaseAlertRules.Side.Neutral;
        }
    }

    private static void AfterSave(IniHandler ini, Taskforce taskforce, string sectionName) => Try("a save", () =>
    {
        if (taskforce != null && hits.TryGetValue(taskforce, out List<BaseAlertRules.Hit> list) && list.Count > 0) ini.writeValue(sectionName, BaseAlertRules.SaveKey, BaseAlertRules.Write(list));
    });

    private static void AfterLoad(IniHandler missionIni, Taskforce taskforce, string sectionName) => Try("a loaded save", () =>
    {
        if (taskforce == null) return;
        List<BaseAlertRules.Hit> list = hits.GetOrCreateValue(taskforce);
        list.Clear();
        list.AddRange(BaseAlertRules.Read(missionIni.readValue(sectionName, BaseAlertRules.SaveKey, "", false)));
        if (list.Count > 0) NeedReport();
    });

    private static List<BaseAlertRules.Hit> All()
    {
        var all = new List<BaseAlertRules.Hit>();
        if (!Singleton<TaskforceManager>.InstanceExists()) return all;
        foreach (Taskforce side in Singleton<TaskforceManager>.Instance._taskForces)
        {
            if (side != null && hits.TryGetValue(side, out List<BaseAlertRules.Hit> list)) all.AddRange(list);
        }
        return all;
    }

    // Rows of the report's own list only: the mission's objectives, and what
    // they score, stay as they are.
    private static void AfterReport(MissionDebriefViewModel __instance) => Try("the closing report", () => AddRows(__instance.MissionObjectives));

    private static void AddRows(List<MissionManager.MissionObjective> rows)
    {
        int n = 0;
        foreach (BaseAlertRules.Hit hit in All())
        {
            rows.Add(new MissionManager.MissionObjective
            {
                _id = "SESTBase" + ++n,
                Text = BaseAlertRules.ReportLine(hit),
                _isCompleted = hit.Side == BaseAlertRules.Side.Enemy,
                _isFailed = hit.Side != BaseAlertRules.Side.Enemy
            });
        }
    }

    private static void AfterDebriefWrite(IniHandler campaignStateIni, object mission) => Try("writing the campaign debrief", () =>
    {
        List<BaseAlertRules.Hit> all = All();
        if (all.Count > 0) campaignStateIni.writeValue(Section((int)missionIndex.GetValue(mission)), BaseAlertRules.SaveKey, BaseAlertRules.Write(all));
    });

    private static void AfterDebriefRead(LinearCampaignTaskForceDebriefViewModel __instance, IniHandler campaignStateIni, int __1) => Try("reading the campaign debrief", () =>
    {
        foreach (KeyValuePair<BaseAlertRules.Hit, string> row in BaseAlertRules.Grouped(BaseAlertRules.Read(campaignStateIni.readValue(Section(__1), BaseAlertRules.SaveKey, "", false))))
        {
            string title = BaseAlertRules.What(row.Key);
            __instance.UnlockRows.Add(row.Key.Side == BaseAlertRules.Side.Enemy
                ? LinearCampaignTaskForceDebriefUnlockRow.CreateAward(title, row.Value)
                : LinearCampaignTaskForceDebriefUnlockRow.CreatePenalty(title, row.Value));
        }
    });

    // The game's own section of a mission's debrief (GetDebriefSectionName).
    internal static string Section(int missionIndex) => "Mission_" + missionIndex.ToString(System.Globalization.CultureInfo.InvariantCulture) + "_TaskForceDebrief";
}
