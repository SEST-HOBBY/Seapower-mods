using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Remoting.Messaging;
using System.Runtime.Remoting.Proxies;

// MNO Ground War (MNO.GroundWar.dll) installed on the real
// DynamicCampaignMod.dll in GCO, without Unity: an order on the F11 page,
// troops on the road through a saved game, the battle for a place as the
// campaign writes it, the same battle left to the commander, the place as a
// base of the campaign afterwards, and a bridge as a target of a strike. The
// map is made up (deep water, and land around the places fought for) and
// the unit list a stand-in. The rules
// themselves are tested without the game in GroundWarTests.cs.
// Usage: GroundWarDcmTests <flat refs> <SEST.RuntimeFixes.dll> <DynamicCampaignMod.dll> <campaign.json> <MNO.GroundWar.dll> [side]
static class GroundWarDcmTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static Assembly dcm, rt, gw;
    static object definition, nav, units, state, sim;
    static string side, foe, campaign;

    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception(why); }
    static Type T(string name) => dcm.GetType("DynamicCampaignMod." + name, true);
    static Type R(string name) => rt.GetType("Sest.RuntimeFixes." + name, true);
    static Type G(string name) => gw.GetType("Mno.Ground." + name, true);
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
    // The method of that name whose first parameters take these; the rest have defaults.
    static object On(Type t, object on, string method, params object[] args)
    {
        var m = t.GetMethods(All).First(x => x.Name == method && x.GetParameters().Length >= args.Length && x.GetParameters().Skip(args.Length).All(p => p.IsOptional)
            && args.Select((a, i) => a == null || x.GetParameters()[i].ParameterType.IsInstanceOfType(a)).All(ok => ok));
        var all = args.Concat(m.GetParameters().Skip(args.Length).Select(p => p.DefaultValue is DBNull ? null : p.DefaultValue)).ToArray();
        try { return m.Invoke(on, all); } catch (TargetInvocationException ex) { throw ex.InnerException; }
    }
    static object Call(object on, string method, params object[] args) => On(on.GetType(), on, method, args);
    static List<object> Each(object on, string name) => ((IEnumerable)Get(on, name)).Cast<object>().ToList();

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
                    case "Aircraft":
                        value = New(T("Core.Data.AircraftSpec"));
                        Set(value, "IniName", unit); Set(value, "DisplayName", unit); Set(value, "CruiseRangeNm", 4000.0);
                        object fit = New(T("Core.Data.LoadoutSpec")); Set(fit, "Name", "Default"); ((IList)Get(value, "Loadouts")).Add(fit);
                        break;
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

    // ---- The campaign ----------------------------------------------------------

    static object Load() => T("Core.Data.CampaignDefinition").GetMethods(All).Single(m => m.Name == "Load" && m.GetParameters().Length == 1).Invoke(null, new object[] { campaign });
    static void Open(object of)
    {
        state = of;
        sim = T("Core.Sim.CampaignSim").GetConstructors(All).First(c => c.GetParameters().Length == 3).Invoke(new[] { state, nav, units });
        T("Game.Session.CampaignSession").GetProperty("Sim", All).SetValue(null, sim, null);
    }
    static void Begin()
    {
        object options = New(T("Core.State.StartOptions"));
        Set(options, "PlayerSideId", side); Set(options, "GroupSeed", 7); Set(options, "NewRules", true);
        Set(options, "Mode", Enum.Parse(T("Core.State.CampaignMode"), "TheatreCommander"));
        Open(On(T("Core.Sim.StateFactory"), null, "Create", definition, units, options));
        Check(On(T("Core.Sim.GameStart"), null, "Apply", sim, options) == null, "the campaign starts");
        Call(sim, "Open");
    }
    // Into a saved game and out of it, with the campaign read afresh from its folder.
    static void Reload()
    {
        var save = T("Core.State.CampaignSave");
        object header = New(save.GetMethod("Write", All).GetParameters()[1].ParameterType);
        Set(header, "CampaignId", Get(definition, "id"));
        string text = (string)save.GetMethod("Write", All).Invoke(null, new[] { state, header });
        definition = Load();
        var read = new object[] { text, definition, null, null };
        object loaded = save.GetMethod("Read", All).Invoke(null, read);
        Check(loaded != null && read[3] == null, "the save opens: " + read[3]);
        Open(loaded); Call(sim, "Open");
    }
    static DateTime Now => (DateTime)Get(state, "Now");
    static object Theatre => On(G("WorldGround"), null, "Of", sim);
    static object Sim => Get(Theatre, "Sim");
    static object War => Get(Theatre, "War");
    static List<object> Missions => Each(War, "Missions");
    static string Holder(object place) => (string)Call(Sim, "Holder", place);
    static object Place(string name) => Each(Sim, "Places").Concat(Each(Theatre, "Bases")).FirstOrDefault(p => ((string)Get(p, "Name")).Contains(name)) ?? throw new Exception("no place " + name);

    // On until the hour, or until a battle for a place waits for the player.
    static object Advance(double hours)
    {
        for (var end = Now.AddHours(hours); Now < end;)
        {
            Call(sim, "Advance", Now.AddMinutes(30));
            if (Get(state, "PendingMerge") != null) Set(state, "PendingMerge", null);
            object e = Get(state, "PendingEngagement");
            if (e == null) continue;
            if (Get(e, "Landing") is object landing && (int)Get(landing, "TaskForceId") <= -500000) return e;
            Set(state, "PendingEngagement", null);
        }
        return null;
    }

    // ---- The page ----------------------------------------------------------------

    static List<KeyValuePair<string, Action<int>>> Page() => ((IEnumerable)On(G("GroundPage"), null, "Rows", sim, side)).Cast<object>()
        .Select(r => new KeyValuePair<string, Action<int>>((string)Get(r, "Item1"), (Action<int>)Get(r, "Item2"))).ToList();
    static void Has(string part) { var page = Page(); Check(page.Any(r => r.Key.Contains(part)), "the page has no line with \"" + part + "\":\n" + string.Join("\n", page.Select(r => r.Key))); }
    static void Press(string label, int step = 1) => Page().First(r => r.Key.StartsWith(" > " + label)).Value(step);

    // ---- "Forward a day" and "Forward a week" (WorldSkip.cs, WorldWeek.cs in the Runtime)

    static object run;
    static void Saved(string name, bool a, bool b, bool c) { }
    static string Go<K>(K target, DateTime? until, int operation)
    {
        var a = new object[] { sim, Call(New(T("Game.Session.ModOptions")), "FastForwardStops"), target, until, operation, null };
        run = T("Core.Sim.FastForward").GetMethod("Start", All).Invoke(null, a);
        return (string)a[5];
    }
    // The button, and "Go on" after whatever else stops the run, until something of ours does: what the player is shown.
    static (string As, string Text) Forward(Func<string, bool> ours, bool week = false)
    {
        Type skip = R("WorldSkip"), target = T("Core.Sim.FastForwardTarget"), menu = T("UI.TopBar.FastForwardMenuViewModel"), options = T("Game.Session.ModOptions");
        skip.GetField("autosave", All).SetValue(null, typeof(GroundWarDcmTests).GetMethod("Saved", All)); // DCM's own needs the game,
        options.GetField("_current", All).SetValue(null, New(options));                                     // and so does the player's file of settings
        var go = Delegate.CreateDelegate(typeof(Func<,,,>).MakeGenericType(target, typeof(DateTime?), typeof(int), typeof(string)), typeof(GroundWarDcmTests).GetMethod("Go", All).MakeGenericMethod(target));
        object shown = menu.GetConstructors(All).Single().Invoke(new[] { sim, go });
        DateTime until = Now.AddHours(week ? 168 : 24); string passed = "";
        for (bool on = false; Now < until; on = true)
        {
            if (week && !on) On(skip, null, "RunWeek", shown); else On(skip, null, "Run", shown, on);
            Check(Get(shown, "Refusal") == null, "the run begins: " + Get(shown, "Refusal"));
            for (int i = 0; i < 1500 && (bool)Get(run, "Running"); i++) Call(run, "Run", 1e9, null, 1);
            object record = Get(run, "Record"); string text = (string)Get(record, "StopText") ?? "", kind = Get(record, "Stop").ToString();
            if (ours(text)) return (kind, text);
            passed += " / " + kind + " " + text;
            Set(state, "PendingEngagement", null); Set(state, "PendingMerge", null);
        }
        throw new Exception("nothing of ours stopped the run:" + passed);
    }

    // ---- A mission, sent by hand and put before its place --------------------------

    static object Before(string from, string to, string whose, string way, int battalions)
    {
        object a = Place(from), b = Place(to);
        object no = Call(Sim, "Order", a, b, whose, way, battalions, way == "drop" ? 0 : 1, 0, whose == side, Now, "");
        Check(no == null, from + " to " + to + ": " + no);
        object m = Missions.Last();
        Set(m, "Phase", Enum.Parse(m.GetType().GetField("Phase", All).FieldType, "Arrived")); Set(m, "Lat", Get(b, "Lat")); Set(m, "Lon", Get(b, "Lon"));
        return b;
    }
    static object MissionOf(object contact) => Missions.Single(m => -500000 - (int)Get(m, "Id") == (int)Get(Get(contact, "Landing"), "TaskForceId"));

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Assembly.LoadFrom(Path.Combine(refs, "Seapower-Scripts.dll"));
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        dcm = Assembly.LoadFrom(Path.GetFullPath(args[2]));
        campaign = Path.GetFullPath(args[3]);
        gw = Assembly.LoadFrom(Path.GetFullPath(args[4]));
        side = args.Length > 5 ? args[5] : "blue"; foe = side == "blue" ? "red" : "blue";

        definition = Load();
        object bounds = Get(definition, "bounds");
        object map = On(T("Core.Geo.Heightmap"), null, "Made", bounds, (Func<double, double, short>)((la, lo) => (short)(new[] { (54.38, 18.47), (24.54, 118.13), (23.57, 119.63) }.Any(p => Math.Abs(la - p.Item1) < 0.3 && Math.Abs(lo - p.Item2) < 0.45) ? 40 : -2000)));
        nav = T("Core.Geo.NavGrid").GetConstructors(All).First(c => c.GetParameters().Length == 2).Invoke(new[] { map, bounds });
        units = new Units().GetTransparentProxy();
        foreach (string n in new[] { "WorldScore", "WorldLandWar", "WorldSkip", "WorldWeek" }) On(R(n), null, "Install", dcm);
        foreach (string n in new[] { "WorldPace", "WorldGround", "WorldBattalions", "WorldAttack" }) On(G(n), null, "Install", dcm);
        G("WorldBattalions").GetField("Missing", All).SetValue(null, new Func<string[], List<string>>(u => new List<string>())); // the unit list is a stand-in

        Begin();
        int bases = Each(definition, "bases").Count;
        Advance(1);
        Check(Each(Sim, "Places").Count > 4000, Each(Sim, "Places").Count + " places to take");
        Set(War, "Enemy", 0); Set(War, "Allies", 0); // only the orders given here

        // The page, and an order from it that is called back.
        foreach (string head in new[] { "SEND TROOPS", "STRAITS", "BRIDGES", "Battles for a place are fought by" }) Has(head);
        int had = Missions.Count;
        Press("Order"); Check(Missions.Count == had + 1, "the page sends troops");
        Press("Call them back"); Check(Missions.Count == had || Get(Missions.Last(), "Phase").ToString() == "Back", "the page calls them back");
        foreach (object m in Missions) ((IList)Get(War, "Missions")).Remove(m);

        // On the road through a saved game: the same column, as far as it was.
        string from = side == "blue" ? "Gdynia" : "Baltiysk";
        object goal = Place("Gdansk Lech");
        string nobody = (string)Call(Sim, "Order", Place(from), goal, side, "road", 2, 1, 0, true, Now, "");
        Check(nobody == null, "by road from " + from + ": " + nobody);
        Advance(1.5);
        string Told() => string.Join(" ", new[] { "Id", "Side", "From", "To", "Way", "Phase", "KmDone", "Strength", "Supply" }.Select(f => f + "=" + Get(Missions.Single(), f)));
        string was = Told();
        Reload();
        Check(Told() == was, "after loading " + Told() + ", before " + was);
        ((IList)Get(War, "Missions")).Clear();

        // The battle for the place as the campaign writes it, for the player to fight: the defence, or the attack.
        goal = Before("Baltiysk", "Gdansk Lech", "red", "road", 2);
        object contact = Advance(6);
        Check(contact != null, "a battle waits: " + string.Join("; ", Each(War, "Ended")));
        Check((bool)On(T("Core.Sim.CommandBattles"), null, "PlayersBattle", state, contact), "the battle is the player's");
        object none = New(T("Core.State.Deployment"));
        object plan = On(T("Core.Sim.ContactDefaults"), null, "Plan", sim, contact, none);
        var on = Each(plan, "Units");
        Check(on.All(u => Get(u, "Kind").ToString() == "Land"), "a ship or an aircraft is in a battle with none near");
        bool Fights(object u) => (bool)Get(u, "Ashore") || Convert.ToInt32(Get(u, "AshoreShipId")) != 0; // DCM: the garrison, the troops put ashore
        foreach (string s in new[] { side, foe }) { int n = on.Count(u => (string)Get(u, "SideId") == s && Fights(u)); Check(n >= 4 && n <= 24, n + " vehicles of " + s + " fight for the place: " + string.Join("; ", on.GroupBy(u => Get(u, "SideId") + " " + Get(u, "GroupName") + " ashore " + Get(u, "Ashore") + " ship " + Get(u, "AshoreShipId") + " goal " + Get(u, "Objective")).Select(g => g.Key + " " + g.Count()))); }
        Check(on.Count <= 60, on.Count + " vehicles");
        string vehicles = string.Join(" ", on.Where(Fights).Select(u => (string)Get(u, "UnitIni")).Distinct());
        foreach (string old in new[] { "usa_mbt_m60", "usa_apc_m113", "wp_mbt_t-55", "wp_mbt_t-62" }) Check(!vehicles.Contains(old), old + " in " + vehicles);
        object brief = On(T("Core.Sim.ContactBriefing"), null, "Build", sim, contact, none);
        string words = string.Join(" ", Each(brief, "Sections").SelectMany(x => (IEnumerable<string>)Get(x, "Item2")));
        Check(words.Contains("Gdansk"), "the briefing names the place: " + words);

        // Saved while it waits, loaded, and left to the commander: what the rules say.
        Reload();
        contact = Get(state, "PendingEngagement") ?? Advance(3);
        Check(contact != null, "the battle still waits after loading");
        object mission = MissionOf(contact); goal = Call(Sim, "At", Get(mission, "To"));
        object due = Call(Sim, "Rest", mission, goal, 1.0, 1.0, 0.0, 0.0);
        bool taken = (bool)Get(due, "Taken");
        On(T("Core.Sim.CommandBattles"), null, "Settle", sim, contact);
        Check(Get(state, "PendingEngagement") == null, "nothing waits any more");
        Check((Holder(goal) == "red") == taken, "the commander's battle ends as the rules say: " + Holder(goal) + ", taken " + taken);

        // A drop that wins (against a garrison worn down): the place becomes a base of the campaign.
        var (off, onto) = side == "blue" ? ("Ching Chuan", "Xiamen") : ("Zhangzhou", "Penghu");
        goal = Before(off, onto, side, "drop", 1);
        mission = Missions.Last(); Set(mission, "Strength", 30.0);
        contact = Advance(6);
        Check(contact != null, "a battle waits at " + onto + ": " + string.Join("; ", Each(War, "Ended")));
        plan = On(T("Core.Sim.ContactDefaults"), null, "Plan", sim, contact, none);
        object outcome = On(T("Core.Sim.ContactDefaults"), null, "Fight", sim, plan, 5);
        On(T("Core.Sim.ContactDefaults"), null, "Apply", sim, plan, outcome);
        Check(Holder(goal) == side, onto + " is held by " + Holder(goal));
        Check(Each(definition, "bases").Count > bases, "it is a base of the campaign");
        var kept = Each(War, "Places").Select(h => Get(h, "Place") + " " + Get(h, "Side")).ToList();
        Check(kept.Any(h => h == Get(goal, "Id") + " " + side), "held: " + string.Join("; ", kept));
        int count = Each(definition, "bases").Count;
        Reload();
        Check(Each(definition, "bases").Count == count && Holder(Call(Sim, "At", Get(goal, "Id"))) == side, "the base and its holder are there after loading");

        // "Forward a day" and "Forward a week" stop for a battle for a place, for a question about a mission and for enemy troops on the move.
        bool Ours(string x) => Get(state, "PendingEngagement") is object e && Get(e, "Landing") is object l && (int)Get(l, "TaskForceId") <= -500000;
        foreach (bool week in new[] { false, true })
        {
            ((IList)Get(War, "Missions")).Clear();
            goal = Before(side == "blue" ? "Zhangzhou" : "Ching Chuan", onto, foe, "drop", 2); // they want it back
            var stop = Forward(Ours, week);
            Check(stop.As == "ImportantBattle", "a battle for a place stops it: " + stop); Console.WriteLine("  " + stop);
            Check((bool)On(T("Core.Sim.CommandBattles"), null, "PlayersBattle", state, Get(state, "PendingEngagement")), "and is the player's");
            Set(state, "PendingEngagement", null); ((IList)Get(War, "Missions")).Clear();
            var (here, there) = side == "blue" ? ("Gdynia", "Poznan") : ("Pskov", "Pulkovo");
            string refused = (string)Call(Sim, "Order", Place(here), Place(there), side, "road", 1, 1, 0, true, Now, "");
            Check(refused == null, here + " to " + there + ": " + refused);
            object sent = Missions.Single(); Set(sent, "Leaves", Now); Advance(2); Check(Get(sent, "Phase").ToString() == "Moving", "they are on the road");
            Set(sent, "KmLeft", 1.0); // as if the way they were on had been that short
            stop = Forward(x => x.Contains("The way round is"), week);
            Check(stop.As == "Decision" && Missions.Contains(sent), "a longer way stops it, and they are still on it: " + stop); Console.WriteLine("  " + stop);
            // The same column as the enemy's, under a number whose dice show it within the hour.
            string hour = " " + ((DateTime)Get(War, "Ticked")).AddHours(1).Ticks / TimeSpan.TicksPerHour;
            Set(sent, "Side", foe); Set(sent, "Own", false); Set(sent, "Seen", false); Set(sent, "Id", Enumerable.Range(5000, 5000).First(i => (double)Call(Sim, "Roll", "seen " + i + hour) < 0.01));
            stop = Forward(x => x.Contains("seen on the move"), week);
            Check(stop.As == "IntelWarning", "enemy troops on the move stop it: " + stop); Console.WriteLine("  " + stop);
            object news = ((IList)Get(state, "Messages")).Cast<object>().Concat(Each(state, "Feed")).Last(m => (string)Get(m, "Text") == stop.Text);
            Check((bool)Call(New(T("Game.Session.ModOptions")), "Pauses", news), "and the clock that runs at its usual pace");
        }
        foreach (string n in new[] { "WorldSkip", "WorldWeek" }) Check((bool)R(n).GetProperty("Running", All).GetValue(null, null), n + " still runs");
        ((IList)Get(War, "Missions")).Clear();

        // A bridge as a target: made on the page, kept in the record, offered to a strike.
        Advance(25);
        for (int i = 0; i < 12 && !Page().Any(r => r.Key.StartsWith(" > Make it a target")); i++) Press("Bridge: "); // those on our own ground are for our engineers
        Press("Make it a target");
        Check(Each(War, "Targets").Count == 1, Each(War, "Targets").Count + " bridges are targets");
        Advance(1);
        foreach (string n in new[] { "WorldPace", "WorldGround", "WorldBattalions", "WorldAttack" }) Check((bool)G(n).GetProperty("Running", All).GetValue(null, null), n + " still runs");
        Console.WriteLine("GroundWarDcmTests " + side + ": " + checks + " checks passed");
    }
}
