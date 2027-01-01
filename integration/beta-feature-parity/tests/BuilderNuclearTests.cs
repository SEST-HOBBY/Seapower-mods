using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Remoting.Messaging;
using System.Runtime.Remoting.Proxies;

// The Construction Extension's nuclear missiles under GCO's nuclear rules
// (runtime/BuilderNuclear.cs), in DCM's own campaign simulation as in
// WorldNuclearTests.cs. The add-on may not be passed on and is not in the
// references: the review runs with BuilderStandIn.cs in its place, which has the
// members the runtime looks for and the least that shows what reaches them. The
// same checks run on the real one where its installed folder is given instead.
// Its hooks into windows cannot work here, so messages about those are expected.
// Usage: BuilderNuclearTests <flat refs> <SEST.RuntimeFixes.dll> <DynamicCampaignMod.dll> <campaign.json> <folder with DCMBuildings.dll>
static class BuilderNuclearTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    const string Boomer = "wp_rsm-56_mw";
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
                        if (unit.Contains("ssbn")) ((Dictionary<string, int>)Get(value, "Ammo"))[Boomer] = 12;
                        break;
                    case "Aircraft": value = New(T("Core.Data.AircraftSpec")); Set(value, "IniName", unit); Set(value, "DisplayName", unit); break;
                    case "Weapon":
                        value = New(T("Core.Data.WeaponSpec")); Set(value, "Key", unit);
                        if (unit != "")
                        {
                            Set(value, "Category", Enum.Parse(T("Core.Data.AmmoCategory"), "Missile")); Set(value, "Land", true); Set(value, "LandInstallation", true);
                            Set(value, "RangeNm", 8000.0); Set(value, "SpeedKnots", 14000.0); Set(value, "Power", 500.0);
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

    static Assembly add;
    static Type B(string name) => add.GetType("DCMBuildings." + name, true);
    static bool Skip() => false;

    // The real add-on, started as its plug-in does: log, folder, settings, hooks.
    static void Ready(string folder, string refs)
    {
        if (add.GetType("DCMBuildings.Config", false) == null) { Call(B("Patches"), "Apply"); return; }
        var harmony = Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        var logger = Assembly.LoadFrom(Path.Combine(refs, "BepInEx.dll")).GetType("BepInEx.Logging.Logger", true);
        object log = logger.GetMethod("CreateLogSource", All).Invoke(null, new object[] { "construction" });
        var said = log.GetType().GetEvent("LogEvent");
        said.AddEventHandler(log, Delegate.CreateDelegate(said.EventHandlerType, typeof(BuilderNuclearTests).GetMethod(nameof(Logged), All)));
        B("Plugin").GetField("Log", All).SetValue(null, log);
        B("Plugin").GetField("Folder", All)?.SetValue(null, folder);
        Call(B("Config"), "Load");
        Type tool = harmony.GetType("HarmonyLib.Harmony", true);
        var patch = tool.GetMethods(All).First(m => m.Name == "Patch" && !m.IsStatic);
        foreach (var make in Assembly.Load("Noesis.NoesisGUI").GetType("Noesis.SolidColorBrush", true).GetConstructors(All).Where(c => !c.IsStatic))
        {
            var ways = new object[patch.GetParameters().Length];
            ways[0] = make;
            ways[1] = Activator.CreateInstance(harmony.GetType("HarmonyLib.HarmonyMethod", true), typeof(BuilderNuclearTests).GetMethod(nameof(Skip), All));
            patch.Invoke(Activator.CreateInstance(tool, "builder.nuclear.tests"), ways);
        }
        try { Call(B("Patches"), "Apply"); } catch (Exception ex) { Console.WriteLine("  hooks: " + ex.Message); }
    }

    static void Logged(object sender, EventArgs e)
    {
        string line = e.ToString();
        if (line.Contains("NUCLEAR") || line.Contains("MIRV") || line.Contains("ballistic missile defence")) Console.WriteLine("  " + line);
    }

    static void Option(string name, bool on) => B("Settings").GetProperty(name, All).SetValue(null, on, null);

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        var game = Assembly.LoadFrom(Path.Combine(refs, "Seapower-Scripts.dll"));
        rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        dcm = Assembly.LoadFrom(Path.GetFullPath(args[2]));
        string file = Path.GetFullPath(args[3]), folder = Path.GetFullPath(args[4]);
        add = Assembly.LoadFrom(Path.Combine(folder, "DCMBuildings.dll"));
        bool standIn = add.GetType("DCMBuildings.Config", false) == null;

        var choice = R("WorldSideChoice");
        choice.GetField("game", All).SetValue(null, game);
        Call(choice, "Bind", dcm);
        Call(R("WorldScore"), "Install", dcm);
        R("WorldNuclear").GetField("LandSites", All).SetValue(null, false); // so that the answer has to come from the silos built
        // Whichever of the two hooks an arrival first: the add-on's prefix takes the
        // shot from its list. "late": it starts after MNO's rules.
        bool late = args.Contains("late");
        if (!late) Ready(folder, refs);
        Call(R("WorldNuclear"), "Install", dcm);
        if (late) Ready(folder, refs);
        void Runs()
        {
            foreach (string part in new[] { "WorldNuclear", "WorldScore", "BuilderNuclear" }) Check(!(bool)R(part).GetField("stopped", All).GetValue(null), part + " did not stop itself");
        }
        var own = (Dictionary<string, string>)Call(R("WorldSidesRules"), "Own", Call(R("StormSidecar"), "ParseJson", File.ReadAllText(file).TrimStart('\uFEFF')));
        object definition = Call(choice, "Make", file, own.Keys.ToDictionary(n => n, n => n == "Japan" ? "blue" : n == "China" ? "red" : "neutral"));
        object map = Call(T("Core.Geo.Heightmap"), "Made", Get(definition, "bounds"), (Func<double, double, short>)((la, lo) => -2000));
        object nav = T("Core.Geo.NavGrid").GetConstructors(All).First(c => c.GetParameters().Length == 2).Invoke(new[] { map, Get(definition, "bounds") });
        object units = new Units().GetTransparentProxy();
        object options = New(T("Core.State.StartOptions"));
        Set(options, "PlayerSideId", "blue"); Set(options, "GroupSeed", 7); Set(options, "NewRules", true);
        Set(options, "Mode", Enum.Parse(T("Core.State.CampaignMode"), "TheatreCommander"));
        object state = T("Core.Sim.StateFactory").GetMethod("Create", All).Invoke(null, new[] { definition, units, options });
        object sim = T("Core.Sim.CampaignSim").GetConstructors(All).First(c => c.GetParameters().Length == 3).Invoke(new[] { state, nav, units });
        Check((bool)R("BuilderNuclear").GetProperty("On", All).GetValue(null, null), "the rules reach the add-on once a campaign is made");
        Check(T("Core.Sim.GameStart").GetMethod("Apply", All).Invoke(null, new[] { sim, options }) == null, "the war starts");
        T("Game.Session.CampaignSession").GetProperty("Sim", All).SetValue(null, sim, null);
        Call(sim, "Open");
        object score = Call(R("WorldScore"), "ScoreOf", state), nukes = Get(score, "Nuclear");
        DateTime Now() => (DateTime)Get(state, "Now");
        object kept = Call(B("Store"), "Of", state);
        var silos = new List<object>();
        void Run(double hours, int step = 30)
        {
            for (var end = Now().AddHours(hours); Now() < end; )
            {
                foreach (string stop in new[] { "PendingEngagement", "PendingMerge" }) if (Get(state, stop) != null) Set(state, stop, null);
                Call(sim, "Advance", Now().AddMinutes(step)); Runs();
                // The real add-on's raids and weather must not decide what is tested here.
                foreach (object silo in silos) if (Field(silo, "DamagedUntil") != null) { Set(silo, "DamagedUntil", default(DateTime)); Set(silo, "Silent", false); if (!((IList)Get(kept, "Installations")).Contains(silo)) ((IList)Get(kept, "Installations")).Add(silo); }
            }
        }
        int Used(string side) => Convert.ToInt32(Get(((IDictionary)Get(score, "Sides"))[side], "Nuclear"));
        var will = (IDictionary<string, double>)Get(Get(state, "WarWill"), "Will");
        List<string> Told() => Each(Get(state, "Messages")).Where(m => (string)Get(m, "SideId") == "blue").Select(m => (string)Get(m, "Text")).ToList();

        // One silo a side, with everything it takes but a power grid of its own.
        if (!standIn) Set(Get(B("Config").GetField("Current", All) is FieldInfo now ? now.GetValue(null) : B("Config").GetProperty("Current", All).GetValue(null, null), "grid"), "enabled", false);
        Option("StrategicWarfare", true); Option("NuclearWarfare", true);
        B("Strategic").GetField("_weapon", All)?.SetValue(null, "wp_ss-1c"); // it looks for the game's own rounds in the game's folders
        object Base(string side, int nth) => Each(Get(Get(state, "Definition"), "bases")).Where(b => (string)Call(state, "OwnerOf", Get(b, "id")) == side && Get(b, "kind").ToString() == "AirBase").OrderBy(b => (string)Get(b, "id"), StringComparer.Ordinal).ElementAt(nth);
        object At(object b) => Call(state, "Position", b);
        string missile = null;
        // One that stands in silos and has several warheads.
        string Pick(object silo) => standIn ? "test" : Each(B("Missiles").GetProperty("All", All).GetValue(null, null)).Where(m => (bool)Get(m, "HasNuclear") && (bool)Call(B("Missiles"), "InPeriod", m, 2028) &&
            (bool)Call(B("Missiles"), "Fits", Call(B("Installations"), "Def", silo), m) && B("Missiles").GetMethods(All).Single(x => x.Name == "Warhead" && x.GetParameters().Length == 2).Invoke(null, new[] { m, true }) != null).Select(m => (string)Get(m, "id")).OrderBy(m => m, StringComparer.Ordinal).First();
        object Silo(string side, object near, int id)
        {
            object i = New(B("Installation")), p = At(near);
            Set(i, "Id", id); Set(i, "Type", "icbm_silo"); Set(i, "Name", side + " silo"); Set(i, "Side", side); Set(i, "Lat", (double)Get(p, "Lat") + 0.8); Set(i, "Lon", Get(p, "Lon")); Set(i, "Built", true); Set(i, "Missile", missile = missile ?? Pick(i));
            ((IList)Get(kept, "Installations")).Add(i); silos.Add(i);
            foreach (bool warhead in new[] { false, true })
            {
                object buy = New(B("MissileBuy"));
                Set(buy, "Side", side); Set(buy, "Missile", missile); Set(buy, "Nuclear", warhead); Set(buy, "Ready", Now().AddDays(-1));
                ((IList)Get(kept, "MissileBuys")).Add(buy);
            }
            Call(B("Nuclear"), "AddUranium", kept, side, 100.0); Call(B("Missiles"), "AddParts", kept, side, 1000.0);
            return i;
        }
        object ours = Silo("blue", Base("blue", 0), 990001), theirs = Silo("red", Base("red", 0), 990002);
        int Counted(string side) => (int)R("BuilderNuclear").GetMethod("Built", All).Invoke(null, new object[] { state, side, "IsSilo" });
        Check(Counted("blue") >= 1 && Counted("red") >= 1, "GCO's satellites count what stands, by the add-on's word for it");
        string Refused(object silo, bool mirv = false) => (string)Call(B("Nuclear"), "Refusal", state, silo, mirv, -1);
        string locked = (string)R("BuilderNuclear").GetField("Locked", All).GetValue(null);
        bool Fire(object silo, object at, bool mirv = false)
        {
            var a = new object[] { state, silo, at, mirv, false, false, -1, null };
            string said = (string)B("Nuclear").GetMethod("Fire", All).Invoke(null, a);
            if (!(bool)a[5]) Console.WriteLine("  not fired: " + said);
            return (bool)a[5];
        }

        // Locked, for both, whatever the add-on's own trigger says.
        Console.WriteLine("  " + missile + ": " + Refused(ours) + " | " + Refused(theirs));
        Check(Refused(ours) == locked && Refused(theirs) == locked && Refused(ours, true) == locked, "both sides' silos are locked on the first day");
        Check(!Fire(ours, At(Base("red", 1))) && ((IList)Get(kept, "SiloShots")).Count == 0, "and nothing leaves them");
        Set(kept, "NukesUsed", true);
        Run(30);
        Check(Used("red") == 0 && Used("blue") == 0 && ((ICollection)Get(nukes, "Released")).Count == 0, "the add-on's AI does not fire on its own account");
        Check((bool)Call(R("WorldNuclear"), "Armed", state, "blue"), "a side with a silo ready counts as armed");

        // Losing releases it, with nothing at sea or in MNO's own silos.
        will["blue"] = 250; will["red"] = 900;
        Run(1.5);
        Check((bool)Call(nukes, "Open", "blue") && Refused(ours) == null && Refused(theirs) == locked, "a losing side has its silos, the enemy not: " + Refused(ours));
        Check(Told().Any(m => m.StartsWith("We are losing the war") && m.Contains("your own silos and launchers")), "and is told where they are");

        // Our strike: one use, at MNO's price, and the larger of the two for the side hit.
        object target = Base("red", 1);
        double red = will["red"], blue = will["blue"];
        Check(Fire(ours, At(target)), "one is fired");
        Check((bool)Call(R("BuilderNuclear"), "Is", state, Each(Get(state, "Salvos")).Last()), "it is known for what it is on its way");
        Run(3);
        Console.WriteLine("  war will: red " + red + " to " + will["red"] + ", blue " + blue + " to " + will["blue"]);
        Check(Used("blue") == 1 && Convert.ToInt32(Get(((IDictionary)Get(score, "Sides"))["blue"], "First")) == 1, "it counts once, as the first use: " + Used("blue"));
        Check((bool)Call(nukes, "Open", "red"), "the side fired on is released");
        Check(red - will["red"] >= 39 && red - will["red"] < 60, "it loses 40, not 40 and the add-on's 10 as well");
        Check(blue - will["blue"] >= 59 && blue - will["blue"] < 65 + 1, "the attacker pays for the first use");
        string struck = Told().Last(m => m.StartsWith("Our nuclear strike on "));
        Console.WriteLine("  > " + struck);
        Check(struck.Contains(": it got through. Expect an answer in kind."), "and reads what came of it");
        var runway = (IDictionary)Get(state, "RunwayDamagedUntil");
        double days = Each(runway.Values).Select(v => ((DateTime)v - Now()).TotalDays).DefaultIfEmpty(0).Max();
        Console.WriteLine("  runway out for " + days.ToString("0.0") + " days");
        foreach (string m in Told().Where(m => m.Contains((string)Get(target, "name")))) Console.WriteLine("  > " + m);
        Check(days > 25, "the base is devastated as by a submarine's missile");

        // The answer comes from the silo they built.
        Run(4);
        foreach (string m in Told().Where(m => m.Contains("uclear") || m.Contains("ballistic"))) Console.WriteLine("  > " + m);
        Check(Used("red") == 1 && Told().Any(m => m.StartsWith("Early warning: 1 ballistic missile launched at ")), "Red answers from its silo, once: " + Used("red"));
        Run(12);
        Check(Used("red") == 1, "and leaves it at that");
        Check(Refused(theirs) != null, "between answers its silo stays shut to the add-on's AI");

        // One missile with several warheads is one use.
        Set(ours, "ReadyAt", default(DateTime));
        blue = will["blue"];
        Check(Refused(ours, true) == null && Fire(ours, At(Base("red", 2)), true), "one with several warheads is fired: " + Refused(ours, true));
        Run(1, 1); // slow enough for the real one to split on its way
        Check(((IList)Get(kept, "SiloShots")).Count == 0 && Used("blue") == 2, "and counts once: " + Used("blue"));
        Check(blue - will["blue"] < 5, "without the add-on's price for each warhead: " + blue + " to " + will["blue"]);

        // Fired in a battle, one goes off without an arrival.
        object shot = New(B("SiloShot")), salvo = New(T("Core.State.Salvo")), there = At(Base("red", 3));
        Set(shot, "Nuclear", true); Set(shot, "Attacker", "blue"); Set(shot, "SiloId", 990001); Set(shot, "Lat", Get(there, "Lat")); Set(shot, "Lon", Get(there, "Lon")); Set(shot, "Target", "a contact"); Set(shot, "BlastNm", 2.0); Set(shot, "Warheads", 1);
        Set(salvo, "SideId", "blue");
        Call(B("Nuclear"), "Detonate", state, salvo, shot);
        Runs();
        Check(Used("blue") == 3, "one fired in a battle counts too");

        if (standIn)
        {
            // Shot down, it costs what it costs, and the other side loses nothing.
            Set(ours, "ReadyAt", default(DateTime));
            B("Strategic").GetField("ShootDown", All).SetValue(null, true);
            red = will["red"];
            Check(Fire(ours, At(Base("red", 2))), "one more is fired");
            Run(3);
            Check(Used("blue") == 4 && Told().Last(m => m.StartsWith("Our nuclear strike on ")).Contains(": it was shot down.") && Math.Abs(red - will["red"]) < 2, "shot down, it is a use and no hit");
            B("Strategic").GetField("ShootDown", All).SetValue(null, false);
        }

        var lines = (List<string>)Call(R("WorldNuclear"), "Report", state, "blue");
        Check(lines.Any(l => l.Contains("Construction Extension")), "F11 says that they are under the same rules");

        // NuclearRelease=0, and another author's campaign.
        R("NuclearRules").GetField("Never", All).SetValue(null, true);
        Set(ours, "ReadyAt", default(DateTime)); Set(theirs, "ReadyAt", default(DateTime));
        Check(Refused(ours) == locked, "a campaign without nuclear strikes has none from there either");
        R("NuclearRules").GetField("Never", All).SetValue(null, false);
        Set(definition, "id", "somebody.elses");
        Check(Refused(ours) == null && Refused(theirs) == null, "in another campaign the add-on's own rules hold");
        int before = Used("blue"); blue = will["blue"];
        Call(B("Nuclear"), "Detonate", state, salvo, shot);
        Check(Used("blue") == before && will["blue"] < blue, "its price for the attacker too");
        Runs();
        Console.WriteLine("Builder nuclear: " + checks + " checks passed against " + (standIn ? "a stand-in for" : "the real") + " Construction Extension in Dynamic Campaign Mod's own simulation; no Unity, stand-in units and seas, no PC gameplay claim.");
    }
}
