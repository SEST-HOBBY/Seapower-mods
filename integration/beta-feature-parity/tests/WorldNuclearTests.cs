using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Remoting.Messaging;
using System.Runtime.Remoting.Proxies;

// GCO's nuclear rules (NuclearRules.cs, WorldNuclear.cs) and the blast's rule
// (NuclearBlast.cs), with the hooks installed on the real
// DynamicCampaignMod.dll: DCM's own campaign simulation runs a Japan against
// China war without Unity (an all-sea map, a stand-in unit list), as in
// WorldScoreTests.cs. Nothing is drawn and no blast is seen.
// Usage: WorldNuclearTests <flat refs> <SEST.RuntimeFixes.dll> <DynamicCampaignMod.dll> <campaign.json>
static class WorldNuclearTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    const string Boomer = "wp_rsm-56_mw", Cruise = "test_cruise";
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
                        if (unit == Boomer || unit == Cruise)
                        {
                            Set(value, "Category", Enum.Parse(T("Core.Data.AmmoCategory"), "Missile")); Set(value, "Land", true); Set(value, "LandInstallation", true);
                            Set(value, "RangeNm", unit == Boomer ? 5400.0 : 900.0); Set(value, "SpeedKnots", unit == Boomer ? 12000.0 : 500.0); Set(value, "Power", unit == Boomer ? 0.0 : 40.0);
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

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        var game = Assembly.LoadFrom(Path.Combine(refs, "Seapower-Scripts.dll"));
        rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        dcm = Assembly.LoadFrom(Path.GetFullPath(args[2]));
        string file = Path.GetFullPath(args[3]);

        // 1. The blast: the rule, and the hooks on the game's own methods.
        Func<float, float> falloff = x => (float)R("NuclearBlast").GetMethod("Falloff", All).Invoke(null, new object[] { x });
        Check(falloff(0f) == 1f && falloff(0.4f) == 1f && Math.Abs(falloff(0.8f) - 0.25f) < 1e-5 && Math.Abs(falloff(1f) - 0.16f) < 1e-5 && falloff(3f) == falloff(1f), "full force to 0.4 of the radius, a quarter at 0.8, 0.16 at the edge");
        Func<string, bool> nuclear = w => (bool)R("NuclearBlast").GetMethod("Nuclear", All).Invoke(null, new object[] { w });
        Check(nuclear(Boomer) && nuclear("USN_W88_MK5") && !nuclear("usn_rgm-84d") && !nuclear(null), "nuclear rounds are told from others");
        // The game's classes cannot start without Unity, so the hooks are not
        // installed here: every member is found, and so is each field a hook asks for.
        Call(R("NuclearBlast"), "Bind", game);
        foreach (var hook in new[] { new[] { "AfterDamage", "damage" }, new[] { "BeforeSplash", "splash" } })
            foreach (var p in R("NuclearBlast").GetMethod(hook[0], All).GetParameters().Where(p => p.Name.StartsWith("___")))
                Check(((MethodInfo)R("NuclearBlast").GetField(hook[1], All).GetValue(null)).DeclaringType.GetField(p.Name.Substring(3), All)?.FieldType == p.ParameterType, hook[0] + " finds " + p.Name);
        Type ap = game.GetType("SeaPower.AmmunitionParameters"), sphere = game.GetType("SeaPower.OverlapSphereParams");
        object shot = System.Runtime.Serialization.FormatterServices.GetUninitializedObject(ap), found = New(sphere);
        ap.GetField("_ammunitionFileName", All).SetValue(shot, "usn_rgm-84d");
        Call(R("NuclearBlast"), "BeforeSplash", shot, found);
        Check(((Array)Get(found, "results")).Length == 500, "another round's blast is the game's");
        ap.GetField("_ammunitionFileName", All).SetValue(shot, Boomer);
        Call(R("NuclearBlast"), "BeforeSplash", shot, found);
        Check(((Array)Get(found, "results")).Length == 4096, "a nuclear blast takes in a whole task group");

        // 2. The rules alone.
        object rules = New(R("NuclearRules"));
        Func<double, double, double, bool> losing = (w, s, e) => (bool)R("NuclearRules").GetMethod("Losing", All).Invoke(null, new object[] { w, s, e });
        Check(losing(300, 1000, 700) && !losing(301, 1000, 700) && !losing(200, 1000, 150) && !losing(0, 0, 10), "losing badly: 30 % of the will, and behind the enemy");
        var t0 = new DateTime(2028, 10, 1);
        Check((bool)Call(rules, "Release", "red", "hit", t0) && !(bool)Call(rules, "Release", "red", "losing", t0), "a side is released once");
        Call(rules, "Struck", "red", 3, true, t0); Call(rules, "Struck", "red", 3, true, t0.AddHours(1)); Call(rules, "Struck", "blue", 3, false, t0);
        var due = Each(Get(rules, "Due")).ToList();
        Check(due.Count == 1 && (int)Get(due[0], "Missiles") == 4 && (DateTime)Get(due[0], "At") == t0.AddHours(3), "one answer, four missiles at most, three hours on; the player answers himself");
        string Text(object s) => (string)Call(R("WorldSidesRules"), "Json", Call(s, "Save"));
        Check(Text(Call(R("NuclearRules"), "Load", Call(R("StormSidecar"), "ParseJson", Text(rules)))) == Text(rules), "the rules are read back as written");

        // 3. Dynamic Campaign Mod's own campaign.
        if (dcm.GetType("DynamicCampaignMod.UI.Start.StartPage", false) == null)
        {
            Call(R("WorldNuclear"), "Bind", dcm);
            Console.WriteLine("World nuclear: " + checks + " rule checks passed; members found in this older Dynamic Campaign Mod, no war run.");
            return;
        }
        var choice = R("WorldSideChoice");
        choice.GetField("game", All).SetValue(null, game);
        Call(choice, "Bind", dcm);
        Call(R("WorldScore"), "Install", dcm);
        Call(R("WorldNuclear"), "Install", dcm);
        void Runs() => Check(!(bool)R("WorldNuclear").GetField("stopped", All).GetValue(null) && !(bool)R("WorldScore").GetField("stopped", All).GetValue(null), "nothing stopped itself");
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
        Check(T("Core.Sim.GameStart").GetMethod("Apply", All).Invoke(null, new[] { sim, options }) == null, "the war starts");
        Call(sim, "Open");
        object strikes = Get(sim, "Strikes"), score = Call(R("WorldScore"), "ScoreOf", state);
        object nukes = Get(score, "Nuclear");
        DateTime Now() => (DateTime)Get(state, "Now");
        void Run(double hours) { for (var end = Now().AddHours(hours); Now() < end; ) { Call(sim, "Advance", Now().AddMinutes(30)); Runs(); } }

        // One submarine a side, at sea, far from everybody.
        object Sub(string side, double la, double lo, int id)
        {
            object force = New(T("Core.State.TaskForce")), hull = New(T("Core.State.Hull"));
            Set(hull, "Id", id + 1); Set(hull, "UnitIni", "test_ssbn_" + side); Set(hull, "Name", side + " boat"); Set(hull, "Fuel", 1.0);
            ((Dictionary<string, int>)Get(hull, "Ammo"))[Boomer] = 16;
            Set(force, "Id", id); Set(force, "Name", side + " deterrent"); Set(force, "SideId", side); Set(force, "Nation", side == "blue" ? "Japan" : "China"); Set(force, "Position", New(T("Core.Geo.GeoPoint"), la, lo));
            ((IList)Get(force, "Ships")).Add(hull);
            ((IList)Get(state, "TaskForces")).Add(force);
            return force;
        }
        object ours = Sub("blue", 10, 150, 9100), theirs = Sub("red", 5, 160, 9200);
        int Aboard(object force) => ((Dictionary<string, int>)Get(((IList)Get(force, "Ships"))[0], "Ammo"))[Boomer];
        int Load(object force) => ((Dictionary<string, int>)Call(strikes, "LandAttackLoad", force)).Values.Sum();
        object Owned(string side) => Each(Get(Get(state, "Definition"), "bases")).Where(b => (string)Call(state, "OwnerOf", Get(b, "id")) == side && Get(b, "kind").ToString() == "AirBase")
            .OrderByDescending(b => Each(Get(state, "Squadrons")).Where(s => (string)Get(s, "BaseId") == (string)Get(b, "id") && (string)Get(s, "SideId") == side).Sum(s => Each(Get(s, "Airframes")).Count(f => Get(f, "Status").ToString() != "Airborne"))).First();
        object target = Owned("red");
        string FireAt(object force, object b, int n)
        {
            var a = new object[] { force, b, n, null, null };
            return (string)((MethodInfo)R("WorldNuclear").GetField("fire", All).GetValue(null)).Invoke(strikes, a);
        }

        // Locked: neither side has them to fire, by any of DCM's ways.
        Check(Load(ours) == 0 && Load(theirs) == 0, "nobody's nuclear missiles are on offer on the first day");
        Check(FireAt(ours, target, 1) == "blue deterrent carries no land-attack missiles." && FireAt(theirs, Owned("blue"), 1) != null && Aboard(ours) == 16, "and none can be fired");
        ((Dictionary<string, int>)Get(((IList)Get(ours, "Ships"))[0], "Ammo"))[Cruise] = 4;
        Check(Load(ours) == 4, "conventional missiles aboard are not locked");
        Run(2);
        Check(Aboard(ours) == 16 && Aboard(theirs) == 16 && ((ICollection)Get(nukes, "Released")).Count == 0, "the war goes on conventionally");

        // Losing badly releases them.
        var will = (IDictionary<string, double>)Get(Get(state, "WarWill"), "Will");
        will["blue"] = 250; will["red"] = 900;
        Run(1.5);
        List<string> Told() => Each(Get(state, "Messages")).Where(m => (string)Get(m, "SideId") == "blue").Select(m => (string)Get(m, "Text")).ToList();
        Check((bool)Call(nukes, "Open", "blue") && !(bool)Call(nukes, "Open", "red") && Told().Any(m => m.StartsWith("We are losing the war: our nuclear missiles are released.")), "a side that is losing badly is released, and told");
        Check(Load(ours) == 4, "a group with both kinds strikes with the conventional");
        ((Dictionary<string, int>)Get(((IList)Get(ours, "Ships"))[0], "Ammo")).Remove(Cruise);
        Check(Load(ours) == 16 && Load(theirs) == 0, "the submarine has hers, the enemy's stay locked");
        var allowance = (IDictionary)strikes.GetType().GetMethods(All).Single(m => m.Name == "AiAllowance" && m.GetParameters()[1].ParameterType == T("Core.Geo.GeoPoint")).Invoke(strikes, new[] { ours, Call(state, "Position", target) });
        Check(allowance.Count == 0, "DCM's AI on the player's side does not get them");

        // The menu.
        object MenuFor(object force)
        {
            object list = New(typeof(List<>).MakeGenericType(T("UI.Map.OrderEntry")));
            T("UI.Map.OrdersMenu").GetMethod("SeaStrikeEntries", All).Invoke(null, new[] { sim, force, list });
            return list;
        }
        var menu = Each(MenuFor(ours)).ToList();
        foreach (object e in menu) Console.WriteLine("  [" + Get(e, "Header") + "] " + Get(e, "Tip"));
        Check(menu.Any(e => (string)Get(e, "Header") == "Nuclear strike on base") && menu.Any(e => (string)Get(e, "Header") == "Nuclear missiles to fire (16 aboard)"), "the menu says what is fired");
        var locked = Each(MenuFor(theirs)).ToList();
        Check(locked.Count == 1 && (string)Get(locked[0], "Header") == "Nuclear strike (locked)" && !(bool)Get(locked[0], "Enabled"), "and shows a locked one");
        Check(Get(locked[0], "Class").ToString() == "Strike" && !string.IsNullOrEmpty((string)Get(locked[0], "Description")), "under Strike, where the player looks for it");

        // A strike.
        string id = (string)Get(target, "id");
        var place = new HashSet<string>(Each(Get(strikes, "_invasions").GetType().GetMethods(All).Single(m => m.Name == "Place" && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType == target.GetType()).Invoke(Get(strikes, "_invasions"), new[] { target })).Select(b => (string)Get(b, "id")));
        int Parked() => Each(Get(state, "Squadrons")).Where(s => (string)Get(s, "SideId") == "red" && place.Contains((string)Get(s, "BaseId") ?? "")).Sum(s => Each(Get(s, "Airframes")).Count(f => Get(f, "Status").ToString() != "Airborne"));
        int parked = Parked();
        double redWill = will["red"];
        Check(FireAt(ours, target, 2) == null && Aboard(ours) == 14, "two missiles are fired at " + Get(target, "name"));
        object spec = Call(units, "Weapon", Boomer);
        Run(3);
        Check(((ICollection)Get(state, "Salvos")).Count == 0 || !Each(Get(state, "Salvos")).Any(s => (string)Get(s, "SideId") == "blue"), "they arrive");
        int left = Parked();
        var runway = (IDictionary)Get(state, "RunwayDamagedUntil");
        double days = place.Where(p => runway.Contains(p)).Select(p => ((DateTime)runway[p] - Now()).TotalDays).DefaultIfEmpty(0).Max();
        Console.WriteLine("  " + Get(target, "name") + ": aircraft on the ground " + parked + " -> " + left + ", runway out " + days.ToString("0.0") + " days, Red's war will " + redWill + " -> " + will["red"].ToString("0"));
        Check(parked >= 4 && left <= parked / 3 && days > 25, "the base is devastated");
        Check((double)Get(spec, "Power") == 0, "and the round is as DCM read it");
        Check(will["red"] <= redWill - 30, "Red's war will falls");
        var tally = (IDictionary)Get(score, "Sides");
        Check((double)Get(tally["blue"], "Nuclear") == 2 && (double)Get(tally["blue"], "First") == 1 && (double)Get(tally["red"], "First") == 0, "Blue used two, first");
        Check(((List<KeyValuePair<string, double>>)Call(score, "Parts", "blue")).Any(p => p.Key == "Nuclear missiles used by us: 2, and used first" && p.Value == -400), "which costs 400 points");
        Check(((IDictionary<string, double>)Get(score, "Opinions")).Values.All(o => o < 0), "and every neutral country's goodwill");
        Check((bool)Call(nukes, "Open", "red") && Load(theirs) == 0, "Red is released, but not to DCM's AI");

        // The answer. DCM takes Red's idle boat off the map, as it does with its AI sides' ships.
        double RedUsed() => (double)Get(tally["red"], "Nuclear");
                Run(4.5);
        Check(RedUsed() == 2, "Red answers two with two, from a boat nobody sees: " + RedUsed());
        Check((double)Get(tally["red"], "First") == 0, "Red's are counted, not as first use");
        Check(((ICollection)Get(nukes, "Due")).Count == 0, "one answer for one strike");
        foreach (string m in Told().Where(m => m.Contains("uclear") || m.Contains("ballistic"))) Console.WriteLine("  > " + m);
        Check(Told().Any(m => m.StartsWith("Early warning: 2 ballistic missiles launched at ")) && Told().Any(m => m.StartsWith("The enemy's nuclear strike on ")), "the player is warned and told");
        Run(24);
        Check(RedUsed() == 2, "and Red, not losing, leaves it at that");

        // A losing Red goes on by itself, one missile at a time.
        will["red"] = 200; will["blue"] = 600;
        Run(2);
        Check(RedUsed() == 3, "a losing Red fires one more: " + RedUsed());
        will["red"] = 200;
        Run(20);
        Check(RedUsed() == 3, "and waits three days for the next");

        theirs = Sub("red", 5, 160, 9400);
        int OnMap() => Each(Get(state, "TaskForces")).Where(t => (string)Get(t, "SideId") == "red").SelectMany(t => Each(Get(t, "Ships"))).Sum(h => ((Dictionary<string, int>)Get(h, "Ammo")).TryGetValue(Boomer, out int n) ? n : 0);
        int onMap = OnMap();
        Check((int)Call(R("WorldNuclear"), "Launch", sim, state, "red", 2) == 2 && OnMap() == onMap - 2, "a boat on the map fires before an unseen one");

        // Ships in port.
        object port = Each(Get(Get(state, "Definition"), "bases")).Where(b => (string)Call(state, "OwnerOf", Get(b, "id")) == "red")
            .OrderByDescending(b => Hulls(b).Count).First();
        List<object> Hulls(object b) => Each(Get(state, "TaskForces")).Where(t => (string)Get(t, "SideId") == "red" && (string)Get(t, "PortId") == (string)Get(b, "id")).SelectMany(t => Each(Get(t, "Ships"))).ToList();
        var inPort = Hulls(port);
        Check(FireAt(ours, port, 6) == null, "six are fired at " + Get(port, "name"));
        Run(1);
        var afloat = new HashSet<object>(Each(Get(state, "TaskForces")).SelectMany(t => Each(Get(t, "Ships"))));
        int sunk = inPort.Count(h => !afloat.Contains(h)), hurt = inPort.Count(h => afloat.Contains(h) && (double)Get(h, "Damage") >= 0.3);
        Console.WriteLine("  " + Get(port, "name") + ": of " + inPort.Count + " ships in port " + sunk + " sunk, " + hurt + " damaged");
        Check(inPort.Count >= 5 && sunk >= inPort.Count * 0.3 && sunk + hurt <= inPort.Count, "most ships in port are sunk or damaged");

        // F11 and the save.
        var lines = (List<string>)Call(R("WorldScore"), "Report", state, "blue");
        foreach (string l in lines.Where(l => l.Contains("uclear") || l.Contains("NUCLEAR"))) Console.WriteLine("  | " + l);
        Check(lines.Any(l => l.StartsWith("#NUCLEAR WEAPONS  |  OURS RELEASED  |  THE ENEMY'S RELEASED")), "F11 shows it");
        object header = New(T("Core.State.CampaignSave").GetNestedType("Header", All));
        Set(header, "CampaignId", Get(definition, "id"));
        var read = new object[] { Call(T("Core.State.CampaignSave"), "Write", state, header), definition, null, null };
        object loaded = T("Core.State.CampaignSave").GetMethod("Read", All).Invoke(null, read);
        Set(loaded, "Definition", definition);
        Check(Text(Get(Call(R("WorldScore"), "ScoreOf", loaded), "Nuclear")) == Text(nukes), "a saved game keeps the release and the count");
        var old = (Dictionary<string, object>)Call(score, "Save"); old.Remove("nuclear");
        Check(!(bool)Call(Get(Call(R("CampaignScore"), "Load", old), "Nuclear"), "Open", "blue"), "a save from before this starts locked");

        // Aircraft: no nuclear loadouts in GCO, and another campaign has them back.
        object Loadout(string name, string round) { object l = New(T("Core.Data.LoadoutSpec")); Set(l, "Name", name); ((Dictionary<string, int>)Get(l, "Weapons"))[round] = 8; return l; }
        object bomber = New(T("Core.Data.AircraftSpec")), other = New(T("Core.Data.AircraftSpec"));
        foreach (object l in new[] { Loadout("Strike", "usn_agm-158a"), Loadout("StrikeNuke", "dts_b-61") }) ((IList)Get(bomber, "Loadouts")).Add(l);
        ((IList)Get(other, "Loadouts")).Add(Loadout("StrikeHeavy", "fr_asmp-a"));
        Call(R("WorldNuclear"), "Disarm", bomber); Call(R("WorldNuclear"), "Disarm", other);
        string Names(object spec2) => string.Join(",", Each(Get(spec2, "Loadouts")).Select(l => Get(l, "Name") + ":" + ((IDictionary)Get(l, "Weapons")).Count));
        Check(Names(bomber) == "Strike:1" && Names(other) == "Default:0", "the bomber keeps its conventional loadout, a purely nuclear one flies unarmed: " + Names(other));
        Set(definition, "id", "somebody.elses");
        T("Core.Sim.CampaignSim").GetConstructors(All).First(c => c.GetParameters().Length == 3).Invoke(new[] { state, nav, units });
        Check(Names(bomber) == "Strike:1,StrikeNuke:1" && Names(other) == "StrikeHeavy:1", "another author's campaign has them back");
        Check(Load(theirs) == Aboard(theirs), "and fires as Dynamic Campaign Mod has it");
        Runs();
        Console.WriteLine("World nuclear: " + checks + " checks passed against Dynamic Campaign Mod's own campaign simulation; no Unity, stand-in units and seas, no PC gameplay claim.");
    }
}
