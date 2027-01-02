using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Sest.RuntimeFixes;

// A picture of the GCO satellites as SpaceView.cs draws them, without the game:
// the same rules, orbits and passes, as SVG over a globe drawn elsewhere.
// Usage: SpaceViewPreview <out.svg> <background.png> <lat> <lon> <pixels to an Earth radius> <width> <height> <mode 1|2> <yyyy-MM-ddTHH:mm> [hover]
static class SpaceViewPreview
{
    static string N(double v) => v.ToString("0.#", CultureInfo.InvariantCulture);
    static void Main(string[] a)
    {
        double D(int i) => double.Parse(a[i], CultureInfo.InvariantCulture);
        double lat = D(2), lon = D(3), scale = D(4), w = D(5), h = D(6);
        var at = DateTime.ParseExact(a[8], "yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture);
        var camera = new SpaceCamera(lat, lon, scale, 0, 0, -scale, w / 2, h / 2, w, h);
        var choice = new SpaceViewChoice { Mode = (SpaceViewMode)int.Parse(a[7]) };
        var war = new SpaceWar();
        var nations = new Dictionary<bool, string[]> { [true] = new[] { "US", "Japan" }, [false] = new[] { "China", "Russia" } };
        var forces = new List<double[]> { new[] { 20.5, 124.0 }, new[] { 14.0, 130.5 }, new[] { 27.0, 131.0 } };
        var crafts = new List<SpaceCraft>(); var passes = new List<SpacePass>(); var far = new List<SpaceFar>();
        foreach (bool ours in new[] { true, false })
        {
            foreach (var g in war.Groups(nations[ours]))
            {
                var o = SpaceOrbit.Of(g, ours ? "blue" : "red", "preview");
                crafts.Add(new SpaceCraft { Orbit = o, Satellites = g.Satellites, Ours = ours });
                SpacePass.Into(passes, o, at.AddMinutes(-15), at.AddHours(13));
            }
            foreach (string n in nations[ours]) if (war.Count(new[] { n }, SpaceService.Warning) is int k && k > 0) far.Add(new SpaceFar { Nation = n, Ours = ours, Loop = n == "Russia", Satellites = k, Level = 1 });
        }
        foreach (var c in crafts)
        {
            c.Near = forces.Any(f => SpaceViewRules.Over(passes.Where(p => ReferenceEquals(p.Orbit, c.Orbit)), f[0], f[1], at, at.AddMinutes(SpaceViewRules.SoonMinutes)).Count > 0);
            c.Orbit.At(at, out double la, out double lo);
            if (c.Orbit.Service == SpaceService.Camera && SpaceOrbit.Sun(la, lo, at) < SpacePass.Light) c.Blind = "night below";
        }
        List<SpaceOver> Looks(bool ours) => SpaceViewRules.Over(passes.Where(q => crafts.First(c => ReferenceEquals(c.Orbit, q.Orbit)).Ours == ours), forces[0][0], forces[0][1], at, at.AddHours(SpaceViewRules.AheadHours));
        // Made up for the picture: what our satellites found, and a group of ours the enemy's saw.
        var scene = new SpaceScene
        {
            Passes = Looks(true).Concat(Looks(false)).ToList(), Ours = o => crafts.First(c => ReferenceEquals(c.Orbit, o)).Ours,
            Ships = new[]
            {
                new SpaceShip { Lat = 18.2, Lon = 113.0, Ships = 6, By = SpaceService.Camera, Seen = at.AddMinutes(-48) }, new SpaceShip { Lat = 25.5, Lon = 121.5, Ships = 3, By = SpaceService.Radar, Seen = at.AddMinutes(-130) },
                new SpaceShip { Lat = 9.5, Lon = 117.0, By = SpaceService.Signals, Seen = at.AddMinutes(-25) }, new SpaceShip { Ours = true, Lat = forces[2][0], Lon = forces[2][1], By = SpaceService.Radar, Seen = at.AddMinutes(-36) }
            },
            Launches = a.Length > 10 ? new[] { new SpaceLaunch { Lat = 38.5, Lon = 112.5, At = at.AddMinutes(-4) } } : new SpaceLaunch[0]
        };
        var clock = System.Diagnostics.Stopwatch.StartNew();
        SpacePicture p = null;
        for (int i = 0; i < 200; i++) p = SpaceViewRules.Draw(camera, at, crafts, far, choice, scene);
        Console.WriteLine("drawn in " + (clock.Elapsed.TotalMilliseconds / 200).ToString("0.00") + " ms; " + p.Strokes.Count + " strokes, " + p.Areas.Count + " areas, " + p.Strokes.Sum(s => s.Lines.Sum(l => l.Length / 2)) + " points, " + p.Marks.Count + " marks, near: " + crafts.Count(c => c.Near && !c.Ours));
        string[] ink = { "#6ec8ff", "#ff6a58", "#ffc04a" };
        var t = new StringBuilder("<svg xmlns='http://www.w3.org/2000/svg' xmlns:xlink='http://www.w3.org/1999/xlink' width='" + w + "' height='" + h + "'><image xlink:href='" + Path.GetFileName(a[1]) + "' width='" + w + "' height='" + h + "'/>");
        string Points(double[] l) => string.Join(" ", Enumerable.Range(0, l.Length / 2).Select(i => N(l[2 * i]) + "," + N(l[2 * i + 1])));
        foreach (var s in p.Areas) foreach (var r in s.Rings) t.Append("<polygon fill='" + ink[(int)s.Ink] + "' fill-opacity='" + (s.Alpha / 255.0).ToString("0.00", CultureInfo.InvariantCulture) + "' points='" + Points(r) + "'/>");
        foreach (var s in p.Strokes) foreach (var l in s.Lines) t.Append("<polyline fill='none' stroke='" + ink[(int)s.Ink] + "' stroke-opacity='" + (s.Alpha / 255.0).ToString("0.00", CultureInfo.InvariantCulture) + "' stroke-width='" + N(s.Width) + "' points='" + Points(l) + "'/>");
        foreach (var l in p.Labels) t.Append("<rect x='" + N(l.X) + "' y='" + N(l.Y) + "' rx='2' width='" + N(l.Width) + "' height='16' fill='#101418' fill-opacity='.75'/><text x='" + N(l.X + 4) + "' y='" + N(l.Y + 12) + "' font-family='Liberation Sans,Arial' font-size='11' fill='" + ink[(int)l.Ink] + "'>" + l.Text + "</text>");
        void Box(double x, double y, List<string> lines)
        {
            t.Append("<rect x='" + N(x) + "' y='" + N(y) + "' rx='3' width='" + N(lines.Max(l => l.Length) * 6.4 + 16) + "' height='" + N(lines.Count * 17 + 8) + "' fill='#101418' fill-opacity='.88'/>");
            for (int i = 0; i < lines.Count; i++) t.Append("<text x='" + N(x + 8) + "' y='" + N(y + 17 + i * 17) + "' font-family='Liberation Sans,Arial' font-size='12' font-weight='" + (i == 0 ? "bold" : "normal") + "' fill='" + (i == 0 ? "#fff" : "#cdd4dc") + "'>" + lines[i] + "</text>");
        }
        Box(14, h - 190, SpaceViewRules.Panel("Task Force 70", Looks(false), Looks(true), at));
        var mark = p.Marks.Where(m => m.Craft != null && !m.Craft.Ours && m.Craft.Near).OrderBy(m => Math.Abs(m.X - w / 2) + Math.Abs(m.Y - h / 2)).FirstOrDefault();
        if (mark != null && a.Length > 9) Box(mark.X + 18, mark.Y - 60, SpaceViewRules.Words(mark.Craft, at, Looks(false).FirstOrDefault(l => ReferenceEquals(l.Orbit, mark.Craft.Orbit)), "Task Force 70", 20, at.AddHours(12)).Split('\n').ToList());
        File.WriteAllText(a[0], t.Append("</svg>").ToString());
    }
}
