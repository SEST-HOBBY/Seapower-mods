using System;
using System.Collections.Generic;
using System.Linq;

namespace Sest.RuntimeFixes;

// The rules of BattleSalvos.cs, without a type of the game or of Dynamic
// Campaign Mod (tests/BattleSalvoRulesTests.cs runs them alone).
//
// A strike's missiles on the campaign map fly a straight great-circle line from
// where they are when the battle begins to the point they are aimed at, at the
// campaign's speed. A battle has a centre; the missiles belong in it from the
// moment that line is within `radius` of the centre. From then on where each of
// them is at any minute of the battle follows from the line alone, which is
// what lets a battle loaded again from a save put them back where they were.
internal static class BattleSalvoRules
{
    internal const double EarthNm = 3440.065; // as DCM's GeoPoint
    internal const double StepNm = 1;         // how finely the line is walked for the way in
    internal const double ReachedNm = 1.5;    // last seen this close to its aim: it got there
    internal const double AbreastNm = 0.12;   // missiles of one strike side by side
    internal const double TrailNm = 0.5;      // and rows behind each other
    internal const int Abreast = 6;

    internal enum Fate { Flying, Lost, Reached }

    internal struct Line
    {
        internal double Lat, Lon, AimLat, AimLon, Knots;
        internal double Nm => DistanceNm(Lat, Lon, AimLat, AimLon);
        internal double Hours => Knots > 0 ? Nm / Knots : double.PositiveInfinity;
    }

    private static double Rad(double d) => d * Math.PI / 180;
    private static double Deg(double r) => r * 180 / Math.PI;

    internal static double DistanceNm(double lat1, double lon1, double lat2, double lon2)
    {
        double a = Math.Sin(Rad(lat2 - lat1) / 2), b = Math.Sin(Rad(lon2 - lon1) / 2);
        double h = a * a + Math.Cos(Rad(lat1)) * Math.Cos(Rad(lat2)) * b * b;
        return 2 * EarthNm * Math.Asin(Math.Min(1, Math.Sqrt(h)));
    }

    internal static double BearingDeg(double lat1, double lon1, double lat2, double lon2)
    {
        double y = Math.Sin(Rad(lon2 - lon1)) * Math.Cos(Rad(lat2));
        double x = Math.Cos(Rad(lat1)) * Math.Sin(Rad(lat2)) - Math.Sin(Rad(lat1)) * Math.Cos(Rad(lat2)) * Math.Cos(Rad(lon2 - lon1));
        return (Deg(Math.Atan2(y, x)) + 360) % 360;
    }

    internal static void Offset(double lat, double lon, double bearingDeg, double nm, out double toLat, out double toLon)
    {
        double d = nm / EarthNm, b = Rad(bearingDeg), la = Rad(lat);
        double la2 = Math.Asin(Math.Sin(la) * Math.Cos(d) + Math.Cos(la) * Math.Sin(d) * Math.Cos(b));
        double lo2 = Rad(lon) + Math.Atan2(Math.Sin(b) * Math.Sin(d) * Math.Cos(la), Math.Cos(d) - Math.Sin(la) * Math.Sin(la2));
        toLat = Deg(la2);
        toLon = (Deg(lo2) + 540) % 360 - 180;
    }

    // Where the missiles are `nm` along their line; at the aim and true once they are there.
    internal static bool Along(Line line, double nm, out double lat, out double lon)
    {
        double all = line.Nm;
        if (nm >= all || all <= 0) { lat = line.AimLat; lon = line.AimLon; return true; }
        Offset(line.Lat, line.Lon, BearingDeg(line.Lat, line.Lon, line.AimLat, line.AimLon), Math.Max(0, nm), out lat, out lon);
        return false;
    }

    // Hours from the battle's start until the missiles are first within
    // `radius` of its centre: 0 when they already are, -1 when they never come.
    internal static double EntryHours(Line line, double centreLat, double centreLon, double radiusNm)
    {
        if (!(line.Knots > 0) || !(radiusNm > 0)) return -1;
        double all = line.Nm;
        for (double nm = 0; ; nm += StepNm)
        {
            bool there = Along(line, nm, out double lat, out double lon);
            if (DistanceNm(lat, lon, centreLat, centreLon) <= radiusNm) return Math.Min(nm, all) / line.Knots;
            if (there) return -1;
        }
    }

    // How many of each strike are shown, in the order given (the order they
    // come into the battle): all of each until the battle's limit is used up.
    // The rest of a strike stays on the campaign map, untouched.
    internal static int[] Shares(IList<int> counts, int limit)
    {
        var shown = new int[counts.Count];
        int left = Math.Max(0, limit);
        for (int i = 0; i < counts.Count && left > 0; i++)
        {
            shown[i] = Math.Max(0, Math.Min(counts[i], left));
            left -= shown[i];
        }
        return shown;
    }

    // Missile k of a strike flies `right` nm to the side of the line and `back`
    // nm behind its head: rows of six, the head of the line in the middle.
    internal static void Place(int k, out double rightNm, out double backNm)
    {
        int column = k % Abreast, row = k / Abreast;
        int side = (column + 1) / 2;
        rightNm = (column % 2 == 1 ? side : -side) * AbreastNm;
        backNm = row * TrailNm;
    }

    // What a missile with no record did by `hours` into the battle, from its
    // line alone: it was in flight until it reached its aim. Used when the
    // records are gone (the game was closed in the middle of a battle).
    internal static Fate ByLine(Line line, double entryHours, double backNm, double hours)
    {
        if (hours < entryHours) return Fate.Flying;
        return hours * line.Knots - backNm >= line.Nm ? Fate.Reached : Fate.Flying;
    }

    // What the campaign's strike loses by the battle. A strike whose target
    // stood in the battle struck it there, so every missile that was in the
    // battle is spent: shot down, hit, or still on its way in when the player
    // left (Dynamic Campaign Mod settles those itself, as for any weapon in
    // flight at its unit). A strike only passing through loses what was lost
    // on the way; the rest flies on to its target on the campaign map.
    internal static int Spent(bool targetInBattle, int entered, int lost)
    {
        return Math.Max(0, targetInBattle ? entered : Math.Min(lost, entered));
    }

    internal static string Plural(int n, string one, string many) => n == 1 ? one : many;

    // The campaign message after the battle, for the strike's own side.
    internal static string Told(string name, string weapon, string target, bool targetInBattle, int count, int entered, int lost, int reached)
    {
        int left = count - Spent(targetInBattle, entered, lost);
        string head = name + "'s " + entered + (entered == count ? " " : " of " + count + " ") + weapon + " flew through the battle";
        if (targetInBattle)
        {
            int flying = Math.Max(0, entered - lost - reached);
            var parts = new List<string> { lost + " lost on the way", reached + " reached " + target };
            if (flying > 0) parts.Add(flying + " still on " + Plural(flying, "its", "their") + " way in when we left");
            return head + ": " + string.Join(", ", parts) + "." + (left > 0 ? " The other " + left + " " + Plural(left, "flies", "fly") + " on." : "");
        }
        if (lost == 0) return head + " untouched, on " + Plural(entered, "its", "their") + " way to " + target + ".";
        return head + ": " + lost + " lost on the way" + (left > 0 ? ", " + left + " " + Plural(left, "flies", "fly") + " on to " + target + "." : ", none left for " + target + ".");
    }
}
