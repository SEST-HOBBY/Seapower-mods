using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Remoting.Messaging;
using System.Runtime.Remoting.Proxies;

// The calm way to play GCO (CalmRules.cs, WorldCalm.cs, WorldSituation.cs,
// SituationPage.cs, WorldBattleSize.cs) on the real DynamicCampaignMod.dll:
// Careers begun through GameStart.Apply, contacts set up at sea, and two days of
// the same war with and without it. Nothing is drawn.
// Usage: WorldCalmTests <flat refs> <SEST.RuntimeFixes.dll> <DynamicCampaignMod.dll> <campaign.json>
static class WorldCalmTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static Assembly dcm, rt;
    static object nav, units, definition;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception(why); }
    static Type T(string name) => dcm.GetType("DynamicCampaignMod." + name, true);
    static FieldInfo Field(object value, string name)
    {
        for (Type t = value.GetType(); t != null; t = t.BaseType) if (t.GetField(name, All) is FieldInfo f) return f;
        return null;
    }
    static object Get(object value, string name) => Field(value, name) is FieldInfo f ? f.GetValue(value) : value.GetType().GetProperty(name, All).GetValue(value, null);
    static void Set(object value, string name, object to) => Field(value, name).SetValue(value, to);
    static object New(Type t) => Activator.CreateInstance(t, true);
    static object Call(object on, string method, params object[] args)
    {
        Type type = on as Type ?? on.GetType();
        var m = type.GetMethods(All).First(x => x.Name == method && x.GetParameters().Length == args.Length &&
            x.GetParameters().Zip(args, (p, a) => a == null ? !p.ParameterType.IsValueType || Nullable.GetUnderlyingType(p.ParameterType) != null : p.ParameterType.IsInstanceOfType(a)).All(y => y));
        try { return m.Invoke(on is Type ? null : on, args); } catch (TargetInvocationException ex) { throw ex.InnerException; }
    }
    // The whole war under one commander: most contacts, and DCM's own pace until now.
    // SEST_SAVE: a saved GCO campaign (unpacked), for the same hours from there.
    static object Theatre(out object sim)
    {
        if (Environment.GetEnvironmentVariable("SEST_SAVE") is string saved)
        {
            string json = File.ReadAllText(saved), id = (string)Get(Call(T("Core.State.CampaignSave"), "ReadHeaderOf", json), "CampaignId");
            var read = new object[] { json.Replace(id, (string)Get(definition, "id")), definition, null, null };
            object kept = T("Core.State.CampaignSave").GetMethod("Read", All).Invoke(null, read); Check(kept != null, "the save is read: " + read[3]);
            sim = T("Core.Sim.CampaignSim").GetConstructors(All).First(c => c.GetParameters().Length == 3).Invoke(new[] { kept, nav, units });
            Set(Play(kept), "Calm", R("WorldCalm").GetField("Chosen", All).GetValue(null)); return kept;
        }
        object options = New(T("Core.State.StartOptions"));
        Set(options, "PlayerSideId", "blue"); Set(options, "GroupSeed", 7); Set(options, "NewRules", true); Set(options, "Mode", Enum.Parse(T("Core.State.CampaignMode"), "TheatreCommander"));
        object state = T("Core.Sim.StateFactory").GetMethod("Create", All).Invoke(null, new[] { definition, units, options });
        sim = T("Core.Sim.CampaignSim").GetConstructors(All).First(c => c.GetParameters().Length == 3).Invoke(new[] { state, nav, units });
        Check(Call(T("Core.Sim.GameStart"), "Apply", sim, options) == null, "the war starts"); Call(sim, "Open");
        return state;
    }

    static List<object> Each(object list) => ((IEnumerable)list).Cast<object>().ToList();
    static Type R(string name) => rt.GetType("Sest.RuntimeFixes." + name, true);
    static string Json(object o) => (string)Call(R("WorldSidesRules"), "Json", o);

    static bool Sub(string unit) => new[] { "_ssn", "_ssk", "_ss_", "ssb", "ssg" }.Any(unit.Contains);
    sealed class Units : RealProxy
    {
        readonly Dictionary<string, object> made = new Dictionary<string, object>();
        internal Units() : base(T("Core.Data.IUnitCatalog")) { }
        public override IMessage Invoke(IMessage message)
        {
            var call = (IMethodCallMessage)message;
            var method = (MethodInfo)call.MethodBase;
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
                        Set(value, "DisplacementT", unit == Carrier ? 90000.0 : 8000.0);
                        if (unit == Carrier) ((IList)Get(value, "Roles")).Add("Carrier");
                        break;
                    case "Aircraft":
                        value = New(T("Core.Data.AircraftSpec"));
                        Set(value, "IniName", unit); Set(value, "DisplayName", unit); Set(value, "CruiseRangeNm", 4000.0); Set(value, "CruiseKnots", 400.0);
                        object fit = New(T("Core.Data.LoadoutSpec")); Set(fit, "Name", "Default"); ((IList)Get(value, "Loadouts")).Add(fit);
                        ((List<string>)Get(value, "Roles")).AddRange(new[] { "MPA", "ASW" });
                        break;
                    case "Weapon": value = New(T("Core.Data.WeaponSpec")); Set(value, "Key", unit); break;
                    case "DisplayName": case "AmmoName": value = unit; break;
                    case "ShipSpeedKnots": value = 20.0; break;
                    case "IsSubmarine": value = Sub(unit); break;
                    case "Equals": value = ReferenceEquals(call.InArgs[0], GetTransparentProxy()); break;
                    case "GetHashCode": value = 1; break;
                    default: value = method.ReturnType.IsValueType && method.ReturnType != typeof(void) ? Activator.CreateInstance(method.ReturnType) : null; break;
                }
                made[key] = value;
            }
            return new ReturnMessage(value, null, 0, call.LogicalCallContext, call);
        }
    }

    static object Begin(object start, out object sim)
    {
        string id = (string)Get(start, "id"), nation = ((List<string>)Get(start, "nations"))[0], kind = Get(start, "kind").ToString();
        string side = (string)Get(Each(Get(definition, "sides")).First(s => ((List<string>)Get(s, "nations")).Contains(nation)), "id");
        object options = New(T("Core.State.StartOptions")), pick;
        if (kind == "Air")
        {
            pick = New(T("Core.Sim.CareerStarts").GetNestedType("Pick", All));
            var types = Each(Call(T("Core.Sim.CareerStarts"), "AirTypes", definition, units, start, nation));
            ((List<string>)Get(pick, "Squadrons")).Add((string)Get(types[0], "Unit"));
        }
        else pick = T("Core.Sim.CareerStarts").GetMethod("DefaultPick", All).Invoke(null, new[] { definition, units, start, nation, null });
        Set(options, "PlayerSideId", side); Set(options, "GroupSeed", 7); Set(options, "NewRules", true);
        Set(options, "Mode", Enum.Parse(T("Core.State.CampaignMode"), "Career"));
        Set(options, "CareerStartId", id); Set(options, "CareerNation", nation); Set(options, "CareerPick", pick);
        object state = T("Core.Sim.StateFactory").GetMethod("Create", All).Invoke(null, new[] { definition, units, options });
        sim = T("Core.Sim.CampaignSim").GetConstructors(All).First(c => c.GetParameters().Length == 3).Invoke(new[] { state, nav, units });
        string why = (string)Call(T("Core.Sim.GameStart"), "Apply", sim, options);
        Check(why == null, id + " begins: " + why);
        return state;
    }
    static object Start(string id) => Each(Get(Get(definition, "careerStarts"), "starts")).Single(s => (string)Get(s, "id") == id);

    const string Carrier = "test_carrier", Destroyer = "test_destroyer", Merchant = "test_merchant", Boat = "test_ssn_boat", Jet = "test_jet";

    static object Meeting(object p, DateTime at, params object[] set)
    {
        object m = New(R("CalmPlay").GetNestedType("Meeting", All));
        Set(m, "His", true);
        for (int i = 0; i < set.Length; i += 2) Set(m, (string)set[i], set[i + 1]);
        return R("CalmPlay").GetMethod("Stops", All).Invoke(p, new[] { m, at });
    }

    static void Rules()
    {
        Type play = R("CalmPlay"), shape = R("BattleShape");
        object p = New(play); var at = new DateTime(2028, 5, 1, 7, 0, 0);
        Check(Meeting(p, at, "OurAircraft", 1, "EnemyAircraft", 2) == null && Meeting(p, at, "OurAircraft", 2, "EnemyShips", 4) == null && Meeting(p, at, "OurShips", 3, "EnemyAircraft", 2) == null, "single flights do not stop the clock");
        Check(Meeting(p, at, "OurShips", 1, "EnemyShips", 1) != null && Meeting(p, at, "OurShips", 3, "EnemyAircraft", 8) != null && Meeting(p, at, "OurAircraft", 8, "EnemyAircraft", 8) != null, "ships, raids and large air battles do");
        Check(Meeting(p, at, "OurShips", 1, "EnemyShips", 1, "His", false) == null && Meeting(p, at, "OurAircraft", 1, "His", false, "Taken", true) != null && Meeting(p, at, "OurShips", 4, "EnemyShips", 4, "Left", true) == null && Meeting(p, at, "Landing", true, "Left", true) != null, "the board decides, a landing always stops");
        Set(p, "Asked", at);
        Check(Meeting(p, at.AddHours(5), "OurShips", 1, "EnemyShips", 1) == null && Meeting(p, at.AddHours(5), "OurShips", 1, "EnemyShips", 1, "EnemyCapital", true) != null && Meeting(p, at.AddHours(7), "OurShips", 1, "EnemyShips", 1) != null, "six quiet hours, but not for a carrier");
        double[] pace = { 0.6, 0.9, 2, 7, 0.75, 24, 1 / 3.0, 0.25, 1.5 }, slow = (double[])Call(play, "Slower", pace);
        Check(slow[0] < pace[0] && slow[3] > 11 && slow[4] > pace[4] && slow[5] == 36 && slow[8] < pace[8], "a slower enemy, better announced");

        // The opening.
        Set(p, "Calm", true); Set(p, "Opening", at); Set(p, "Regions", new List<string> { "a", "b", "c", "d", "e", "f" });
        bool Shut(string r, double h) => (bool)Call(p, "Shut", r, at.AddHours(h));
        Check(Shut("a", 11) && !Shut("a", 13) && Shut("d", 80) && !Shut("d", 85) && !Shut("e", 85) && Shut("f", 85) && !Shut("f", 157) && Shut("", 80) && !Shut("", 85), "one sea after another");

        // A day's summary.
        Check(Call(p, "Digest", at) == null, "the first day is only noted");
        Call(p, "Settled", "off Luzon", 0, 2, 1, 1); Call(p, "Settled", "off Guam", 0, 0, 0, 3); Call(p, "Count", "note:economy", 14);
        Check(Call(p, "Digest", at.AddHours(20)) == null, "not before six in the morning");
        string said = (string)Call(p, "Digest", at.AddHours(24));
        Console.WriteLine("  > " + said);
        Check(said == "Daily summary. Your commanders settled 2 small fights, off Luzon; off Guam. We lost 2 aircraft, the enemy one ship and 4 aircraft. Reports in the log: 14 on economy.", "the summary");
        Check(Call(p, "Digest", at.AddHours(48)) == null && ((IList)Get(p, "Days")).Count == 1, "nothing to say, nothing said");

        // The board's choice, and the record.
        int[] I(params int[] ids) => ids;
        string Is(int ours, int theirs) => (string)Call(p, "Choice", I(ours), I(theirs));
        Call(p, "Choose", I(7), I(70), 1, at); Call(p, "Choose", I(8, 9), I(80, 81), -1, at);
        Check(Is(7, 70) == "yours" && Is(8, 81) == "left to the commanders" && Is(7, 80) == "decided when it comes" && Is(8, 70) == "decided when it comes", "a decision is about the two that were shown");
        bool Leaves(int[] ours, int[] theirs) => Call(p, "Leaves", ours, theirs) != null;
        Check(Leaves(I(8), I(80)) && Leaves(I(8, 9), I(80, 81)) && !Leaves(I(8), I(80, 99)) && !Leaves(I(8, 5), I(80)) && !Leaves(I(8), I()) && !Leaves(I(), I(80)), "a stranger on either side makes it another fight");
        string text = Json(Call(p, "Save"));
        object back = Call(play, "Load", Call(R("StormSidecar"), "ParseJson", text));
        Check(Json(Call(back, "Save")) == text && text.Length > 200, "all of it is saved and read again");
        Call(p, "Choose", I(7), I(70), 1, at); Call(p, "Choose", I(7), I(70), 1, at); Check(Is(7, 70) == "decided when it comes", "and round again");
        Call(p, "Forget", at.AddHours(47), true); Check(Is(8, 80) != "decided when it comes", "kept while they have not met"); Call(p, "Forget", at.AddHours(49), false); Check(((IList)Get(p, "Picks")).Count == 0, "two days, then it is forgotten");
        var before = (Dictionary<string, object>)Call(R("StormSidecar"), "ParseJson", text); before.Remove("picks"); before["taken"] = new Dictionary<string, object> { ["7"] = "2028-05-01T07:00:00" }; before["left"] = new Dictionary<string, object>();
        Check((bool)Get(Call(play, "Load", before), "Calm") && ((IList)Get(Call(play, "Load", before), "Picks")).Count == 0, "a decision of the older record, without an enemy, is dropped and the rest is kept");
        var later = (Dictionary<string, object>)Call(R("StormSidecar"), "ParseJson", text); later["format"] = "mno-calm/2"; Check(Call(play, "Load", later) == null, "a later version's record is left alone");

        // Who joins.
        Type joiner = shape.GetNestedType("Joiner", All);
        object J(int id, int count, bool must = false, bool carrier = false, int home = 0) { object j = New(joiner); Set(j, "Id", id); Set(j, "Count", count); Set(j, "Must", must); Set(j, "Carrier", carrier); Set(j, "Home", home); return j; }
        HashSet<int> Joins(params object[] all) { var list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(joiner)); foreach (var j in all) list.Add(j); return (HashSet<int>)shape.GetMethod("Joins", All).Invoke(null, new object[] { list, 15 }); }
        Check(Joins(J(1, 4, true), J(2, 6), J(3, 6), J(4, 2)).SetEquals(new[] { 1, 2, 4 }), "the nearest that fit");
        Check(Joins(J(1, 20, true), J(2, 1)).SetEquals(new[] { 1 }), "those in contact however many");
        Check(Joins(J(1, 4, true, true), J(2, 5, false, true), J(3, 2)).SetEquals(new[] { 1, 3 }), "one carrier group");
        Check(Joins(J(1, 2, true, false, 9), J(5, 4), J(9, 8, false, true)).SetEquals(new[] { 1, 5, 9 }), "a flight in contact brings its carrier");
        Check(Joins(J(1, 4, true), J(2, 2, false, false, 9), J(9, 12, false, true)).SetEquals(new[] { 1 }), "no flight without its deck");

        // Where he waits.
        object K(string n) => Enum.Parse(shape.GetNestedType("Kind", All), n);
        double[] St(string kind, bool sub, double x, double y, double course, double knots, double near) => (double[])Call(shape, "Station", K(kind), sub, x, y, course, knots, near);
        var s = St("Escort", true, 20, 0, 0, 8, 8);
        Check(Math.Abs(Math.Sqrt((s[0] - 20) * (s[0] - 20) + s[1] * s[1]) - 8) < 1e-9 && s[1] > 0, "a submarine makes eight miles towards the convoy's course");
        s = St("Surface", false, 0, 90, 0, 20, 30); Check(Math.Abs(s[1] - 70) < 1e-9, "ships close for an hour");
        s = St("Surface", false, 0, 50, 0, 20, 30); Check(Math.Abs(s[1] - 45) < 1e-9, "but no nearer than 45 nm");
        s = St("Surface", false, 0, 90, 0, 20, 80); Check(Math.Abs(s[1] - 80) < 1e-9, "or than DCM allows");
        s = St("BaseRaid", false, 3, 4, 0, 20, 0); Check(s[0] == 3 && s[1] == 4, "a raid comes from where it is");
    }

    // ---- On DCM's own campaign ---------------------------------------------------------

    static object Point(double a, double o) => Activator.CreateInstance(T("Core.Geo.GeoPoint"), a, o);
    static object Surface(object state) => Each(Get(state, "TaskForces")).First(f => (bool)Call(T("Core.Sim.Career"), "Commands", state, f) && (bool)Get(f, "AtSea") && !Each(Get(f, "Ships")).Any(h => Sub((string)Get(h, "UnitIni"))));
    static object Play(object state) => Get(Call(R("WorldScore"), "ScoreOf", state), "Calm");
    static DateTime Now(object state) => (DateTime)Get(state, "Now");
    static void Runs() => Check(new[] { "WorldCalm", "WorldBattleSize", "WorldScore", "WorldTutorial", "WorldNuclear", "WorldSpace", "WorldZones", "WorldSkip", "WorldWeek" }.All(t => !(bool)R(t).GetField("stopped", All).GetValue(null)), "nothing stopped itself");
    static string Player(object state) => (string)Get(state, "PlayerSideId");
    static string Enemy(object state) => Player(state) == "blue" ? "red" : "blue";

    static object Put(object state, string side, string name, string unit, int count, double a, double o)
    {
        object f = New(T("Core.State.TaskForce"));
        Set(f, "Id", Call(state, "NextId")); Set(f, "SideId", side); Set(f, "Name", name); Set(f, "Nation", side == "blue" ? "US" : "China"); Set(f, "Position", Point(a, o)); Set(f, "SpeedKnots", 1.0);
        for (int i = 0; i < count; i++)
        {
            object h = New(T("Core.State.Hull"));
            Set(h, "Id", Call(state, "NextShipId")); Set(h, "UnitIni", unit); Set(h, "Name", name + " " + i); Set(h, "Fuel", 1.0); ((Dictionary<string, int>)Get(h, "Ammo"))["gun"] = 100;
            ((IList)Get(f, "Ships")).Add(h);
        }
        ((IList)Get(state, "TaskForces")).Add(f);
        return f;
    }

    static object Fly(object state, string side, string name, int count, double a, double o)
    {
        object q = Each(Get(state, "Squadrons")).First(x => (string)Get(x, "SideId") == side), f = New(T("Core.State.Flight"));
        Set(f, "Id", Call(state, "NextId")); Set(f, "SideId", side); Set(f, "Name", name); Set(f, "Nation", side == "blue" ? "US" : "China"); Set(f, "Position", Point(a, o)); Set(f, "SpeedKnots", 300.0);
        Set(f, "SquadronId", Get(q, "Id")); Set(f, "UnitIni", Jet); Set(f, "LoadoutName", "Default"); Set(f, "FuelNm", 3000.0); Set(f, "MaxFuelNm", 4000.0); Set(f, "AircraftAtTakeOff", count);
        ((Dictionary<string, int>)Get(f, "Weapons"))["gun"] = 10;
        for (int i = 0; i < count; i++) { object x = New(T("Core.State.Airframe")); ((IList)Get(f, "Airframes")).Add(x); }
        ((IList)Get(state, "Flights")).Add(f);
        return f;
    }

    // An empty sea: everyone else is far from what the test puts there.
    static void Clear(object state)
    {
        object tree = Get(state, "Command");
        var own = tree == null || Get(tree, "PlayerNode") == null ? new List<object>() : Each(Get(state, "TaskForces")).Where(f => (bool)Call(T("Core.Sim.Career"), "Commands", state, f)).ToList();
        foreach (string list in new[] { "TaskForces", "Flights" }) { var l = (IList)Get(state, list); for (int i = l.Count - 1; i >= 0; i--) if (!own.Contains(l[i])) l.RemoveAt(i); }
        ((IDictionary)Get(state, "AiSides")).Clear();
        Set(state, "PendingEngagement", null); Set(state, "PendingMerge", null);
    }

    static object Engage(object sim, object state, object ours, object theirs)
    {
        double nm = (double)Call(T("Core.Geo.GeoPoint"), "DistanceNm", Get(ours, "Position"), Get(theirs, "Position"));
        var open = T("Core.Sim.Battles").GetMethod("Open", All);
        return open.Invoke(Get(sim, "Battles"), new[] { ours, theirs, nm, Call(typeof(Enumerable).GetMethod("ToList").MakeGenericMethod(T("Core.State.Mover")), Get(state, "Movers")), false, 0.0 });
    }
    static object Call(MethodInfo m, object arg) => m.Invoke(null, new[] { arg });
    static bool Leave(object sim, object engagement) { bool left = (bool)Call(T("Core.Sim.CommandBattles"), "LeaveToCommanders", sim, engagement); Runs(); return left; }

    static PageView view;
    static List<string> lines => view.Lines;
    static Dictionary<string, Action<int>> arrows => view.Steps;
    static Dictionary<string, string> shown => view.Values;
    static void Press(string line, string button) { string key = line + ": " + button; Check(view.Buttons.ContainsKey(key), "no button \"" + key + "\" among " + string.Join(", ", view.Buttons.Keys)); view.Buttons[key](); }
    static string Fight => view.Values.Keys.FirstOrDefault(k => view.Buttons.ContainsKey(k + ": I take it") || view.Buttons.ContainsKey(k + ": Ask me then"));
    static void Draw(object sim, object state, string zone = null)
    {
        view = view ?? new PageView(rt); view.Clear();
        PageView.Call(R("PageOrders"), "Show", zone);
        if (zone != null) { view.Orders(new[] { R("SituationPage").GetMethods(All).Single(m => m.Name == "Zone" && m.GetParameters().Length == 2).Invoke(null, new[] { sim, state }) }); Runs(); return; }
        view.Add(v => Check((bool)PageView.Call(R("SituationPage"), "Page", sim, state, v, null), "the page is there"));
        view.Add(v => { PageView.Call(R("SpacePage"), "Short", v, state, Player(state)); PageView.Call(R("SituationPage"), "Settled", v, state); PageView.Call(R("SituationPage"), "Rules", v, state); PageView.Call(R("SituationPage"), "Habits", v, state); });
        Runs();
    }

    static void Starts()
    {
        var start = T("Core.Data.CampaignDefinition");
        void Choose(bool on) => R("WorldCalm").GetField("Chosen", All).SetValue(null, on);
        string Level(object state) => Get(Get(Get(state, "Command"), "PlayerNode"), "Level").ToString();
        int Rank(object state) => (int)Call(T("Core.Sim.PlayerCommander"), "RankIndex", state);

        object now = Begin(Start("gco_us_luzon_strait"), out object sim); Runs();
        Check(!(bool)Get(Play(now), "Calm") && Level(now) == "TaskForce" && Rank(now) == 0, "as now: one task force and DCM's pace");
        Choose(true);
        object calm = Begin(Start("gco_us_luzon_strait"), out sim); Runs();
        object p = Play(calm);
        int groups = Each(Get(calm, "TaskForces")).Count(f => (bool)Call(T("Core.Sim.Career"), "Commands", calm, f));
        Console.WriteLine("  calm start off Luzon: " + Level(calm) + ", rank " + Rank(calm) + ", " + groups + " groups; the war reaches " + string.Join(", ", ((List<string>)Get(p, "Regions")).Take(5)));
        Check((bool)Get(p, "Calm") && (bool)Get(p, "Compact") && Level(calm) == "TaskGroup" && Rank(calm) == 1 && groups >= 2 && groups <= 3, "calm: a task group, one rank up");
        Check(!(bool)R("WorldCalm").GetField("Chosen", All).GetValue(null), "and the choice is used up");
        Check(((List<string>)Get(p, "Regions")).Count > 5, "the seas in their order");
        Check(Each(Get(calm, "AdmiraltyOrders")).Any(o => Get(o, "Status").ToString() == "Active"), "with its first order");
        Choose(true);
        object boat = Begin(Start("gco_us_kola"), out _); Runs(); Check((bool)Get(Play(boat), "Calm") && Level(boat) == "TaskForce", "a submarine keeps its own start");
        Choose(true);
        object port = Begin(Start("gco_us_navbase_souda"), out _); Runs(); Check((bool)Get(Play(port), "Calm") && Level(port) != "TaskGroup", "and so does a naval base");
        int formed = 0, all = 0;
        foreach (object s in Each(Get(Get(definition, "careerStarts"), "starts")).Where(s => Get(s, "kind").ToString() == "Tf" && !((string)Get(s, "id")).Contains("navbase")).Where((s, i) => i % 6 == 0))
        {
            Choose(true); object made = Begin(s, out _); Runs(); all++; if (Level(made) == "TaskGroup") formed++; else Console.WriteLine("  " + Get(s, "id") + " keeps one task force");
        }
        Console.WriteLine("  " + formed + " of " + all + " task force starts tried get a task group");
        Check(formed * 2 > all, "most starts have groups to give");

        // The enemy's pace, the news and HQ.
        object Pace(object state) => T("Core.AI.Rhythm").GetMethods(All).Single(m => m.Name == "Of" && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType == T("Core.State.CampaignState")).Invoke(null, new[] { state });
        double Days(object state) => (double)Get(Pace(state), "PeakEveryDays");
        double was = Days(now), slow = Days(calm);
        Check(Math.Abs(slow - was * 1.6) < 1e-9 && Days(now) == was && Days(calm) == slow && Days(now) == was, "large attacks every " + slow + " days and not " + was + ", and only in the calm campaign");
        object ai = New(T("Core.AI.SideAiState"));
        bool Quiet(object state, string region) => (bool)Call(T("Core.AI.Rhythm"), "Quiet", state, ai, region);
        string far = ((List<string>)Get(p, "Regions")).Last();
        Check(Quiet(calm, far) && !Quiet(now, far), "a far sea is quiet at first");
        object events = Get(sim, "Events");
        bool Memo(object state, object of) { object book = Get(definition, "eventBook"); return book == null || (bool)Call(of, "Paced", book); }
        Memo(calm, events); object rate = Get(definition, "eventBook") == null ? null : Get(Get(definition, "eventBook"), "pacing");
        if (rate != null) Check((int)Get(rate, "perDay") == 1, "one memo a day");
        bool Holds(object state, object of) => (bool)Get(Get(of, "Admiralty"), "HoldsOffers");
        Check(Holds(calm, sim), "no new order while one is under way");
        foreach (object o in Each(Get(calm, "AdmiraltyOrders"))) Set(o, "Status", Enum.Parse(T("Core.State.OrderStatus"), "Completed"));
        Check(!Holds(calm, sim), "then HQ may ask again"); Runs();
    }

    static void Contacts()
    {
        R("WorldCalm").GetField("Chosen", All).SetValue(null, true);
        object state = Begin(Start("gco_us_luzon_strait"), out object sim), p = Play(state); Runs();
        Clear(state);
        object lead = Surface(state); double a = (double)Get(Get(lead, "Position"), "Lat"), o = (double)Get(Get(lead, "Position"), "Lon");
        IList messages() => (IList)Get(state, "Messages");

        // One enemy flight near his ships.
        object jets = Fly(state, "red", "two jets", 2, a + 0.5, o);
        int said = messages().Count;
        Check(Leave(sim, Engage(sim, state, lead, jets)), "two aircraft near his ships are settled");
        Check((int)((IDictionary)Get(p, "Tally"))["fights"] == 1 && Each(messages()).Skip(said).All(m => Get(m, "Level").ToString() == "Routine"), "and only the log has it");
        Set(p, "Calm", false);
        ((IList)Get(state, "Flights")).Clear(); jets = Fly(state, "red", "two jets", 2, a + 0.5, o);
        Check(!Leave(sim, Engage(sim, state, lead, jets)), "as now: the same contact stops the clock");
        Set(p, "Calm", true); ((IList)Get(state, "Flights")).Clear();

        // Ships.
        object ships = Put(state, "red", "Red group", Destroyer, 3, a + 0.8, o);
        Check(!Leave(sim, Engage(sim, state, lead, ships)) && (DateTime)Get(p, "Asked") == Now(state), "ships against ships stop it");
        object quick = Engage(sim, state, lead, ships);
        bool second = Leave(sim, quick);
        Console.WriteLine("  the same again within six hours: " + (second ? "settled" : "stops, it could cost a ship"));

        // Taken and left on the board.
        Each(Get(state, "TaskForces")).Where(f => (string)Get(f, "SideId") == "red").ToList().ForEach(f => ((IList)Get(state, "TaskForces")).Remove(f));
        ships = Put(state, "red", "Red group", Destroyer, 3, a + 0.8, o);
        int[] Id(object of) => new[] { (int)Get(of, "Id") };
        void Choose(object ours, object theirs, int step) => Call(p, "Choose", Id(ours), Id(theirs), step, Now(state));
        Choose(lead, ships, 1); Check(!Leave(sim, Engage(sim, state, lead, ships)), "a fight he took is his, in the quiet hours too");
        Choose(lead, ships, 1); Check(Leave(sim, Engage(sim, state, lead, ships)), "a fight he left is settled, whatever it costs");

        // Another command's.
        object other = Put(state, "blue", "Other group", Destroyer, 2, a + 10, o + 30), foe = Put(state, "red", "Foe", Destroyer, 2, a + 10.7, o + 30);
        Call(Get(state, "Command"), "Sync", state);
        bool His(object e) => (bool)Call(T("Core.Sim.CommandBattles"), "PlayersBattle", state, e);
        object theirs = Engage(sim, state, other, foe); Check(!His(theirs), "another command's battle");
        Choose(other, foe, 1); Check(His(theirs) && !Leave(sim, theirs), "taken on the board it is the player's");
        Choose(other, foe, -1); Check(!His(theirs) && Leave(sim, theirs), "and without that its own commander's");

        // The board.
        Clear(state);
        object seen = Put(state, "red", "Seen", Destroyer, 4, a + 2.5, o); Put(state, "red", "Unseen", Destroyer, 4, a + 2.2, o + 1);
        object contact = New(T("Core.State.Contact")); Set(contact, "MoverId", Get(seen, "Id")); Set(contact, "SideId", "red"); Set(contact, "Count", 4); Set(contact, "Position", Get(seen, "Position")); Set(contact, "LastSeen", Now(state).AddHours(-2)); Set(contact, "Name", "Seen");
        ((IDictionary)Get(Call(state, "IntelOf", "blue"), "Contacts")).Clear(); ((IDictionary)Get(Call(state, "IntelOf", "blue"), "Contacts"))[Get(seen, "Id")] = contact;
        Draw(sim, state);
        foreach (string l in lines.Concat(shown.Select(x => x.Key + " < " + x.Value + " >"))) Console.WriteLine("  | " + l);
        Check(lines.Any(l => System.Text.RegularExpressions.Regex.IsMatch(l, "^Against 4 ships, 1[0-9][0-9] nm away, last seen 2 hours ago")) && !lines.Any(l => l.Contains("8 ships")), "the board shows what is known, and no more");
        string signed = (string)Call(R("SituationPage"), "Signature", state);
        string fight = Fight; Check(fight.Any(char.IsLower) && fight.Any(char.IsUpper), "the fight's names as they are written: " + fight);
        Press(fight, "I take it"); Draw(sim, state); Check(shown[fight] == "yours" && (string)Call(R("SituationPage"), "Signature", state) != signed, "taken with one press");
        // With the satellites: a look at him from here, out of the same looks as on the Space page.
        object space = Call(R("WorldSpace"), "War", state);
        Check(lines.Any(l => l.StartsWith("Our satellites over the sea | good")) && lines.Any(l => l.StartsWith("The enemy's | good")) && lines.Any(l => l == "WHO CAN SEE WHOM | he knows where our ships are"), "who can see whom");
        string before = (string)Call(R("SituationPage"), "Signature", state);
        Press(fight, "Satellite look"); Draw(sim, state);
        object ask = Each(Get(space, "Asks")).Single();
        Check((string)Get(ask, "Place") == "c:" + Get(seen, "Id") && Math.Abs((double)Get(ask, "Lat") - (a + 2.5)) < 1e-6 && lines.Any(l => l.Contains(" Satellite pictures of them on ")) && !view.Buttons.ContainsKey(fight + ": Satellite look") && (string)Call(R("SituationPage"), "Signature", state) != before, "a look at the place he was last seen");
        object watch = R("WorldSpace").GetField("day", All).GetValue(null);
        void Found() { Set(space, "ToldAt", Now(state).AddHours(-7)); Set(space, "WarnedAt", Now(state).AddHours(-13)); Set(space, "New", 3); Set(space, "Under", 2); Set(space, "Newest", "06:00"); R("WorldSpace").GetMethod("Digest", All).Invoke(null, new object[] { state, Now(state) }); }
        if (watch == null) { watch = New(R("WorldSpace").GetField("day", All).FieldType); R("WorldSpace").GetField("day", All).SetValue(null, watch); }
        int Told() => Each(messages()).Count(m => ((string)Get(m, "Text")).Contains("atellites"));
        int had = Told(); Found();
        Check(Told() == had && ((string)Call(p, "Summary")).Contains("Satellites located 3 groups that we had lost or not seen before. Enemy satellites looked at our forces at sea 2 times."), "what satellites find is in the daily summary");
        Set(p, "Calm", false); Found(); Check(Told() == had + 2, "as now: their own messages"); Set(p, "Calm", true); Runs();
        arrows["Pace"](1); Draw(sim, state); Check(shown["Pace"] == "As now" && !(bool)Get(p, "Calm"), "the pace can be changed"); arrows["Pace"](1);
        ((IDictionary)Get(Call(state, "IntelOf", "blue"), "Contacts")).Clear(); Draw(sim, state); Check(Fight == null, "an empty board");

        // Saved with the campaign's score.
        object score = Call(R("WorldScore"), "ScoreOf", state), back = Call(score.GetType(), "Load", Call(R("StormSidecar"), "ParseJson", Json(Call(score, "Save"))));
        Check(Json(Call(Get(back, "Calm"), "Save")) == Json(Call(p, "Save")), "it travels with the score");
        var old = (Dictionary<string, object>)Call(R("StormSidecar"), "ParseJson", Json(Call(score, "Save"))); old.Remove("calm");
        Check(!(bool)Get(Get(Call(score.GetType(), "Load", old), "Calm"), "Calm"), "a save from before plays as it did");
    }

    // The review of 1.2.25 (1 Jan 2027): what a decision on the board may not do.
    static void Decisions()
    {
        R("WorldCalm").GetField("Chosen", All).SetValue(null, true);
        object state = Begin(Start("gco_us_luzon_strait"), out object sim), p = Play(state); Runs(); Clear(state);
        object lead = Surface(state); double a = (double)Get(Get(lead, "Position"), "Lat"), o = (double)Get(Get(lead, "Position"), "Lon");
        object b = Put(state, "red", "B", Destroyer, 3, a + 0.8, o), c = Put(state, "red", "C", Destroyer, 3, a - 0.8, o + 3);
        void Known(params object[] groups)
        {
            var contacts = (IDictionary)Get(Call(state, "IntelOf", "blue"), "Contacts"); contacts.Clear();
            foreach (object g in groups) { object x = New(T("Core.State.Contact")); Set(x, "MoverId", Get(g, "Id")); Set(x, "SideId", "red"); Set(x, "Count", 3); Set(x, "Position", Get(g, "Position")); Set(x, "LastSeen", Now(state)); Set(x, "Name", Get(g, "Name")); contacts[Get(g, "Id")] = x; }
        }
        void Reload()
        {
            object score = Call(R("WorldScore"), "ScoreOf", state);
            Set(score, "Calm", Get(Call(score.GetType(), "Load", Call(R("StormSidecar"), "ParseJson", Json(Call(score, "Save")))), "Calm")); p = Play(state);
        }
        foreach (bool calm in new[] { true, false })
        {
            string pace = calm ? "calm" : "as now";
            Set(p, "Calm", calm); Set(p, "Asked", default(DateTime)); Known(b); Draw(sim, state); string f = Fight; Press(f, "Leave it"); Draw(sim, state); Check(shown[f] == "left to the commanders", "left: " + shown[f]);
            Reload();
            Check(!Leave(sim, Engage(sim, state, lead, c)), pace + ": leaving the fight with B decides nothing about C");
            var said = Each(Get(state, "Messages")).Count; var had = new HashSet<object>(Each(Get(state, "Reports")));
            Check(Leave(sim, Engage(sim, state, lead, b)), pace + ": the one he left is settled");
            var news = Each(Get(state, "Messages")).Skip(said).ToList(); var papers = Each(Get(state, "Reports")).Where(r => !had.Contains(r)).ToList();
            Console.WriteLine("  " + pace + ": " + papers.Count + " reports, seen " + string.Join(",", papers.Select(r => Get(r, "Seen"))) + "; " + string.Join(" / ", news.Select(m => Get(m, "Level") + " " + Get(m, "Text"))));
            if (!calm) Check(papers.Count > 0 && papers.All(r => !(bool)Get(r, "Seen")) && Get(p, "Tally") is IDictionary t && !t.Contains("fights"), "at DCM's pace its report and messages come as DCM has them");
            foreach (object g in Each(Get(state, "TaskForces")).Where(f => (string)Get(f, "SideId") == "red").ToList()) ((IList)Get(state, "TaskForces")).Remove(g);
            b = Put(state, "red", "B", Destroyer, 3, a + 0.8, o); c = Put(state, "red", "C", Destroyer, 3, a - 0.8, o + 3);
            ((IDictionary)Get(p, "Tally")).Clear();
        }
        // Taken, in the quiet hours after another contact.
        object other = Put(state, "blue", "Other group", Destroyer, 2, a + 10, o + 30), near = Put(state, "red", "Near", Destroyer, 2, a + 10.7, o + 30), third = Put(state, "red", "Third", Destroyer, 2, a + 9.3, o + 33);
        Call(Get(state, "Command"), "Sync", state);
        bool His(object e) => (bool)Call(T("Core.Sim.CommandBattles"), "PlayersBattle", state, e);
        Set(p, "Calm", true); Known(near); Draw(sim, state); Press(Fight, "I take it"); Reload();
        object there = Get(near, "Position"); Set(near, "Position", Point(a + 30, o + 30));
        Check(!His(Engage(sim, state, other, third)), "no other fight of that group is his"); Set(near, "Position", there);
        Check(His(Engage(sim, state, other, near)), "the fight he took is");
        Check(!Leave(sim, Engage(sim, state, other, near)) && His(Engage(sim, state, other, near)), "and it stops the clock");
        Call(sim, "Advance", Now(state).AddMinutes(1)); Set(state, "PendingEngagement", null); Call(sim, "Advance", Now(state).AddMinutes(1)); Runs();
        Check(!His(Engage(sim, state, other, near)), "decided once, not for the two days after");
        // Leaving the calm pace with a day half told.
        Set(p, "Calm", true); ((IDictionary)Get(p, "Tally")).Clear(); Call(p, "Count", "fights", 2); ((List<string>)Get(p, "Days")).Clear();
        Known(); Draw(sim, state); arrows["Pace"](1);
        Check(((IDictionary)Get(p, "Tally")).Count == 0 && ((List<string>)Get(p, "Days")).Single().Contains("settled 2 small fights"), "what was counted is told when he leaves the calm pace");
    }

    static void Shapes()
    {
        R("WorldCalm").GetField("Chosen", All).SetValue(null, true);
        object state = Begin(Start("gco_us_luzon_strait"), out object sim), p = Play(state), battles = Get(sim, "Battles"); Runs();
        Clear(state);
        object lead = Surface(state); double a = (double)Get(Get(lead, "Position"), "Lat"), o = (double)Get(Get(lead, "Position"), "Lon");
        object ships = Put(state, "red", "Red group", Destroyer, 3, a + 1.2, o);
        for (int i = 0; i < 6; i++) { Put(state, "red", "Far " + i, Destroyer, 4, a + 1.7 + i * 0.05, o + i * 0.1); Put(state, "blue", "Near " + i, Destroyer, 4, a - 0.5 - i * 0.05, o + i * 0.1); }
        Call(Get(state, "Command"), "Sync", state);
        object e = Engage(sim, state, lead, ships);
        int Count(object of, string side) => Each(Call(battles, "InReach", of, side)).Sum(m => ((IList)Get(m, "Ships"))?.Count ?? 0);
        List<object> chain = Each(Get(e, "Contacts")).ToList();
        int mustBlue = chain.Where(m => (string)Get(m, "SideId") == "blue").Sum(m => ((IList)Get(m, "Ships")).Count), mustRed = chain.Where(m => (string)Get(m, "SideId") == "red").Sum(m => ((IList)Get(m, "Ships")).Count);
        int blue = Count(e, "blue"), red = Count(e, "red"); Set(p, "Compact", false); int blueAll = Count(e, "blue"), redAll = Count(e, "red"); Set(p, "Compact", true); Runs();
        Console.WriteLine("  ships that join: " + blue + " against " + red + " (in contact " + mustBlue + " and " + mustRed + "), as now " + blueAll + " against " + redAll);
        Check(blue <= Math.Max(15, mustBlue) && red <= Math.Max(15, mustRed) && blueAll >= blue && redAll >= red && blueAll + redAll > blue + red, "a limit on who joins");
        var still = new[] { "blue", "red" }.SelectMany(x => Each(Call(battles, "InReach", e, x))).ToList(); Set(p, "Compact", false);
        Check(chain.Where(m => Each(Call(battles, "InReach", e, Get(m, "SideId"))).Contains(m)).All(still.Contains), "and nobody in contact is left out who would be there as now"); Set(p, "Compact", true);

        object Planned(object of)
        {
            object deployment = T("Core.Sim.ContactDefaults").GetMethod("Preset", All).Invoke(null, new[] { sim, of, null });
            object plan = T("Core.Sim.ContactDefaults").GetMethod("Plan", All).Invoke(null, new[] { sim, of, deployment, false }); Runs(); return plan;
        }
        string Aim(object plan) => Each(Get(plan, "Objectives")).Select(x => (string)Get(x, "Text")).FirstOrDefault();
        object Lead(object plan, object group) => Each(Get(plan, "Units")).First(u => Get(u, "TaskForce") == group && (int)Get(u, "ShipIndex") == 0);
        double Nm(object x, object y) => (double)Call(T("Core.Geo.GeoPoint"), "DistanceNm", x, y);

        // Alone with him: a surface action, a barrier, an escort.
        void Alone() { Clear(state); foreach (object f in Each(Get(state, "TaskForces")).Where(f => f != lead)) ((IList)Get(state, "TaskForces")).Remove(f); }
        Alone(); ships = Put(state, "red", "Red group", Destroyer, 3, a + 1.4, o); e = Engage(sim, state, lead, ships);
        object made = Planned(e);
        double moved = Nm(Get(Lead(made, ships), "Position"), Get(ships, "Position")), range = Nm(Get(Lead(made, ships), "Position"), Get(Lead(made, lead), "Position"));
        Console.WriteLine("  surface action: \"" + Aim(made) + "\", he starts " + moved.ToString("0.0") + " nm from his place on the map, " + range.ToString("0") + " nm from us");
        Check(Aim(made).StartsWith("Win the surface action") && moved > 5 && moved <= 22 && range >= 44, "a surface action");
        object goal = Each(Get(made, "Objectives"))[0];
        Check(((List<string>)Get(goal, "UnitTags")).Count == 3 && ((List<string>)Get(goal, "UnitTags")).All(t => Each(Get(made, "Units")).Any(u => (string)Get(u, "Tag") == t && (string)Get(u, "SideId") == "red")), "his three ships are the aim");
        var sections = (List<ValueTuple<string, List<string>>>)Get(Get(made, "Briefing"), "Sections");
        Check(sections.Count(s => s.Item1 == "MISSION") == 1 && sections.First(s => s.Item1 == "MISSION").Item2.Any(l => l.StartsWith("Win the surface action")), "and the order says so: " + string.Join("/", sections.Select(s => s.Item1)));
        Set(p, "Compact", false); object plain = Planned(e); Check(Aim(plain) == null && Nm(Get(Lead(plain, ships), "Position"), Get(ships, "Position")) < moved, "as now: no aim, and he stays where he is"); Set(p, "Compact", true);

        Alone(); object sub = Put(state, "red", "Boat", Boat, 1, a + 0.3, o); e = Engage(sim, state, lead, sub); made = Planned(e);
        Console.WriteLine("  barrier: \"" + Aim(made) + "\", " + Nm(Get(Lead(made, sub), "Position"), Get(sub, "Position")).ToString("0.0") + " nm moved");
        Check(Aim(made).StartsWith("Break the barrier") && Nm(Get(Lead(made, sub), "Position"), Get(sub, "Position")) <= 20, "a barrier");

        Alone(); object convoy = Put(state, "blue", "Convoy 1", Merchant, 4, a + 0.05, o + 0.05); object cargo = New(T("Core.State.Convoy")); Set(convoy, "Convoy", cargo);
        Call(Get(state, "Command"), "Sync", state);
        sub = Put(state, "red", "Boat", Boat, 1, a + 0.3, o); e = Engage(sim, state, convoy, sub); made = Planned(e); goal = Each(Get(made, "Objectives"))[0];
        Console.WriteLine("  escort: \"" + Aim(made) + "\"");
        Check(Aim(made).StartsWith("Bring the convoy through") && ((List<string>)Get(goal, "FailTags")).Count == 4, "an escort, lost with the last merchant");
        Check(!Aim(made).Contains("destroy") || !(bool)Get(definition, "fogOfWar"), "and it does not name what nobody has seen");

        // Settled by DCM's quick count with the shape in it.
        Check(Call(T("Core.Sim.ContactDefaults"), "Fight", sim, made, 1, false) != null, "the quick count takes the plan");
    }

    // Two days of the same war, each way: how often the clock stops.
    static readonly int Hours = int.TryParse(Environment.GetEnvironmentVariable("SEST_HOURS"), out int hours) ? hours : 6; // longer for a real comparison
    static void WarCalm() => War(true);
    static void WarNow() => War(false);
    static void War()
    {
        War(false); War(true);
        Check(stops[true] <= stops[false] && notes[true] < notes[false], "fewer of both");
    }

    static readonly Dictionary<bool, int> stops = new Dictionary<bool, int>(), notes = new Dictionary<bool, int>();
    static void War(bool calm)
    {
        {
            R("WorldCalm").GetField("Chosen", All).SetValue(null, calm);
            object state = Theatre(out object sim);
            int n = 0, told = 0; var clock = System.Diagnostics.Stopwatch.StartNew(); var counted = new HashSet<object>();
            for (var end = Now(state).AddHours(Hours); Now(state) < end;)
            {
                object pending = Get(state, "PendingEngagement");
                if (pending != null) { n++; Call(Get(sim, "Battles"), "Part", pending); Set(state, "PendingEngagement", null); }
                Set(state, "PendingMerge", null);
                var was = Now(state); Call(sim, "Advance", was.AddMinutes(10)); Runs();
                foreach (object m in Each(Get(state, "Messages")).Where(m => (string)Get(m, "SideId") == "blue" && Get(m, "Level").ToString() != "Routine" && counted.Add(m))) told++;
                if (Now(state) <= was) throw new Exception("the clock stands still at " + was);
            }
            stops[calm] = n; notes[calm] = told;
            Console.WriteLine("  " + (calm ? "calm" : "as now") + ": " + n + " contacts stop the clock and " + told + " messages in " + Hours + " hours (" + clock.Elapsed.TotalSeconds.ToString("0") + " s)");
            if (calm) foreach (string d in (List<string>)Get(Play(state), "Days")) Console.WriteLine("  > " + d);
        }
    }

    // ---- Action zones (ZoneRules.cs, WorldZones.cs) ----------------------------------

    static object Zones(object state) => Get(Call(R("WorldScore"), "ScoreOf", state), "Zones");
    static T1 Rule<T1>(string name, params object[] args) => (T1)R("ActionZones").GetMethod(name, All).Invoke(null, args);

    static void ZoneRules()
    {
        Type type = R("ActionZones"); var at = new DateTime(2028, 5, 1);
        object all = New(type);
        Check((int)Get(all, "Count") == 0 && !(bool)Call(all, "Wants", at), "none until they are asked for");
        int Power(object of, string region, int stage, double roll, double more) => (int)Call(of, "PowerAt", region, stage, roll, more);
        string Foe(object of, string place, int stage, double roll) => (string)Call(of, "FoeAt", place, stage, roll);
        var rolls = Enumerable.Range(0, 1000).Select(i => Rule<double>("Roll", "a seed", i, "power")).ToList();
        Check(rolls.All(r => r >= 0 && r < 1) && Math.Abs(rolls.Average() - 0.5) < 0.04 && rolls.Distinct().Count() > 990, "the dice are even: " + rolls.Average());
        Check(Rule<double>("Roll", "a seed", 3, "power") == rolls[3] && Rule<double>("Roll", "b seed", 3, "power") != rolls[3], "the same zone again after loading, another in another campaign");
        var powers = rolls.GroupBy(r => Power(all, "x", 0, r, 0.99)).ToDictionary(g => g.Key, g => g.Count());
        Check(powers.Count == 4 && powers[1] > powers[3] && powers[3] > 50, "every strength comes up: " + string.Join(", ", powers.OrderBy(x => x.Key).Select(x => x.Value)));
        Set(all, "Strength", 1); Check(rolls.All(r => Power(all, "x", 0, r, 0.99) == 0), "light when he asks for light"); Set(all, "Strength", 0);
        ((Dictionary<string, int>)Get(all, "Pressure"))["x"] = 2;
        Check(Power(all, "x", 0, 0.01, 0.5) == 1 && Power(all, "y", 0, 0.01, 0.5) == 0 && Power(all, "x", 0, 0.999, 0) == 3, "stronger where he was let have his way, and no more than the most");
        Set(all, "Growth", 1); Check(Power(all, "x", 0, 0.01, 0) == 0, "unless the player wants no escalation"); Set(all, "Growth", 0);
        foreach (string place in new[] { "lane", "sea", "base", "port" })
            foreach (double r in rolls.Take(200))
            {
                Check(Foe(all, place, 0, r) != "capital", "no carrier at the first stage");
                Set(all, "Sender", 1); Check(Foe(all, place, 3, r) != "capital", "no carriers"); Set(all, "Sender", 2); Check(Foe(all, place, 3, r) != "submarine", "ships only");
                Set(all, "Sender", 3); Check(Foe(all, place, 3, r) == "submarine", "submarines only"); Set(all, "Sender", 0);
            }
        Check(rolls.Any(r => Foe(all, "sea", 2, r) == "capital"), "carrier groups later");
        int Stage(DateTime now, bool space, bool nuclear) => (int)Call(all, "StageAt", now, space, nuclear);
        Set(all, "First", at); ((Dictionary<string, int>)Get(all, "Pressure")).Clear();
        Check(Stage(at, false, false) == 0 && Stage(at.AddDays(6), false, false) == 1 && Stage(at, true, true) == 2 && Stage(at.AddDays(60), true, true) == 3, "the war rises by days, satellites and the nuclear release");
        Set(all, "Growth", 2); Check(Stage(at, false, false) == 3, "or everything from the start"); Set(all, "Growth", 0);
        Check(Rule<int>("ReportOf", 1, 0.3) == 1 && Rule<int>("ReportOf", 1, 0.7) == 2 && Rule<int>("ReportOf", 1, 0.9) == 0 && Rule<int>("ReportOf", 3, 0.7) == 3, "a first report may be a step off");
        Check(Rule<int>("Turn", 0, -1, 4) == 3, "rows turn round");

        // Drawn, ended, and kept with the save.
        Call(all, "Begin"); Type spot = type.GetNestedType("Spot", All);
        var spots = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(spot));
        for (int i = 0; i < 6; i++) { object s = New(spot); Set(s, "Place", i % 2 == 0 ? "sea" : "base"); Set(s, "Ref", i % 2 == 0 ? null : "b" + i); Set(s, "Name", "spot " + i); Set(s, "Region", "r" + i); Set(s, "Lat", 10.0 + 5 * i); Set(s, "Lon", 120.0); Set(s, "Nm", 200.0); spots.Add(s); }
        for (int i = 0; i < 3; i++) { Check((bool)Call(all, "Wants", at), "three at once at first"); Call(all, "Add", Call(all, "Draw", type.GetMethod("Choose", All).Invoke(all, new object[] { spots, "seed", 0 }), "seed", 0, at, 0), at); }
        var made = Each(Get(all, "Zones"));
        Check(!(bool)Call(all, "Wants", at.AddDays(9)) && made.Select(z => Get(z, "Where")).Distinct().Count() == 3 && made.Select(z => Get(z, "Name")).Distinct().Count() == 3, "three places, three names, no fourth");
        foreach (object z in made) { string text = Rule<string>("Title", z) + ". " + Rule<string>("Briefing", z); Console.WriteLine("  " + text); Check(!text.Contains("  ") && text.Length < 420, "words: " + text); }
        string kept = Json(Call(all, "Save"));
        object back = type.GetMethod("Load", All).Invoke(null, new[] { rt.GetType("Sest.RuntimeFixes.StormSidecar").GetMethod("ParseJson", All).Invoke(null, new object[] { kept }) });
        Check(Json(Call(back, "Save")) == kept, "kept with the save");
        object Ends(string how) => Enum.Parse(type.GetNestedType("Outcome", All), how);
        Call(all, "End", made[0], Ends("Passed"), at); Call(all, "End", made[1], Ends("Lost"), at);
        Check(((Dictionary<string, int>)Get(all, "Pressure")).Count == 2 && (int)Get(all, "Passed") == 1 && (int)Get(all, "Lost") == 1, "what he was let have is remembered by its waters");
        Check(!(bool)Call(all, "Wants", at.AddHours(6)) && (bool)Call(all, "Wants", at.AddDays(1)), "a breath, then the next");
    }

    static void Hours10(object sim, object state, double hours, Func<bool> until = null)
    {
        for (var end = Now(state).AddHours(hours); Now(state) < end && (until == null || !until());)
        {
            object met = Get(state, "PendingEngagement");
            if (met != null) { Call(Get(sim, "Battles"), "Part", met); Set(state, "PendingEngagement", null); }
            Set(state, "PendingMerge", null);
            var was = Now(state); Call(sim, "Advance", was.AddMinutes(20)); Runs();
            if (Now(state) <= was) throw new Exception("the clock stands still at " + was);
        }
    }
    static object GroupOf(object state, object zone) => Each(Get(state, "TaskForces")).FirstOrDefault(f => (int)Get(f, "Id") == (int)Get(zone, "Group"));
    static object OrderOf(object state, object zone) => Each(Get(state, "AdmiraltyOrders")).FirstOrDefault(o => (int)Get(o, "Id") == (int)Get(zone, "Order"));

    static void ZonesOpen()
    {
        int all = 0, with = 0;
        foreach (string id in new[] { "gco_us_luzon_strait", "gco_us_kola", "gco_us_navbase_souda" }.Concat(Each(Get(Get(definition, "careerStarts"), "starts")).Where(s => Get(s, "kind").ToString() == "Air").Select(s => (string)Get(s, "id")).Take(1)))
        {
            R("WorldCalm").GetField("Chosen", All).SetValue(null, true);
            object state = Begin(Start(id), out object sim);
            Hours10(sim, state, 1);
            var zones = Each(Get(Zones(state), "Zones")); all++; if (zones.Count > 0) with++;
            Console.WriteLine("  " + id + ": " + zones.Count);
            foreach (object z in zones) Console.WriteLine("    " + Get(z, "Name") + ", " + Get(z, "Place") + ", " + Get(z, "Where") + ", " + Get(z, "Foe") + ", power " + Get(z, "Power") + ", " + ((double)Get(z, "Nm")).ToString("0") + " nm, " + string.Join("/", (List<string>)Get(z, "Ways")));
            Check(zones.All(z => (double)Get(z, "Nm") <= 600 && ((List<string>)Get(z, "Ways")).Count > 0), "within reach, with a way in");
        }
        Check(with == all, "every kind of start has zones");
        object now = Begin(Start("gco_us_luzon_strait"), out object s2); Hours10(s2, now, 1);
        Check(Each(Get(Zones(now), "Zones")).Count == 0 && !Each(Get(now, "Messages")).Any(m => ((string)Get(m, "Text")).Contains("action zone")), "as now: none");
        Draw(s2, now); Check(shown["Action zones"] == "off", "the page offers them"); arrows["Action zones"](1); Draw(s2, now); arrows["Action zones"](1);
        Hours10(s2, now, 1.5); Check(Each(Get(Zones(now), "Zones")).Count == 2, "two when he asks for two");
    }

    // The eight settings that change the war: free for three campaign days, then fixed (WorldRules.cs).
    static void Fixed()
    {
        var rules = R("WorldRules"); rules.GetField("On", All).SetValue(null, true); R("WorldCalm").GetField("Chosen", All).SetValue(null, true);
        object state = Begin(Start("gco_us_luzon_strait"), out object sim);
        object score = Call(R("WorldScore"), "ScoreOf", state);
        DateTime? Until() => (DateTime?)Call(rules, "Until", state);
        int Said(string what) => Each(Get(state, "Messages")).Count(m => ((string)Get(m, "Text")).Contains(what));
        Check(Until() == Now(state).AddHours(72) && (DateTime)Get(score, "RulesUntil") == default, "before the clock has run, three days from now");
        Hours10(sim, state, 1);
        DateTime until = Until().Value; Check((until - Now(state)).TotalHours > 70 && (until - Now(state)).TotalHours <= 72 && Said("The rules of this campaign can be set until") == 1, "the days begin with the clock, and he is told once");
        Draw(sim, state); Check(view.Locked.Count == 0 && arrows.ContainsKey("Action zones") && lines.Any(l => l.Contains("set")), "all of them can be chosen: " + string.Join(", ", arrows.Keys));
        Set(Zones(state), "Count", 2); Draw(sim, state); var wars = new[] { "Action zones", "His strength there", "What he may send", "Escalation", "A new one" }; Check(wars.All(arrows.ContainsKey), "the five of the action zones");
        // Kept with a saved game, and a save from before this has its three days too.
        string saved = Json(Call(score, "Save")); object read = R("CampaignScore").GetMethod("Load", All).Invoke(null, new object[] { Call(R("StormSidecar"), "ParseJson", saved) });
        Check((DateTime)Get(read, "RulesUntil") == until && !(bool)Get(read, "RulesTold"), "saved and read back");
        var old = (IDictionary)Call(R("StormSidecar"), "ParseJson", saved); old.Remove("rulesUntil"); old.Remove("rulesTold");
        Check((DateTime)Get(R("CampaignScore").GetMethod("Load", All).Invoke(null, new object[] { old }), "RulesUntil") == default, "an older save: not begun");
        // The reminder twelve hours before, once; then they stay.
        Set(score, "RulesUntil", Now(state).AddHours(12.5)); Hours10(sim, state, 0.3); Check(Said("This is the last chance") == 0, "not yet");
        Hours10(sim, state, 1); Check(Said("This is the last chance") == 1 && (bool)Get(score, "RulesTold"), "the reminder"); Hours10(sim, state, 1); Check(Said("This is the last chance") == 1, "once");
        Set(score, "RulesUntil", Now(state).AddMinutes(5)); Hours10(sim, state, 0.5);
        Check(Until() == null && !(bool)Call(rules, "Free", state), "fixed"); Draw(sim, state);
        Console.WriteLine("  fixed: " + string.Join(", ", view.Locked.Select(k => k + " < " + shown[k] + " >")) + "; free: " + string.Join(", ", arrows.Keys));
        Check(view.Locked.SetEquals(wars) && arrows.ContainsKey("Pace") && arrows.ContainsKey("Battles") && !wars.Any(arrows.ContainsKey), "the war's are shown and locked, comfort stays free");
        // "Fix them now", and the switch that undoes it all.
        object second = Begin(Start("gco_us_luzon_strait"), out object sim2); Call(rules, "Fix", second); Check((DateTime?)Call(rules, "Until", second) == null && !(bool)Call(rules, "Free", second), "he can fix them at once");
        Hours10(sim2, second, 1); Check(!Each(Get(second, "Messages")).Any(m => ((string)Get(m, "Text")).Contains("can be set until")), "and hears no more of it");
        rules.GetField("On", All).SetValue(null, false); Check((bool)Call(rules, "Free", second), "WorldRulesFixed=0: everything is free");
    }

    static void ZonesPlay()
    {
        R("WorldCalm").GetField("Chosen", All).SetValue(null, true);
        object state = Begin(Start("gco_us_luzon_strait"), out object sim);
        object all = Zones(state); Set(all, "Strength", 2); Set(all, "Growth", 2);
        Hours10(sim, state, 1);
        var zones = Each(Get(all, "Zones")); Check(zones.Count == 3, "three zones");
        Draw(sim, state); foreach (string l in lines) Console.WriteLine("    | " + l); foreach (var x in shown) Console.WriteLine("    > " + x.Key + ": " + x.Value);
        int before = Each(Get(state, "TaskForces")).Count;
        string Key(int i) => "zone:" + Get(zones[i], "Name"); string passed = (string)Get(zones[2], "Region");
        Check(view.Buttons.Keys.Count(k => k.StartsWith("Action zone ") && k.EndsWith(": Look at it")) == 3, "each of them needs him");
        Draw(sim, state, Key(0)); foreach (var x in view.Rows) Console.WriteLine("    : " + x.Key);
        Press("His strength", "Satellite look"); Check(Get(zones[0], "Look") is DateTime look && look > Now(state), "a satellite is turned to it");
        Draw(sim, state, Key(0)); Press("Take it", "Take it"); Draw(sim, state, Key(1)); Press("Take it", "Leave it to others"); Draw(sim, state, Key(2)); Press("Take it", "Let it go");
        object mine = zones[0], others = zones[1];
        Check(Get(mine, "Phase").ToString() == "Taken" && Get(others, "Phase").ToString() == "Left" && (int)Get(all, "Passed") == 1 && ((Dictionary<string, int>)Get(all, "Pressure"))[passed] == 1, "one taken, one left to others, one let go");
        Hours10(sim, state, 40, () => GroupOf(state, mine) != null && OrderOf(state, mine) != null);
        object group = GroupOf(state, mine), order = OrderOf(state, mine);
        Console.WriteLine("  mine: phase " + Get(mine, "Phase") + ", group " + Get(mine, "Group") + " " + (group != null) + ", order " + Get(mine, "Order") + ", way " + Get(mine, "Way") + ", foe " + Get(mine, "Foe") + ", at " + Now(state) + ", since " + Get(mine, "Since") + "; still there " + Each(Get(all, "Zones")).Contains(mine));
        foreach (string l in (List<string>)Get(all, "Ended")) Console.WriteLine("    . " + l);
        Check(group != null && order != null, "his group is at sea and the order is given");
        Check((string)Get(group, "SideId") == Enemy(state) && Get(order, "Status").ToString() == "Active" && (int)Get(order, "TargetId") == (int)Get(group, "Id"), "one of DCM's own orders, against it");
        object spot = Point((double)Get(mine, "Lat"), (double)Get(mine, "Lon"));
        double Off() => GroupOf(state, mine) is object g ? (double)Call(T("Core.Geo.GeoPoint"), "DistanceNm", Get(g, "Position"), spot) : double.NaN;
        double first = Off(), ours = Each(Get(state, "TaskForces")).Where(f => (string)Get(f, "SideId") == Player(state)).Min(f => (double)Call(T("Core.Geo.GeoPoint"), "DistanceNm", Get(f, "Position"), Get(group, "Position")));
        Console.WriteLine("  taken: " + Get(order, "Title") + " | " + Each(Get(group, "Ships")).Count + " ships, " + first.ToString("0") + " nm from the zone, " + ours.ToString("0") + " nm from our nearest, " + Get(order, "RewardPoints") + " points, due " + Get(order, "Deadline"));
        Check(Each(Get(Play(state), "Picks")).Any(k => !(bool)Get(k, "Left") && ((List<int>)Get(k, "Theirs")).Contains((int)Get(group, "Id"))), "his contacts are put to the player");
        object header = New(T("Core.State.CampaignSave").GetNestedType("Header", All));
        foreach (var (name, value) in new[] { ("CampaignId", (string)Get(definition, "id")), ("CampaignName", "test"), ("ModVersion", "1.0.7") }) Set(header, name, value);
        string text = (string)Call(T("Core.State.CampaignSave"), "Write", state, header);
        var read = new object[] { text, definition, null, null }; object again = T("Core.State.CampaignSave").GetMethod("Read", All).Invoke(null, read);
        Check(again != null && Json(Call(Zones(again), "Save")) == Json(Call(all, "Save")), "saved and read back: " + read[3]);
        // He is on his way: the order of his course stands. The rest of the way is cut short, a day of this campaign takes minutes here.
        Hours10(sim, state, 12, () => (bool)Get(GroupOf(state, mine), "AtSea")); Console.WriteLine("  at sea after " + (Now(state) - (DateTime)Get(mine, "Since")).TotalHours.ToString("0.0") + " hours");
        Hours10(sim, state, 2); double sailed = Off(); Check(sailed < first - 15, "he sails for the zone: " + first.ToString("0") + " nm, " + sailed.ToString("0") + " nm later");
        var course = (IList)Get(GroupOf(state, mine), "Route"); Check(course.Count > 0, "with a course");
        course.Clear();
        object end = spot; double dy = (double)Get(end, "Lat") - (double)Get(Get(GroupOf(state, mine), "Position"), "Lat"), dx = (double)Get(end, "Lon") - (double)Get(Get(GroupOf(state, mine), "Position"), "Lon"), part = 1 - 80 / Off();
        Set(GroupOf(state, mine), "Position", Point((double)Get(Get(GroupOf(state, mine), "Position"), "Lat") + dy * part, (double)Get(Get(GroupOf(state, mine), "Position"), "Lon") + dx * part));
        Hours10(sim, state, 9, () => (bool)Get(mine, "There") || !Each(Get(all, "Zones")).Contains(mine));
        Console.WriteLine("  after " + (Now(state) - (DateTime)Get(mine, "Since")).TotalHours.ToString("0") + " hours: " + Off().ToString("0") + " nm from the zone, there " + Get(mine, "There") + "; the other's group: " + (GroupOf(state, others) != null));
        Check((bool)Get(mine, "There"), "he comes to the zone");
        Draw(sim, state); foreach (string l in lines.Take(14)) Console.WriteLine("    | " + l);
        if (!Each(Get(all, "Zones")).Contains(mine)) return;
        Set(order, "Progress", 99.0); Hours10(sim, state, 3, () => (int)Get(all, "Won") > 0);
        Check((int)Get(all, "Won") == 1 && !Each(Get(all, "Zones")).Contains(mine), "carried out: won. " + Get(order, "Status"));
        foreach (string l in (List<string>)Get(all, "Ended")) Console.WriteLine("    . " + l);
    }

    sealed class Store : RealProxy
    {
        internal Store() : base(T("UI.Saves.ISaveStore")) { }
        public override IMessage Invoke(IMessage message)
        {
            var call = (IMethodCallMessage)message; var type = ((MethodInfo)call.MethodBase).ReturnType; object answer = null;
            if (typeof(System.Threading.Tasks.Task).IsAssignableFrom(type) && type.IsGenericType)
            {
                var list = type.GetGenericArguments()[0];
                answer = typeof(System.Threading.Tasks.Task).GetMethod("FromResult").MakeGenericMethod(list).Invoke(null, new[] { Activator.CreateInstance(list) });
            }
            return new ReturnMessage(answer, null, 0, call.LogicalCallContext, call);
        }
    }

    // ---- Forward a day (WorldSkip.cs) -------------------------------------------------

    static int saved;
    static void Saved(string name, bool a, bool b, bool c) { saved++; Check(name.StartsWith("Autosave before going forward a "), name); }
    static object run; static string refuse; static object skipped;
    static string Go<K>(K target, DateTime? until, int operation)
    {
        if (refuse != null) return refuse;
        object options = New(T("Game.Session.ModOptions"));
        var a = new object[] { skipped, Call(options, "FastForwardStops"), target, until, operation, null };
        run = T("Core.Sim.FastForward").GetMethod("Start", All).Invoke(null, a);
        return (string)a[5];
    }

    static void Skip()
    {
        var skip = R("WorldSkip"); Check((bool)skip.GetProperty("Running", All).GetValue(null, null), "forward a day is installed");
        object state = Theatre(out object sim); skipped = sim; var at = Now(state);
        skip.GetField("autosave", All).SetValue(null, typeof(WorldCalmTests).GetMethod("Saved", All)); // DCM's own needs the game
        Type target = T("Core.Sim.FastForwardTarget"), stop = T("Core.State.FastForwardStop"), menuType = T("UI.TopBar.FastForwardMenuViewModel");
        var go = Delegate.CreateDelegate(typeof(Func<,,,>).MakeGenericType(target, typeof(DateTime?), typeof(int), typeof(string)), typeof(WorldCalmTests).GetMethod("Go", All).MakeGenericMethod(target));
        T("Game.Session.ModOptions").GetField("_current", All).SetValue(null, New(T("Game.Session.ModOptions"))); // its file is in the game's folder
        object menu = menuType.GetConstructors(All).Single().Invoke(new[] { sim, go });
        DateTime? Left() => (DateTime?)Call(skip, "Unfinished", state);
        void Press(bool on) => Call(skip, "Run", menu, on);
        object Kind(string name) => Enum.Parse(stop, name);
        void End(string why) => T("Core.Sim.FastForward").GetMethod("End", All).Invoke(run, new object[] { Kind(why), why, null, 0, null });
        bool Runs2() => (bool)Get(run, "Running");
        object Offered(string type, string kindField, string kind, string list, double hours)
        {
            object o = New(T("Core.State." + type)); Set(o, "SideId", "blue"); Set(o, "Offered", Now(state)); Set(o, "OfferLapses", Now(state).AddHours(hours));
            Set(o, "Status", Enum.Parse(T("Core.State.OrderStatus"), "Offered")); Set(o, kindField, Enum.Parse(Field(o, kindField).FieldType, kind)); ((IList)Get(state, list)).Add(o); return o;
        }
        DateTime Lapses(object o) => (DateTime)Get(o, "OfferLapses");

        refuse = "A contact waits for you: settle it first."; Press(false);
        Check((string)Get(menu, "Refusal") == refuse && Left() == null && saved == 0, "DCM's refusal is shown, and nothing begins");
        refuse = null;
        object early = Offered("AdmiraltyOrder", "Kind", "HuntSubmarine", "AdmiraltyOrders", 12); Press(false);
        Check(Get(menu, "Refusal") == null && run != null && (DateTime?)Get(run, "Until") == at.AddHours(24) && saved == 1 && Left() == at.AddHours(24), "the same hour tomorrow, with an autosave");
        Check(Lapses(early) == at.AddHours(36), "an offer already made is still open then");
        ((IList)Get(state, "AdmiraltyOrders")).Remove(early);

        Call(run, "Run", 1e9, null, 3); Check(Runs2() && Now(state) == at.AddMinutes(3), "DCM's own run, a minute a step");
        End("AdmiraltyOffer"); Check(Runs2(), "an offer does not stop it");
        object hunt = Offered("AdmiraltyOrder", "Kind", "HuntSubmarine", "AdmiraltyOrders", 12), raid = Offered("AdmiraltyOperation", "Template", "ConvoyRun", "Operations", 12), other = Offered("AdmiraltyOrder", "Kind", "HuntSubmarine", "AdmiraltyOrders", 12);
        Set(other, "SideId", "red"); End("AdmiraltyOffer");
        Check(Runs2() && Lapses(hunt) == at.AddHours(36) && Lapses(raid) == at.AddHours(36) && Lapses(other) == at.AddMinutes(3).AddHours(12), "the offers wait for the player, the enemy's are left alone");
        object stops = Get(run, "_stops"), plain = Call(New(T("Game.Session.ModOptions")), "FastForwardStops");
        foreach (object k in Enum.GetValues(stop))
            Check((bool)Call(stops, "Stops", k) == ((bool)Call(plain, "Stops", k) && k.ToString() != "Award" && k.ToString() != "News"), "what stops it: " + k);
        Check((bool)Call(plain, "Stops", Kind("Award")), "DCM's own fast-forward is as it was");
        object defend = Offered("AdmiraltyOrder", "Kind", "DefendBase", "AdmiraltyOrders", 12); End("AdmiraltyOffer");
        Check(!Runs2() && Lapses(defend) == at.AddMinutes(3).AddHours(12), "a base to defend cannot wait");
        ((IList)Get(state, "AdmiraltyOrders")).Remove(defend);
        Check(Left() == at.AddHours(24), "the rest of the day is offered"); Press(true);
        Check(Runs2() && (DateTime?)Get(run, "Until") == at.AddHours(24) && saved == 1, "go on to the same hour, without another autosave");
        object rescue = Offered("AdmiraltyOrder", "Kind", "HuntSubmarine", "AdmiraltyOrders", 5); End("AdmiraltyOffer"); Check(!Runs2() && Lapses(rescue) < at.AddHours(6), "nor can an offer with little time");
        foreach (string list in new[] { "AdmiraltyOrders", "Operations" }) foreach (object o in new[] { hunt, raid, other, rescue }) if (((IList)Get(state, list)).GetType().GetGenericArguments()[0] == o.GetType()) ((IList)Get(state, list)).Remove(o);
        Press(true); End("BaseLost"); Check(!Runs2() && Left() == at.AddHours(24), "a lost base stops it");
        // DCM's own run: every offer stops it.
        Go(Enum.Parse(target, "Date"), at.AddHours(24), 0); Offered("AdmiraltyOrder", "Kind", "HuntSubmarine", "AdmiraltyOrders", 12); End("AdmiraltyOffer"); Check(!Runs2(), "DCM's own fast-forward stops for an offer");
        var was = Now(state); Set(state, "Now", at.AddHours(24)); Check(Left() == null, "nothing to go on to once the hour has come"); Set(state, "Now", was);
        object elsewhere = Theatre(out object _); Check(Call(skip, "Unfinished", elsewhere) == null, "nor in another campaign");
        Check((bool)skip.GetProperty("Running", All).GetValue(null, null), "without a fault"); Runs();
    }

    // ---- Forward a week (WeekRules.cs, WorldWeek.cs) ------------------------------------

    static void WeekRules()
    {
        Type week = R("WeekOrders"); object w = New(week); var at = new DateTime(2028, 5, 1, 7, 0, 0);
        bool Home(double fuel, double ammo, double range = 9000, double way = 500) => (bool)Call(w, "GoHome", 4, fuel, ammo, range, way, at);
        Check(Home(0.39, 1) && !Home(0.41, 1) && Home(0.9, 0.3) && Home(0.9, 1, 1400, 1000) && !Home(0.9, 1, 1600, 1000), "at the level, or when the way home gets long");
        ((IDictionary)Get(w, "Served"))[4] = at.AddDays(-2); Check(!Home(0.9, 0.3) && Home(0.3, 1), "a port that had no missiles is not asked again at once");
        Set(w, "Level", 0); Check(!Home(0.05, 0), "or never"); Set(w, "Level", 2);
        bool Ready(double fuel, double ammo, double hours) => (bool)Call(week, "Ready", fuel, ammo, hours);
        Check(Ready(1, 1, 2) && !Ready(1, 0.5, 20) && Ready(1, 0.5, 48) && !Ready(0.4, 1, 60), "full, or two days and enough fuel");
        bool Avoids(int how, bool protects, double ours, double theirs) { Set(w, "Contacts", how); return (bool)Call(w, "Avoids", protects, ours, theirs); }
        Check(Avoids(2, true, 9, 1) && !Avoids(1, true, 1, 9) && Avoids(1, false, 9, 1) && !Avoids(0, false, 5, 4) && Avoids(0, false, 4.9, 4) && !Avoids(0, true, 1, 9) && !Avoids(0, false, 1, 0), "avoid, only to protect, fight when stronger");
        Set(w, "Contacts", 0);
        Check((bool)Call(w, "Fell", 900.0, 800.0) && !(bool)Call(w, "Fell", 900.0, 801.0), "war will down by a hundred");
        var seen = new List<string>(); for (int i = 0; i < 6; i++) { string was = (string)Call(w, "Row", i); Call(w, "Next", i); seen.Add(was); Check((string)Call(w, "Row", i) != was, "a press changes it: " + was); }
        Console.WriteLine("  > " + string.Join(" | ", seen));
        Check((string)Call(w, "Summary", 0) == "Your staff: nothing to do.", "nothing done");
        object gone = New(week.GetNestedType("Away", All)); Set(gone, "Group", 4); Set(gone, "Since", at); Set(gone, "Kind", "Patrol"); ((List<double>)Get(gone, "Shape")).AddRange(new[] { 1.5, 2.0, 3.0, 4.0 }); ((IList)Get(w, "Gone")).Add(gone);
        object job = New(week.GetNestedType("Job", All)); Set(job, "Order", 9); Set(job, "Group", 5); Set(job, "Port", "guam"); ((IList)Get(w, "Jobs")).Add(job);
        Call(w, "Count", "sent", 2); Call(w, "Count", "avoided", 1); Call(w, "Count", "taken", 1);
        string said = (string)Call(w, "Summary", 2); Console.WriteLine("  > " + said);
        Check(said == "Your staff: 2 groups went to refuel and rearm; one is still on its way or in port; your ships broke away from one contact; one order of HQ's taken; 2 offers of HQ's wait for you.", "the report");
        string text = Json(Call(w, "Save")); object back = Call(week, "Load", Call(R("StormSidecar"), "ParseJson", text));
        Check(Json(Call(back, "Save")) == text && (bool)Call(back, "Busy", 4) && (bool)Call(back, "Busy", 5) && !(bool)Call(back, "Busy", 6), "saved and read again");
        var later = (Dictionary<string, object>)Call(R("StormSidecar"), "ParseJson", text); later["format"] = "mno-week/2"; Check(Call(week, "Load", later) == null, "a later version's record is left alone");
    }

    static void Week()
    {
        object state = Theatre(out object sim); skipped = sim; var at = Now(state); refuse = null;
        R("WorldSkip").GetField("autosave", All).SetValue(null, typeof(WorldCalmTests).GetMethod("Saved", All));
        Type target = T("Core.Sim.FastForwardTarget"), stop = T("Core.State.FastForwardStop"), menuType = T("UI.TopBar.FastForwardMenuViewModel");
        var go = Delegate.CreateDelegate(typeof(Func<,,,>).MakeGenericType(target, typeof(DateTime?), typeof(int), typeof(string)), typeof(WorldCalmTests).GetMethod("Go", All).MakeGenericMethod(target));
        T("Game.Session.ModOptions").GetField("_current", All).SetValue(null, New(T("Game.Session.ModOptions")));
        object menu = menuType.GetConstructors(All).Single().Invoke(new[] { sim, go }), score = Call(R("WorldScore"), "ScoreOf", state), w = Get(score, "Week");
        object Ours(string name, int count, double a, double o) { object f = Put(state, "blue", name, Destroyer, count, a, o); Set(f, "SpeedKnots", 20.0); return f; }
        bool On() => (bool)Get(run, "Running"); string Why() => Get(Get(run, "Record"), "Stop") + ": " + Get(Get(run, "Record"), "StopText");
        void Steps(int minutes) { Call(run, "Run", 1e9, null, minutes); Runs(); }
        string KindOf(object f) => Get(f, "Mission") is object m ? Get(m, "Kind").ToString() : "none";
        void End(string why) => T("Core.Sim.FastForward").GetMethod("End", All).Invoke(run, new object[] { Enum.Parse(stop, why), why, null, 0, null });

        // A quiet sea with four groups of his off Luzon.
        Clear(state); Set(state, "Flights", Get(state, "Flights"));
        object low = Ours("Low", 2, 17, 127), full = Ours("Full", 2, 18, 129), lost = Ours("Lost", 2, 16, 131);
        foreach (object h in Each(Get(low, "Ships"))) Set(h, "Fuel", 0.38);
        object patrol = Point(17.5, 127.5), missions = Get(sim, "Missions");
        Check(Call(missions, "Patrol", low, patrol, 40.0, null) == null && Call(missions, "Patrol", full, Point(18, 129), 40.0, null) == null, "both on patrol");
        saved = 0; Call(R("WorldSkip"), "RunWeek", menu);
        Check(Get(menu, "Refusal") == null && (DateTime?)Get(run, "Until") == at.AddDays(7) && saved == 1, "seven days, with an autosave");
        object stops = Get(run, "_stops"); Check((bool)Get(stops, "BaseAttacked") && !(bool)Get(stops, "CommanderNeedsOrders") && !(bool)Get(stops, "GroupsIdleOrLow") && (bool)Get(stops, "ImportantBattle"), "what wakes him");
        Steps(2); Check(On() && KindOf(low) == "ReturnToPort" && KindOf(full) == "Patrol" && (bool)Call(w, "Busy", Get(low, "Id")), "the one that is low goes to port: " + KindOf(low) + ", " + KindOf(full));
        foreach (string quiet in new[] { "AdmiraltyPhase", "GroupIdle", "LowAmmo" }) { End(quiet); Check(On(), quiet + " does not stop it"); }
        // Its port, and a little way off it, to save the days at sea.
        object port = Call(state, "Base", (string)Get(Get(low, "Mission"), "BaseId")), from = Get(low, "Position"); var way = Each(Get(low, "Route")).Select(p => Get(p, "Point")).ToList();
        object last = way[way.Count - 1], before = way.Count > 1 ? way[way.Count - 2] : from; double D(object p, string n) => (double)Get(p, n);
        Set(low, "Position", Point(D(last, "Lat") + 0.05 * (D(before, "Lat") - D(last, "Lat")), D(last, "Lon") + 0.05 * (D(before, "Lon") - D(last, "Lon")))); Call(missions, "ReturnToPort", low, port);
        int minutes = 0; while (On() && Get(low, "PortId") == null && minutes < 1200) { Steps(60); minutes += 60; }
        Check(On() && Get(low, "PortId") != null, "it reaches port: " + minutes / 60 + " h, " + Why());
        Steps(61); Check(Get(low, "PortId") != null && (bool)Get(Call(w, "Of", Get(low, "Id")), "InPort") || Each(Get(low, "Ships")).All(h => (double)Get(h, "Fuel") > 0.9), "it lies there until it is full");
        minutes = 0; while (On() && Get(low, "PortId") != null && minutes < 1800) { Steps(60); minutes += 60; }
        Check(On() && KindOf(low) == "Patrol" && Get(Get(low, "Mission"), "Point").Equals(patrol) && !(bool)Call(w, "Busy", Get(low, "Id")), "and is back on patrol after " + minutes / 60 + " h: " + KindOf(low) + " " + Why());
        Check(Each(Get(low, "Ships")).All(h => (double)Get(h, "Fuel") > 0.9), "refuelled");

        // A ship lost wakes him, within the hour.
        ((IList)Get(lost, "Ships")).RemoveAt(0); Steps(61); Check(!On() && Why().Contains("lost a ship"), "a ship lost: " + Why());
        Call(R("WorldSkip"), "Run", menu, true); Check(On() && (DateTime?)Get(run, "Until") == at.AddDays(7), "and on with the week");
        Steps(2);

        // What HQ asks: kept for him, or taken.
        object Offer(string kind, double a, double o)
        {
            object x = New(T("Core.State.AdmiraltyOrder")); Set(x, "Id", Call(state, "NextId")); Set(x, "SideId", "blue"); Set(x, "Title", kind + " test"); Set(x, "Offered", Now(state)); Set(x, "OfferLapses", Now(state).AddHours(12)); Set(x, "Deadline", Now(state).AddHours(96)); Set(x, "DurationHours", 96.0);
            Set(x, "Kind", Enum.Parse(T("Core.State.OrderKind"), kind)); Set(x, "Area", Point(a, o)); Set(x, "AreaNm", 80.0); Set(x, "Required", 1); ((IList)Get(state, "AdmiraltyOrders")).Add(x); return x;
        }
        object idle = Ours("Idle", 3, 19, 128), hold = Offer("Barrier", 19.2, 128.3);
        Steps(61); Check(On() && Get(hold, "Status").ToString() == "Offered" && KindOf(idle) == "none", "kept for him");
        Set(w, "Offers", 1); Steps(61);
        Check(On() && Get(hold, "Status").ToString() == "Active" && KindOf(idle) == "Patrol" && (bool)Call(w, "Busy", Get(idle, "Id")), "taken by the idle group: " + Get(hold, "Status") + ", " + KindOf(idle) + " " + Why());
        minutes = 0; while (On() && Get(hold, "Status").ToString() == "Active" && minutes < 1200) { Steps(60); minutes += 60; }
        Steps(61); Check(Get(hold, "Status").ToString() == "Completed" && !(bool)Call(w, "Busy", Get(idle, "Id")) && KindOf(idle) == "none", "carried out in " + minutes / 60 + " h: " + Get(hold, "Status") + " " + Why());

        // Contacts: the staff breaks away from the stronger, and leaves an important battle to him.
        object him = Put(state, "red", "Him", Destroyer, 5, 18.2, 129.2); var battles = Get(sim, "Battles");
        Set(him, "Position", Point((double)Get(Get(full, "Position"), "Lat") + 0.2, (double)Get(Get(full, "Position"), "Lon")));
        object meeting = Engage(sim, state, full, him);
        bool Shy(int how) { Set(w, "Contacts", how); bool b = (bool)Call(battles, "AvoidsByItself", meeting); Runs(); return b; }
        Check(Shy(0) && Shy(1) && Shy(2), "five against two: away");
        object seen = New(T("Core.State.Contact")); Set(seen, "MoverId", Get(him, "Id")); Set(seen, "Count", 5); Set(seen, "Identified", true); ((IDictionary)Get(Call(state, "IntelOf", "blue"), "Contacts"))[Get(him, "Id")] = seen;
        object strong = Ours("Strong", 7, 18, 129.1); Set(strong, "Position", Get(full, "Position")); meeting = Engage(sim, state, strong, him);
        Check(!Shy(0) && Shy(1) && Shy(2), "nine ships against five: fight when stronger");
        object guard = New(T("Core.State.GroupMission")); Set(guard, "Kind", Enum.Parse(T("Core.State.MissionKind"), "GuardBase")); var had = Get(full, "Mission"); Set(full, "Mission", guard); meeting = Engage(sim, state, full, him);
        Check(!Shy(0) && !Shy(1) && Shy(2), "on guard it stands"); Set(full, "Mission", had);
        object deck = Put(state, "blue", "Deck", Carrier, 1, 18, 129); Set(deck, "Position", Get(full, "Position")); meeting = Engage(sim, state, deck, him); Check(!Shy(2), "a carrier's battle is his");
        End("BaseLost"); meeting = Engage(sim, state, full, him); Check(!On() && !Shy(2), "and nothing of it once the week has stopped");
        Set(w, "Contacts", 0);
        foreach (object f in new[] { him, deck }) ((IList)Get(state, "TaskForces")).Remove(f);

        // The end, brought near.
        var soon = Now(state).AddMinutes(3); R("WorldSkip").GetField("goal", All).SetValue(null, soon);
        Call(R("WorldSkip"), "Run", menu, true);
        Steps(5);
        Console.WriteLine("  > " + Why()); Check(Why().StartsWith("DateReached") && Why().Contains("Your staff: one group went to refuel and rearm; one group sailed again; one order of HQ's taken; one order carried out.") && Now(state) == soon, "the week's end and the staff's line");
        // A day is as it was: nobody gives orders.
        foreach (object h in Each(Get(full, "Ships"))) Set(h, "Fuel", 0.3);
        Press2(menu); Steps(61); Check(KindOf(full) == "Patrol" && (bool)Get(Get(run, "_stops"), "CommanderNeedsOrders"), "a day has no staff"); Runs();
    }
    static void Press2(object menu) => Call(R("WorldSkip"), "Run", menu, false);

    static void FirstPage()
    {
        object gco = definition;
        object page = T("UI.Start.StartFirstPage").GetConstructors(All).Single(c => !c.IsStatic).Invoke(new[] { gco, "Line.", new Store().GetTransparentProxy(), (Func<DateTime>)(() => new DateTime(2028, 1, 1)), (Action)(() => { }), null, (Action<string>)(_ => { }), (Func<bool>)(() => false) });
        var plates = Each(Get(page, "Plates"));
        Check(plates.Select(x => (string)Get(x, "Name")).SequenceEqual(new[] { "New game", "Pace", "Continue", "Load", "Briefing" }), "the row: " + string.Join(", ", plates.Select(x => Get(x, "Name"))));
        object row = plates[1]; var press = (System.Windows.Input.ICommand)Get(row, "Command");
        bool Chosen() => (bool)R("WorldCalm").GetField("Chosen", All).GetValue(null);
        Check(!Chosen() && ((string)Get(row, "Line")).StartsWith("As now"), "as now at first");
        press.Execute(null); Check(Chosen() && ((string)Get(row, "Line")).StartsWith("Calm"), "one press: " + Get(row, "Line"));
        press.Execute(null); Check(!Chosen() && ((string)Get(row, "Line")).StartsWith("As now"), "and back");
        Runs();
    }

    // The computer's planning rounds without the search for patterns GCO has not
    // (WorldPlanning.cs): the same war to the letter, in less time.
    static void Planning()
    {
        Type type = R("WorldPlanning");
        R("WorldCalm").GetField("Chosen", All).SetValue(null, false);
        var m = (MethodInfo)type.GetMethod("MethodOf", All).Invoke(null, new object[] { dcm });
        Check((uint)type.GetMethod("Print", All).Invoke(null, new object[] { m }) == (uint)type.GetField("Known", All).GetValue(null), "Cast.Decide is the one that was read");
        Check(HarmonyLib.Harmony.GetPatchInfo(m)?.Prefixes.Any(x => x.owner == (string)type.GetField("HarmonyId", All).GetValue(null)) == true, "the hook is in");
        string[] wars = new string[2]; double[] longest = new double[2];
        for (int way = 0; way < 2; way++)
        {
            type.GetField("stopped", All).SetValue(null, way == 0);
            object state = Theatre(out object sim); var clock = new System.Diagnostics.Stopwatch();
            for (int i = 0; i < Hours * 30; i++)
            {
                if (Get(state, "PendingEngagement") is object pending) { Call(Get(sim, "Battles"), "Part", pending); Set(state, "PendingEngagement", null); }
                Set(state, "PendingMerge", null);
                clock.Restart(); Call(sim, "Advance", Now(state).AddMinutes(1)); if (i > 20) longest[way] = Math.Max(longest[way], clock.Elapsed.TotalMilliseconds);
            }
            var save = T("Core.State.CampaignSave"); wars[way] = (string)Call(save, "Write", state, New(save.GetMethod("Write", All).GetParameters()[1].ParameterType));
        }
        type.GetField("stopped", All).SetValue(null, false);
        int at = Enumerable.Range(0, Math.Min(wars[0].Length, wars[1].Length)).FirstOrDefault(i => wars[0][i] != wars[1][i]);
        Check(wars[0].Length > 100000 && wars[0] == wars[1], "the same war after " + Hours / 2.0 + " hours; first difference: " + wars[0].Substring(Math.Max(0, at - 80), 120) + " / " + wars[1].Substring(Math.Max(0, at - 80), 120));
        Console.WriteLine("  planning rounds: the same saved war (" + wars[0].Length + " letters), longest step " + longest[0].ToString("0") + " ms, now " + longest[1].ToString("0") + " ms");
    }

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string f = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(f) ? Assembly.LoadFrom(f) : null; };
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        var game = Assembly.LoadFrom(Path.Combine(refs, "Seapower-Scripts.dll"));
        rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        dcm = Assembly.LoadFrom(Path.GetFullPath(args[2]));
        string file = Path.GetFullPath(args[3]);
        Rules(); ZoneRules(); WeekRules();
        if (dcm.GetType("DynamicCampaignMod.UI.Start.StartFirstPage", false) == null)
        {
            Console.WriteLine("World calm: " + checks + " rule checks passed; this older Dynamic Campaign Mod is not run.");
            return;
        }
        Call(R("WorldScore"), "Install", dcm); Call(R("WorldNuclear"), "Install", dcm); Call(R("WorldSpace"), "Install", dcm); Call(R("WorldCalm"), "Install", dcm); Call(R("WorldBattleSize"), "Install", dcm); Call(R("WorldZones"), "Install", dcm); Call(R("WorldSkip"), "Install", dcm); Call(R("WorldWeek"), "Install", dcm); Call(R("WorldLand"), "Install", dcm); Call(R("WorldPlanning"), "Install", dcm);
        Check((bool)R("WorldCalm").GetProperty("Running", All).GetValue(null, null) && (bool)R("WorldBattleSize").GetProperty("Running", All).GetValue(null, null), "both installed"); Runs();
        definition = Call(T("Core.Data.CampaignDefinition"), "Load", file);
        object map = Call(T("Core.Geo.Heightmap"), "Made", Get(definition, "bounds"), (Func<double, double, short>)((a, o) => -2000));
        nav = T("Core.Geo.NavGrid").GetConstructors(All).First(c => c.GetParameters().Length == 2).Invoke(new[] { map, Get(definition, "bounds") });
        units = new Units().GetTransparentProxy();
        // One part alone, so that the parts can be run side by side.
        if (args.Length > 4) { typeof(WorldCalmTests).GetMethod(args[4], All, null, Type.EmptyTypes, null).Invoke(null, null); Console.WriteLine("World calm, " + args[4] + ": " + checks + " checks passed."); return; }
        FirstPage(); Starts(); Contacts(); Decisions(); Shapes(); ZonesOpen(); ZonesPlay(); Fixed(); Skip(); Week(); War(); Planning();
        Console.WriteLine("World calm: " + checks + " checks passed.");
    }
}
