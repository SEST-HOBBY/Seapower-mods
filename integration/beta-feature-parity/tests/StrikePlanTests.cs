using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using SeaPower;
using Sest.RuntimeFixes;

// The strike planner's plan (runtime/StrikePlanner.cs, the shipped source) run
// against a small stand-in for the game: flat sea, units that fly to their
// waypoints and fire what they are ordered to. It shows that the orders come at
// the right moments and that aircraft get their old route back. It says nothing
// about how the game itself flies or fires.
namespace UnityEngine { public struct Vector3 { public float x, y, z; public static Vector3 zero => default; } public struct Vector2 { public float x, y; } }

namespace SeaPower
{
    public static class GameTime { public static double missionElapsedTime; }
    // North and east in nautical miles; GetDistance in the game's units.
    public struct GeoPosition
    {
        public double _latitude, _longitude, _height;
        public GeoPosition GeoOffsetByDistanceOnHeading(float nm, float heading) => new GeoPosition { _latitude = _latitude + nm * Math.Cos(heading * Math.PI / 180), _longitude = _longitude + nm * Math.Sin(heading * Math.PI / 180) };
        public double GetDistance(GeoPosition b) => Math.Sqrt(Math.Pow(b._latitude - _latitude, 2) + Math.Pow(b._longitude - _longitude, 2)) / TacticalRules.NmPerUnit;
    }
    public class WaypointData { public enum WaypointHeightState { Number, NoChange } public WaypointHeightState _heightState; public GeoPosition _geoposition; public string wpName = "wp"; }
    public class EngageTask { internal ObjectBase Target; internal int Left; internal double Next; internal string Ammo; }
    public class MidCourse { public bool IsRadioCommand; }
    public class AmmunitionParameters { public enum GuidanceType { None, SemiActiveRadarHoming, LaserHoming } public GuidanceType Guide; public MidCourse _midCourseCorrection; public UnityEngine.Vector2 _launchAltitudesInUnity = new UnityEngine.Vector2 { x = 1, y = 100 }; public GuidanceType GuidanceTypeForTarget(ObjectBase o) => Guide; }
    public class Ammunition { public AmmunitionParameters _ap = new AmmunitionParameters(); }
    public class Box<T> { public T Value; }
    public class Station { public ObjectBase UnitObject; public bool Alone; }
    public class UnitFormation
    {
        public List<Station> Stations = new List<Station>();
        public Station LeaderStation => Stations[0];
        public int Returned;
        public Station GetStationForUnit(ObjectBase o) => Stations.FirstOrDefault(s => s.UnitObject == o);
        public void MakeUnitActIndependently(ObjectBase o) => GetStationForUnit(o).Alone = true;
        public void ReturnToFormation(ObjectBase o) { GetStationForUnit(o).Alone = false; o.Route.Clear(); Returned++; }
    }
    public class ObjectBase
    {
        public string DisplayNameShort = "", ClassNameShort = "";
        public bool IsAirUnit, isLanding, Dead;
        public GeoPosition _geoPosition;
        public double Course, Knots;
        public List<WaypointData> Route = new List<WaypointData>();
        public List<EngageTask> _currentEngageTasks = new List<EngageTask>();
        public Dictionary<string, int> Ammo = new Dictionary<string, int>();
        public Ammunition Round = new Ammunition();
        public UnitFormation Formation;
        public Box<float> DesiredAltitude = new Box<float> { Value = 50 };
        public bool IsFormationWingman => Formation != null && Formation.LeaderStation.UnitObject != this;
        public bool IsFormationLeader => Formation != null && Formation.LeaderStation.UnitObject == this;
        public bool FollowingFormation => Formation != null && !Formation.GetStationForUnit(this).Alone;
        public int getAmmunitionAmountByName(string id) => Ammo.TryGetValue(id, out int n) ? n : 0;
        public Ammunition getAmmunitionByName(string id) => Round;
        public float getVelocityInKnots() => (float)Knots;
        public int GetEngagePriority(ObjectBase o) => 1;
        public EngageTask InsertEngageTask(string id, ObjectBase to, UnityEngine.Vector3 at, int shots, int priority, bool a, bool b, bool c)
        { var t = new EngageTask { Ammo = id, Target = to, Left = shots, Next = GameTime.missionElapsedTime + 1 }; _currentEngageTasks.Add(t); return t; }
        public void RemoveEngageTask(EngageTask t) => _currentEngageTasks.Remove(t);
        public List<WaypointData> ExportWaypoints() => Route.ToList();
        public void ImportWaypoints(List<WaypointData> r) => Route.AddRange(r);
        public void RemoveWaypoints() => Route.Clear();
        public void SetWaypointTask(WaypointData w) => Route.Add(w);
    }
    public class Vehicle { public ObjectBase Object; }
}

namespace Sest.RuntimeFixes
{
    internal sealed class ReachRow { internal ObjectBase Shooter; internal string AmmoId, Weapon = "", Issue = "", Caution = ""; internal int Rounds; internal double RangeNm, Bearing, MaxNm, Flight = double.NaN, FlyNm, LeastNm, FlyFlight; internal bool InRange, CanFly, NoFuel; internal StrikeRules.Leg Way; }
    internal static class ContactsWindow { internal static ObjectBase Chosen; }
    internal static class CampaignCosts { internal static CombatPrices Catalogue() => new CombatPrices(); }
    internal sealed class CombatPrices { internal int Read(string a, string b, string c) => 1; }
    internal sealed class CombatAmount { internal string Text = ""; internal void Add(int a, int b) { } }
    internal sealed class MnoWindow { internal bool Tick(bool open, double now) => false; internal void Close() { } }
    internal static class TacticalPicture
    {
        internal static double Knots(ObjectBase o) => o.Knots;
        internal static HashSet<ObjectBase> Seen = new HashSet<ObjectBase>();
        internal static Vehicle Contact(ObjectBase o) => o != null && !o.Dead && Seen.Contains(o) ? new Vehicle { Object = o } : null;
        internal static string Label(Vehicle v) => v.Object.DisplayNameShort;
        internal static void Motion(Vehicle v, out double nm, out double kt) { nm = 0; kt = 0; }
        internal static bool Alive(ObjectBase o) => o != null && !o.Dead;
        internal static bool Ours(ObjectBase o) => Alive(o) && !Seen.Contains(o);
        internal static bool Armed(ObjectBase o) => Ours(o);
        internal static bool Placed(ObjectBase o) => true;
        internal static bool Routes(ObjectBase o) => true;
        // What the stand-in's launchers say, what its aircraft's heights are, and what went into the message log.
        internal static Dictionary<ObjectBase, string> Launcher = new Dictionary<ObjectBase, string>();
        internal static Dictionary<ObjectBase, double> Height = new Dictionary<ObjectBase, double>();
        internal static List<string> Told = new List<string>();
        internal static string Holding(ObjectBase u, string id, ObjectBase target) => Launcher.TryGetValue(u, out string s) ? s : null;
        internal static void Heights(ObjectBase u, string id, out double now, out double low, out double high) { now = Height.TryGetValue(u, out double h) ? h : double.NaN; low = 500; high = 30000; }
        internal static void Tell(ObjectBase u, string text) => Told.Add((u == null ? "" : u.DisplayNameShort + ": ") + text);
        internal static Dictionary<string, double[]> Weapons = new Dictionary<string, double[]>();      // reach nm, knots
        internal static List<ReachRow> Reach(ObjectBase u, Vehicle v) => u.Ammo.Keys.Select(k => Shot(u, v, k)).Where(r => r != null && r.Rounds > 0).ToList();
        internal static int Asked;
        internal static ReachRow Shot(ObjectBase u, Vehicle v, string id)
        {
            Asked++;
            double reach = Weapons[id][0], speed = Weapons[id][1], e = v.Object._geoPosition._longitude - u._geoPosition._longitude, n = v.Object._geoPosition._latitude - u._geoPosition._latitude;
            TacticalRules.Polar(v.Object.Course, v.Object.Knots, out double ve, out double vn);
            double nm = Math.Sqrt(e * e + n * n);
            var r = new ReachRow { Shooter = u, AmmoId = id, Weapon = id, Rounds = u.getAmmunitionAmountByName(id), RangeNm = nm, Bearing = TacticalRules.Bearing(e, n), MaxNm = reach, FlyNm = reach, InRange = nm <= reach, Flight = TacticalRules.Intercept(e, n, ve, vn, speed), FlyFlight = reach * StrikeRules.LaunchShare / speed * 3600 };
            if (Height.TryGetValue(u, out double ft)) r.Caution = StrikeRules.Heights(ft, 500, 30000, 0, ft);
            if (!r.InRange) { r.Issue = TacticalRules.Range(nm - reach) + StrikeRules.Short; r.CanFly = u.IsAirUnit && StrikeRules.FlyIn(e, n, ve, vn, reach, 0, u.Knots, u.Course, out r.Way); }
            return r;
        }
    }
    internal static partial class StrikePlanner
    {
        private static readonly MnoWindow window = new MnoWindow();
        private static void Forget() { }
        private static void StepUnits(double now) { }
        private static void View(double now) { }
        internal static string Message => message;
        internal static bool Running => running;
        internal static int Trips => trips.Count;
        internal static void ClearLines() { if (!running) { legs.Clear(); wanted.Clear(); } }      // the window's Clear button
        internal static void Do(string what) => typeof(StrikePlanner).GetMethod(what, BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null);
        internal static void Rounds(ObjectBase u, int by) => Shots(legs.Where(l => l.Shooter == u).ToList(), by);
        internal static void Order(bool turn, bool once) { inTurn = turn; atOnce = once; }
        internal static bool Armed => armed;
        internal static double SetAt => setAt;
        internal static double Arrival => aims[0].Arrival;
        internal static void When(StrikeStart how, double at = double.NaN) { Timed(how, Mission % 86400); if (!double.IsNaN(at)) setAt = at; }
        internal static void Move(int minutes) => Shift(minutes, Mission % 86400);
        internal static bool Has(ObjectBase u) => Inside(u);
        internal static void Out(ObjectBase u) => Remove(legs.Where(l => l.Shooter == u).ToList());
        internal static string States => string.Join(" ", legs.Select(l => l.State));
        internal static string Troubles => string.Join(" | ", Problems(out _));
        internal static bool Grave { get { Problems(out bool bad); return bad; } }
    }
}

static class StrikePlanTests
{
    static int checks;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception("FAILED: " + why + " (" + StrikePlanner.Message + "; " + StrikePlanner.States + ")"); }

    sealed class Shot { internal ObjectBase From, To; internal double Fired, Hit, Nm; }
    static readonly List<ObjectBase> world = new List<ObjectBase>();
    static readonly List<Shot> shots = new List<Shot>();
    static double step = 0.5;

    static ObjectBase Unit(string name, double east, double north, double course, double knots, bool air = false, string ammo = null, int rounds = 4)
    {
        var u = new ObjectBase { DisplayNameShort = name, ClassNameShort = air ? "Jet" : "Ship", IsAirUnit = air, Course = course, Knots = knots, _geoPosition = new GeoPosition { _longitude = east, _latitude = north } };
        if (ammo != null) u.Ammo[ammo] = rounds;
        world.Add(u);
        return u;
    }
    static ObjectBase Enemy(string name, double east, double north, double course = 0, double knots = 0) { var u = Unit(name, east, north, course, knots); TacticalPicture.Seen.Add(u); return u; }

    static void New(double at = 1000)
    {
        StrikePlanner.Reset(); StrikePlanner.Order(false, true); world.Clear(); shots.Clear(); TacticalPicture.Seen.Clear(); TacticalPicture.Launcher.Clear(); TacticalPicture.Height.Clear(); TacticalPicture.Told.Clear(); GameTime.missionElapsedTime = at; step = 0.5;
        TacticalPicture.Weapons = new Dictionary<string, double[]> { ["long"] = new double[] { 300, 500 }, ["short"] = new double[] { 60, 600 } };
    }

    static void Run(double seconds, Func<bool> until = null)
    {
        for (double end = GameTime.missionElapsedTime + seconds; GameTime.missionElapsedTime < end && !(until != null && until());)
        {
            GameTime.missionElapsedTime += step;
            double now = GameTime.missionElapsedTime;
            foreach (var u in world)
            {
                if (u.Dead) continue;
                if (u.IsFormationWingman && u.FollowingFormation) { var l = u.Formation.LeaderStation.UnitObject; u._geoPosition = l._geoPosition.GeoOffsetByDistanceOnHeading(1, 90); u.Course = l.Course; }
                else
                {
                    if (u.IsAirUnit && u.Route.Count > 0)
                    {
                        double e = u.Route[0]._geoposition._longitude - u._geoPosition._longitude, n = u.Route[0]._geoposition._latitude - u._geoPosition._latitude;
                        if (Math.Sqrt(e * e + n * n) < 0.5) u.Route.RemoveAt(0);
                        else { double d = TacticalRules.Norm(TacticalRules.Bearing(e, n) - u.Course + 180) - 180; u.Course = TacticalRules.Norm(u.Course + Math.Max(-3 * step, Math.Min(3 * step, d))); }
                    }
                    u._geoPosition = u._geoPosition.GeoOffsetByDistanceOnHeading((float)(u.Knots * step / 3600), (float)u.Course);
                }
                foreach (var t in u._currentEngageTasks.ToList())
                {
                    if (now < t.Next) continue;
                    var r = TacticalPicture.Shot(u, new Vehicle { Object = t.Target }, t.Ammo);
                    if (!r.InRange) continue;
                    u.Ammo[t.Ammo]--; t.Left--; t.Next = now + 2;
                    shots.Add(new Shot { From = u, To = t.Target, Fired = now, Hit = now + r.Flight, Nm = r.RangeNm });
                    if (t.Left == 0) u._currentEngageTasks.Remove(t);
                }
            }
            StrikePlanner.Tick(now);
        }
    }
    static double First(ObjectBase from, ObjectBase to) => shots.Where(s => s.From == from && s.To == to).Select(s => s.Hit).DefaultIfEmpty(double.NaN).Min();
    static void Start() { StrikePlanner.Tick(0); StrikePlanner.Do("Start"); }

    static void ReviewChecks()
    {
        // A pallet box shares its missiles over the plan's targets, but only a box the plan ordered.
        {
            New();
            var truck = Unit("truck", 0, 0, 0, 300, true, "long");
            var one = Enemy("one", 0, 100); var two = Enemy("two", 5, 100); var three = Enemy("three", 10, 100);
            Plan(one, truck); Plan(two, truck);
            Check(StrikePlanner.Targets(truck, "long", one) == null, "before its order the plan has no say in a drop by hand");
            Start();
            Run(300, () => shots.Count == 2);
            Check(StrikePlanner.Targets(truck, "long", one).SequenceEqual(new[] { one, two }), "a box of the plan may go for both targets");
            Check(StrikePlanner.Targets(truck, "long", three) == null && StrikePlanner.Targets(truck, "short", one) == null && StrikePlanner.Targets(one, "long", one) == null, "another target, weapon or aircraft is not the plan's");
            TacticalPicture.Seen.Remove(two); Run(2);
            Check(StrikePlanner.Targets(truck, "long", one).SequenceEqual(new[] { one }), "a target gone from the plot takes none");
        }
        New();
        var ship = Unit("ship", 0, 0, 0, 0, false, "long");
        var a = Enemy("a", 0, 100);
        var b = Enemy("b", 100, 0);
        Plan(a, ship);
        Plan(b, ship);
        Start();
        Run(60, () => ship._currentEngageTasks.Count == 2);
        Check(ship._currentEngageTasks.Count == 2, "both orders queued");
        ship._currentEngageTasks[1].Next += 30;
        Run(2);
        // One ship, one weapon, two targets (review of 1.2.19): one launch is one order's.
        Check(shots.Count == 1 && StrikePlanner.States == "Away Ordered" && StrikePlanner.Running, "one round away is one order done, the other still waits");
        StrikePlanner.Do("Stop"); Run(2);
        Check(ship._currentEngageTasks.Count == 0 && StrikePlanner.States == "Away NotFired", "Stop takes the waiting order back");
        Run(120); Check(shots.Count == 1, "and it does not fire afterwards");
        // Both launches in the same moment: each order has its round.
        New();
        ship = Unit("ship", 0, 0, 0, 0, false, "long");
        Plan(Enemy("a", 0, 100), ship); Plan(Enemy("b", 100, 0), ship);
        Start();
        Run(120, () => !StrikePlanner.Running);
        Check(shots.Count == 2 && StrikePlanner.States == "Away Away" && !StrikePlanner.Running, "two rounds away finish both orders");

        New();
        var jet = Unit("jet", 0, 0, 0, 450, true, "short");
        jet.Round._ap.Guide = AmmunitionParameters.GuidanceType.LaserHoming;
        var enemy = Enemy("enemy", 0, 200);
        Plan(enemy, jet);
        Start();
        Run(3000, () => shots.Count == 1 && !StrikePlanner.Running);
        Check(shots.Count == 1 && StrikePlanner.Trips == 1, "guidance in progress");
        double hit = shots[0].Hit;
        var other = Unit("other", 0, 0, 0, 0, false, "long");
        StrikePlanner.Join(new[] { other });
        Run(1);
        // The next plan is begun while the aircraft still guides its bomb: it stays.
        Check(StrikePlanner.Trips == 1 && GameTime.missionElapsedTime < hit - 2 && jet.Route.FirstOrDefault()?.wpName == "strike", "an aircraft guiding its weapon is not sent back by a change of the plan");
        StrikePlanner.ClearLines(); Run(1);
        Check(StrikePlanner.Trips == 1, "nor by Clear");
        Run(3000, () => StrikePlanner.Trips == 0);
        Check(StrikePlanner.Trips == 0 && GameTime.missionElapsedTime >= hit && GameTime.missionElapsedTime < hit + 30, "it goes back once the weapon has arrived");

        New();
        var group = Enumerable.Range(0, 24).Select(i => Unit("s" + i, 0, 0, 0, 0, false, "long")).ToArray();
        Plan(Enemy("e", 0, 200), group);
        StrikePlanner.Toggle(); // Join opened the window. Close the unarmed draft.
        Run(10);
        TacticalPicture.Asked = 0;
        Run(60);
        Check(TacticalPicture.Asked == 0, "a closed plan that was not started asks for no ranges: " + TacticalPicture.Asked);
        StrikePlanner.Toggle(); Run(6);
        Check(TacticalPicture.Asked >= 24, "rescanned after reopening");
        New(); ship = Unit("ship", 0, 0, 0, 0, false, "long");
        Plan(Enemy("x", 0, 120), ship); StrikePlanner.When(StrikeStart.Begin, 1050); Start(); StrikePlanner.Toggle();
        Run(120); Check(shots.Count == 1, "closed armed plan fired");
    }

    static void Main()
    {
        ShipAndAircraft(); Wingman(); Flight(); TwoTargets(); InTurn(); Stopped(); TakenOver(); TargetGone(); Guided(); NoTargetYet(); Drifts(); Fast(); BeginLater(); HitLater(); TooSoon(); Armed(); Moving();
        ReviewChecks();
        Troubles();
        Console.WriteLine("Strike planner's plan: " + checks + " checks passed in a stand-in world (hits together, launch points, set times, old routes and formations back, stop, player's own orders, one round for one order, the hold of a guiding aircraft, a closed plan at rest); not the game.");
    }

    // Owner, 1 January 2027: the planner says what is wrong with a strike or
    // its units, who it is, and what would mend it; in the game's log too.
    static void Troubles()
    {
        // An order the launcher holds: said on the line, then called out, and the reason stays when the unit gives up.
        New();
        var ship = Unit("ship", 0, 0, 0, 0, false, "long"); var enemy = Enemy("enemy", 0, 100);
        Plan(enemy, ship);
        Check(StrikePlanner.Troubles == "", "nothing wrong with a ship in range: " + StrikePlanner.Troubles);
        Start();
        Run(60, () => ship._currentEngageTasks.Count == 1);
        ship._currentEngageTasks[0].Next = 1e9; TacticalPicture.Launcher[ship] = "AligningLauncher";
        Run(20); Check(StrikePlanner.Troubles == "", "a launcher that is getting ready is no problem: " + StrikePlanner.Troubles);
        TacticalPicture.Launcher[ship] = "TargetIsNotInFiringArcs";
        Run(4); Check(StrikePlanner.Troubles == "", "a short hold is not said yet");
        Run(10); Check(StrikePlanner.Troubles == "ship, long: ordered, but the target is outside the launcher's arc. Turn the unit so that the launcher bears." && !StrikePlanner.Grave, "a held order names the unit, the reason and the remedy: " + StrikePlanner.Troubles);
        Check(TacticalPicture.Told.Count == 0, "no message for a short hold");
        Run(130); Check(TacticalPicture.Told.Count == 1 && TacticalPicture.Told[0].StartsWith("ship: Strike on enemy, long: ordered ") && TacticalPicture.Told[0].Contains("no round has gone: the target is outside the launcher's arc. Turn the unit") && StrikePlanner.Grave && StrikePlanner.Running, "after two minutes the game's log has it: " + string.Join(" / ", TacticalPicture.Told));
        ship._currentEngageTasks.Clear(); TacticalPicture.Launcher.Clear();
        Run(120, () => !StrikePlanner.Running);
        Check(StrikePlanner.States == "NotFired" && StrikePlanner.Troubles == "ship, long: not fired, the target is outside the launcher's arc. Turn the unit so that the launcher bears.", "a line that did not fire says why: " + StrikePlanner.Troubles);
        Check(TacticalPicture.Told.Count == 1, "and the log is told once only");

        // An aircraft above its weapon's release height: warned of in the plan, named while it holds, quiet once it has dropped.
        New();
        var jet = Unit("jet", 0, 0, 0, 450, true, "short"); enemy = Enemy("enemy", 0, 40);
        TacticalPicture.Height[jet] = 35000;
        Plan(enemy, jet);
        Check(StrikePlanner.Troubles == "jet, short: it is above the weapon's release height (30,000 ft): bring it down before its order, or it may not release." && !StrikePlanner.Grave, "height warned of while planning: " + StrikePlanner.Troubles);
        Start();
        Run(60, () => jet._currentEngageTasks.Count == 1);
        jet._currentEngageTasks[0].Next = 1e9; TacticalPicture.Launcher[jet] = "LauncherTooHigh";
        Run(12); Check(StrikePlanner.Troubles == "jet, short: ordered, but it is too high to release (above 30,000 ft). Bring it below 30,000 ft.", "too high to release: " + StrikePlanner.Troubles);
        TacticalPicture.Height[jet] = 20000; TacticalPicture.Launcher.Clear(); jet._currentEngageTasks[0].Next = 0;
        Run(60, () => !StrikePlanner.Running);
        Check(shots.Count == 1 && StrikePlanner.States == "Away" && StrikePlanner.Troubles == "" && TacticalPicture.Told.Count == 0, "brought down, it drops and nothing is wrong: " + StrikePlanner.Troubles);

        // Left out at Start: said by name in the window; by the clock, in the game's log too.
        foreach (bool later in new[] { false, true })
        {
            New();
            ship = Unit("ship", 0, 0, 0, 0, false, "long"); var far = Unit("far", 0, -450, 0, 0, false, "long"); enemy = Enemy("enemy", 0, 100);
            Plan(enemy, ship); Plan(enemy, far);
            Check(StrikePlanner.Troubles == "far, long: 250 nm short. Move it nearer, or choose a weapon that carries farther." && StrikePlanner.Grave, "out of range while planning: " + StrikePlanner.Troubles);
            if (later) StrikePlanner.When(StrikeStart.Begin, 1600);
            Start();
            Run(2000, () => !StrikePlanner.Running && !StrikePlanner.Armed);
            Check(shots.Count == 1 && StrikePlanner.States == "Away LeftOut" && StrikePlanner.Troubles == "far, long: left out, 250 nm short. Move it nearer, or choose a weapon that carries farther.", "left out, with the reason: " + StrikePlanner.Troubles);
            Check(TacticalPicture.Told.Count == (later ? 1 : 0) && (!later || TacticalPicture.Told[0] == "far: Strike on enemy, long: left out, 250 nm short. Move it nearer, or choose a weapon that carries farther."), "the log hears of it only when the clock started the plan: " + string.Join(" / ", TacticalPicture.Told));
        }
        New();
        var lone = Unit("far", 0, -450, 0, 0, false, "long"); enemy = Enemy("enemy", 0, 100);
        Plan(enemy, lone); Start();
        Check(!StrikePlanner.Running && StrikePlanner.Message == "None of these units can take part now. far, long: 250 nm short. Move it nearer, or choose a weapon that carries farther.", "nothing can start, and why: " + StrikePlanner.Message);

        // A stopped line is the player's own doing.
        New();
        ship = Unit("ship", 0, 0, 0, 0, false, "long"); enemy = Enemy("enemy", 0, 100);
        Plan(enemy, ship); Start(); Run(3); StrikePlanner.Do("Stop"); Run(200);
        Check(StrikePlanner.Troubles == "" && TacticalPicture.Told.Count == 0, "Stop is no problem: " + StrikePlanner.Troubles);

        // The words.
        Check(!StrikeRules.Held("FirerateDelay", false, 0, 0, out _, out _) && !StrikeRules.Held("Launch", true, 0, 0, out _, out _) && !StrikeRules.Held("a state of a later game version", true, 0, 0, out _, out _), "steps of a launch and unknown words are no problem");
        foreach (string state in new[] { "LauncherTooHigh", "LauncherTooLow", "SpeedTooLow", "SpeedTooHigh", "TargetTooClose", "TargetTooFar", "TargetTooFarToOpenSystem", "MissileCanNotReachTarget", "NoLOSToTarget", "TargetIsBeyondFCRHorizon", "TargetIsNotDetectableByFCR", "TargetIsNotDetectableBySearchSensor", "LaserCantPaintTarget", "TVSeekerCantSeeTarget", "NotInRearAspect", "TargetIsNotInFiringArcs", "TargetIsNotInVerticalArc", "Offline" })
            foreach (bool air in new[] { false, true })
                Check(StrikeRules.Held(state, air, 500, 30000, out string why, out string fix) && why.Length > 10 && fix.EndsWith("."), state + " has a reason and a remedy");
        Check(StrikeRules.Heights(25000, 500, 40000, 6076, 25000).Contains("too high for the weapon's seeker") && StrikeRules.Heights(25000, 500, 40000, 6076, 25000).Contains("5,500 ft"), "a guided bomb too high for its seeker: " + StrikeRules.Heights(25000, 500, 40000, 6076, 25000));
        Check(StrikeRules.Heights(3000, 500, 40000, 6076, 3000) == "" && StrikeRules.Heights(double.NaN, 500, 40000, 0, 0) == "" && StrikeRules.Heights(200, 500, 40000, 0, 200).Contains("below"), "heights within bounds say nothing");
        foreach (string issue in new[] { StrikeRules.TooClose, StrikeRules.BehindLand, StrikeRules.NoGuidance, "41" + StrikeRules.Short, StrikeRules.NoFuel, StrikeRules.NoRounds, StrikeRules.Landed, StrikeRules.TargetUnseen, StrikeRules.GivenUp, "41" + StrikeRules.Short + ", " + StrikeRules.Landing, "41" + StrikeRules.Short + ", " + StrikeRules.Refuelling, "41" + StrikeRules.Short + ", " + StrikeRules.NoOrders })
            Check(StrikeRules.Advice(issue, true).EndsWith(".") && StrikeRules.Advice(issue, false).EndsWith("."), "advice for: " + issue);
        Check(StrikeRules.Advice("", true) == "" && StrikeRules.Advice(StrikeRules.Stopped, false) == "", "nothing to advise where nothing is wrong");
    }

    static void ShipAndAircraft()
    {
        foreach (double knots in new[] { 0.0, 30 }) foreach (double course in new[] { 0.0, 180 })
        {
            New();
            var ship = Unit("ship", 0, 0, 90, 20, false, "long"); var jet = Unit("jet", -40, -60, course, 450, true, "short");
            jet.Route.Add(new WaypointData { _geoposition = new GeoPosition { _latitude = -60, _longitude = 200 }, wpName = "patrol" });
            var enemy = Enemy("enemy", 20, 180, 90, knots);
            StrikePlanner.Plan(enemy); StrikePlanner.Join(new[] { ship, jet }); Start();
            Check(StrikePlanner.Running, "runs");
            Run(4000, () => !StrikePlanner.Running && StrikePlanner.Trips == 0);
            double a = First(ship, enemy), b = First(jet, enemy);
            Check(Math.Abs(a - b) < 8, "ship and aircraft hit together, " + (a - b) + " s apart, target at " + knots + " kt");
            Check(shots.Single(s => s.From == jet).Nm > 60 * 0.6, "fired from its launch point, not over the target: " + shots.Single(s => s.From == jet).Nm + " nm, course " + course);
            Check(jet.Route.Count == 1 && jet.Route[0].wpName == "patrol", "back on its old route");
            Check(StrikePlanner.Message == "All orders carried out.", "all done");
            Check(TacticalPicture.Asked < 1500, "questions to the game: " + TacticalPicture.Asked);
            TacticalPicture.Asked = 0;
        }
    }

    static UnitFormation Together(params ObjectBase[] u) { var f = new UnitFormation(); foreach (var x in u) { f.Stations.Add(new Station { UnitObject = x }); x.Formation = f; } return f; }

    // A wingman is sent alone and takes its station again.
    static void Wingman()
    {
        New();
        var lead = Unit("lead", 0, 0, 90, 450, true, "short"); var wing = Unit("wing", 1, 0, 90, 450, true, "short");
        var f = Together(lead, wing); var enemy = Enemy("enemy", 0, 150);
        StrikePlanner.Plan(enemy); StrikePlanner.Join(new[] { wing }); Start();
        Run(60); Check(!wing.FollowingFormation && wing.Route.Count == 1 && lead.Route.Count == 0, "the wingman goes alone");
        Run(3000, () => StrikePlanner.Trips == 0 && !StrikePlanner.Running);
        Check(shots.Count == 1 && wing.FollowingFormation && f.Returned == 1, "fired and back in formation");
    }

    // The whole flight goes with its leader: one waypoint, all fire, then home.
    static void Flight()
    {
        New();
        var u = Enumerable.Range(0, 4).Select(i => Unit("jet" + i, i, 0, 90, 450, true, "short")).ToArray();
        var f = Together(u); var enemy = Enemy("enemy", 0, 150);
        StrikePlanner.Plan(enemy); StrikePlanner.Join(u); Start();
        Run(60); Check(u[0].Route.Count == 1 && u.Skip(1).All(x => x.Route.Count == 0 && x.FollowingFormation), "the leader's waypoint serves all");
        Run(3000, () => StrikePlanner.Trips == 0 && !StrikePlanner.Running);
        Check(shots.Select(s => s.From).Distinct().Count() == 4, "all fired: " + shots.Count);
        Check(shots.Max(s => s.Hit) - shots.Min(s => s.Hit) < 10, "together");
        Check(shots.All(s => s.Nm > 36), "from the launch point: " + shots.Min(s => s.Nm)); Check(u[0].Route.Count == 1 && u[0].Route[0].wpName == "wp", "the leader turns back to where it was");
    }

    static void TwoTargets()
    {
        foreach (bool once in new[] { true, false })
        {
            New(); StrikePlanner.Order(false, once);
            var ship = Unit("ship", 0, 0, 0, 0, false, "long"); var sub = Unit("sub", 0, 100, 0, 0, false, "long"); var jet = Unit("jet", 0, 0, 0, 450, true, "short");
            Enemy("a", 0, 200); Enemy("b", 60, 200); var a = world[3]; var b = world[4];
            StrikePlanner.Plan(a); StrikePlanner.Join(new[] { ship, jet }); StrikePlanner.Tick(0);
            StrikePlanner.Plan(b); StrikePlanner.Join(new[] { sub, jet }); Start();
            StrikePlanner.Rounds(ship, 1);
            Run(6000, () => StrikePlanner.Trips == 0 && !StrikePlanner.Running);
            Check(shots.Count(s => s.From == ship) == 2, "two rounds from the ship");
            Check(!double.IsNaN(First(jet, a)) && !double.IsNaN(First(jet, b)), "one aircraft, two targets: " + shots.Count);
            if (once) Check(Math.Abs(First(ship, a) - First(sub, b)) < 5, "both targets at once"); else Check(First(sub, b) < First(ship, a) + 400, "each as soon as it can be");
        }
    }

    static void InTurn()
    {
        New(); StrikePlanner.Order(true, true);
        var u = Enumerable.Range(0, 3).Select(i => Unit("ship" + i, 0, i * 40, 0, 0, false, "long")).ToArray(); var enemy = Enemy("enemy", 0, 200);
        StrikePlanner.Plan(enemy); StrikePlanner.Join(u); Start(); Run(3000, () => !StrikePlanner.Running);
        for (int i = 1; i < 3; i++) Check(Math.Abs(First(u[i], enemy) - First(u[i - 1], enemy) - 10) < 3, "ten seconds apart");
    }

    static void Stopped()
    {
        New();
        var jet = Unit("jet", 0, 0, 0, 450, true, "short"); jet.Route.Add(new WaypointData { _geoposition = new GeoPosition { _longitude = 300 }, wpName = "patrol" }); var enemy = Enemy("enemy", 0, 200);
        StrikePlanner.Plan(enemy); StrikePlanner.Join(new[] { jet }); Start(); Run(120);
        Check(jet.Route.Single().wpName == "strike", "on its way");
        StrikePlanner.Do("Stop"); Run(5); Check(jet.Route.Single().wpName == "patrol" && StrikePlanner.Trips == 0, "old route after Stop"); Run(2000); Check(shots.Count == 0, "nothing fired");
    }

    static void TakenOver()
    {
        New();
        var jet = Unit("jet", 0, 0, 90, 450, true, "short"); var enemy = Enemy("enemy", 0, 200);
        StrikePlanner.Plan(enemy); StrikePlanner.Join(new[] { jet }); Start(); Run(120); Check(jet.Route.Single().wpName == "strike", "on its way");
        jet.Route.Clear(); jet.Route.Add(new WaypointData { _geoposition = new GeoPosition { _longitude = -300 }, wpName = "wp" });
        Run(3000, () => !StrikePlanner.Running && StrikePlanner.Trips == 0);
        Check(!StrikePlanner.Running && shots.Count == 0 && jet.Route.Count == 1 && jet.Route[0]._geoposition._longitude == -300, "the player's own route stays");
    }

    static void TargetGone()
    {
        New();
        var jet = Unit("jet", 0, 0, 0, 450, true, "short"); jet.Route.Add(new WaypointData { _geoposition = new GeoPosition { _longitude = 300 }, wpName = "patrol" }); var enemy = Enemy("enemy", 0, 200);
        StrikePlanner.Plan(enemy); StrikePlanner.Join(new[] { jet }); Start(); Run(120); enemy.Dead = true; Run(10);
        Check(!StrikePlanner.Running && jet.Route.Single().wpName == "patrol" && shots.Count == 0, "target gone, aircraft back");
        jet.Dead = true; Run(10);
    }

    // A weapon that its aircraft has to guide keeps it there until the hit.
    static void Guided()
    {
        New();
        var jet = Unit("jet", 0, 0, 0, 450, true, "short"); jet.Round._ap.Guide = AmmunitionParameters.GuidanceType.LaserHoming; var enemy = Enemy("enemy", 0, 200);
        StrikePlanner.Plan(enemy); StrikePlanner.Join(new[] { jet }); Start(); Run(3000, () => StrikePlanner.Trips == 0 && !StrikePlanner.Running);
        Check(shots.Count == 1 && GameTime.missionElapsedTime >= shots[0].Hit - 2, "turned back only after the hit");
    }

    static void NoTargetYet()
    {
        New();
        var ship = Unit("ship", 0, 0, 0, 0, false, "long"); var enemy = Enemy("enemy", 0, 200);
        StrikePlanner.Join(new[] { ship }); StrikePlanner.Tick(0); Check(StrikePlanner.Message.StartsWith("ship will join") && StrikePlanner.States == "", "waits for a target");
        StrikePlanner.Plan(enemy); StrikePlanner.Tick(0); Check(StrikePlanner.States == "Planned", "joins once there is one");
        StrikePlanner.Join(new[] { ship }); StrikePlanner.Tick(0); Check(StrikePlanner.States == "Planned" && StrikePlanner.Message.Contains("already"), "once only");
    }

    // In range at the start, out of it by the time it should fire: it comes back.
    static void Drifts()
    {
        New();
        var far = Unit("ship", 0, -90, 0, 0, false, "long"); var jet = Unit("jet", 0, 150, 180, 450, true, "short"); var enemy = Enemy("enemy", 0, 200);
        StrikePlanner.Plan(enemy); StrikePlanner.Join(new[] { far, jet }); Start(); Run(5000, () => StrikePlanner.Trips == 0 && !StrikePlanner.Running);
        Check(shots.Count == 2 && Math.Abs(First(far, enemy) - First(jet, enemy)) < 60, "came back in time, " + (First(jet, enemy) - First(far, enemy)) + " s apart");
    }

    static void Plan(ObjectBase enemy, params ObjectBase[] units) { StrikePlanner.Plan(enemy); StrikePlanner.Join(units); StrikePlanner.Tick(0); }

    // The first order goes out at the set time, and all still arrive together.
    static void BeginLater()
    {
        New();
        var ship = Unit("ship", 0, 0, 0, 0, false, "long"); var other = Unit("other", 0, 100, 0, 0, false, "long"); var enemy = Enemy("enemy", 0, 200);
        Plan(enemy, ship, other); StrikePlanner.When(StrikeStart.Begin, 2800); Start();
        Check(StrikePlanner.Armed && !StrikePlanner.Running, "waits for its time");
        Run(1700); Check(shots.Count == 0 && ship._currentEngageTasks.Count == 0 && StrikePlanner.Armed, "nothing before its time");
        Run(6000, () => !StrikePlanner.Running && !StrikePlanner.Armed);
        Check(shots.Count == 2 && Math.Abs(shots.Min(s => s.Fired) - 2801) < 3, "first shot at the set time: " + shots.Min(s => s.Fired));
        Check(Math.Abs(First(ship, enemy) - First(other, enemy)) < 5, "together");
    }

    // The hit comes at the set time, the aircraft leaves for it by itself.
    static void HitLater()
    {
        foreach (double knots in new[] { 0.0, 25 }) foreach (double by in new[] { 0.5, 2 })
        {
            New(); step = by;
            var ship = Unit("ship", 0, 0, 0, 0, false, "long"); var jet = Unit("jet", -40, -60, 90, 450, true, "short");
            jet.Route.Add(new WaypointData { _geoposition = new GeoPosition { _longitude = 2000, _latitude = -60 }, wpName = "patrol" });
            var enemy = Enemy("enemy", 20, 180, 90, knots);
            Plan(enemy, ship, jet); StrikePlanner.When(StrikeStart.Hit, 5000); Start();
            Check(StrikePlanner.Armed, "waits"); Run(300); Check(StrikePlanner.Armed && jet.Route.Single().wpName == "patrol", "the aircraft flies on until it has to leave");
            Run(9000, () => !StrikePlanner.Running && !StrikePlanner.Armed && StrikePlanner.Trips == 0);
            Check(shots.Count == 2 && Math.Abs(First(ship, enemy) - 5000) < 12 && Math.Abs(First(jet, enemy) - 5000) < 30, "hits at the set time: ship " + First(ship, enemy) + ", aircraft " + First(jet, enemy) + ", target " + knots + " kt, step " + by);
            Check(jet.Route.Single().wpName == "patrol", "and goes back to its route");
        }
    }

    // A set time that cannot be met, or has passed: it begins at once.
    static void TooSoon()
    {
        New();
        var ship = Unit("ship", 0, 0, 0, 0, false, "long"); var enemy = Enemy("enemy", 0, 200);
        Plan(enemy, ship); StrikePlanner.When(StrikeStart.Hit, 1300); Start(); Run(3); Check(shots.Count == 1 && shots[0].Fired < 1004, "begins at once");
        New(); ship = Unit("ship", 0, 0, 0, 0, false, "long"); enemy = Enemy("enemy", 0, 200);
        Plan(enemy, ship); StrikePlanner.When(StrikeStart.Begin, 900); Start(); Check(StrikePlanner.Running && !StrikePlanner.Armed, "the time has passed");
    }

    // While it waits the plan can be changed: another unit, one out, stopped.
    static void Armed()
    {
        New();
        var ship = Unit("ship", 0, 0, 0, 0, false, "long"); var other = Unit("other", 0, 100, 0, 0, false, "long"); var far = Unit("far", 0, -110, 0, 40, false, "long"); var enemy = Enemy("enemy", 0, 200);
        Plan(enemy, ship); Check(StrikePlanner.Has(ship) && !StrikePlanner.Has(other), "in the plan, so off the list");
        StrikePlanner.When(StrikeStart.Begin, 3000); Start(); Run(60);
        StrikePlanner.Join(new[] { other, far }); Run(1); Check(StrikePlanner.Armed && StrikePlanner.Has(other) && StrikePlanner.States == "Planned Planned Planned", "added while it waits");
        StrikePlanner.Out(ship); Check(!StrikePlanner.Has(ship) && StrikePlanner.Armed, "taken out, so back on the list");
        Run(8000, () => !StrikePlanner.Running && !StrikePlanner.Armed);
        Check(shots.Count == 2 && shots.All(s => s.From != ship) && !double.IsNaN(First(far, enemy)), "the one that came into range meanwhile fires too");
        New(); ship = Unit("ship", 0, 0, 0, 0, false, "long"); enemy = Enemy("enemy", 0, 200);
        Plan(enemy, ship); StrikePlanner.When(StrikeStart.Begin, 2000); Start(); StrikePlanner.Do("Stop"); Run(3000); Check(shots.Count == 0 && StrikePlanner.States == "Planned" && !StrikePlanner.Armed, "stopped, plan kept");
        Start(); Check(StrikePlanner.Running, "Start after the time goes at once");
        New(); ship = Unit("ship", 0, 0, 0, 0, false, "long"); enemy = Enemy("enemy", 0, 200);
        Plan(enemy, ship); StrikePlanner.When(StrikeStart.Begin, 2000); Start(); enemy.Dead = true; Run(5); Check(!StrikePlanner.Armed && StrikePlanner.Message.Contains("gone") && StrikePlanner.Message.Contains("stopped"), "target gone while it waits");
    }

    // The proposed times lie on whole minutes and can be met.
    static void Moving()
    {
        New(1007);
        var ship = Unit("ship", 0, 0, 0, 0, false, "long"); var enemy = Enemy("enemy", 0, 200);
        StrikePlanner.When(StrikeStart.Begin); Check(StrikePlanner.SetAt == 1320, "five minutes on, whole minute: " + StrikePlanner.SetAt);
        StrikePlanner.Move(10); Check(StrikePlanner.SetAt == 1920, "ten later"); StrikePlanner.Move(-60); Check(StrikePlanner.SetAt == 1020, "not in the past");
        Plan(enemy, ship); StrikePlanner.When(StrikeStart.Hit); Check(StrikePlanner.SetAt % 60 == 0 && StrikePlanner.Arrival == StrikePlanner.SetAt, "a hit that can be met");
        StrikePlanner.When(StrikeStart.Now); Check(StrikePlanner.Arrival < 1007 + 5 + 1441, "back to now");
    }

    // Time warp: two seconds of the mission a frame.
    static void Fast()
    {
        New(); step = 2;
        var ship = Unit("ship", 0, 0, 0, 0, false, "long"); var jet = Unit("jet", 0, 0, 0, 450, true, "short"); var enemy = Enemy("enemy", 0, 200);
        StrikePlanner.Plan(enemy); StrikePlanner.Join(new[] { ship, jet }); Start(); Run(5000, () => StrikePlanner.Trips == 0 && !StrikePlanner.Running);
        Check(shots.Count == 2 && Math.Abs(First(ship, enemy) - First(jet, enemy)) < 12, "together under time warp");
    }
}
