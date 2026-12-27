using System;
using System.Collections.Generic;

namespace Sest.RuntimeFixes;

internal enum StrikeState { Planned, Waiting, Ordered, Firing, Away, NotFired, OutOfRange }

// The timing of the strike planner (no game types). Times are the mission's own
// seconds, so a pause or a faster clock changes nothing.
internal static class StrikeRules
{
    internal const double DefaultLead = 5, MaxLead = 600, MaxSpacing = 300;
    internal const double RangeGrace = 60;      // how long a round out of range waits before it is given up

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

    internal static double OrderAt(double arrival, double offset, double flight) => arrival + offset - flight;

    // What became of an order: `queued` = the unit still holds the task,
    // `fired` = rounds gone since it was given.
    internal static StrikeState After(bool queued, int fired, int wanted) =>
        fired >= wanted ? StrikeState.Away : fired > 0 ? (queued ? StrikeState.Firing : StrikeState.Away) : queued ? StrikeState.Ordered : StrikeState.NotFired;

    internal static string Text(StrikeState s, double untilOrder, int fired, int wanted, double lateBy) => s switch
    {
        StrikeState.Planned => "",
        StrikeState.Waiting => "fires in " + TacticalRules.Clock(Math.Max(0, untilOrder)),
        StrikeState.Ordered => "ordered",
        StrikeState.Firing => fired + " of " + wanted + " away",
        StrikeState.Away => (fired < wanted ? fired + " of " + wanted + " away" : "away") + (lateBy >= 3 ? ", late by " + TacticalRules.Clock(lateBy) : ""),
        StrikeState.OutOfRange => "out of range",
        _ => "not fired"
    };

    internal static bool Done(StrikeState s) => s == StrikeState.Away || s == StrikeState.NotFired || s == StrikeState.OutOfRange;

    internal static double Step(double value, double by, double max) => Math.Max(0, Math.Min(max, value + by));
}
