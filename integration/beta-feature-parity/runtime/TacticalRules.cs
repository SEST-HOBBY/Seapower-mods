using System;
using System.Collections.Generic;
using System.Globalization;

namespace Sest.RuntimeFixes;

// The arithmetic and the wording of MNO's contacts window, strike planner and
// map tools. No game types, so the review tests run it without the game.
// Positions are east and north in nautical miles from any common point, courses
// and bearings in degrees true, speeds in knots, times in seconds.
internal static class TacticalRules
{
    internal const double MetresPerUnit = 67.200066, NmPerUnit = MetresPerUnit / 1852, KnotsPerUnit = MetresPerUnit * 1.94384449, FeetPerUnit = MetresPerUnit / 0.3048;

    internal static double Norm(double deg) { deg %= 360; return deg < 0 ? deg + 360 : deg; }

    internal static void Polar(double bearing, double range, out double east, out double north)
    {
        double r = bearing * Math.PI / 180;
        east = range * Math.Sin(r); north = range * Math.Cos(r);
    }

    internal static double Bearing(double east, double north) => Norm(Math.Atan2(east, north) * 180 / Math.PI);

    // When and how near two units pass if both hold course and speed: the
    // other's place and velocity relative to the first. False when they are
    // opening or move alike (the nearest is now or never changes).
    internal static bool Closest(double east, double north, double vEast, double vNorth, out double seconds, out double rangeNm)
    {
        double v2 = vEast * vEast + vNorth * vNorth;
        seconds = 0; rangeNm = Math.Sqrt(east * east + north * north);
        if (v2 < 0.25) return false;               // less than half a knot between them
        double hours = -(east * vEast + north * vNorth) / v2;
        if (hours <= 0) return false;
        double e = east + vEast * hours, n = north + vNorth * hours;
        seconds = hours * 3600; rangeNm = Math.Sqrt(e * e + n * n);
        return true;
    }

    // Seconds a round of a constant speed needs to a target that holds course
    // and speed; NaN when it can never catch it.
    internal static double Intercept(double east, double north, double vEast, double vNorth, double knots)
    {
        if (!(knots > 0)) return double.NaN;
        double a = vEast * vEast + vNorth * vNorth - knots * knots, b = 2 * (east * vEast + north * vNorth), c = east * east + north * north;
        if (c <= 0) return 0;
        double t;
        if (Math.Abs(a) < 1e-6) t = b < 0 ? -c / b : double.NaN;
        else
        {
            double d = b * b - 4 * a * c;
            if (d < 0) return double.NaN;
            double s = Math.Sqrt(d), t1 = (-b - s) / (2 * a), t2 = (-b + s) / (2 * a);
            double lo = Math.Min(t1, t2), hi = Math.Max(t1, t2);
            t = lo > 0 ? lo : hi > 0 ? hi : double.NaN;
        }
        return t * 3600;
    }

    private static string F(double v, string format) => v.ToString(format, CultureInfo.InvariantCulture);
    private static bool Bad(double v) => double.IsNaN(v) || double.IsInfinity(v);

    internal static string Degrees(double deg) => Bad(deg) ? "" : F(Math.Round(Norm(deg)) % 360, "000");
    internal static string Range(double nm) => Bad(nm) ? "" : nm < 9.95 ? F(nm, "0.0") : F(nm, "0");
    internal static string Knots(double kt) => Bad(kt) ? "" : F(kt, "0");
    // Feet, to the nearest hundred above 1,000 (an estimate, not a reading).
    internal static string Feet(double ft)
    {
        if (Bad(ft)) return "";
        double step = Math.Abs(ft) >= 1000 ? 100 : 10;
        return F(Math.Round(ft / step) * step, "#,0");
    }

    // "now", "40 s", "3 min", "1 h 05".
    internal static string Age(double seconds)
    {
        if (Bad(seconds) || seconds < 0) return "";
        if (seconds < 5) return "now";
        if (seconds < 60) return F(Math.Floor(seconds), "0") + " s";
        if (seconds < 3600) return F(Math.Floor(seconds / 60), "0") + " min";
        return F(Math.Floor(seconds / 3600), "0") + " h " + F(Math.Floor(seconds % 3600 / 60), "00");
    }

    // A count-down or a flight time: "0:45", "12:05", "1:02:05"; a minus sign once it has passed.
    internal static string Clock(double seconds)
    {
        if (Bad(seconds)) return "?";
        string sign = seconds <= -0.5 ? "-" : "";
        long s = (long)Math.Round(Math.Abs(seconds));
        return sign + (s >= 3600 ? F(s / 3600, "0") + ":" + F(s % 3600 / 60, "00") : F(s / 60, "0")) + ":" + F(s % 60, "00");
    }

    // The parts of the circle a set of arcs (centre and width, degrees) covers,
    // as start and end with end > start; one 0-360 when nothing is left out.
    internal static List<double[]> Union(IEnumerable<double[]> arcs)
    {
        var parts = new List<double[]>();
        foreach (var a in arcs)
        {
            if (Bad(a[0]) || Bad(a[1]) || a[1] <= 0) continue;
            if (a[1] >= 359.5) return new List<double[]> { new double[] { 0, 360 } };
            double s = Norm(a[0] - a[1] / 2), e = s + a[1];
            if (e > 360) { parts.Add(new double[] { s, 360 }); parts.Add(new double[] { 0, e - 360 }); }
            else parts.Add(new[] { s, e });
        }
        parts.Sort((x, y) => x[0].CompareTo(y[0]));
        var o = new List<double[]>();
        foreach (var p in parts)
        {
            if (o.Count > 0 && p[0] <= o[o.Count - 1][1] + 0.5) o[o.Count - 1][1] = Math.Max(o[o.Count - 1][1], p[1]);
            else o.Add(new[] { p[0], p[1] });
        }
        if (o.Count == 1 && o[0][0] <= 0.5 && o[0][1] >= 359.5) return new List<double[]> { new double[] { 0, 360 } };
        // an arc over north is one arc
        if (o.Count > 1 && o[0][0] <= 0.5 && o[o.Count - 1][1] >= 359.5)
        {
            o[o.Count - 1][1] = 360 + o[0][1];
            o.RemoveAt(0);
        }
        return o;
    }

    // Points of a ring sector as bearing and range; a whole ring closes on
    // itself, a sector runs out from the unit, along its edge and back.
    internal static List<double[]> Sector(double from, double to, double nm)
    {
        var o = new List<double[]>();
        bool whole = to - from >= 359.5;
        // Corners every 4 degrees; every degree on a ring so wide that a straight side would lie miles inside it.
        int steps = Math.Max(4, (int)Math.Ceiling((to - from) / (nm > 500 ? 1 : 4)));
        if (!whole) o.Add(new double[] { 0, 0 });
        for (int i = 0; i <= steps; i++) o.Add(new[] { Norm(from + (to - from) * i / steps), nm });
        if (!whole) o.Add(new double[] { 0, 0 });
        return o;
    }
}
