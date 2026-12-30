using System;
using System.Collections.Generic;
using System.Linq;

namespace Sest.RuntimeFixes;

// The words and choices of ResupplyMenu, without game types.
internal static class ResupplyRules
{
    // Under this a supply ship counts as stopped: [CT] UNREP waits until both make way.
    internal const double UnderwayKnots = 0.5;

    internal sealed class Offer
    {
        internal string Key;
        internal double Amount;
        internal bool Whole;
    }

    internal static bool IsRound(string key) => key != null && (key.StartsWith("ammo/", StringComparison.OrdinalIgnoreCase) || key.StartsWith("mounted/", StringComparison.OrdinalIgnoreCase));
    internal static double Rounds(IEnumerable<Offer> offers) => offers.Where(o => o != null && IsRound(o.Key) && o.Amount >= 1).Sum(o => Math.Floor(o.Amount));

    // [CT] UNREP passes about seven rounds a minute, whatever they are, one kind after the
    // other: the 2,000 rounds of a close-in gun take hours. Few rounds first, belts next,
    // fuel and stores last.
    internal const double Belt = 500;
    internal static int Rank(string key, double amount) => !IsRound(key) ? 2 : amount > Belt ? 1 : 0;
    internal static IEnumerable<object> Order(IEnumerable<object> supplies, Func<object, Offer> read) =>
        supplies.Select(s => (s, o: read(s))).OrderBy(x => Rank(x.o.Key, x.o.Amount)).ThenBy(x => IsRound(x.o.Key) ? x.o.Amount : 0).Select(x => x.s);
    internal static bool Few(Offer o) => o != null && Rank(o.Key, o.Amount) == 0;

    // What a supply ship can give now: fuel, a number of rounds, other stores.
    // Rounds that share one pool of points are counted for each kind, hence "up to".
    internal static string Gives(IEnumerable<Offer> offers)
    {
        bool fuel = false, stores = false;
        double rounds = 0;
        foreach (var o in offers)
        {
            if (o == null || double.IsNaN(o.Amount) || o.Amount < (o.Whole ? 1 : 0.001)) continue;
            string key = o.Key ?? "";
            if (IsRound(key)) rounds += Math.Floor(o.Amount);
            else if (key.Equals("fuel", StringComparison.OrdinalIgnoreCase)) fuel = true;
            else stores = true;
        }
        var parts = new List<string>();
        if (rounds > 0) parts.Add("up to " + rounds.ToString("0") + (rounds == 1 ? " round" : " rounds"));
        if (fuel) parts.Add("fuel");
        if (stores) parts.Add("stores");
        return string.Join(", ", parts);
    }

    internal static string Entry(string name, double nm, string gives, string refused, bool leaves, bool stopped)
    {
        string text = name + ", " + nm.ToString(nm < 10 ? "0.0" : "0", System.Globalization.CultureInfo.InvariantCulture) + " nm: ";
        if (!string.IsNullOrEmpty(refused)) return text + refused;
        text += gives;
        if (leaves) text += "; leaves its formation meanwhile";
        if (stopped) text += "; gets under way at 8 knots";
        return text;
    }

    // [CT] UNREP's answers in the player's terms.
    internal static string Say(string answer)
    {
        switch (answer)
        {
            case "": case null: return "not possible now";
            case "Supply disabled": return "supply is switched off on one of the ships";
            case "Ship busy with VERTREP": return "busy with a helicopter transfer";
            case "Ship busy with UNREP": return "busy with another transfer";
            case "Surface submarine first": return "surface the submarine first";
            case "No enabled transfers available": return "nothing this ship needs";
            default: return char.ToLowerInvariant(answer[0]) + answer.Substring(1);
        }
    }

    // [CT] UNREP 0.2.20 starts with every supply unticked, 0.2.24 with every one
    // ticked. What a player unticked in the later one stays unticked.
    internal static bool TickAll(bool startsTicked, IEnumerable<bool> ticks) => !startsTicked || !ticks.Any(t => t);

    // The supply ship goes back only if the player gave it no orders meanwhile.
    internal static bool Rejoin(bool left, bool alive, bool inFormation, bool leaderAlive, bool ordered) => left && alive && !inFormation && leaderAlive && !ordered;
}
