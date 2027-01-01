using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Mno.Ground;

// How fast the land war of Global Command Operations goes, what it uses up and
// how long troops take to come by sea (owner's plan of 1 January 2027: "lock the
// three real-world pacing fixes globally first"). The rules and the record,
// without game code; dcm/WorldPace.cs fits them to Dynamic Campaign Mod.
//
// Distances and times were checked against sources before they were used:
// integration/ground-war/README.md, "Where the figures come from".
internal sealed class Pace
{
    internal const string Format = "mno-pace/1";

    // ---- By sea ----------------------------------------------------------------------

    // Ships go three times as fast on the campaign map as in the world, so a day on the map stands for three.
    // A division that crosses an ocean has its ships called up and loaded for five days and is unloaded, married
    // up with its vehicles and moved off for four and a half more; across a narrow sea ferries do it in a day each.
    internal const double MapFactor = 3, OceanNm = 900;
    internal static double LoadHours(double nm) => (nm >= OceanNm ? 120 : 24) / MapFactor;
    internal static double UnloadHours(double nm) => (nm >= OceanNm ? 108 : 24) / MapFactor;

    // ---- The advance --------------------------------------------------------------------

    // Kilometres a day on ground that is or was the enemy's: behind a fight just won, where nobody stands in the
    // way, and in a breakthrough. The fights come on top, so a push gains about half the first figure a day.
    internal const double PushKm = 16, OpenKm = 20, ExploitKm = 32;
    internal const double ExploitHours = 72, AgainHours = 144; // how long a breakthrough carries, and how long until the next one can
    // How much of DCM's own speed a fight for a place goes at: whoever has just come there has not dug in.
    internal const double Prepared = 0.3, PreparedAtFirst = 0.45, DugInAfter = 168, HastyUntil = 48, FirstDays = 5;

    internal double FightFactor(string cell, DateTime now, DateTime opened)
    {
        if (!Taken.TryGetValue(cell, out DateTime since)) return (now - opened).TotalDays < FirstDays ? PreparedAtFirst : Prepared;
        double hours = (now - since).TotalHours;
        return hours <= HastyUntil ? 1 : hours >= DugInAfter ? Prepared : 1 - (1 - Prepared) * (hours - HastyUntil) / (DugInAfter - HastyUntil);
    }

    internal bool Exploits(string division, DateTime now) => Broke.TryGetValue(division, out DateTime at) && (now - at).TotalHours < ExploitHours;
    internal void BrokeThrough(string division, DateTime now) { if (!Broke.TryGetValue(division, out DateTime at) || (now - at).TotalHours >= AgainHours) Broke[division] = now; }
    internal double LeastHours(string division, double km, bool open, DateTime now) => km / (Exploits(division, now) ? ExploitKm : open ? OpenKm : PushKm) * 24;
    internal bool Fresh(string cell, DateTime now) => Taken.TryGetValue(cell, out DateTime at) && (now - at).TotalHours < 24;

    // ---- Supply ------------------------------------------------------------------------------

    // An army's stock in days of quiet use. An attack uses it up several times as fast, and what comes forward
    // comes by lorry from the last ground that was its own from the start: the further, the less.
    internal const double MostDays = 10, StartDays = 7, Brought = 1.6, QuietUse = 0.7, AttackUse = 3, TightDays = 3, HaulKmh = 22, Least = 0.3;
    internal const double SpentDays = 1, AgainDays = 4; // under the first nobody attacks any more until the second is there
    internal sealed class Stock { internal double Days = StartDays, Share = 1, Use = QuietUse, HaulKm, Wait; internal bool Spent; }
    internal static double Use(double attacking) => QuietUse + AttackUse * Math.Max(0, Math.Min(1, attacking));
    // waitHours: what bridges that are down on the army's roads cost each lorry. A ferry or a pontoon carries a part of what a bridge does.
    internal static double Crossing(double waitHours) => Math.Max(0.35, 1 / (1 + Math.Max(0, waitHours) / 12));
    internal static double In(double share, double haulKm, double waitHours) => Brought * share * GroundWar.RoadShare(haulKm / HaulKmh) * Crossing(waitHours);
    internal static void Step(Stock s, double share, double attacking, double haulKm, double waitHours, double hours)
    {
        s.Share = share; s.HaulKm = haulKm; s.Wait = waitHours; s.Use = Use(attacking);
        s.Days = Math.Max(0, Math.Min(MostDays, s.Days + (In(share, haulKm, waitHours) - s.Use) * hours / 24));
        s.Spent = s.Days < (s.Spent ? AgainDays : SpentDays);
    }
    internal static double Factor(Stock s) => s.Days >= TightDays ? 1 : Least + (1 - Least) * s.Days / TightDays;
    internal Stock Of(string front, string side) { string key = front + "|" + side; if (!Stocks.TryGetValue(key, out var s)) Stocks[key] = s = new Stock(); return s; }

    internal static string Words(double kmADay) => kmADay < 0.1 ? "stalled" : kmADay < 3 ? "grinding forward" : kmADay <= 12 ? "pushing forward" : "breaking through";

    // ---- The record -----------------------------------------------------------------------------

    internal readonly Dictionary<string, DateTime> Taken = new Dictionary<string, DateTime>(StringComparer.Ordinal), Broke = new Dictionary<string, DateTime>(StringComparer.Ordinal), Ashore = new Dictionary<string, DateTime>(StringComparer.Ordinal);
    internal readonly Dictionary<string, Stock> Stocks = new Dictionary<string, Stock>(StringComparer.Ordinal);

    internal void Forget(DateTime now)
    {
        void Old(Dictionary<string, DateTime> from, double hours) { foreach (string k in from.Where(p => (now - p.Value).TotalHours > hours).Select(p => p.Key).ToList()) from.Remove(k); }
        // A place held longer than this is dug in as one never taken, which needs no record after the first days.
        Old(Taken, DugInAfter + FirstDays * 24); Old(Broke, AgainHours); Old(Ashore, 0);
    }

    internal Dictionary<string, object> Save()
    {
        Dictionary<string, object> Times(Dictionary<string, DateTime> from) => from.ToDictionary(p => p.Key, p => (object)p.Value.ToString("s", CultureInfo.InvariantCulture));
        return new Dictionary<string, object>
        {
            ["format"] = Format, ["taken"] = Times(Taken), ["broke"] = Times(Broke), ["ashore"] = Times(Ashore),
            ["stocks"] = Stocks.ToDictionary(p => p.Key, p => (object)new List<object> { Math.Round(p.Value.Days, 4), Math.Round(p.Value.Share, 4), Math.Round(p.Value.Use, 4), Math.Round(p.Value.HaulKm, 1), p.Value.Spent ? 1.0 : 0.0, Math.Round(p.Value.Wait, 2) })
        };
    }

    internal static Pace Load(Dictionary<string, object> kept)
    {
        if (!(kept.TryGetValue("format", out object format) && format as string == Format)) return null;
        var p = new Pace();
        void Times(string key, Dictionary<string, DateTime> into) { foreach (var x in (Dictionary<string, object>)kept[key]) into[x.Key] = DateTime.ParseExact((string)x.Value, "s", CultureInfo.InvariantCulture); }
        Times("taken", p.Taken); Times("broke", p.Broke); Times("ashore", p.Ashore);
        foreach (var x in (Dictionary<string, object>)kept["stocks"]) { var n = ((List<object>)x.Value).Select(v => Convert.ToDouble(v, CultureInfo.InvariantCulture)).ToArray(); p.Stocks[x.Key] = new Stock { Days = n[0], Share = n[1], Use = n[2], HaulKm = n[3], Spent = n[4] == 1, Wait = n.Length > 5 ? n[5] : 0 }; }
        return p;
    }
}
