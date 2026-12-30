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
