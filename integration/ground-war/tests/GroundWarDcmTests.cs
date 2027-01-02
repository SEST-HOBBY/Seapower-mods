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
// With "divisions" behind the side: only where the player sends the divisions
// he has ordered (WorldDivisions.cs), from the order to the battalions ashore.
// With "captain" (Blue): a Career at Souda Bay, where the page opens and which
// divisions are the captain's.
// Usage: GroundWarDcmTests <flat refs> <SEST.RuntimeFixes.dll> <DynamicCampaignMod.dll> <campaign.json> <MNO.GroundWar.dll> [side [divisions | captain]]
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
    static void Begin(string career = null)
    {
        object options = New(T("Core.State.StartOptions"));
        Set(options, "PlayerSideId", side); Set(options, "GroupSeed", 7); Set(options, "NewRules", true);
        Set(options, "Mode", Enum.Parse(T("Core.State.CampaignMode"), career == null ? "TheatreCommander" : "Career"));
        if (career != null)
        {
            object start = Each(Get(definition, "careerStarts"), "starts").Single(x => (string)Get(x, "id") == career); string nation = ((List<string>)Get(start, "nations"))[0];
            Set(options, "CareerStartId", career); Set(options, "CareerNation", nation);
            Set(options, "CareerPick", T("Core.Sim.CareerStarts").GetMethod("DefaultPick", All).Invoke(null, new[] { definition, units, start, nation, null }));
        }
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
        int still = 0;
        for (var end = Now.AddHours(hours); Now < end;)
        {
            var was = Now; Call(sim, "Advance", Now.AddMinutes(30));
            if (Get(state, "PendingMerge") != null) Set(state, "PendingMerge", null);
            object e = Get(state, "PendingEngagement");
            Check(e != null || Now > was || ++still < 5, "the clock stands still: " + string.Join(", ", state.GetType().GetFields(All).Where(f => f.Name.StartsWith("Pending") && f.GetValue(state) != null).Select(f => f.Name)));
            if (e == null) continue;
            if (Get(e, "Landing") is object landing && (int)Get(landing, "TaskForceId") <= -500000) return e;
            Set(state, "PendingEngagement", null);
        }
        return null;
    }

    // ---- Room for a garrison ------------------------------------------------------

    static Func<K, double> Hill<K>(Func<object, double> h) => p => h(p);
    // An airfield at so many metres: level ground to the north of it, a mountain to the south.
    static (int Garrison, int Landing, double South) Room(double at, int garrison, int landing)
    {
        Type point = T("Core.Geo.GeoPoint"); object here = Activator.CreateInstance(point, 32.0, 22.0);
        Func<object, double> h = p => at + ((double)Get(p, "Lat") < 31.995 ? 600 : 0);
        var height = typeof(GroundWarDcmTests).GetMethod("Hill", All).MakeGenericMethod(point).Invoke(null, new object[] { h });
        object placed = On(T("Core.Sim.PortAssault"), null, "Place", height, here, here, garrison, landing, false);
        var spots = Each(placed, "Garrison");
        return (spots.Count, Each(placed, "Landing").Count, spots.Count == 0 ? 90 : spots.Min(p => (double)Get(p, "Lat")));
    }
    static void Hills()
    {
        foreach (double at in new[] { 20.0, 240, 660, 2300 })
        {
            var r = Room(at, 6, 0);
            Check(r.Garrison == 6 && r.South >= 31.99, "a garrison at " + at + " m: " + r);
        }
        var sea = Room(660, 6, 4);
        Check(sea.Garrison == 0 && sea.Landing == 0, "a landing from the sea keeps DCM's rule: " + sea);
    }

    // ---- The page ----------------------------------------------------------------

    static List<KeyValuePair<string, Action<int>>> Page() => ((IEnumerable)On(G("GroundPage"), null, "Rows", sim, side)).Cast<object>()
        .Select(r => new KeyValuePair<string, Action<int>>((string)Get(r, "Item1"), (Action<int>)Get(r, "Item2"))).ToList();
    static void Has(string part) { var page = Page(); Check(page.Any(r => r.Key.Contains(part)), "the page has no line with \"" + part + "\":\n" + string.Join("\n", page.Select(r => r.Key))); }
    static void Press(string label, int step = 1) => Page().First(r => r.Key.StartsWith(" > " + label)).Value(step);

    // ---- "Forward a day" and "Forward a week" (WorldSkip.cs, WorldWeek.cs in the Runtime)

    static object run;
    static void Saved(string name, bool a, bool b, bool c) { }
    static bool quiet; // the player has DCM's own "important battle" stop off
    static string Go<K>(K target, DateTime? until, int operation)
    {
        object options = New(T("Game.Session.ModOptions")); if (quiet) Set(options, "StopOnImportantBattle", false);
        var a = new object[] { sim, Call(options, "FastForwardStops"), target, until, operation, null };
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

    // ---- Divisions -----------------------------------------------------------------

    static object Fronts => Get(state, "Fronts");
    static List<object> Bounds => Each(War, "Divisions");
    static object Voyage(string id) => Each(Fronts, "Voyages").LastOrDefault(v => (string)Get(Get(v, "Division"), "Id") == id);
    static string Owner(string id) => (string)Call(state, "OwnerOf", id);
    static List<(string Id, string Name, bool Front)> Goals() => (List<(string, string, bool)>)On(G("WorldDivisions"), null, "Goals", Theatre, 99999.0);
    static object Made(string id, string nation)
    {
        object d = New(T("Core.State.DivisionState")), like = Each(Fronts, "Divisions").First(x => (string)Get(x, "SideId") == side && !(bool)Get(x, "Territorial"));
        foreach (string f in new[] { "Type", "Organisation", "SideId" }) Set(d, f, Get(like, f));
        Set(d, "Id", id); Set(d, "Name", id + " Division"); Set(d, "Nation", nation); Set(d, "Strength", 100.0);
        return d;
    }
    static object Sail(object division, string from, string to, double hours)
    {
        object v = New(T("Core.State.DivisionVoyage"));
        Set(v, "Division", division); Set(v, "FromBaseId", from); Set(v, "ToBaseId", to); Set(v, "SailAfter", Now.AddHours(hours));
        ((IList)Get(Fronts, "Voyages")).Add(v);
        return v;
    }
    static void Choose(string label, string what)
    {
        for (int i = 0; i < 200; i++) { var row = Page().First(r => r.Key.StartsWith(" > " + label)); if (row.Key.Contains(what)) return; row.Value(1); }
        Check(false, label + " never shows " + what);
    }
    static void Timed(string what) { var t = System.Diagnostics.Stopwatch.StartNew(); Page(); long one = t.ElapsedMilliseconds; Page(); Console.WriteLine("  the page " + what + ": " + one + " ms, again " + (t.ElapsedMilliseconds - one) + " ms"); }
    static string Lines() => string.Join("\n", Page().Select(r => r.Key).SkipWhile(r => !r.Contains("YOUR DIVISIONS")).TakeWhile(r => !r.Contains("SEND TROOPS")));
    static object Group(object v) => Each(state, "TaskForces").FirstOrDefault(f => (int)Get(f, "Id") == (int)Get(v, "GroupId"));
    // The convoy as if it had all but got there.
    static void Near(object v) { object b = Call(state, "Base", Get(v, "ToBaseId")), at = Call(state, "Position", b); Set(Group(v), "Position", Activator.CreateInstance(at.GetType(), (double)Get(at, "Lat") - 0.05, (double)Get(at, "Lon") - 0.05)); }

    // An hour here is a second or two: what loads or unloads is done with it now. Until it has sailed, or is ashore.
    static void Soon(object v)
    {
        string id = (string)Get(Get(v, "Division"), "Id"); int group = (int)Get(v, "GroupId");
        for (int i = 0; i < 12 && Voyage(id) is object now && (int)Get(now, "GroupId") == group; i++) { if ((DateTime)Get(now, "SailAfter") > Now) Set(now, "SailAfter", Now); Advance(1); }
    }

    static void Divisions()
    {
        Check(!Page().Any(r => r.Key.Contains("YOUR DIVISIONS")), "no division, no list:\n" + Lines());
        Timed("without divisions");
        var goals = Goals(); var fronts = goals.Where(g => g.Front).ToList();
        Check(fronts.Count > 1 && goals.Count(g => !g.Front) > 3 && goals.All(g => Owner(g.Id) == side), goals.Count + " ports to choose from");
        Check(fronts.All(g => g.Name.Contains(", ")), "a port of the land war says which front: " + string.Join("; ", fronts.Select(g => g.Name)));
        Console.WriteLine("  " + string.Join("; ", goals.Select(g => g.Name)));
        string front = fronts[0].Id, souda = side == "blue" ? "med_souda_bay_nsa" : goals.First(g => !g.Front && On(G("WorldDivisions"), null, "Airfield", Theatre, g.Id) != null).Id, soudaName = goals.First(g => g.Id == souda).Name, home = goals.Last(g => !g.Front && g.Id != souda).Id;
        object nation = Get(Call(state, "Base", home), "nation");

        // It musters: the wish is kept, also in a saved game, and followed when it is there.
        object order = New(T("Core.State.BuildOrder"));
        foreach (var (f, x) in new (string, object)[] { ("Id", 900001), ("SideId", side), ("UnitIni", "Test armored division \u2192 Baltic (Somewhere)"), ("Nation", nation), ("Started", Now), ("Days", 5.0), ("BaseId", home), ("YardId", home), ("Requested", true) }) Set(order, f, x);
        ((IList)Get(state, "BuildOrders")).Add(order);
        Advance(1);
        Check(Bounds.Count == 1 && (int)Get(Bounds[0], "Order") == 900001, Bounds.Count + " divisions noted"); Has("musters, ready in 5 days, then to the Baltic front (Somewhere)");
        Timed("with a division");
        Choose("Send it to", soudaName); Has("It stays there as six battalions"); Press("Send it there");
        Check((string)Get(Bounds[0], "To") == souda, "the page keeps where it should go"); Has("then to " + soudaName);
        Reload(); Check(Bounds.Count == 1 && (string)Get(Bounds[0], "To") == souda, "and so does a saved game");
        ((IList)Get(state, "BuildOrders")).Clear();
        object v = Sail(Made("MNO-1", (string)nation), home, front, 20);
        Advance(1); v = Voyage("MNO-1");
        Check((string)Get(Bounds.Single(), "Division") == "MNO-1", "the new division is the one that was ordered");
        Check((string)Get(v, "ToBaseId") == souda && (int)Get(v, "GroupId") == 0, "it waits for its ships to where it was sent: " + Get(v, "ToBaseId")); Has("loads at ");

        // While it loads, and at sea: somewhere else, and back again.
        Choose("Send it to", fronts[1].Name); Press("Send it there"); Check((string)Get(v, "ToBaseId") == fronts[1].Id, "another port while it loads");
        Choose("Send it to", soudaName); Has("nm by sea"); Has("ready for missions from there, by air from "); Press("Send it there"); Check((string)Get(v, "ToBaseId") == souda, "and back");
        Soon(v);
        Check(Group(v) != null && Lines().Contains("at sea for " + soudaName), "it sails: " + Lines()); Console.WriteLine(Lines());
        Choose("Send it to", fronts[1].Name); Press("Send it there");
        Check((string)Get(v, "ToBaseId") == fronts[1].Id && (string)Get(Get(Group(v), "Convoy"), "ToBaseId") == fronts[1].Id, "the ships turn to another port");
        Advance(1); Check((string)Get(v, "ToBaseId") == fronts[1].Id, "and keep to it");
        Choose("Send it to", soudaName); Press("Send it there"); Advance(1);
        Check((string)Get(Get(Group(v), "Convoy"), "ToBaseId") == souda && Get(Get(Group(v), "Convoy"), "Phase").ToString() == "Outbound", "and back at sea");

        // Ashore outside the land war: battalions for missions from there.
        Near(v); Reload(); v = Voyage("MNO-1"); Soon(v);
        Check(Voyage("MNO-1") == null && Bounds.Count == 0, "it is ashore");
        object landed = Each(War, "Ashore").Single(); double n = (double)Get(landed, "Battalions");
        Check((string)Get(landed, "Place") == souda && n > 4 && n <= 6, n + " battalions at " + Get(landed, "Place"));
        var told = ((IList)Get(state, "Messages")).Cast<object>().Concat(Each(state, "Feed")).Select(m => (string)Get(m, "Text")).ToList();
        Check(told.Any(x => x.Contains("MNO-1 Division is ashore at")) && !told.Any(x => x.Contains("struck off")), "the player hears of it: " + string.Join("; ", told.Where(x => x.Contains("MNO-1"))));
        Reload(); Check(Each(War, "Ashore").Count == 1, "they are there after loading"); Has("Landed at " + soudaName);
        object port = Call(Sim, "At", souda);
        Check((double)Call(Sim, "OfDivisions", port) >= 4 && (int)Call(Sim, "Most", port, 0) >= 4, "they go as one force, whatever his rank");
        G("GroundPage").GetField("from", All).SetValue(null, null); var shown = Page().Select(r => r.Key).SkipWhile(r => !r.Contains("SEND TROOPS")).Take(12).ToList(); Console.WriteLine(string.Join("\n", shown));
        Check(shown.Any(r => r.Contains("From: ") && r.Contains(" of a division, ready")), "the page opens where the division is");

        // Ashore in the land war: to the nearest port there and by sea to where he wants it. To a front: it stays a division.
        object cell = Get(Get(Get(sim, "Fronts"), "Map"), "Cells"); string quay = (string)Get(((IList)cell)[(int)Call(Get(sim, "Fronts"), "PortCellOf", front)], "Id");
        object second = Made("MNO-2", (string)nation); Set(second, "CellId", quay); ((IList)Get(Fronts, "Divisions")).Add(second);
        object bound = New(G("GroundWar+Bound")); foreach (var (f, x) in new[] { ("Division", "MNO-2"), ("Name", "MNO-2"), ("Nation", (string)nation) }) Set(bound, f, x);
        ((IList)Get(War, "Divisions")).Add(bound);
        Has("ashore, in the land war"); Choose("Send it to", fronts[1].Name); Press("Send it there");
        v = Voyage("MNO-2"); Check(v != null && (string)Get(v, "ToBaseId") == fronts[1].Id && !Each(Fronts, "Divisions").Contains(second), "it goes aboard: " + Lines());
        Soon(v); Near(v); Soon(v);
        Check(Each(Fronts, "Divisions").Any(d => (string)Get(d, "Id") == "MNO-2"), "it lands at the other front and stays a division");
        Advance(1); Check((bool)Get(Bounds.Single(), "There") && (string)Get(Bounds.Single(), "To") == "", "and is where he wanted it"); Has("ashore where you sent it");

        // A port that is lost: the front it was meant for.
        object third = Made("MNO-3", (string)nation); v = Sail(third, home, front, 100); Has("MNO-3 Division | loads at "); // a theatre commander has those nobody asked him about
        bound = New(G("GroundWar+Bound")); foreach (var (f, x) in new[] { ("Division", "MNO-3"), ("Name", "MNO-3"), ("Nation", (string)nation), ("To", souda) }) Set(bound, f, x);
        ((IList)Get(War, "Divisions")).Add(bound); Call(state, "SetOwner", souda, foe); Advance(1);
        Check((string)Get(Bounds.Last(), "To") == "" && (string)Get(v, "ToBaseId") == front, "a lost port is no goal any more"); Check(Each(War, "Ashore").Count == 0, "and who was there is lost with it");
        ByCountry();
        foreach (string x in new[] { "WorldPace", "WorldGround", "WorldDivisions" }) Check((bool)G(x).GetProperty("Running", All).GetValue(null, null), x + " still runs");
    }

    // A theatre commander steps a country at a time, every base of it can be reached, and no click moves the rows above "Order".
    static void ByCountry()
    {
        string Row(string label) => Page().Select(r => r.Key).FirstOrDefault(r => r.StartsWith(" > " + label + ": ", StringComparison.Ordinal));
        void Press(string label) => Page().First(r => r.Key.StartsWith(" > " + label + ": ", StringComparison.Ordinal)).Value(1);
        int At(string label) => Page().FindIndex(r => r.Key.StartsWith(" > " + label + ": ", StringComparison.Ordinal));
        Press("How many"); // clears the last order's answer
        Check(Row("Country") != null, "a country can be picked first: " + string.Join("\n", Page().Select(r => r.Key).SkipWhile(r => !r.Contains("SEND TROOPS")).Take(8)));
        Check(Page().Any(r => r.Key.Contains("An order is given with its right arrow")), "the answer's line is there before there is an answer");
        var seen = new List<string>(); int row = At("Country");
        do { seen.Add(Row("Country")); string from = Row("From"); Press("Country"); Check(Row("From") != from, "another country is another base: " + Row("Country") + Row("From")); Check(At("Country") == row, "the rows stay where they are"); } while (!seen.Contains(Row("Country")) && seen.Count < 80);
        Check(seen.Count > 2 && Row("Country") == seen[0], seen.Count + " countries, and round to the first");
        string land = Row("Country"); var bases = new HashSet<string>(); for (int i = 0; i < 40; i++) { bases.Add(Row("From")); Press("From"); Check(Row("Country") == land, "stepping the bases stays in the country"); }
        for (int i = 0; i < 4; i++) { string from = Row("From"); Press("How"); string now = Row("From"); Check(now.Split(',')[0] == from.Split(',')[0] || now.Contains("nobody to go to that way from "), "a base changed by the way says so: " + now); }
        Console.WriteLine(seen.Count + " countries, " + bases.Count + " base rows in " + land);
    }

    // The divisions a captain asked for before the update are found by his requests' records; the others are not his.
    static void Captain()
    {
        var page = Page().Select(r => r.Key).ToList(); int at = page.FindIndex(r => r.Contains("SEND TROOPS")); Console.WriteLine(string.Join("\n", page.Skip(at).Take(12)));
        Check(page.Any(r => r.Contains("From: Naval Support Activity Souda Bay")) && page.Any(r => r.Contains("dropped from the air")) && page.Any(r => r.StartsWith(" > Order")), "the page opens on his own base, with somewhere to go");
        string front = Goals().First(g => g.Front).Id, home = Goals().First(g => !g.Front && g.Id != "med_souda_bay_nsa").Id;
        object old = New(T("Core.State.RequestRecord"));
        foreach (var (f, x) in new (string, object)[] { ("OrderId", 5), ("At", Now.AddDays(-6)), ("Name", "Finnish armored division \u2192 Baltic (Vilnius 2)"), ("Nation", "Finland") }) Set(old, f, x);
        ((IList)Get(Get(state, "CareerProgress"), "Requests")).Add(old);
        Sail(Made("MNO-1", "Finland"), home, front, 50); Sail(Made("MNO-2", "Sweden"), home, front, 50);
        On(G("WorldDivisions"), null, "Hour", Theatre); // the hour itself takes a minute with the stand-in unit list
        Check((string)Get(Bounds.Single(), "Division") == "MNO-1", "the division he asked for is his, the other is not"); Check(!Lines().Contains("MNO-2"), Lines());
        Check(Goals()[0].Id == "med_souda_bay_nsa", "his own base comes first: " + Goals()[0].Name);
        Choose("Send it to", "Souda Bay"); Press("Send it there"); Console.WriteLine(Lines());
        Check((string)Get(Voyage("MNO-1"), "ToBaseId") == "med_souda_bay_nsa" && (string)Get(Voyage("MNO-2"), "ToBaseId") == front, "and goes where he sends it");

        // One asked for "where most needed" has no front in its name, and its order carries a cargo ship.
        object order = New(T("Core.State.BuildOrder")), asked = New(T("Core.State.RequestRecord"));
        foreach (var (f, x) in new (string, object)[] { ("Id", 2320), ("SideId", "blue"), ("UnitIni", "civ_ms_sealift_pacific"), ("Nation", "US"), ("Started", Now), ("Days", 0.5), ("YardId", "med_souda_bay_nsa"), ("Requested", true) }) Set(order, f, x);
        foreach (var (f, x) in new (string, object)[] { ("OrderId", 2320), ("At", Now), ("Name", "US airborne division"), ("Nation", "US") }) Set(asked, f, x);
        ((IList)Get(state, "BuildOrders")).Add(order); ((IList)Get(Get(state, "CareerProgress"), "Requests")).Add(asked);
        Has("US airborne division"); Has("then to where it is needed most");
    }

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
        foreach (string n in new[] { "WorldPace", "WorldGround", "WorldBattalions", "WorldAttack", "WorldDivisions" }) On(G(n), null, "Install", dcm);
        G("WorldBattalions").GetField("Missing", All).SetValue(null, new Func<string[], List<string>>(u => new List<string>())); // the unit list is a stand-in

        Begin(args.Length > 6 && args[6] == "captain" ? "gco_us_navbase_souda" : null);
        int bases = Each(definition, "bases").Count;
        Advance(1);
        Check(Each(Sim, "Places").Count > 4000, Each(Sim, "Places").Count + " places to take");
        Set(War, "Enemy", 0); Set(War, "Allies", 0); // only the orders given here
        if (args.Length > 6) { if (args[6] == "captain") Captain(); else Divisions(); Console.WriteLine("GroundWarDcmTests " + side + " " + args[6] + ": " + checks + " checks passed"); return; }

        // The page, and an order from it that is called back.
        foreach (string head in new[] { "SEND TROOPS", "STRAITS", "BRIDGES", "Battles for a place are fought by" }) Has(head);
        int had = Missions.Count;
        Press("Order"); Check(Missions.Count == had + 1, "the page sends troops");
        Press("Call them back"); Check(Missions.Count == had || Get(Missions.Last(), "Phase").ToString() == "Back", "the page calls them back");
        foreach (object m in Missions) ((IList)Get(War, "Missions")).Remove(m);

        // Several battalions for one army: each of its bases keeps one, a harbour and its airfield the same, and a column takes its base's.
        var armies = (IList)G("WorldBattalions").GetField("battalions", All).GetValue(null); string host = side == "blue" ? "US" : "China"; var listed = armies.Cast<object>().ToList(); object first = listed.First(b => (string)Get(b, "Nation") == host && !(bool)Get(b, "Landing"));
        object invasions = Get(sim, "Invasions"); List<string> Stand(object b) => (List<string>)Call(invasions, "GarrisonUnits", b);
        string[] gone = { "usa_mbt_m60", "usa_apc_m113", "wp_mbt_t-55", "wp_mbt_t-62" }; var stand = Each(definition, "bases").Where(b => Owner((string)Get(b, "id")) != null).ToDictionary(b => (string)Get(b, "id"), Stand);
        Console.WriteLine("  the garrisons of " + stand.Count + " bases have " + stand.Values.Min(u => u.Count) + " to " + stand.Values.Max(u => u.Count) + " vehicles of " + stand.Values.SelectMany(u => u).Distinct().Count() + " kinds; with one of " + string.Join(", ", gone) + ": " + string.Join(", ", Each(definition, "bases").Where(b => stand.TryGetValue((string)Get(b, "id"), out var u) && u.Intersect(gone).Any()).Select(b => (string)Get(b, "nation")).Distinct()));
        Check(stand.Values.All(u => u.Count >= 4 && u.Count <= 24), "a garrison of up to 24 vehicles: " + string.Join("; ", stand.Where(u => u.Value.Count > 24 || u.Value.Count < 4).Select(u => u.Key + " " + u.Value.Count)));
        foreach (object b in listed.Where(b => (string)Get(b, "Nation") == host && !(bool)Get(b, "Landing") && b != first)) armies.Remove(b); // one, and a made-up second
        var homes = Each(definition, "bases").Where(b => (string)Get(b, "nation") == host && Owner((string)Get(b, "id")) == side).ToList(); string plain = string.Join(" ", Stand(homes[0]).Distinct());
        object second = Activator.CreateInstance(first.GetType(), true); foreach (string f in new[] { "Nation", "Name", "Support" }) Set(second, f, Get(first, f));
        Set(second, "Kind", "garrison 2"); Set(second, "Vehicles", new List<(string, int, string)> { ("test_ifv", 4, "AntiTank") }); armies.Insert(armies.IndexOf(first) + 1, second);
        var garrisons = homes.ToDictionary(b => (string)Get(b, "id"), b => string.Join(" ", Stand(b).Distinct()));
        Check(garrisons.Values.Any(g => g.Contains("test_ifv")) && garrisons.Values.Any(g => g == plain) && garrisons.Values.All(g => g == plain || g.Contains("test_ifv")), host + "'s bases have one or the other: " + string.Join("; ", garrisons.Values.GroupBy(g => g).Select(g => g.Key + " at " + g.Count())));
        Check(homes.All(b => string.Join(" ", Stand(b).Distinct()) == garrisons[(string)Get(b, "id")]), "and keep it");
        foreach (object b in homes) if (Call(definition, "ColocatedPort", b) is object harbour) Check(string.Join(" ", Stand(harbour).Distinct()) == garrisons[(string)Get(b, "id")], "a harbour and its airfield have one garrison");
        foreach (var g in garrisons.Take(40)) Check((Get(On(G("WorldBattalions"), null, "Army", host, side, g.Key), "Kind").ToString() == "garrison 2") == g.Value.Contains("test_ifv") || Call(definition, "ColocatedPort", homes.First(b => (string)Get(b, "id") == g.Key)) != null, "a column from " + g.Key + " is of its base's battalion");
        armies.Clear(); foreach (object b in listed) armies.Add(b);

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
        // Both sides look at each other, and the column has a dry way in.
        (double Lat, double Lon) Spot(object p) => ((double)Get(p, "Lat"), (double)Get(p, "Lon"));
        double Toward((double Lat, double Lon) a, (double Lat, double Lon) b) { double x = (b.Lon - a.Lon) * Math.Cos(a.Lat * Math.PI / 180); return (Math.Atan2(x, b.Lat - a.Lat) * 180 / Math.PI + 360) % 360; }
        var column = on.Where(u => Convert.ToInt32(Get(u, "AshoreShipId")) < -500000).ToList(); var facing = on.Where(u => (bool)Get(u, "Ashore") && (bool)Get(u, "Objective") && !column.Contains(u)).ToList();
        var centre = (column.Average(u => Spot(Get(u, "Position")).Lat), column.Average(u => Spot(Get(u, "Position")).Lon));
        foreach (object u in facing) { double turned = Math.Abs(((double)Get(u, "HeadingDeg") - Toward(Spot(Get(u, "Position")), centre) + 540) % 360 - 180); Check(turned < 45, "a defender looks " + turned.ToString("0") + " degrees away from the column"); }
        Check(column.All(u => Get(u, "Waypoint") != null), "a vehicle of the column has nowhere to go"); Console.WriteLine("  " + facing.Count + " defenders face " + column.Count + " attackers, " + column.Count(u => Get(u, "Path") != null) + " of them go round water");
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
        // No value lost on either side is a draw to DCM; who has the place has won.
        var guards = Each(plan, "Units").Where(u => Get(u, "Kind").ToString() == "Land" && (string)Get(u, "SideId") == foe).Select(u => (string)Get(u, "Tag")).ToList();
        // A minute into the battle DCM asks whether any enemy is left: the vehicles are, until the last is gone.
        Type exit = T("Core.Sim.BattleExit"), point = T("Core.Geo.GeoPoint");
        bool Gone(Func<string, bool> lives)
        {
            object back = New(exit.GetNestedType("Readback", All));
            var alive = (IDictionary)Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(typeof(string), point));
            foreach (object u in Each(plan, "Units")) if (lives((string)Get(u, "Tag"))) alive[(string)Get(u, "Tag")] = Get(u, "Position");
            Set(back, "Alive", alive); Set(back, "Destroyed", new HashSet<string>(guards.Where(t => !lives(t)))); Set(back, "Hours", 0.1);
            return (bool)exit.GetMethods(All).Single(m => m.Name == "EnemyGone" && m.GetParameters().Length == 2).Invoke(null, new[] { plan, back });
        }
        Check(!Gone(t => true), "the defenders stand, and the battle says no enemy is left");
        // Those who hold the place count; the flak of an airfield nearby does not.
        var holders = Each(plan, "Units").Where(u => guards.Contains((string)Get(u, "Tag")) && (bool)Get(u, "Objective")).Select(u => (string)Get(u, "Tag")).ToList();
        Check(holders.Count > 0, "nobody holds the place");
        foreach (string last in holders) Check(!Gone(t => !guards.Contains(t) || t == last), "one defender stands, and the battle says no enemy is left: " + last);
        Check(Gone(t => !guards.Contains(t)), "every defender gone, and the battle does not notice");
        object Blank() { object r = New(T("Core.State.BattleReport")); Set(r, "PlayerSideId", side); foreach (string s in new[] { side, foe }) { object x = New(T("Core.State.SideResult")); Set(x, "SideId", s); ((IDictionary)Get(r, "Sides"))[s] = x; } return r; }
        object blank = Blank(); On(G("WorldAttack"), null, "AfterScored", plan, new HashSet<string>(guards), blank);
        Check((string)Get(blank, "Outcome") == "Victory" && (int)Get(Get(blank, "Player"), "Renown") == 5, "every defender gone: " + Get(blank, "Outcome"));
        blank = Blank(); On(G("WorldAttack"), null, "AfterScored", plan, new HashSet<string>(), blank);
        Check((string)Get(blank, "Outcome") == "Draw", "both still stand: " + Get(blank, "Outcome"));
        object outcome = On(T("Core.Sim.ContactDefaults"), null, "Fight", sim, plan, 5);
        On(T("Core.Sim.ContactDefaults"), null, "Apply", sim, plan, outcome);
        Check(Holder(goal) == side, onto + " is held by " + Holder(goal));
        object stamped = Each(state, "Reports").Last(r => (int)Get(r, "EngagementId") == (int)Get(contact, "Id"));
        Check((string)Get(stamped, "Outcome") == "Victory", "the report of a place taken says " + Get(stamped, "Outcome"));
        Check(Each(definition, "bases").Count > bases, "it is a base of the campaign");
        var kept = Each(War, "Places").Select(h => Get(h, "Place") + " " + Get(h, "Side")).ToList();
        Check(kept.Any(h => h == Get(goal, "Id") + " " + side), "held: " + string.Join("; ", kept));
        int count = Each(definition, "bases").Count;
        Reload();
        Check(Each(definition, "bases").Count == count && Holder(Call(Sim, "At", Get(goal, "Id"))) == side, "the base and its holder are there after loading");

        Hills();

        // "Forward a day" and "Forward a week" stop for a battle for a place, for a question about a mission and for enemy troops on the move.
        bool Ours(string x) => Get(state, "PendingEngagement") is object e && Get(e, "Landing") is object l && (int)Get(l, "TaskForceId") <= -500000;
        foreach (bool week in new[] { false, true })
        {
            ((IList)Get(War, "Missions")).Clear();
            goal = Before(side == "blue" ? "Zhangzhou" : "Ching Chuan", onto, foe, "drop", 2); // they want it back
            quiet = true; var stop = Forward(Ours, week); quiet = false; // he asked for it on the page: that is enough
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
        foreach (string n in new[] { "WorldPace", "WorldGround", "WorldBattalions", "WorldAttack", "WorldDivisions" }) Check((bool)G(n).GetProperty("Running", All).GetValue(null, null), n + " still runs");
        Console.WriteLine("GroundWarDcmTests " + side + ": " + checks + " checks passed");
    }
}
