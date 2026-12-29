using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Remoting.Messaging;
using System.Runtime.Remoting.Proxies;

// Runs GCO's land war in Dynamic Campaign Mod's own campaign simulation, without
// Unity: every formation's place on the grid, then the fronts day by day.
// The unit list is a stand-in (every ship is worth 300), so sea battles, prices
// and supply by sea are not the game's; the land war's own rules are.
// Usage: LandWarRun <flat refs> <DynamicCampaignMod.dll> <campaign.json> <lowres.raw> [days] [player side] [--every N] [--runtime SEST.RuntimeFixes.dll]
//        [--ground-forces <folder>] [--construction <folder>] [--fields | --all]
// The last two take the installed folders of Expanded Ground Forces (Workshop
// 3847479552) and DCM Buildings (3849094699) and put their own hooks in, as in the
// game. --fields and --all turn on Construction's "pre-generate" choices. Hooks
// into windows cannot work here, so messages about those are expected.
static class LandWarRun
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static Assembly dcm;
    static Type T(string name) => dcm.GetType("DynamicCampaignMod." + name, true);
    static object Get(object value, string name)
    {
        for (Type t = value.GetType(); t != null; t = t.BaseType)
        {
            if (t.GetField(name, All) is FieldInfo f) return f.GetValue(value);
            if (t.GetProperty(name, All) is PropertyInfo p) return p.GetValue(value, null);
        }
        throw new MissingMemberException(value.GetType().FullName, name);
    }
    static void Set(object value, string name, object to) => value.GetType().GetField(name, All).SetValue(value, to);
    static object New(Type t) => Activator.CreateInstance(t, true);
    static object Call(object on, string method, params object[] args)
    {
        var m = on.GetType().GetMethods(All).First(x => x.Name == method && x.GetParameters().Length == args.Length);
        try { return m.Invoke(on, args); } catch (TargetInvocationException ex) { throw ex.InnerException; }
    }

    sealed class Units : RealProxy
    {
        readonly Dictionary<string, object> made = new Dictionary<string, object>();
        internal Units() : base(T("Core.Data.IUnitCatalog")) { }
        public override IMessage Invoke(IMessage message)
        {
            var call = (IMethodCallMessage)message;
            var method = (MethodInfo)call.MethodBase;
            string unit = call.InArgs.Length > 0 ? call.InArgs[0] as string ?? "" : "", key = method.Name + "|" + unit;
            if (!made.TryGetValue(key, out object value))
            {
                switch (method.Name)
                {
                    case "Ship":
                        value = New(T("Core.Data.ShipSpec"));
                        Set(value, "IniName", unit); Set(value, "FuelT", 1000.0); Set(value, "EnduranceNm", 6000.0); Set(value, "Value", 300.0); Set(value, "IsMobile", true);
                        ((Dictionary<string, int>)Get(value, "Ammo"))["gun"] = 100;
                        break;
                    case "Aircraft": value = New(T("Core.Data.AircraftSpec")); Set(value, "IniName", unit); Set(value, "DisplayName", unit); break;
                    case "Weapon": value = New(T("Core.Data.WeaponSpec")); Set(value, "Key", unit); break;
                    case "DisplayName": case "AmmoName": value = unit; break;
                    case "ShipSpeedKnots": value = 20.0; break;
                    case "IsSubmarine": value = new[] { "_ssn", "_ssk", "_ss_", "ssb", "ssg" }.Any(unit.Contains); break;
                    case "Equals": value = false; break;
                    case "GetHashCode": value = 1; break;
                    default: value = method.ReturnType.IsValueType && method.ReturnType != typeof(void) ? Activator.CreateInstance(method.ReturnType) : null; break;
                }
                made[key] = value;
            }
            return new ReturnMessage(value, null, 0, call.LogicalCallContext, call);
        }
    }

    static int Main(string[] args)
    {
        var plain = args.Where((a, i) => !a.StartsWith("--") && (i == 0 || args[i - 1] != "--every" && args[i - 1] != "--runtime" && args[i - 1] != "--ground-forces" && args[i - 1] != "--construction")).ToArray();
        int at = Array.IndexOf(args, "--every"), every = at < 0 ? 1 : int.Parse(args[at + 1]);
        string refs = Path.GetFullPath(plain[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Assembly.LoadFrom(Path.Combine(refs, "Seapower-Scripts.dll"));
        dcm = Assembly.LoadFrom(Path.GetFullPath(plain[1]));
        int fixes = Array.IndexOf(args, "--runtime");
        if (fixes >= 0) Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        if (fixes >= 0) Assembly.LoadFrom(Path.GetFullPath(args[fixes + 1])).GetType("Sest.RuntimeFixes.WorldLand", true).GetMethod("Install", All).Invoke(null, new object[] { dcm });
        double days = plain.Length > 4 ? double.Parse(plain[4], System.Globalization.CultureInfo.InvariantCulture) : 2;
        string player = plain.Length > 5 ? plain[5] : "blue";

        if (args.Contains("--ground-forces") || args.Contains("--construction")) AddOns(args, refs);
        var clock = Stopwatch.StartNew();
        object definition = T("Core.Data.CampaignDefinition").GetMethods(All).First(m => m.IsStatic && m.ReturnType.Name == "CampaignDefinition" && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType == typeof(string) && m.Name != "FromText").Invoke(null, new object[] { Path.GetFullPath(plain[2]) });
        object bounds = Get(definition, "bounds");
        object map = T("Core.Geo.Heightmap").GetMethod("Load", All).Invoke(null, new[] { bounds, Path.GetFullPath(plain[3]) });
        map = Call(map, "Carve", Get(definition, "straits"));    // as the game does before it plans a route
        object nav = T("Core.Geo.NavGrid").GetConstructors(All).First(c => c.GetParameters().Length == 2).Invoke(new[] { map, bounds });
        object units = new Units().GetTransparentProxy();
        object options = New(T("Core.State.StartOptions"));
        Set(options, "PlayerSideId", player); Set(options, "GroupSeed", 7); Set(options, "NewRules", true);
        Set(options, "Mode", Enum.Parse(T("Core.State.CampaignMode"), "TheatreCommander"));
        object state = T("Core.Sim.StateFactory").GetMethod("Create", All).Invoke(null, new[] { definition, units, options });
        object sim = T("Core.Sim.CampaignSim").GetConstructors(All).First(c => c.GetParameters().Length == 3).Invoke(new[] { state, nav, units });
        object refused = T("Core.Sim.GameStart").GetMethod("Apply", All).Invoke(null, new[] { sim, options });
        if (refused != null) { Console.WriteLine("the campaign does not start: " + refused); return 1; }
        T("Game.Session.CampaignSession").GetProperty("Sim", All).SetValue(null, sim, null);
        Call(sim, "Open");
        object fronts = Get(Get(sim, "Invasions"), "Fronts");
        if (!(bool)Get(fronts, "On")) { Console.WriteLine("the land war is off"); return 1; }
        Console.WriteLine("started in " + clock.Elapsed.TotalSeconds.ToString("0.0") + " s; " + Call(Get(fronts, "Map"), "Summary"));
        var lanes = ((IEnumerable)Get(Get(Get(sim, "Lanes"), "Network"), "Lanes")).Cast<object>().ToList();
        Console.WriteLine(lanes.Count + " sea supply lanes, " + lanes.Sum(l => (double)Get(l, "LengthNm")).ToString("0") + " nm");
        if (args.Contains("--lanes")) foreach (object l in lanes) Console.WriteLine("  " + Get(l, "SideId") + " " + Get(l, "Key") + " " + ((double)Get(l, "LengthNm")).ToString("0"));
        foreach (string w in (IEnumerable<string>)Get(sim, "LandWarnings")) Console.WriteLine("  warning: " + w);

        // Where each formation starts, and on whose land.
        object land = Get(fronts, "Map");
        var cells = ((IEnumerable)Get(land, "Cells")).Cast<object>().ToDictionary(c => (string)Get(c, "Id"));
        Func<object, string> ownerOf = c => (string)Call(fronts, "OwnerOf", c);
        IList<object> Divisions() => ((IEnumerable)Get(Get(state, "Fronts"), "Divisions")).Cast<object>().ToList();
        int wrong = 0;
        foreach (object d in Divisions())
        {
            string id = (string)Get(d, "CellId");
            if (!cells.TryGetValue(id, out object cell)) { wrong++; Console.WriteLine("  OFF THE GRID: " + Get(d, "Name")); }
            else if (ownerOf(cell) != (string)Get(d, "SideId")) { wrong++; Console.WriteLine("  ON ENEMY LAND: " + Get(d, "Name") + " in " + Get(cell, "Country")); }
        }
        Console.WriteLine(Divisions().Count + " formations placed, " + wrong + " wrongly");

        var begin = (DateTime)Get(state, "Now");
        // Nobody plays the naval battles here: a contact, a merge or a decided war would stop the clock.
        int passed = 0;
        void Pass(object of)
        {
            if (Get(of, "PendingEngagement") != null) { Set(of, "PendingEngagement", null); passed++; }
            if (Get(of, "PendingMerge") != null) Set(of, "PendingMerge", null);
        }
        void Show(int day)
        {
            Console.WriteLine("day " + day + " (" + clock.Elapsed.TotalSeconds.ToString("0") + " s): " + Call(fronts, "Summary"));
            foreach (object key in (IEnumerable)Get(fronts, "Keys"))
            {
                var held = (int[])Get(key, "Held");
                if (held.Count(h => h > 0) < 2) continue;
                var mine = ((IEnumerable<int>)Get(key, "Cells")).ToList();
                var all = ((IEnumerable)Get(land, "Cells")).Cast<object>().ToList();
                var lost = mine.Select(i => all[i]).Where(c => ownerOf(c) != (string)Get(c, "StartSide")).GroupBy(c => (string)Get(c, "Country")).Select(g => g.Key + " -" + g.Count());
                var here = new HashSet<string>(mine.Select(i => (string)Get(all[i], "Id")));
                var forces = Divisions().Where(d => here.Contains((string)Get(d, "CellId"))).GroupBy(d => (string)Get(d, "SideId")).OrderBy(g => g.Key).Select(g => g.Key + " " + g.Count() + " at " + g.Average(d => (double)Get(d, "Strength")).ToString("0") + "%");
                Console.WriteLine("  " + Get(key, "Name") + ": held " + string.Join("/", held) + "; lost: " + string.Join(", ", lost) + "; " + string.Join(", ", forces));
            }
        }
        Show(0);
        Buyable(definition);
        for (int day = 1; day <= days; day++)
        {
            for (var t = (DateTime)Get(state, "Now"); t < begin.AddDays(day);) { t = t.AddMinutes(30); Call(sim, "Advance", t); Pass(state); }
            if (day % every == 0 || day == (int)days) { Show(day); Sites(state); }
        }
        Console.WriteLine(passed + " naval contacts passed by; the clock stands at " + ((DateTime)Get(state, "Now")).ToString("yyyy-MM-dd HH:mm") + ", " + ((DateTime)Get(state, "Now") - begin).TotalDays.ToString("0.0") + " days in");
        object will = Get(Get(state, "WarWill"), "Will");
        if (will is IDictionary table) foreach (DictionaryEntry w in table) Console.WriteLine("war will " + w.Key + ": " + w.Value);
        return wrong == 0 ? 0 : 1;
    }

    // ---- The two land add-ons ---------------------------------------------

    static Assembly ground, construction;

    static Type Of(Assembly a, string type) => a.GetTypes().First(t => t.Name == type);
    static object Static(Type t, string member, params object[] args)
    {
        var m = t.GetMethods(All).First(x => x.IsStatic && x.Name == member && x.GetParameters().Length == args.Length);
        try { return m.Invoke(null, args); } catch (TargetInvocationException ex) { throw ex.InnerException; }
    }

    static void AddOns(string[] args, string refs)
    {
        string Folder(string name) { int i = Array.IndexOf(args, name); return i < 0 ? null : Path.GetFullPath(args[i + 1]); }
        string army = Folder("--ground-forces"), works = Folder("--construction");
        var harmony = Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll")).GetType("HarmonyLib.Harmony", true);
        var logger = Assembly.LoadFrom(Path.Combine(refs, "BepInEx.dll")).GetType("BepInEx.Logging.Logger", true);
        object Log(string name)
        {
            object source = logger.GetMethod("CreateLogSource", All).Invoke(null, new object[] { name });
            var said = source.GetType().GetEvent("LogEvent");
            said.AddEventHandler(source, Delegate.CreateDelegate(said.EventHandlerType, typeof(LandWarRun).GetMethod(nameof(Logged), All)));
            return source;
        }
        if (army != null)
        {
            ground = Assembly.LoadFrom(Path.Combine(army, "DCMGroundForces.dll"));
            Of(ground, "Plugin").GetField("Log", All).SetValue(null, Log("ground forces"));
            try { Static(Of(ground, "GroundForces"), "Apply", Activator.CreateInstance(harmony, "landwarrun.ground")); }
            catch (Exception ex) { Console.WriteLine("  ground forces, hooks: " + ex.Message); }
        }
        if (works != null)
        {
            construction = Assembly.LoadFrom(Path.Combine(works, "DCMBuildings.dll"));
            Of(construction, "Plugin").GetField("Log", All).SetValue(null, Log("construction"));
            Of(construction, "Plugin").GetField("Folder", All)?.SetValue(null, works);
            Static(Of(construction, "Config"), "Load");
            // Its map signs make their colours in the game's window system, which is not here.
            var patch = harmony.GetMethods(All).First(m => m.Name == "Patch" && !m.IsStatic);
            var with = harmony.Assembly.GetType("HarmonyLib.HarmonyMethod", true);
            foreach (var make in Assembly.Load("Noesis.NoesisGUI").GetType("Noesis.SolidColorBrush", true).GetConstructors(All).Where(c => !c.IsStatic))
            {
                var ways = new object[patch.GetParameters().Length];
                ways[0] = make;
                ways[1] = Activator.CreateInstance(with, typeof(LandWarRun).GetMethod(nameof(Skip), All));
                patch.Invoke(Activator.CreateInstance(harmony, "landwarrun.construction"), ways);
            }
            try { Static(Of(construction, "Patches"), "Apply"); }
            catch (Exception ex) { Console.WriteLine("  construction, hooks: " + ex.Message); }
            var options = Of(construction, "CampaignOptions");
            if (args.Contains("--fields")) options.GetField("PreGenerateLandWar", All).SetValue(null, true);
            if (args.Contains("--all")) options.GetField("PreGenerateAll", All).SetValue(null, true);
        }
    }

    static bool Skip() => false;

    static readonly HashSet<string> logged = new HashSet<string>();
    static void Logged(object sender, EventArgs e)
    {
        string line = e.ToString();
        if (logged.Count < 400 && logged.Add(line)) Console.WriteLine("  " + line);
    }

    // The divisions each side can buy, by the add-on's own rules.
    static void Buyable(object definition)
    {
        if (ground == null) return;
        var rules = ground.GetTypes().First(t => t.GetMethod("KindsOf", All) != null);
        foreach (string side in new[] { "blue", "red" })
        {
            var kinds = ((IEnumerable)Static(rules, "KindsOf", definition, side)).Cast<object>().ToList();
            Console.WriteLine("  " + side + " can buy " + kinds.Count + " kinds: " + string.Join(", ", kinds.GroupBy(k => Get(k, "Nation")).Select(g => g.Key + " " + g.Count())));
        }
    }

    // What the construction add-on has standing for each side.
    static void Sites(object state)
    {
        if (construction == null) return;
        var asked = new object[] { state, null };
        if (!(bool)Of(construction, "Store").GetMethod("TryGet", All).Invoke(null, asked)) { Console.WriteLine("  construction keeps no record of this campaign"); return; }
        foreach (var side in ((IEnumerable)Get(asked[1], "Installations")).Cast<object>().GroupBy(i => (string)Get(i, "Side")).OrderBy(g => g.Key))
            Console.WriteLine("  sites " + side.Key + ": " + string.Join(", ", side.GroupBy(i => (string)Get(i, "Type")).OrderByDescending(g => g.Count()).Select(g => g.Key + " " + g.Count())));
        var taken = ((IEnumerable)Get(asked[1], "Installations")).Cast<object>().Select(i => (string)Get(i, "Name") + " (" + Get(i, "Side") + ")").Where(n => n.StartsWith("Captured ")).ToList();
        if (taken.Count > 0) Console.WriteLine("  taken: " + string.Join(", ", taken.Take(60)));
    }
}
