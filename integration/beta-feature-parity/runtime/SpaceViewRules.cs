using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Sest.RuntimeFixes;

// The satellites of Global Command Operations as orbits in space round the
// campaign globe (owner, 1 January 2027: "a true 3D orbital shell around the
// globe"). No game types: SpaceView.cs draws what Draw() works out, and the
// preview (tests/SpaceViewPreview.cs) draws the same.
//
// The campaign globe is no model in a scene. It is the Earth seen from far
// away (an orthographic projection), so a point at any height has an exact
// place on the screen: its direction from the Earth's centre, turned into the
// view and made longer by its height. It is hidden when it is behind the Earth
// and inside its edge. Straight above the middle of the view, height cannot be
// seen; towards the edge of the globe it can.
//
// Real heights would put a radar satellite at 1.08 Earth radii and one that
// stays over one place at 6.6. The heights here keep the order and the
// distances apart, not the scale.
internal enum SpaceViewMode { Off = 0, Threats = 1, All = 2 }
internal enum SpaceInk { Ours = 0, Theirs = 1, Waiting = 2 }

internal sealed class SpaceViewChoice
{
    internal const double HoursMost = 12;
    internal SpaceViewMode Mode = SpaceViewMode.All;
    internal bool Radar = true, Camera = true, Signals = true, Ours = true, Theirs = true, Looks = true, Passes = true, Ships = true; // Looks: the list of the next looks; Passes: the same on the map
    internal bool Begun; // the map's own switch "Satellite passes" was turned on once; from then on it is the player's
    internal double Hours; // how far ahead the map looks. Not kept.

    internal bool Shows(SpaceService s) => s == SpaceService.Radar ? Radar : s == SpaceService.Camera ? Camera : s != SpaceService.Signals || Signals;
    internal void Take(SpaceViewChoice c) { Mode = c.Mode; Radar = c.Radar; Camera = c.Camera; Signals = c.Signals; Ours = c.Ours; Theirs = c.Theirs; Looks = c.Looks; Passes = c.Passes; Ships = c.Ships; Begun = c.Begun; }
    internal string Encode() => string.Join(" ", (int)Mode, Radar ? 1 : 0, Camera ? 1 : 0, Signals ? 1 : 0, Ours ? 1 : 0, Theirs ? 1 : 0, Looks ? 1 : 0, Passes ? 1 : 0, Ships ? 1 : 0, Begun ? 1 : 0);
    internal static SpaceViewChoice Parse(string text)
    {
        var c = new SpaceViewChoice();
        var p = (text ?? "").Split(new[] { ' ', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        if (p.Length != 10 || p.Any(x => x.Length != 1 || x[0] < '0' || x[0] > '2')) return c;
        c.Mode = (SpaceViewMode)(p[0][0] - '0');
        c.Radar = p[1] == "1"; c.Camera = p[2] == "1"; c.Signals = p[3] == "1"; c.Ours = p[4] == "1"; c.Theirs = p[5] == "1"; c.Looks = p[6] == "1"; c.Passes = p[7] == "1"; c.Ships = p[8] == "1"; c.Begun = p[9] == "1";
        return c;
    }
}

// The view of the globe: where its middle is, and how the map's plane (in Earth
// radii, east and north) lies on the screen.
internal struct SpaceCamera
{
    internal double M11, M12, M21, M22, X, Y, Width, Height;
    private double sinLat, cosLat, lon0;

    internal SpaceCamera(double lat, double lon, double m11, double m12, double m21, double m22, double x, double y, double width, double height)
    {
        M11 = m11; M12 = m12; M21 = m21; M22 = m22; X = x; Y = y; Width = width; Height = height;
        double a = lat * Math.PI / 180;
        sinLat = Math.Sin(a); cosLat = Math.Cos(a); lon0 = lon * Math.PI / 180;
    }

    // Pixels to an Earth radius.
    internal double Scale => Math.Sqrt(Math.Abs(M11 * M22 - M12 * M21));

    // False where the Earth is in front of it. The place is given all the same.
    internal bool Project(SpaceVector p, out double x, out double y)
    {
        double s = Math.Sin(lon0), c = Math.Cos(lon0);
        double east = p.Y * c - p.X * s, toward = p.X * c + p.Y * s;
        double north = cosLat * p.Z - sinLat * toward, depth = sinLat * p.Z + cosLat * toward;
        x = M11 * east + M21 * north + X; y = M12 * east + M22 * north + Y;
        return depth >= 0 || east * east + north * north > 1;
    }
}

// From the Earth's centre, in Earth radii: X through 0N 0E, Y through 0N 90E, Z through the pole.
internal struct SpaceVector
{
    internal double X, Y, Z;
    internal SpaceVector(double x, double y, double z) { X = x; Y = y; Z = z; }
    internal static SpaceVector At(double lat, double lon, double r = 1)
    {
        double a = lat * Math.PI / 180, o = lon * Math.PI / 180, c = Math.Cos(a);
        return new SpaceVector(r * c * Math.Cos(o), r * c * Math.Sin(o), r * Math.Sin(a));
    }
    public static SpaceVector operator +(SpaceVector a, SpaceVector b) => new SpaceVector(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
    public static SpaceVector operator *(SpaceVector a, double k) => new SpaceVector(a.X * k, a.Y * k, a.Z * k);
    internal double Dot(SpaceVector b) => X * b.X + Y * b.Y + Z * b.Z;
    internal SpaceVector Cross(SpaceVector b) => new SpaceVector(Y * b.Z - Z * b.Y, Z * b.X - X * b.Z, X * b.Y - Y * b.X);
    internal double Length => Math.Sqrt(Dot(this));
    internal SpaceVector Unit() { double l = Length; return l > 0 ? this * (1 / l) : this; }
}

// One group of satellites as the campaign flies it, with what the map says of it now.
internal sealed class SpaceCraft
{
    internal SpaceOrbit Orbit;
    internal int Satellites = 1;
    internal bool Ours;
    internal bool Near;             // its looks reach the player's forces soon: drawn in full, the others faint
    internal string Blind;          // why it sees nothing where it is: "night below", "cloud below"
    internal bool Hears;            // a signals group with a radiating group of the other side under it
    internal double Level = 1;      // of its service for its side: jammed, without stations, shot down
    internal DateTime? Waiting;     // pictures of its last look reach the player then
    internal List<SpaceVector> Beam; // the way its pictures take to the ground, while they are sent
}

// Satellites far out. The campaign has their number and what they do, and no
// place for them: where they are drawn is a picture, and the text says so.
internal sealed class SpaceFar
{
    internal string Nation;
    internal bool Ours, Loop;       // Loop: a long orbit over the north, as Russia's; else over one place
    internal int Satellites;
    internal double Level;
}

// Ships and satellites: a group a satellite of ours found and where it was then,
// or a group of ours the enemy's satellites saw and where it was then. The mark
// stays at that place and fades; it does not follow the ships. On the map until
// something else reports it, Hours at most.
internal sealed class SpaceShip
{
    internal const double Hours = 6;
    internal bool Ours;             // ours, seen by the enemy's; else the enemy's, found by ours
    internal double Lat, Lon;
    internal int Ships;             // 0: not known
    internal SpaceService By;
    internal DateTime Seen;
    internal double Nm;             // from the force the map speaks of
}

// The launch of a ballistic missile or a glider on a big booster, as the warning
// satellites see it: by its heat. They see no other missile, and no ships.
internal sealed class SpaceLaunch
{
    internal const double Minutes = 45;
    // Speed alone does not tell them apart: Zircon does 5,300 knots, Kh-22 2,400 and HARM 2,100, Iskander
    // and ATACMS 2,000. So by how high the missile's own file lets it climb, in feet, and its speed:
    // above High whatever its speed, above Low a fast one, and any as fast as Fast (warheads and some
    // missiles have no height, or a low one, in their files).
    internal const double High = 140000, Low = 89000, Quick = 1950, Fast = 4400;
    // Those that fly on an engine that breathes air, as high and fast as they are.
    private static readonly string[] breathing = { "3m22", "ss-n-33", "yj-19", "yj_19", "hycore", "wz-8" };
    internal static bool Ballistic(string weapon, double knots, double feet) =>
        !breathing.Any(b => (weapon ?? "").IndexOf(b, StringComparison.OrdinalIgnoreCase) >= 0) &&
        (feet >= High || feet >= Low && knots >= Quick || knots >= Fast);
    internal bool Ours;
    internal double Lat, Lon;
    internal DateTime At;
}

// What the map shows besides the satellites themselves.
internal sealed class SpaceScene
{
    internal IEnumerable<SpaceOver> Passes = new SpaceOver[0]; // the coming looks at the chosen force, both sides'
    internal Func<SpaceOrbit, bool> Ours = o => false;
    internal IEnumerable<SpaceShip> Ships = new SpaceShip[0];
    internal IEnumerable<SpaceLaunch> Launches = new SpaceLaunch[0];
}

internal sealed class SpaceLabel { internal SpaceInk Ink; internal double X, Y; internal string Text; internal double Width => Text.Length * 6.2 + 8; internal const double Height = 16; }
internal sealed class SpaceStroke { internal SpaceInk Ink; internal int Alpha; internal float Width; internal readonly List<double[]> Lines = new List<double[]>(); }
internal sealed class SpaceArea { internal SpaceInk Ink; internal int Alpha; internal readonly List<double[]> Rings = new List<double[]>(); }
internal sealed class SpaceMark { internal SpaceCraft Craft; internal SpaceFar Far; internal double X, Y; }

internal sealed class SpacePicture
{
    internal readonly List<SpaceStroke> Strokes = new List<SpaceStroke>();
    internal readonly List<SpaceArea> Areas = new List<SpaceArea>();
    internal readonly List<SpaceMark> Marks = new List<SpaceMark>();
    internal readonly List<SpaceLabel> Labels = new List<SpaceLabel>(); // X, Y: the upper left corner

    // Words never lie on other words or on a marked group: the later ones stay away.
    internal readonly List<double[]> Kept = new List<double[]>(); // the middles of the marked groups
    internal const double Bracket = 15;
    internal bool Label(SpaceInk ink, double x, double y, string text)
    {
        var l = new SpaceLabel { Ink = ink, X = x, Y = y, Text = text };
        if (Labels.Any(k => k.X < l.X + l.Width + 2 && l.X < k.X + k.Width + 2 && Math.Abs(k.Y - l.Y) < SpaceLabel.Height + 2) ||
            Kept.Any(k => l.X < k[0] + Bracket && k[0] - Bracket < l.X + l.Width && l.Y < k[1] + Bracket && k[1] - Bracket < l.Y + SpaceLabel.Height)) return false;
        Labels.Add(l);
        return true;
    }

    // Few kinds of ink, so that the map has few things to draw: opacity in steps of Step.
    internal const int Step = 24;
    private static int Rounded(double alpha) => Math.Max(0, Math.Min(240, (int)Math.Round(alpha * 255 / Step) * Step));
    internal void Line(SpaceInk ink, double alpha, float width, List<double> points)
    {
        int a = Rounded(alpha);
        if (a == 0 || points.Count < 4) return;
        var s = Strokes.FirstOrDefault(k => k.Ink == ink && k.Alpha == a && k.Width == width);
        if (s == null) Strokes.Add(s = new SpaceStroke { Ink = ink, Alpha = a, Width = width });
        s.Lines.Add(points.ToArray());
    }
    internal void Area(SpaceInk ink, double alpha, List<double> ring)
    {
        int a = Rounded(alpha);
        if (a == 0 || ring.Count < 6) return;
        var s = Areas.FirstOrDefault(k => k.Ink == ink && k.Alpha == a);
        if (s == null) Areas.Add(s = new SpaceArea { Ink = ink, Alpha = a });
        s.Rings.Add(ring.ToArray());
    }
}

// A look at a place: when a group of satellites is nearest to it.
internal sealed class SpaceOver
{
    internal SpaceOrbit Orbit;
    internal DateTime At;
    internal double Nm, Lat, Lon;   // how far off the middle of its strip, and where the force is then
    internal bool Sailed;           // it has gone on by then: its place is worth a mark
}

// Where a force will be: where it is, and the points of its planned route with
// the time it is there. Between two it goes straight on the map, as the campaign
// moves it; at the last it stays.
internal sealed class SpaceRoute
{
    internal const double StopHours = 1; // at a point where it is to stop, as DCM's own times have it
    private readonly List<DateTime> times = new List<DateTime>();
    private readonly List<double[]> points = new List<double[]>();
    internal bool Moves => points.Count > 1;

    internal SpaceRoute(double lat, double lon, DateTime at) { times.Add(at); points.Add(new[] { lat, lon }); }
    internal static SpaceRoute Of(double lat, double lon, DateTime now, DateTime leaves, double knots, IEnumerable<(double Lat, double Lon, bool Stop)> legs, DateTime until)
    {
        var r = new SpaceRoute(lat, lon, now);
        if (!(knots > 0.1)) return r;
        DateTime at = now;
        void Waits(DateTime to) { if (to <= at) return; at = to; r.times.Add(at); r.points.Add(r.points[r.points.Count - 1]); }
        bool first = true;
        foreach (var l in legs)
        {
            if (at >= until) break;
            if (first) { Waits(leaves); first = false; }
            var last = r.points[r.points.Count - 1];
            at = at.AddHours(Math.Min(1e5, WorldScore.Miles(last[0], last[1], l.Lat, l.Lon) / knots));
            r.times.Add(at); r.points.Add(new[] { l.Lat, l.Lon });
            if (l.Stop) Waits(at.AddHours(StopHours));
        }
        return r;
    }

    internal double[] At(DateTime t)
    {
        int i = times.FindIndex(x => x > t);
        if (i < 0) return points[points.Count - 1];
        if (i == 0) return points[0];
        double share = (t - times[i - 1]).TotalSeconds / (times[i] - times[i - 1]).TotalSeconds;
        double[] a = points[i - 1], b = points[i];
        return new[] { a[0] + (b[0] - a[0]) * share, a[1] + (b[1] - a[1]) * share };
    }
}

internal static class SpaceViewRules
{
    internal const double CameraHeight = 1.05, RadarHeight = 1.08, SignalsHeight = 1.115, LoopLow = 1.15, LoopHigh = 1.32, FarHeight = 1.40;
    internal const double TailDeg = 72, AheadDeg = 48, StepDeg = 2;
    internal const double SoonMinutes = 90;     // "near": a look at the player's forces within this time
    internal const double Faint = 0.42;         // of a group that concerns nobody now
    private const int TailSteps = 6;
    private const double Nm = 3440.065;

    internal static double Height(SpaceService s) => s == SpaceService.Camera ? CameraHeight : s == SpaceService.Radar ? RadarHeight : s == SpaceService.Signals ? SignalsHeight : FarHeight;

    internal static SpaceVector Place(SpaceOrbit o, DateTime at, double height)
    {
        o.At(at, out double lat, out double lon);
        return SpaceVector.At(lat, lon, height);
    }

    // The next group is drawn so that the map's own symbols can be read through it.
    internal static SpacePicture Draw(SpaceCamera camera, DateTime at, IEnumerable<SpaceCraft> crafts, IEnumerable<SpaceFar> far, SpaceViewChoice choice, SpaceScene scene = null)
    {
        var p = new SpacePicture();
        if (choice.Mode == SpaceViewMode.Off) return p;
        // A cone over the whole screen says nothing: cones go as the map is zoomed in.
        double wide = Math.Min(camera.Width, camera.Height) / Math.Max(1e-9, camera.Scale) * Nm, cones = Math.Max(0, Math.Min(1, (wide - 500) / 900));
        if (scene != null)
        {
            if (choice.Ships && choice.Hours <= 0) {
                // A campaign has fifty of them: each has its brackets, the nearest their words.
                int told = 0;
                foreach (var s in scene.Ships.OrderBy(s => s.Nm).ThenByDescending(s => s.Seen)) if (Ship(p, camera, at, s, choice, told < ShipWords)) told++;
            }
            if (choice.Passes) Passes(p, camera, at, scene, choice);
        }
        foreach (var c in crafts)
        {
            if (!choice.Shows(c.Orbit.Service) || !(c.Ours ? choice.Ours : choice.Theirs)) continue;
            if (choice.Mode == SpaceViewMode.Threats && (c.Ours || !c.Near)) continue;
            Craft(p, camera, at, c, cones);
        }
        if (choice.Mode == SpaceViewMode.All && choice.Hours <= 0)
            foreach (var f in far) if (f.Ours ? choice.Ours : choice.Theirs) Far(p, camera, at, f);
        if (scene != null && choice.Hours <= 0) Launches(p, camera, at, scene.Launches, choice);
        return p;
    }

    // ---- The coming passes, on the ground ----------------------------------------------

    internal const int EnemyPasses = 3, OwnPasses = 1;
    private const double PassDeg = 11;

    // The strips of the next looks at the chosen force, as wide as they see, with
    // the time. The next is strong and filled, the later ones are fainter outlines.
    private static void Passes(SpacePicture p, SpaceCamera camera, DateTime at, SpaceScene scene, SpaceViewChoice choice)
    {
        int[] drawn = { 0, 0 };
        foreach (var l in scene.Passes.OrderBy(l => l.At))
        {
            var o = l.Orbit; bool ours = scene.Ours(o);
            if (l.At < at.AddMinutes(-2) || !choice.Shows(o.Service) || !(ours ? choice.Ours : choice.Theirs) || ours && choice.Mode == SpaceViewMode.Threats) continue;
            int nth = drawn[ours ? 1 : 0]++;
            if (nth >= (ours ? OwnPasses : EnemyPasses)) continue;
            var ink = ours ? SpaceInk.Ours : SpaceInk.Theirs;
            double strength = nth == 0 ? 1 : nth == 1 ? 0.7 : 0.5, half = o.SwathNm / 2 / Nm, secondsPerDeg = o.Minutes * 60 / 360;
            SpaceVector Ground(double d, double side)
            {
                DateTime t = l.At.AddSeconds(d * secondsPerDeg);
                var up = Place(o, t, 1); var next = Place(o, t.AddSeconds(20), 1);
                var along = (next + up * -next.Dot(up)).Unit();
                return (up + up.Cross(along) * Math.Tan(side)).Unit();
            }
            var ring = new List<double>(); bool whole = true;
            void Edge(double d, double side) { whole &= camera.Project(Ground(d, side), out double x, out double y); ring.Add(x); ring.Add(y); }
            for (double d = -PassDeg; d <= PassDeg; d += StepDeg) Edge(d, half);
            for (double d = PassDeg; d >= -PassDeg; d -= StepDeg) Edge(d, -half);
            if (whole && nth == 0) p.Area(ink, 0.09, ring); // one over the other, they would hide the map
            foreach (double side in new[] { -half, half }) Arc(p, camera, ink, 0.6 * strength, 1f, d => Ground(d, side), -PassDeg, PassDeg);
            // An arrow head: the way it flies.
            if (camera.Project(Ground(PassDeg, 0), out double ax, out double ay) & camera.Project(Ground(PassDeg - 1.2, 0.014), out double bx, out double by) & camera.Project(Ground(PassDeg - 1.2, -0.014), out double cx, out double cy))
                p.Line(ink, 0.9 * strength, 1.6f, new List<double> { bx, by, ax, ay, cx, cy });
            // Where the force will be by then, when it is on its way.
            if (l.Sailed && camera.Project(SpaceVector.At(l.Lat, l.Lon), out double fx, out double fy)) p.Line(ink, 0.9 * strength, 1.6f, Round(fx, fy, 5));
            // The time stands where there is room for it, off the force itself.
            string text = Clock(l.At, at) + " " + Name(o.Service).Replace(" satellites", "");
            foreach (double d in new[] { -PassDeg * 0.75, PassDeg * 0.75, -PassDeg * 0.45, PassDeg * 0.45 })
                if (camera.Project(Ground(d, 0), out double x, out double y) && x > 0 && y > 0 && x < camera.Width && y < camera.Height && p.Label(ink, x - text.Length * 3.1, y - 8, text)) break;
        }
    }

    // ---- Ships -----------------------------------------------------------------------

    // Brackets round the place, and by which satellites and when.
    internal const int ShipWords = 10;
    private static bool Ship(SpacePicture p, SpaceCamera camera, DateTime at, SpaceShip s, SpaceViewChoice choice, bool words)
    {
        double hours = (at - s.Seen).TotalHours;
        if (hours < -0.02 || hours > SpaceShip.Hours || !choice.Shows(s.By) || !(s.Ours ? choice.Theirs : choice.Ours) || !s.Ours && choice.Mode == SpaceViewMode.Threats) return false;
        if (!camera.Project(SpaceVector.At(s.Lat, s.Lon), out double x, out double y) || x < 0 || y < 0 || x > camera.Width || y > camera.Height) return false;
        var ink = s.Ours ? SpaceInk.Theirs : SpaceInk.Ours; // whose satellites
        double alpha = 1 - 0.6 * Math.Max(0, hours) / SpaceShip.Hours;
        const double R = SpacePicture.Bracket, L = 5;
        p.Kept.Add(new[] { x, y });
        foreach (int i in new[] { -1, 1 }) foreach (int j in new[] { -1, 1 })
            p.Line(ink, alpha, 1.8f, new List<double> { x + i * (R - L), y + j * R, x + i * R, y + j * R, x + i * R, y + j * (R - L) });
        if (!words) return false;
        string text = Words(s, at);
        return p.Label(ink, x - text.Length * 3.1 - 4, y + R + 3, text); // under it: names stand beside the map's symbols
    }

    internal static string Words(SpaceShip s, DateTime now)
    {
        string by = Name(s.By).Replace(" satellites", ""), when = Clock(s.Seen, now);
        if (s.Ours) return (s.By == SpaceService.Signals ? "heard by enemy " : "seen by enemy ") + by + " " + when;
        // Listeners hear a radar. What carries it they do not see.
        if (s.By == SpaceService.Signals) return "radiates, signals " + when;
        return (s.Ships <= 0 ? "ships" : s.Ships == 1 ? "1 ship" : s.Ships + " ships") + ", " + by + " " + when;
    }

    // ---- Launches ----------------------------------------------------------------------

    // All a warning satellite shows: the place of a launch, and the satellite that saw it.
    private static void Launches(SpacePicture p, SpaceCamera camera, DateTime at, IEnumerable<SpaceLaunch> launches, SpaceViewChoice choice)
    {
        foreach (var l in launches.OrderByDescending(l => l.At))
        {
            double minutes = (at - l.At).TotalMinutes;
            if (minutes < 0 || minutes > SpaceLaunch.Minutes || l.Ours && choice.Mode == SpaceViewMode.Threats || !camera.Project(SpaceVector.At(l.Lat, l.Lon), out double x, out double y)) continue;
            p.Line(SpaceInk.Waiting, 1, 2f, Round(x, y, 7));
            p.Line(SpaceInk.Waiting, 0.6, 1.3f, Round(x, y, 14));
            p.Label(SpaceInk.Waiting, x + 18, y - 8, (l.Ours ? "our launch " : "missile launch ") + Clock(l.At, at));
            var eye = p.Marks.Where(m => m.Far != null && m.Far.Ours).OrderBy(m => (m.X - x) * (m.X - x) + (m.Y - y) * (m.Y - y)).FirstOrDefault();
            if (eye != null) p.Line(SpaceInk.Waiting, 0.6, 1.3f, new List<double> { eye.X, eye.Y, x, y });
        }
    }

    private static void Craft(SpacePicture p, SpaceCamera camera, DateTime at, SpaceCraft c, double cones)
    {
        var o = c.Orbit;
        double height = Height(o.Service), strength = c.Near ? 1 : Faint, secondsPerDeg = o.Minutes * 60 / 360;
        var ink = c.Ours ? SpaceInk.Ours : SpaceInk.Theirs;
        float width = c.Near ? 2f : 1.3f;

        // Where it has been: fading.
        for (int part = 0; part < TailSteps; part++)
        {
            double from = -TailDeg * part / TailSteps, to = -TailDeg * (part + 1) / TailSteps;
            Arc(p, camera, ink, strength * 0.9 * Math.Pow(1 - (part + 0.35) / TailSteps, 1.3), width, d => Place(o, at.AddSeconds(d * secondsPerDeg), height), from, to);
        }
        // Where it goes: dashes, cut here and not by the map, which is slow at it.
        for (double d = StepDeg; d < AheadDeg; d += 2 * StepDeg)
            Arc(p, camera, ink, strength * 0.62 * (1 - d / (AheadDeg * 1.5)), width, x => Place(o, at.AddSeconds(x * secondsPerDeg), height), d, d + StepDeg);

        var here = Place(o, at, height);
        var ahead = Place(o, at.AddSeconds(20), height);
        SpaceVector up = here.Unit(), along = (ahead + here * (-ahead.Dot(up) / here.Dot(up))).Unit(), across = up.Cross(along);
        bool seen = camera.Project(here, out double hx, out double hy);
        if (seen && cones > 0) Cone(p, camera, c, up, along, across, here, ink, strength * cones);
        // One mark for each satellite of the group, side by side as their looks are.
        double half = o.SwathNm / 2 / Nm, unit = c.Near ? 5 : 3.6;
        int n = Math.Max(1, Math.Min(6, c.Satellites));
        for (int i = 0; i < n; i++)
        {
            var q = (up + across * Math.Tan(half * (2.0 * (i + 0.5) / n - 1))).Unit() * height;
            if (!camera.Project(q, out double x, out double y)) continue;
            Mark(p, o.Service, ink, 0.25 + 0.7 * strength, x, y, n > 3 ? unit * 0.8 : unit);
        }
        if (!seen) return;
        p.Marks.Add(new SpaceMark { Craft = c, X = hx, Y = hy });
        // Pictures taken and not with the player yet.
        if (c.Waiting is DateTime until && until > at) p.Line(SpaceInk.Waiting, 0.9, 1.6f, Round(hx, hy, 11));
        if (c.Beam != null)
            for (int i = 1; i < c.Beam.Count; i++)
                if (camera.Project(c.Beam[i - 1], out double x0, out double y0) & camera.Project(c.Beam[i], out double x1, out double y1))
                    p.Line(SpaceInk.Waiting, 0.9, 2f, new List<double> { x0, y0, x1, y1 });
    }

    // What it looks at, as wide as the campaign has it (SpaceOrbit.SwathNm), and
    // the rays down to it. Radar looks to both sides and not straight down,
    // cameras straight down, listeners all round.
    private static void Cone(SpacePicture p, SpaceCamera camera, SpaceCraft c, SpaceVector up, SpaceVector along, SpaceVector across, SpaceVector here, SpaceInk ink, double strength)
    {
        double half = c.Orbit.SwathNm / 2 / Nm;
        SpaceVector Ground(double a, double b) => (up + along * Math.Tan(a) + across * Math.Tan(b)).Unit();
        var rings = new List<List<SpaceVector>>();
        if (c.Orbit.Service == SpaceService.Signals)
        {
            var ring = new List<SpaceVector>();
            for (int i = 0; i < 40; i++) ring.Add((up * Math.Cos(half) + (along * Math.Cos(i * Math.PI / 20) + across * Math.Sin(i * Math.PI / 20)) * Math.Sin(half)).Unit());
            rings.Add(ring);
        }
        else
        {
            double deep = c.Orbit.Service == SpaceService.Camera ? Math.Min(half, 110 / Nm) : 45 / Nm;
            var sides = c.Orbit.Service == SpaceService.Camera ? new[] { new[] { -half, half } } : new[] { new[] { -half, -half * 0.14 }, new[] { half * 0.14, half } };
            foreach (var s in sides)
            {
                var ring = new List<SpaceVector>();
                for (int i = 0; i <= 6; i++) ring.Add(Ground(deep, s[0] + (s[1] - s[0]) * i / 6));
                for (int i = 6; i >= 0; i--) ring.Add(Ground(-deep, s[0] + (s[1] - s[0]) * i / 6));
                rings.Add(ring);
            }
        }
        bool sees = c.Blind == null;
        double fill = (c.Hears ? 0.30 : c.Near ? 0.19 : 0.14) * strength, edge = (c.Hears ? 1 : 0.75) * strength;
        camera.Project(here, out double hx, out double hy);
        foreach (var ring in rings)
        {
            var flat = new List<double>();
            bool whole = true;
            foreach (var g in ring) { whole &= camera.Project(g, out double x, out double y); flat.Add(x); flat.Add(y); }
            if (!whole) continue; // over the edge of the globe
            if (sees) p.Area(ink, fill, flat);
            var corners = Hull(flat, hx, hy, out bool inside);
            if (sees && !inside) p.Area(ink, fill * 0.7, corners);
            // The edge of what it sees; broken where it sees nothing now.
            int count = ring.Count;
            for (int i = 0; i < count; i++)
            {
                if (!sees && i % 2 == 1) continue;
                int j = (i + 1) % count;
                p.Line(ink, sees ? edge : edge * 0.6, 1f, new List<double> { flat[2 * i], flat[2 * i + 1], flat[2 * j], flat[2 * j + 1] });
            }
            if (c.Orbit.Service == SpaceService.Signals) continue;
            foreach (int i in new[] { 0, 6, 7, 13 }) p.Line(ink, edge * 0.45, 1f, new List<double> { hx, hy, flat[2 * i], flat[2 * i + 1] });
        }
    }

    // The outline of a cone on the screen: of its foot and its top together.
    internal static List<double> Hull(List<double> foot, double topX, double topY, out bool inside)
    {
        var all = new List<double[]>();
        for (int i = 0; i + 1 < foot.Count; i += 2) all.Add(new[] { foot[i], foot[i + 1] });
        var top = new[] { topX, topY };
        all.Add(top);
        all = all.OrderBy(q => q[0]).ThenBy(q => q[1]).ToList();
        List<double[]> Half(IEnumerable<double[]> points)
        {
            var h = new List<double[]>();
            foreach (var q in points)
            {
                while (h.Count > 1 && (h[h.Count - 1][0] - h[h.Count - 2][0]) * (q[1] - h[h.Count - 2][1]) - (h[h.Count - 1][1] - h[h.Count - 2][1]) * (q[0] - h[h.Count - 2][0]) <= 0) h.RemoveAt(h.Count - 1);
                h.Add(q);
            }
            h.RemoveAt(h.Count - 1);
            return h;
        }
        var hull = Half(all).Concat(Half(Enumerable.Reverse(all))).ToList();
        inside = !hull.Contains(top);
        return hull.SelectMany(q => q).ToList();
    }

    private static List<double> Round(double x, double y, double r)
    {
        var ring = new List<double>();
        for (int i = 0; i <= 12; i++) { ring.Add(x + r * Math.Cos(i * Math.PI / 6)); ring.Add(y + r * Math.Sin(i * Math.PI / 6)); }
        return ring;
    }

    // Camera a diamond, radar a square, signals a disc, far out a triangle.
    private static void Mark(SpacePicture p, SpaceService s, SpaceInk ink, double alpha, double x, double y, double r)
    {
        var at = s == SpaceService.Camera ? new List<double> { x, y - r * 1.25, x + r * 1.25, y, x, y + r * 1.25, x - r * 1.25, y }
            : s == SpaceService.Radar ? new List<double> { x - r, y - r, x + r, y - r, x + r, y + r, x - r, y + r }
            : s == SpaceService.Signals ? Round(x, y, r) : new List<double> { x, y - r * 1.3, x + r * 1.2, y + r * 0.9, x - r * 1.2, y + r * 0.9 };
        p.Area(ink, alpha, at);
    }

    // A line through space, cut where it goes behind the Earth and where it is off the screen.
    private static void Arc(SpacePicture p, SpaceCamera camera, SpaceInk ink, double alpha, float width, Func<double, SpaceVector> along, double from, double to)
    {
        const double Margin = 40;
        int steps = Math.Max(1, (int)Math.Ceiling(Math.Abs(to - from) / StepDeg));
        var run = new List<double>();
        void End() { p.Line(ink, alpha, width, run); run = new List<double>(); }
        bool was = false; double at = from, lastX = 0, lastY = 0;
        for (int i = 0; i <= steps; i++)
        {
            double d = from + (to - from) * i / steps;
            bool seen = camera.Project(along(d), out double x, out double y);
            if (i > 0 && seen != was)
            {
                // The edge of the globe, to a hundredth of a degree.
                double a = at, b = d;
                for (int k = 0; k < 8; k++) { double m = (a + b) / 2; if (camera.Project(along(m), out _, out _) == was) a = m; else b = m; }
                camera.Project(along(was ? a : b), out double ex, out double ey);
                if (was) { run.Add(ex); run.Add(ey); End(); } else { run.Add(ex); run.Add(ey); lastX = ex; lastY = ey; }
            }
            if (seen)
            {
                if (run.Count >= 2 && Outside(camera, lastX, lastY, x, y, Margin)) End();
                run.Add(x); run.Add(y);
                lastX = x; lastY = y;
            }
            was = seen; at = d;
        }
        End();
    }

    private static bool Outside(SpaceCamera c, double x0, double y0, double x1, double y1, double margin) =>
        x0 < -margin && x1 < -margin || y0 < -margin && y1 < -margin || x0 > c.Width + margin && x1 > c.Width + margin || y0 > c.Height + margin && y1 > c.Height + margin;

    // ---- Far out ---------------------------------------------------------------------

    private static readonly Dictionary<string, double[]> over = new Dictionary<string, double[]>(StringComparer.Ordinal)
    {
        ["US"] = new double[] { -160, -95, 20, 70, 150 }, ["China"] = new double[] { 77, 105, 130, 155 }
    };
    private const double LoopTilt = 63.4, LoopLongness = 0.72, LoopMinutes = 718;

    // A half-day orbit whose far end is over the north: slow there, fast in the south.
    internal static SpaceVector Loop(int index, int of, DateTime at)
    {
        double turn = 2 * Math.PI * (((at - new DateTime(2000, 1, 1)).TotalMinutes / LoopMinutes + (double)index / of) % 1), e = turn;
        for (int i = 0; i < 12; i++) e -= (e - LoopLongness * Math.Sin(e) - turn) / (1 - LoopLongness * Math.Cos(e));
        double way = 2 * Math.Atan2(Math.Sqrt(1 + LoopLongness) * Math.Sin(e / 2), Math.Sqrt(1 - LoopLongness) * Math.Cos(e / 2)), r = 1 - LoopLongness * Math.Cos(e);
        double u = way - Math.PI / 2, tilt = LoopTilt * Math.PI / 180;
        double lat = Math.Asin(Math.Sin(tilt) * Math.Sin(u)) * 180 / Math.PI;
        double lon = Math.Atan2(Math.Cos(tilt) * Math.Sin(u), Math.Cos(u)) * 180 / Math.PI - 360 * ((at - new DateTime(2000, 1, 1)).TotalMinutes / 1436.07 % 1) + 360.0 * index / of / 2;
        double high = (r - (1 - LoopLongness)) / (2 * LoopLongness);
        return SpaceVector.At(lat, lon, LoopLow + (LoopHigh - LoopLow) * high);
    }

    private static void Far(SpacePicture p, SpaceCamera camera, DateTime at, SpaceFar f)
    {
        var ink = f.Ours ? SpaceInk.Ours : SpaceInk.Theirs;
        var longitudes = over.TryGetValue(f.Nation, out var known) ? known : new double[] { 60 };
        int n = Math.Min(f.Satellites, f.Loop ? 4 : longitudes.Length);
        for (int i = 0; i < n; i++)
        {
            int k = i;
            var q = f.Loop ? Loop(k, n, at) : SpaceVector.At(0, longitudes[k], FarHeight);
            if (f.Loop) for (int part = 0; part < 3; part++) Arc(p, camera, ink, 0.34 * (1 - part / 3.0), 1f, d => Loop(k, n, at.AddMinutes(d)), -50 * part, -50 * (part + 1));
            if (!camera.Project(q, out double x, out double y)) continue;
            Mark(p, SpaceService.Warning, ink, 0.3 + 0.5 * f.Level, x, y, 4);
            p.Marks.Add(new SpaceMark { Far = f, X = x, Y = y });
            if (!f.Loop && camera.Project(q.Unit(), out double gx, out double gy)) p.Line(ink, 0.2, 1f, new List<double> { x, y, gx, gy });
        }
    }

    // ---- Under the cursor -----------------------------------------------------------

    internal static SpaceMark Nearest(SpacePicture p, double x, double y, double within = 18)
    {
        SpaceMark best = null; double least = within * within;
        foreach (var m in p.Marks)
        {
            double d = (m.X - x) * (m.X - x) + (m.Y - y) * (m.Y - y);
            if (d < least) { least = d; best = m; }
        }
        return best;
    }

    internal static string Name(SpaceService s) => s == SpaceService.Radar ? "radar satellites" : s == SpaceService.Camera ? "camera satellites" : "signals satellites";

    // next: its next look at the force called whose, null when there is none before until.
    internal static string Words(SpaceCraft c, DateTime now, SpaceOver next, string whose, double delayMinutes, DateTime until)
    {
        var lines = new List<string>
        {
            (c.Ours ? "Our " : "Enemy ") + Name(c.Orbit.Service),
            (c.Satellites == 1 ? "one satellite" : c.Satellites + " satellites side by side") + ", they see a strip " + c.Orbit.SwathNm.ToString("#,0", CultureInfo.InvariantCulture) + " nm wide"
        };
        if (c.Satellites == 1) lines[1] = lines[1].Replace("they see", "it sees");
        if (c.Blind != null) lines.Add("sees nothing now: " + c.Blind);
        if (c.Level < 0.8) lines.Add("service " + SpaceWar.Words(c.Level) + ": some of its looks come to nothing");
        if (c.Orbit.Service == SpaceService.Signals) lines.Add(c.Hears ? "hears radars below it now" : "finds only who radiates");
        if (next != null) lines.Add("over " + whose + " " + When(next.At, now));
        else lines.Add("not over " + whose + " before " + Clock(until, now));
        if (c.Waiting is DateTime there && there > now) lines.Add("pictures reach you at " + Clock(there, now));
        else if (c.Ours) lines.Add("pictures reach you about " + delayMinutes.ToString("0") + " minutes after a look");
        return string.Join("\n", lines);
    }

    private static readonly Dictionary<string, string> names = new Dictionary<string, string>(StringComparer.Ordinal) { ["US"] = "United States", ["UK"] = "United Kingdom" };
    internal static string Words(SpaceFar f) =>
        (f.Ours ? "Our" : "Enemy") + " missile warning satellites\n" + (names.TryGetValue(f.Nation, out string name) ? name : f.Nation) + ", " + f.Satellites + ", service " + SpaceWar.Words(f.Level) + "\nthey see the heat of missile launches, not ships\nfar out: no missile reaches them; their place here is only a picture";

    internal static string Clock(DateTime at, DateTime now) => at.ToString("HH:mm", CultureInfo.InvariantCulture) + "Z" + (at.Date > now.Date ? " +" + (at.Date - now.Date).TotalDays.ToString("0") + "d" : "");
    internal static string Ahead(double hours, DateTime at) => (hours <= 0 ? "Now" : "+" + hours.ToString("0.##", CultureInfo.InvariantCulture) + " h") + "  " + at.ToString("HH:mm", CultureInfo.InvariantCulture) + "Z";
    private static string When(DateTime at, DateTime now)
    {
        double minutes = (at - now).TotalMinutes;
        return minutes < 1 ? "now" : "at " + Clock(at, now) + ", in " + (minutes < 90 ? minutes.ToString("0") + " min" : Math.Floor(minutes / 60).ToString("0") + " h " + (minutes % 60).ToString("00") + " min");
    }

    // ---- The next looks at a force ----------------------------------------------------

    internal const double AheadHours = 12;

    // The looks at one place in a span of time, from the same passes that find
    // ships. A quarter of an hour's track ends where the next begins: one look
    // that falls on the join counts once.
    internal static List<SpaceOver> Over(IEnumerable<SpacePass> passes, double lat, double lon, DateTime from, DateTime to) => Over(passes, new SpaceRoute(lat, lon, from), from, to);

    // At a force on its way. The campaign flies a pass when it ends, over the ships
    // where they are then: so here.
    internal const double SailedNm = 20;
    internal static List<SpaceOver> Over(IEnumerable<SpacePass> passes, SpaceRoute route, DateTime from, DateTime to)
    {
        var looks = new List<SpaceOver>();
        var start = route.At(from);
        foreach (var p in passes)
        {
            if (p.End < from || p.Start > to) continue;
            var spot = route.At(p.End);
            if (!p.Covers(spot[0], spot[1])) continue;
            var here = SpaceVector.At(spot[0], spot[1]);
            int best = 0; double most = -2;
            for (int i = 0; i < p.Lat.Length; i++) { double d = here.Dot(SpaceVector.At(p.Lat[i], p.Lon[i])); if (d > most) { most = d; best = i; } }
            DateTime at = p.Start.AddSeconds(best * SpaceOrbit.StepSeconds);
            if (at < from.AddMinutes(-1) || at > to) continue;
            double nm = Math.Acos(Math.Max(-1, Math.Min(1, most))) * Nm;
            var same = looks.FirstOrDefault(l => ReferenceEquals(l.Orbit, p.Orbit) && Math.Abs((l.At - at).TotalMinutes) < 8);
            if (same == null) looks.Add(same = new SpaceOver { Orbit = p.Orbit, At = at, Nm = nm });
            else if (nm < same.Nm) { same.At = at; same.Nm = nm; }
            else continue;
            same.Lat = spot[0]; same.Lon = spot[1];
            same.Sailed = route.Moves && WorldScore.Miles(start[0], start[1], spot[0], spot[1]) >= SailedNm;
        }
        return looks.OrderBy(l => l.At).ThenBy(l => l.Orbit.Id, StringComparer.Ordinal).ToList();
    }

    // The longest time between two looks, the ends of the span included.
    internal static void Gap(IEnumerable<SpaceOver> looks, DateTime from, DateTime to, out DateTime begins, out DateTime ends)
    {
        begins = ends = from;
        DateTime last = from;
        foreach (var t in looks.Select(l => l.At).Where(t => t > from && t < to).Concat(new[] { to }))
        {
            if (t - last > ends - begins) { begins = last; ends = t; }
            last = t;
        }
    }

    // The lines of the panel for one force.
    internal static List<string> Panel(string name, List<SpaceOver> enemy, List<SpaceOver> ours, DateTime now, bool knows = false, bool sails = false)
    {
        DateTime to = now.AddHours(AheadHours);
        var lines = new List<string> { "Enemy looks at " + name + (sails ? ", along its route" : "") };
        foreach (var l in enemy.Take(4)) lines.Add(Clock(l.At, now) + "  " + Name(l.Orbit.Service).Replace(" satellites", "") + (l.Orbit.Service == SpaceService.Signals ? " (if it radiates)" : ""));
        if (enemy.Count == 0) lines.Add("none in the next " + AheadHours.ToString("0") + " hours");
        else if (enemy.Count > 4) lines.Add("and " + (enemy.Count - 4) + " more in " + AheadHours.ToString("0") + " hours");
        Gap(enemy.Where(l => l.Orbit.Service != SpaceService.Signals), now, to, out var a, out var b);
        lines.Add("Longest gap, silent: " + Span(a, b, now));
        Gap(enemy, now, to, out a, out b);
        lines.Add("Longest gap, radiating: " + Span(a, b, now));
        lines.Add(ours.Count == 0 ? "No satellite of ours over it in that time" : "Ours next: " + Clock(ours[0].At, now) + "  " + Name(ours[0].Orbit.Service).Replace(" satellites", ""));
        // What a look does to the player, and where to change it.
        lines.Add(knows ? "For information: he knows where your ships are anyway" : "A look gives him your place, and he plans on it");
        lines.Add("To change: F11, Space, \"The enemy\"");
        return lines;
    }
    private static string Span(DateTime a, DateTime b, DateTime now) => Clock(a, now) + " to " + Clock(b, now);

    // ---- The way of a picture to the ground ---------------------------------------------

    private const double SeesDeg = 23; // how far off a station may be from under a satellite at its real height

    // Straight down to a station in sight, else by way of the next satellites of
    // its side, two at most. Null when there is none: the picture goes other ways.
    internal static List<SpaceVector> Way(SpaceCraft c, IEnumerable<SpaceCraft> others, ICollection<double[]> stations, DateTime at)
    {
        double Off(SpaceVector a, SpaceVector b) => Math.Acos(Math.Max(-1, Math.Min(1, a.Unit().Dot(b.Unit())))) * 180 / Math.PI;
        var ground = stations.Select(s => SpaceVector.At(s[0], s[1])).ToList();
        if (ground.Count == 0) return null;
        var way = new List<SpaceVector> { Place(c.Orbit, at, Height(c.Orbit.Service)) };
        var left = others.Where(o => o.Ours == c.Ours && !ReferenceEquals(o, c)).Select(o => Place(o.Orbit, at, Height(o.Orbit.Service))).ToList();
        for (int hop = 0; hop <= 2; hop++)
        {
            var here = way[way.Count - 1];
            var down = ground.OrderBy(g => Off(g, here)).First();
            if (Off(down, here) <= SeesDeg) { way.Add(down); return way; }
            var next = left.Where(o => Off(o, here) <= 2 * SeesDeg).OrderBy(o => ground.Min(g => Off(g, o))).Take(1).ToList();
            if (next.Count == 0) return null;
            way.Add(next[0]); left.Remove(next[0]);
        }
        return null;
    }
}
