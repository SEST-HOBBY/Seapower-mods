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
        ["wp_ss-27"] = new[] { 100.0, 5950, 14600 }, ["pla_df-41"] = new[] { 100.0, 8100, 14600 }
    };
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
                    case "Weapon":
                        value = New(T("Core.Data.WeaponSpec")); Set(value, "Key", unit);
                        if (Rounds.TryGetValue(unit, out var r))
                        {
                            Set(value, "Category", Enum.Parse(T("Core.Data.AmmoCategory"), "Missile")); Set(value, "Land", true); Set(value, "LandInstallation", true);
                            Set(value, "MinRangeNm", r[0]); Set(value, "RangeNm", r[1]); Set(value, "SpeedKnots", r[2]); Set(value, "Power", 300.0);
                        }
                        break;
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
        if (dcm.GetType("DynamicCampaignMod.UI.Start.StartPage", false) == null)
        {
            Call(R("LandMissiles"), "Bind", dcm);
            Console.WriteLine("Land missiles: " + checks + " rule checks passed; members found in this older Dynamic Campaign Mod, no war run.");
            return;
        }

        // 2. Dynamic Campaign Mod's own campaign.
        var choice = R("WorldSideChoice");
        choice.GetField("game", All).SetValue(null, game);
        Call(choice, "Bind", dcm);
        Call(R("WorldScore"), "Install", dcm);
        Call(R("WorldNuclear"), "Install", dcm);
        void Runs() => Check(new[] { "WorldNuclear", "WorldScore", "LandMissiles" }.All(t => !(bool)R(t).GetField("stopped", All).GetValue(null)), "nothing stopped itself");
        Check((bool)R("LandMissiles").GetProperty("On", All).GetValue(null, null), "installed with the nuclear rules");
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
        void Run(double hours) { for (var end = Now().AddHours(hours); Now() < end; ) { Call(sim, "Advance", Now().AddMinutes(10)); Runs(); } }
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
        Check(string.Join(",", arrows.Keys) == "From,Country,Base,Missiles,Launch", "from, at, how many, launch");
        Check(shown["From"].StartsWith("Malmstrom silos (10 "), "the first site is offered");
        void Press(string row, int step) { int n = redrawn; string was = Signed(); arrows[row](step); Check(redrawn == n + 1, row + " draws the page again"); Draw(sim, state, "blue"); }
        Press("From", 1); Check(shown["From"].StartsWith("Minot silos"), "the next site");
        Press("Country", 1); string country = shown["Country"]; Press("Country", 1);
        Check(new[] { "China", "Russia" }.Contains(country) && shown["Country"] != country, "two countries to choose from");
        while (shown["Country"] != "China") Press("Country", 1);
        for (int i = 0; i < 200 && !shown["Base"].StartsWith("Qingdao"); i++) Press("Base", 1);
        Check(shown["Base"].StartsWith("Qingdao"), "Qingdao is in reach of Minot");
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

        // A Career, and a campaign with nuclear weapons off.
        Set(state, "Mode", Enum.Parse(T("Core.State.CampaignMode"), "Career"));
        Check(Draw(sim, state, "blue") && arrows.Count == 0 && lines.Any(l => l.StartsWith("In a Career")) && Fire(sites[0], "home_chn_qingdao", 1).StartsWith("The order was refused"), "a Career officer does not command them");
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
        Runs();
        Console.WriteLine("Land missiles: " + checks + " checks passed against Dynamic Campaign Mod's own campaign simulation; no Unity, stand-in units and seas, no PC gameplay claim.");
    }

}
