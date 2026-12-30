using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using SeaPower;

namespace Sest.RuntimeFixes;

// MNO's own layers on the tactical map, three entries in its Layers menu:
//   - "Weapon reach": the farthest weapon of the selected unit against
//     aircraft, ships and submarines, cut to the arcs its mounts can fire in;
//     and of the chosen contact once its class is reported, as whole rings;
//   - "Radar reach": how far the selected unit's radar sees a ship and a high
//     aircraft, by its own range or the horizon;
//   - "Contact age and closest approach": how long ago a lost contact was last
//     held, and where the chosen contact and your unit pass nearest.
// The game already has drawings, waypoint times, range circles round a contact
// and the arcs of a weapon the mouse is on, so these are left out here. All
// three start off; what the player switches on stays on in later missions.
// The right-click menu of your unit, and of a contact whose class is reported,
// has "Show ranges" (RangeMenu.cs): what is ticked there is drawn here too, for
// as many units as wanted, until it is unticked or the mission ends.
// Ranges are the weapons' and radars' stated ones: weather, height and jamming
// make them shorter in play.
internal static class MapTools
{
    internal static readonly string[] Names = { "MNO_WEAPON_REACH", "MNO_RADAR_REACH", "MNO_CONTACT_AGE" };
    internal static readonly string[] Texts = { "MNO - Weapon reach of the selected unit", "MNO - Radar reach of the selected unit", "MNO - Contact age and closest approach" };
    internal const int FirstNumber = 620;
    private const string HarmonyId = "io.github.sest-hobby.map-tools";
    private const double Every = 1, MinGap = 0.05;
    private const int MaxLabels = 60;
    // Lines are cut this far (view units) outside the map.
    private const double Beyond = 20;

    private sealed class Shape { internal MapToolStyle Style; internal List<double[]> Points = new List<double[]>(); }
    private sealed class Label { internal MapToolStyle Style; internal string Text; internal double Lat, Lon; }
    private sealed class Picture { internal readonly List<Shape> Shapes = new List<Shape>(); internal readonly List<Label> Labels = new List<Label>(); }

    private static readonly TacticalMapHost.MapWatch watch = new TacticalMapHost.MapWatch();
    private static readonly object[] layers = new object[3];
    private static bool[] on;
    private static bool installed, stopped;
    private static Overlay overlay;
    private static double nextPicture, nextTry, gap = MinGap;
    private static int layerTries;

    internal static HookPlan[] Plan(System.Reflection.Assembly game)
    {
        TacticalMapHost.Bind(game);
        return new[] { new HookPlan(TacticalMapHost.RenderMethod, typeof(MapTools), null, nameof(AfterMapRender), null, null) };
    }

    internal static void Install(System.Reflection.Assembly game)
    {
        foreach (var h in Plan(game)) h.Apply(HarmonyId);
        installed = true;
        RangeMenu.Install(game);
    }

    internal static void AfterMapRender(object __instance)
    {
        if (stopped) return;
        try { watch.Seen(__instance); }
        catch (Exception ex) { Stop(ex); }
    }

    private static void Stop(Exception ex)
    {
        if (stopped) return;
        stopped = true;
        RangeMenu.Ready = false;
        try { overlay?.Detach(); } catch { }
        overlay = null;
        Api.LogFailure("map tools stopped; the game's own map is unchanged", ex);
    }

    private static string ChoicesFile => Path.Combine(MnoWindow.Folder, "map-tools.txt");

    internal static void Reset() { RangeMenu.Reset(); overlay?.Show(false); }
    internal static void Refresh() { nextPicture = 0; }

    internal static void Tick(double now)
    {
        if (!installed || stopped) return;
        try
        {
            var map = watch.Map;
            if (map == null) return;
            if (layers[0] == null && !Layers(now)) return;
            RangeMenu.Ready = true;
            bool any = RangeMenu.Any, changed = false;
            for (int i = 0; i < 3; i++)
            {
                bool v = TacticalMapHost.Visible(layers[i]);
                if (v != on[i]) { on[i] = v; changed = true; }
                any |= v;
            }
            if (changed)
            {
                nextPicture = 0;
                try { Directory.CreateDirectory(MnoWindow.Folder); File.WriteAllText(ChoicesFile, MapToolsRules.Encode(on)); }
                catch (Exception ex) { Api.LogFailure("map tools: the choice of layers stays in memory", ex); }
            }
            if (overlay != null && !ReferenceEquals(overlay.Map, map)) { overlay.Detach(); overlay = null; }
            if (!any) { overlay?.Show(false); return; }
            if (overlay == null)
            {
                if (now < nextTry) return;
                nextTry = now + 1;
                overlay = Overlay.Attach(map);
                if (overlay == null) return;
                nextPicture = 0;
            }
            overlay.Show(true);
            if (now >= nextPicture)
            {
                nextPicture = now + Every;
                overlay.Set(Draw());
            }
            if (overlay.Project(now, gap, out double ms)) gap = IceMapStyle.ProjectGap(MinGap, ms);
        }
        catch (Exception ex) { Stop(ex); }
    }

    private static bool Layers(double now)
    {
        if (now < nextTry) return false;
        nextTry = now + 2;
        if (on == null)
        {
            on = new bool[3];
            try { if (File.Exists(ChoicesFile)) on = MapToolsRules.Parse(File.ReadAllText(ChoicesFile)); }
            catch (Exception ex) { Api.LogFailure("map tools: the saved choice of layers could not be read", ex); }
        }
        try
        {
            for (int i = 2; i >= 0; i--) layers[i] = TacticalMapHost.EnsureLayer(Names[i], Texts[i], FirstNumber + i, out _, on[i]);
            return true;
        }
        catch (Exception) { if (++layerTries >= 5) throw; return false; }
    }

    private static Picture Draw()
    {
        var p = new Picture();
        var own = TacticalPicture.Reference();
        var chosen = TacticalPicture.Contact(ContactsWindow.Chosen);
        if (own != null && on[0]) Rings(p, own._geoPosition, MapToolsRules.Rings(Weapons(own, false), own.Heading.Value, false));
        if (chosen != null && on[0] && TacticalPicture.ClassKnown(chosen) && chosen.Object.isUnit()) Rings(p, chosen.Position.Value, MapToolsRules.Rings(Weapons(chosen.Object, true), 0, true));
        if (own != null && on[1]) Rings(p, own._geoPosition, Radars(own));
        RangeMenu.Draw((unit, centre, rings) => Rings(p, centre, rings), own, on[0], on[1]);
        if (on[2])
        {
            foreach (var r in TacticalPicture.Rows(own))
                if (!r.Live && r.Age >= 5 && p.Labels.Count < MaxLabels && TacticalPicture.Contact((ObjectBase)r.Key) is Vehicle v)
                    p.Labels.Add(new Label { Style = MapToolStyle.Track, Text = TacticalRules.Age(r.Age) + " old", Lat = v.Position.Value._latitude, Lon = v.Position.Value._longitude });
            if (own != null && chosen != null) Pass(p, own, chosen);
        }
        return p;
    }

    // Both units' ways to where they pass nearest, and the line between them there.
    private static void Pass(Picture p, ObjectBase own, Vehicle v)
    {
        var r = TacticalPicture.Row(v, own);
        if (r == null || double.IsNaN(r.ClosestNm) || r.ClosestSeconds > 6 * 3600) return;
        double hours = r.ClosestSeconds / 3600;
        TacticalPicture.OwnMotion(own, out double oe, out double on);
        TacticalPicture.Motion(v.UnityVelocityVector, out double ve, out double vn);
        var a = At(own._geoPosition, oe * hours, on * hours);
        var b = At(v.Position.Value, ve * hours, vn * hours);
        var way = new Shape { Style = MapToolStyle.Pass };
        foreach (var g in new[] { own._geoPosition, a, b, v.Position.Value }) way.Points.Add(new[] { g._latitude, g._longitude });
        p.Shapes.Add(way);
        p.Labels.Add(new Label { Style = MapToolStyle.Pass, Text = "nearest " + ContactListRules.ClosestText(r) + " (" + r.Track + ")", Lat = b._latitude, Lon = b._longitude });
    }

    // On the game's own flat grid, as its ranges are measured.
    private static GeoPosition At(GeoPosition from, double eastNm, double northNm) =>
        from.OffsetByGridVector(new UnityEngine.Vector3((float)(eastNm / TacticalRules.NmPerUnit), 0f, (float)(northNm / TacticalRules.NmPerUnit)));

    private static void Rings(Picture p, GeoPosition centre, IEnumerable<MapToolsRules.Ring> rings)
    {
        double[] Point(double bearing, double nm)
        {
            if (MapToolsRules.OnGlobe(centre._latitude, nm))
            {
                StormMapGeometry.Destination(centre._latitude, centre._longitude, bearing, nm, out double lat, out double lon);
                return new[] { lat, lon };
            }
            TacticalRules.Polar(bearing, nm, out double e, out double n);
            var g = At(centre, e, n);
            return new[] { g._latitude, g._longitude };
        }
        foreach (var r in rings)
        {
            if (r == null) continue;
            foreach (var part in r.Parts)
            {
                var s = new Shape { Style = r.Style };
                foreach (var q in part) s.Points.Add(Point(q[0], q[1]));
                p.Shapes.Add(s);
            }
            var at = Point(r.LabelBearing, r.Nm);
            p.Labels.Add(new Label { Style = r.Style, Text = r.Label, Lat = at[0], Lon = at[1] });
        }
    }

    // A contact's weapons are those its class carries, whether it still has them or not.
    internal static List<MapToolsRules.Weapon> Weapons(ObjectBase o, bool contact)
    {
        var list = new List<MapToolsRules.Weapon>();
        foreach (var pair in o.AmmunitionNameToAmmunitionDictionary)
        {
            var ap = pair.Value?._ap;
            if (ap == null || !contact && o.getAmmunitionAmountByName(pair.Key) <= 0 || !TacticalPicture.Weapon(ap)) continue;
            int target = ap._targetType == Ammunition.Target.AAW ? 0 : ap._targetType == Ammunition.Target.ASuW ? 1 : ap._targetType == Ammunition.Target.ASW ? 2 : -1;
            if (target < 0) continue;
            var w = new MapToolsRules.Weapon { Name = ap._displayedName ?? pair.Key, Target = target, Nm = ap._launchRangesInUnity.y * TacticalRules.NmPerUnit };
            if (!contact)
            {
                var systems = o.GetWeaponSystemsForAmmunition(pair.Key, false);
                if (systems != null)
                    foreach (var s in systems)
                        foreach (var arc in WeaponArcHoverManager.GetArcSpans(s?._vwp?._firingArcs)) w.Arcs.Add(new double[] { arc.x, arc.y });
            }
            list.Add(w);
        }
        return list;
    }

    internal static IEnumerable<MapToolsRules.Ring> Radars(ObjectBase o)
    {
        double air = 0, sea = 0, airHorizon = 0, seaHorizon = 0;
        if (o._obp?._sensorSystems == null) yield break;
        foreach (var s in o._obp._sensorSystems)
        {
            if (!(s is SensorSystemRadar r) || r._radar?._rp == null || r._type == SensorSystemRadar.RadarType.Targeting || r.Inoperable.Value) continue;
            double nm = r._radar._rp._maxRange * TacticalRules.NmPerUnit;
            var role = r._radar._rp._role;
            float height = r.SensorPosition.y;
            if (role != RadarParameters.Role.Surface) { air = Math.Max(air, nm); airHorizon = Math.Max(airHorizon, Horizon(height, MapToolsRules.HighAircraftM)); }
            if (role != RadarParameters.Role.Air) { sea = Math.Max(sea, nm); seaHorizon = Math.Max(seaHorizon, Horizon(height, MapToolsRules.ShipHeightM)); }
        }
        yield return MapToolsRules.Radar("Radar, a ship", sea, seaHorizon, 180);
        yield return MapToolsRules.Radar("Radar, a high aircraft", air, airHorizon, 200);
    }

    // Every radar and sonar with a stated range, as the menu lists them. The
    // view of your own unit's sensor is the one its mount has now; a contact's
    // is drawn all round.
    internal static List<MapToolsRules.Weapon> Sensors(ObjectBase o, bool contact)
    {
        var list = new List<MapToolsRules.Weapon>();
        if (o._obp?._sensorSystems == null) return list;
        foreach (var s in o._obp._sensorSystems)
        {
            if (s == null || !contact && s.Inoperable.Value) continue;
            var e = new MapToolsRules.Weapon { Name = s.DisplayName?.Value };
            if (s is SensorSystemRadar r && r._radar?._rp != null) { e.Target = 3; e.Nm = r._radar._rp._maxRange * TacticalRules.NmPerUnit; }
            else if (s is SensorSystemSonar n && n._sonar?._sp != null) { e.Target = 4; e.Nm = Math.Max(n._sonar._sp._activeRangeInKm, n._sonar._sp._passiveRangeInKm) / 1.852; }
            else continue;
            if (!contact && s._mountObject != null)
            {
                var view = MapToolsRules.View(s._horizontalViewArc.x, s._horizontalViewArc.y, s._mountObject.transform.eulerAngles.y);
                if (view != null) e.Arcs.Add(view);
            }
            list.Add(e);
        }
        return list;
    }

    private static double Horizon(float height, double targetMetres) =>
        RadarCalculator.getRadarHorizon(height, (float)(targetMetres / TacticalRules.MetresPerUnit)) * TacticalRules.NmPerUnit;

    // The Noesis side: only ever created in the game.
    private sealed class Overlay
    {
        internal MapControl.MapBase Map;
        private Noesis.Panel host;
        private Noesis.Canvas canvas;
        private Picture picture = new Picture();
        private bool dirty = true;
        private double x0 = double.NaN, y0, x1, y1, width, height, left, top, last = -1;
        // One path a line, kept for the next picture: the time a dashed path takes
        // grows with the square of its dashes, so many lines never share one.
        private readonly Dictionary<MapToolStyle, List<Noesis.Path>> paths = new Dictionary<MapToolStyle, List<Noesis.Path>>();
        private readonly Noesis.Canvas lines = new Noesis.Canvas { IsHitTestVisible = false };
        private readonly Dictionary<MapToolStyle, Noesis.Brush> inks = new Dictionary<MapToolStyle, Noesis.Brush>();
        private readonly List<Noesis.TextBlock> labels = new List<Noesis.TextBlock>();

        private static readonly (MapToolStyle style, byte r, byte g, byte b, string dashes)[] Looks =
        {
            (MapToolStyle.Radar, 170, 180, 195, "4 3"), (MapToolStyle.Air, 120, 190, 255, null), (MapToolStyle.Surface, 255, 190, 90, null),
            (MapToolStyle.Subsurface, 120, 225, 190, null), (MapToolStyle.Known, 255, 120, 110, "6 3"), (MapToolStyle.Pass, 240, 230, 140, "3 3"), (MapToolStyle.Track, 215, 215, 215, null),
            (MapToolStyle.Sonar, 150, 160, 255, "6 3")
        };

        internal static Overlay Attach(MapControl.MapBase map)
        {
            var o = new Overlay { Map = map, canvas = new Noesis.Canvas { IsHitTestVisible = false, Visibility = Noesis.Visibility.Collapsed, Name = "MnoMapTools" } };
            foreach (var l in Looks)
            {
                var ink = new Noesis.SolidColorBrush(Noesis.Color.FromArgb(200, l.r, l.g, l.b));
                o.inks[l.style] = ink;
                o.paths[l.style] = new List<Noesis.Path>();
            }
            o.canvas.Children.Add(o.lines);
            o.host = TacticalMapHost.Attach(map, o.canvas, true, "map tools", out _);
            return o.host == null ? null : o;
        }

        private Noesis.Path Line(MapToolStyle style, int index)
        {
            var list = paths[style];
            while (list.Count <= index)
            {
                var p = new Noesis.Path { IsHitTestVisible = false, Stroke = inks[style], StrokeThickness = 1.2f };
                string dashes = Array.Find(Looks, l => l.style == style).dashes;
                if (dashes != null) p.StrokeDashArray = dashes;
                lines.Children.Add(p);
                list.Add(p);
            }
            return list[index];
        }

        internal void Show(bool on)
        {
            var v = on ? Noesis.Visibility.Visible : Noesis.Visibility.Collapsed;
            if (canvas.Visibility != v) { canvas.Visibility = v; dirty = true; }
        }
        internal void Set(Picture p) { picture = p; dirty = true; }
        internal void Detach() { try { host.Children.Remove(canvas); } catch { } }

        // Anew when the picture changed or the map moved, at most every `gap` seconds.
        internal bool Project(double now, double gap, out double ms)
        {
            ms = 0;
            double w = Map.ActualWidth, h = Map.ActualHeight;
            bool ok = TacticalMapHost.ToGeo(Map, w / 2, h / 2, out double a, out double b) & TacticalMapHost.ToGeo(Map, w / 2 + 100, h / 2, out double c, out double d);
            var origin = Map.TranslatePoint(new Noesis.Point(0, 0), canvas);
            const double Deg = 1e-7;
            bool moved = Math.Abs(origin.X - left) > 0.25 || Math.Abs(origin.Y - top) > 0.25 || Math.Abs(w - width) > 0.5 || Math.Abs(h - height) > 0.5 ||
                ok && (double.IsNaN(x0) || Math.Abs(a - x0) > Deg || Math.Abs(b - y0) > Deg || Math.Abs(c - x1) > Deg || Math.Abs(d - y1) > Deg);
            if (!dirty && !moved) return false;
            if (now - last < gap) { dirty = true; return false; }
            last = now;
            dirty = false;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            x0 = ok ? a : double.NaN; y0 = b; x1 = c; y1 = d; width = w; height = h; left = origin.X; top = origin.Y;
            var map = Map;
            double ox = left, oy = top;
            StormMapGeometry.Project project = (double lat, double lon, out double x, out double y) =>
            {
                bool seen = TacticalMapHost.ToView(map, lat, lon, out x, out y);
                x += ox; y += oy;
                return seen;
            };
            var used = new Dictionary<MapToolStyle, int>();
            foreach (var s in picture.Shapes)
            {
                var data = new StringBuilder();
                StormMapGeometry.AppendClipped(data, s.Points, project, ox - Beyond, oy - Beyond, ox + w + Beyond, oy + h + Beyond);
                if (data.Length == 0) continue;
                used.TryGetValue(s.Style, out int n);
                Line(s.Style, n).Data = new Noesis.StreamGeometry(data.ToString());
                used[s.Style] = n + 1;
            }
            foreach (var p in paths)
                for (int i = used.TryGetValue(p.Key, out int n) ? n : 0; i < p.Value.Count; i++) p.Value[i].Data = null;
            while (labels.Count < picture.Labels.Count)
            {
                var t = new Noesis.TextBlock { FontSize = 11, IsHitTestVisible = false, StrokeThickness = 2.5f, Stroke = new Noesis.SolidColorBrush(Noesis.Color.FromArgb(220, 10, 14, 20)) };
                labels.Add(t);
                canvas.Children.Add(t);
            }
            for (int i = 0; i < labels.Count; i++)
            {
                var t = labels[i];
                double x = 0, y = 0;
                bool shown = i < picture.Labels.Count && project(picture.Labels[i].Lat, picture.Labels[i].Lon, out x, out y) && x > ox - 50 && y > oy - 50 && x < ox + w + 50 && y < oy + h + 50;
                ToolUi.Show(t, shown);
                if (!shown) continue;
                ToolUi.Set(t, picture.Labels[i].Text);
                t.Foreground = inks[picture.Labels[i].Style];
                Noesis.Canvas.SetLeft(t, (float)(x + 6));
                Noesis.Canvas.SetTop(t, (float)(y + (picture.Labels[i].Style == MapToolStyle.Track ? 14 : 3)));
            }
            ms = clock.Elapsed.TotalMilliseconds;
            return true;
        }
    }
}
