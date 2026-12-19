using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Sest.RuntimeFixes;

// UNREP handoff (UnrepHandoff.cs): the rules (UnrepHandoffRules, every case),
// the ship list against MNO's own data (each listed ship is a stock hull
// whose supply block vanilla leaves out and MNO's pack adds), the game's unit
// load path it hooks (Cecil, on the game assembly given), the binding, the
// Harmony prefix's parameters against the game's method, and the prefix's
// answer for a listed and an unlisted ship. Args: flat references, candidate
// SEST.RuntimeFixes.dll. Run from the repository root.
// No Unity and no [CT] UNREP: what a player sees with both mods is the PC test's.
static class UnrepHandoffTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception("FAILED: " + why); }

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        var rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        var game = Assembly.LoadFrom(Path.Combine(refs, "Seapower-Scripts.dll"));
        Rules();
        Data();
        NativePath(game.Location);
        Binding(rt, game);
        Prefix(rt, game);
        Off(rt, game);
        Console.WriteLine("UNREP handoff: " + checks + " checks passed (rules, ship list against MNO's data, the game's unit load path on Seapower-Scripts "
            + Sha(game.Location).Substring(0, 8) + ", binding, prefix); no Unity, no [CT] UNREP, no PC gameplay claim.");
    }

    static string Sha(string path)
    {
        using var sha = System.Security.Cryptography.SHA256.Create();
        using var stream = File.OpenRead(path);
        return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
    }

    static void Rules()
    {
        Check(UnrepHandoffRules.ParseMode(null) == UnrepHandoffRules.Mode.WhenUnrep, "absent option = hand over while [CT] UNREP is on");
        Check(UnrepHandoffRules.ParseMode("1") == UnrepHandoffRules.Mode.WhenUnrep, "1 = hand over while [CT] UNREP is on");
        Check(UnrepHandoffRules.ParseMode(" 0 ") == UnrepHandoffRules.Mode.Off, "0 = off");
        Check(UnrepHandoffRules.ParseMode("off") == UnrepHandoffRules.Mode.Off, "off = off");
        Check(UnrepHandoffRules.ParseMode("FORCE") == UnrepHandoffRules.Mode.Always, "force = always");

        Check(!UnrepHandoffRules.Decide(UnrepHandoffRules.Mode.Off, true).Active, "off with [CT] UNREP: MNO keeps its supply");
        Check(!UnrepHandoffRules.Decide(UnrepHandoffRules.Mode.Off, false).Active, "off without [CT] UNREP: MNO keeps its supply");
        Check(UnrepHandoffRules.Decide(UnrepHandoffRules.Mode.WhenUnrep, true).Active, "default with [CT] UNREP: hand over");
        Check(!UnrepHandoffRules.Decide(UnrepHandoffRules.Mode.WhenUnrep, false).Active, "default without [CT] UNREP: MNO keeps its supply");
        Check(UnrepHandoffRules.Decide(UnrepHandoffRules.Mode.Always, false).Active, "force without [CT] UNREP: hand over anyway");
        Check(UnrepHandoffRules.Decide(UnrepHandoffRules.Mode.Off, true).Reason.Contains("UnrepHandoff=0"), "off names its switch");

        string id = UnrepHandoffRules.UnrepWorkshopId;
        Check(id == "3817593145", "[CT] UNREP's Workshop id");
        string[] on = { "[Other]", "Mod1Directory=" + id + ",True", "[LoadOrder]", "Mod1Directory=3857664985,True,3857664985", "Mod2Directory=" + id + ",True," + id };
        Check(UnrepHandoffRules.WorkshopItemEnabled(on, id), "enabled Workshop entry (0.9.2+ form)");
        Check(UnrepHandoffRules.WorkshopItemEnabled(new[] { "[LoadOrder]", "Mod7Directory=" + id + ", true" }, id), "enabled entry, older two-part form, any case");
        Check(UnrepHandoffRules.WorkshopItemEnabled(new[] { "[LoadOrder]", "Mod7Directory=CT_UNREP_dev,True," + id }, id), "a local copy carrying the id third");
        Check(UnrepHandoffRules.WorkshopItemEnabled(new[] { "[loadorder]", @"Mod3Directory=C:\Steam\workshop\content\1286220\" + id + ",True" }, id), "a path ending in the id");
        Check(!UnrepHandoffRules.WorkshopItemEnabled(new[] { "[LoadOrder]", "Mod2Directory=" + id + ",False," + id }, id), "subscribed but unticked = not enabled");
        Check(!UnrepHandoffRules.WorkshopItemEnabled(new[] { "[Mods]", "Mod2Directory=" + id + ",True," + id }, id), "only [LoadOrder] counts");
        Check(!UnrepHandoffRules.WorkshopItemEnabled(new[] { "[LoadOrder]", "Mod2Directory=38175931450,True" }, id), "another id that contains it");
        Check(!UnrepHandoffRules.WorkshopItemEnabled(new[] { "[LoadOrder]", "Mod2Directory=" + id }, id), "malformed line");
        Check(!UnrepHandoffRules.WorkshopItemEnabled(new[] { "[LoadOrder]", "LoadOrderProfile_MNO=" + id + ",True" }, id), "a profile line is not a mod entry");
        Check(!UnrepHandoffRules.WorkshopItemEnabled(null, id), "no usersettings");

        var ships = UnrepHandoffRules.ParseShips(null);
        Check(ships.SetEquals(UnrepHandoffRules.ParseShips(UnrepHandoffRules.DefaultShips)) && ships.Count == 6, "absent list = the six stock ships");
        Check(UnrepHandoffRules.ParseShips("   ").Count == 6, "blank list = default");
        var custom = UnrepHandoffRules.ParseShips(" usn_aoe_sacramento.ini , USN_TAOE_SUPPLY,,");
        Check(custom.Count == 2 && custom.Contains("usn_aoe_sacramento") && custom.Contains("usn_taoe_supply"), "custom list: trimmed, .ini dropped, case folded");
        Check(UnrepHandoffRules.StandsDown("USN_AOE_Sacramento", ships), "case-insensitive match");
        Check(!UnrepHandoffRules.StandsDown("usn_taoe_supply", ships), "MNO's own supply ships stay MNO's until [CT] UNREP fits them");
        Check(!UnrepHandoffRules.StandsDown("rn_ao_leaf", ships), "the Leaf: MNO adds no block, nothing to hand over");
        Check(!UnrepHandoffRules.StandsDown(null, ships) && !UnrepHandoffRules.StandsDown("", ships), "no name");
    }

    // Each default ship is a stock hull vanilla ships without a live supply
    // block and MNO's pack gives one; the shipped options name the same list.
    static void Data()
    {
        var vanilla = "mods-source/_vanilla/original/vessels";
        var dist = "integration/dist/SEST_Integration";
        Check(Directory.Exists(vanilla) && Directory.Exists(dist), "run from the repository root");
        foreach (string ship in UnrepHandoffRules.ParseShips(null))
        {
            string v = Path.Combine(vanilla, ship + ".ini");
            Check(File.Exists(v), ship + " is a stock vessel");
            var lines = File.ReadAllLines(v).Select(l => l.Trim()).ToList();
            Check(IsRas(lines), ship + " is a stock replenishment ship (Role has RAS)");
            Check(!lines.Any(l => l.StartsWith("[SupplySystem", StringComparison.OrdinalIgnoreCase)), ship + ": vanilla has no live supply block");
            string m = Path.Combine(dist, "vessels", ship + ".ini");
            Check(File.Exists(m) && File.ReadAllLines(m).Any(l => l.Trim().Equals("[SupplySystem1]", StringComparison.OrdinalIgnoreCase)), ship + ": MNO's pack adds the supply block");
        }
        var roleRas = Directory.GetFiles(vanilla, "*.ini").Where(f => !f.EndsWith("_variants.ini") && IsRas(File.ReadAllLines(f).Select(l => l.Trim())))
            .Select(f => Path.GetFileNameWithoutExtension(f)).ToList();
        foreach (string ship in roleRas)
        {
            bool mnoAdds = File.Exists(Path.Combine(dist, "vessels", ship + ".ini"))
                && File.ReadAllLines(Path.Combine(dist, "vessels", ship + ".ini")).Any(l => l.Trim().Equals("[SupplySystem1]", StringComparison.OrdinalIgnoreCase));
            Check(!mnoAdds || UnrepHandoffRules.StandsDown(ship, UnrepHandoffRules.ParseShips(null)), ship + ": every stock RAS hull MNO adds a block to is on the list");
        }
        foreach (string ini in new[] { "integration/runtime-fixes/sest_runtime.ini", "integration/campaign/SEST_Campaign/plugins/sest_runtime.ini", dist + "/plugins/sest_runtime.ini" })
        {
            var lines = File.ReadAllLines(ini).Select(l => l.Trim()).ToList();
            Check(lines.Contains("UnrepHandoff=1"), ini + ": UnrepHandoff=1");
            string list = lines.SingleOrDefault(l => l.StartsWith("UnrepHandoffShips="));
            Check(list != null && UnrepHandoffRules.ParseShips(list.Substring(list.IndexOf('=') + 1)).SetEquals(UnrepHandoffRules.ParseShips(null)), ini + ": the shipped list is the default list");
        }
    }

    static bool IsRas(IEnumerable<string> lines) =>
        lines.Any(l => l.StartsWith("Role=", StringComparison.Ordinal) && l.Substring(5).Split(',').Any(r => r.Trim() == "RAS"));

    // The unit loader reaches LoadSupplySystems, and LoadSupplySystems is where
    // a unit file's supply block becomes a SupplySystem in obp's lists.
    static void NativePath(string gamePath)
    {
        using var module = ModuleDefinition.ReadModule(gamePath);
        var loader = module.GetType("SeaPower.ObjectBaseLoader");
        Check(loader != null, "SeaPower.ObjectBaseLoader");
        var load = loader.Methods.Where(m => m.Name == "LoadSupplySystems").ToList();
        Check(load.Count == 1 && load[0].IsStatic && load[0].HasBody, "one static LoadSupplySystems");
        var body = load[0].Body.Instructions;
        Check(body.Any(i => i.OpCode == OpCodes.Newobj && i.Operand is MethodReference c && c.DeclaringType.FullName == "SeaPower.SupplySystem"), "LoadSupplySystems makes the SupplySystem");
        // A virtual call through BaseSystem.LoadFromInI (SupplySystem overrides it).
        Check(body.Any(i => i.Operand is MethodReference r && r.Name == "LoadFromInI" && (r.DeclaringType.FullName == "SeaPower.SupplySystem" || r.DeclaringType.FullName == "SeaPower.BaseSystem")),
            "from the unit file (LoadFromInI)");
        Check(body.Any(i => i.OpCode == OpCodes.Ldstr && (string)i.Operand == "SupplySystem{0}"), "for sections SupplySystem1..N");
        var callers = loader.Methods.Where(m => m.HasBody && m.Body.Instructions.Any(i => i.Operand is MethodReference r && r.Name == "LoadSupplySystems" && r.DeclaringType.FullName == loader.FullName)).Select(m => m.Name).ToList();
        Check(callers.SequenceEqual(new[] { "LoadCommonData" }), "only LoadCommonData calls LoadSupplySystems");
        var vesselLoader = module.GetType("SeaPower.VesselLoader");
        Check(vesselLoader != null && vesselLoader.Methods.Any(m => m.HasBody && m.Body.Instructions.Any(i => i.Operand is MethodReference r && r.Name == "LoadCommonData" && r.DeclaringType.FullName == loader.FullName)),
            "the vessel loader runs LoadCommonData for every ship");
        // No other loader method turns a unit file's [SupplySystemN] into a system.
        var others = loader.Methods.Where(m => m.Name != "LoadSupplySystems" && m.HasBody && m.Body.Instructions.Any(i => i.OpCode == OpCodes.Ldstr && (string)i.Operand == "SupplySystem{0}")).ToList();
        Check(others.Count == 0, "LoadSupplySystems is the only reader of [SupplySystemN] in the loader");
        var simple = module.GetType("SeaPower.SimpleObjectParameters");
        Check(simple != null && simple.Methods.Any(m => m.HasBody && m.Body.Instructions.Any(i => i.OpCode == OpCodes.Stfld && i.Operand is FieldReference f && f.Name == "_objectIniName")),
            "the unit's file name is set from its simple parameters");
    }

    static void Binding(Assembly rt, Assembly game)
    {
        var handoff = rt.GetType("Sest.RuntimeFixes.UnrepHandoff", true);
        Check(handoff.GetMethod("Bind", All).Invoke(null, new object[] { game }) == null, "binds on this game build");
        var target = (MethodInfo)handoff.GetMethod("LoaderMethod", All).Invoke(null, new object[] { game });
        var prefix = handoff.GetMethod("BeforeLoadSupply", All);
        Check(prefix != null && prefix.IsStatic && prefix.ReturnType == typeof(bool), "BeforeLoadSupply is a static bool prefix (false skips the block)");
        foreach (var p in prefix.GetParameters())
        {
            var tp = target.GetParameters().SingleOrDefault(x => x.Name == p.Name);
            Check(tp != null && !p.ParameterType.IsByRef && p.ParameterType.IsAssignableFrom(tp.ParameterType), "BeforeLoadSupply(" + p.Name + ") matches the game's parameter");
        }
        Check(prefix.GetParameters().Length == 1, "the prefix reads only obp");
    }

    // The prefix's answer, with the session state set as Start leaves it.
    static void Prefix(Assembly rt, Assembly game)
    {
        var handoff = rt.GetType("Sest.RuntimeFixes.UnrepHandoff", true);
        var prefix = handoff.GetMethod("BeforeLoadSupply", All);
        var active = handoff.GetField("active", All);
        var ships = handoff.GetField("ships", All);
        var obpType = game.GetType("SeaPower.ObjectBaseParameters", true);
        object Unit(string name) { object o = FormatterServices.GetUninitializedObject(obpType); obpType.GetField("_objectIniName", All).SetValue(o, name); return o; }
        ships.SetValue(null, UnrepHandoffRules.ParseShips(null).Aggregate(new HashSet<string>(StringComparer.OrdinalIgnoreCase), (h, s) => { h.Add(s); return h; }));
        var console = Console.Out;
        var log = new StringWriter();
        Console.SetOut(log);
        try
        {
            active.SetValue(null, true);
            Check(!(bool)prefix.Invoke(null, new[] { Unit("usn_aoe_sacramento") }), "active: Sacramento loads without MNO's block");
            Check(!(bool)prefix.Invoke(null, new[] { Unit("WP_VT_KAZBEK") }), "active: Kazbek (any case)");
            Check((bool)prefix.Invoke(null, new[] { Unit("usn_taoe_supply") }), "active: MNO's Supply-class keeps its block");
            Check((bool)prefix.Invoke(null, new[] { Unit("usn_ddg_arleigh_burke_flight2_2025") }), "active: a warship loads as before");
            Check((bool)prefix.Invoke(null, new object[] { null }), "active: no parameters, the game loads as before");
            active.SetValue(null, false);
            Check((bool)prefix.Invoke(null, new[] { Unit("usn_aoe_sacramento") }), "inactive: Sacramento keeps MNO's block");
        }
        finally { Console.SetOut(console); active.SetValue(null, false); }
        Check(log.ToString().Contains("usn_aoe_sacramento loads without MNO's supply block") && log.ToString().Split('\n').Count(l => l.Contains("loads without")) == 2,
            "one log line per handed-over ship");
    }

    // Off, and on without [CT] UNREP: one log line, nothing patched.
    static void Off(Assembly rt, Assembly game)
    {
        var handoff = rt.GetType("Sest.RuntimeFixes.UnrepHandoff", true);
        var start = handoff.GetMethod("Start", All);
        var active = handoff.GetField("active", All);
        string settings = Path.Combine(Path.GetTempPath(), "unrep-handoff-usersettings-" + Guid.NewGuid().ToString("N") + ".ini");
        File.WriteAllLines(settings, new[] { "[LoadOrder]", "Mod1Directory=3857664985,True,3857664985", "Mod2Directory=3849057685,True,3849057685" });
        var console = Console.Out;
        try
        {
            var log = new StringWriter();
            Console.SetOut(log);
            start.Invoke(null, new object[] { game, "0", "", settings });
            Check(log.ToString().Contains("UnrepHandoff=0") && !(bool)active.GetValue(null), "off says so and patches nothing");
            log = new StringWriter();
            Console.SetOut(log);
            start.Invoke(null, new object[] { game, "1", "", settings });
            Check(log.ToString().Contains("not enabled") && !(bool)active.GetValue(null), "without [CT] UNREP: says so and patches nothing");
        }
        finally { Console.SetOut(console); File.Delete(settings); }
    }
}
