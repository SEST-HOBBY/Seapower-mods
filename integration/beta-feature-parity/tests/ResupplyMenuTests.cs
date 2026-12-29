using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Mono.Cecil;
using Sest.RuntimeFixes;

// "Resupply at sea" in the right-click menu: its words and choices, its hooks,
// that every member of [CT] UNREP it calls is there, and that the game members
// it needs are in the other game build too.
// <flat references> <SEST.RuntimeFixes.dll> <sest_runtime.ini> <other game or -> <UNREP.dll ...>
static class ResupplyMenuTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception("FAILED: " + why); }
    static ResupplyRules.Offer O(string key, double amount, bool whole) => new ResupplyRules.Offer { Key = key, Amount = amount, Whole = whole };

    static int Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (_, e) =>
        {
            string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll");
            return File.Exists(p) ? Assembly.LoadFrom(p) : null;
        };
        Words(); Choices();
        Check(File.ReadAllLines(args[2]).Contains("ResupplyMenu=1"), "sest_runtime.ini holds ResupplyMenu=1");
        var rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        Hooks(rt, Assembly.LoadFrom(Path.Combine(refs, "Seapower-Scripts.dll")));
        Game(Path.Combine(refs, "Seapower-Scripts.dll"));
        if (args[3] != "-") Game(args[3]);
        foreach (string dll in args.Skip(4)) Unrep(rt, dll);
        Check(args.Length > 4, "at least one UNREP.dll to look at");
        Console.WriteLine("resupply menu: " + checks + " checks passed, " + (args.Length - 4) + " UNREP version(s)");
        return 0;
    }

    static void Words()
    {
        Check(ResupplyRules.Gives(new[] { O("fuel", 5000, false), O("ammo/usn_rim-174", 12.9, true), O("mounted/usn_rgm-84", 2, true), O("food", 10, false) }) == "up to 14 rounds, fuel, stores", "what it gives");
        Check(ResupplyRules.Gives(new[] { O("ammo/a", 0.9, true), O("fuel", 0, false), O("food", double.NaN, false), null }) == "", "nothing to give");
        Check(ResupplyRules.Gives(new[] { O("ammo/a", 1, true) }) == "up to 1 round", "one round");
        Check(ResupplyRules.Entry("Kaiser", 4.23, "fuel", null, false, false) == "Kaiser, 4.2 nm: fuel", "an entry");
        Check(ResupplyRules.Entry("Kaiser", 41.7, "fuel", null, true, true) == "Kaiser, 42 nm: fuel; leaves its formation meanwhile; gets under way at 8 knots", "an entry that says what else happens");
        Check(ResupplyRules.Entry("Kaiser", 4.23, "fuel", "busy", true, true) == "Kaiser, 4.2 nm: busy", "a refused entry");
        foreach (string answer in new[] { null, "", "Supply disabled", "Ship busy with VERTREP", "Ship busy with UNREP", "Surface submarine first", "No enabled transfers available", "Ship unavailable" })
            Check(ResupplyRules.Say(answer).Length > 0 && !ResupplyRules.Say(answer).Contains("REP"), "plain words for " + answer);
    }

    static void Choices()
    {
        Check(ResupplyRules.TickAll(false, new[] { true, false }) && ResupplyRules.TickAll(false, new bool[0]), "0.2.20 starts unticked");
        Check(!ResupplyRules.TickAll(true, new[] { true, false }) && ResupplyRules.TickAll(true, new[] { false, false }), "0.2.24 keeps what the player unticked");
        Check(ResupplyRules.Rejoin(true, true, false, true, false), "back to its station");
        Check(!ResupplyRules.Rejoin(false, true, false, true, false) && !ResupplyRules.Rejoin(true, false, false, true, false) && !ResupplyRules.Rejoin(true, true, true, true, false)
            && !ResupplyRules.Rejoin(true, true, false, false, false) && !ResupplyRules.Rejoin(true, true, false, true, true), "not when lost, joined elsewhere, leaderless or ordered elsewhere");
    }

    static void Hooks(Assembly rt, Assembly game)
    {
        var type = rt.GetType("Sest.RuntimeFixes.ResupplyMenu", true);
        var plan = (Array)type.GetMethod("Plan", All).Invoke(null, new object[] { game });
        Check(plan.Length == 2, "both menus");
        foreach (object h in plan)
        {
            var target = (MethodBase)h.GetType().GetField("Target", All).GetValue(h);
            Check(target != null && target.GetMethodBody() != null, "target");
            Check(type.GetMethod((string)h.GetType().GetField("After", All).GetValue(h), All) != null, "callback");
        }
    }

    static void Game(string path)
    {
        using var game = AssemblyDefinition.ReadAssembly(path);
        void M(string type, string name, params string[] takes) => Check(game.MainModule.GetType(type).Methods.Any(m => m.Name == name && !m.HasGenericParameters && m.Parameters.Select(p => p.ParameterType.Name).SequenceEqual(takes)), type + "." + name + " in " + path);
        M("SeaPower.UnitFormation", "DetachUnit", "ObjectBase");
        M("SeaPower.UnitFormation", "AddUnit", "ObjectBase", "Boolean");
        M("SeaPower.UnitFormation", "GetStationForUnit", "ObjectBase");
        M("SeaPower.UnitFormation", "ReturnToFormation", "ObjectBase", "Boolean");
        M("SeaPower.UnitFormation", "get_LeaderStation");
        M("SeaPower.Station", "set_StationPosition", "Vector3");
        M("SeaPower.ObjectBase", "SetSpeedCommand", "SpeedRequest&");
        M("SeaPower.ObjectBase", "ExportWaypoints");
        M("SeaPower.ObjectBase", "get_IsFormationWingman");
        M("SeaPower.ObjectBase", "get_SpeedCommand");
        M("SeaPower.ObjectBase", "get_AcceptsOrdersFromPlayer");
        M("SeaPower.SpeedRequest", "Knots", "Single");
        M("SeapowerUI.ViewModels.ObjectBaseViewModel", "GetContextMenuItems");
        M("SeapowerUI.MapUnitViewModel", "GetContextMenuItems");
    }

    static void Unrep(Assembly rt, string dll)
    {
        var unrep = Assembly.LoadFile(Path.GetFullPath(dll));
        Check(unrep.GetName().Name == "UNREP" && unrep.GetType("UNREP.SupplyTransfers", false) != null, "found as the menu finds it: " + dll);
        var type = rt.GetType("Sest.RuntimeFixes.ResupplyMenu+Unrep", true);
        object bound;
        try { bound = type.GetConstructors(All).Single(c => !c.IsStatic).Invoke(new object[] { unrep }); }
        catch (TargetInvocationException ex) { throw new Exception("FAILED: " + dll + ": " + ex.InnerException); }
        foreach (var f in type.GetFields(All).Where(f => f.Name != "surfaced" && !f.IsLiteral && !f.FieldType.IsValueType)) Check(f.GetValue(bound) != null, f.Name + " in " + dll);
        bool submarines = (bool)type.GetProperty("TakesSubmarines", All).GetValue(bound, null);
        Check((type.GetField("surfaced", All).GetValue(bound) != null) == submarines, "submarines only where [CT] UNREP takes them");
        Check(((System.Collections.ICollection)type.GetMethod("Jobs", All).Invoke(bound, null)).Count == 0, "the queue reads");
        Console.WriteLine("  " + unrep.GetName().Version + " " + dll + ": submarines " + submarines);
    }
}
