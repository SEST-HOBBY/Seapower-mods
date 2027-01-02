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
// Drawn for one question at a time (owner, 2 January 2027, the revamp): who sees
// me, what do I see, or everything. Of the coming looks one is on the map, the
// next or the one picked on the timeline; the timeline has them all.
//
// Real heights would put a radar satellite at 1.08 Earth radii and one that
// stays over one place at 6.6. The heights here keep the order and the
// distances apart, not the scale.
internal enum SpaceViewMode { Off = 0, Threats = 1, All = 2, Ours = 3 }
internal enum SpaceInk { Ours = 0, Theirs = 1, Waiting = 2, Plain = 3 }

internal sealed class SpaceViewChoice
{
    internal const double HoursMost = 12;
    internal SpaceViewMode Mode = SpaceViewMode.Threats;
    internal bool Radar = true, Camera = true, Signals = true, Strip = true, Ships = true, Timeline = true;
    internal bool Begun; // the map's own switch "Satellite passes" was turned on once; from then on it is the player's
    // Not kept: how far ahead the map looks, and the look picked on the timeline.
    internal double Hours;
    internal string PickOrbit;
    internal DateTime PickAt;

    internal bool Shows(SpaceService s) => s == SpaceService.Radar ? Radar : s == SpaceService.Camera ? Camera : s != SpaceService.Signals || Signals;
    internal void Show(SpaceService s, bool on) { if (s == SpaceService.Radar) Radar = on; else if (s == SpaceService.Camera) Camera = on; else Signals = on; }
    internal void Pick(SpaceOver l) { PickOrbit = l?.Orbit.Id; PickAt = l?.At ?? default; }
    // The same look a second later: its time moves a little when the ships change course.
    internal bool Picked(SpaceOver l) => PickOrbit != null && l.Orbit.Id == PickOrbit && Math.Abs((l.At - PickAt).TotalMinutes) < 20;
    internal void Take(SpaceViewChoice c) { Mode = c.Mode; Radar = c.Radar; Camera = c.Camera; Signals = c.Signals; Strip = c.Strip; Ships = c.Ships; Timeline = c.Timeline; Begun = c.Begun; }
    internal string Encode() => string.Join(" ", "r2", (int)Mode, Radar ? 1 : 0, Camera ? 1 : 0, Signals ? 1 : 0, Strip ? 1 : 0, Ships ? 1 : 0, Timeline ? 1 : 0, Begun ? 1 : 0);
    internal static SpaceViewChoice Parse(string text)
    {
        var c = new SpaceViewChoice();
        var p = (text ?? "").Split(new[] { ' ', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        bool now = p.Length == 9 && p[0] == "r2";
        if (!now && p.Length != 10 || p.Skip(now ? 1 : 0).Any(x => x.Length != 1 || x[0] < '0' || x[0] > '3')) return c;
        if (now)
        {
            c.Mode = (SpaceViewMode)(p[1][0] - '0');
            c.Radar = p[2] == "1"; c.Camera = p[3] == "1"; c.Signals = p[4] == "1"; c.Strip = p[5] == "1"; c.Ships = p[6] == "1"; c.Timeline = p[7] == "1"; c.Begun = p[8] == "1";
            return c;
        }
        // As MNO 1.2.26 and 1.2.27 kept them, with eleven switches: off stays off, and the map's switch is not turned on a second time.
        if (p[0] == "0") c.Mode = SpaceViewMode.Off;
        c.Begun = p[9] == "1";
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
    internal string Name;           // of a group of ours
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

// What the player's own satellites are to look at: the enemy's ships or base he
// chose on the map, at the place he knows, or else his own force.
internal sealed class SpaceTarget
{
    internal string Name, Place;    // Place: of WorldSpace.AskFor, null for his own force
    internal double Lat, Lon;
    internal bool Field;            // an airfield: a radar satellite tells nothing of it
    internal bool Reach = true;     // pictures from there come to a commander of his rank
    internal string Order;          // what stands on the button that turns a satellite to it
    internal bool May;              // and if it can be pressed
}

// What the map shows besides the satellites themselves.
internal sealed class SpaceScene
{
    internal DateTime Now;                                     // the campaign's; the map may show a later time
    internal IList<SpaceOver> Enemy = new SpaceOver[0], Own = new SpaceOver[0]; // the enemy's looks at the player's force, and ours at the target
    internal IEnumerable<SpaceShip> Ships = new SpaceShip[0];
    internal IEnumerable<SpaceLaunch> Launches = new SpaceLaunch[0];
    internal double[] Force;                                   // where it is: no words over it
}

// Words on the map: a chip with a coloured edge, or two lines under a mark.
internal sealed class SpaceLabel
{
    internal SpaceInk Ink; internal double X, Y; internal string Head, Rest = ""; internal bool Stack;
    internal double Width => Stack ? Math.Max(Head.Length * 6.2, Rest.Length * 5.6) + 10 : Head.Length * 6.1 + Rest.Length * 5.7 + (Rest.Length > 0 ? 23 : 17);
    internal double Height => Stack ? 28 : 20;
    internal string Text => Rest.Length == 0 ? Head : Head + " " + Rest;
}
internal sealed class SpaceStroke { internal SpaceInk Ink; internal int Alpha; internal float Width; internal readonly List<double[]> Lines = new List<double[]>(); }
internal sealed class SpaceArea { internal SpaceInk Ink; internal int Alpha, Layer; internal readonly List<double[]> Rings = new List<double[]>(); }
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
    internal bool Label(SpaceLabel l)
    {
        if (Labels.Any(k => k.X < l.X + l.Width + 2 && l.X < k.X + k.Width + 2 && k.Y < l.Y + l.Height + 2 && l.Y < k.Y + k.Height + 2) ||
            Kept.Any(k => l.X < k[0] + Bracket && k[0] - Bracket < l.X + l.Width && l.Y < k[1] + Bracket && k[1] - Bracket < l.Y + l.Height)) return false;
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
    // Areas of one layer are one shape, without a darker part where two overlap. Each layer above 0 lies over the last, and is fainter than a step.
    internal void Area(SpaceInk ink, double alpha, List<double> ring, int layer = 0)
    {
        int a = layer == 0 ? Rounded(alpha) : Math.Max(1, (int)Math.Round(alpha * 255));
        if (a == 0 || ring.Count < 6) return;
        var s = Areas.FirstOrDefault(k => k.Ink == ink && k.Alpha == a && k.Layer == layer);
        if (s == null) Areas.Add(s = new SpaceArea { Ink = ink, Alpha = a, Layer = layer });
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

// The coming twelve hours as a line: shares of its length, from now on.
internal sealed class SpaceTick { internal SpaceOver Look; internal int Row; internal double Share; internal bool Ours, Focus; }
internal sealed class SpaceLine
{
    internal DateTime Now;
    internal string Title = "", Note = "", Gap; // Gap: null without one
    internal double GapFrom, GapTo;
    internal readonly List<SpaceTick> Ticks = new List<SpaceTick>();
    internal double Share(DateTime t) => (t - Now).TotalHours / SpaceViewRules.AheadHours;
    internal string Hour(int hours) => hours == 0 ? "now" : SpaceViewRules.Clock(Now.AddHours(hours), Now).Substring(0, 5);
    // The mark under the mouse, in pixels along a line so long; the nearest in that row.
    internal SpaceTick Hit(double x, int row, double length, double within = 8) =>
        Ticks.Where(t => t.Row == row && Math.Abs(t.Share * length - x) <= within).OrderBy(t => Math.Abs(t.Share * length - x)).FirstOrDefault();
    // Where the mouse puts the map's time; at the very left it is now.
    internal static double Hours(double x, double length) { double h = Math.Round(x / length * SpaceViewRules.AheadHours * 20) / 20; return h < 0.1 ? 0 : Math.Min(SpaceViewRules.AheadHours, h); }
}

internal static class SpaceViewRules
{
    internal const double CameraHeight = 1.05, RadarHeight = 1.08, SignalsHeight = 1.115, LoopLow = 1.15, LoopHigh = 1.32, FarHeight = 1.40;
    internal const double TailDeg = 72, StepDeg = 2;
    internal const double SoonMinutes = 90;     // "near": a look at the player's forces within this time
    private const int TailSteps = 6;
    private const double Nm = 3440.065;

    internal static double Height(SpaceService s) => s == SpaceService.Camera ? CameraHeight : s == SpaceService.Radar ? RadarHeight : s == SpaceService.Signals ? SignalsHeight : FarHeight;

    internal static SpaceVector Place(SpaceOrbit o, DateTime at, double height)
    {
        o.At(at, out double lat, out double lon);
        return SpaceVector.At(lat, lon, height);
    }

    internal static SpacePicture Draw(SpaceCamera camera, DateTime at, IEnumerable<SpaceCraft> crafts, IEnumerable<SpaceFar> far, SpaceViewChoice choice, SpaceScene scene)
    {
        var p = new SpacePicture();
        if (choice.Mode == SpaceViewMode.Off) return p;
        if (scene.Force != null && camera.Project(SpaceVector.At(scene.Force[0], scene.Force[1]), out double fx, out double fy)) p.Kept.Add(new[] { fx, fy });
        var focus = Focus(scene, at, choice);
        if (focus != null && choice.Strip) Look(p, camera, scene, focus, scene.Enemy.Contains(focus));
        if (choice.Ships)
        {
            // A campaign has fifty of them: each has its ring, the nearest their words.
            int told = 0;
            foreach (var s in scene.Ships.OrderBy(s => s.Nm).ThenByDescending(s => s.Seen)) if (Ship(p, camera, scene.Now, s, choice, told < ShipWords)) told++;
        }
        foreach (var c in crafts)
        {
            bool chosen = focus != null && ReferenceEquals(c.Orbit, focus.Orbit);
            if (!choice.Shows(c.Orbit.Service) || !chosen && !Wanted(c, choice.Mode, scene, at)) continue;
            Craft(p, camera, at, c, choice.Mode == SpaceViewMode.All, chosen ? focus : null, focus != null && choice.Mode == SpaceViewMode.All);
        }
        // The warning satellites have nothing to say until something is launched.
        var hot = at > scene.Now.AddMinutes(1) ? new List<SpaceLaunch>() : scene.Launches.Where(l => (at - l.At).TotalMinutes is double m && m >= 0 && m <= SpaceLaunch.Minutes && !(l.Ours && choice.Mode == SpaceViewMode.Threats)).ToList();
        if (hot.Count > 0)
        {
            foreach (var f in far) if (f.Ours) Far(p, camera, at, f);
            Launches(p, camera, at, hot);
        }
        return p;
    }

    private static bool Wanted(SpaceCraft c, SpaceViewMode mode, SpaceScene scene, DateTime at) =>
        mode == SpaceViewMode.All || (mode == SpaceViewMode.Threats ? !c.Ours && (c.Near || c.Hears)
            : c.Ours && (c.Waiting != null || c.Beam != null || scene.Own.Any(l => ReferenceEquals(l.Orbit, c.Orbit) && l.At >= at.AddMinutes(-2) && l.At <= at.AddMinutes(SoonMinutes))));

    // ---- The look on the map ----------------------------------------------------------

    // The looks the timeline has for this view, in the order of time.
    internal static List<SpaceOver> Looks(SpaceScene s, SpaceViewChoice c) =>
        (c.Mode == SpaceViewMode.Threats ? s.Enemy : c.Mode == SpaceViewMode.Ours ? s.Own : c.Mode == SpaceViewMode.All ? s.Enemy.Concat(s.Own) : new SpaceOver[0])
            .Where(l => c.Shows(l.Orbit.Service) && l.At >= s.Now.AddMinutes(-2)).OrderBy(l => l.At).ToList();

    // The one picked on the timeline; without one the next from the time the map shows. With everything on the map, only a picked one.
    internal static SpaceOver Focus(SpaceScene s, DateTime at, SpaceViewChoice c)
    {
        var looks = Looks(s, c);
        var picked = looks.Where(c.Picked).OrderBy(l => Math.Abs((l.At - c.PickAt).TotalMinutes)).FirstOrDefault();
        return picked ?? (c.Mode == SpaceViewMode.All ? null : looks.FirstOrDefault(l => l.At >= at.AddMinutes(-2)));
    }

    private const double EdgeDeg = 11, SoftDeg = 18;
    private const int SoftLayers = 10;

    // Its strip, as wide as it sees, with soft ends: it does not begin or end there.
    private static void Look(SpacePicture p, SpaceCamera camera, SpaceScene scene, SpaceOver l, bool enemy)
    {
        var o = l.Orbit; var ink = enemy ? SpaceInk.Theirs : SpaceInk.Ours;
        double half = o.SwathNm / 2 / Nm, secondsPerDeg = o.Minutes * 60 / 360;
        SpaceVector Ground(double d, double side)
        {
            DateTime t = l.At.AddSeconds(d * secondsPerDeg);
            var up = Place(o, t, 1); var next = Place(o, t.AddSeconds(20), 1);
            var along = (next + up * -next.Dot(up)).Unit();
            return (up + up.Cross(along) * Math.Tan(side)).Unit();
        }
        // As far as both its edges are on this side of the globe.
        bool There(double d) => camera.Project(Ground(d, half), out _, out _) & camera.Project(Ground(d, -half), out _, out _);
        if (There(0))
        {
            double first = 0, last = 0;
            while (first > -SoftDeg && There(first - 1)) first--;
            while (last < SoftDeg && There(last + 1)) last++;
            for (int i = 0; i < SoftLayers; i++)
            {
                double reach = SoftDeg - i * (SoftDeg - EdgeDeg + 3) / SoftLayers, from = Math.Max(first, -reach), to = Math.Min(last, reach);
                if (to - from < 1) continue;
                var ring = new List<double>();
                void Edge(double d, double side) { camera.Project(Ground(d, side), out double x, out double y); ring.Add(x); ring.Add(y); }
                int steps = (int)Math.Ceiling((to - from) / StepDeg);
                for (int k = 0; k <= steps; k++) Edge(from + (to - from) * k / steps, half);
                for (int k = steps; k >= 0; k--) Edge(from + (to - from) * k / steps, -half);
                p.Area(ink, 0.019, ring, i + 1);
            }
        }
        foreach (double side in new[] { -half, half }) Arc(p, camera, ink, 0.6, 1.2f, d => Ground(d, side), -EdgeDeg, EdgeDeg);
        // An arrow head: the way it flies.
        if (camera.Project(Ground(EdgeDeg, 0), out double ax, out double ay) & camera.Project(Ground(EdgeDeg - 1, 0.012), out double bx, out double by) & camera.Project(Ground(EdgeDeg - 1, -0.012), out double cx, out double cy))
            p.Line(ink, 0.7, 1.6f, new List<double> { bx, by, ax, ay, cx, cy });
        // What it is and when, where there is room for it in the strip, off the force itself.
        var chip = new SpaceLabel { Ink = ink, Head = (enemy ? "Enemy " : "Our ") + Short(o.Service), Rest = Clock(l.At, scene.Now) + ", " + In(l.At - scene.Now) };
        foreach (double d in new[] { -9.0, 9, -6, 6, -12, 12, -3.5, 3.5 })
        {
            if (!camera.Project(Ground(d, 0), out double x, out double y)) continue;
            chip.X = x - chip.Width / 2; chip.Y = y - 10;
            if (chip.X > 4 && chip.Y > 4 && chip.X + chip.Width < camera.Width - 4 && chip.Y + chip.Height < camera.Height - 4 && p.Label(chip)) break;
        }
        // Where the force will be by then, when it is on its way.
        if (!enemy || !l.Sailed || !camera.Project(SpaceVector.At(l.Lat, l.Lon), out double fx, out double fy)) return;
        p.Area(ink, 0.19, Round(fx, fy, 8)); p.Line(ink, 0.95, 1.8f, Round(fx, fy, 8));
        var you = new SpaceLabel { Ink = SpaceInk.Plain, Head = "You are here at " + Clock(l.At, scene.Now) };
        foreach (var (dx, dy) in new[] { (16.0, 8.0), (-16 - you.Width, 8), (16, -28), (-16 - you.Width, -28), (18, 22) }) { you.X = fx + dx; you.Y = fy + dy; if (p.Label(you)) break; }
    }

    private static string Short(SpaceService s) => s == SpaceService.Radar ? "radar" : s == SpaceService.Camera ? "camera" : "signals";
    private static string In(TimeSpan t) => t.TotalMinutes < 1 ? "now" : "in " + Age(t);
    internal static string Age(TimeSpan t) { double m = Math.Max(0, Math.Floor(t.TotalMinutes + 0.01)); return m < 60 ? m.ToString("0") + " min" : Math.Floor(m / 60).ToString("0") + " h " + (m % 60).ToString("00"); }

    // ---- Ships -----------------------------------------------------------------------

    // A ring round the place that empties as the report gets older, and under it
    // what was seen, by which satellites and how long ago.
    internal const int ShipWords = 10;
    private static bool Ship(SpacePicture p, SpaceCamera camera, DateTime now, SpaceShip s, SpaceViewChoice choice, bool words)
    {
        double hours = (now - s.Seen).TotalHours;
        if (hours < -0.02 || hours > SpaceShip.Hours || !choice.Shows(s.By) || choice.Mode == (s.Ours ? SpaceViewMode.Ours : SpaceViewMode.Threats)) return false;
        if (!camera.Project(SpaceVector.At(s.Lat, s.Lon), out double x, out double y) || x < 0 || y < 0 || x > camera.Width || y > camera.Height) return false;
        var ink = s.Ours ? SpaceInk.Theirs : SpaceInk.Ours; // whose satellites
        double left = 1 - Math.Max(0, hours) / SpaceShip.Hours;
        const double R = SpacePicture.Bracket;
        p.Kept.Add(new[] { x, y });
        p.Line(ink, 0.2, 1.2f, Round(x, y, R));
        p.Line(ink, 0.45 + 0.5 * left, 2.2f, Round(x, y, R, left));
        if (!words) return false;
        var l = new SpaceLabel { Ink = ink, Stack = true, Y = y + R + 3 }; // under it: names stand beside the map's symbols
        Words(s, now, out l.Head, out l.Rest);
        l.X = x - l.Width / 2;
        return p.Label(l);
    }

    internal static void Words(SpaceShip s, DateTime now, out string head, out string rest)
    {
        // Listeners hear a radar. What carries it they do not see.
        head = s.Ours ? (s.Name ?? "You") + (s.By == SpaceService.Signals ? " heard here" : " seen here")
            : s.By == SpaceService.Signals ? "radar heard" : s.Ships <= 0 ? "ships" : s.Ships == 1 ? "1 ship" : s.Ships + " ships";
        rest = (s.By == SpaceService.Signals && !s.Ours ? "" : Short(s.By) + ", ") + Age(now - s.Seen);
    }

    // ---- Launches ----------------------------------------------------------------------

    // All a warning satellite shows: the place of a launch, and the satellite that saw it.
    private static void Launches(SpacePicture p, SpaceCamera camera, DateTime at, IEnumerable<SpaceLaunch> launches)
    {
        foreach (var l in launches.OrderByDescending(l => l.At))
        {
            if (!camera.Project(SpaceVector.At(l.Lat, l.Lon), out double x, out double y)) continue;
            p.Line(SpaceInk.Waiting, 1, 2f, Round(x, y, 7));
            p.Line(SpaceInk.Waiting, 0.6, 1.3f, Round(x, y, 14));
            p.Label(new SpaceLabel { Ink = SpaceInk.Waiting, X = x + 18, Y = y - 10, Head = l.Ours ? "Our launch" : "Missile launch", Rest = Clock(l.At, at) });
            var eye = p.Marks.Where(m => m.Far != null && m.Far.Ours).OrderBy(m => (m.X - x) * (m.X - x) + (m.Y - y) * (m.Y - y)).FirstOrDefault();
            if (eye != null) p.Line(SpaceInk.Waiting, 0.6, 1.3f, new List<double> { eye.X, eye.Y, x, y });
        }
    }

    // ---- The satellites ----------------------------------------------------------------

    // One symbol for a group, with the way it came. look: the look on the map is its own.
    private static void Craft(SpacePicture p, SpaceCamera camera, DateTime at, SpaceCraft c, bool all, SpaceOver look, bool behind)
    {
        var o = c.Orbit;
        double height = Height(o.Service), strength = look != null ? 1 : behind ? 0.45 : 0.85, secondsPerDeg = o.Minutes * 60 / 360, tail = all ? TailDeg : look != null ? 42 : 26;
        var ink = c.Ours ? SpaceInk.Ours : SpaceInk.Theirs;
        float width = look != null ? 2.4f : 1.7f;
        for (int part = 0; part < TailSteps; part++)
        {
            double from = -tail * part / TailSteps, to = -tail * (part + 1) / TailSteps;
            Arc(p, camera, ink, strength * 0.9 * Math.Pow(1 - (part + 0.35) / TailSteps, 1.3), width, d => Place(o, at.AddSeconds(d * secondsPerDeg), height), from, to);
        }
        // The way it still has to go to the look, half a round of it at most.
        if (look != null && look.At > at) Arc(p, camera, ink, 0.34, 1.4f, d => Place(o, at.AddSeconds(d * secondsPerDeg), height), 0, Math.Min(180, (look.At - at).TotalSeconds / secondsPerDeg + EdgeDeg));

        var here = Place(o, at, height);
        if (!camera.Project(here, out double x, out double y)) return;
        camera.Project(Place(o, at.AddSeconds(20), height), out double nx, out double ny);
        Symbol(p, o.Service, ink, 0.95 * Math.Max(0.6, strength), x, y, nx - x, ny - y, look != null ? 1.05 : 0.8, c.Blind != null);
        p.Marks.Add(new SpaceMark { Craft = c, X = x, Y = y });
        // It hears a group of ours that radiates: this moment, not a forecast.
        if (c.Hears) p.Label(new SpaceLabel { Ink = ink, Head = "Hears your radars", X = x + 18, Y = y - 10 });
        // Pictures taken and not with the player yet.
        if (c.Waiting is DateTime until && until > at) p.Line(SpaceInk.Waiting, 0.9, 1.6f, Round(x, y, 19));
        if (c.Beam != null)
            for (int i = 1; i < c.Beam.Count; i++)
                if (camera.Project(c.Beam[i - 1], out double x0, out double y0) & camera.Project(c.Beam[i], out double x1, out double y1))
                    p.Line(SpaceInk.Waiting, 0.9, 2f, new List<double> { x0, y0, x1, y1 });
    }

    // Seen from above, flying along (ux, uy): a radar satellite with its long
    // antenna across, a camera satellite as a tube with two wings, a listener as a
    // cross of antennas. Hollow while it sees nothing where it is.
    internal static void Symbol(SpacePicture p, SpaceService s, SpaceInk ink, double alpha, double x, double y, double ux, double uy, double size, bool hollow = false)
    {
        double n = Math.Sqrt(ux * ux + uy * uy);
        if (n < 1e-6) { ux = 1; uy = 0; } else { ux /= n; uy /= n; }
        List<double> At(params double[] q)
        {
            var r = new List<double>();
            for (int i = 0; i < q.Length; i += 2) { double a = q[i] * size, b = q[i + 1] * size; r.Add(x + a * ux - b * uy); r.Add(y + a * uy + b * ux); }
            return r;
        }
        void Box(double x0, double y0, double x1, double y1, double fill)
        {
            if (fill > 0) p.Area(ink, fill * alpha, At(x0, y0, x1, y0, x1, y1, x0, y1));
            p.Line(ink, alpha, 1.3f, At(x0, y0, x1, y0, x1, y1, x0, y1, x0, y0));
        }
        double body = hollow ? 0 : 1, wing = hollow ? 0 : 0.35;
        if (s == SpaceService.Radar) { Box(-3.5, -16, 3.5, -4, wing); Box(-3.5, 4, 3.5, 16, wing); Box(-5, -4, 5, 4, body); }
        else if (s == SpaceService.Camera) { Box(-3.5, -16, 3.5, -7, wing); Box(-3.5, 7, 3.5, 16, wing); p.Line(ink, alpha, 1.3f, At(0, -7, 0, -4)); p.Line(ink, alpha, 1.3f, At(0, 4, 0, 7)); Box(-8, -4, 7, 4, body); Box(7, -2.5, 11, 2.5, 0); }
        else
        {
            foreach (int side in new[] { -1, 1 }) p.Line(ink, alpha, 1.4f, At(-12, -12 * side, 12, 12 * side));
            var disc = Round(x, y, 5 * size);
            if (!hollow) p.Area(ink, alpha, disc);
            p.Line(ink, alpha, 1.3f, disc);
        }
    }

    // From the top, clockwise; share: as much of it as is left.
    private static List<double> Round(double x, double y, double r, double share = 1)
    {
        var ring = new List<double>(); int n = Math.Max(2, (int)Math.Ceiling((r > 10 ? 24 : 12) * share));
        for (int i = 0; i <= n; i++) { double a = 2 * Math.PI * share * i / n; ring.Add(x + r * Math.Sin(a)); ring.Add(y - r * Math.Cos(a)); }
        return ring;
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
            p.Area(ink, 0.3 + 0.5 * f.Level, new List<double> { x, y - 5.2, x + 4.8, y + 3.6, x - 4.8, y + 3.6 });
            p.Marks.Add(new SpaceMark { Far = f, X = x, Y = y });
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

    // ---- The timeline ------------------------------------------------------------------

    internal static readonly SpaceService[] Rows = { SpaceService.Radar, SpaceService.Camera, SpaceService.Signals };

    // force: the player's, whose the enemy's looks are; target: what ours look at.
    internal static SpaceLine Timeline(SpaceScene s, DateTime at, SpaceViewChoice c, string force, bool sails, bool knows, SpaceTarget target, double delayMinutes)
    {
        var line = new SpaceLine { Now = s.Now }; var focus = Focus(s, at, c);
        foreach (var l in Looks(s, c)) line.Ticks.Add(new SpaceTick { Look = l, Ours = !s.Enemy.Contains(l), Row = Array.IndexOf(Rows, l.Orbit.Service), Share = line.Share(l.At), Focus = ReferenceEquals(l, focus) });
        line.Ticks.RemoveAll(t => t.Row < 0 || t.Share < 0 || t.Share > 1);
        DateTime to = s.Now.AddHours(AheadHours), a, b;
        string Longest(IEnumerable<SpaceOver> looks) { Gap(looks, s.Now, to, out a, out b); return Age(b - a) + (b == to ? " or more" : ""); }
        // Radars and cameras, also those the player took off the map: he must not take himself for unseen.
        if (c.Mode == SpaceViewMode.Threats || c.Mode == SpaceViewMode.Ours)
        {
            bool ours = c.Mode == SpaceViewMode.Ours;
            line.Gap = (ours ? "no picture for " : "unseen if silent for ") + Longest((ours ? s.Own : s.Enemy).Where(l => l.Orbit.Service != SpaceService.Signals));
            line.GapFrom = line.Share(a); line.GapTo = line.Share(b);
        }
        string along = sails ? ", along its route" : "";
        if (c.Mode == SpaceViewMode.Threats)
        {
            line.Title = "Enemy looks at " + force + along;
            line.Note = knows ? "He knows where your ships are anyway. To change that: F11, Space, \"The enemy\"."
                : "A look gives him your place, and he plans on it. If you radiate, the longest time unseen is " + Longest(s.Enemy) + ", from " + Clock(a, s.Now) + ".";
        }
        else if (c.Mode == SpaceViewMode.Ours)
        {
            line.Title = "Our looks at " + (target?.Name ?? force);
            line.Note = target != null && !target.Reach ? "Too far off for your rank: from there you get only the pictures you ask for."
                : "Pictures reach you about " + delayMinutes.ToString("0") + " min after a look. " + (target?.Place == null ? "Choose an enemy on the map to see the looks at him." : "Signals only if he radiates.");
        }
        else
        {
            line.Title = "Looks at " + force + along + (target?.Place != null ? ", ours at " + target.Name : "");
            line.Note = "Click a mark to see its strip on the map.";
        }
        return line;
    }

    // The card beside an enemy the player chose: the next looks at him.
    internal static List<string[]> Card(SpaceScene s, SpaceTarget target, double delayMinutes)
    {
        var lines = new List<string[]>();
        foreach (var l in s.Own.Where(l => l.At >= s.Now.AddMinutes(-2)).Take(3))
            lines.Add(new[] { Clock(l.At, s.Now) + "  " + Short(l.Orbit.Service), !target.Reach ? "not for you" : target.Field && l.Orbit.Service == SpaceService.Radar ? "ships near it, not the airfield" : (l.Orbit.Service == SpaceService.Signals ? "if he radiates, by " : "picture by ") + Clock(l.At.AddMinutes(delayMinutes), s.Now) });
        if (lines.Count == 0) lines.Add(new[] { "None", "in the next " + AheadHours.ToString("0") + " hours" });
        return lines;
    }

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
