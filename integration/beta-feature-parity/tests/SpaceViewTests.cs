using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using Sest.RuntimeFixes;

// The satellites as orbits round GCO's globe (SpaceViewRules.cs, SpaceView.cs):
// the picture against the game's own globe projection, the looks against the
// orbits themselves, and every member SpaceView binds on the real
// DynamicCampaignMod.dll. Built with the Runtime's sources. Nothing is drawn;
// SpaceViewPreview.cs makes a picture. The campaign's side is in WorldSpaceTests.cs.
// Usage: SpaceViewTests <flat refs> <DynamicCampaignMod.dll>
static class SpaceViewTests
{
    static int checks;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception(why); }
    static readonly DateTime start = new DateTime(2028, 3, 1, 3, 0, 0);
    const double Nm = 3440.065;

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Choices(); Globe(); Picture(); Scene(); Looks(); Ways(); Text();
        Members(Assembly.LoadFrom(Path.GetFullPath(args[1])));
        Console.WriteLine("Space view: " + checks + " checks passed.");
    }

    static List<SpaceCraft> Crafts(bool ours, params string[] nations) =>
        new SpaceWar().Groups(nations).Select(g => new SpaceCraft { Orbit = SpaceOrbit.Of(g, ours ? "blue" : "red", "test"), Satellites = g.Satellites, Ours = ours }).ToList();
    static SpaceCamera Camera(double lat, double lon, double scale = 400) => new SpaceCamera(lat, lon, scale, 0, 0, -scale, 800, 450, 1600, 900);

    static void Choices()
    {
        var c = new SpaceViewChoice { Mode = SpaceViewMode.Ours, Radar = false, Strip = false, Timeline = false, Begun = true, Hours = 5, PickOrbit = "x" };
        var d = SpaceViewChoice.Parse(c.Encode());
        Check(d.Mode == SpaceViewMode.Ours && !d.Radar && d.Camera && d.Signals && !d.Strip && d.Ships && !d.Timeline && d.Begun && d.Hours == 0 && d.PickOrbit == null, "the choices are kept, the time ahead and the picked look are not");
        foreach (string bad in new[] { null, "", "x", "9 1 1 1 1 1 1", "2 1 1 1 1 1", "r2 1 1 1 1 1 1 1", "r2 4 1 1 1 1 1 1 1", "r3 1 1 1 1 1 1 1 1", "2 1 1 1 1 1 1 1 1 1 1" }) Check(SpaceViewChoice.Parse(bad).Encode() == new SpaceViewChoice().Encode(), "anything else is the usual choice: " + bad);
        // The file of 1.2.26: its views are gone; off stays off, and the map's own switch is not touched again.
        d = SpaceViewChoice.Parse("2 1 0 1 1 1 1 1 1 1"); Check(d.Mode == SpaceViewMode.Threats && d.Camera && d.Begun, "the old file is read");
        d = SpaceViewChoice.Parse("0 1 1 1 1 1 1 1 1 0"); Check(d.Mode == SpaceViewMode.Off && !d.Begun, "and off stays off");
        Check(new SpaceViewChoice().Mode == SpaceViewMode.Threats, "it opens with who sees me");
    }

    static void Globe()
    {
        // On the ground a place is where the game's own globe has it.
        var random = new Random(4);
        for (int i = 0; i < 300; i++)
        {
            double lat = random.NextDouble() * 170 - 85, lon = random.NextDouble() * 360 - 180, a = random.NextDouble() * 178 - 89, o = random.NextDouble() * 360 - 180;
            Game(lat, lon, a, o, out double gx, out double gy, out bool there);
            bool seen = Camera(lat, lon).Project(SpaceVector.At(a, o), out double x, out double y);
            Check(Math.Abs(x - (800 + gx * 400)) < 0.01 && Math.Abs(y - (450 - gy * 400)) < 0.01 && seen == there, "as the game's globe: " + a + " " + o + " from " + lat + " " + lon);
        }
        var c = Camera(0, 0);
        Check(c.Project(SpaceVector.At(0, 0, 1.4), out double x0, out double y0) && x0 == 800 && y0 == 450, "straight above the middle, height does not show");
        Check(c.Project(SpaceVector.At(0, 80, 1.4), out x0, out y0) && x0 > 800 + 400 * 1.3, "near the edge it stands off the globe");
        Check(!c.Project(SpaceVector.At(0, 130, 1.05), out _, out _) && c.Project(SpaceVector.At(0, 110, 1.4), out _, out _), "behind the Earth it is hidden, past its edge not");
        Check(SpaceViewRules.CameraHeight < SpaceViewRules.RadarHeight && SpaceViewRules.RadarHeight < SpaceViewRules.SignalsHeight && SpaceViewRules.SignalsHeight < SpaceViewRules.LoopLow && SpaceViewRules.LoopHigh < SpaceViewRules.FarHeight, "each kind in its own shell");
        for (int i = 0; i < 48; i++) { double r = SpaceViewRules.Loop(1, 4, start.AddMinutes(15 * i)).Length; Check(r >= SpaceViewRules.LoopLow - 1e-9 && r <= SpaceViewRules.LoopHigh + 1e-9, "the long orbits between theirs: " + r); }
        int north = Enumerable.Range(0, 96).Count(i => SpaceViewRules.Loop(0, 4, start.AddMinutes(7.5 * i)).Z > 0);
        Check(north > 80, "and over the north nearly all the time: " + north + " of 96");
    }
    // Apart, so that the game's assembly is only asked for once it can be found.
    static void Game(double lat, double lon, double a, double o, out double x, out double y, out bool seen)
    {
        var globe = new MapControl.OrthographicProjection { Center = new MapControl.Location(lat, lon) };
        seen = globe.TryLocationToMap(a, o, out Noesis.Point p);
        x = p.X / 6378137.0; y = p.Y / 6378137.0;
    }

    static double Off(SpacePicture p, double x, double y)
    {
        double best = 1e9;
        foreach (var l in p.Strokes.SelectMany(s => s.Lines))
            for (int i = 0; i + 3 < l.Length; i += 2)
            {
                double dx = l[i + 2] - l[i], dy = l[i + 3] - l[i + 1], n = dx * dx + dy * dy, t = n == 0 ? 0 : Math.Max(0, Math.Min(1, ((x - l[i]) * dx + (y - l[i + 1]) * dy) / n));
                best = Math.Min(best, Math.Sqrt(Math.Pow(l[i] + t * dx - x, 2) + Math.Pow(l[i + 1] + t * dy - y, 2)));
            }
        return best;
    }

    static void Picture()
    {
        var all = new SpaceViewChoice { Mode = SpaceViewMode.All }; var none = new SpaceFar[0]; var empty = new SpaceScene { Now = start };
        var ours = Crafts(true, "US", "Japan"); var theirs = Crafts(false, "China", "Russia"); var both = ours.Concat(theirs).ToList();
        int cut = 0, followed = 0;
        foreach (var c in both)
            foreach (double turn in new[] { 0.0, 90, 200 })
            {
                var camera = Camera(20, turn); double height = SpaceViewRules.Height(c.Orbit.Service);
                var p = SpaceViewRules.Draw(camera, start, new[] { c }, none, all, empty);
                // The tail is where the orbit was, and ends where the Earth is in front of it.
                for (double d = 1; d < SpaceViewRules.TailDeg * 0.8; d += 3)
                {
                    bool seen = camera.Project(SpaceViewRules.Place(c.Orbit, start.AddSeconds(-d * c.Orbit.Minutes * 60 / 360), height), out double x, out double y);
                    if (seen && x > 0 && y > 0 && x < 1600 && y < 900) { followed++; Check(Off(p, x, y) < 0.6, c.Orbit.Id + ": the tail follows the orbit, " + Off(p, x, y) + " off"); }
                    else if (!seen) cut++;
                }
                bool up = camera.Project(SpaceViewRules.Place(c.Orbit, start, height), out double hx, out double hy);
                Check(p.Marks.Count == (up ? 1 : 0) && (!up || ReferenceEquals(p.Marks[0].Craft, c) && Math.Abs(p.Marks[0].X - hx) < 1e-6), "a mark where the group is, when it can be seen");
                if (up) Check(ReferenceEquals(SpaceViewRules.Nearest(p, hx + 5, hy - 5).Craft, c) && SpaceViewRules.Nearest(p, hx + 60, hy) == null, "found under the cursor, and not far from it");
            }
        Check(followed > 300 && cut > 100, "both were looked at: " + followed + " in view, " + cut + " hidden");

        // What the player chose.
        var marks = SpaceViewRules.Draw(Camera(20, 120), start, both, none, all, empty).Marks;
        foreach (var s in new[] { SpaceService.Radar, SpaceService.Camera, SpaceService.Signals })
        {
            var some = new SpaceViewChoice { Mode = SpaceViewMode.All, Radar = s != SpaceService.Radar, Camera = s != SpaceService.Camera, Signals = s != SpaceService.Signals };
            Check(SpaceViewRules.Draw(Camera(20, 120), start, both, none, some, empty).Marks.Count == marks.Count(m => m.Craft.Orbit.Service != s), "without " + s);
        }
        Check(SpaceViewRules.Draw(Camera(20, 120), start, both, none, new SpaceViewChoice { Mode = SpaceViewMode.Off }, empty).Strokes.Count == 0, "off is off");
        foreach (var c in both) c.Near = c.Orbit.Service == SpaceService.Signals;
        foreach (double turn in new[] { 0.0, 120, 240 })
            Check(SpaceViewRules.Draw(Camera(20, turn), start, both, none, new SpaceViewChoice(), empty).Marks.All(m => m.Craft.Near && !m.Craft.Ours), "threats are the enemy's that come over us soon");
        foreach (var c in both) c.Near = false;
        ours[0].Waiting = start.AddMinutes(5);
        Check(new[] { 0.0, 90, 180, 270 }.SelectMany(t => SpaceViewRules.Draw(Camera(20, t), start, both, none, new SpaceViewChoice { Mode = SpaceViewMode.Ours }, empty).Marks).All(m => ReferenceEquals(m.Craft, ours[0])), "with nothing to look at, of ours only those with pictures on their way");
        ours[0].Waiting = null;

        // Few things for the map to draw, however many satellites. The warning satellites are not there without a launch.
        var fars = new[] { new SpaceFar { Nation = "US", Ours = true, Satellites = 8, Level = 1 }, new SpaceFar { Nation = "Russia", Loop = true, Satellites = 4, Level = 1 } };
        var full = SpaceViewRules.Draw(Camera(20, 120), start, both, fars, all, empty);
        Check(full.Strokes.Count + full.Areas.Count < 45 && full.Strokes.Sum(s => s.Lines.Sum(l => l.Length / 2)) < 3000, "few paths: " + full.Strokes.Count + " and " + full.Areas.Count);
        Check(full.Marks.All(m => m.Far == null), "no warning satellites on a quiet day");

        // Each kind has its own symbol, turned the way it flies.
        foreach (var s in SpaceViewRules.Rows)
        {
            var p = new SpacePicture(); SpaceViewRules.Symbol(p, s, SpaceInk.Ours, 1, 100, 100, 0, 1, 1);
            var q = p.Strokes.SelectMany(k => k.Lines).SelectMany(l => Enumerable.Range(0, l.Length / 2).Select(i => new[] { l[2 * i] - 100, l[2 * i + 1] - 100 })).ToList();
            double wide = q.Max(k => Math.Abs(k[0])), deep = q.Max(k => Math.Abs(k[1]));
            Check(s == SpaceService.Signals ? Math.Abs(wide - deep) < 1e-6 : wide > 15 && deep < 12, s + ": its wings lie across the way it flies, " + wide + " " + deep);
        }
        // Blind: no light on the ground.
        var eye = ours.First(c => c.Orbit.Service == SpaceService.Camera);
        eye.Orbit.At(start, out double ea, out double eo);
        int Lit() => SpaceViewRules.Draw(Camera(ea, eo), start, new[] { eye }, none, all, empty).Areas.Sum(a => a.Rings.Count);
        int lit = Lit(); eye.Blind = "cloud below"; Check(Lit() < lit, "a camera that sees nothing is hollow"); eye.Blind = null;
        eye.Waiting = start.AddMinutes(8);
        Check(SpaceViewRules.Draw(Camera(ea, eo), start, new[] { eye }, none, all, empty).Strokes.Any(s => s.Ink == SpaceInk.Waiting) && !SpaceViewRules.Draw(Camera(ea, eo), start.AddMinutes(9), new[] { eye }, none, all, empty).Strokes.Any(s => s.Ink == SpaceInk.Waiting), "pictures on their way have a ring until they are there");
    }

    // The coming passes, the ships and the launches.
    static void Scene()
    {
        var all = new SpaceViewChoice { Mode = SpaceViewMode.All }; var none = new SpaceFar[0]; var no = new SpaceCraft[0];
        var crafts = Crafts(false, "China", "Russia").Concat(Crafts(true, "US", "Japan")).ToList();
        double la = 20.5, lo = 124; var camera = Camera(la, lo, 900);
        bool Ours(SpaceOrbit o) => crafts.First(c => ReferenceEquals(c.Orbit, o)).Ours;
        var passes = new List<SpacePass>(); foreach (var c in crafts) SpacePass.Into(passes, c.Orbit, start.AddMinutes(-15), start.AddHours(13));
        var looks = SpaceViewRules.Over(passes, la, lo, start, start.AddHours(12));
        SpaceScene Of(IEnumerable<SpaceOver> l) => new SpaceScene { Now = start, Enemy = l.Where(x => !Ours(x.Orbit)).ToList(), Own = l.Where(x => Ours(x.Orbit)).ToList(), Force = new[] { la, lo } };
        SpaceViewChoice View(SpaceOver pick, bool ours = false) { var c = new SpaceViewChoice { Mode = ours ? SpaceViewMode.Ours : SpaceViewMode.Threats }; c.Pick(pick); return c; }
        Check(looks.Count(l => !Ours(l.Orbit)) > 3, "passes enough");
        foreach (var l in looks)
        {
            var p = SpaceViewRules.Draw(camera, start, no, none, View(l, Ours(l.Orbit)), Of(looks));
            var ink = Ours(l.Orbit) ? SpaceInk.Ours : SpaceInk.Theirs;
            var strip = p.Areas.Where(a => a.Layer > 0).OrderBy(a => a.Layer).ToList();
            Check(strip.Count > 5 && strip.All(a => a.Ink == ink && a.Rings.Count == 1 && a.Alpha < 10) && strip.Sum(a => a.Alpha) < 70 && Inside(strip[strip.Count - 1].Rings[0], 800, 450, 60.0 / Nm * 900), l.Orbit.Id + " " + l.At + ": the strip on the map lies over the force it comes over, and the map can be read through it");
            Check(p.Labels.Count == 1 && p.Labels[0].Ink == ink && p.Labels[0].Head.StartsWith(Ours(l.Orbit) ? "Our " : "Enemy ") && p.Labels[0].Rest.StartsWith(SpaceViewRules.Clock(l.At, start) + ", "), "with its time and side");
            // As wide as the looks that find ships.
            var edges = p.Strokes.Where(k => k.Width == 1.2f).SelectMany(k => k.Lines).ToList();
            if (edges.Count == 2)
            {
                l.Orbit.At(l.At, out double oa, out double oo); var over = Camera(oa, oo, 900);
                edges = SpaceViewRules.Draw(over, start, no, none, View(l, Ours(l.Orbit)), Of(looks)).Strokes.Where(k => k.Width == 1.2f).SelectMany(k => k.Lines).ToList();
                double reach = edges.Min(e => Enumerable.Range(0, e.Length / 2).Min(i => Math.Sqrt(Math.Pow(e[2 * i] - 800, 2) + Math.Pow(e[2 * i + 1] - 450, 2)))) / 900 * Nm;
                Check(Math.Abs(reach - l.Orbit.SwathNm / 2) < l.Orbit.SwathNm * 0.06 + 10, "its edge is " + reach.ToString("0") + " nm off, the look reaches " + l.Orbit.SwathNm / 2);
            }
        }
        // A force on its way: three times its ships' speed, straight from point to point, an hour at a stop, and it stays at the last.
        var legs = new[] { (la, lo + 6.0, false), (la + 5, lo + 6.0, true), (la + 5, lo, false) };
        var way = SpaceRoute.Of(la, lo, start, start.AddHours(2), 60, legs, start.AddHours(100));
        double one = WorldScore.Miles(la, lo, la, lo + 6) / 60, two = one + 2 + WorldScore.Miles(la, lo + 6, la + 5, lo + 6) / 60;
        bool There(double h, double a, double b) { var q = way.At(start.AddHours(h)); return Math.Abs(q[0] - a) < 1e-6 && Math.Abs(q[1] - b) < 1e-6; }
        Check(There(-1, la, lo) && There(1.9, la, lo) && There(2 + one / 2, la, lo + 3) && There(2 + one, la, lo + 6) && There(two, la + 5, lo + 6) && There(two + 0.9, la + 5, lo + 6) && There(90, la + 5, lo) && !There(two + 1.5, la + 5, lo + 6), "where a force will be along its route");
        Check(way.Moves && !SpaceRoute.Of(la, lo, start, start, 0, legs, start.AddHours(9)).Moves && !SpaceRoute.Of(la, lo, start, start, 60, legs.Take(0), start.AddHours(9)).Moves, "no speed or no route: it stays");
        var sailing = SpaceViewRules.Over(passes, way, start, start.AddHours(12));
        Check(sailing.Count > 0 && !sailing.Select(l => l.Orbit.Id + l.At).SequenceEqual(looks.Select(l => l.Orbit.Id + l.At)), "its looks are others than where it is now: " + sailing.Count + " and " + looks.Count);
        foreach (var l in sailing) Check(passes.Any(p => ReferenceEquals(p.Orbit, l.Orbit) && p.Start <= l.At && p.End >= l.At && way.At(p.End)[0] == l.Lat && way.At(p.End)[1] == l.Lon && p.Covers(l.Lat, l.Lon)), "each is a pass over the place where it is then");
        Check(looks.All(l => !l.Sailed) && sailing.All(l => l.Sailed == (WorldScore.Miles(la, lo, l.Lat, l.Lon) >= SpaceViewRules.SailedNm)) && sailing.Any(l => l.Sailed), "its place is marked when it has gone on");
        // One look at a time: the next from the time the map shows, or the one picked.
        var his = looks.Where(l => !Ours(l.Orbit)).ToList(); var scene = Of(looks); var threats = new SpaceViewChoice();
        Check(ReferenceEquals(SpaceViewRules.Focus(scene, start, threats), his[0]) && ReferenceEquals(SpaceViewRules.Focus(scene, his[1].At.AddMinutes(-1), threats), his.First(l => l.At >= his[1].At.AddMinutes(-3))), "the next look");
        Check(ReferenceEquals(SpaceViewRules.Focus(scene, start, View(his[2])), his[2]) && SpaceViewRules.Focus(scene, start, all) == null, "the picked one; of all, none without a pick");
        Check(!Ours(SpaceViewRules.Focus(scene, start, new SpaceViewChoice()).Orbit) && Ours(SpaceViewRules.Focus(scene, start, new SpaceViewChoice { Mode = SpaceViewMode.Ours }).Orbit), "the enemy's among threats, ours in our coverage");
        Check(SpaceViewRules.Focus(scene, start, new SpaceViewChoice { Radar = false, Camera = false, Signals = false }) == null && SpaceViewRules.Draw(camera, start, no, none, new SpaceViewChoice { Strip = false }, scene).Areas.Count == 0, "as the player chose");
        var gone = new SpaceScene { Now = his[0].At.AddMinutes(3), Enemy = his }; Check(!ReferenceEquals(SpaceViewRules.Focus(gone, gone.Now, threats), his[0]), "a look that is over goes");
        var moving = Of(sailing); var far1 = sailing.First(l => l.Sailed && !Ours(l.Orbit)); var you = SpaceViewRules.Draw(camera, start, no, none, View(far1), moving);
        Check(you.Labels.Any(l => l.Head == "You are here at " + SpaceViewRules.Clock(far1.At, start)), "and where the force is by then");
        // Its satellite is on the map, with the way it still has to go; the others of that side only when they come soon.
        foreach (double turn in new[] { 0.0, 60, 120, 180, 240, 300 })
            Check(SpaceViewRules.Draw(Camera(20, turn), start, crafts, none, View(his[2]), scene).Marks.All(m => ReferenceEquals(m.Craft.Orbit, his[2].Orbit)), "only the satellite of that look");

        // The timeline.
        var line = SpaceViewRules.Timeline(scene, start, threats, "TF 70", true, false, null, 20);
        Check(line.Ticks.Count == his.Count && line.Ticks.All(t => !t.Ours && Math.Abs(t.Share * 12 - (t.Look.At - start).TotalHours) < 1e-9 && SpaceViewRules.Rows[t.Row] == t.Look.Orbit.Service) && line.Ticks.Single(t => t.Focus).Look == his[0], "every look is on the line, at its hour and in its row");
        SpaceViewRules.Gap(his.Where(l => l.Orbit.Service != SpaceService.Signals), start, start.AddHours(12), out var ga, out var gb);
        Check(line.Title == "Enemy looks at TF 70, along its route" && line.Gap.StartsWith("unseen if silent for " + SpaceViewRules.Age(gb - ga)) && Math.Abs(line.GapFrom - (ga - start).TotalHours / 12) < 1e-9 && Math.Abs(line.GapTo - (gb - start).TotalHours / 12) < 1e-9, line.Title + " | " + line.Gap);
        Check(line.Note.StartsWith("A look gives him your place") && SpaceViewRules.Timeline(scene, start, threats, "TF 70", false, true, null, 20).Note.StartsWith("He knows where your ships are anyway"), "told what an enemy look does, and when hiding changes nothing");
        var hidden = SpaceViewRules.Timeline(scene, start, new SpaceViewChoice { Radar = false }, "TF 70", false, false, null, 20);
        Check(hidden.Ticks.All(t => t.Row != 0) && hidden.Gap == line.Gap, "taking the radars off the map does not make him unseen");
        foreach (var t in line.Ticks) Check(ReferenceEquals(line.Hit(t.Share * 560 + 2, t.Row, 560), line.Ticks.Where(k => k.Row == t.Row).OrderBy(k => Math.Abs(k.Share * 560 - t.Share * 560 - 2)).First()), "the mark under the mouse");
        Check(line.Hit(-50, 0, 560) == null && line.Hit(line.Ticks[0].Share * 560, 7, 560) == null && SpaceLine.Hours(2, 560) == 0 && SpaceLine.Hours(280, 560) == 6 && SpaceLine.Hours(900, 560) == 12 && SpaceLine.Hours(-9, 560) == 0, "and the hour under it");
        Check(line.Hour(0) == "now" && line.Hour(2) == "05:00", "the hours below");
        var enemy = new SpaceTarget { Name = "the contact you chose", Place = "c:4", Lat = la, Lon = lo };
        line = SpaceViewRules.Timeline(scene, start, new SpaceViewChoice { Mode = SpaceViewMode.Ours }, "TF 70", false, false, enemy, 20);
        Check(line.Title == "Our looks at the contact you chose" && line.Ticks.All(t => t.Ours) && line.Gap.StartsWith("no picture for "), "our coverage of an enemy");
        var card = SpaceViewRules.Card(scene, enemy, 20); var mine = scene.Own[0];
        Check(card.Count == Math.Min(3, scene.Own.Count) && card[0][0].StartsWith(SpaceViewRules.Clock(mine.At, start)) && card[0][1].EndsWith("by " + SpaceViewRules.Clock(mine.At.AddMinutes(20), start)), "the card beside him: " + card[0][0] + ", " + card[0][1]);
        var eye = scene.Own.FirstOrDefault(l => l.Orbit.Service == SpaceService.Radar); Check(eye != null, "a radar of ours comes over");
        Check(SpaceViewRules.Card(new SpaceScene { Now = start, Own = new[] { eye } }, new SpaceTarget { Name = "X", Place = "x", Field = true }, 20).Single()[1] == "ships near it, not the airfield", "a radar tells nothing of an airfield");
        enemy.Reach = false; Check(SpaceViewRules.Card(scene, enemy, 20).All(l => l[1] == "not for you") && SpaceViewRules.Timeline(scene, start, new SpaceViewChoice { Mode = SpaceViewMode.Ours }, "TF 70", false, false, enemy, 20).Note.StartsWith("Too far off"), "too far off for his rank");
        Check(SpaceViewRules.Card(new SpaceScene { Now = start }, enemy, 20).Single()[0] == "None", "nobody comes");
        line = SpaceViewRules.Timeline(scene, start, all, "TF 70", false, false, null, 20); Check(line.Ticks.Count == looks.Count && line.Gap == null && line.Ticks.All(t => !t.Focus), "both sides' on one line");

        var crowded = SpaceViewRules.Draw(camera, start, no, none, all, new SpaceScene { Now = start, Ships = Enumerable.Range(0, 40).Select(i => new SpaceShip { Ours = true, Lat = 14 + i % 8 * 2, Lon = 116 + i / 8 * 4, By = SpaceService.Radar, Seen = start }).ToArray() });
        Check(crowded.Labels.Count > 1 && crowded.Labels.All(l => crowded.Kept.Count(k => l.X < k[0] + 15 && l.X + l.Width > k[0] - 15 && l.Y < k[1] + 15 && l.Y + l.Height > k[1] - 15) <= 1), "words keep off the marked groups");
        for (int i = 0; i < crowded.Labels.Count; i++) for (int j = 0; j < i; j++) { SpaceLabel a = crowded.Labels[i], b = crowded.Labels[j]; Check(a.Y >= b.Y + b.Height || b.Y >= a.Y + a.Height || a.X >= b.X + b.Width || b.X >= a.X + a.Width, "words do not lie on words"); }

        SpacePicture With(SpaceViewChoice c, SpaceShip s, double h = 0, double ahead = 0) => SpaceViewRules.Draw(camera, start.AddHours(h + ahead), no, none, c, new SpaceScene { Now = start.AddHours(h), Ships = new[] { s } });
        var found = new SpaceShip { Lat = la, Lon = lo, Ships = 5, By = SpaceService.Camera, Seen = start };
        double Round(SpacePicture p) { var l = p.Strokes.Single(s => s.Width == 2.2f).Lines.Single(); double sum = 0; for (int i = 2; i < l.Length; i += 2) sum += Math.Sqrt(Math.Pow(l[i] - l[i - 2], 2) + Math.Pow(l[i + 1] - l[i - 1], 2)); return sum / (2 * Math.PI * SpacePicture.Bracket); }
        Check(With(all, found, 0.8).Labels.Single().Text == "5 ships camera, 48 min" && With(all, found, 2.25).Labels.Single().Rest == "camera, 2 h 15", "ships a camera found, and how long ago");
        Check(Math.Abs(Round(With(all, found)) - 1) < 0.02 && Math.Abs(Round(With(all, found, 3)) - 0.5) < 0.02, "the ring empties in six hours");
        Check(With(all, found, 7).Labels.Count == 0 && With(new SpaceViewChoice { Mode = SpaceViewMode.All, Ships = false }, found).Labels.Count == 0 && With(new SpaceViewChoice { Mode = SpaceViewMode.All, Camera = false }, found).Labels.Count == 0 && With(new SpaceViewChoice(), found).Labels.Count == 0 && With(new SpaceViewChoice { Mode = SpaceViewMode.Ours }, found).Labels.Count == 1, "for six hours, and in the view it belongs to");
        Check(With(all, found, 1, 5).Labels.Single().Rest == "camera, 1 h 00", "its age is the campaign's, also when the map looks ahead");
        found.By = SpaceService.Signals; Check(With(all, found).Labels.Single().Text == "radar heard 0 min", "listeners tell of no ships");
        var seen = new SpaceShip { Ours = true, Name = "TG 70.4", Lat = la, Lon = lo, By = SpaceService.Radar, Seen = start };
        Check(With(new SpaceViewChoice(), seen).Labels.Single().Text == "TG 70.4 seen here radar, 0 min" && With(all, seen).Labels[0].Ink == SpaceInk.Theirs && With(new SpaceViewChoice { Mode = SpaceViewMode.Ours }, seen).Labels.Count == 0, "ours the enemy saw");

        var fleet = Enumerable.Range(0, 60).Select(i => new SpaceShip { Lat = 2 + i % 10 * 4, Lon = 100 + i / 10 * 9, Ships = 2, By = SpaceService.Radar, Seen = start, Nm = i }).ToArray();
        var busy = SpaceViewRules.Draw(camera, start, no, none, all, new SpaceScene { Now = start, Ships = fleet });
        Check(busy.Kept.Count > 30 && busy.Labels.Count == SpaceViewRules.ShipWords, "sixty groups have rings, the nearest words: " + busy.Kept.Count + ", " + busy.Labels.Count);
        // Speeds and heights of MNO's own missile files.
        foreach (var (round, knots, feet, hot) in new[] { ("wp_ss-26", 2000.0, 165000.0, true), ("usa_mgm-140a", 2000, 150000, true), ("usa_prsm", 1984, 160000, true), ("wp_ss-1c", 2500, 280000, true), ("plaaf_yj-21_LQS", 2000, 180000, true), ("wp_k-47m2_kinzhal", 6500, 200000, true), ("pla_df-21d", 6600, 660000, true), ("usn_cps", 4000, 90000, true), ("usn_w88_mk5", 15667, 0, true), ("ods_fattah_2", 6500, 75000, true),
            ("wp_3m22_mw", 5292, 200000, false), ("3M22", 5500, 84000, false), ("wp_ss-n-33", 5953, 200000, false), ("pla_yj-19_mw", 4256, 75000, false), ("wp_as-4b", 2400, 82000, false), ("usn_agm-88g", 3775, 85000, false), ("usn_agm-88e", 2100, 3000, false), ("plaaf_yj-91_ayone", 2300, 50000, false), ("wp_3m-25", 1889.84, 78740, false), ("plaaf_wz-8", 2640, 115000, false), ("usn_bgm-109", 480, 0, false) })
            Check(SpaceLaunch.Ballistic(round, knots, feet) == hot, (hot ? "a ballistic launch: " : "no ballistic launch: ") + round);
        var jammed = crafts[0]; jammed.Level = 0.3; Check(SpaceViewRules.Words(jammed, start, null, "TF 70", 20, start).Contains("service poor"), "a jammed service says so"); jammed.Level = 1;

        SpaceScene Hot(double minutes, bool own = false) => new SpaceScene { Now = start.AddMinutes(minutes), Launches = new[] { new SpaceLaunch { Lat = la, Lon = lo, At = start, Ours = own } } };
        var far = new[] { new SpaceFar { Nation = "US", Ours = true, Satellites = 8, Level = 1 }, new SpaceFar { Nation = "Russia", Loop = true, Satellites = 4, Level = 1 } };
        foreach (var view in new[] { all, new SpaceViewChoice() })
        {
            var hot = SpaceViewRules.Draw(camera, start.AddMinutes(5), no, far, view, Hot(5));
            Check(hot.Labels.Single().Text == "Missile launch 03:00Z" && hot.Marks.Count > 0 && hot.Marks.All(m => m.Far.Ours), "a launch, and the warning satellites that saw it");
        }
        Check(SpaceViewRules.Draw(camera, start.AddMinutes(50), no, far, all, Hot(50)).Strokes.Count == 0 && SpaceViewRules.Draw(camera, start.AddHours(3), no, far, all, Hot(5)).Strokes.Count == 0 && SpaceViewRules.Draw(camera, start.AddMinutes(5), no, far, new SpaceViewChoice(), Hot(5, true)).Strokes.Count == 0, "while it is hot, now, and no threat when it is ours");
        var ear = crafts.First(c => c.Orbit.Service == SpaceService.Signals && !c.Ours); ear.Orbit.At(start, out double ha, out double ho); ear.Hears = true;
        Check(SpaceViewRules.Draw(Camera(ha, ho), start, new[] { ear }, none, new SpaceViewChoice(), new SpaceScene { Now = start }).Labels.Single().Head == "Hears your radars", "a listener over a group that radiates");
    }
    static bool Inside(double[] ring, double x, double y, double slack)
    {
        bool odd = false; double near = 1e9;
        for (int i = 0, j = ring.Length - 2; i < ring.Length; j = i, i += 2)
        {
            double x0 = ring[i], y0 = ring[i + 1], x1 = ring[j], y1 = ring[j + 1];
            if (y0 > y != y1 > y && x < (x1 - x0) * (y - y0) / (y1 - y0) + x0) odd = !odd;
            double n = (x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0), t = n == 0 ? 0 : Math.Max(0, Math.Min(1, ((x - x0) * (x1 - x0) + (y - y0) * (y1 - y0)) / n));
            near = Math.Min(near, Math.Sqrt(Math.Pow(x0 + t * (x1 - x0) - x, 2) + Math.Pow(y0 + t * (y1 - y0) - y, 2)));
        }
        return odd || near <= slack;
    }

    static void Looks()
    {
        // Against the orbit itself, in steps of ten seconds.
        int found = 0;
        foreach (var c in Crafts(false, "China", "Russia"))
        {
            var passes = new List<SpacePass>();
            SpacePass.Into(passes, c.Orbit, start.AddMinutes(-15), start.AddHours(13));
            foreach (var at in new[] { new[] { 20.5, 124.0 }, new[] { 64.0, 2.0 }, new[] { -12.0, -40.0 } })
            {
                var looks = SpaceViewRules.Over(passes, at[0], at[1], start, start.AddHours(12));
                var here = SpaceVector.At(at[0], at[1]);
                double Miles(DateTime t) { c.Orbit.At(t, out double la, out double lo); return Math.Acos(Math.Max(-1, Math.Min(1, here.Dot(SpaceVector.At(la, lo))))) * Nm; }
                var near = new List<DateTime>();
                for (var t = start.AddMinutes(2); t < start.AddHours(12).AddMinutes(-2); t = t.AddSeconds(10))
                {
                    double d = Miles(t);
                    if (d < c.Orbit.SwathNm / 2 - 30 && d <= Miles(t.AddSeconds(-10)) && d < Miles(t.AddSeconds(10)) && (c.Orbit.Service != SpaceService.Camera || SpaceOrbit.Sun(at[0], at[1], t) > SpacePass.Light + 1)) near.Add(t);
                }
                foreach (var t in near) { found++; Check(looks.Count(l => Math.Abs((l.At - t).TotalSeconds) <= 31) == 1, c.Orbit.Id + " over " + at[0] + " " + at[1] + " at " + t + " is one look"); }
                Check(looks.All(l => Miles(l.At) < c.Orbit.SwathNm / 2 + 60) && looks.SequenceEqual(looks.OrderBy(l => l.At)), "and no look where it does not come");
            }
        }
        Check(found > 15, "looks enough to compare: " + found);
        SpaceOver At(double h) => new SpaceOver { At = start.AddHours(h) };
        SpaceViewRules.Gap(new[] { At(1), At(2), At(7), At(11) }, start, start.AddHours(12), out var a, out var b);
        Check(a == start.AddHours(2) && b == start.AddHours(7), "the longest gap");
        SpaceViewRules.Gap(new SpaceOver[0], start, start.AddHours(12), out a, out b);
        Check(a == start && b == start.AddHours(12), "nobody comes: all of it");
    }

    static void Ways()
    {
        var all = Crafts(true, "US", "Japan");
        int straight = 0, hops = 0, none = 0;
        var ground = new List<double[]> { new[] { 36.5, 140.0 }, new[] { 34.7, -120.5 } };
        for (int i = 0; i < 48; i++)
            foreach (var c in all)
            {
                var way = SpaceViewRules.Way(c, all, ground, start.AddMinutes(10 * i));
                if (way == null) { none++; continue; }
                Check(way.Count >= 2 && way.Count <= 4 && Math.Abs(way[way.Count - 1].Length - 1) < 1e-9 && way.Take(way.Count - 1).All(v => v.Length > 1.04), "from satellite to satellite, then to the ground");
                if (way.Count == 2) straight++; else hops++;
            }
        Check(straight > 0 && hops > 0 && none > 0, "straight down " + straight + ", over others " + hops + ", no way " + none);
        Check(SpaceViewRules.Way(all[0], all, new List<double[]>(), start) == null, "no station, no way");
    }

    static void Text()
    {
        var c = Crafts(false, "China", "Russia").First(x => x.Orbit.Service == SpaceService.Signals);
        var until = start.AddHours(12);
        string w = SpaceViewRules.Words(c, start, new SpaceOver { Orbit = c.Orbit, At = start.AddMinutes(75) }, "TF 70", 20, until);
        Check(w.StartsWith("Enemy signals satellites\n") && w.EndsWith("over TF 70 at 04:15Z, in 75 min"), w);
        w = SpaceViewRules.Words(c, start.AddHours(2), null, "TF 70", 20, until);
        Check(w.EndsWith("not over TF 70 before 15:00Z"), w);
        c.Ours = true; c.Waiting = start.AddMinutes(9);
        Check(SpaceViewRules.Words(c, start, null, "TF 70", 20, until).EndsWith("pictures reach you at 03:09Z") && SpaceViewRules.Words(c, start.AddMinutes(10), null, "TF 70", 20, until).EndsWith("about 20 minutes after a look"), "when the pictures come");
        Check(SpaceViewRules.Words(new SpaceFar { Nation = "US", Ours = true, Satellites = 8, Level = 1 }).Contains("United States, 8, service good"), "the far ones by country");
        Check(SpaceViewRules.Age(TimeSpan.FromMinutes(59)) == "59 min" && SpaceViewRules.Age(TimeSpan.FromMinutes(60)) == "1 h 00" && SpaceViewRules.Age(TimeSpan.FromMinutes(237)) == "3 h 57", "how long");
        // The panel, the card and the words on the map are well formed, and have each part the code asks for.
        foreach (var (xaml, parts) in new[] { (SpaceView.BarXaml, "Views More Body Title Time Back Line Under Marks Surface Note"), (SpaceView.CardXaml, "Who When By Order"), (SpaceView.LabelXaml, ""), (SpaceView.GapXaml, "") })
        {
            var box = new System.Xml.XmlDocument(); box.LoadXml(xaml);
            var names = box.GetElementsByTagName("*").Cast<System.Xml.XmlElement>().Select(e => e.GetAttribute("Name")).ToList();
            foreach (string n in parts.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)) Check(names.Contains(n), "it has " + n);
        }
    }

    static void Members(Assembly dcm)
    {
        SpaceView.Bind(dcm);
        var me = typeof(SpaceView); var all = BindingFlags.Static | BindingFlags.NonPublic;
        foreach (string f in new[] { "layerSim", "layerRoot", "layerLines", "layerPanel", "layerRevision", "layerHidden", "mirror", "scale", "moverOf", "letGo", "attach", "detach", "refresh", "frame", "options", "wanted", "keepOptions" })
            Check(me.GetField(f, all).GetValue(null) != null, "bound: " + f);
        bool inks = dcm.GetType("DynamicCampaignMod.UI.Kit.ModColours", false) != null; // not before DCM 1.0.6
        foreach (string f in new[] { "colourOf", "colourVersion", "meanings" }) Check((me.GetField(f, all).GetValue(null) != null) == inks, "bound where it is there: " + f);
        Check(SpaceView.BeforeRefresh(new object()), "a layer it does not know is left to DCM");
    }
}
