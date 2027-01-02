using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Remoting.Messaging;
using System.Runtime.Remoting.Proxies;

// GCO's satellites (SpaceRules.cs, SpaceOrbits.cs, SpaceStations.cs, WorldSpace.cs,
// SpacePage.cs) on the real DynamicCampaignMod.dll: DCM's own campaign simulation
// runs the United States and Japan against China and Russia without Unity, as
// LandMissilesTests.cs does. Nothing is drawn.
// Usage: WorldSpaceTests <flat refs> <SEST.RuntimeFixes.dll> <DynamicCampaignMod.dll> <campaign.json>
static class WorldSpaceTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    // Reach from and to in nautical miles, and knots, as the rounds' files have them.
    static readonly Dictionary<string, double[]> Rounds = new Dictionary<string, double[]>
    {
        ["mno_lgm-30g"] = new[] { 1000.0, 7560, 13034 }, ["ru_rs28_sarmat"] = new[] { 2000.0, 8000, 14700 },
        ["wp_ss-27"] = new[] { 100.0, 5950, 14600 }, ["pla_df-41"] = new[] { 100.0, 8100, 14600 },
        [Cruise] = new[] { 5.0, 1500, 480 }
    };
    const string Cruise = "test_cruise", Shooter = "test_cruiser", Bomber = "test_bomber";
    static int checks;
    static Assembly dcm, rt;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception(why); }
    static Type T(string name) => dcm.GetType("DynamicCampaignMod." + name, true);
    static Type R(string name) => rt.GetType("Sest.RuntimeFixes." + name, true);
    static FieldInfo Field(object value, string name)
    {
        for (Type t = value.GetType(); t != null; t = t.BaseType) if (t.GetField(name, All) is FieldInfo f) return f;
        return null;
    }
    static object Get(object value, string name) => Field(value, name) is FieldInfo f ? f.GetValue(value) : value.GetType().GetProperty(name, All).GetValue(value, null);
    static void Set(object value, string name, object to) => Field(value, name).SetValue(value, to);
    static object New(Type t, params object[] args) => args.Length == 0 ? Activator.CreateInstance(t, true) : Activator.CreateInstance(t, All, null, args, null);
    static object Call(object on, string method, params object[] args)
    {
        var type = on as Type ?? on.GetType();
        var m = type.GetMethods(All).Single(x => x.Name == method && x.GetParameters().Length == args.Length &&
            x.GetParameters().Zip(args, (p, a) => a == null ? !p.ParameterType.IsValueType || p.ParameterType.IsGenericType : p.ParameterType.IsInstanceOfType(a) || p.ParameterType.IsByRef).All(ok => ok));
        try { return m.Invoke(on is Type ? null : on, args); }
        catch (TargetInvocationException ex) { throw ex.InnerException; }
    }
    static IEnumerable<object> Each(object list) => ((IEnumerable)list).Cast<object>();

    sealed class Units : RealProxy
    {
        readonly Dictionary<string, object> made = new Dictionary<string, object>();
        internal Units() : base(T("Core.Data.IUnitCatalog")) { }
        public override IMessage Invoke(IMessage message)
        {
            var call = (IMethodCallMessage)message;
            var method = (MethodInfo)call.MethodBase;
            // DCM keeps what it works out for each unit list; one that equals nothing is worked out anew every time.
            if (method.Name == "Equals") return new ReturnMessage(ReferenceEquals(call.InArgs[0], GetTransparentProxy()), null, 0, call.LogicalCallContext, call);
            string unit = call.InArgs.Length > 0 ? call.InArgs[0] as string ?? "" : "", key = method.Name + "|" + unit;
            if (!made.TryGetValue(key, out object value))
            {
                switch (method.Name)
                {
                    case "Ship":
                        value = New(T("Core.Data.ShipSpec"));
                        Set(value, "IniName", unit); Set(value, "FuelT", 1000.0); Set(value, "EnduranceNm", 6000.0); Set(value, "Value", 300.0); Set(value, "IsMobile", true);
                        ((Dictionary<string, int>)Get(value, "Ammo"))["gun"] = 100;
                        if (unit == Shooter) ((Dictionary<string, int>)Get(value, "Ammo"))[Cruise] = 96;
                        break;
                    case "Aircraft": value = New(T("Core.Data.AircraftSpec")); Set(value, "IniName", unit); Set(value, "DisplayName", unit);
                        object loadout = New(T("Core.Data.LoadoutSpec")); Set(loadout, "Name", "Strike"); ((IList)Get(value, "Loadouts")).Add(loadout); break;
                    case "Weapon":
                        value = New(T("Core.Data.WeaponSpec")); Set(value, "Key", unit);
                        if (Rounds.TryGetValue(unit, out var r))
                        {
                            Set(value, "Category", Enum.Parse(T("Core.Data.AmmoCategory"), "Missile")); Set(value, "Land", true); Set(value, "LandInstallation", true);
                            Set(value, "MinRangeNm", r[0]); Set(value, "RangeNm", r[1]); Set(value, "SpeedKnots", r[2]); Set(value, "Power", unit == Cruise ? 64.0 : 300.0);
                        }
                        break;
                    case "DisplayName": case "AmmoName": value = unit; break;
                    case "ShipSpeedKnots": value = 20.0; break;
                    case "IsSubmarine": value = new[] { "_ssn", "_ssk", "_ss_", "ssb", "ssg" }.Any(unit.Contains); break;
                    case "GetHashCode": value = 1; break;
                    default: value = method.ReturnType.IsValueType && method.ReturnType != typeof(void) ? Activator.CreateInstance(method.ReturnType) : null; break;
                }
                made[key] = value;
            }
            return new ReturnMessage(value, null, 0, call.LogicalCallContext, call);
        }
    }

    // The page as the player has it: its lines, and what each arrow does.
    static PageView page;
    static List<string> lines => page.Lines;
    static Dictionary<string, Action<int>> arrows => page.Steps;
    static Dictionary<string, string> shown => page.Values;
    static int redrawn;
    static bool Draw(object state)
    {
        page = page ?? new PageView(rt) { Changed = () => redrawn++ }; page.Clear();
        var orders = R("PageOrders"); orders.GetProperty("Open", All).SetValue(null, "space:any", null); // one of them is open, so that what is armed stays so
        page.Said();
        page.Add(v => PageView.Call(R("SpacePage"), "All", v, state, "blue"));
        page.Orders((System.Collections.IEnumerable)PageView.Call(R("SpacePage"), "Orders", state, "blue"));
        page.Add(v => PageView.Call(R("SpacePage"), "Rule", v, state));
        return lines.Any(l => l.StartsWith("WHAT SATELLITES DO FOR US"));
    }

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        var game = Assembly.LoadFrom(Path.Combine(refs, "Seapower-Scripts.dll"));
        rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        dcm = Assembly.LoadFrom(Path.GetFullPath(args[2]));
        string file = Path.GetFullPath(args[3]);
        Type rulesType = R("SpaceWar"), service = R("SpaceService"), role = R("StationRole");
        object S(string name) => Enum.Parse(service, name);
        var start = new DateTime(2028, 3, 1, 0, 0, 0);

        // 1. The rules alone.
        var own = (Dictionary<string, string>)Call(R("WorldSidesRules"), "Own", Call(R("StormSidecar"), "ParseJson", File.ReadAllText(file).TrimStart('\uFEFF')));
        var stations = Each(R("GroundStation").GetField("All", All).GetValue(null)).ToList();
        Check(stations.Select(s => Get(s, "Id")).Distinct().Count() == stations.Count && stations.Select(s => Get(s, "Name")).Distinct().Count() == stations.Count, "each station has its own id and name");
        Check(stations.Select(s => (int)Get(s, "Order")).Distinct().Count() == stations.Count && stations.All(s => (int)Get(s, "Order") <= -9101 && (int)Get(s, "Order") >= -9299), "and its own number, apart from the missile sites'");
        Check(stations.All(s => own.ContainsKey((string)Get(s, "Nation")) && Math.Abs((double)Get(s, "Lat")) < 85 && Math.Abs((double)Get(s, "Lon")) <= 180), "each stands in a country of the campaign");
        List<string> west = new List<string> { "US", "Japan" }, east = new List<string> { "China", "Russia" };
        object w = New(rulesType);
        double Level(string side, List<string> of, string s, DateTime at) => (double)Call(w, "Level", side, of, S(s), at);
        foreach (var of in new[] { west, east }) foreach (string s in new[] { "Radar", "Camera", "Comms", "Navigation" }) Check(Level(of == west ? "blue" : "red", of, s, start) > 0.99, "both blocs begin well served: " + s);
        Check((double)Call(w, "Eyes", "blue", west, start) == 1 && !(bool)Call(w, "Blind", "red", east, start) && (bool)Call(w, "Links", "blue", west, start) && (double)Call(w, "Aim", "blue", west, start) == 1, "and nothing is held back");
        // China's radar and camera satellites, one number in sest_runtime.ini.
        {
            var number = rulesType.GetProperty("China", All);
            int Has(object of, int s) => ((int[])Call(of, "Of", "China"))[s];
            object old = New(rulesType); Check((int)number.GetValue(null) == 24 && Has(old, 0) == 24 && Has(old, 1) == 24 && Has(old, 2) == 12, "China begins with 24 radar and 24 camera satellites");
            ((int[])Call(old, "Of", "China"))[0] -= 3;
            object Again(Action<Dictionary<string, object>> with) { var kept = (Dictionary<string, object>)Call(old, "Save"); with(kept); return Call(rulesType, "Load", kept); }
            Check(Has(Again(k => { }), 0) == 21 && Has(Again(k => { }), 1) == 24, "a saved game keeps its losses and is not topped up twice");
            object older = Again(k => { k.Remove("china"); foreach (int i in new[] { 0, 1 }) { var f = (List<object>)((Dictionary<string, object>)k["fleet"])["China"]; f[i] = (double)f[i] - 12; } });
            Check(Has(older, 0) == 21 && Has(older, 1) == 24 && Has(older, 2) == 12, "a campaign from before the change gets the new number, less what it lost");
            number.SetValue(null, 12); object undone = Again(k => k["china"] = 24.0);
            Check(Has(New(rulesType), 1) == 12 && Has(undone, 0) == 9 && Has(undone, 1) == 12, "and 12 in the ini takes it back");
            number.SetValue(null, 24);
        }
        var small = new List<string> { "Vietnam" };
        Check((double)Call(w, "Eyes", "blue", small, start) == 1 && (bool)Call(w, "Warned", "blue", small, start), "a country that had little is not blind for it");

        // Ground stations.
        foreach (object g in stations.Where(g => (string)Get(g, "Nation") == "China" || (string)Get(g, "Nation") == "Russia")) Call(w, "Close", Get(g, "Id"), start.AddHours(48));
        Check(Math.Abs((double)Call(w, "Ground", east, S("Radar"), start) - 0.4) < 1e-9 && (double)Call(w, "Ground", east, S("Radar"), start.AddHours(49)) == 1, "with every station out, two fifths are left, for a time");
        Check((int)Call(w, "Jammers", east, 0, start) == 0 && (int)Call(w, "Jammers", east, 2, start) == 2, "their transmitters are out too, but not built ones");
        Call(w, "Forget", start.AddHours(49)); Check(((IDictionary)Get(w, "Shut")).Count == 0, "then forgotten");
        Check((double)Call(R("GroundStation"), "OutHours", 99.0) == 0 && (double)Call(R("GroundStation"), "OutHours", 1000.0) == 120 && (double)Call(R("GroundStation"), "OutHours", 90000.0) == 240, "out for up to ten days");

        // Jamming.
        int free = (int)Call(w, "JamsFree", "blue", west, 1, start);
        Check(free == 3, "three at once at most: " + free);
        Check(Call(w, "Disturb", "blue", west, 1, S("Signals"), start) != null && Call(w, "Disturb", "blue", west, 1, S("Warning"), start) != null, "listeners and warning cannot be jammed");
        for (int i = 0; i < 3; i++) Check(Call(w, "Disturb", "blue", west, 1, S("Radar"), start) == null, "jammed");
        Check(Call(w, "Disturb", "blue", west, 1, S("Radar"), start) != null, "no fourth");
        Check(Math.Abs((double)Call(w, "Share", "red", east, S("Radar"), start.AddHours(1)) - Math.Pow(0.65, 3)) < 1e-9 && (double)Call(w, "Share", "blue", west, S("Radar"), start.AddHours(1)) == 1 && (double)Call(w, "Share", "red", east, S("Radar"), start.AddHours(13)) == 1, "the enemy's radar satellites suffer, for half a day");
        Check((int)Call(w, "JamsFree", "blue", west, 1, start.AddHours(13)) == 0 && (int)Call(w, "JamsFree", "blue", west, 1, start.AddHours(25)) == 3, "and the transmitters rest as long");

        // Launches.
        object pad = ((IList)Call(w, "Pads", west, start))[0];
        string nation = (string)Get(pad, "Nation");
        int had = (int)Call(w, "Count", west, S("Radar"));
        Call(w, "Send", "blue", pad, S("Radar"), start);
        Check(!Each(Call(w, "Pads", west, start)).Contains(pad) && Each(Call(w, "Up", start.AddDays(3))).Count() == 0 && Each(Call(w, "Up", start.AddDays(4))).Count() == 1 && (int)Call(w, "Count", west, S("Radar")) == had + 2, "two more after four days");
        Call(w, "Send", "blue", pad, S("Radar"), start); Call(w, "Close", Get(pad, "Id"), start.AddDays(6));
        Check(Each(Call(w, "Up", start.AddDays(4))).Count() == 0 && Each(Call(w, "Up", start.AddDays(7))).Count() == 1, "a struck pad delays the rocket");
        for (int i = 0; i < 2; i++) { Call(w, "Send", "blue", pad, S("Radar"), start); Call(w, "Up", start.AddDays(8)); }
        Check(!(bool)Call(w, "Room", nation, S("Radar")) && (bool)Call(w, "Room", nation, S("Camera")), "eight more than it began with, no more");

        // Shooting down.
        Check(!(bool)Call(w, "Open", "blue") && (bool)Call(rulesType, "Losing", 600.0, 1000.0, 700.0) && !(bool)Call(rulesType, "Losing", 610.0, 1000.0, 700.0) && !(bool)Call(rulesType, "Losing", 600.0, 1000.0, 500.0), "locked until at 60 % and behind");
        Check((bool)Call(w, "Release", "blue", "ordered", start) && !(bool)Call(w, "Release", "blue", "first", start) && (bool)Call(w, "Open", "blue") && !(bool)Call(w, "Open", "red"), "released once, for one side");
        int radars = (int)Call(w, "Count", east, S("Radar"));
        Check((string)Call(w, "Target", east, S("Radar")) == "China" && !(bool)Call(w, "Hit", "blue", "China", S("Radar"), 0.75, 0.8) && (bool)Call(w, "Hit", "blue", "China", S("Radar"), 0.75, 0.7) && !(bool)Call(w, "Hit", "blue", "China", S("Navigation"), 1.0, 0.0), "the dice decide; navigation is out of reach");
        Check((int)Call(w, "Count", east, S("Radar")) == radars - 1 && (double)Get(w, "Debris") == 1, "one fewer, and fragments");
        for (int i = 0; i < 24; i++) if (Call(w, "Target", east, S("Radar")) is string n) Call(w, "Hit", "blue", n, S("Radar"), 1.0, 0.0);
        for (int i = 0; i < 24; i++) if (Call(w, "Target", east, S("Signals")) is string n) Call(w, "Hit", "blue", n, S("Signals"), 1.0, 0.0);
        Check((bool)Call(w, "Blind", "red", east, start) && !(bool)Call(w, "Blind", "blue", west, start), "with radar and signals gone, Red is blind");
        Call(w, "Wears", start); int cameras = (int)Call(w, "Count", west, S("Camera"));
        var worn = Each(Call(w, "Wears", start.AddDays(20))).ToList();
        Console.WriteLine("  fragments of " + Get(w, "Debris") + " satellites after 20 days: " + worn.Count + " more lost");
        Check(worn.Count > 0 && (int)Call(w, "Count", west, S("Camera")) < cameras, "fragments hit the shooter's own satellites too");

        // Saved.
        Call(w, "Disturb", "red", east, 0, S("Comms"), start.AddHours(30)); Call(w, "Send", "red", ((IList)Call(w, "Pads", east, start))[0], S("Camera"), start);
        object ask = New(rulesType.GetNestedType("Ask", All)); Set(ask, "Place", "x"); Set(ask, "Name", "Here"); Set(ask, "Given", start); Set(ask, "At", start.AddHours(3)); ((IList)Get(w, "Asks")).Add(ask);
        object look = New(rulesType.GetNestedType("Look", All)); Set(look, "Side", "blue"); Set(look, "Source", "satellite x"); Set(look, "Mover", 7); Set(look, "Lat", 12.5); Set(look, "Known", true); Set(look, "Seen", start); Set(look, "At", start.AddHours(1)); ((IList)Get(w, "Looks")).Add(look);
        string Text(object s) => (string)Call(R("WorldSidesRules"), "Json", Call(s, "Save"));
        object back = Call(rulesType, "Load", Call(R("StormSidecar"), "ParseJson", Text(w)));
        Check(Text(back) == Text(w) && Text(w).Length > 500, "all of it is saved and read again");
        var later = (Dictionary<string, object>)Call(R("StormSidecar"), "ParseJson", Text(w)); later["format"] = "mno-space/2";
        Check(Call(rulesType, "Load", later) == null, "a later version's record is left alone");

        // Without the lines by satellite.
        object cut = New(rulesType); foreach (object g in stations.Where(g => west.Contains((string)Get(g, "Nation")))) Call(cut, "Close", Get(g, "Id"), start.AddHours(48));
        Call(cut, "Disturb", "red", east, 0, S("Comms"), start);
        Check(!(bool)Call(cut, "Links", "blue", west, start) && (double)Call(cut, "Delay", 0, "blue", west, start) > 80 && !(bool)Call(cut, "Warned", "blue", west, start) && (double)Call(cut, "Aim", "blue", west, start) < 0.85, "missiles get no updates, pictures come later, no warning, worse aim");

        // The burst.
        int ours = (int)Call(w, "Count", west, S("Camera")), far = (int)Call(w, "Count", west, S("Navigation"));
        Check((int)Call(w, "Blast", start) > 20 && (int)Call(w, "Count", west, S("Camera")) < ours / 2 && (int)Call(w, "Count", west, S("Navigation")) == far, "a burst takes the low ones, of every country, and not the far ones");

        // By rank.
        double[] reach = Enumerable.Range(0, 6).Select(r => (double)Call(rulesType, "ReachNm", r)).ToArray(), wait = Enumerable.Range(0, 6).Select(r => (double)Call(rulesType, "Minutes", r)).ToArray();
        Check(reach.Zip(reach.Skip(1), (a, b) => a <= b).All(x => x) && wait.Zip(wait.Skip(1), (a, b) => a >= b).All(x => x), "a higher rank sees farther and sooner");

        // Orbits: how often a place is passed.
        w = New(rulesType);
        object[] Flying(List<string> of, string side) => Each(Call(w, "Groups", of)).Select(g => Call(R("SpaceOrbit"), "Of", g, side, "test")).ToArray();
        var found = (IList)New(typeof(List<>).MakeGenericType(R("SpacePass")));
        foreach (object o in Flying(west, "blue")) Call(R("SpacePass"), "Into", found, o, start, start.AddDays(4));
        foreach (string s in new[] { "Radar", "Camera", "Signals" })
        {
            double looks = Each(found).Count(p => Get(Get(p, "Orbit"), "Service").Equals(S(s)) && (bool)Call(p, "Covers", 20.0, 121.0, 0.0)) / 4.0;
            Console.WriteLine("  " + s + ": " + looks.ToString("0.0") + " looks a day at 20N 121E");
            Check(looks >= (s == "Camera" ? 0.5 : 1) && looks <= 14, "a believable number of looks: " + looks);
        }
        object pass = found[3]; double[] la = (double[])Get(pass, "Lat"), lo = (double[])Get(pass, "Lon");
        object radarPass = Each(found).First(p => Get(Get(p, "Orbit"), "Service").Equals(S("Radar")));
        la = (double[])Get(radarPass, "Lat"); lo = (double[])Get(radarPass, "Lon");
        Check((bool)Call(radarPass, "Covers", la[15], lo[15], 0.0) && !(bool)Call(radarPass, "Covers", -la[15], lo[15] + 180, 0.0), "what lies under it, and not the other side of the globe");
        Check((double)Call(R("SpaceOrbit"), "Sun", 20.0, 120.0, new DateTime(2028, 3, 1, 4, 0, 0)) > 50 && (double)Call(R("SpaceOrbit"), "Sun", 20.0, 120.0, new DateTime(2028, 3, 1, 16, 0, 0)) < 0, "noon and midnight");

        if (dcm.GetType("DynamicCampaignMod.UI.Start.StartPage", false) == null)
        {
            Call(R("WorldSpace"), "Bind", dcm);
            Console.WriteLine("World space: " + checks + " rule checks passed; members found in this older Dynamic Campaign Mod, no war run.");
            return;
        }

        // 2. Dynamic Campaign Mod's own campaign.
        var choice = R("WorldSideChoice");
        choice.GetField("game", All).SetValue(null, game);
        Call(choice, "Bind", dcm);
        Call(R("WorldScore"), "Install", dcm); Call(R("WorldNuclear"), "Install", dcm); Call(R("WorldSpace"), "Install", dcm);
        void Runs() => Check(new[] { "WorldSpace", "WorldNuclear", "WorldScore", "LandMissiles", "MissileSiteStrikes" }.All(t => !(bool)R(t).GetField("stopped", All).GetValue(null)), "nothing stopped itself");
        Check((bool)R("WorldSpace").GetProperty("Struck", All).GetValue(null, null), "installed, and the stations can be struck");
        object units = new Units().GetTransparentProxy();
        object[] War(string mode, string blue, string red)
        {
            object plan = Call(choice, "Make", file, own.Keys.ToDictionary(n => n, n => blue.Split(' ').Contains(n) ? "blue" : red.Split(' ').Contains(n) ? "red" : "neutral"));
            object map = Call(T("Core.Geo.Heightmap"), "Made", Get(plan, "bounds"), (Func<double, double, short>)((a, o) => -2000));
            object nav = T("Core.Geo.NavGrid").GetConstructors(All).First(c => c.GetParameters().Length == 2).Invoke(new[] { map, Get(plan, "bounds") });
            object options = New(T("Core.State.StartOptions"));
            Set(options, "PlayerSideId", "blue"); Set(options, "GroupSeed", 7); Set(options, "NewRules", true);
            Set(options, "Mode", Enum.Parse(T("Core.State.CampaignMode"), "TheatreCommander"));
            object made = T("Core.Sim.StateFactory").GetMethod("Create", All).Invoke(null, new[] { plan, units, options });
            object run = T("Core.Sim.CampaignSim").GetConstructors(All).First(c => c.GetParameters().Length == 3).Invoke(new[] { made, nav, units });
            Check(T("Core.Sim.GameStart").GetMethod("Apply", All).Invoke(null, new[] { run, options }) == null, "the war starts");
            Call(run, "Open");
            Set(made, "Mode", Enum.Parse(T("Core.State.CampaignMode"), mode));
            return new[] { run, made, plan };
        }
        var war = War("TheatreCommander", "US Japan", "China Russia");
        object sim = war[0], state = war[1], definition = war[2], score = Call(R("WorldScore"), "ScoreOf", state); w = Get(score, "Space");
        DateTime Now() => (DateTime)Get(state, "Now");
        void Run(double hours) { for (var end = Now().AddHours(hours); Now() < end; ) { Set(state, "PendingEngagement", null); Set(state, "PendingMerge", null); var was = Now(); Call(sim, "Advance", was.AddMinutes(10)); Runs(); if (Now() <= was) throw new Exception("the clock stands still at " + was); } }
        List<string> Told() => Each(Get(state, "Messages")).Where(m => (string)Get(m, "SideId") == "blue").Select(m => (string)Get(m, "Text")).ToList();
        string Signed() => (string)Call(R("PageOrders"), "Signature", state, Now()) + Call(R("SpacePage"), "Signature", state);
        void Press(string row, int step) { int n = redrawn; string was = Signed(); arrows[row](step); Runs(); Check(redrawn == n + 1, row + " draws the page again"); Signed(); Draw(state); }
        IDictionary Contacts(string side) => (IDictionary)Get(Call(state, "IntelOf", side), "Contacts");
        object Hostile() => Each(Get(state, "TaskForces")).First(f => (string)Get(f, "SideId") == "red");
        Check((bool)Get(definition, "fogOfWar"), "the campaign has fog of war");

        // What the map shows (WorldSpaceView.cs), before the clock has moved and after.
        var ws0 = R("WorldSpace"); var sent = (IList)New(typeof(List<>).MakeGenericType(R("SpaceCraft")));
        object Sight(double hours = 0, object chosen = null, string city = null) { sent.Clear(); object seen = ws0.GetMethod("Sight", All).Invoke(null, new[] { sim, chosen, Now().AddHours(hours), sent, city }); Runs(); return seen; }
        var opened = Now();
        Check(ws0.GetField("day", All).GetValue(null) == null || !ReferenceEquals(Get(ws0.GetField("day", All).GetValue(null), "State"), state), "no passes yet");
        object sight = Sight();
        Check(sight != null && Now() == opened && ((ICollection)Get(sight, "Crafts")).Count == 18 && (DateTime)Get(state, "SatellitesReportedThrough") == opened, "a campaign that stands still has its satellites on the map");
        Check((bool)ws0.GetMethod("Shows", All).Invoke(null, new[] { sim }) && ((ICollection)Call(ws0, "Receivers", sim)).Count > 0, "and its receiving stations");

        // A day of it.
        var clock = System.Diagnostics.Stopwatch.StartNew();
        Run(24);
        object watch = Get(sim, "Satellites");
        var flying = Each(watch.GetType().GetProperty("All", All).GetValue(watch, null)).ToList();
        Console.WriteLine("  a campaign day in " + clock.Elapsed.TotalSeconds.ToString("0.0") + " s, of which satellites " + R("WorldSpace").GetField("SpentMs", All).GetValue(null) + " ms; " + flying.Count + " groups of satellites, " + ((IList)Get(watch, "_passes")).Count + " passes listed");
        Check((long)R("WorldSpace").GetField("SpentMs", All).GetValue(null) < 2000, "the passes take no time to speak of");
        Check(flying.Count(s => (string)Get(s, "SideId") == "blue") == 9 && flying.Count(s => (string)Get(s, "SideId") == "red") == 9 && flying.All(s => ((string)Get(s, "Id")).StartsWith("mno:")), "each side has its own, and DCM's KH-11 is gone");
        Check(((IList)Get(watch, "_passes")).Count <= 16, "a short list for the map and the Intelligence window");
        object red = Each(Get(definition, "sides")).First(s => (string)Get(s, "id") == "red");
        Check(Each(Call(T("Core.Intel.SatelliteOrbits"), "SetOf", state, red)).All(s => !((string)Get(s, "Id")).StartsWith("mno:")), "asked elsewhere, DCM still gets its own set");
        // Its orbit is the same as ours, so the map draws what we use.
        object any = flying.First(s => (string)Get(s, "SideId") == "blue"), orbit = Call(R("WorldSpace"), "Orbit", any), point = Call(T("Core.Intel.SatelliteOrbits"), "At", any, Now());
        var spot = new object[] { Now(), 0.0, 0.0 }; orbit.GetType().GetMethod("At", All).Invoke(orbit, spot);
        Check(Math.Abs((double)spot[1] - (double)Get(point, "Lat")) < 0.01 && Math.Abs(Math.Cos(((double)spot[2] - (double)Get(point, "Lon")) * Math.PI / 180) - 1) < 1e-4, "DCM draws our satellites where we have them: " + spot[1] + " " + spot[2] + " / " + Get(point, "Lat") + " " + Get(point, "Lon"));
        foreach (string m in Told().Where(m => m.Contains("atellite"))) Console.WriteLine("  > " + m);
        var fixes = Each(Contacts("blue").Values).Where(c => Get(c, "Source") is string s && s.StartsWith("satellite ")).ToList();
        Console.WriteLine("  " + fixes.Count + " of Blue's " + Contacts("blue").Count + " contacts come from satellites");
        Check(fixes.Count > 0 && fixes.All(c => (DateTime)Get(c, "LastSeen") <= Now()), "satellites find ships");
        Check(Told().Count(m => m.StartsWith("Satellites, last") || m.StartsWith("Enemy satellites") || m.Contains("KH-11")) <= 6, "and do not tell of each pass");

        // The map's looks are those that find ships: on a silent sea nothing is changed by looking, and the panel's times come true.
        string kept = Text(w); sight = Sight(); Sight(11.5); var spent = System.Diagnostics.Stopwatch.StartNew(); for (int i = 0; i < 20; i++) Sight(); double each = spent.Elapsed.TotalMilliseconds / 20;
        Check(Text(w) == kept && each < 60, "the map only reads, in " + each.ToString("0.0") + " ms");
        object own1 = Each(Get(state, "TaskForces")).First(f => (string)Get(f, "SideId") == "blue" && (bool)Call(T("Core.Sim.Career"), "Commands", state, f)), own2 = Each(Get(state, "TaskForces")).Last(f => (string)Get(f, "SideId") == "blue");
        Check((string)Get(sight, "Force") == (string)Get(own1, "Name") && (string)Get(Sight(0, own2), "Force") == (string)Get(own2, "Name") && (string)Get(Sight(0, Hostile()), "Force") == (string)Get(own1, "Name"), "the force chosen on the map, and never an enemy's");
        var eyes = Each(Get(ws0.GetField("day", All).GetValue(null), "Passes")).ToList();
        foreach (object over in Each(Get(sight, "Enemy")).Concat(Each(Get(sight, "Own"))))
            Check(eyes.Any(p => ReferenceEquals(Get(p, "Orbit"), Get(over, "Orbit")) && (DateTime)Get(p, "Start") <= (DateTime)Get(over, "At") && (DateTime)Get(p, "End") >= (DateTime)Get(over, "At") && (bool)Call(p, "Covers", (double)Get(over, "Lat"), (double)Get(over, "Lon"), 0.0)), "each look is a pass of the campaign's");
        Console.WriteLine("  the map: " + ((ICollection)Get(sight, "Crafts")).Count + " groups, " + ((ICollection)Get(sight, "Enemy")).Count + " enemy looks at " + Get(sight, "Force") + " in 12 hours, read in " + each.ToString("0.0") + " ms; hears: " + Each(Get(sight, "Crafts")).Count(c => (bool)Get(c, "Hears")));
        Check(Each(Get(sight, "Crafts")).All(c => !(bool)Get(c, "Ours") || !(bool)Get(c, "Hears")), "what our own listeners hear comes with the picture, not before");
        // The ships on the map: those a satellite reported last, and ours under the enemy's passes.
        Call(ws0, "BindSight", T("Core.Intel.SatelliteOrbits").Assembly);
        sight = Sight(); var marked = Each(Get(sight, "Ships")).ToList(); var known = Contacts("blue").Values;
        var fresh = Each(known).Where(c => Get(c, "Source") is string s && s.StartsWith("satellite ") && (Now() - (DateTime)Get(c, "LastSeen")).TotalHours <= 6).ToList();
        int mineSeen = marked.Count(m => (bool)Get(m, "Ours")), theirsFound = marked.Count - mineSeen;
        Console.WriteLine("  ships on the map: " + theirsFound + " groups our satellites found, " + mineSeen + " of ours the enemy's saw");
        Check(theirsFound == fresh.Count && mineSeen > 0, "the map's ships are the reports themselves, no more and no fewer: " + theirsFound + " of " + fresh.Count + ", " + mineSeen);
        Check(marked.Where(m => !(bool)Get(m, "Ours")).All(m => fresh.Any(c => (double)Get(Get(c, "Position"), "Lat") == (double)Get(m, "Lat") && (DateTime)Get(c, "LastSeen") == (DateTime)Get(m, "Seen") && (int)Get(c, "Count") == (int)Get(m, "Ships") && ((string)Get(c, "Source")).Contains(Get(m, "By") + " satellites"))), "where and when they were seen, and by which satellites");
        Check(marked.Where(m => (bool)Get(m, "Ours")).All(m => Each(Get(state, "TaskForces")).Any(f => (string)Get(f, "SideId") == "blue" && (bool)Call(T("Core.Sim.Career"), "Commands", state, f))), "ours are his own");
        Check(((ICollection)Get(sight, "Launches")).Count == 0, "no launch, nothing from the warning satellites");
        // A mark stays where the look was, while the group sails on, and ends after six hours.
        object sailor = Each(Get(state, "TaskForces")).First(f => (string)Get(f, "SideId") == "blue" && (bool)Call(T("Core.Sim.Career"), "Commands", state, f) && ((IDictionary)ws0.GetField("watched", All).GetValue(null)).Contains(Get(f, "Id")));
        object sailed = Get(sailor, "Position"), looked = ((IDictionary)ws0.GetField("watched", All).GetValue(null))[Get(sailor, "Id")]; double seenLat = (double)Get(looked, "Lat"), seenLon = (double)Get(looked, "Lon"); DateTime seenAt = (DateTime)Get(looked, "Seen");
        bool Marked() => Each(Get(Sight(), "Ships")).Any(m => (bool)Get(m, "Ours") && (double)Get(m, "Lat") == seenLat && (double)Get(m, "Lon") == seenLon && (DateTime)Get(m, "Seen") == seenAt);
        Set(sailor, "Position", Call(sailed.GetType(), "Offset", sailed, 90.0, 90.0));
        Check(Marked() == ((Now() - seenAt).TotalHours <= 6), "the enemy's mark stays where he saw the group, not where it is now"); Set(sailor, "Position", sailed);
        ws0.GetField("Climb", All).SetValue(null, (Func<string, double>)(r => r == "pla_df-21d" ? 660000 : r == "wp_ss-26" ? 165000 : r == "wp_3m22_mw" ? 200000 : r == "wp_as-4b" ? 82000 : 0));
        foreach (var (round, knots, hot1) in new[] { ("usn_trident", 12000.0, true), ("pla_df-21d", 6000.0, true), ("wp_ss-26", 2000.0, true), ("wp_3m22_mw", 5292.0, false), ("wp_as-4b", 2400.0, false), ("wp_as-15_nuclear", 550.0, false), ("test_cruise", 480.0, false) })
        {
            object salvo = Activator.CreateInstance(T("Core.State.Salvo"), true); var salvos = (IList)Get(state, "Salvos");
            Set(salvo, "SideId", "red"); Set(salvo, "Weapon", round); Set(salvo, "SpeedKnots", knots); Set(salvo, "LaunchedAt", Now().AddMinutes(-5)); Set(salvo, "LaunchedFrom", Get(Hostile(), "Position"));
            salvos.Add(salvo); object hot = Sight();
            var fleet0 = (IDictionary)Get(w, "Fleet"); var kept0 = fleet0.Keys.Cast<object>().ToDictionary(k => k, k => ((Array)fleet0[k]).Clone());
            foreach (object k in kept0.Keys) ((Array)fleet0[k]).SetValue(Convert.ChangeType(0, ((Array)fleet0[k]).GetType().GetElementType()), 5);
            Check(((ICollection)Get(Sight(), "Launches")).Count == 0, "and nobody sees it without warning satellites");
            foreach (object k in kept0.Keys) Array.Copy((Array)kept0[k], (Array)fleet0[k], ((Array)kept0[k]).Length);
            salvos.Remove(salvo);
            Check(((ICollection)Get(hot, "Launches")).Count == (hot1 ? 1 : 0), "warning satellites see a ballistic missile go, and no cruise missile: " + round);
        }
        // The enemy chosen on the map: at the place of his last report, whatever he has done since, and the order of F11, Orders on a button.
        object met = Each(Get(state, "TaskForces")).First(f => (string)Get(f, "SideId") == "red" && Contacts("blue").Contains(Get(f, "Id")) && Get(Contacts("blue")[Get(f, "Id")], "Kind").ToString() == "Surface"), lastReport = Contacts("blue")[Get(met, "Id")];
        object truth = Get(met, "Position"); Set(met, "Position", Call(truth.GetType(), "Offset", truth, 45.0, 300.0));
        object aim = Get(Sight(0, met), "Target"); Set(met, "Position", truth);
        Check((string)Get(aim, "Place") == "c:" + Get(met, "Id") && (double)Get(aim, "Lat") == (double)Get(Get(lastReport, "Position"), "Lat") && (double)Get(aim, "Lon") == (double)Get(Get(lastReport, "Position"), "Lon"), "where he was reported, not where he is");
        Check((string)Get(aim, "Name") == ((bool)Get(lastReport, "Identified") ? (string)Get(lastReport, "Name") : "the contact you chose"), "and by no name we do not know: " + Get(aim, "Name"));
        foreach (object over in Each(Get(Sight(0, met), "Own"))) Check(eyes.Any(p => ReferenceEquals(Get(p, "Orbit"), Get(over, "Orbit")) && (bool)Call(p, "Covers", (double)Get(aim, "Lat"), (double)Get(aim, "Lon"), 0.0)), "our looks are passes over him");
        object stranger = Each(Get(state, "TaskForces")).FirstOrDefault(f => (string)Get(f, "SideId") == "red" && !Contacts("blue").Contains(Get(f, "Id")));
        if (stranger != null) Check(Get(Get(Sight(0, stranger), "Target"), "Place") == null, "nothing of a group we have no report of");
        Check(Get(Get(Sight(), "Target"), "Place") == null && (string)Get(Get(Sight(), "Target"), "Name") == (string)Get(own1, "Name"), "without one, our looks at his own force");
        object port = Each(Get(definition, "bases")).First(b => (string)Call(state, "OwnerOf", (string)Get(b, "id")) == "red"), home = Each(Get(definition, "bases")).First(b => (string)Call(state, "OwnerOf", (string)Get(b, "id")) == "blue");
        Check((string)Get(Get(Sight(0, null, (string)Get(port, "name")), "Target"), "Place") == (string)Get(port, "id") && Get(Get(Sight(0, null, (string)Get(home, "name")), "Target"), "Place") == null, "an enemy's base, and none of ours");
        var asks = (IList)Get(w, "Asks"); int asked = asks.Count; var turn = ws0.GetMethod("TurnTo", All);
        Check((bool)Get(aim, "May") && ((string)Get(aim, "Order")).StartsWith("Turn a satellite to it: "), "the button: " + Get(aim, "Order"));
        string answer = (string)turn.Invoke(null, new[] { sim, aim }); object turned = Get(Sight(0, met), "Target");
        Check(asks.Count == asked + 1 && answer.StartsWith("A satellite is being turned to the last known place of ") && !(bool)Get(turned, "May") && ((string)Get(turned, "Order")).StartsWith("A satellite is turned to it: pictures at "), "a satellite is turned to him: " + answer + " | " + Get(turned, "Order"));
        Check(turn.Invoke(null, new[] { sim, aim }) == null && asks.Count == asked + 1, "once, however often it is pressed");
        asks.RemoveAt(asked);

        // A group sent on its way: the map's forecast is where the campaign then brings it, and the enemy's looks are those it told.
        object sail = Each(Get(state, "TaskForces")).First(f => (string)Get(f, "SideId") == "blue" && (bool)Call(T("Core.Sim.Career"), "Commands", state, f) && (bool)Get(f, "AtSea") && Get(f, "Convoy") == null);
        object from = Get(sail, "Position"); var legs = (IList)Get(sail, "Route"); legs.Clear();
        foreach (var (bearing, nm) in new[] { (120.0, 150.0), (60.0, 900.0) }) { object leg = New(T("Core.State.RoutePoint")); from = Call(from.GetType(), "Offset", from, bearing, nm); Set(leg, "Point", from); legs.Add(leg); }
        Set(sail, "SpeedKnots", 22.0); var begun = Now(); sight = Sight(0, sail);
        object plan = Get(sight, "Route"); var foretold = Each(Get(sight, "Enemy")).ToList(); double off = 0, sailedNm = 0; int told = 0, missed = 0; var setOut = Get(sail, "Position"); DateTime lastSeen = default;
        Check((bool)Get(plan, "Moves"), "a group with a route has one on the map");
        int pending = 0, arrived = 0, loose = 0;
        for (int i = 0; i < 36; i++)
        {
            Run(1.0 / 6); sight = Sight();
            var there = (double[])Call(plan, "At", Now()); object now = Get(sail, "Position");
            off = Math.Max(off, (double)Call(now.GetType(), "DistanceNm", now, Activator.CreateInstance(now.GetType(), there[0], there[1]))); sailedNm = (double)Call(now.GetType(), "DistanceNm", now, setOut);
            var saw = ((IDictionary)ws0.GetField("watched", All).GetValue(null))[Get(sail, "Id")];
            if (saw != null && (DateTime)Get(saw, "Seen") > begun && (DateTime)Get(saw, "Seen") != lastSeen) { lastSeen = (DateTime)Get(saw, "Seen"); told++; if (!foretold.Any(l => Equals(Get(Get(l, "Orbit"), "Service"), Get(saw, "By")) && Math.Abs(((DateTime)Get(l, "At") - lastSeen).TotalMinutes) <= 26)) missed++; }
            var due = Each(Get(w, "Looks")).Where(l => (string)Get(l, "Side") == "blue" && (DateTime)Get(l, "At") > Now()).ToList();
            var rings = Each(Get(sight, "Crafts")).Where(c => Get(c, "Waiting") != null).ToList();
            pending += rings.Count; arrived += sent.Count; if (due.Count > 0 && rings.Count == 0) loose++;
            Check(rings.All(c => (bool)Get(c, "Ours") && due.Any(l => (DateTime)Get(l, "At") == (DateTime)Get(c, "Waiting"))), "a ring only for pictures that are on their way");
        }
        Console.WriteLine("  the route: " + sailedNm.ToString("0") + " nm in six hours, at most " + off.ToString("0.0") + " nm from the forecast; seen " + told + " times, " + missed + " not foretold");
        Check(sailedNm > 250 && off < 5, "the forecast is where the group then is: " + sailedNm.ToString("0") + ", " + off.ToString("0.0"));
        Check(told > 0 && missed == 0, "and the enemy's looks at it were on the list: " + told + ", " + missed);
        Console.WriteLine("  six hours: pictures waiting " + pending + " times, sent " + arrived + " times");
        Check(pending > 0 && arrived > 0 && loose == 0, "pictures wait at the satellites that took them, and are sent");

        // The page.
        Check(Draw(state), "the page is there");
        foreach (string l in lines.Concat(shown.Select(p => p.Key + " < " + p.Value + " >"))) Console.WriteLine("  | " + l);
        Check(string.Join(",", arrows.Keys) == "Place,Order the look,Against,Jam them,For,Launch,Release,The enemy and our ships", "a theatre commander's orders: " + string.Join(",", arrows.Keys));
        string place = shown["Place"]; Press("Place", 1); Check(shown["Place"] != place, "another place");
        int messages = Told().Count(m => m.StartsWith("The look you asked for") || m.StartsWith("The look at"));
        Press("Order the look", 1);
        Check(((ICollection)Get(w, "Asks")).Count == 1 && lines.Any(l => l.StartsWith("A satellite is being turned to ")), "a look is ordered");
        string signed = Signed(); Press("Jam them", 1);
        Check(((ICollection)Get(w, "Jams")).Count >= 1 && lines.Any(l => l.StartsWith("Jamming the enemy's radar satellites until ")) && Signed() != signed, "jammed");
        var purse = (Dictionary<string, int>)Get(state, "Points"); purse["blue"] = 1000;
        Press("For", 1); Press("Launch", 1);
        Check(((ICollection)Get(w, "Lifts")).Count >= 1 && purse["blue"] == 850, "a launch costs its points: " + purse["blue"]);
        purse["blue"] = 10; Press("Launch", 1); Check(lines.Any(l => l.StartsWith("It costs 150 points")), "and not without");
        Run(5);
        Check(Told().Count(m => m.StartsWith("The look you asked for") || m.StartsWith("The look at")) == messages + 1, "the look brings an answer");
        Signed(); Draw(state); Check(!lines.Any(l => l.StartsWith("A satellite is being turned to ") || l.StartsWith("It costs 150 points")), "and the page no longer says that pictures are on their way");
        foreach (string m in Told().Where(m => m.StartsWith("The look"))) Console.WriteLine("  > " + m);

        // A look at an airfield by night: there is a radar, but only a camera has anything to say of an airfield.
        {
            var ws = R("WorldSpace"); object eye = ws.GetField("day", All).GetValue(null); object sky = Get(eye, "Watch"); var clouds = (MethodInfo)ws.GetField("cloudy", All).GetValue(null);
            object field = null, at = null;
            foreach (object b in Each(Get(definition, "bases")).Where(b => Get(b, "kind").ToString() == "AirBase" && (string)Call(state, "OwnerOf", (string)Get(b, "id")) == "red"))
                if (!(bool)clouds.Invoke(sky, new[] { at = Call(state, "Position", b) })) { field = b; break; }
            Check(field != null, "an airfield under a clear sky");
            double fa = (double)Get(at, "Lat"), fo = (double)Get(at, "Lon");
            double Sun(DateTime t) => (double)R("SpaceOrbit").GetMethod("Sun", All).Invoke(null, new object[] { fa, fo, t });
            var hours = Enumerable.Range(0, 24).Select(h => Now().AddHours(h)).ToList();
            string LookAt(DateTime when)
            {
                object ask = New(R("SpaceWar").GetNestedType("Ask", All)); Set(ask, "Place", Get(field, "id")); Set(ask, "Name", "the airfield"); Set(ask, "Lat", fa); Set(ask, "Lon", fo); Set(ask, "Given", Now().AddHours(-30)); Set(ask, "At", Now());
                ((IList)Get(w, "Asks")).Add(ask); ws.GetMethod("Asked", All).Invoke(null, new object[] { state, w, when }); ((IList)Get(w, "Asks")).Remove(ask); return Told().Last();
            }
            string night = LookAt(hours.OrderBy(Sun).First()), noon = LookAt(hours.OrderByDescending(Sun).First());
            Console.WriteLine("  night > " + night + "\n  noon > " + noon);
            Check(!night.Contains("new pictures") && night.Contains("none of the base itself") && noon.Contains("new pictures"), "no photographs of an airfield by night");
        }

        // Navigation and a cruise missile's weight.
        object strikes = Get(sim, "Strikes");
        var aimField = R("WorldSpace").GetField("aim", All); aimField.SetValue(null, 0.7);
        var weight = new object[] { 1000.0 }; R("WorldSpace").GetMethod("BeforeWreck", All).Invoke(null, weight); aimField.SetValue(null, 0.0);
        Check((double)weight[0] == 700, "a missile without navigation does seven tenths");

        // An enemy that no longer sees.
        bool TruthOf(string s) => (bool)T("Core.Intel.Knowledge").GetMethod("Truth", All).Invoke(null, new object[] { state, s, null });
        bool Truth() => TruthOf("red");
        bool blues = TruthOf("blue");
        Check(Truth(), "the enemy plans on the truth, as DCM has it");
        foreach (string n in east) for (int i = 0; i < 40; i++) { Call(w, "Hit", "blue", n, S("Radar"), 1.0, 0.0); Call(w, "Hit", "blue", n, S("Signals"), 1.0, 0.0); }
        ((IDictionary)Get(w, "Shot")).Clear(); Set(w, "Debris", 0.0);
        Run(1.2);
        Check(!Truth() && Told().Any(m => m.Contains("no longer knows where our ships are")), "blind, he plans on his contacts, and we are told");
        int before = Contacts("red").Count; Run(12);
        flying = Each(watch.GetType().GetProperty("All", All).GetValue(watch, null)).ToList();
        Check(flying.Count(s => (string)Get(s, "SideId") == "red") < 9, "his passes are worked out anew without them");
        Check(TruthOf("blue") == blues, "ours is untouched");
        ((IDictionary)Get(w, "Fleet")).Clear(); Set(w, "Changed", true); Run(1.2);
        Check(Truth() && Told().Any(m => m.EndsWith("satellites see our ships again.")), "and back");
        Draw(state); Press("The enemy and our ships", 1); Check(!Truth() && shown["The enemy and our ships"].StartsWith("has to find"), "he can be made to look for us");
        Run(30); int seenNow = Each(Contacts("red").Values).Count(c => Get(c, "Source") is string s && s.StartsWith("satellite "));
        Console.WriteLine("  hunted: " + seenNow + " of Red's " + Contacts("red").Count + " contacts from his satellites");
        Check(seenNow > 0, "then his satellites give him contacts");
        Draw(state); Press("The enemy and our ships", 1); Check(Truth(), "and back again");

        // Ground stations under attack.
        ((IDictionary)Get(state, "AiSides")).Clear();
        object Point(double a, double o) => New(T("Core.Geo.GeoPoint"), a, o);
        object Put(string side, string nation, string unit, double a, double o)
        {
            object f = New(T("Core.State.TaskForce")), h = New(T("Core.State.Hull"));
            Set(h, "Id", Call(state, "NextShipId")); Set(h, "UnitIni", unit); Set(h, "Name", "Tester"); Set(h, "Fuel", 1.0); ((Dictionary<string, int>)Get(h, "Ammo"))[Cruise] = 96;
            Set(f, "Id", Call(state, "NextId")); Set(f, "SideId", side); Set(f, "Name", side + " cruiser"); Set(f, "Nation", nation); Set(f, "Position", Point(a, o));
            ((IList)Get(f, "Ships")).Add(h); ((IList)Get(state, "TaskForces")).Add(f);
            return f;
        }
        object cruiser = Put("blue", "US", Shooter, 18.5, 112.5);
        List<object> Menu() { var list = (IList)New(typeof(List<>).MakeGenericType(T("UI.Map.OrderEntry"))); T("UI.Map.OrdersMenu").GetMethod("SeaStrikeEntries", All).Invoke(null, new[] { sim, cruiser, list }); Runs(); return Each(Get(list.Cast<object>().Single(e => (string)Get(e, "Key") == "seastrike"), "Children")).ToList(); }
        object sanya = stations.First(s => (string)Get(s, "Id") == "gs_sanya");
        ((IDictionary)T("UI.Map.OrdersMenu").GetField("SalvoSizes", All).GetValue(null))[(int)Get(cruiser, "Id")] = 24;
        var entry = Menu().Single(e => (string)Get(e, "Key") == "seastrike:site:" + Get(sanya, "Order"));
        Console.WriteLine("  [" + Get(entry, "Header") + "] " + Get(entry, "Tip"));
        Check(((string)Get(entry, "Header")).StartsWith("Sanya receiving station (ground station)") && ((string)Get(entry, "Tip")).Contains("puts it") | ((string)Get(entry, "Tip")).Contains("out of action"), "the strike menu has the station");
        Check((string)((Delegate)Get(entry, "Order")).DynamicInvoke() == null, "24 missiles fly");
        Run(3);
        foreach (string m in Told().Where(m => m.Contains("Sanya"))) Console.WriteLine("  > " + m);
        Check((bool)Call(w, "Out", "gs_sanya", Now()), "the station is out of action");
        object report = Each(Get(state, "Reports")).Last(r => (bool)Get(r, "SiteStrike"));
        string stamped = (string)Call(T("Core.Sim.StrikePaper"), "Stamp", report);
        object slip = T("Core.Sim.StrikePaper").GetMethod("TargetOf", All).Invoke(null, new object[] { report, null });
        string slipText = string.Join(" / ", Each(Get(slip, "Boxes")).Select(b => Get(b, "Label") + ": " + Get(b, "Value") + " " + Get(b, "Sub"))) + " / " + Get(slip, "WeightText") + ", " + Get(slip, "WeightNote");
        Console.WriteLine("  [" + stamped + "] " + slipText);
        Check(stamped.StartsWith("STATION OUT ") && slipText.Contains("STATION: OUT "), "and the report says so");
        Draw(state); Check(lines.Any(l => l.StartsWith("Sanya receiving station | China") && l.Contains("out of action until")), "F11 too");

        // Released by losing, and used.
        var will = (IDictionary<string, double>)Get(Get(state, "WarWill"), "Will");
        will["blue"] = 500; will["red"] = 900;
        object hull = Each(Get(cruiser, "Ships")).Single(); var ammo = (Dictionary<string, int>)Get(hull, "Ammo"); ammo["usn_rim-161d"] = 30;
        Run(1.2);
        Check((bool)Call(w, "Open", "blue") && !(bool)Call(w, "Open", "red") && !(bool)Call(Get(score, "Nuclear"), "Open", "blue") && Told().Any(m => m.StartsWith("We are behind in this war: weapons against satellites are released.")), "at half our will, the step before nuclear weapons opens");
        Draw(state); Check(!arrows.ContainsKey("Release") && arrows.ContainsKey("Fire") && !arrows.ContainsKey("Burst"), "the orders follow");
        Press("Fire", 1); Check(shown["Fire"].StartsWith("ARMED") && ammo["usn_rim-161d"] == 30, "one press arms");
        double left = will["blue"]; int count = (int)Call(w, "Count", east, S("Radar"));
        for (int i = 0; i < 12 && (int)Call(w, "Count", east, S("Radar")) == count; i++) { if (shown["Fire"].StartsWith("Safe")) Press("Fire", 1); Press("Fire", 1); }
        foreach (string m in Told().Where(m => m.Contains("shot down") || m.Contains("missed"))) Console.WriteLine("  > " + m);
        Check((int)Call(w, "Count", east, S("Radar")) == count - 1 && ammo["usn_rim-161d"] < 30 && (bool)Call(w, "Open", "red"), "a ship's SM-3 shoots one down, and releases the enemy's");
        Check(will["blue"] < left && (double)Get(((IDictionary)Get(score, "Sides"))["blue"], "ShotFirst") == 1, "the first costs war will and score");
        Check(Math.Abs((double)Call(R("WorldSpace"), "Sm3", "usn_rim-161c") - 0.4) < 1e-9 && (double)Call(R("WorldSpace"), "Sm3", Cruise) == 0, "older SM-3 reach fewer");
        // With the clock stopped every shot is a shot of its own.
        {
            var was = ((IDictionary<string, int[]>)Get(w, "Fleet")).ToDictionary(x => x.Key, x => (int[])x.Value.Clone()); object debris = Get(w, "Debris"); var shot = new Dictionary<string, int>((Dictionary<string, int>)Get(w, "Shot")); double willed = will["blue"];
            Dictionary<string, int> Battery() => new Dictionary<string, int>((Dictionary<string, int>)Get(w, "Fired"));
            var gone = Battery(); ammo["usn_rim-161d"] = 60; string row = "";
            for (int i = 0; i < 24; i++)
            {
                foreach (var x in was) ((IDictionary<string, int[]>)Get(w, "Fleet"))[x.Key] = (int[])x.Value.Clone(); // the same target each time
                row += ((string)R("WorldSpace").GetMethod("Shoot", All).Invoke(null, new[] { state, "blue", S("Radar") })).Contains("shot down") ? "x" : ".";
                if (i == 11) { Set(w, "New", 2); Set(w, "Newest", "20N 120E"); object again = Call(w.GetType(), "Load", Call(R("StormSidecar"), "ParseJson", Text(w))); Check(Text(again) == Text(w), "the count of shots is kept"); Check((int)Get(again, "New") == 2 && (DateTime)Get(again, "ToldAt") == (DateTime)Get(w, "ToldAt"), "and what is still to be told"); Set(w, "New", 0); }
            }
            Console.WriteLine("  24 shots with the clock stopped: " + row);
            Check(row.Contains(".") && row.Contains("x") && !row.Contains("........"), "a miss does not repeat itself");
            foreach (var x in was) ((IDictionary<string, int[]>)Get(w, "Fleet"))[x.Key] = x.Value; Set(w, "Debris", debris); var s2 = (Dictionary<string, int>)Get(w, "Shot"); s2.Clear(); foreach (var x in shot) s2[x.Key] = x.Value; var f2 = (Dictionary<string, int>)Get(w, "Fired"); f2.Clear(); foreach (var x in gone) f2[x.Key] = x.Value; will["blue"] = willed;
        }
        will["blue"] = 700; will["red"] = 900; int shots = ((Dictionary<string, int>)Get(w, "Fired")).Values.Sum();
        Run(60);
        foreach (string m in Told().Where(m => m.Contains("he enemy shot") || m.Contains("being jammed"))) Console.WriteLine("  > " + m);
        Check(((Dictionary<string, int>)Get(w, "Fired")).Values.Sum() > shots, "the enemy answers from ashore");

        // Saved with the campaign.
        object header = New(T("Core.State.CampaignSave").GetNestedType("Header", All)); Set(header, "CampaignId", Get(definition, "id"));
        var read = new object[] { Call(T("Core.State.CampaignSave"), "Write", state, header), definition, null, null };
        object loaded = T("Core.State.CampaignSave").GetMethod("Read", All).Invoke(null, read); Set(loaded, "Definition", definition);
        Check(Text(Get(Call(R("WorldScore"), "ScoreOf", loaded), "Space")) == Text(w), "a saved game keeps it all");

        // The burst in orbit, once nuclear weapons are released.
        will["blue"] = 250; will["red"] = 900; Run(1.5);
        Draw(state); Check(arrows.ContainsKey("Burst"), "nuclear weapons are released, and the what-if is offered");
        int low = (int)Call(w, "Count", west, S("Camera"));
        Press("Burst", 1); Check(shown["Burst"].StartsWith("ARMED") && Get(w, "Burst") == null, "armed"); Press("Burst", 1);
        foreach (string m in Told().Where(m => m.Contains("above the atmosphere"))) Console.WriteLine("  > " + m);
        Check(Get(w, "Burst") != null && (int)Call(w, "Count", west, S("Camera")) < low && (bool)Call(Get(score, "Nuclear"), "Open", "red") && (double)Get(((IDictionary)Get(score, "Sides"))["blue"], "Nuclear") == 1, "it is the use of a nuclear weapon, and takes our own satellites");
        Run(3);

        // An AI side's own strike on a station, from what Dynamic Campaign Mod lets it spare.
        ((IDictionary)Get(w, "Shut")).Clear();
        object raider = Put("red", "China", Shooter, 20.5, 139.5); // 900 nm from Guam
        Call(R("WorldSpace"), "Raid", sim, state, w, "red", "blue", Now());
        var raid = Each(Get(state, "Salvos")).Where(x => (string)Get(x, "SideId") == "red" && (int)Get(x, "SiteOrderId") <= -9101).ToList();
        Console.WriteLine("  raid: " + string.Join(", ", raid.Select(x => Get(x, "Count") + " at " + Get(x, "SiteOrderId"))));
        Check(raid.Count == 1 && (int)Get(raid[0], "Count") <= 8 && (int)Get(raid[0], "Count") >= 4, "the enemy strikes a station of ours with a few missiles");
        will["blue"] = 900;
        Set(w, "Burst", null); ((IDictionary)Get(w, "Fleet")).Clear(); ((IList)Get(w, "Jams")).Clear(); Set(w, "Changed", true);

        // A junior commander.
        Set(state, "Mode", Enum.Parse(T("Core.State.CampaignMode"), "Career")); object career = New(T("Core.State.CareerState")); Set(state, "CareerProgress", career);
        Draw(state);
        Check(string.Join(",", arrows.Keys.Where(k => k != "Place" && k != "Order the look")) == "The enemy and our ships" && lines.Any(l => l.StartsWith("# Jam enemy satellites") && l.EndsWith("Sector commander")), "a task force's commander only asks for looks: " + string.Join(",", arrows.Keys));
        foreach (string order in new[] { "Jam", "Launch", "Fire" }) Check(((string)Call(R("WorldSpace"), order, state, "blue", S("Radar"))).StartsWith("The order was refused"), "nor behind the page's back");
        Check(((string)Call(R("WorldSpace"), "Blast", state, "blue")).StartsWith("The order was refused"), "nor that");
        Set(career, "Rank", 2); Draw(state); Check(arrows.ContainsKey("Against") && !arrows.ContainsKey("For"), "a sector's may jam");
        // Headquarters acts for him, and his pictures come from nearer and later.
        Set(career, "Rank", 0); ((IDictionary)Get(w, "Next")).Clear(); ((IList)Get(w, "Looks")).Clear();
        int jams = Told().Count(m => m.StartsWith("Headquarters is jamming"));
        Run(33);
        Check(Told().Count(m => m.StartsWith("Headquarters is jamming")) > jams, "headquarters orders the jamming");
        var near = (List<double[]>)Get(R("WorldSpace").GetField("day", All).GetValue(null), "Near");
        bool Close(double a, double o) => near.Any(q => (double)Call(R("WorldScore"), "Miles", q[0], q[1], a, o) <= 501);
        Check(near.Count > 0 && Each(Get(w, "Looks")).Where(l => (string)Get(l, "Side") == "blue").All(l => Close((double)Get(l, "Lat"), (double)Get(l, "Lon"))), "only within 500 nm of his own forces");

        // The sites of the Construction Extension, with its own DLL beside the game's.
        if (args.Length > 4)
        {
            var addOn = Assembly.LoadFrom(Path.Combine(Path.GetFullPath(args[4]), "DCMBuildings.dll"));
            R("BuiltSpace").GetField("tried", All).SetValue(null, false); Call(R("BuiltSpace"), "Attach", dcm);
            Check((bool)R("BuiltSpace").GetField("on", All).GetValue(null), "its anti-satellite sites wait for the release");
            Type site = addOn.GetType("DCMBuildings.Installation", true), kind = addOn.GetType("DCMBuildings.InstallationDef", true);
            Check(site.GetField("Built", All)?.FieldType == typeof(bool) && site.GetField("DamagedUntil", All)?.FieldType == typeof(DateTime) && new[] { "IsJammer", "IsAsat", "IsIcbmRadar" }.All(n => kind.GetProperty(n, All)?.PropertyType == typeof(bool)), "what it built can be counted");
            Set(w, "Hunted", false); ((IDictionary)Get(w, "Released")).Clear();
            Check(!(bool)Call(R("BuiltSpace"), "BeforeShoot", state), "locked");
            Call(w, "Release", "blue", "ordered", Now()); Check(!(bool)Call(R("BuiltSpace"), "BeforeShoot", state), "not for one side alone");
            Call(w, "Release", "red", "first", Now()); Check((bool)Call(R("BuiltSpace"), "BeforeShoot", state), "then they fire");
        }

        // How a campaign begins: a new one with an enemy that has to find us, one from before satellites with the enemy it had.
        R("WorldSpace").GetField("EnemyHunts", All).SetValue(null, true);
        war = War("TheatreCommander", "US Japan", "China Russia"); sim = war[0]; state = war[1]; definition = war[2];
        Run(0.5); w = Get(Call(R("WorldScore"), "ScoreOf", state), "Space");
        Check((bool)Get(w, "Hunted") && !TruthOf("red"), "in a new campaign the enemy has to find us");
        Set(w, "Day", default(DateTime)); Set(w, "Hunted", false); Set(definition, "start", Now().AddDays(-5)); Run(1.2);
        Check(!(bool)Get(w, "Hunted") && TruthOf("red"), "a running campaign does not change its enemy");
        Runs();
        Console.WriteLine("World space: " + checks + " checks passed.");
    }
}
