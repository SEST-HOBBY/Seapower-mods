using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Remoting.Messaging;
using System.Runtime.Remoting.Proxies;

// GCO's land-based missiles (LandMissilesRules.cs, LandMissiles.cs) with the
// nuclear rules' hooks installed on the real DynamicCampaignMod.dll: DCM's own
// campaign simulation runs the United States and Japan against China and
// Russia without Unity (an all-sea map, a stand-in unit list whose missiles
// have the figures of the ones in the load order). Nothing is drawn.
// Usage: LandMissilesTests <flat refs> <SEST.RuntimeFixes.dll> <DynamicCampaignMod.dll> <campaign.json>
static class LandMissilesTests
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
    static readonly List<string> lines = new List<string>();
    static readonly Dictionary<string, Action<int>> arrows = new Dictionary<string, Action<int>>();
    static readonly Dictionary<string, string> shown = new Dictionary<string, string>();
    static int redrawn;
    static void Line<K>(K kind, string text) => lines.Add(text);
    static bool Draw(object sim, object state, string side)
    {
        lines.Clear(); arrows.Clear(); shown.Clear();
        var line = Delegate.CreateDelegate(typeof(Action<,>).MakeGenericType(R("CostLineKind"), typeof(string)), typeof(LandMissilesTests).GetMethod(nameof(Line), All).MakeGenericMethod(R("CostLineKind")));
        return (bool)R("LandMissiles").GetMethod("Page", All).Invoke(null, new object[] { sim, state, side, line, line,
            (Action<string, string, Action<int>>)((label, value, step) => { shown[label] = value; arrows[label] = step; }), (Action)(() => redrawn++), null });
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

        // 1. The sites and the record alone.
        var own = (Dictionary<string, string>)Call(R("WorldSidesRules"), "Own", Call(R("StormSidecar"), "ParseJson", File.ReadAllText(file).TrimStart('\uFEFF')));
        var sites = Each(R("MissileSite").GetField("All", All).GetValue(null)).ToList();
        var yields = (IDictionary)R("NuclearWeaponsData").GetField("Weapons", All).GetValue(null);
        Check(sites.Select(s => Get(s, "Id")).Distinct().Count() == sites.Count && sites.Select(s => Get(s, "Name")).Distinct().Count() == sites.Count, "each site has its own id and name");
        Check(sites.All(s => own.ContainsKey((string)Get(s, "Nation"))), "each stands in a country of the campaign");
        Check(sites.Select(s => (int)Get(s, "Order")).SequenceEqual(Enumerable.Range(1, 9).Select(n => -9000 - n)), "and its own number, which saves keep");
        Check(sites.All(s => yields.Contains(Get(s, "Round")) && Rounds.ContainsKey((string)Get(s, "Round"))), "each has a nuclear missile");
        object minot = sites.First(s => (string)Get(s, "Id") == "us_minot");
        Check(Math.Abs((double)Call(minot, "LonFor", 120.0) - 258.64) < 1e-6 && Math.Abs((double)Call(minot, "LonFor", 33.0) + 101.36) < 1e-6, "to China over the Pacific, to Russia over the Atlantic");
        string Text(object s) => (string)Call(R("WorldSidesRules"), "Json", Call(s, "Save"));
        object rules = New(R("NuclearRules"));
        Call(rules, "Fire", "us_minot", 3); Call(rules, "Fire", "us_minot", 2);
        object back = Call(R("NuclearRules"), "Load", Call(R("StormSidecar"), "ParseJson", Text(rules)));
        Check((int)Call(back, "FiredFrom", "us_minot") == 5 && (int)Call(back, "FiredFrom", "ru_uzhur") == 0, "what was fired is saved");
        var before = (Dictionary<string, object>)Call(R("StormSidecar"), "ParseJson", Text(rules)); before.Remove("fired");
        Check((int)Call(Call(R("NuclearRules"), "Load", before), "FiredFrom", "us_minot") == 0, "a save from before 1.2.15 has them all");
        // What a strike destroys.
        object silos = minot, trucks = sites.First(s => (string)Get(s, "Id") == "ru_teykovo");
        int Destroyed(object site, double weight, double roll, int left) => (int)Call(site, "Destroyed", weight, roll, left);
        Check(Destroyed(silos, 299, 0.999, 10) == 0 && Destroyed(silos, 299, 0.5, 10) == 1 && Destroyed(silos, 900, 0.5, 10) == 3 && Destroyed(silos, 9000, 0, 10) == 10 && Destroyed(silos, 0, 0, 10) == 0, "a silo for each 300 of weight, and a chance for the rest");
        Check(Destroyed(trucks, 900, 0.5, 9) == 5 && Destroyed(trucks, 900, 0.5, 2) == 2, "launchers on wheels are softer");
        Check((int)Call(silos, "DestroyedNuclear", 2, 10) == 8 && (int)Call(trucks, "DestroyedNuclear", 1, 9) == 6 && (int)Call(silos, "DestroyedNuclear", 0, 10) == 0 && (int)Call(silos, "DestroyedNuclear", 5, 7) == 7, "a nuclear missile takes several");
        ((IDictionary)Get(rules, "Lost"))["us_minot"] = 4; ((IDictionary)Get(rules, "Turns"))["red"] = 3; Set(rules, "Authority", true); Call(rules, "Close", "us_minot", new DateTime(2028, 3, 4, 5, 0, 0)); Call(rules, "Close", "us_minot", new DateTime(2028, 3, 4, 1, 0, 0));
        back = Call(R("NuclearRules"), "Load", Call(R("StormSidecar"), "ParseJson", Text(rules)));
        Check((int)Call(back, "LostAt", "us_minot") == 4 && (int)Call(back, "TurnsOf", "red") == 3 && (bool)Get(back, "Authority") && Get(back, "Shut") is Dictionary<string, DateTime> closed && closed["us_minot"].Hour == 5 && Text(back) == Text(rules), "what was destroyed is saved too");
        before = (Dictionary<string, object>)Call(R("StormSidecar"), "ParseJson", Text(rules)); foreach (string k in new[] { "lost", "turns", "authority", "shut" }) before.Remove(k);
        back = Call(R("NuclearRules"), "Load", before);
        Check((int)Call(back, "LostAt", "us_minot") == 0 && !(bool)Get(back, "Authority") && (int)Call(back, "FiredFrom", "us_minot") == 5, "a save from 1.2.15 has none destroyed");
        if (dcm.GetType("DynamicCampaignMod.UI.Start.StartPage", false) == null)
        {
            Call(R("LandMissiles"), "Bind", dcm); Call(R("MissileSiteStrikes"), "Bind", dcm); Call(R("NuclearAuthority"), "Bind", dcm);
            Console.WriteLine("Land missiles: " + checks + " rule checks passed; members found in this older Dynamic Campaign Mod, no war run.");
            return;
        }

        // 2. Dynamic Campaign Mod's own campaign.
        var choice = R("WorldSideChoice");
        choice.GetField("game", All).SetValue(null, game);
        Call(choice, "Bind", dcm);
        Call(R("WorldScore"), "Install", dcm);
        Call(R("WorldNuclear"), "Install", dcm);
        void Runs() => Check(new[] { "WorldNuclear", "WorldScore", "LandMissiles", "MissileSiteStrikes" }.All(t => !(bool)R(t).GetField("stopped", All).GetValue(null)), "nothing stopped itself");
        Check((bool)R("LandMissiles").GetProperty("On", All).GetValue(null, null), "installed with the nuclear rules");
        Check((bool)R("MissileSiteStrikes").GetProperty("On", All).GetValue(null, null) && (bool)R("NuclearAuthority").GetField("bound", All).GetValue(null), "with the strikes on the sites, and the rank");
        object units = new Units().GetTransparentProxy();
        object[] War(string mode, string blue, string red)
        {
            object plan = Call(choice, "Make", file, own.Keys.ToDictionary(n => n, n => blue.Split(' ').Contains(n) ? "blue" : red.Split(' ').Contains(n) ? "red" : "neutral"));
            object map = Call(T("Core.Geo.Heightmap"), "Made", Get(plan, "bounds"), (Func<double, double, short>)((la, lo) => -2000));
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
        object sim = war[0], state = war[1], definition = war[2], score = Call(R("WorldScore"), "ScoreOf", state), nukes = Get(score, "Nuclear");
        DateTime Now() => (DateTime)Get(state, "Now");
        void Run(double hours) { for (var end = Now().AddHours(hours); Now() < end; ) { Set(state, "PendingEngagement", null); Set(state, "PendingMerge", null); var was = Now(); Call(sim, "Advance", was.AddMinutes(10)); Runs(); if (Now() <= was) throw new Exception("the clock stands still at " + was + ", contact " + (Get(state, "PendingEngagement") is object met ? string.Join(",", met.GetType().GetFields(All).Where(f => !f.IsStatic).Select(f => f.Name + "=" + f.GetValue(met))) : "none")); } }
        List<object> Flying(string side) => Each(Get(state, "Salvos")).Where(s => (string)Get(s, "SideId") == side && sites.Any(x => (string)Get(x, "Name") == (string)Get(s, "Name"))).ToList();
        List<string> Told() => Each(Get(state, "Messages")).Where(m => (string)Get(m, "SideId") == "blue").Select(m => (string)Get(m, "Text")).ToList();
        string Signed() => (string)Call(R("LandMissiles"), "Signature", state);

        // Locked.
        Check(Draw(sim, state, "blue") && arrows.Count == 0 && lines.Any(l => l.StartsWith("Locked.")), "no order can be given on the first day");
        Check(lines.Count(l => l.Contains("10 of 10 left")) == 3 && lines.Any(l => l.StartsWith("Uzhur silos | Russia")) && !lines.Any(l => l.StartsWith("Uzhur") && l.Contains("left")), "ours are counted, the enemy's are named only");
        string Fire(object site, string at, int n) => (string)R("LandMissiles").GetMethod("Fire", All).Invoke(null, new object[] { sim, state, "blue", site, at, n });
        Check(Fire(minot, "home_rus_vladivostok", 1).StartsWith("The order was refused") && Flying("blue").Count == 0, "nor behind the page's back");
        Run(1);
        Check(((ICollection)Get(nukes, "Released")).Count == 0 && ((ICollection)Get(nukes, "Fired")).Count == 0, "the war starts conventionally");

        // Released.
        var will = (IDictionary<string, double>)Get(Get(state, "WarWill"), "Will");
        will["blue"] = 250; will["red"] = 900;
        string signed = Signed();
        Run(1.5);
        Check((bool)Call(nukes, "Open", "blue") && Told().Any(m => m.Contains("are released") && m.Contains("F11, Nuclear")), "a side losing badly is released, and told where to order");
        Check(Signed() != signed && Draw(sim, state, "blue"), "the page is drawn again");
        foreach (string l in lines.Concat(shown.Select(p => p.Key + " < " + p.Value + " >"))) Console.WriteLine("  | " + l);
        Check(string.Join(",", arrows.Keys) == "From,Country,Target,Missiles,Launch", "from, at, how many, launch");
        Check(shown["From"].StartsWith("Malmstrom silos (10 "), "the first site is offered");
        void Press(string row, int step) { int n = redrawn; string was = Signed(); arrows[row](step); Check(redrawn == n + 1, row + " draws the page again"); Draw(sim, state, "blue"); }
        Press("From", 1); Check(shown["From"].StartsWith("Minot silos"), "the next site");
        Press("Country", 1); string country = shown["Country"]; Press("Country", 1);
        Check(new[] { "China", "Russia" }.Contains(country) && shown["Country"] != country, "two countries to choose from");
        while (shown["Country"] != "China") Press("Country", 1);
        Check(shown["Target"].Contains("(missile site)"), "the missile sites come first");
        for (int i = 0; i < 200 && !shown["Target"].StartsWith("Qingdao"); i++) Press("Target", 1);
        Check(shown["Target"].StartsWith("Qingdao"), "Qingdao is in reach of Minot");
        Press("Missiles", -1); Check(shown["Missiles"] == "1", "at least one"); Press("Missiles", 1); Check(shown["Missiles"] == "2", "two");
        Press("Launch", 1); Check(shown["Launch"].StartsWith("ARMED") && Flying("blue").Count == 0, "one press arms");
        Press("Missiles", 1); Check(shown["Launch"].StartsWith("Safe"), "another choice stands it down"); Press("Missiles", -1);
        Press("Launch", 1); Press("Launch", -1); Check(shown["Launch"].StartsWith("Safe"), "and so does the left arrow");
        double redWill = will["red"];
        Press("Launch", 1); Press("Launch", 1);
        var salvo = Flying("blue").Single();
        Check((int)Get(salvo, "Count") == 2 && (string)Get(salvo, "Weapon") == "mno_lgm-30g" && (string)Get(salvo, "Nation") == "US" && (string)Get(salvo, "BaseId") == "home_chn_qingdao", "the second fires two Minutemen at Qingdao");
        Check(shown["From"].StartsWith("Minot silos (8 ") && shown["Launch"].StartsWith("Safe") && lines.Any(l => l.StartsWith("2 missiles launched at Qingdao")), "the page says so");
        object view = Call(T("Core.Intel.SalvoView"), "Of", state, units, salvo);
        var fields = (List<ValueTuple<string, string>>)Get(view, "Fields");
        foreach (var f in fields) Console.WriteLine("  : " + f.Item1 + " " + f.Item2);
        Check(fields.Any(f => f.Item1 == "Launched by" && f.Item2 == "Minot silos"), "on the map, launched by the silos and not by a ship");

        // It arrives.
        object from = Get(salvo, "LaunchedFrom"), first = Get(salvo, "Position");
        double hours = 0, west = double.MaxValue, east = double.MinValue;
        for (; Flying("blue").Count > 0 && hours < 6; hours += 1 / 6.0)
        {
            double lo = (double)Get(Get(salvo, "Position"), "Lon"); west = Math.Min(west, lo); east = Math.Max(east, lo);
            Run(1 / 6.0);
        }
        Console.WriteLine("  Minot to Qingdao: " + (hours * 60).ToString("0") + " minutes, by " + west.ToString("0") + " to " + east.ToString("0") + " degrees east");
        Check(hours > 0.3 && hours < 1.5 && west >= 120 && east < 259, "in about the time a missile takes, over the Pacific");
        var tally = (IDictionary)Get(score, "Sides");
        Check((double)Get(tally["blue"], "Nuclear") == 2 && (double)Get(tally["blue"], "First") == 1, "counted and paid for as any nuclear strike");
        Check(((IDictionary)Get(state, "RunwayDamagedUntil")).Count > 0 || Told().Any(m => m.StartsWith("Our nuclear strike on Qingdao")), "it struck");
        Check(will["red"] < redWill && (bool)Call(nukes, "Open", "red"), "Red's will falls, and Red is released");

        // The answer comes from the enemy's own sites.
        int Red() => sites.Where(s => new[] { "China", "Russia" }.Contains((string)Get(s, "Nation"))).Sum(s => (int)Call(nukes, "FiredFrom", Get(s, "Id")));
        Run(6);
        foreach (string m in Told().Where(m => m.Contains("uclear") || m.Contains("ballistic"))) Console.WriteLine("  > " + m);
        Check(Red() == 2 && (double)Get(tally["red"], "Nuclear") == 2, "Red answers two with two, from ashore: " + Red());
        Check(Told().Any(m => m.StartsWith("Early warning: 2 ballistic missiles launched at ")) && Told().Any(m => m.StartsWith("The enemy's nuclear strike on ")), "the player is warned and told");

        // The magazine ends.
        Check(Fire(minot, "home_chn_qingdao", 9).Contains("has not that many"), "no more than there are");
        Check(Fire(minot, "home_chn_qingdao", 8).StartsWith("8 missiles launched") && Fire(minot, "home_chn_qingdao", 1).Contains("has not that many"), "the last eight");
        Draw(sim, state, "blue");
        Check(lines.Any(l => l.StartsWith("Minot silos") && l.Contains("all fired")) && !shown["From"].StartsWith("Minot"), "Minot is empty and off the list");
        Check(Fire(sites.First(s => (string)Get(s, "Id") == "us_warren"), "home_jpn_yokosuka", 1).Contains("no longer the enemy's"), "not at our own");
        object uzhur = sites.First(s => (string)Get(s, "Id") == "ru_uzhur");
        Check(Fire(uzhur, "home_chn_qingdao", 1).StartsWith("The order was refused"), "nor from the enemy's silos");
        double Off(object b) => (double)R("LandMissiles").GetMethod("Miles", All).Invoke(null, new[] { state, uzhur, b });
        var near = Each(Get(definition, "bases")).OrderBy(Off).Take(1).ToList(); // the base nearest to Uzhur
        Check(Off(near[0]) < 2000 && (int)R("LandMissiles").GetMethod("Answer", All).Invoke(null, new[] { sim, state, "red", near, 1 }) == 1 && (int)Call(nukes, "FiredFrom", "ru_uzhur") == 0, "inside the Sarmat's least range another site fires");

        // Saved with the campaign.
        object header = New(T("Core.State.CampaignSave").GetNestedType("Header", All));
        Set(header, "CampaignId", Get(definition, "id"));
        var read = new object[] { Call(T("Core.State.CampaignSave"), "Write", state, header), definition, null, null };
        object loaded = T("Core.State.CampaignSave").GetMethod("Read", All).Invoke(null, read);
        Set(loaded, "Definition", definition);
        Check(Text(Get(Call(R("WorldScore"), "ScoreOf", loaded), "Nuclear")) == Text(nukes), "a saved game keeps what was fired");
        Check(Each(Get(loaded, "Salvos")).Count() == Each(Get(state, "Salvos")).Count() && Each(Get(loaded, "Salvos")).Any(s => (string)Get(s, "Name") == "Minot silos"), "and the missiles in the air");
        Run(2);

        // A Career below the rank, and a campaign with nuclear weapons off.
        Set(state, "Mode", Enum.Parse(T("Core.State.CampaignMode"), "Career"));
        Set(state, "CareerProgress", New(T("Core.State.CareerState")));
        Draw(sim, state, "blue");
        Console.WriteLine("  | " + lines.First(l => l.StartsWith("The missile forces")));
        Check(arrows.Count == 0 && lines.Any(l => l.StartsWith("The missile forces are not under your command: they come with the rank of ")) && Fire(sites[0], "home_chn_qingdao", 1).StartsWith("The order was refused"), "a junior Career officer does not command them");
        Set(Get(state, "CareerProgress"), "Rank", 4);
        Check(Draw(sim, state, "blue") && arrows.ContainsKey("Launch") && !arrows.ContainsKey("Release"), "an admiral does, and need not release what is released");
        Set(state, "Mode", Enum.Parse(T("Core.State.CampaignMode"), "TheatreCommander"));
        R("NuclearRules").GetField("Never", All).SetValue(null, true);
        Check(Draw(sim, state, "blue") && arrows.Count == 0 && lines.Any(l => l.Contains("NuclearRelease=0")) && Fire(sites[0], "home_chn_qingdao", 1).StartsWith("The order was refused"), "NuclearRelease=0 locks them for good");
        int gone = Red(); will["red"] = 100; Run(3);
        Check(Red() == gone, "on both sides");
        R("NuclearRules").GetField("Never", All).SetValue(null, false);
        Runs();

        // Neutral countries keep theirs out of it.
        war = War("TheatreCommander", "Japan Australia", "China");
        Draw(war[0], war[1], "blue");
        Check(lines.Any(l => l.StartsWith("No country on our side has any.")) && lines.Any(l => l.StartsWith("Yumen silos")) && !lines.Any(l => l.StartsWith("Uzhur") || l.StartsWith("Minot")), "only the countries at war have theirs in it");

        // Strikes on the sites, without nuclear weapons.
        war = War("TheatreCommander", "US Japan", "China Russia");
        sim = war[0]; state = war[1]; definition = war[2]; score = Call(R("WorldScore"), "ScoreOf", state); nukes = Get(score, "Nuclear");
        will = (IDictionary<string, double>)Get(Get(state, "WarWill"), "Will");
        ((IDictionary)Get(state, "AiSides")).Clear(); // nobody else moves
        object Point(double la, double lo) => New(T("Core.Geo.GeoPoint"), la, lo);
        object Put(string side, string nation, string unit, double la, double lo)
        {
            object f = New(T("Core.State.TaskForce")), h = New(T("Core.State.Hull"));
            Set(h, "Id", Call(state, "NextShipId")); Set(h, "UnitIni", unit); Set(h, "Name", "Tester"); Set(h, "Fuel", 1.0); ((Dictionary<string, int>)Get(h, "Ammo"))[Cruise] = 96;
            Set(f, "Id", Call(state, "NextId")); Set(f, "SideId", side); Set(f, "Name", side + " cruiser"); Set(f, "Nation", nation); Set(f, "Position", Point(la, lo));
            ((IList)Get(f, "Ships")).Add(h); ((IList)Get(state, "TaskForces")).Add(f);
            return f;
        }
        List<object> Menu(object f)
        {
            var list = (IList)New(typeof(List<>).MakeGenericType(T("UI.Map.OrderEntry")));
            T("UI.Map.OrdersMenu").GetMethod("SeaStrikeEntries", All).Invoke(null, new[] { sim, f, list }); Runs();
            return list.Cast<object>().ToList();
        }
        object cruiser = Put("blue", "US", Shooter, 37.5, 123.5);
        var children = Each(Get(Menu(cruiser).Single(e => (string)Get(e, "Key") == "seastrike"), "Children")).ToList();
        var chifeng = children.Single(e => ((string)Get(e, "Key")) == "seastrike:site:-9008");
        Console.WriteLine("  [" + Get(chifeng, "Header") + "] " + Get(chifeng, "Tip"));
        Check(((string)Get(chifeng, "Header")).StartsWith("Chifeng mobile launchers (missile site)") && Get(chifeng, "StrikeOrder") == null && Get(chifeng, "Site") != null && children.Count(e => !((string)Get(e, "Key")).Contains("site")) > 0, "the menu has the site beside the bases, not marked as ordered");
        ((IDictionary)T("UI.Map.OrdersMenu").GetField("SalvoSizes", All).GetValue(null))[(int)Get(cruiser, "Id")] = 24;
        chifeng = Each(Get(Menu(cruiser).Single(e => (string)Get(e, "Key") == "seastrike"), "Children")).Single(e => ((string)Get(e, "Key")) == "seastrike:site:-9008");
        int ordersBefore = ((ICollection)Get(state, "AdmiraltyOrders")).Count;
        string wrong = (string)((Delegate)Get(chifeng, "Order")).DynamicInvoke();
        Check(wrong == null, "the order is taken: " + wrong);
        var strike = Each(Get(state, "Salvos")).Single(s => (int)Get(s, "SiteOrderId") == -9008);
        Check((int)Get(strike, "Count") == 24 && ((Dictionary<string, int>)Get(Each(Get(cruiser, "Ships")).Single(), "Ammo"))[Cruise] == 72, "24 cruise missiles fly");
        view = Call(T("Core.Intel.SalvoView"), "Of", state, units, strike);
        Check(view != null && ((string)Get(view, "Label")).Contains("Chifeng mobile launchers") && ((ICollection)Get(state, "AdmiraltyOrders")).Count == ordersBefore, "the map shows them, and no order is left behind");
        var saved = new object[] { Call(T("Core.State.CampaignSave"), "Write", state, header), definition, null, null };
        object again = T("Core.State.CampaignSave").GetMethod("Read", All).Invoke(null, saved);
        Check(Each(Get(again, "Salvos")).Any(s => (int)Get(s, "SiteOrderId") == -9008), "a saved game keeps their target");
        // A battle fought meanwhile: the missiles fly on by its hours.
        Call(R("SalvosFlyOn"), "Bind", dcm); Call(R("SalvosFlyOn"), "Install");
        Func<double> toGo = () => (double)Call(T("Core.Geo.GeoPoint"), "DistanceNm", Get(strike, "Position"), Get(Each(Get(strike, "Route")).Single(), "Point"));
        double far = toGo(); Call(R("SalvosFlyOn"), "Move", state, 0.25);
        Check(Math.Abs(far - toGo() - 120) < 2, "a quarter of an hour in a battle brings them 120 nm nearer: " + (far - toGo()));
        Run(4);
        int lost = (int)Call(nukes, "LostAt", "cn_chifeng");
        foreach (string m in Told().Where(m => m.Contains("Chifeng"))) Console.WriteLine("  > " + m);
        Check(lost >= 5 && lost <= 9 && (int)R("LandMissiles").GetMethod("Left", All).Invoke(null, new[] { state, sites.First(s => (string)Get(s, "Id") == "cn_chifeng") }) == 12 - lost, "24 x 64 of weight take up to nine launchers: " + lost);
        Check(Told().Any(m => m.Contains("Chifeng") && m.Contains(lost + " launchers were destroyed")), "the player is told");
        Check(!(bool)Call(nukes, "Open", "red") && !(bool)Call(nukes, "Open", "blue"), "a conventional strike releases nobody");
        Draw(sim, state, "blue");
        Check(lines.Any(l => l.StartsWith("Chifeng mobile launchers | China") && l.Contains(lost + " destroyed by us")), "F11 counts them");
        // Out of action, as a struck runway is, and on the report's front page.
        object chifengSite = sites.First(s => (string)Get(s, "Id") == "cn_chifeng");
        var shut = (DateTime?)Call(R("LandMissiles"), "Shut", state, chifengSite);
        Check(shut > Now().AddHours(40) && shut <= Now().AddHours(48), "no launch from there for two days: " + shut);
        Check(lines.Any(l => l.StartsWith("Chifeng mobile launchers | China") && l.Contains(" | out of action until ")), "F11 says so");
        Check(((string)R("LandMissiles").GetMethod("Fire", All).Invoke(null, new object[] { sim, state, "red", chifengSite, "home_us_x", 1 })).StartsWith("The order was refused"), "an order to it is refused");
        object report = Each(Get(state, "Reports")).Last(r => (bool)Get(r, "SiteStrike"));
        string stamped = (string)Call(T("Core.Sim.StrikePaper"), "Stamp", report);
        object slip = T("Core.Sim.StrikePaper").GetMethod("TargetOf", All).Invoke(null, new object[] { report, null });
        string slipText = string.Join(" / ", Each(Get(slip, "Boxes")).Select(b => Get(b, "Label") + ": " + Get(b, "Value") + " " + Get(b, "Sub"))) + " / " + Get(slip, "WeightText") + ", " + Get(slip, "WeightNote") + " / " + string.Join(";", (List<string>)Get(slip, "Lines"));
        Console.WriteLine("  [" + stamped + "] " + slipText);
        Check(stamped == lost + " LAUNCHERS DESTROYED" && slipText.Contains("LAUNCHERS: " + lost + " of 12 destroyed / LAUNCHES: OUT 48 H to ") && slipText.Contains("a launcher takes 180") && ((List<string>)Get(slip, "Lines")).Count == 0, "the report shows what is gone and for how long");
        ((IDictionary)Get(nukes, "Lost"))["cn_chifeng"] = 12;
        Check(!Each(Get(Menu(cruiser).Single(e => (string)Get(e, "Key") == "seastrike"), "Children")).Any(e => ((string)Get(e, "Key")).EndsWith("-9008")), "an empty site is off the menu");

        // From an aircraft.
        object plane = New(T("Core.State.Flight"));
        Set(plane, "Id", Call(state, "NextId")); Set(plane, "SideId", "blue"); Set(plane, "Nation", "US"); Set(plane, "Name", "Bomber"); Set(plane, "UnitIni", Bomber); Set(plane, "LoadoutName", "Strike"); Set(plane, "Position", Point(25, 40.5)); Set(plane, "SpeedKnots", 450.0); Set(plane, "FuelNm", 5000.0);
        ((Dictionary<string, int>)Get(plane, "Weapons"))[Cruise] = 12;
        object frame = New(T("Core.State.Airframe")); Set(frame, "UnitIni", Bomber); ((IList)Get(plane, "Airframes")).Add(frame);
        ((IList)Get(state, "Flights")).Add(plane);
        object air = T("UI.Map.OrdersMenu").GetMethod("StrikeEntry", All).Invoke(null, new[] { sim, plane, null }); Runs();
        var teykovo = Each(Get(air, "Children")).SingleOrDefault(e => ((string)Get(e, "Key")) == "strike:site:-9006");
        Check(teykovo != null, "an aircraft with a strike loadout has the site on its menu: " + Get(air, "Tip"));
        Console.WriteLine("  [" + Get(teykovo, "Header") + "] " + Get(teykovo, "Tip"));
        wrong = (string)((Delegate)Get(teykovo, "Order")).DynamicInvoke();
        Check(wrong == null && Get(plane, "Mission") != null && Math.Abs((double)Get(Get(Get(plane, "Mission"), "Point"), "Lon") - 40.54) < 0.01, "and flies there: " + wrong);
        Run(0.5);
        Check(Each(Get(state, "Salvos")).All(s => (int)Get(s, "SiteOrderId") != -9006) && (int)Call(nukes, "LostAt", "ru_teykovo") == 0, "it takes its time: 1,900 nm at 450 knots, less the missiles' reach");
        for (hours = 0; hours < 9 && (int)Call(nukes, "LostAt", "ru_teykovo") == 0; hours++) Run(1);
        foreach (string m in Told().Where(m => m.Contains("Teykovo"))) Console.WriteLine("  > " + m);
        Check((int)Call(nukes, "LostAt", "ru_teykovo") >= 1, "its missiles take launchers");

        // Over the edge of the map.
        object raider = Put("red", "Russia", Shooter, 38, -132);
        Check(Call(Get(sim, "Strikes"), "SiteFireRefused", raider, -9001, 4, null) == null, "the enemy's missiles can be fired at ours too");
        var fired = new object[] { raider, -9001, 4, null, null };
        Check(T("Core.Sim.BaseStrikes").GetMethod("FireSite", All).Invoke(Get(sim, "Strikes"), fired) == null, "fired");
        strike = Each(Get(state, "Salvos")).Single(s => (int)Get(s, "SiteOrderId") == -9001);
        Check(Math.Abs((double)Get(Get(Each(Get(strike, "Route")).Single(), "Point"), "Lon") + 111.19) < 0.01, "from the near side");
        Set(raider, "Position", Point(40, 232)); fired[3] = null;
        T("Core.Sim.BaseStrikes").GetMethod("FireSite", All).Invoke(Get(sim, "Strikes"), fired);
        strike = Each(Get(state, "Salvos")).Last(s => (int)Get(s, "SiteOrderId") == -9001);
        Check(Math.Abs((double)Get(Get(Each(Get(strike, "Route")).Single(), "Point"), "Lon") - 248.81) < 0.01, "whichever that is");
        ((IList)Get(state, "Salvos")).Clear(); Runs();

        // The first use, by rank.
        Set(state, "Mode", Enum.Parse(T("Core.State.CampaignMode"), "Career"));
        object career = New(T("Core.State.CareerState")); Set(state, "CareerProgress", career); Set(career, "Rank", 3);
        Check(Draw(sim, state, "blue") && arrows.Count == 0 && lines.Any(l => l.Contains("In a Career you can release them yourself from the rank of ")), "one rank below: not yet");
        Run(1.2); Check(!Told().Any(m => m.StartsWith("Your rank now lets you")), "nor told so");
        Set(career, "Rank", 4); signed = Signed();
        Run(2.2); Check(Told().Count(m => m.StartsWith("Your rank now lets you")) == 1 && Signed() == signed, "told once with the rank");
        Draw(sim, state, "blue");
        foreach (string l in lines.Concat(shown.Select(p => p.Key + " < " + p.Value + " >"))) Console.WriteLine("  | " + l);
        Check(string.Join(",", arrows.Keys) == "Release" && shown["Release"].StartsWith("Locked"), "he may release them");
        Press("Release", 1); Check(shown["Release"].StartsWith("ARMED") && !(bool)Call(nukes, "Open", "blue"), "one press arms");
        Press("Release", -1); Check(shown["Release"].StartsWith("Locked"), "and can be taken back");
        Press("Release", 1); Press("Release", 1);
        Check((bool)Call(nukes, "Open", "blue") && !(bool)Call(nukes, "Open", "red") && !arrows.ContainsKey("Release") && arrows.ContainsKey("Launch"), "two release ours, and only ours");
        Check(lines.Any(l => l.StartsWith("You released ours.")) && Told().Any(m => m.StartsWith("You have released our nuclear missiles.")), "and the page and a message say so");

        // Used on the enemy's sites first.
        redWill = will["red"];
        Check(Fire(minot, "site:us_warren", 1).Contains("no longer the enemy's") && Fire(minot, "site:nowhere", 1).StartsWith("The order was refused"), "not at our own site");
        Check(Fire(minot, "site:ru_uzhur", 1).StartsWith("1 missile launched at Uzhur silos"), "one at Uzhur");
        strike = Flying("blue").Single();
        Check((int)Get(strike, "SiteOrderId") == -9004 && Get(strike, "BaseId") == null && Call(T("Core.Intel.SalvoView"), "Of", state, units, strike) != null, "on the map");
        for (hours = 0; Flying("blue").Count > 0 && hours < 3; hours += 1 / 6.0) Run(1 / 6.0);
        foreach (string m in Told().Where(m => m.Contains("Uzhur"))) Console.WriteLine("  > " + m);
        int down = (int)Call(nukes, "LostAt", "ru_uzhur");
        Check(down == 4 || Told().Any(m => m.Contains("Uzhur silos: it was shot down")), "four silos gone: " + down);
        tally = (IDictionary)Get(score, "Sides");
        Check((double)Get(tally["blue"], "Nuclear") == 1 && (double)Get(tally["blue"], "First") == 1 && will["red"] < redWill && (bool)Call(nukes, "Open", "red"), "it costs what a nuclear strike costs, and releases the enemy's");
        Run(4);
        Check((int)Call(nukes, "TurnsOf", "red") == 1, "the enemy answers");
        Check(Fire(minot, "home_chn_qingdao", 1).StartsWith("1 missile launched"), "and again");
        Run(5);
        foreach (string m in Told().Where(m => m.StartsWith("Early warning"))) Console.WriteLine("  > " + m);
        Check((int)Call(nukes, "TurnsOf", "red") == 2 && Told().Any(m => m.StartsWith("Early warning") && m.Contains(" silos.")), "his second answer goes for our silos");
        int ours = sites.Where(s => (string)Get(s, "Nation") == "US").Sum(s => (int)Call(nukes, "LostAt", Get(s, "Id")));
        Check(ours == 4 || Told().Any(m => m.StartsWith("The enemy's nuclear strike on") && m.Contains(" silos: it was shot down")), "and takes some: " + ours);

        // Switched off.
        R("NuclearRules").GetField("FirstUseRank", All).SetValue(null, 9);
        Check(!(bool)Call(R("NuclearAuthority"), "May", state) && Call(R("NuclearAuthority"), "Words", state) == null, "NuclearFirstUseRank=9: nobody");
        R("NuclearRules").GetField("FirstUseRank", All).SetValue(null, 4);
        R("NuclearRules").GetField("Never", All).SetValue(null, true);
        Check(!Each(Get(Menu(cruiser).Single(e => (string)Get(e, "Key") == "seastrike"), "Children")).Any(e => ((string)Get(e, "Key")).Contains(":site:")) && !(bool)Call(R("NuclearAuthority"), "May", state), "without nuclear weapons there is nothing to strike and nothing to order");
        R("NuclearRules").GetField("Never", All).SetValue(null, false);
        Runs();
        Console.WriteLine("Land missiles: " + checks + " checks passed against Dynamic Campaign Mod's own campaign simulation; no Unity, stand-in units and seas, no PC gameplay claim.");
    }

}
