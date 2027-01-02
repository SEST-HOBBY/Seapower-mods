using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Sest.RuntimeFixes;

// A picture of the GCO satellites as SpaceView.cs draws them, without the game:
// the same rules, orbits and passes, as SVG over a globe drawn elsewhere.
// Usage: SpaceViewPreview <out.svg> <background.png> <lat> <lon> <pixels to an Earth radius> <width> <height> <mode 1 threats|2 all|3 coverage> <yyyy-MM-ddTHH:mm> [hours ahead] [launch]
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
        double ahead = a.Length > 9 ? D(9) : 0; DateTime now = at; at = now.AddHours(ahead); choice.Hours = ahead;
        var way = SpaceRoute.Of(forces[0][0], forces[0][1], now, now, 60, new[] { (15.0, 133.0, false), (19.0, 143.0, false) }, now.AddHours(13));
        foreach (var c in crafts)
        {
            c.Near = forces.Any(f => SpaceViewRules.Over(passes.Where(p => ReferenceEquals(p.Orbit, c.Orbit)), f[0], f[1], at, at.AddMinutes(SpaceViewRules.SoonMinutes)).Count > 0);
            c.Orbit.At(at, out double la, out double lo);
            if (c.Orbit.Service == SpaceService.Camera && SpaceOrbit.Sun(la, lo, at) < SpacePass.Light) c.Blind = "night below";
        }
        List<SpaceOver> Looks(bool ours, SpaceRoute r) => SpaceViewRules.Over(passes.Where(q => crafts.First(c => ReferenceEquals(c.Orbit, q.Orbit)).Ours == ours), r, now, now.AddHours(SpaceViewRules.AheadHours));
        // Made up for the picture: what our satellites found, a group of ours the enemy's saw, and the contact chosen on the map.
        var target = choice.Mode == SpaceViewMode.Ours ? new SpaceTarget { Name = "the contact you chose", Place = "c:1", Lat = 18.2, Lon = 113.0, May = true, Order = "Turn a satellite to it: 2 h, 3 left today" } : new SpaceTarget { Name = "Task Force 70", Lat = forces[0][0], Lon = forces[0][1] };
        var scene = new SpaceScene
        {
            Now = now, Enemy = Looks(false, way), Own = Looks(true, target.Place == null ? way : new SpaceRoute(target.Lat, target.Lon, now)), Force = forces[0],
            Ships = new[]
            {
                new SpaceShip { Lat = 18.2, Lon = 113.0, Ships = 6, By = SpaceService.Camera, Seen = now.AddMinutes(-48) }, new SpaceShip { Lat = 25.5, Lon = 121.5, Ships = 3, By = SpaceService.Radar, Seen = now.AddMinutes(-130) },
                new SpaceShip { Lat = 9.5, Lon = 117.0, By = SpaceService.Signals, Seen = now.AddMinutes(-25) }, new SpaceShip { Ours = true, Name = "TG 70.4", Lat = forces[2][0], Lon = forces[2][1], By = SpaceService.Radar, Seen = now.AddMinutes(-36) }
            },
            Launches = a.Length > 10 ? new[] { new SpaceLaunch { Lat = 38.5, Lon = 112.5, At = now.AddMinutes(-4) } } : new SpaceLaunch[0]
        };
        var clock = System.Diagnostics.Stopwatch.StartNew();
        SpacePicture p = null;
        for (int i = 0; i < 200; i++) p = SpaceViewRules.Draw(camera, at, crafts, far, choice, scene);
        Console.WriteLine("drawn in " + (clock.Elapsed.TotalMilliseconds / 200).ToString("0.00") + " ms; " + p.Strokes.Count + " strokes, " + p.Areas.Count + " areas, " + p.Strokes.Sum(s => s.Lines.Sum(l => l.Length / 2)) + " points, " + p.Marks.Count + " marks");
        string[] ink = { "#6ec8ff", "#ff6a58", "#ffc04a", "#dfe7ee" };
        const string Font = "font-family='Liberation Sans,Arial'";
        var t = new StringBuilder("<svg xmlns='http://www.w3.org/2000/svg' xmlns:xlink='http://www.w3.org/1999/xlink' width='" + w + "' height='" + h + "'><image xlink:href='" + Path.GetFileName(a[1]) + "' width='" + w + "' height='" + h + "'/>");
        string O(int alpha) => (alpha / 255.0).ToString("0.000", CultureInfo.InvariantCulture);
        void Ink(SpacePicture q)
        {
            foreach (var s in q.Areas) foreach (var r in s.Rings) t.Append("<polygon fill='" + ink[(int)s.Ink] + "' fill-opacity='" + O(s.Alpha) + "' points='" + Points(r) + "'/>");
            foreach (var s in q.Strokes) foreach (var l in s.Lines) t.Append("<polyline fill='none' stroke='" + ink[(int)s.Ink] + "' stroke-opacity='" + O(s.Alpha) + "' stroke-width='" + N(s.Width) + "' points='" + Points(l) + "'/>");
        }
        string Points(double[] l) => string.Join(" ", Enumerable.Range(0, l.Length / 2).Select(i => N(l[2 * i]) + "," + N(l[2 * i + 1])));
        void Box(double x, double y, double wide, double high, string fill, double o, double r = 3, string edge = "none") => t.Append("<rect x='" + N(x) + "' y='" + N(y) + "' rx='" + N(r) + "' width='" + N(wide) + "' height='" + N(high) + "' fill='" + fill + "' fill-opacity='" + o.ToString("0.00", CultureInfo.InvariantCulture) + "' stroke='" + edge + "'/>");
        void Say(double x, double y, string s, double size, string fill, bool bold = false, string anchor = "start") => t.Append("<text x='" + N(x) + "' y='" + N(y) + "' " + Font + " font-size='" + N(size) + "' font-weight='" + (bold ? "bold" : "normal") + "' fill='" + fill + "' text-anchor='" + anchor + "'>" + s + "</text>");
        Ink(p);
        foreach (var l in p.Labels)
        {
            Box(l.X, l.Y, l.Width, l.Height, "#101418", .75, 2);
            if (l.Stack) { Say(l.X + l.Width / 2, l.Y + 12, l.Head, 11.5, "#f2f5f8", true, "middle"); Say(l.X + l.Width / 2, l.Y + 24, l.Rest, 11, "#b7c2cc", false, "middle"); continue; }
            Box(l.X, l.Y, 3, l.Height, ink[(int)l.Ink], 1, 0);
            Say(l.X + 7, l.Y + 14, l.Head, 11.5, "#f2f5f8", true); Say(l.X + 13 + l.Head.Length * 6.4, l.Y + 14, l.Rest, 11, "#b7c2cc");
        }
        // The panel and the card as SpaceView.cs lays them out.
        if (target.Place != null && camera.Project(SpaceVector.At(target.Lat, target.Lon), out double cx, out double cy))
        {
            var lines = SpaceViewRules.Card(scene, target, 20); double left = cx - 334, top = cy + 8;
            Box(left, top, 300, 62 + 15 * lines.Count, "#0d1217", .92, 4, "#3a4650"); Say(left + 11, top + 20, "Satellites over " + target.Name, 12.5, "#fff", true);
            for (int i = 0; i < lines.Count; i++) { Say(left + 11, top + 39 + 15 * i, lines[i][0], 12, ink[0], true); Say(left + 118, top + 39 + 15 * i, lines[i][1], 12, "#b7c2cc"); }
            Box(left + 11, top + 30 + 15 * lines.Count, 278, 24, "#33404b", 1, 3, "#55636f"); Say(left + 150, top + 46 + 15 * lines.Count, target.Order, 11, "#fff", false, "middle");
        }
        var line = SpaceViewRules.Timeline(scene, at, choice, "Task Force 70", way.Moves, false, target, 20);
        double px = 64, py = h - 60 - 168, lx = px + 9 + 84, ly = py + 56;
        Box(px, py, 682, 168, "#0d1217", .92, 4, "#3a4650");
        double bx = px + 9; int nth = 0;
        foreach (string s in new[] { "Threats to me", "My coverage", "All", "Off", "Timeline", "Strip", "Ships" })
        {
            bool on = nth >= 4 || nth == (choice.Mode == SpaceViewMode.Threats ? 0 : choice.Mode == SpaceViewMode.Ours ? 1 : 2); if (nth++ == 4) bx += 10;
            double wide = s.Length * 5.9 + 14; Box(bx, py + 7, wide, 20, on ? "#d98b2b" : "#26313a", on ? .85 : 1, 2); Say(bx + wide / 2, py + 21, s, 11, "#fff", false, "middle"); bx += wide + 2;
        }
        Say(px + 11, py + 46, line.Title, 12.5, "#fff", true); Say(px + 667, py + 46, ahead > 0 ? "The map shows " + SpaceViewRules.Clock(at, now) + "   [Back to now]" : "Now " + SpaceViewRules.Clock(at, now), 12, ahead > 0 ? ink[2] : "#b7c2cc", false, "end");
        if (line.Gap != null)
        {
            bool ours = choice.Mode == SpaceViewMode.Ours; double g0 = lx + line.GapFrom * 560, g1 = lx + line.GapTo * 560, need = line.Gap.Length * 6.4 + 12, mid = Math.Max(lx + need / 2, Math.Min(lx + 560 - need / 2, (g0 + g1) / 2));
            Box(g0, ly, g1 - g0, 63, ours ? "#a8b2bc" : "#63c98a", .2); Box(mid - need / 2, ly + 22, need, 18, "#141b21", .82); Say(mid, ly + 35, line.Gap, 11.5, ours ? "#c3ccd4" : "#9be8b8", true, "middle");
        }
        for (int i = 0; i < 3; i++)
        {
            Box(lx, ly + 21 * i + 10, 560, 1, "#fff", .19, 0); var symbol = new SpacePicture(); SpaceViewRules.Symbol(symbol, SpaceViewRules.Rows[i], SpaceInk.Plain, 1, px + 19, ly + 21 * i + 10.5, 1, 0, 0.55); Ink(symbol);
            Box(px + 30, ly + 21 * i + 1, 54, 19, "#d98b2b", .85, 2); Say(px + 57, ly + 21 * i + 14, new[] { "Radar", "Camera", "Signals" }[i], 11, "#fff", false, "middle");
        }
        foreach (var k in line.Ticks) { double x = lx + k.Share * 560, y = ly + 21 * k.Row; if (k.Focus) Box(x - 7, y + 1, 14, 19, "#fff", .19, 2, "#fff"); Box(x - 3, y + 4, 6, 13, ink[k.Ours ? 0 : 1], k.Row == 2 ? .59 : 1, 1.5); }
        for (int i = 0; i <= 6; i++) Say(lx + i * 560 / 6.0, ly + 75, line.Hour(2 * i), 11, "#c3ccd4", false, "middle");
        Box(lx + ahead / 12 * 560 - 1, ly, 2, 64, ink[2], 1, 0);
        Say(px + 11, ly + 98, line.Note, 11.5, "#b7c2cc");
        File.WriteAllText(a[0], t.Append("</svg>").ToString());
    }
}
