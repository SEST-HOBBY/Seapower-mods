using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Text;

namespace Sest.RuntimeFixes;

// The mission's moving weather on the in-battle tactical map
// (MissionWeatherMapLayer=1 in [Runtime], default on; needs MissionWeather=1).
// A "Mission weather" entry in the tactical map's Layers menu (added when a
// mission's zoned weather starts, on) draws what MissionWeatherMapRules.Picture
// says for the view: showers, thunderstorms (with their cores) and fog banks
// where they are now, the fronts where the weather changes, pips on the side
// they move to and where they will be in an hour; hovering the map over
// weather reads out what is there, the radar fade and the visual and IR
// factor, and the next front to come. So a captain can see the squall a
// contact may be hiding in, or the storm cloud an aircraft is flying through.
//
// The game side is TacticalMapHost (the map, the Layers entry, a canvas under
// the unit symbols). The shapes come in the field's frame and go through the
// game's own conversion (MissionWeather.FieldToGeo) once per picture, then
// through the map's projection when the map moves (at most every 50 ms, and
// at most ~10 % of real time). A new picture: every 15 s of game time, a pan
// out of the padded box it was made for, or a zoom. Every member is bound
// before anything is patched; any failure stops only this layer, with one
// log line.
internal static class MissionWeatherMap
{
    private const string HarmonyId = "io.github.sest-hobby.mission-weather.map-layer";
    internal const string LayerName = "SEST_MISSION_WEATHER";
    internal const string LayerText = "Mission weather (fronts and cursor readout)";
    internal const int LayerNumber = 612;
    internal const string CanvasName = "SestMissionWeatherMap";
    private const double CheckEvery = 0.5, ProjectEvery = 0.05, RebuildGameSeconds = 15, MaxHalfNm = 600, Pad = 0.25;
    // Only a storm is named on the map; the rest is in the cursor's readout.
    private const int MaxLabels = 12;

    private static bool installed, stopped, diagnostics;
    private static object layer;
    private static bool listed;     // whether the entry stands in the Layers menu now
    private static WeakReference mapRef, lastRejected, attachFor;
    private static volatile int heldRendered;   // System.Environment.TickCount of the held map's last render
    private const int HeldRenderedMs = 2000;
    private static Overlay overlay;
    private static double nextCheck, nextRegister, nextAttach, nextReport, projectGap = ProjectEvery, lastRedrawMs, maxRedrawMs;
    private static int attachTries, layerFailures, pictures, redraws;
    // Owner, 22 Dec 2026: the layer starts shown only when a weather data set
    // plays. The data set it was switched on for (once: the player's own
    // click after that stands), and whether it is still on by that switch. Weather
    // placed in the mission editor counts the same.
    private static object shownFor;
    private static bool shownByData;
    private static MissionWeatherField drawnField;
    private static double drawnT = double.NaN;
    private static double[] drawnBox;              // e0, n0, e1, n1 (padded)
    private static GeoPicture geo;
    private static MissionWeatherPicture last;

    // What the layer starts shown for: a weather data set, or weather the
    // mission's author placed in the editor (WX symbols),
    // or a storm that crosses the map; null for none of them.
    private static object ShowsFor(MissionWeatherField f) =>
        f == null ? null : f.Spec.Backdrop != null ? f.Spec.Backdrop.Grid : f.Spec.AuthorsWeather || f.Storms.Count > 0 ? (object)f.Spec : null;

    private static double Now => (double)Stopwatch.GetTimestamp() / Stopwatch.Frequency;

    // The picture in geo coordinates, ready to project.
    private sealed class GeoShape { internal MapShapeKind Kind; internal bool Closed; internal List<double[]> Points; }
    private sealed class GeoLabel { internal MapShapeKind Kind; internal string Text; internal double Lat, Lon; }
    private sealed class GeoPicture { internal readonly List<GeoShape> Shapes = new List<GeoShape>(); internal readonly List<GeoLabel> Labels = new List<GeoLabel>(); }

    // Every game method this layer hooks (the review test reads the same plan).
    internal static HookPlan[] Plan(Assembly game)
    {
        TacticalMapHost.Bind(game);
        var m = typeof(MissionWeatherMap);
        return new[]
        {
            new HookPlan(TacticalMapHost.RenderMethod, m, null, nameof(AfterMapRender), null, null),
            new HookPlan(TacticalMapHost.GameUpdate, m, null, nameof(MapTick), null, null),
        };
    }

    internal static void Install(Assembly game, bool diag)
    {
        if (installed || stopped) return;
        diagnostics = diag;
        try
        {
            foreach (var h in Plan(game)) h.Apply(HarmonyId);
            installed = true;
            Api.Log("mission weather map layer installed: a \"Mission weather\" entry in the tactical map's Layers menu starts off and shows only a fine front line and cursor readout when enabled");
        }
        catch (Exception ex)
        {
            try { new HarmonyLib.Harmony(HarmonyId).UnpatchSelf(); } catch { }
            Stop("mission weather map layer unavailable; the weather itself is unchanged", ex);
        }
    }

    private static void Stop(string label, Exception ex)
    {
        bool first = !stopped;
        stopped = true;
        try { overlay?.Detach(); } catch { }
        overlay = null;
        if (first) Api.LogFailure(label, ex);
    }

    // Postfix on MapControl.RenderedLayer.OnRender: note the tactical map.
    internal static void AfterMapRender(object __instance)
    {
        if (stopped || __instance == null) return;
        try
        {
            object map = TacticalMapHost.ParentMap(__instance);
            if (map == null) return;
            if (ReferenceEquals(map, mapRef?.Target)) { heldRendered = System.Environment.TickCount; return; }
            if (ReferenceEquals(map, lastRejected?.Target)) return;
            bool tactical = TacticalMapHost.IsTactical(map);
            var current = mapRef?.Target as Noesis.UIElement;
            // As in SeaIceMap: an earlier battle's map can stay alive and "visible" after its battle,
            // so the held map counts as shown only while it has rendered in the last 2 s.
            bool shown = current != null && current.IsVisible && unchecked(System.Environment.TickCount - heldRendered) < HeldRenderedMs;
            if (IceMapStyle.Adopt(tactical, current != null, shown)) { mapRef = new WeakReference(map); heldRendered = System.Environment.TickCount; }
            else if (!tactical) lastRejected = new WeakReference(map);
        }
        catch (Exception ex) { Stop("mission weather map layer stopped; the weather itself is unchanged", ex); }
    }

    private static void TryEnsureLayer(double now)
    {
        if (layer != null || now < nextRegister) return;
        nextRegister = now + 2;
        try
        {
            layer = TacticalMapHost.EnsureLayer(LayerName, LayerText, LayerNumber, out int added);
            if (added > 0) Api.Log("mission weather map: layer \"" + LayerText + "\" added to the tactical map's Layers menu (#" + added + "), " + (TacticalMapHost.Visible(layer) ? "on" : "off"));
        }
        catch (Exception ex)
        {
            if (++layerFailures >= 5) throw;
            if (diagnostics) Api.LogFailure("mission weather map: the Layers menu entry could not be added yet (try " + layerFailures + " of 5)", ex);
        }
    }

    // The tactical map of the battle being played, for MenuFit; null outside a battle.
    internal static MapControl.MapBase Map => mapRef?.Target as MapControl.MapBase;

    // Postfix on GameMain.Update: everything the layer changes happens here.
    internal static void MapTick()
    {
        if (!installed || stopped) return;
        try
        {
            double now = Now;
            var map = mapRef?.Target as MapControl.MapBase;
            bool running = MissionWeather.MapState(out var field, out double t, out _);
            if (!running && drawnField != null) { drawnField = null; geo = null; last = null; overlay?.Clear(); }
            if (shownFor != null && !ReferenceEquals(running ? ShowsFor(field) : null, shownFor))
            {
                // That mission is over: the layer goes back to off, unless the player switched it since.
                if (shownByData && TacticalMapHost.Visible(layer)) TacticalMapHost.SetVisible(layer, false);
                shownFor = null; shownByData = false;
            }
            // Only while a mission's own weather plays: a campaign battle has the campaign's storms there.
            if (layer != null && listed != running) { TacticalMapHost.Listed(layer, running); listed = running; }
            if (map == null || !running)
            {
                overlay?.Show(false);
                return;
            }
            if (overlay == null || !ReferenceEquals(overlay.Map, map))
            {
                overlay?.Detach();
                overlay = null;
                drawnField = null; geo = null;
                if (now < nextAttach) return;
                if (!ReferenceEquals(attachFor?.Target, map)) { attachFor = new WeakReference(map); attachTries = 0; }
                overlay = Overlay.Attach(map);
                if (overlay == null)
                {
                    nextAttach = now + 1;
                    if (++attachTries >= 10) { stopped = true; Api.Log("mission weather map layer stopped: the tactical map is not inside a Panel to draw in; the weather itself is unchanged"); }
                    return;
                }
                attachTries = 0;
                if (diagnostics) Api.Log("mission weather map: drawing on the tactical map (" + overlay.Placement + ")");
            }
            TryEnsureLayer(now);
            object data = ShowsFor(field);
            if (layer != null && data != null && !ReferenceEquals(shownFor, data))
            {
                shownFor = data;
                shownByData = !TacticalMapHost.Visible(layer) && TacticalMapHost.SetVisible(layer, true);
                if (shownByData) Api.Log("mission weather map: " + (field.Spec.Backdrop != null ? "a weather data set plays" : field.Spec.AuthorsWeather ? "weather is placed" : "a storm crosses the map") + " in this mission: the layer starts shown (its rain, storm and fog areas); the Layers menu switches it off");
            }
            else if (shownByData && !TacticalMapHost.Visible(layer)) shownByData = false;   // the player switched it off
            bool on = layer != null && TacticalMapHost.Visible(layer);
            overlay.Show(on);
            if (!on) return;
            if (now >= nextCheck)
            {
                nextCheck = now + CheckEvery;
                CheckView(map, field, t);
            }
            if (geo != null && overlay.Draw(geo, now, projectGap, out double ms))
            {
                redraws++;
                lastRedrawMs = ms;
                if (ms > maxRedrawMs) maxRedrawMs = ms;
                projectGap = IceMapStyle.ProjectGap(ProjectEvery, ms);
            }
            if (diagnostics && now >= nextReport)
            {
                nextReport = now + 30;
                var p = last;
                Api.Log("mission weather map: " + (p == null ? "nothing in view" : p.Showers + " shower(s), " + p.Thunderstorms + " thunderstorm(s), " + p.Fog + " fog bank(s), " + p.Fronts + " front(s), " + p.Storms + " storm(s), " +
                        p.Points + " points" + (p.LeftOut > 0 ? ", " + p.LeftOut + " cell(s) left out" : "")) + "; " + pictures + " picture(s), " + redraws + " redraw(s), last " +
                        lastRedrawMs.ToString("0.0", CultureInfo.InvariantCulture) + " ms, max " + maxRedrawMs.ToString("0.0", CultureInfo.InvariantCulture) + " ms");
            }
        }
        catch (Exception ex) { Stop("mission weather map layer stopped; the weather itself is unchanged", ex); }
    }

    // The view's box in the field's frame; a new picture when it is needed.
    private static void CheckView(MapControl.MapBase map, MissionWeatherField field, double t)
    {
        var probes = IceMapGeometry.Probes(map.ActualWidth, map.ActualHeight);
        double e0 = double.PositiveInfinity, n0 = double.PositiveInfinity, e1 = double.NegativeInfinity, n1 = double.NegativeInfinity, ce = 0, cn = 0;
        for (int i = 0; i < probes.Length; i++)
        {
            if (!TacticalMapHost.ToGeo(map, probes[i][0], probes[i][1], out double lat, out double lon) || !MissionWeather.GeoToField(lat, lon, out double e, out double n))
            {
                if (i == 0) return;   // the view's centre is off the globe
                continue;
            }
            if (i == 0) { ce = e; cn = n; }
            e0 = Math.Min(e0, e); e1 = Math.Max(e1, e); n0 = Math.Min(n0, n); n1 = Math.Max(n1, n);
        }
        e0 = Math.Max(e0, ce - MaxHalfNm); e1 = Math.Min(e1, ce + MaxHalfNm);
        n0 = Math.Max(n0, cn - MaxHalfNm); n1 = Math.Min(n1, cn + MaxHalfNm);
        if (!(e1 > e0) || !(n1 > n0)) return;
        double w = e1 - e0, h = n1 - n0;
        var b = drawnBox;
        bool inside = b != null && e0 >= b[0] && n0 >= b[1] && e1 <= b[2] && n1 <= b[3];
        bool zoomed = b != null && Math.Max(w, h) < 0.4 * Math.Max(b[2] - b[0], b[3] - b[1]);
        if (ReferenceEquals(field, drawnField) && inside && !zoomed && Math.Abs(t - drawnT) < RebuildGameSeconds) return;

        double pad = Pad * Math.Max(w, h);
        var box = new[] { e0 - pad, n0 - pad, e1 + pad, n1 + pad };
        var picture = MissionWeatherMapRules.Picture(field, t, box[0], box[1], box[2], box[3], frontsOnly: field.Spec.Placed.Count == 0);
        var g = new GeoPicture();
        foreach (var s in picture.Shapes)
        {
            // Fronts only, except under a data set or placed weather: the rain, storm and fog areas are the picture.
            if (s.Kind != MapShapeKind.Front && ShowsFor(field) == null) continue;
            if (s.Kind == MapShapeKind.FrontAhead || s.Kind == MapShapeKind.FrontPips) continue;
            var pts = new List<double[]>(s.Points.Count);
            foreach (var p in s.Points)
                pts.Add(MissionWeather.FieldToGeo(p[0], p[1], out double lat, out double lon) ? new[] { lat, lon } : new[] { double.NaN, double.NaN });
            g.Shapes.Add(new GeoShape { Kind = s.Kind, Closed = s.Closed, Points = pts });
        }
        foreach (var l in picture.Labels)
        {
            if (g.Labels.Count >= MaxLabels) break;
            if (l.Kind != MapShapeKind.StormCore && l.Kind != MapShapeKind.StormMarks) continue;
            if (MissionWeather.FieldToGeo(l.EastNm, l.NorthNm, out double lat, out double lon)) g.Labels.Add(new GeoLabel { Kind = l.Kind, Text = l.Text, Lat = lat, Lon = lon });
        }
        geo = g; last = picture;
        drawnField = field; drawnT = t; drawnBox = box;
        pictures++;
        overlay.Invalidate();
    }

    // The Noesis side: only ever created in the game.
    private sealed class Overlay
    {
        internal MapControl.MapBase Map;
        internal string Placement;
        private Noesis.Panel host;
        private Noesis.Canvas canvas;
        private readonly Dictionary<MapShapeKind, Noesis.Path> paths = new Dictionary<MapShapeKind, Noesis.Path>();
        private readonly List<Noesis.TextBlock> labels = new List<Noesis.TextBlock>();
        private MapCursorNotes notes;
        private double probeX = double.NaN, probeY, probeX2, probeY2, width, height, originX, originY, lastProject = -1;
        private bool dirty = true;

        private static Noesis.Color C(int r, int g, int b, double alpha) => Noesis.Color.FromArgb((byte)Math.Round(Math.Max(0, Math.Min(1, alpha)) * 255), (byte)r, (byte)g, (byte)b);

        // Drawing order (bottom first) and look of each kind.
        private static readonly (MapShapeKind kind, Noesis.Color stroke, float thickness, string dashes, Noesis.Color fill)[] Looks =
        {
            (MapShapeKind.StormRain, C(90, 175, 255, 0.35), 0.8f, null, C(70, 160, 255, 0.10)),
            (MapShapeKind.StormGale, C(255, 200, 90, 0.75), 1.2f, null, default),
            (MapShapeKind.Fog, C(205, 210, 220, 0.55), 1.0f, null, C(190, 195, 205, 0.20)),
            (MapShapeKind.Shower, C(90, 175, 255, 0.75), 1.2f, null, C(70, 160, 255, 0.16)),
            (MapShapeKind.Thunder, C(255, 160, 50, 0.90), 1.6f, null, C(255, 150, 40, 0.18)),
            (MapShapeKind.ThunderCore, default, 0f, null, C(255, 80, 40, 0.30)),
            (MapShapeKind.FrontAhead, C(80, 150, 255, 0.50), 1.4f, "4 3", default),
            (MapShapeKind.Front, C(111, 170, 213, 0.52), 1.1f, null, default),
            (MapShapeKind.FrontPips, default, 0f, null, C(60, 130, 255, 0.95)),
            (MapShapeKind.StormFront, C(80, 150, 255, 0.85), 1.6f, null, default),
            (MapShapeKind.StormTrack, C(255, 255, 255, 0.80), 1.4f, "4 3", default),
            (MapShapeKind.StormCore, C(255, 80, 60, 0.95), 1.6f, null, C(255, 80, 40, 0.20)),
            (MapShapeKind.StormMarks, C(255, 255, 255, 0.95), 1.4f, null, C(10, 14, 20, 0.80)),
        };

        internal static Overlay Attach(MapControl.MapBase map)
        {
            var o = new Overlay { Map = map };
            o.canvas = new Noesis.Canvas { IsHitTestVisible = false, Visibility = Noesis.Visibility.Collapsed, Name = CanvasName };
            foreach (var l in Looks)
            {
                var p = new Noesis.Path { IsHitTestVisible = false };
                if (l.thickness > 0) { p.Stroke = new Noesis.SolidColorBrush(l.stroke); p.StrokeThickness = l.thickness; }
                if (l.dashes != null) p.StrokeDashArray = l.dashes;
                if (l.fill.A > 0) p.Fill = new Noesis.SolidColorBrush(l.fill);
                o.canvas.Children.Add(p);
                o.paths[l.kind] = p;
            }
            for (int i = 0; i < MaxLabels; i++) o.labels.Add(o.Text(12));
            o.host = TacticalMapHost.Attach(map, o.canvas, true, "mission weather map", out o.Placement);
            if (o.host == null) return null;
            // the readout: a section of MNO's one box beside the cursor
            o.notes = MapCursorNotes.Offer(map, MapCursorRules.Weather, o.Note);
            return o;
        }

        private Noesis.TextBlock Text(float size)
        {
            var t = new Noesis.TextBlock
            {
                Foreground = new Noesis.SolidColorBrush(Noesis.Color.FromArgb(255, 230, 240, 255)), FontSize = size, IsHitTestVisible = false,
                Stroke = new Noesis.SolidColorBrush(Noesis.Color.FromArgb(220, 10, 14, 20)), StrokeThickness = 2.5f, Visibility = Noesis.Visibility.Collapsed
            };
            canvas.Children.Add(t);
            return t;
        }

        internal void Show(bool on)
        {
            var v = on ? Noesis.Visibility.Visible : Noesis.Visibility.Collapsed;
            if (canvas.Visibility != v) { canvas.Visibility = v; if (on) dirty = true; else notes?.Refresh(); }
        }

        internal void Invalidate() => dirty = true;

        internal void Clear()
        {
            foreach (var p in paths.Values) p.Data = null;
            foreach (var t in labels) t.Visibility = Noesis.Visibility.Collapsed;
            notes?.Refresh();
        }

        internal void Detach()
        {
            notes?.Withdraw(MapCursorRules.Weather);
            notes = null;
            try { host.Children.Remove(canvas); } catch { }
        }

        // The readout at a point of the map (MapCursorNotes.Source): null
        // while the layer is off or where there is no weather and no front.
        private string Note(double x, double y)
        {
            if (canvas.Visibility != Noesis.Visibility.Visible || !MissionWeather.MapState(out var f, out double t, out var baseline)) return null;
            if (!TacticalMapHost.ToGeo(Map, x, y, out double lat, out double lon) || !MissionWeather.GeoToField(lat, lon, out double fe, out double fn)) return null;
            return MissionWeatherMapRules.Hover(f, t, fe, fn, baseline);
        }

        // Re-project when the picture changed or the map moved (the geo under
        // two fixed view points, the origin or the size shift), at most every
        // `gap` seconds.
        internal bool Draw(GeoPicture g, double now, double gap, out double ms)
        {
            ms = 0;
            double vw = Map.ActualWidth, vh = Map.ActualHeight;
            bool probe = TacticalMapHost.ToGeo(Map, vw / 2, vh / 2, out double cx, out double cy) & TacticalMapHost.ToGeo(Map, vw / 2 + 100, vh / 2, out double x2, out double y2);
            var origin = Map.TranslatePoint(new Noesis.Point(0, 0), canvas);
            const double Deg = 1e-7;
            bool mapMoved = Math.Abs(origin.X - originX) > 0.25 || Math.Abs(origin.Y - originY) > 0.25 || Math.Abs(vw - width) > 0.5 || Math.Abs(vh - height) > 0.5 ||
                            probe && (double.IsNaN(probeX) || Math.Abs(cx - probeX) > Deg || Math.Abs(cy - probeY) > Deg || Math.Abs(x2 - probeX2) > Deg || Math.Abs(y2 - probeY2) > Deg);
            if (!dirty && !mapMoved) return false;
            if (now - lastProject < gap) { dirty = true; return false; }
            lastProject = now;
            var cost = Stopwatch.StartNew();
            dirty = false;
            probeX = probe ? cx : double.NaN; probeY = cy; probeX2 = x2; probeY2 = y2;
            width = vw; height = vh; originX = origin.X; originY = origin.Y;
            double ox = origin.X, oy = origin.Y, jump = Math.Max(vw, vh) / 2;
            var map = Map;
            StormMapGeometry.Project project = (double lat, double lon, out double x, out double y) =>
            {
                x = y = double.NaN;
                if (double.IsNaN(lat)) return false;
                bool ok = TacticalMapHost.ToView(map, lat, lon, out x, out y);
                x += ox; y += oy;
                return ok;
            };
            var data = new Dictionary<MapShapeKind, StringBuilder>();
            foreach (var s in g.Shapes)
            {
                if (!data.TryGetValue(s.Kind, out var sb)) data[s.Kind] = sb = new StringBuilder();
                StormMapGeometry.AppendPolyline(sb, s.Points, project, jump, s.Closed);
            }
            foreach (var l in Looks)
            {
                var p = paths[l.kind];
                if (!data.TryGetValue(l.kind, out var sb) || sb.Length == 0) { p.Data = null; continue; }
                // Overlapping rings of one kind fill as one area (nonzero), not as holes.
                p.Data = new Noesis.StreamGeometry(sb.ToString()) { FillRule = Noesis.FillRule.Nonzero };
            }
            for (int i = 0; i < labels.Count; i++)
            {
                var t = labels[i];
                if (i >= g.Labels.Count || !project(g.Labels[i].Lat, g.Labels[i].Lon, out double x, out double y) || x < -50 || y < -50 || x > ox + vw + 50 || y > oy + vh + 50)
                {
                    t.Visibility = Noesis.Visibility.Collapsed;
                    continue;
                }
                var label = g.Labels[i];
                t.Text = label.Text;
                t.FontSize = label.Kind == MapShapeKind.StormMarks ? 11 : 12;
                t.Opacity = label.Kind == MapShapeKind.StormMarks ? 0.85f : 1f;
                Noesis.Canvas.SetLeft(t, (float)(x + 8));
                Noesis.Canvas.SetTop(t, (float)(y + 6));
                t.Visibility = Noesis.Visibility.Visible;
            }
            ms = cost.Elapsed.TotalMilliseconds;
            return true;
        }
    }
}
