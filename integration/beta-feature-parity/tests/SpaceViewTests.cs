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
        var c = new SpaceViewChoice { Mode = SpaceViewMode.Threats, Radar = false, Theirs = false, Looks = false, Ships = false, Begun = true, Hours = 5 };
        var d = SpaceViewChoice.Parse(c.Encode());
        Check(d.Mode == SpaceViewMode.Threats && !d.Radar && d.Camera && d.Signals && d.Ours && !d.Theirs && !d.Looks && d.Passes && !d.Ships && d.Begun && d.Hours == 0, "the choices are kept, the time ahead is not");
        foreach (string bad in new[] { null, "", "x", "9 1 1 1 1 1 1", "2 1 1 1 1 1", "2 1 1 1 1 1 1", "2 1 1 1 1 1 1 1 1 1 1" }) Check(SpaceViewChoice.Parse(bad).Encode() == new SpaceViewChoice().Encode(), "anything else is the usual choice: " + bad);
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
        var all = new SpaceViewChoice(); var none = new SpaceFar[0];
        var ours = Crafts(true, "US", "Japan"); var theirs = Crafts(false, "China", "Russia"); var both = ours.Concat(theirs).ToList();
        int cut = 0, followed = 0;
        foreach (var c in both)
            foreach (double turn in new[] { 0.0, 90, 200 })
            {
                var camera = Camera(20, turn); double height = SpaceViewRules.Height(c.Orbit.Service);
                var p = SpaceViewRules.Draw(camera, start, new[] { c }, none, all);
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
        var marks = SpaceViewRules.Draw(Camera(20, 120), start, both, none, all).Marks;
        foreach (var s in new[] { SpaceService.Radar, SpaceService.Camera, SpaceService.Signals })
        {
            var some = new SpaceViewChoice { Radar = s != SpaceService.Radar, Camera = s != SpaceService.Camera, Signals = s != SpaceService.Signals };
            Check(SpaceViewRules.Draw(Camera(20, 120), start, both, none, some).Marks.Count == marks.Count(m => m.Craft.Orbit.Service != s), "without " + s);
        }
        Check(SpaceViewRules.Draw(Camera(20, 120), start, both, none, new SpaceViewChoice { Theirs = false }).Marks.All(m => m.Craft.Ours), "only ours");
        Check(SpaceViewRules.Draw(Camera(20, 120), start, both, none, new SpaceViewChoice { Mode = SpaceViewMode.Off }).Strokes.Count == 0, "off is off");
        foreach (var c in both) c.Near = c.Orbit.Service == SpaceService.Signals;
        foreach (double turn in new[] { 0.0, 120, 240 })
            Check(SpaceViewRules.Draw(Camera(20, turn), start, both, none, new SpaceViewChoice { Mode = SpaceViewMode.Threats }).Marks.All(m => m.Craft.Near && !m.Craft.Ours), "threats are the enemy's that come over us soon");
        foreach (var c in both) c.Near = false;

        // Few things for the map to draw, however many satellites.
        var full = SpaceViewRules.Draw(Camera(20, 120), start, both, new[] { new SpaceFar { Nation = "US", Ours = true, Satellites = 8, Level = 1 }, new SpaceFar { Nation = "Russia", Loop = true, Satellites = 4, Level = 1 } }, all);
        Check(full.Strokes.Count + full.Areas.Count < 60 && full.Strokes.Sum(s => s.Lines.Sum(l => l.Length / 2)) < 4000, "few paths: " + full.Strokes.Count + " and " + full.Areas.Count);
        Check(full.Marks.Any(m => m.Far != null), "the far ones are there");
        Check(SpaceViewRules.Draw(Camera(20, 120), start, both, new[] { new SpaceFar { Nation = "US", Ours = true, Satellites = 8, Level = 1 } }, new SpaceViewChoice { Hours = 3 }).Marks.All(m => m.Far == null), "but not in the time preview");

        // The foot of a cone is as wide as the looks that find ships.
        foreach (var c in both.Where(c => c.Orbit.Service != SpaceService.Camera))
        {
            c.Orbit.At(start, out double la, out double lo);
            var near = Camera(la, lo, 3000); near.Width = near.Height = 20000;
            var p = SpaceViewRules.Draw(near, start, new[] { c }, none, all);
            double reach = p.Areas.Where(a => a.Rings.Any(r => r.Length > 24)).SelectMany(a => a.Rings).SelectMany(r => Enumerable.Range(0, r.Length / 2).Select(i => Math.Sqrt(Math.Pow(r[2 * i] - 800, 2) + Math.Pow(r[2 * i + 1] - 450, 2)))).Max() / 3000 * Nm;
            Check(Math.Abs(reach - c.Orbit.SwathNm / 2) < c.Orbit.SwathNm * 0.06 + 10, c.Orbit.Id + ": the foot reaches " + reach.ToString("0") + " nm, the look " + c.Orbit.SwathNm / 2);
        }
        // Blind: no light on the ground.
        var eye = ours.First(c => c.Orbit.Service == SpaceService.Camera);
        eye.Orbit.At(start, out double ea, out double eo);
        int Lit() => SpaceViewRules.Draw(Camera(ea, eo), start, new[] { eye }, none, all).Areas.Sum(a => a.Rings.Count);
        int lit = Lit(); eye.Blind = "cloud below"; Check(Lit() < lit, "a camera that sees nothing lights nothing"); eye.Blind = null;
        eye.Waiting = start.AddMinutes(8);
        Check(SpaceViewRules.Draw(Camera(ea, eo), start, new[] { eye }, none, all).Strokes.Any(s => s.Ink == SpaceInk.Waiting) && !SpaceViewRules.Draw(Camera(ea, eo), start.AddMinutes(9), new[] { eye }, none, all).Strokes.Any(s => s.Ink == SpaceInk.Waiting), "pictures on their way have a ring until they are there");
    }

    // The coming passes, the ships and the launches.
    static void Scene()
    {
        var all = new SpaceViewChoice(); var none = new SpaceFar[0]; var no = new SpaceCraft[0];
        var crafts = Crafts(false, "China", "Russia").Concat(Crafts(true, "US", "Japan")).ToList();
        double la = 20.5, lo = 124; var camera = Camera(la, lo, 900);
        bool Ours(SpaceOrbit o) => crafts.First(c => ReferenceEquals(c.Orbit, o)).Ours;
        var passes = new List<SpacePass>(); foreach (var c in crafts) SpacePass.Into(passes, c.Orbit, start.AddMinutes(-15), start.AddHours(13));
        var looks = SpaceViewRules.Over(passes, la, lo, start, start.AddHours(12));
        SpacePicture Draw(SpaceViewChoice c, IEnumerable<SpaceOver> l, DateTime at) => SpaceViewRules.Draw(camera, at, no, none, c, new SpaceScene { Passes = l, Ours = Ours });
        Check(looks.Count(l => !Ours(l.Orbit)) > 3, "passes enough");
        foreach (var l in looks)
        {
            var p = Draw(all, new[] { l }, start);
            Check(p.Areas.Count == 1 && p.Areas[0].Rings.Count == 1 && Inside(p.Areas[0].Rings[0], 800, 450, 60.0 / Nm * 900), l.Orbit.Id + " " + l.At + ": the strip on the map lies over the force it comes over");
            Check(p.Labels.Count == 1 && p.Labels[0].Text.StartsWith(SpaceViewRules.Clock(l.At, start)) && p.Labels[0].Ink == (Ours(l.Orbit) ? SpaceInk.Ours : SpaceInk.Theirs), "with its time and side");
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
        Check(SpaceViewRules.Panel("TF 70", sailing, sailing, start, false, true)[0] == "Enemy looks at TF 70, along its route", "and the list says so");
        var many = Draw(all, looks, start);
        Check(many.Areas.Sum(a => a.Rings.Count) == 2 && many.Labels.Count(l => l.Ink == SpaceInk.Theirs) <= SpaceViewRules.EnemyPasses && many.Labels.Count(l => l.Ink == SpaceInk.Ours) == SpaceViewRules.OwnPasses, "the next ones only");
        for (int i = 0; i < many.Labels.Count; i++) for (int j = 0; j < i; j++) { SpaceLabel a = many.Labels[i], b = many.Labels[j]; Check(Math.Abs(a.Y - b.Y) >= SpaceLabel.Height || a.X >= b.X + b.Width || b.X >= a.X + a.Width, "words do not lie on words"); }
        Check(Draw(all, looks, looks[0].At.AddMinutes(3)).Labels.All(l => !l.Text.StartsWith(SpaceViewRules.Clock(looks[0].At, start) + " " )) || looks.Count(l => l.At.Minute == looks[0].At.Minute) > 1, "a look that is over goes");
        Check(Draw(new SpaceViewChoice { Passes = false }, looks, start).Areas.Count == 0 && Draw(new SpaceViewChoice { Mode = SpaceViewMode.Threats }, looks, start).Labels.All(l => l.Ink == SpaceInk.Theirs), "as the player chose");
        var crowded = SpaceViewRules.Draw(camera, start, no, none, all, new SpaceScene { Passes = looks, Ours = Ours, Ships = Enumerable.Range(0, 40).Select(i => new SpaceShip { Ours = true, Lat = 14 + i % 8 * 2, Lon = 116 + i / 8 * 4, By = SpaceService.Radar, Seen = start }).ToArray() });
        Check(crowded.Labels.All(l => crowded.Kept.All(k => l.X >= k[0] + 15 || l.X + l.Width <= k[0] - 15 || l.Y >= k[1] + 15 || l.Y + SpaceLabel.Height <= k[1] - 15) || !l.Text.Contains("enemy") ), "nor on a marked group");

        SpacePicture With(SpaceViewChoice c, SpaceShip s, double h = 0) => SpaceViewRules.Draw(camera, start.AddHours(h), no, none, c, new SpaceScene { Ships = new[] { s } });
        var found = new SpaceShip { Lat = la, Lon = lo, Ships = 5, By = SpaceService.Camera, Seen = start };
        Check(With(all, found).Labels.Single().Text == "5 ships, camera 03:00Z" && With(all, found).Strokes.Sum(s => s.Lines.Count) == 4, "ships a camera found");
        Check(With(all, found, 7).Labels.Count == 0 && With(new SpaceViewChoice { Ships = false }, found).Labels.Count == 0 && With(new SpaceViewChoice { Camera = false }, found).Labels.Count == 0 && With(new SpaceViewChoice { Hours = 2 }, found).Labels.Count == 0, "for six hours, now, and as the player chose");
        found.By = SpaceService.Signals; Check(With(all, found).Labels.Single().Text == "radiates, signals 03:00Z", "listeners tell of no ships");
        var seen = new SpaceShip { Ours = true, Lat = la, Lon = lo, By = SpaceService.Radar, Seen = start };
        Check(With(new SpaceViewChoice { Mode = SpaceViewMode.Threats }, seen).Labels.Single().Text == "seen by enemy radar 03:00Z" && With(all, seen).Labels[0].Ink == SpaceInk.Theirs, "ours the enemy saw");

        var fleet = Enumerable.Range(0, 60).Select(i => new SpaceShip { Lat = 2 + i % 10 * 4, Lon = 100 + i / 10 * 9, Ships = 2, By = SpaceService.Radar, Seen = start, Nm = i }).ToArray();
        var busy = SpaceViewRules.Draw(camera, start, no, none, all, new SpaceScene { Ships = fleet });
        Check(busy.Kept.Count > 30 && busy.Labels.Count == SpaceViewRules.ShipWords, "sixty groups have brackets, the nearest words: " + busy.Kept.Count + ", " + busy.Labels.Count);
        Check(SpaceViewRules.Panel("TF 70", new List<SpaceOver>(), new List<SpaceOver>(), start, true).Any(l => l.StartsWith("For information: he knows")) && SpaceViewRules.Panel("TF 70", new List<SpaceOver>(), new List<SpaceOver>(), start).Any(l => l.StartsWith("A look gives him your place")), "told what an enemy look does, and when hiding changes nothing");
        // Speeds and heights of MNO's own missile files.
        foreach (var (round, knots, feet, hot) in new[] { ("wp_ss-26", 2000.0, 165000.0, true), ("usa_mgm-140a", 2000, 150000, true), ("usa_prsm", 1984, 160000, true), ("wp_ss-1c", 2500, 280000, true), ("plaaf_yj-21_LQS", 2000, 180000, true), ("wp_k-47m2_kinzhal", 6500, 200000, true), ("pla_df-21d", 6600, 660000, true), ("usn_cps", 4000, 90000, true), ("usn_w88_mk5", 15667, 0, true), ("ods_fattah_2", 6500, 75000, true),
            ("wp_3m22_mw", 5292, 200000, false), ("3M22", 5500, 84000, false), ("wp_ss-n-33", 5953, 200000, false), ("pla_yj-19_mw", 4256, 75000, false), ("wp_as-4b", 2400, 82000, false), ("usn_agm-88g", 3775, 85000, false), ("usn_agm-88e", 2100, 3000, false), ("plaaf_yj-91_ayone", 2300, 50000, false), ("wp_3m-25", 1889.84, 78740, false), ("plaaf_wz-8", 2640, 115000, false), ("usn_bgm-109", 480, 0, false) })
            Check(SpaceLaunch.Ballistic(round, knots, feet) == hot, (hot ? "a ballistic launch: " : "no ballistic launch: ") + round);
        var jammed = crafts[0]; jammed.Level = 0.3; Check(SpaceViewRules.Words(jammed, start, null, "TF 70", 20, start).Contains("service poor"), "a jammed service says so"); jammed.Level = 1;

        var launch = new SpaceScene { Launches = new[] { new SpaceLaunch { Lat = la, Lon = lo, At = start } } };
        var far = new[] { new SpaceFar { Nation = "US", Ours = true, Satellites = 8, Level = 1 } };
        Check(SpaceViewRules.Draw(camera, start.AddMinutes(5), no, far, all, launch).Labels.Single().Text == "missile launch 03:00Z" && SpaceViewRules.Draw(camera, start.AddMinutes(50), no, far, all, launch).Labels.Count == 0, "a launch, while it is hot");
        Check(SpaceViewRules.Draw(camera, start, no, far, all, new SpaceScene { Ships = new SpaceShip[0] }).Labels.Count == 0, "and nothing else by the warning satellites");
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
        var lines = SpaceViewRules.Panel("TF 70", new List<SpaceOver> { new SpaceOver { Orbit = c.Orbit, At = start.AddHours(22) } }, new List<SpaceOver>(), start);
        Check(lines[0] == "Enemy looks at TF 70" && lines[1] == "01:00Z +1d  signals (if it radiates)" && lines.Contains("Longest gap, silent: 03:00Z to 15:00Z"), string.Join(" | ", lines));
        Check(SpaceViewRules.Ahead(0, start) == "Now  03:00Z" && SpaceViewRules.Ahead(3.25, start.AddHours(3.25)) == "+3.25 h  06:15Z", "the time preview says its time");
        // The bar is well formed, and has each part the code asks for.
        var bar = new System.Xml.XmlDocument(); bar.LoadXml(SpaceView.BarXaml);
        var names = bar.GetElementsByTagName("*").Cast<System.Xml.XmlElement>().Select(e => e.GetAttribute("Name")).ToList();
        foreach (string n in new[] { "List", "Head", "Body", "Shows", "Kinds", "Ahead", "Time" }) Check(names.Contains(n), "the bar has " + n);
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
