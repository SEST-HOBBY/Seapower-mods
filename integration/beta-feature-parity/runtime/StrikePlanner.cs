using System;
using System.Collections.Generic;
using System.Linq;
using SeaPower;

namespace Sest.RuntimeFixes;

// MNO's strike planner: rounds from several of the player's units timed to
// arrive at one or more contacts together, or one after another. The player
// picks the contacts and the shooters; the planner works out each flight time,
// waits and then gives each unit the game's ordinary engage order, the same one
// the attack menu gives (ObjectBase.InsertEngageTask). An aircraft that is too
// far away gets an ordinary waypoint first (owner, 30 Dec 2026), and its old
// route or formation back once its rounds are gone. Aircraft on deck are shown;
// launching them stays with the player. Times are the mission's
// (StrikeRules.cs), so a pause or a faster clock keeps the plan.
// This file is the plan and its orders; StrikePlannerView.cs is the window.
internal static partial class StrikePlanner
{
    private const double OfferPause = 5, LookPause = 5, HomePause = 5;
    private const int MaxAims = 6, LooksATime = 4;

    // One contact of the plan.
    private sealed class Aim
    {
        internal ObjectBase Object;
        internal string Name = "", Motion = "";
        internal double Arrival = double.NaN;
        internal bool Gone;
    }

    // One unit's rounds of one weapon at one contact.
    private sealed class Leg
    {
        internal ObjectBase Shooter;
        internal Aim Aim;
        internal string AmmoId, Weapon, Class = "", Issue = "";
        internal int Shots = 1, Rounds, Before, Fired;
        internal double GoneSince = double.NaN;
        // What may stop it although it is in range; what its launcher says of an
        // order it holds (the game's word, null = nothing in the way), since
        // when, and the last such reason in plain words with what to do.
        internal string Caution = "", Hold, Why = "", Fix = "";
        internal double HeldFrom = double.NaN, OrderedAt = double.NaN;
        internal bool Told;             // the game's message log has its failure
        // Flight: the weapon's. Need: all it takes from now, the way to the launch point too.
        internal double Flight = double.NaN, Need = double.NaN, Hit = double.NaN, HeldSince = double.NaN, NextLook, DoneAt = double.NaN, LateBy;
        internal EngageTask Task;
        internal StrikeState State;
        internal bool InRange, CanFly, Flies;           // Flies: it was too far away at the start
        internal StrikeRules.Leg Way;
        internal double Reach, Range, Bearing;
        internal double OrderAt => Hit - Flight;
        internal double DepartAt => InRange || !CanFly ? double.NaN : Hit - Need;
        internal bool Ready => (InRange || CanFly) && Rounds > 0 && !double.IsNaN(Need);
        internal bool Open => State == StrikeState.Waiting || State == StrikeState.Flying;
    }

    private enum Course { In, Abeam, Nose }

    // An aircraft sent to a launch point, and what it did before.
    private sealed class Trip
    {
        internal ObjectBase Unit;
        internal UnitFormation Formation;
        internal GeoPosition Home;
        internal List<WaypointData> Route;
        internal GeoPosition Point;
        internal bool Sent;
        internal Course Course;
        internal Leg For;
        internal bool Theirs;           // the player gave it other orders since
        // Until when a weapon it fired still needs it (one it guides: until the hit).
        // Kept here and not read off the plan's lines: the player may take a line
        // out, clear the plan or begin the next one while the weapon is in flight.
        internal double Until = double.NegativeInfinity;
    }

    private static bool open, running, inTurn, atOnce = true, dirty;
    // Armed: Start was pressed for a later time. The plan can still be changed;
    // it runs once the time of its first order has come.
    private static bool armed;
    private static StrikeStart timing;
    private static double setAt;        // the set time of the first order or of the hit
    private static double spacing = 10, nextCheck, nextOffer;
    private static readonly List<Aim> aims = new List<Aim>();
    private static Aim aim;             // the one the unit list answers for
    private static readonly List<Leg> legs = new List<Leg>();
    private static readonly List<Trip> trips = new List<Trip>();
    private static readonly List<ObjectBase> wanted = new List<ObjectBase>();       // chosen before any contact was
    private static string message = "";
    private static Action asked;

    internal static bool IsOpen => open;
    internal static void Toggle() { open = !open; dirty = true; if (open && aims.Count == 0 && ContactsWindow.Chosen != null) Target(ContactsWindow.Chosen); }

    // From the contacts window's button and the right-click menus. Orders wait
    // for the next Tick like every click.
    internal static void Plan(ObjectBase contact) => asked += () => { Show(); Target(contact); };
    internal static void Join(IEnumerable<ObjectBase> units) { var all = units.ToList(); asked += () => { Show(); Enlist(all); }; }
    private static void Show() { open = true; dirty = true; }

    internal static void Reset()
    {
        open = running = armed = false; timing = StrikeStart.Now; aim = null; aims.Clear(); legs.Clear(); trips.Clear(); wanted.Clear(); asked = null; message = ""; nextCheck = 0;
        Forget();
        window.Close();
    }

    private static double Mission => GameTime.missionElapsedTime;
    private static string NameOf(ObjectBase u) => u == null ? "lost unit" : u.DisplayNameShort;

    private static void Say(string text) { message = text; dirty = true; }

    // ---- The contacts.

    private static void Target(ObjectBase contact)
    {
        dirty = true;
        var v = TacticalPicture.Contact(contact);
        if (v == null) { Say("Select a contact on the map or in the contacts window first."); return; }
        var known = aims.FirstOrDefault(a => ReferenceEquals(a.Object, contact));
        if (known == null)
        {
            if (running) { Say("Stop the running plan before adding a target."); return; }
            if (aims.Count >= MaxAims) { Say("A plan holds " + MaxAims + " targets."); return; }
            aims.Add(known = new Aim { Object = contact });
            Describe(known, v);
        }
        Choose(known);
        message = "";
        if (wanted.Count > 0) { var units = wanted.ToList(); wanted.Clear(); Enlist(units); }
    }

    private static void Choose(Aim a)
    {
        if (ReferenceEquals(aim, a)) return;
        aim = a;
        Forget();
        dirty = true;
    }

    private static void Drop(Aim a)
    {
        if (running) { Say("Stop the running plan before taking a target out."); return; }
        legs.RemoveAll(l => ReferenceEquals(l.Aim, a));
        aims.Remove(a);
        if (ReferenceEquals(aim, a)) { aim = null; Choose(aims.FirstOrDefault()); Forget(); }
        message = "";
        dirty = true;
    }

    private static void Describe(Aim a, Vehicle v)
    {
        a.Name = TacticalPicture.Label(v);
        TacticalPicture.Motion(v, out double nm, out double knots);
        a.Motion = (double.IsNaN(nm) ? "" : TacticalRules.Range(nm) + " nm, ") + knots.ToString("0") + " kt";
    }

    // ---- The shooters.

    // The rounds of this weapon that no other line of the plan has.
    private static int Free(ObjectBase u, string ammoId, Leg but = null) =>
        u.getAmmunitionAmountByName(ammoId) - legs.Where(l => !ReferenceEquals(l, but) && ReferenceEquals(l.Shooter, u) && l.AmmoId == ammoId && !StrikeRules.Done(l.State)).Sum(l => l.Shots);

    private static bool Planned(ObjectBase u, string ammoId) => legs.Any(l => ReferenceEquals(l.Aim, aim) && ReferenceEquals(l.Shooter, u) && l.AmmoId == ammoId && !StrikeRules.Done(l.State));

    // In the plan for the chosen target, with whatever weapon.
    private static bool Inside(ObjectBase u) => aim == null ? wanted.Contains(u) : legs.Any(l => ReferenceEquals(l.Aim, aim) && ReferenceEquals(l.Shooter, u) && !StrikeRules.Done(l.State));

    private static int Taken(ObjectBase u, string ammoId) => legs.Where(l => ReferenceEquals(l.Shooter, u) && l.AmmoId == ammoId && !StrikeRules.Done(l.State)).Sum(l => l.Shots);

    private static bool Add(ReachRow r)
    {
        if (running || aim == null || r?.Shooter == null || !TacticalPicture.Armed(r.Shooter) || !TacticalPicture.Placed(r.Shooter)) return false;
        legs.RemoveAll(l => StrikeRules.Done(l.State));      // an earlier plan's
        if (Planned(r.Shooter, r.AmmoId) || Free(r.Shooter, r.AmmoId) <= 0) return false;
        var leg = new Leg { Shooter = r.Shooter, Aim = aim, AmmoId = r.AmmoId, Weapon = r.Weapon, Class = r.Shooter.ClassNameShort ?? "" };
        Take(leg, r);
        // Beside the others of its kind at this target, so that a line stays together.
        int at = legs.FindLastIndex(l => Alike(l, leg));
        if (at < 0) legs.Add(leg); else legs.Insert(at + 1, leg);
        Schedule(Mission);
        message = "";
        dirty = true;
        return true;
    }

    // Lines of the plan that read as one: aircraft of a type with one weapon at one target.
    private static bool Alike(Leg a, Leg b) => ReferenceEquals(a.Aim, b.Aim) && a.AmmoId == b.AmmoId && a.Class == b.Class && a.Shooter != null && b.Shooter != null && a.Shooter.IsAirUnit && b.Shooter.IsAirUnit;

    // The player named the units himself: each with the weapon that suits best.
    private static void Enlist(List<ObjectBase> units)
    {
        units = units.Where(TacticalPicture.Armed).Distinct().ToList();
        if (units.Count == 0) { Say("Select one of your own armed units first."); return; }
        string who = units.Count == 1 ? NameOf(units[0]) : units.Count + " units";
        if (running) { Say("Stop the running plan before adding units."); return; }
        if (aim == null)
        {
            foreach (var u in units) if (!wanted.Contains(u)) wanted.Add(u);
            Say(who + " will join once you choose a target: select a contact, then press + Add selected contact.");
            return;
        }
        var v = TacticalPicture.Contact(aim.Object);
        if (v == null) return;
        int added = 0;
        string why = "";
        foreach (var u in units)
        {
            if (!TacticalPicture.Placed(u)) { why = NameOf(u) + " is on deck: launch it first."; continue; }
            var rows = TacticalPicture.Reach(u, v);
            var best = rows.FirstOrDefault(r => r.InRange) ?? rows.FirstOrDefault(r => r.CanFly) ?? rows.FirstOrDefault();
            if (best == null) why = NameOf(u) + " has no weapon for this target.";
            else if (Add(best)) added++;
            else why = NameOf(u) + " is in the plan already.";
        }
        if (added < units.Count) Say((added > 0 ? added + " of " + units.Count + " added. " : "") + why);
    }

    private static void Take(Leg l, ReachRow r)
    {
        l.InRange = r.InRange; l.CanFly = r.CanFly; l.Way = r.Way; l.Reach = r.FlyNm; l.Range = r.RangeNm; l.Bearing = r.Bearing; l.Rounds = r.Rounds;
        l.Issue = r.NoFuel ? StrikeRules.NoFuel : r.Issue;
        l.Caution = r.Caution ?? "";
        if (r.InRange) { l.Flight = l.Need = r.Flight; }
        else if (r.CanFly) { l.Flight = r.FlyFlight; l.Need = StrikeRules.Need(r.Way.Seconds, r.FlyFlight); }
        else l.Need = double.NaN;
    }

    // When this line next has something to do.
    private static double Next(Leg l) => l.State == StrikeState.Flying || double.IsNaN(l.DepartAt) ? l.OrderAt : Math.Min(l.OrderAt, l.DepartAt);

    private static void Look(Leg l)
    {
        l.NextLook = Mission + (l.Open ? Math.Max(0.5, Math.Min(LookPause, (Next(l) - Mission) / 4)) : LookPause);
        var v = TacticalPicture.Contact(l.Aim.Object);
        if (v == null) return;
        if (!TacticalPicture.Ours(l.Shooter)) { l.State = StrikeState.NotFired; l.Issue = StrikeRules.Lost; l.Need = double.NaN; l.InRange = l.CanFly = false; return; }
        var r = TacticalPicture.Placed(l.Shooter) ? TacticalPicture.Shot(l.Shooter, v, l.AmmoId) : null;
        if (r != null) { Take(l, r); return; }
        l.InRange = l.CanFly = false;
        l.Need = double.NaN;
        l.Caution = "";
        if (TacticalPicture.Placed(l.Shooter)) { l.Rounds = 0; l.Issue = StrikeRules.NoRounds; }
        else l.Issue = StrikeRules.Landed;
    }

    // ---- The clock.

    internal static void Tick(double now)
    {
        var ask = asked;
        asked = null;
        ask?.Invoke();
        // A running plan goes on with the window closed.
        if ((aims.Count > 0 || trips.Count > 0 || armed) && (Mission >= nextCheck || Mission < nextCheck - 5))
        {
            nextCheck = Mission + 0.5;
            Check();
        }
        if (!window.Tick(open, now)) return;
        StepUnits(now);
        View(now);
    }

    private static void Check()
    {
        foreach (var a in aims.ToList())
        {
            var v = TacticalPicture.Contact(a.Object);
            if (v != null) { Describe(a, v); continue; }
            if (a.Gone) continue;
            a.Gone = true;
            bool left = false;
            foreach (var l in legs.Where(l => ReferenceEquals(l.Aim, a))) { Follow(l); if (l.Open) { l.State = StrikeState.NotFired; l.Issue = StrikeRules.TargetGone; l.Told = true; left = true; } }
            Say(a.Name + " is gone from the plot." + (left ? " The orders still to come for it were not given." : ""));
            if (left && running) TacticalPicture.Tell(null, "Strike planner: " + a.Name + " is gone from the plot. The orders still to come for it were not given.");
            if (running) continue;
            legs.RemoveAll(l => ReferenceEquals(l.Aim, a));
            aims.Remove(a);
            if (ReferenceEquals(aim, a)) { aim = null; Choose(aims.FirstOrDefault()); Forget(); }
        }
        int looks = 0;
        foreach (var l in legs)
        {
            Follow(l);
            if (l.State != StrikeState.Planned && !l.Open) continue;
            // A plan that is neither shown nor started asks the game nothing; its
            // lines are looked at again when the window opens (review of 1.2.19:
            // 24 units cost 288 range answers a minute with the window closed).
            if (!open && !armed && !running && l.State == StrikeState.Planned) continue;
            if (Mission < l.NextLook && l.NextLook <= Mission + 2 * LookPause) continue;
            // An answer costs the game a flight simulation, so a few at a time; what is due now goes ahead.
            if (l.Open && Mission >= Next(l) - 1 || looks++ < LooksATime) Look(l);
        }
        if (running)
        {
            foreach (var l in legs) if (l.Open) Advance(l);
            foreach (var l in legs) if (double.IsNaN(l.DoneAt) && StrikeRules.Done(l.State)) { l.DoneAt = Mission; Keep(l); }
            if (legs.All(l => StrikeRules.Done(l.State)))
            {
                running = false;
                timing = StrikeStart.Now;
                foreach (var a in aims.Where(a => a.Gone).ToList()) aims.Remove(a);
                if (aim != null && aim.Gone) { aim = null; Choose(aims.FirstOrDefault()); }
                Say(legs.All(l => l.State == StrikeState.Away) ? "All orders carried out." : "Finished; some orders were not carried out.");
            }
        }
        else
        {
            Schedule(Mission);
            if (armed && legs.Count == 0) { armed = false; Say((message.Length > 0 ? message + " " : "") + "Nothing is left in the plan, so it was stopped."); }
            else if (armed && Due()) Launch();
        }
        foreach (var t in trips.ToList()) if (Over(t)) { trips.Remove(t); GoHome(t); }
        Report();
    }

    private static void Advance(Leg l)
    {
        if (l.InRange && l.Rounds > 0)
        {
            l.HeldSince = double.NaN;
            if (Mission >= l.OrderAt) Order(l);
            else if (l.State == StrikeState.Flying || l.Flies) { l.State = StrikeState.Flying; Hold(l); }
            return;
        }
        if (l.Rounds > 0 && l.CanFly && (l.State == StrikeState.Flying || Mission >= l.DepartAt))
        {
            if (l.State != StrikeState.Flying) { l.State = StrikeState.Flying; dirty = true; }
            Steer(l);
        }
        if (!(Mission >= l.OrderAt) && !double.IsNaN(l.OrderAt)) return;
        if (double.IsNaN(l.HeldSince)) l.HeldSince = Mission;
        if (Mission - l.HeldSince <= (l.State == StrikeState.Flying ? StrikeRules.FlyGrace : StrikeRules.RangeGrace)) return;
        l.State = l.Rounds <= 0 ? StrikeState.NotFired : StrikeState.OutOfRange;
        dirty = true;
    }

    // The game's own engage order, as its attack menu gives it.
    private static void Order(Leg l)
    {
        l.LateBy = Mission - l.OrderAt;
        l.Shots = Math.Min(l.Shots, l.Rounds);
        Count(l.Shooter, l.AmmoId);     // what has gone until now belongs to the orders before this one
        l.Before = l.Shooter.getAmmunitionAmountByName(l.AmmoId);
        l.Task = l.Shooter.InsertEngageTask(l.AmmoId, l.Aim.Object, UnityEngine.Vector3.zero, l.Shots, l.Shooter.GetEngagePriority(l.Aim.Object), false, false, false);
        l.GoneSince = l.HeldFrom = double.NaN;
        l.OrderedAt = Mission;
        l.Hold = null; l.Why = l.Fix = "";
        l.State = StrikeState.Ordered;
        dirty = true;
    }

    // The targets a pallet box that has just left this unit may share its
    // missiles over (PalletRelease.cs): the plan's. Null when no line of the
    // plan ordered it, so that a drop by hand is not taken for the plan's.
    internal static List<ObjectBase> Targets(ObjectBase shooter, string ammoId, ObjectBase aimed) =>
        legs.Any(l => ReferenceEquals(l.Shooter, shooter) && l.AmmoId == ammoId && ReferenceEquals(l.Aim.Object, aimed) && (l.State == StrikeState.Ordered || l.State == StrikeState.Firing || l.State == StrikeState.Away))
            ? aims.Where(a => !a.Gone).Select(a => a.Object).ToList() : null;

    private static void Follow(Leg l)
    {
        if (l.State != StrikeState.Ordered && l.State != StrikeState.Firing) return;
        if (!TacticalPicture.Alive(l.Shooter)) { l.State = l.Fired > 0 ? StrikeState.Away : StrikeState.NotFired; if (l.Fired == 0) l.Issue = StrikeRules.Lost; return; }
        Count(l.Shooter, l.AmmoId);
        bool queued = l.Shooter._currentEngageTasks.Contains(l.Task);
        if (queued && l.Fired < l.Shots) Listen(l);
        else if (l.Hold != null) { l.Hold = null; dirty = true; }
        // Seen in the game on 30 December 2026: the order leaves the unit's list
        // when the launch begins, a moment before the round is counted off.
        // "Not fired" is said only when no round has gone some time after that.
        if (queued || l.Fired > 0) l.GoneSince = double.NaN;
        else
        {
            if (double.IsNaN(l.GoneSince)) l.GoneSince = Mission;
            if (Mission - l.GoneSince <= StrikeRules.FireGrace) return;
        }
        var after = StrikeRules.After(queued, l.Fired, l.Shots);
        if (after == StrikeState.NotFired)
            l.Issue = l.Shooter.getAmmunitionAmountByName(l.AmmoId) <= 0 ? StrikeRules.NoRounds : TacticalPicture.Contact(l.Aim.Object) == null ? StrikeRules.TargetUnseen : l.Why.Length > 0 ? l.Why : StrikeRules.GivenUp;
        if (after != l.State) dirty = true;
        l.State = after;
    }

    // ---- What is wrong (owner, 1 January 2027).

    // What the unit's launcher says about the order it holds: the reason is
    // kept, so that a line that ends "not fired" can say why.
    private static void Listen(Leg l)
    {
        string state = TacticalPicture.Holding(l.Shooter, l.AmmoId, l.Aim.Object);
        TacticalPicture.Heights(l.Shooter, l.AmmoId, out _, out double low, out double high);
        if (state == null || !StrikeRules.Held(state, l.Shooter.IsAirUnit, low, high, out string why, out string fix))
        {
            if (l.Hold != null) { l.Hold = null; l.HeldFrom = double.NaN; dirty = true; }
            return;
        }
        if (l.Hold == null) l.HeldFrom = Mission;
        if (l.Hold != state) dirty = true;
        l.Hold = state; l.Why = why; l.Fix = fix;
    }

    // Ordered long ago, and nothing has gone.
    private static bool Stalled(Leg l) => l.State == StrikeState.Ordered && l.Fired == 0 && Mission - l.OrderedAt > StrikeRules.Stalled;

    // What is wrong with a line and what the player can do, or false. `bad`:
    // it will not fire or did not; else it may still come right.
    private static bool Wrong(Leg l, out string what, out string fix, out bool bad)
    {
        what = fix = ""; bad = false;
        bool air = l.Shooter != null && l.Shooter.IsAirUnit;
        string issue = l.Issue.Length > 0 ? l.Issue : "out of range";
        switch (l.State)
        {
            case StrikeState.Planned:
                if (!l.Ready) { bad = true; what = issue; fix = StrikeRules.Advice(issue, air); return true; }
                break;
            case StrikeState.NotFired: case StrikeState.OutOfRange: case StrikeState.LeftOut:
                if (l.Issue == StrikeRules.Stopped) return false;
                bad = true;
                what = StrikeRules.Text(l.State, 0, l.Fired, l.Shots, 0) + (l.State == StrikeState.OutOfRange && l.Issue.Length == 0 ? "" : ", " + issue);
                fix = l.Why.Length > 0 && l.Issue == l.Why ? l.Fix : StrikeRules.Advice(issue, air);
                return true;
            case StrikeState.Ordered: case StrikeState.Firing:
                if (Stalled(l))
                {
                    bad = true;
                    what = "ordered " + TacticalRules.Clock(Mission - l.OrderedAt) + " ago and no round has gone" + (l.Hold != null ? ": " + l.Why : "");
                    fix = l.Hold != null ? l.Fix : "Look at the unit: it may still be closing in or turning, or be busy with another order.";
                    return true;
                }
                if (l.Hold == null || Mission - l.HeldFrom < StrikeRules.HoldShown) return false;
                what = (l.Fired > 0 ? l.Fired + " of " + l.Shots + " away, then held: " : "ordered, but ") + l.Why; fix = l.Fix;
                return true;
            case StrikeState.Away:
                if (l.Fired >= l.Shots) return false;
                what = "only " + l.Fired + " of " + l.Shots + " away" + (l.Why.Length > 0 ? ": " + l.Why : ""); fix = l.Why.Length > 0 ? l.Fix : "";
                return true;
            default:            // waiting for its time, or flying to its launch point
                if (trips.Any(t => t.Theirs && ReferenceEquals(t.Unit, l.Shooter))) { what = "on your own course, so the planner steers it no longer"; fix = "It fires only if it is in range when its time comes."; return true; }
                if (l.Rounds <= 0) { bad = true; what = StrikeRules.NoRounds; fix = StrikeRules.Advice(what, air); return true; }
                if (!l.InRange && !l.CanFly) { what = issue + " now"; fix = StrikeRules.Advice(issue, air); return true; }
                if (l.State == StrikeState.Flying && Mission > l.OrderAt + StrikeRules.Lead) { what = "late at its launch point by " + TacticalRules.Clock(Mission - l.OrderAt); fix = "Its rounds will arrive after the others."; return true; }
                break;
        }
        if (l.Caution.Length == 0) return false;
        what = l.Caution;
        return true;
    }

    // The same as one sentence each, the worst first, for the foot of the window.
    private static List<string> Problems(out bool bad)
    {
        var o = new List<string>();
        var worse = new List<string>();
        foreach (var l in legs)
            if (Wrong(l, out string what, out string fix, out bool b)) (b ? worse : o).Add(StrikeRules.Sentence(NameOf(l.Shooter), l.Weapon, what, fix));
        bad = worse.Count > 0;
        worse.AddRange(o);
        return worse;
    }

    // A line that did not fire, or has held its order for long, goes into the
    // game's message log once: the window may be closed while the plan runs.
    private static void Report()
    {
        foreach (var l in legs)
        {
            if (l.Told) continue;
            bool failed = l.State == StrikeState.NotFired || l.State == StrikeState.OutOfRange || l.State == StrikeState.LeftOut;
            if (!failed && !Stalled(l) || !Wrong(l, out string what, out string fix, out _)) continue;
            l.Told = true;
            TacticalPicture.Tell(l.Shooter, "Strike on " + l.Aim.Name + ", " + l.Weapon + ": " + what + "." + (fix.Length > 0 ? " " + fix : ""));
        }
    }

    // The rounds of one weapon a unit has fired since the last look, each
    // counted for one order only. Two orders of a ship for the same weapon read
    // the same stock, and one launch used to finish both (review of 1.2.19): the
    // plan said "all away" with one order still waiting, out of reach of Stop.
    // A round goes to the order that has left the unit's list (its launch has
    // begun), else to the one that is first in the list, as the game works it
    // off; an order takes no more rounds than it asked for.
    private static void Count(ObjectBase u, string ammoId)
    {
        var same = legs.Where(x => ReferenceEquals(x.Shooter, u) && x.AmmoId == ammoId && (x.State == StrikeState.Ordered || x.State == StrikeState.Firing)).ToList();
        if (same.Count == 0) return;
        int now = u.getAmmunitionAmountByName(ammoId), gone = same[0].Before - now;
        foreach (var x in same) x.Before = now;         // one stock, one reading for all of them
        if (gone <= 0) return;
        var tasks = u._currentEngageTasks.ToList();
        int Place(Leg x) { int at = tasks.IndexOf(x.Task); return at < 0 ? -1 : at; }
        foreach (var x in same.OrderBy(Place).ThenBy(x => double.IsNaN(x.GoneSince) ? double.MaxValue : x.GoneSince))
        {
            int takes = Math.Min(gone, x.Shots - x.Fired);
            if (takes <= 0) continue;
            x.Fired += takes;
            gone -= takes;
            if (gone == 0) break;
        }
    }

    private static void Schedule(double t)
    {
        double[] offsets = legs.Select(l => StrikeRules.Offset(legs.Where(x => ReferenceEquals(x.Aim, l.Aim) && Counts(x)).TakeWhile(x => !ReferenceEquals(x, l)).Count(), inTurn, spacing)).ToArray();
        double Soonest(Func<Leg, bool> which)
        {
            var at = Enumerable.Range(0, legs.Count).Where(i => Counts(legs[i]) && which(legs[i])).ToList();
            double x = StrikeRules.Arrival(timing == StrikeStart.Begin ? Math.Max(t, setAt) : t, at.Select(i => legs[i].Need).ToList(), at.Select(i => offsets[i]).ToList(), timing == StrikeStart.Now ? StrikeRules.Lead : 0);
            return timing == StrikeStart.Hit ? Math.Max(x, setAt) : x;       // NaN stays NaN
        }
        double all = atOnce ? Soonest(l => true) : double.NaN;
        foreach (var a in aims) a.Arrival = atOnce ? all : Soonest(l => ReferenceEquals(l.Aim, a));
        for (int i = 0; i < legs.Count; i++) legs[i].Hit = Counts(legs[i]) ? legs[i].Aim.Arrival + offsets[i] : double.NaN;
    }
    private static bool Counts(Leg l) => l.Ready && !StrikeRules.Done(l.State);

    private static void Start()
    {
        if (running) return;
        if (aims.Count == 0) { Say("Choose a target first."); return; }
        if (legs.Count == 0) { Say("Add at least one of your units."); return; }
        foreach (var l in legs) { l.State = StrikeState.Planned; l.Fired = 0; l.Task = null; l.GoneSince = l.HeldFrom = l.OrderedAt = double.NaN; l.Hold = null; l.Why = l.Fix = ""; l.Told = false; l.HeldSince = l.DoneAt = double.NaN; l.LateBy = 0; }
        if (timing != StrikeStart.Now && setAt > Mission)
        {
            foreach (var l in legs) Look(l);
            Schedule(Mission);
            armed = true;
            nextCheck = 0;
            Say("");
            return;
        }
        Launch();
    }

    // The first of its orders is due. A set hit gets the usual few seconds more,
    // as the last look at a unit may be that old.
    private static bool Due() => Mission >= setAt || timing == StrikeStart.Hit && legs.Any(l => Counts(l) && l.Hit - l.Need <= Mission + StrikeRules.Lead);

    private static void Launch()
    {
        bool byClock = armed;       // nobody may be looking: those left out go into the message log
        armed = false;
        foreach (var l in legs) Look(l);
        int ready = legs.Count(l => l.Ready && l.State == StrikeState.Planned);
        var first = legs.FirstOrDefault(l => !l.Ready && l.State == StrikeState.Planned);
        string why = first != null && Wrong(first, out string what, out string fix, out _) ? StrikeRules.Sentence(NameOf(first.Shooter), first.Weapon, what, fix) : "";
        if (ready == 0)
        {
            Say("None of these units can take part now. " + why);
            if (byClock) TacticalPicture.Tell(null, "Strike planner: the set time has come and none of the units can take part. " + why);
            return;
        }
        Schedule(Mission);
        foreach (var l in legs) if (l.State == StrikeState.Planned) { l.State = l.Ready ? StrikeState.Waiting : StrikeState.LeftOut; l.Flies = l.Ready && !l.InRange; l.NextLook = 0; l.Told = !l.Ready && !byClock; }
        running = true;
        nextCheck = 0;
        Say(ready == legs.Count ? "" : "Started without " + StrikeRules.Count(legs.Count - ready, "unit", "units") + " that cannot take part. " + why);
    }

    // Stop gives no more orders and takes back those of which nothing has fired.
    private static void Stop()
    {
        if (armed) { armed = false; Say("Stopped. The plan is still here."); return; }
        if (!running) return;
        foreach (var l in legs) Recall(l);
        running = false;
        Say(trips.Count > 0 ? "Stopped. The aircraft go back to what they were doing." : "Stopped.");
    }

    private static void Recall(Leg l)
    {
        Follow(l);
        if (l.State == StrikeState.Ordered && l.Task != null && TacticalPicture.Alive(l.Shooter)) l.Shooter.RemoveEngageTask(l.Task);
        if (l.Open || l.State == StrikeState.Ordered) { l.State = StrikeState.NotFired; l.Issue = StrikeRules.Stopped; }
        if (StrikeRules.Done(l.State) && double.IsNaN(l.DoneAt)) { l.DoneAt = l.State == StrikeState.Away ? Mission : double.NegativeInfinity; Keep(l); }
    }

    // A line whose rounds are away: its aircraft's trip lasts until the weapon
    // needs it no longer, whatever becomes of the line. The latest of them counts.
    private static void Keep(Leg l)
    {
        if (l.State != StrikeState.Away || double.IsNaN(l.DoneAt) || double.IsInfinity(l.DoneAt)) return;
        var t = trips.FirstOrDefault(x => ReferenceEquals(x.Unit, l.Shooter));
        if (t != null) t.Until = Math.Max(t.Until, l.DoneAt + (Guides(l) ? l.Flight + HomePause : HomePause));
    }

    // ---- A plan for later.

    // Another way of timing. A first proposal: orders in five minutes, or a hit
    // a little after the soonest there can be; on a whole minute of the clock.
    private static void Timed(StrikeStart how, double clock)
    {
        if (running || timing == how) return;
        message = armed ? "Stopped. Press Start again for the new time." : "";
        armed = false;
        timing = StrikeStart.Now;
        Schedule(Mission);
        double soon = aims.Select(a => a.Arrival).Where(x => !double.IsNaN(x)).DefaultIfEmpty(double.NaN).Max();
        timing = how;
        setAt = Mission + StrikeRules.WholeMinute(clock, how == StrikeStart.Begin ? StrikeRules.BeginAhead : double.IsNaN(soon) ? StrikeRules.HitAhead : soon - Mission + StrikeRules.HitSpare);
        Schedule(Mission);
        dirty = true;
    }

    private static void Shift(int minutes, double clock)
    {
        if (running || timing == StrikeStart.Now) return;
        setAt = StrikeRules.Moved(setAt, minutes, Mission, clock);
        Schedule(Mission);
        dirty = true;
    }

    private static void Remove(List<Leg> which)
    {
        foreach (var l in which) { if (running) Recall(l); legs.Remove(l); }
        if (!running) { message = ""; Schedule(Mission); }
        else if (legs.Count == 0) { running = false; message = "Stopped."; }
        dirty = true;
    }

    private static void Shots(List<Leg> which, int by)
    {
        foreach (var l in which)
            if (l.State == StrikeState.Planned || l.Open) l.Shots = StrikeRules.Rounds(l.Shots, by, Free(l.Shooter, l.AmmoId, l));
        dirty = true;
    }

    // ---- Aircraft on their way.

    // The leg of a leader whose flight this aircraft follows to the same target.
    private static Leg Leading(Leg l)
    {
        if (!l.Shooter.IsFormationWingman || !l.Shooter.FollowingFormation) return null;
        var first = l.Shooter.Formation.LeaderStation?.UnitObject;
        return first == null ? null : legs.FirstOrDefault(x => ReferenceEquals(x.Shooter, first) && ReferenceEquals(x.Aim, l.Aim) && (x.State == StrikeState.Flying || x.Open && !x.InRange && x.CanFly));
    }

    private static void Steer(Leg l)
    {
        if (Leading(l) != null) return;
        var t = TripOf(l);
        if (t == null) return;
        var to = Place(l.Shooter, l.Way.East, l.Way.North);
        if (t.Sent)
        {
            var route = l.Shooter.ExportWaypoints();
            if (Changed(route)) { t.Theirs = true; dirty = true; return; }
            // On its way, and the target has not moved enough for a new point.
            if (t.Course == Course.In && route.Count > 0 && t.Point.GetDistance(to) * TacticalRules.NmPerUnit <= Math.Max(1, l.Reach * 0.03)) return;
        }
        Send(t, l, to, Course.In);
    }

    // The line's trip, begun if there is none; null while the aircraft flies for
    // another target first, or on the player's own orders.
    private static Trip TripOf(Leg l)
    {
        var u = l.Shooter;
        var t = trips.FirstOrDefault(x => ReferenceEquals(x.Unit, u));
        if (t == null)
        {
            t = new Trip { Unit = u, Home = u._geoPosition, Route = u.ExportWaypoints(), For = l };
            if (u.IsFormationWingman && u.FollowingFormation) { t.Formation = u.Formation; u.Formation.MakeUnitActIndependently(u); }
            trips.Add(t);
        }
        else if (!ReferenceEquals(t.For, l))
        {
            if (t.For.State == StrikeState.Flying) return null;
            t.For = l;
            Withdraw(t);
        }
        return t.Theirs ? null : t;
    }

    // In range before its time: abeam of the target until it has to turn in.
    private static void Hold(Leg l)
    {
        if (Leading(l) != null) return;
        var t = TripOf(l);
        if (t == null) return;
        var route = t.Unit.ExportWaypoints();
        if (t.Sent && Changed(route)) { t.Theirs = true; dirty = true; return; }
        bool nose = StrikeRules.TurnIn(l.OrderAt - Mission, l.Range, l.Flight, t.Unit.getVelocityInKnots());
        // On its way in, abeam already, or its nose on the target already.
        if (t.Sent && (nose ? t.Course != Course.Abeam && route.Count > 0 : t.Course == Course.In && route.Count > 0 && l.Range > l.Reach * StrikeRules.LaunchShare || t.Course == Course.Abeam && route.Count > 0)) return;
        TacticalRules.Polar(nose ? l.Bearing : l.Bearing + StrikeRules.HoldAngle, nose ? Math.Max(2, l.Range * 0.5) : StrikeRules.HoldNm, out double east, out double north);
        Send(t, l, Place(t.Unit, east, north), nose ? Course.Nose : Course.Abeam);
    }

    private static void Send(Trip t, Leg l, GeoPosition to, Course course)
    {
        var u = t.Unit;
        u.RemoveWaypoints();
        var ap = u.getAmmunitionByName(l.AmmoId)?._ap;
        var wp = new WaypointData { _geoposition = to, wpName = PointName, _heightState = WaypointData.WaypointHeightState.NoChange };
        if (ap != null)
        {
            // Within the heights the weapon can be released from.
            float low = ap._launchAltitudesInUnity.x + Margin, high = Math.Max(low, ap._launchAltitudesInUnity.y - Margin), now = u.DesiredAltitude.Value;
            if (now < low || now > high) { wp._geoposition._height = now < low ? low : high; wp._heightState = WaypointData.WaypointHeightState.Number; }
        }
        u.SetWaypointTask(wp);
        t.Sent = true;
        t.Course = course;
        t.Point = to;
        dirty = true;
    }
    private const float Margin = 0.18f;         // 40 ft, as the game's own attack at a waypoint

    private static GeoPosition Place(ObjectBase u, double east, double north)
    {
        var p = u._geoPosition.GeoOffsetByDistanceOnHeading((float)Math.Sqrt(east * east + north * north), (float)TacticalRules.Bearing(east, north));
        p._height = u._geoPosition._height;
        return p;
    }

    // A waypoint that is not the planner's: the player has taken over.
    private const string PointName = "strike";
    private static bool Changed(List<WaypointData> route) => route.Any(w => w.wpName != PointName);

    private static void Withdraw(Trip t)
    {
        if (!t.Sent) return;
        if (Changed(t.Unit.ExportWaypoints())) { t.Theirs = true; return; }
        t.Unit.RemoveWaypoints();
        t.Sent = false;
    }

    // Its own rounds are gone, or will not go; none of its flight still needs
    // it; and a weapon it has to guide has arrived.
    private static bool Over(Trip t)
    {
        if (!TacticalPicture.Ours(t.Unit)) return true;
        if (Mission < t.Until) return false;
        foreach (var l in legs)
        {
            bool own = ReferenceEquals(l.Shooter, t.Unit);
            if (!StrikeRules.Done(l.State) && running && (own || l.State != StrikeState.Waiting && t.Unit.IsFormationLeader && l.Shooter != null && l.Shooter.FollowingFormation && ReferenceEquals(l.Shooter.Formation, t.Unit.Formation))) return false;
            if (!own || l.State != StrikeState.Away) continue;
            if (Mission < l.DoneAt + (Guides(l) ? l.Flight + HomePause : HomePause)) return false;
        }
        return true;
    }

    private static bool Guides(Leg l)
    {
        var ap = l.Shooter.getAmmunitionByName(l.AmmoId)?._ap;
        if (ap == null || l.Aim.Object == null) return false;
        var g = ap.GuidanceTypeForTarget(l.Aim.Object);
        return g == AmmunitionParameters.GuidanceType.SemiActiveRadarHoming || g == AmmunitionParameters.GuidanceType.LaserHoming || ap._midCourseCorrection != null && ap._midCourseCorrection.IsRadioCommand;
    }

    // Back into its formation or onto its old route, or else to where it was;
    // unless the player has given it other orders meanwhile.
    private static void GoHome(Trip t)
    {
        var u = t.Unit;
        if (t.Theirs || !TacticalPicture.Ours(u) || !TacticalPicture.Placed(u) || u.isLanding || !TacticalPicture.Routes(u) || t.Sent && Changed(u.ExportWaypoints())) return;
        if (t.Formation != null && ReferenceEquals(u.Formation, t.Formation) && t.Formation.GetStationForUnit(u) != null && TacticalPicture.Alive(t.Formation.LeaderStation?.UnitObject)) { t.Formation.ReturnToFormation(u); return; }
        u.RemoveWaypoints();
        if (t.Route.Count > 0 && t.Formation == null) u.ImportWaypoints(t.Route);
        else u.SetWaypointTask(new WaypointData { _geoposition = t.Home, wpName = "wp", _heightState = WaypointData.WaypointHeightState.NoChange });
    }

    // ---- What it costs.

    private static CombatPrices prices;
    private static string Cost()
    {
        try
        {
            if (prices == null) prices = CampaignCosts.Catalogue();
            var sum = new CombatAmount();
            foreach (var l in legs) sum.Add(prices.Read("weapon", l.AmmoId, "ammunition"), l.Shots);
            return sum.Text;
        }
        catch (Exception) { return "not known"; }
    }
}
