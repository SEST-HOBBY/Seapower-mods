using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Sest.RuntimeFixes;

// What the tactical map's "Mission weather" layer draws (MissionWeatherMap.cs)
// for a mission's moving weather (MissionWeatherField), in the field's own
// frame: nm east and north of the map centre, the frame the sensors use. The
// game turns each point into a map position (MissionWeather.FieldToGeo, then
// the map's own projection), so a cell drawn round in the field is the shape
// the sensors see. Pure: the review tests check it without Unity.
//
// Drawn for the view's box (field nm, from the view's corners):
// - every live cell in or touching the box at its present radius: fog banks
//   grey, showers blue, thunderstorms orange with their core (depth 0.4 and
//   more: heavy rain, lightning, storm cloud) darker; at most MaxRings rings,
//   thunderstorms first, then showers, then fog, nearest the view first;
// - every front whose line crosses the box: a line across the flow where
//   the weather changes now, pips on its leading side pointing where it
//   goes, a fainter line where it will be in AheadHours, and a label with
//   what it brings and how fast it comes;
// - every storm that crosses the map (MissionStormRules.cs): how far out its
//   gales reach, its rain, its core or cold front, its track to
//   StormLeads hours ahead with a mark and the time at each, and its name with
//   where it goes;
// - a readout under the cursor (Hover) where there is weather or a front
//   within NearFrontNm: what is there, its rain rate, the radar fade there and
//   what it does to visual and IR ranges, and the next front to come.
internal enum MapShapeKind { Fog, Shower, Thunder, ThunderCore, Front, FrontAhead, FrontPips, StormRain, StormGale, StormCore, StormFront, StormTrack, StormMarks }

internal sealed class MapShape
{
    internal MapShapeKind Kind;
    internal bool Closed;
    internal readonly List<double[]> Points = new List<double[]>();   // { east nm, north nm }
}

internal sealed class MapLabel
{
    internal MapShapeKind Kind;
    internal string Text;
    internal double EastNm, NorthNm;
}

internal sealed class MissionWeatherPicture
{
    internal readonly List<MapShape> Shapes = new List<MapShape>();
    internal readonly List<MapLabel> Labels = new List<MapLabel>();
    internal int Fog, Showers, Thunderstorms, Fronts, Storms, LeftOut;
    internal int Points => Shapes.Sum(s => s.Points.Count);
}

internal static class MissionWeatherMapRules
{
    internal const int RingSegments = 20, MaxRings = 400, LineSamples = 32, GridMarks = 12;
    internal const double AheadHours = 1, NearFrontNm = 5, CoreDepth = 0.4, FrontLookHours = 3;

    private static string N(double v, string f = "0") => v.ToString(f, CultureInfo.InvariantCulture);

    // The flow's unit vector (east, north) and the line across it.
    private static void Axes(MissionWeatherField f, out double ux, out double uy, out double vx, out double vy)
    {
        double a = f.TowardDeg * Math.PI / 180;
        ux = Math.Sin(a); uy = Math.Cos(a);
        vx = -uy; vy = ux;   // 90 degrees left of the flow
    }

    // A circle of radius r nm around (e, n), RingSegments points, closed.
    internal static MapShape Ring(MapShapeKind kind, double e, double n, double r)
    {
        var s = new MapShape { Kind = kind, Closed = true };
        for (int i = 0; i < RingSegments; i++)
        {
            double a = 2 * Math.PI * i / RingSegments;
            s.Points.Add(new[] { e + r * Math.Sin(a), n + r * Math.Cos(a) });
        }
        return s;
    }

    private static int Rank(MissionCellKind k) => k == MissionCellKind.Thunder ? 0 : k == MissionCellKind.Shower ? 1 : 2;

    // The picture for a view box (field nm) at mission time t (field time).
    internal static MissionWeatherPicture Picture(MissionWeatherField f, double t, double e0, double n0, double e1, double n1, bool frontsOnly = false)
    {
        var p = new MissionWeatherPicture();
        if (f == null || !(e1 > e0) || !(n1 > n0)) return p;
        double ce = (e0 + e1) / 2, cn = (n0 + n1) / 2, half = Math.Sqrt((e1 - e0) * (e1 - e0) + (n1 - n0) * (n1 - n0)) / 2;

        if (f.Spec.Backdrop != null)
        {
            // A data set: its rain, thunder and fog areas, read on a lattice
            // of the view's own (GridMarks each way, never finer than the
            // data's own spacing), one ring for each wet or fogged point.
            var grid = f.Spec.Backdrop.Grid;
            double own = Math.Min(grid.DLat * 60, grid.DLon * 60 * Math.Cos(f.Spec.CentreLat * Math.PI / 180));
            double step = Math.Max(Math.Max(e1 - e0, n1 - n0) / GridMarks, Math.Max(1, own));
            int cols = Math.Min(GridMarks, (int)Math.Ceiling((e1 - e0) / step)), rows = Math.Min(GridMarks, (int)Math.Ceiling((n1 - n0) / step));
            var baseline = f.Spec.Baseline;
            // Marks on the world's own lattice of that step, so they hold still as the view moves.
            double fe = Math.Floor(e0 / step) * step + step / 2, fn = Math.Floor(n0 / step) * step + step / 2;
            for (int layer = 0; layer < 3; layer++)   // fog under rain under thunder
                for (int r = 0; r <= rows; r++)
                    for (int c = 0; c <= cols; c++)
                    {
                        double e = fe + c * step, n = fn + r * step;
                        var z = f.Probe(e, n, t, baseline);
                        var w = z.Weather;
                        int kind = w.Lightning ? 2 : (w.Rain || w.Snow) ? 1 : w.Fog ? 0 : -1;
                        if (kind != layer) continue;
                        if (kind == 0) { p.Fog++; p.Shapes.Add(Ring(MapShapeKind.Fog, e, n, step * 0.6)); }
                        else if (kind == 1) { p.Showers++; p.Shapes.Add(Ring(MapShapeKind.Shower, e, n, step * 0.6)); }
                        else
                        {
                            p.Thunderstorms++;
                            p.Shapes.Add(Ring(MapShapeKind.Thunder, e, n, step * 0.6));
                            p.Shapes.Add(Ring(MapShapeKind.ThunderCore, e, n, step * 0.6 * (1 - CoreDepth)));
                        }
                    }
        }
        else if (!frontsOnly)
        {
            // Cells: live, touching the box.
            var live = new List<(MissionCell c, double e, double n, double r, double d)>();
            foreach (var c in f.Cells)
            {
                double r = c.RadiusAt(t);
                if (r <= 0 || !f.Allowed(c, t)) continue;
                f.CellAt(c, t, out double e, out double n);
                if (e + r < e0 || e - r > e1 || n + r < n0 || n - r > n1) continue;
                live.Add((c, e, n, r, Math.Sqrt((e - ce) * (e - ce) + (n - cn) * (n - cn))));
            }
            var kept = live.OrderBy(x => Rank(x.c.Kind)).ThenBy(x => x.d).Take(MaxRings).ToList();
            p.LeftOut = live.Count - kept.Count;
            // Fog under showers under thunderstorms: drawn in that order.
            foreach (var x in kept.OrderByDescending(x => Rank(x.c.Kind)))
            {
                switch (x.c.Kind)
                {
                    case MissionCellKind.Fog: p.Fog++; p.Shapes.Add(Ring(MapShapeKind.Fog, x.e, x.n, x.r)); break;
                    case MissionCellKind.Shower: p.Showers++; p.Shapes.Add(Ring(MapShapeKind.Shower, x.e, x.n, x.r)); break;
                    default:
                        p.Thunderstorms++;
                        p.Shapes.Add(Ring(MapShapeKind.Thunder, x.e, x.n, x.r));
                        p.Shapes.Add(Ring(MapShapeKind.ThunderCore, x.e, x.n, x.r * (1 - CoreDepth)));
                        break;
                }
            }

        }
        // Weather the mission's author placed (PlacedWeatherRules.cs): each
        // solid area's outline as it stands now, a storm with its core, and
        // its name with where it goes; an area of scattered cells shows as
        // its cells do.
        if (!frontsOnly)
            foreach (var a in f.Solids)
            {
                if (a.Kind == PlacedKind.None) continue;
                var ring = a.Outline(t);
                if (ring.Count < 3) continue;
                if (ring.Max(q => q[0]) < e0 || ring.Min(q => q[0]) > e1 || ring.Max(q => q[1]) < n0 || ring.Min(q => q[1]) > n1) continue;
                var kind = a.Kind == PlacedKind.Fog ? MapShapeKind.Fog : a.Kind == PlacedKind.Thunderstorm ? MapShapeKind.Thunder : MapShapeKind.Shower;
                var shape = new MapShape { Kind = kind, Closed = true };
                shape.Points.AddRange(ring);
                p.Shapes.Add(shape);
                if (kind == MapShapeKind.Fog) p.Fog++; else if (kind == MapShapeKind.Thunder) p.Thunderstorms++; else p.Showers++;
                if (a.Kind == PlacedKind.Thunderstorm)
                {
                    var core = new MapShape { Kind = MapShapeKind.ThunderCore, Closed = true };
                    core.Points.AddRange(a.Outline(t, 1 - CoreDepth));
                    p.Shapes.Add(core);
                }
                a.CentreAt(t, out double le, out double ln);
                double kn = Math.Sqrt(a.Vx * a.Vx + a.Vy * a.Vy) * 3600;
                p.Labels.Add(new MapLabel
                {
                    Kind = kind, EastNm = le, NorthNm = ln,
                    Text = a.Words() + "\n" + (kn < 0.5 ? "stationary" : "moving " + MissionWeatherField.Compass(Math.Atan2(a.Vx, a.Vy) * 180 / Math.PI) + " at " + N(kn) + " kn"),
                });
            }
        foreach (var storm in f.Storms) Storm(p, storm, t, e0, n0, e1, n1);
        // Fronts whose line crosses the box (a later whole-map change may
        // have taken over what one sets: only what it still brings counts).
        Axes(f, out double ux, out double uy, out double vx, out double vy);
        double along = ce * ux + cn * uy, across = ce * vx + cn * vy;
        foreach (var front in f.Fronts)
        {
            var brings = f.Effective(front);
            string words = Brings(brings);
            if (words.Length == 0) continue;
            double s = f.FrontAlongNm(front, t);
            if (Math.Abs(s - along) <= half)
            {
                p.Fronts++;
                var line = Line(MapShapeKind.Front, s, ux, uy, vx, vy, across, half);
                p.Shapes.Add(line);
                if (frontsOnly) continue;
                p.Shapes.AddRange(Pips(s, ux, uy, vx, vy, across, half));
                // The label where the line passes nearest the view's centre.
                p.Labels.Add(new MapLabel
                {
                    Kind = MapShapeKind.Front,
                    Text = "Front: " + words + "\nmoving " + MissionWeatherField.Compass(f.TowardDeg) + " at " + N(f.SpeedKn) + " kn",
                    EastNm = s * ux + across * vx, NorthNm = s * uy + across * vy,
                });
            }
            if (frontsOnly) continue;
            double ahead = s + f.SpeedKn * AheadHours;
            if (Math.Abs(ahead - along) <= half)
            {
                p.Shapes.Add(Line(MapShapeKind.FrontAhead, ahead, ux, uy, vx, vy, across, half));
                double off = across + half * 0.45;
                p.Labels.Add(new MapLabel { Kind = MapShapeKind.FrontAhead, Text = "+" + N(AheadHours, "0.#") + " h", EastNm = ahead * ux + off * vx, NorthNm = ahead * uy + off * vy });
            }
        }
        return p;
    }

    internal static readonly double[] StormLeads = { 3, 6, 12 };

    private static void Storm(MissionWeatherPicture p, MissionStorm s, double t, double e0, double n0, double e1, double n1)
    {
        if (s.Life(t) <= 0) return;
        s.CentreAt(t, out double ce, out double cn);
        double last = Math.Min(StormLeads[StormLeads.Length - 1] * 3600, s.ToSeconds - t);
        s.CentreAt(t + last, out double le, out double ln);
        double far = s.ReachNm;
        if (Math.Max(ce, le) + far < e0 || Math.Min(ce, le) - far > e1 || Math.Max(cn, ln) + far < n0 || Math.Min(cn, ln) - far > n1) return;
        p.Storms++;
        void Add(MapShapeKind kind, bool closed, IEnumerable<double[]> points, bool about = true)
        {
            var shape = new MapShape { Kind = kind, Closed = closed };
            foreach (var q in points) shape.Points.Add(about ? new[] { q[0] + ce, q[1] + cn } : q);
            if (shape.Points.Count > 1) p.Shapes.Add(shape);
        }
        IEnumerable<double[]> Circle(double e, double n, double r) => Enumerable.Range(0, 60).Select(i => new[] { e + r * Math.Sin(i * Math.PI / 30), n + r * Math.Cos(i * Math.PI / 30) });
        Add(MapShapeKind.StormRain, true, s.RainOutline());
        Add(MapShapeKind.StormGale, true, Circle(0, 0, s.GaleNm));
        if (s.Tropical) Add(MapShapeKind.StormCore, true, Circle(0, 0, s.CoreNm));
        else Add(MapShapeKind.StormFront, false, s.FrontLine());
        p.Labels.Add(new MapLabel { Kind = MapShapeKind.StormCore, EastNm = ce, NorthNm = cn, Text = s.Title() + "\n" + N(s.WindKn) + " kn, " + (s.SpeedKn < 1 ? "not moving" : "moving " + MissionWeatherField.Compass(s.TowardDeg) + " at " + N(s.SpeedKn) + " kn") });
        if (s.SpeedKn < 1) return;
        Add(MapShapeKind.StormTrack, false, Enumerable.Range(0, 13).Select(i => { s.CentreAt(t + last * i / 12, out double e, out double n); return new[] { e, n }; }), false);
        foreach (double h in StormLeads.Where(h => h * 3600 <= last))
        {
            s.CentreAt(t + h * 3600, out double e, out double n);
            Add(MapShapeKind.StormMarks, true, Circle(e, n, Math.Max(1.5, s.CoreNm * 0.15)), false);
            p.Labels.Add(new MapLabel { Kind = MapShapeKind.StormMarks, EastNm = e, NorthNm = n, Text = "+" + N(h) + " h" });
        }
    }

    // The line across the flow at distance s along it, through the box.
    private static MapShape Line(MapShapeKind kind, double s, double ux, double uy, double vx, double vy, double across, double half)
    {
        var line = new MapShape { Kind = kind };
        for (int i = 0; i <= LineSamples; i++)
        {
            double l = across - half + 2 * half * i / LineSamples;
            line.Points.Add(new[] { s * ux + l * vx, s * uy + l * vy });
        }
        return line;
    }

    // Small triangles on the front's leading side, pointing where it goes:
    // one every other sample, each a fiftieth of the box's diagonal.
    private static IEnumerable<MapShape> Pips(double s, double ux, double uy, double vx, double vy, double across, double half)
    {
        double size = half / 25, step = 2 * half / LineSamples;
        for (int i = 1; i < LineSamples; i += 2)
        {
            double l = across - half + step * i;
            double be = s * ux + l * vx, bn = s * uy + l * vy;
            var pip = new MapShape { Kind = MapShapeKind.FrontPips, Closed = true };
            pip.Points.Add(new[] { be - vx * size / 2, bn - vy * size / 2 });
            pip.Points.Add(new[] { be + ux * size, bn + uy * size });
            pip.Points.Add(new[] { be + vx * size / 2, bn + vy * size / 2 });
            yield return pip;
        }
    }

    // What a change brings, in words ("thunderstorms, rain, sea state 6,
    // wind SW"; "rain ends"); empty when it sets nothing drawn.
    internal static string Brings(ScriptedWeather c)
    {
        var parts = new List<string>();
        if (c == null) return "";
        void Flag(bool? v, string on, string off) { if (v.HasValue) parts.Add(v.Value ? on : off); }
        Flag(c.Thunder, "thunderstorms", "thunder ends");
        Flag(c.Rain, "rain", "rain ends");
        Flag(c.Snow, "snow", "snow ends");
        Flag(c.Fog, "fog", "fog clears");
        if (c.SeaState.HasValue) parts.Add("sea state " + c.SeaState.Value.ToString(CultureInfo.InvariantCulture));
        if (!string.IsNullOrEmpty(c.Wind)) parts.Add("wind " + c.Wind);
        return string.Join(", ", parts);
    }

    // Visual and IR range factor of the game (SensorUtils) for weather below
    // the cloud base, and MNO's extra for a thunderstorm's heavy rain.
    internal static double VisualFactor(ZonePoint z)
    {
        double f = 1;
        if (z.Weather.Rain) f *= 0.75;
        if (z.Weather.Snow) f *= 0.5;
        if (z.Weather.Fog) f *= 0.33;
        if (z.RainMmH >= MissionWeatherField.HeavyRainMmH) f *= ZoneSensorRules.HeavyRainVisual;
        return f;
    }

    // Two-way rain loss for each nm of this rain, dB.
    internal static double NmLossDb(double freqGHz, double rainMmH) => 2 * ZoneSensorRules.RainDbPerKm(freqGHz, rainMmH) * 1.852;

    private static string Db(double v) => N(v, v < 1 ? "0.00" : "0.0");

    // The readout at a point (field nm) at time t; null where there is no
    // weather and no front within NearFrontNm.
    internal static string Hover(MissionWeatherField f, double t, double e, double n, ViewWeather baseline)
    {
        if (f == null) return null;
        var z = f.Probe(e, n, t, baseline);
        Axes(f, out double ux, out double uy, out _, out _);
        double at = e * ux + n * uy, nearest = double.PositiveInfinity;
        MissionFront next = default;
        double nextIn = double.PositiveInfinity;
        foreach (var front in f.Fronts)
        {
            if (Brings(f.Effective(front)).Length == 0) continue;
            nearest = Math.Min(nearest, Math.Abs(at - f.FrontAlongNm(front, t)));
            double arrive = f.ArrivalSeconds(front, e, n) - t;
            if (arrive > 0 && arrive < nextIn) { nextIn = arrive; next = front; }
        }
        bool wx = z.Weather.Rain || z.Weather.Snow || z.Weather.Fog || z.Weather.Lightning;
        var storm = f.StormAt(e, n, t);
        if (!wx && !(nearest <= NearFrontNm) && !storm.Inside) return null;

        var lines = new List<string>();
        var placed = f.PlacedOver(e, n, t, out double placedDepth);
        string what = storm.Inside
            ? storm.Storm.Title() + ": " + MissionStorm.PartWords(storm.Part) + (storm.DistanceNm < 1 ? "" : ", centre " + N(storm.DistanceNm) + " nm " + MissionWeatherField.Compass(storm.CentreBearingDeg))
            : placed != null && placed.Kind != PlacedKind.None
            ? placed.Words() + (placed.Kind == PlacedKind.Thunderstorm && placedDepth >= CoreDepth ? " core" : "") + " (placed by the mission)"
            : z.InCell
            ? (z.Cell == MissionCellKind.Thunder ? (z.CellDepth >= CoreDepth ? "Thunderstorm core" : "Thunderstorm") : z.Cell == MissionCellKind.Shower ? "Shower" : "Fog bank")
            : z.Weather.Rain ? "Rain" : z.Weather.Snow ? "Snow" : z.Weather.Fog ? "Fog" : "Front";
        if (nearest <= NearFrontNm) what += wx ? " (front " + N(nearest, "0.#") + " nm away)" : " " + N(nearest, "0.#") + " nm away";
        lines.Add(what);
        var detail = new List<string>();
        if (z.RainMmH > 0) detail.Add("rain " + N(z.RainMmH) + " mm/h");
        if (z.Weather.Lightning) detail.Add("lightning");
        if (!double.IsNaN(z.CellTopM) && z.CellTopM > 0) detail.Add("cloud to " + N(z.CellTopM, "#,0") + " m");
        if (storm.Inside) detail.Add("wind " + storm.Wind + " " + N(storm.WindKn) + " kn");
        detail.Add("sea state " + z.Weather.SeaState.ToString(CultureInfo.InvariantCulture));
        lines.Add(string.Join(", ", detail));
        if (z.RainMmH > 0)
            lines.Add("Radar fade here, two-way: X band " + Db(NmLossDb(10, z.RainMmH)) + " dB a nm, S band " + Db(NmLossDb(3, z.RainMmH)) + " dB a nm");
        double v = VisualFactor(z);
        if (v < 1) lines.Add("Visual and IR below " + N(MissionWeatherField.CloudBaseM, "#,0") + " m: x" + N(v, "0.00"));
        if (!double.IsNaN(z.CellTopM) && z.CellTopM > MissionWeatherField.CloudBaseM)
            lines.Add("Through its cloud (" + N(MissionWeatherField.CloudBaseM, "#,0") + " to " + N(z.CellTopM, "#,0") + " m): x" +
                      N(z.Cell == MissionCellKind.Thunder ? 0.001 : 0.25, "0.###"));
        if (storm.Inside && storm.Storm.SpeedKn >= 1)
        {
            double nearestIn = storm.Storm.ClosestSeconds(e, n) - t;
            if (nearestIn > 600) lines.Add("Its centre is nearest here in " + Metoc.Minutes(nearestIn / 60) + ", " + N(storm.Storm.At(e, n, t + nearestIn).DistanceNm) + " nm off");
        }
        if (nextIn <= FrontLookHours * 3600)
            lines.Add("Next front here in " + Metoc.Minutes(nextIn / 60) + ": " + Brings(f.Effective(next)));
        return string.Join("\n", lines);
    }
}
