using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

// Medals in the GCO career (Medals.cs, MedalRules.cs) on the real
// DynamicCampaignMod.dll: DCM's own judgement of a battle before and after, the
// award and the line it leaves in the service record, the wait for the same medal,
// the medal for weeks of service, and another author's campaign left alone.
// Usage: MedalTests <flat refs> <SEST.RuntimeFixes.dll> <DynamicCampaignMod.dll> <campaign.json>
static class MedalTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static Assembly dcm, rt;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception(why); }
    static void Same(object is_, object want, string what) => Check(Equals(is_, want), what + ": " + is_ + ", not " + want);
    static Type T(string name) => dcm.GetType("DynamicCampaignMod.Core." + name, true);
    static Type R(string name) => rt.GetType("Sest.RuntimeFixes." + name, true);
    static object Get(object on, string name) => on.GetType().GetField(name, All) is FieldInfo f ? f.GetValue(on) : on.GetType().GetProperty(name, All).GetValue(on, null);
    static void Set(object on, string name, object to) => on.GetType().GetField(name, All).SetValue(on, to);
    static object New(Type t) => Activator.CreateInstance(t, true);
    static object Static(Type t, string name, params object[] args)
    {
        try { return t.GetMethod(name, All).Invoke(null, args); }
        catch (TargetInvocationException ex) { throw ex.InnerException; }
    }
    static object state, plan;
    static bool on;
    static Type Awards => T("Sim.Awards");
    static IList List(string name) => (IList)Get(Get(state, "Service"), name);
    static int Points => (int)Get(Get(state, "Service"), "Points");

    // One battle as AfterBattle judges it: the facts, and the medal DCM's method names.
    static string Judged(bool strike, bool auto, int scale, params (string, object)[] facts)
    {
        object f = New(Awards.GetNestedType("Facts", All));
        foreach (var (name, value) in facts) Set(f, name, value);
        object report = ((IList)Get(state, "Reports"))[0];
        Set(report, "AutoResolved", auto);
        if (on) Static(R("Medals"), "BeforeBattle", state, plan);
        try { object deed = Static(Awards, strike ? "JudgeStrike" : "Judge", f, scale); return deed == null ? null : (string)Get(deed, "AwardId"); }
        finally { Static(R("Medals"), "BattleDone"); }
    }

    static object Give(string id, string what, string navy = null) => Static(Awards, "Give", state, id, what, null, 0, null, navy, null);

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        Assembly.LoadFrom(Path.Combine(refs, "Seapower-Scripts.dll"));
        rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        dcm = Assembly.LoadFrom(Path.GetFullPath(args[2]));
        object definition = T("Data.CampaignDefinition").GetMethods(All).Single(m => m.Name == "Load" && m.GetParameters().Length == 1).Invoke(null, new object[] { Path.GetFullPath(args[3]) });
        state = New(T("State.CampaignState"));
        Set(state, "Definition", definition); Set(state, "PlayerSideId", "blue"); Set(state, "Now", new DateTime(2028, 10, 1));
        object report = New(T("State.BattleReport")), fight = New(T("State.Engagement"));
        Set(report, "EngagementId", 7); Set(fight, "Id", 7); ((IList)Get(state, "Reports")).Add(report);
        plan = New(T("State.BattlePlan")); Set(plan, "Engagement", fight);

        var carrier = new (string, object)[] { ("Won", true), ("CapitalsSunk", 1), ("CapitalName", "Liaoning"), ("WarshipsSunk", 1), ("EnemyLost", 1), ("OurStrength", 100.0), ("TheirStrength", 90.0) };
        var twoToOne = new (string, object)[] { ("Won", true), ("WarshipsSunk", 2), ("EnemyLost", 2), ("OurStrength", 100.0), ("TheirStrength", 200.0) };
        var one = new (string, object)[] { ("Won", true), ("WarshipsSunk", 1), ("EnemyLost", 1), ("OurStrength", 100.0), ("TheirStrength", 90.0) };
        Same(Judged(false, false, 1, carrier), "navy_cross", "DCM alone, one carrier");
        Same(Judged(false, true, 1, twoToOne), "navy_cross", "DCM alone, a settled battle at two to one");
        Same(Judged(false, false, 1, one), "bronze_star", "DCM alone, one destroyer");

        Check((bool)Static(R("Medals"), "Bind", dcm), "bound");
        Static(R("Medals"), "Install");
        on = true;
        int line = Points;
        Same(Judged(false, false, 1, carrier), "silver_star", "one carrier in a won battle");
        Same(Points - line, 40 + 10 - 25 - 5, "the rest of a Navy Cross in points");
        Check(((string)Get(List("Events")[0], "Text")).StartsWith("Noted for promotion: the enemy's"), "the line: " + Get(List("Events")[0], "Text"));
        Same(Judged(false, false, 1, ("Won", true), ("CapitalsSunk", 2), ("WarshipsSunk", 2), ("EnemyLost", 2), ("OurStrength", 100.0), ("TheirStrength", 90.0)), "navy_cross", "two carriers");
        Same(Judged(false, false, 1, ("Won", true), ("WarshipsSunk", 3), ("EnemyLost", 3), ("OurStrength", 100.0), ("TheirStrength", 310.0)), "navy_cross", "a win at three to one");
        Same(Judged(false, false, 1, twoToOne), "silver_star", "a win at two to one");
        Same(Judged(false, true, 1, twoToOne), "achievement", "the same, settled by the campaign");
        Same(Judged(false, true, 1, ("Won", true), ("CapitalsSunk", 3), ("WarshipsSunk", 9), ("EnemyLost", 9), ("OurStrength", 100.0), ("TheirStrength", 900.0)), "commendation", "the most a settled battle earns");
        Same(Judged(false, false, 1, one), "achievement", "one destroyer");
        Same(Judged(false, false, 1, ("WarshipsSunk", 3), ("EnemyLost", 3), ("OurStrength", 100.0), ("TheirStrength", 90.0)), "bronze_star", "three warships");
        Same(Judged(false, false, 1, ("CrippledName", "Preble"), ("OurStrength", 100.0), ("TheirStrength", 90.0)), "silver_star", "a crippled ship brought through");
        Same(Judged(false, false, 1, ("Won", true), ("EnemyLost", 1)), null, "no deed, no medal");
        Same(Judged(true, true, 1, carrier), "bronze_star", "a carrier sunk by a strike");
        Same(Judged(true, true, 1, one), "achievement", "a destroyer sunk by a strike");
        Same(Judged(false, false, 6, ("Won", true), ("WarshipsSunk", 6), ("EnemyLost", 6), ("OurStrength", 100.0), ("TheirStrength", 90.0)), "achievement", "six warships for the whole theatre");

        // A tanker sunk is no capital ship while a battle is judged.
        bool Merchant(string ini) { object ship = New(T("Data.ShipSpec")); Set(ship, "IniName", ini); return (bool)Get(ship, "Merchant"); }
        Check(!Merchant("civ_tanker_vlcc336") && Merchant("civ_ms_freighter_a"), "DCM's own merchants outside a battle");
        Static(R("Medals"), "BeforeBattle", state, plan);
        Check(Merchant("civ_tanker_vlcc336") && Merchant("civ_ms_freighter_a") && !Merchant("plan_cv_liaoning"), "merchants while a battle is judged");
        Static(R("Medals"), "BattleDone");
        Check(!Merchant("civ_tanker_vlcc336"), "and DCM's own again after it");

        // The same medal again.
        int medals = List("Awards").Count; line = Points;
        Give("bronze_star", "three enemy warships sunk"); Give("bronze_star", "three enemy warships sunk");
        Same(List("Awards").Count, medals + 1, "one Bronze Star in two days");
        Same(Points - line, 24, "the points of both");
        Set(state, "Now", ((DateTime)Get(state, "Now")).AddDays(14));
        Give("bronze_star", "three enemy warships sunk");
        Same(List("Awards").Count, medals + 2, "and another after two weeks");
        Give("allied_generic", "service alongside A", "A"); Give("allied_generic", "service alongside B", "B"); Give("allied_generic", "service alongside A", "A");
        Same(List("Awards").Count, medals + 4, "allies each give their own, once");
        Give("combat_action", "his command's first action"); Same(List("Awards").Count, medals + 5, "the first action is always told");

        // Twelve weeks of service.
        int weeks = List("Awards").Cast<object>().Count(a => (string)Get(a, "AwardId") == "sea_service"); line = Points;
        for (int i = 1; i <= 12; i++)
        {
            Set(state, "Now", ((DateTime)Get(state, "Now")).AddDays(7));
            Give("sea_service", "7 days of service in the theatre");
        }
        var sea = List("Awards").Cast<object>().Where(a => (string)Get(a, "AwardId") == "sea_service").ToList();
        Same(sea.Count, 3, "a medal every four weeks");
        Check(((string)Get(sea[2], "Deed")).Contains("84 days of service in the theatre"), (string)Get(sea[2], "Deed"));
        Same(Points - line, 36, "the points of twelve weeks");

        // Another author's campaign.
        Set(definition, "id", "someone-else");
        Same(Judged(false, false, 1, carrier), "navy_cross", "another campaign keeps DCM's medals");
        medals = List("Awards").Count;
        Give("bronze_star", "x"); Give("bronze_star", "x");
        Same(List("Awards").Count, medals + 2, "and their number");
        Check(!(bool)R("Medals").GetField("stopped", All).GetValue(null), "nothing failed on the way");
        Console.WriteLine("MedalTests: " + checks + " checks passed");
    }
}
