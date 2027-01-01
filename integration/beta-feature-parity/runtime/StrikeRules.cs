using System;
using System.Collections.Generic;

namespace Sest.RuntimeFixes;

// When a plan begins: with Start, or with its first order or its hit at a set time.
internal enum StrikeStart { Now, Begin, Hit }

internal enum StrikeState { Planned, Waiting, Flying, Ordered, Firing, Away, NotFired, OutOfRange, LeftOut }

// The timing of the strike planner (no game types). Times are the mission's own
// seconds, so a pause or a faster clock changes nothing.
internal static class StrikeRules
{
    internal const double Lead = 5, MaxSpacing = 300;
    internal const double BeginAhead = 300, HitAhead = 900, HitSpare = 60, MostAhead = 86400 - 600;    // a set time shows as hours and minutes, so less than a day
    internal const double RangeGrace = 60;      // how long a round out of range waits before it is given up
    internal const double FireGrace = 45;       // how long after its order has left the unit's list a round may still be counted off

    // When each round arrives after the first: 0 for all together, else in the
    // order of the list, `spacing` apart.
    internal static double Offset(int index, bool inTurn, double spacing) => inTurn ? index * spacing : 0;

    // The time the first weapon arrives: the soonest at which the one with the
    // longest way still has `lead` seconds before its order. NaN with no flight known.
    internal static double Arrival(double now, IList<double> flights, IList<double> offsets, double lead)
    {
        double t = double.NaN;
        for (int i = 0; i < flights.Count; i++)
        {
            if (double.IsNaN(flights[i])) continue;
            double x = now + lead + flights[i] - offsets[i];
            if (double.IsNaN(t) || x > t) t = x;
        }
        return t;
    }

    // ---- A plan for later. `clock` is the time of day the game shows, in seconds.

    // From now to the next whole minute of that clock at least `ahead` away.
    internal static double WholeMinute(double clock, double ahead) => Math.Ceiling((clock + ahead) / 60 - 1e-6) * 60 - clock;

    // The set time moved by some minutes: whole minutes, never in the past, less than a day ahead.
    internal static double Moved(double at, int minutes, double now, double clock)
    {
        double x = at + minutes * 60;
        return x <= now ? now + WholeMinute(clock, 1) : x > now + MostAhead ? at : x;
    }

    // "14:35", the time of day `ahead` seconds from now.
    internal static string TimeOfDay(double clock, double ahead)
    {
        double m = Math.Floor((clock + ahead + 30) / 60) % 1440;
        if (double.IsNaN(m) || double.IsInfinity(m)) return "?";
        int n = (int)(m < 0 ? m + 1440 : m);
        return (n / 60).ToString("00") + ":" + (n % 60).ToString("00");
    }

    internal static double OrderAt(double arrival, double offset, double flight) => arrival + offset - flight;

    // What became of an order: `queued` = the unit still holds the task,
    // `fired` = rounds gone since it was given.
    internal static StrikeState After(bool queued, int fired, int wanted) =>
        fired >= wanted ? StrikeState.Away : fired > 0 ? (queued ? StrikeState.Firing : StrikeState.Away) : queued ? StrikeState.Ordered : StrikeState.NotFired;

    internal static string Text(StrikeState s, double untilOrder, int fired, int wanted, double lateBy) => s switch
    {
        StrikeState.Planned => "",
        StrikeState.Waiting => "fires in " + TacticalRules.Clock(Math.Max(0, untilOrder)),
        StrikeState.Flying => "flies to its launch point, fires in " + TacticalRules.Clock(Math.Max(0, untilOrder)),
        StrikeState.Ordered => "ordered",
        StrikeState.Firing => fired + " of " + wanted + " away",
        StrikeState.Away => (fired < wanted ? fired + " of " + wanted + " away" : "away") + (lateBy >= 3 ? ", late by " + TacticalRules.Clock(lateBy) : ""),
        StrikeState.OutOfRange => "out of range",
        StrikeState.LeftOut => "left out",
        _ => "not fired"
    };

    internal static bool Done(StrikeState s) => s == StrikeState.Away || s == StrikeState.NotFired || s == StrikeState.OutOfRange || s == StrikeState.LeftOut;

    internal static double Step(double value, double by, double max) => Math.Max(0, Math.Min(max, value + by));

    // ---- Aircraft that fly to a launch point first.

    // The launch is planned at this share of the weapon's reach; the waypoint
    // lies farther in, so an aircraft that is early keeps its nose on the target.
    internal const double LaunchShare = 0.85, PointShare = 0.7;
    internal const double TurnRate = 3, FlyMargin = 10, FlyGrace = 300;     // degrees a second, seconds, seconds
    internal const double MinSpeed = 60, FuelShare = 0.9;

    // How the player's aircraft reaches a place from which its weapon carries.
    internal struct Leg
    {
        internal double Seconds;            // turn and flight until the launch
        internal double Nm;                 // way flown until then
        internal double East, North;        // the waypoint, from where the aircraft is now
        internal double PointNm;            // its distance
    }

    // Target at east/north (nm) moving with ve/vn (kt); `course` is the
    // aircraft's. False if it cannot be done: no reach, no speed, or the target
    // runs as fast as the aircraft flies.
    internal static bool FlyIn(double east, double north, double ve, double vn, double reach, double least, double knots, double course, out Leg leg)
    {
        leg = default;
        double ring = reach * LaunchShare, inner = Math.Max(reach * PointShare, least);
        if (!(reach > 0) || double.IsInfinity(reach) || !(ring > least * 1.1) || !(knots >= MinSpeed)) return false;
        double t = 0, e = east, n = north, nm = 0, d = 0;
        bool met = false;
        for (int i = 0; i < 40; i++)
        {
            e = east + ve * t / 3600; n = north + vn * t / 3600;
            d = Math.Sqrt(e * e + n * n);
            nm = Math.Max(0, d - ring);
            double turn = Math.Abs(TacticalRules.Norm(TacticalRules.Bearing(e, n) - course + 180) - 180) / TurnRate;
            double next = nm / knots * 3600 + turn;
            if (next > 36000) return false;
            met = Math.Abs(next - t) < 0.5;
            t = next;
            if (met) break;
        }
        if (!met || d <= 0) return false;
        leg.Seconds = t;
        leg.Nm = nm;
        leg.PointNm = Math.Max(0, d - inner);
        leg.East = e / d * leg.PointNm;
        leg.North = n / d * leg.PointNm;
        return true;
    }

    // An aircraft that is early waits abeam of the target, where the range hardly
    // changes: flying on would bring it close for nothing, because a missile
    // little faster than its aircraft gains only seconds a mile. True once it
    // has to turn in to have its nose on the target when the time has come.
    internal const double HoldAngle = 80, HoldNm = 30;
    internal static bool TurnIn(double wait, double rangeNm, double flight, double knots)
    {
        double share = rangeNm > 0 && flight > 0 ? Math.Min(1, knots * flight / 3600 / rangeNm) : 1;
        return !(wait > HoldAngle / TurnRate * (1 - 0.7 * share));
    }

    // From now to the hit with such a flight: a tenth more for the weapon, whose
    // way is only measured once the aircraft is there, and a margin.
    internal static double Need(double seconds, double flight) => seconds + flight * 1.1 + FlyMargin;

    // Out to the launch point and back to where it was, on the fuel aboard.
    internal static bool FuelLasts(double outNm, double leftNm) => 2 * outNm <= leftNm * FuelShare;

    // ---- The bar of one line: waiting, flying, weapon under way, and what is
    // left until the last hit of the plan. Shares of the whole, together 1.
    internal static double[] Bar(double now, double depart, double fire, double hit, double end)
    {
        if (double.IsNaN(hit) || double.IsNaN(fire) || !(end > now)) return new double[] { 0, 0, 0, 1 };
        double At(double x) => Math.Max(0, Math.Min(1, (x - now) / (end - now)));
        double f = At(fire), h = Math.Max(f, At(hit)), d = double.IsNaN(depart) ? f : Math.Min(f, At(depart));
        return new[] { d, f - d, h - f, 1 - h };
    }

    // ---- What is wrong, and what the player can do about it (owner, 1 January
    // 2027: the planner "is a little bit bad for letting you know if there's a
    // problem with the strike or the units involved").

    // Why a unit cannot take part, as the plan's lines say it.
    internal const string TooClose = "too close", BehindLand = "behind land", NoGuidance = "no guidance there", Short = " nm short", NoFuel = "not enough fuel to fly there",
        NoRounds = "no rounds left", Landed = "no longer in the air", Lost = "unit lost", TargetGone = "target gone", TargetUnseen = "target no longer on the plot", Stopped = "stopped", GivenUp = "the unit gave the order up",
        Landing = "it is landing", Refuelling = "it is taking fuel", NoOrders = "it takes no new course now";

    // What would mend it. "" when there is nothing to advise.
    internal static string Advice(string issue, bool air)
    {
        if (string.IsNullOrEmpty(issue)) return "";
        if (issue.Contains(Landing)) return "Add it again once it is back in the air.";
        if (issue.Contains(Refuelling)) return "Start once it has left the tanker, or take it out of the plan.";
        if (issue.Contains(NoOrders)) return "It is on its way home or out of your hands: take it out of the plan.";
        if (issue == TooClose) return "Open the range, or choose a weapon with a shorter least range.";
        if (issue == BehindLand) return air ? "Land is in the way: fly it to where the line to the target is clear." : "Land is in the way: move it until the line to the target is clear, or use an aircraft.";
        if (issue == NoGuidance) return "The weapon carries that far, but nothing guides it there: close in, or switch on the radar that guides it.";
        if (issue == NoFuel) return "Refuel it first, or use an aircraft that is nearer.";
        if (issue == NoRounds) return "Take the line out, or choose another weapon.";
        if (issue == Landed) return "Launch it again, then add it.";
        if (issue == TargetUnseen) return "Find the target again, then start a new plan.";
        if (issue == GivenUp) return "The game's message log says why.";
        if (issue.EndsWith(Short, StringComparison.Ordinal)) return air ? "Fly it nearer, or choose a weapon that carries farther." : "Move it nearer, or choose a weapon that carries farther.";
        return "";
    }

    // An order is given and no round goes: the game's own word for what its
    // launcher is doing (WeaponSystem.EngageState, by its name, the same on the
    // default version and the public beta). True for what the player should
    // hear about, false for the steps every launch goes through. `low` and
    // `high` are the heights in feet the weapon can be released between.
    internal static bool Held(string state, bool air, double low, double high, out string why, out string fix)
    {
        why = fix = "";
        switch (state)
        {
            case "LauncherTooHigh": why = "it is too high to release" + (high > 0 && !double.IsNaN(high) ? " (above " + Feet(high) + ")" : ""); fix = high > 0 && !double.IsNaN(high) ? "Bring it below " + Feet(high) + "." : "Bring it lower."; return true;
            case "LauncherTooLow": why = "it is too low to release" + (low > 0 && !double.IsNaN(low) ? " (below " + Feet(low) + ")" : ""); fix = low > 0 && !double.IsNaN(low) ? "Bring it above " + Feet(low) + "." : "Bring it higher."; return true;
            case "SpeedTooLow": why = "it is too slow to release"; fix = "Speed it up."; return true;
            case "SpeedTooHigh": why = "it is too fast to release"; fix = "Slow it down."; return true;
            case "TargetTooClose": why = "the target is too close"; fix = "Open the range."; return true;
            case "TargetTooFar": case "TargetTooFarToOpenSystem": case "MissileCanNotReachTarget": why = "the target is still too far for the launcher"; fix = air ? "It closes in by itself; a bomb is released only a few miles out." : "Move it nearer."; return true;
            case "NoLOSToTarget": why = "it has no clear line to the target"; fix = air ? "Land or cloud is in the way: change its height or its side of the target." : "Land is in the way: move it."; return true;
            case "TargetIsBeyondFCRHorizon": why = "the target is below its fire-control radar's horizon"; fix = air ? "Climb or close in." : "Close in."; return true;
            case "TargetIsNotDetectableByFCR": case "TargetIsNotDetectableBySearchSensor": why = "its own radar does not hold the target"; fix = "Switch its radar on, or close in."; return true;
            case "LaserCantPaintTarget": why = "its laser cannot mark the target"; fix = "Close in, or get under the cloud."; return true;
            case "TVSeekerCantSeeTarget": why = "the weapon's camera cannot see the target"; fix = "Close in; at night or in bad weather use another weapon."; return true;
            case "NotInRearAspect": why = "the weapon needs the target's tail"; fix = "Bring it in behind the target."; return true;
            case "TargetIsNotInFiringArcs": why = "the target is outside the launcher's arc"; fix = air ? "Point it at the target." : "Turn the unit so that the launcher bears."; return true;
            case "TargetIsNotInVerticalArc": why = "the target is too far off its nose for the weapon's seeker"; fix = "Fly it lower, or begin the run from farther out."; return true;
            case "Offline": why = "the launcher is out of action"; fix = "Choose another weapon or unit."; return true;
            default: return false;
        }
    }

    internal static string Feet(double ft) => (Math.Round(ft / 100) * 100).ToString("#,0") + " ft";

    // A held order is said after this many seconds, and called out after these.
    internal const double HoldShown = 8, Stalled = 120;

    // An aircraft outside the heights its weapon can be released between, and a
    // guided bomb too high above the target for its seeker ever to find it
    // (`seeker` is how far the seeker sees, `over` the height over the target,
    // both in feet). "" when all is well.
    internal static string Heights(double now, double low, double high, double seeker, double over)
    {
        if (double.IsNaN(now)) return "";
        if (seeker > 0 && over >= seeker) return "it is too high for the weapon's seeker to find the target: fly it below " + Feet(seeker * 0.9) + " over the target";
        if (high > 0 && now > high) return "it is above the weapon's release height (" + Feet(high) + "): bring it down before its order, or it may not release";
        if (low > 0 && now < low) return "it is below the weapon's release height (" + Feet(low) + "): bring it up before its order, or it may not release";
        return "";
    }

    // One sentence for the player: who, with what, what is wrong, what to do.
    internal static string Sentence(string who, string weapon, string what, string fix) =>
        who + (string.IsNullOrEmpty(weapon) ? "" : ", " + weapon) + ": " + what + "." + (string.IsNullOrEmpty(fix) ? "" : " " + fix);

    // ---- Words of the unit list.

    // "4 in range", "38 nm short", "4 can fly there".
    internal static string Reach(int units, int inRange, int canFly, string issue)
    {
        if (inRange > 0) return units == 1 ? "in range" : inRange == units ? "all in range" : inRange + " in range";
        return issue.Length > 0 ? issue : canFly > 0 ? "can fly there" : "out of range";
    }

    internal static string Count(int n, string one, string many) => n + " " + (n == 1 ? one : many);

    // A line's rounds: the same for each of its units, no more than it carries.
    internal static int Rounds(int wanted, int by, int aboard) => Math.Max(1, Math.Min(Math.Max(1, aboard), wanted + by));
}
