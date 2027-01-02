using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using MapControl;
using Noesis;
using Sest.RuntimeFixes;
using SeaPower;
using SeapowerUI.ViewModels;

namespace Mno.Ground;

// The ground war on the campaign's globe: the world's roads, the troops on
// them with the way they still have to go, the bridges that are down and the
// places troops can be sent to. A click on a place opens F11, Orders with it.
//
// The roads go through the game's own line renderer (MapControl.MapRenderable),
// as Dynamic Campaign Mod's sea lanes do: one source of MNO's is handed to the
// globe beside them, and filled anew when the view comes to other squares of
// the world. The signs stand in a panel of the map like DCM's bases.
internal static class GroundMap
{
    private const string HarmonyId = "io.github.sest-hobby.ground-war.map", Feature = "the GCO road map";
    private static bool on, stopped;
    private static MethodInfo sources, frame, detach, rebind, layerAttach, layerDetach;
    private static FieldInfo uiSim, uiMirror, uiLayer;
    private static PropertyInfo pixels, toolInUse;
    private static DependencyProperty parentMap;

    internal static void Start(Assembly native) => DcmAttach.When(native, Feature, Install, Stop);

    internal static void Stop(Exception ex)
    {
        if (stopped) return;
        stopped = true;
        Api.LogFailure("The GCO road map stopped; the ground missions go on without it", ex);
        try { lines?.Set(new List<Lines.Row>()); TakeDown(); } catch (Exception) { }
    }

    private static PropertyInfo P(Type t, string name, Type kind) => t.GetProperty(name, Api.All) is PropertyInfo p && p.PropertyType == kind && p.CanRead ? p : throw new MissingMemberException(t.FullName, name);

    internal static void Bind(Assembly a)
    {
        Dcm.Bind(a);
        Type none = typeof(void), ui = Api.Type(a, "DynamicCampaignMod.UI.CampaignUI"), layer = Api.Type(a, "DynamicCampaignMod.UI.Map.BaseLayer"), globe = Api.Type(a, "DynamicCampaignMod.UI.Map.GlobeLines");
        sources = Dcm.M(globe, "Sources", typeof(IEnumerable<MapRenderable>));
        frame = Dcm.M(ui, "Frame", none); detach = Dcm.M(ui, "Detach", none); rebind = Dcm.M(ui, "BindBaseDoubleClicks", none); layerAttach = Dcm.M(layer, "Attach", none); layerDetach = Dcm.M(layer, "Detach", none);
        uiSim = Dcm.F(ui, "_sim", Dcm.Sim); uiMirror = Dcm.F(ui, "_mirror"); uiLayer = Dcm.F(ui, "_baseLayer", layer);
        pixels = P(uiMirror.FieldType, "PixelsPerDegree", typeof(double)); toolInUse = P(Api.Type(a, "DynamicCampaignMod.UI.Map.DrawingTools"), "InUse", typeof(bool));
    }

    internal static void Install(Assembly a)
    {
        if (DcmAttach.Refusal(a, Feature) is string refused) { Api.Log("GCO road map not installed: " + refused); return; }
        Bind(a);
        Api.Hooks(sources, typeof(GroundMap), null, nameof(AfterSources), HarmonyId);
        Api.Postfix(frame, typeof(GroundMap), nameof(AfterFrame), HarmonyId);
        Api.Hooks(detach, typeof(GroundMap), nameof(BeforeDetach), null, HarmonyId);
        WorldGround.Changed = game => redraw = true;
        on = true;
        Api.Log("GCO road map installed: roads, troops on the way and broken bridges on the campaign's globe (F11, Orders)");
    }

    // ---- The lines -----------------------------------------------------------------------------

    private sealed class Lines : MapRenderable
    {
        internal struct Row { internal List<GeoPosition> Points; internal MapStroke Stroke; internal byte Layer; }
        private static readonly List<GeoPosition> nothing = new List<GeoPosition>();
        private List<Row> rows = new List<Row>();
        private MapRenderContext last; private int most;
        internal void Set(List<Row> all) { rows = all; MarkDirty(); }

        // The renderer knows a line by its turn: those no longer needed are emptied, not left out.
        protected override void Render(MapRenderContext ctx)
        {
            if (!ReferenceEquals(ctx, last)) { last = ctx; most = 0; }
            foreach (var r in rows) ctx.Polyline(r.Layer).Visible(true).Pickable(false).Stroke(in r.Stroke).Vertices(r.Points);
            for (int i = rows.Count; i < most; i++) ctx.Polyline(RoadLayer).Visible(false).Pickable(false).Vertices(nothing);
            most = Math.Max(most, rows.Count);
        }
    }

    private const byte RoadLayer = 83, RouteLayer = 101; // under DCM's sectors and railways; over its fronts
    private static Lines lines;
    internal static void AfterSources(ref IEnumerable<MapRenderable> __result)
    {
        if (!on || stopped || __result == null) return;
        try { lines ??= new Lines(); seen = null; __result = __result.Concat(new[] { lines }).ToList(); }
        catch (Exception ex) { Stop(ex); }
    }

    private static MapStroke Stroke(byte r, byte g, byte b, float shown, float wide, float dash = 0, float gap = 0)
    {
        var day = Color.FromArgb(255, r, g, b); var s = MapStroke.From(day, day, wide, shown);
        s.DashLength = dash; s.GapLength = gap; return s;
    }

    // Motorways warm and wide, tracks thin and broken.
    private static MapStroke RoadStroke(int kind, int level)
    {
        float more = level == 0 ? 0.8f : level == 1 ? 1f : 1.25f;
        return kind == 0 ? Stroke(226, 170, 96, 0.62f, 1.1f * more) : kind == 1 ? Stroke(206, 186, 150, 0.5f, 0.8f * more) : kind == 2 ? Stroke(190, 184, 172, 0.4f, 0.65f * more) : Stroke(176, 168, 152, 0.4f, 0.6f * more, 4, 4);
    }

    // ---- With every picture of the map -----------------------------------------------------------

    private static object ui; private static MapPanel panel; private static bool redraw; private static double next;
    private static string seen, signed; private static RoadTiles tiles; private static List<Lines.Row> roads = new List<Lines.Row>();
    private static readonly Dictionary<RoadTiles.Line, List<GeoPosition>> points = new Dictionary<RoadTiles.Line, List<GeoPosition>>();

    internal static void AfterFrame(object __instance)
    {
        if (!on || stopped || NoesisTeardown.InProgress) return;
        try
        {
            if (!ReferenceEquals(ui, __instance)) { TakeDown(); ui = __instance; seen = signed = null; redraw = false; }
            if (redraw) { redraw = false; object bases = uiLayer.GetValue(ui); layerDetach.Invoke(bases, null); layerAttach.Invoke(bases, null); rebind.Invoke(ui, null); signed = null; }
            double now = UnityEngine.Time.realtimeSinceStartup; if (now < next) return; next = now + 0.2;
            if (!(WorldGround.Of(uiSim.GetValue(ui)) is WorldGround.Theatre t)) return;
            Look(t);
        }
        catch (Exception ex) { Stop(ex); }
    }

    internal static void BeforeDetach() { try { TakeDown(); ui = null; lines?.Set(new List<Lines.Row>()); roads = new List<Lines.Row>(); } catch (Exception ex) { Stop(ex); } }

    private static void TakeDown()
    {
        if (panel == null) return;
        var gone = panel; panel = null; marks.Clear();
        if (Singleton<CampaignViewModel>.InstanceExists()) Singleton<CampaignViewModel>.Instance.Map?.Map?.ForegroundElements.Remove(gone);
    }

    private static void Look(WorldGround.Theatre t)
    {
        var map = Singleton<CampaignViewModel>.Instance.Map?.Map; if (map == null) return;
        double ppd = (double)pixels.GetValue(uiMirror.GetValue(ui), null), lat = map.Center._latitude, lon = map.Center._longitude;
        if (!(ppd > 0)) return;
        double high = UnityEngine.Screen.height / 2.0 / ppd, wide = UnityEngine.Screen.width / 2.0 / ppd;
        int level = t.War.Map == 0 ? -1 : RoadTiles.Level(ppd, t.War.Map == 2);
        var squares = level < 0 ? new List<int>() : RoadTiles.Around(level, lat, lon, high, wide);
        DateTime at = Dcm.Time(t.State);
        string stand = level + ":" + string.Join(",", squares), moved = at.Ticks / TimeSpan.TicksPerHour + "|" + t.War.Made + "|" + t.War.Missions.Count + "|" + t.War.Down.Count + "|" + t.War.Places.Count + "|" + t.War.Founded.Count + "|" + t.War.Targets.Count;
        bool other = stand != seen;
        if (other)
        {
            seen = stand; tiles ??= new RoadTiles(WorldGround.Roads); roads = new List<Lines.Row>();
            foreach (int q in squares) foreach (var l in tiles.Of(level, q)) roads.Add(new Lines.Row { Points = Points(l), Stroke = RoadStroke(l.Class, level), Layer = RoadLayer });
        }
        string signs = moved + "|" + Math.Round(lat / high * 3) + "|" + Math.Round(lon / wide * 3) + "|" + Math.Round(Math.Log(ppd) * 4);
        if (!other && signs == signed) return;
        bool ways = signed == null || !signed.StartsWith(moved + "|", StringComparison.Ordinal); signed = signs;
        if (ways) Routes(t, at);
        if ((ways || other) && lines != null) lines.Set(roads.Concat(routes).ToList());
        Marks(t, at, ppd, lat, lon, high, wide);
    }

    private static List<GeoPosition> Points(RoadTiles.Line l)
    {
        if (points.TryGetValue(l, out var p)) return p;
        p = new List<GeoPosition>(l.Lat.Length); for (int i = 0; i < l.Lat.Length; i++) p.Add(new GeoPosition(l.Lat[i], l.Lon[i]));
        return points[l] = p;
    }

    // The way our troops still have to go. Of the enemy's only where they were seen.
    private static List<Lines.Row> routes = new List<Lines.Row>();
    private static void Routes(WorldGround.Theatre t, DateTime at)
    {
        routes = new List<Lines.Row>();
        foreach (var m in t.War.Missions.Where(m => m.Side == t.Player))
        {
            var line = t.Sim.Route(m, at); if (line.Count < 2) continue;
            routes.Add(new Lines.Row { Points = line.Select(p => new GeoPosition(p.Lat, p.Lon)).ToList(), Layer = RouteLayer, Stroke = m.Own ? Stroke(130, 205, 255, 0.95f, 1.6f, 7, 4) : Stroke(130, 180, 220, 0.6f, 1.1f, 7, 5) });
        }
    }

    // ---- The signs --------------------------------------------------------------------------------------

    private static readonly List<FrameworkElement> marks = new List<FrameworkElement>();
    private static readonly double[] PlacesFrom = { 60, 110 }; // pixels a degree: the larger places, then all
    internal const int MostMarks = 180;

    private static void Marks(WorldGround.Theatre t, DateTime at, double ppd, double lat, double lon, double high, double wide)
    {
        var map = Singleton<CampaignViewModel>.Instance.Map.Map;
        if (panel == null)
        {
            panel = new MapPanel();
            parentMap ??= typeof(MapPanel).GetField("ParentMapProperty", Api.All)?.GetValue(null) as DependencyProperty ?? throw new MissingFieldException("MapPanel", "ParentMapProperty");
            panel.SetBinding(parentMap, new Binding { RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(MapBase), 0) });
            map.ForegroundElements.Insert(0, panel); // under the bases and the ships
        }
        foreach (var e in marks) panel.Children.Remove(e); marks.Clear();
        string side = t.Player; var war = t.War;
        bool In(double la, double lo) => Math.Abs(la - lat) < high * 1.3 && Math.Abs(Turn(lo - lon)) * Math.Max(0.15, Math.Cos(la * Math.PI / 180)) < wide * 1.3;
        if (ppd >= PlacesFrom[0] && war.Map > 0)
        {
            bool all = ppd >= PlacesFrom[1];
            foreach (var p in WorldGround.Places.Where(p => p.Kind != "base" && In(p.Lat, p.Lon) && !war.Founded.Contains(p.Id) && (all || p.Worth >= 4 || p.Kind == "fuel")).OrderByDescending(p => p.Worth).Take(MostMarks))
            {
                string held = t.Sim.Holder(p); if (held == null) continue;
                var place = p; bool ours = held == side;
                Sign(PlaceShape(p), ours ? OursColour : TheirsColour, 9, p.Lat, p.Lon, p.Name + "\n" + Words(p) + (ours ? ", on our side" : ", the enemy's. Click to send troops there."), ours ? null : () => GroundPage.Open(place));
            }
        }
        // Straits and canals: who listens there. From farther away than the places.
        if (ppd >= RoadTiles.From[0] && war.Map > 0) foreach (var g in t.Sim.Gates.Where(g => In(g.Lat, g.Lon)).Take(MostMarks / 2))
        {
            string enemy = GroundSim.Other(side); bool us = t.Sim.Post(g, side) != null, them = t.Sim.Post(g, enemy) != null; var water = g;
            Sign("M 0 4.5 Q 2.2 1.5 4.5 4.5 Q 6.8 7.5 9 4.5 M 0 0 L 0 9 M 9 0 L 9 9", us && !them ? OursColour : them && !us ? TheirsColour : RoadSign, 10, g.Lat, g.Lon,
                g.Name + "\n" + (us && them ? "Both sides listen there." : us ? "Our listening post hears submarines there." : them ? "The enemy listens there for our submarines." : "Nobody listens there.")
                + (g.Canal ? t.Sim.Shut(g, side) ? "\nClosed to our transports." : t.Sim.Shut(g, enemy) ? "\nClosed to the enemy's transports." : "" : ""), () => GroundPage.Open(water));
        }
        // Bridges: the player's targets always, the larger ones from near by. A click looks at one on F11, Orders.
        void Bridge(int key, bool picked)
        {
            var s = t.Sim.Span(key); if (s == null || !In(s.Lat, s.Lon) || war.WaitNow(key, s.Wide, at) > 0) return;
            Sign(picked ? "M 0 2 L 9 2 M 0 7 L 9 7 M 4.5 -3 L 4.5 12" : "M 0 2 L 9 2 M 0 6 L 9 6", picked ? DownColour : RoadSign, 9, s.Lat, s.Lon, BridgeSite.Called(s, GroundSim.OfRail(key)) + (picked ? "\nYour target: it is in the strike menus." : "\nClick to make it a target."), () => GroundPage.Open(key), picked ? 2f : 1.4f);
        }
        var targets = new HashSet<int>(war.Targets.Where(x => x.Value == side).Select(x => x.Key));
        if (ppd >= RoadTiles.From[0]) foreach (int key in targets) Bridge(key, true);
        if (ppd >= RoadTiles.From[2] && war.Map > 0)
            foreach (var s in WorldGround.Roads.Spans.Where(s => s.Wide >= 2 && In(s.Lat, s.Lon) && !targets.Contains(s.Number)).OrderByDescending(s => s.Wide).Take(MostMarks / 2)) Bridge(s.Number, false);
        foreach (var d in war.Down.Where(d => d.Value.Until > at))
        {
            var s = (d.Value.Rail ? WorldGround.Rails : WorldGround.Roads).Spans[d.Key - (d.Value.Rail ? GroundWar.RailBridges : 0)];
            if (ppd >= RoadTiles.From[0] && In(s.Lat, s.Lon)) Sign("M 0 0 L 9 9 M 9 0 L 0 9", DownColour, 9, s.Lat, s.Lon, (d.Value.Rail ? "Railway bridge down: " : "Road bridge down: ") + s.Name + "\nCosts a column " + Math.Round(war.WaitNow(d.Key, s.Wide, at)) + " hours. Whole again about " + d.Value.Until.ToString("d MMM", System.Globalization.CultureInfo.InvariantCulture) + ".", null, 2f);
        }
        foreach (var m in war.Missions.Where(m => m.Side == side || m.Seen))
        {
            if (!In(m.Lat, m.Lon)) continue;
            bool ours = m.Side == side; var target = t.Sim.At(m.To);
            // The signs of the staff maps: a crossed box for infantry, an oval in it for tanks, wings below for troops from the air.
            Sign("M 0 0 L 20 0 L 20 13 L 0 13 Z M 0 0 L 20 13 M 20 0 L 0 13" + (m.Arms == 1 ? " M 4 6.5 C 4 2.5 16 2.5 16 6.5 C 16 10.5 4 10.5 4 6.5 Z" : "") + (m.Way == GroundWar.Drop ? " M 6 13 Q 8 9.5 10 13 Q 12 9.5 14 13" : ""), ours ? OursColour : TheirsColour, 22, m.Lat, m.Lon,
                ours ? GroundPage.Line(t.Sim, m, at) : "Enemy troops: " + GroundWar.Count(m.Battalions) + ", probably for " + (target?.Name ?? "one of our places"), () => GroundPage.Open((Place)null), 1.6f);
        }
    }

    private static string Words(Place p) => p.Kind == "airfield" ? (p.Paved ? "Airfield" : "Airstrip") + ", runway of " + p.Runway.ToString("#,0") + " m" : p.Kind == "port" ? "Port" : "Oil and gas";
    private static string PlaceShape(Place p) => p.Kind == "airfield" ? "M 4.5 0 A 4.5 4.5 0 1 0 4.5 9 A 4.5 4.5 0 1 0 4.5 0 Z M 2 7 L 7 2" : p.Kind == "port" ? "M 4.5 0 L 4.5 9 M 2 2.5 L 7 2.5 M 0 5 Q 0.5 9 4.5 9 Q 8.5 9 9 5" : "M 4.5 0 L 8 9 L 1 9 Z";
    private static double Turn(double d) => d > 180 ? d - 360 : d < -180 ? d + 360 : d;

    private static readonly Color OursColour = Color.FromArgb(235, 140, 205, 255), TheirsColour = Color.FromArgb(235, 255, 140, 120), DownColour = Color.FromArgb(255, 255, 80, 70), RoadSign = Color.FromArgb(220, 214, 200, 160), Under = Color.FromArgb(150, 12, 18, 24);

    private static void Sign(string shape, Color colour, float size, double lat, double lon, string words, Action click, float wide = 1.2f)
    {
        var plate = new Grid { Background = new SolidColorBrush(Under), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, ToolTip = words };
        plate.Children.Add(new Path { Data = Geometry.Parse(shape), Stroke = new SolidColorBrush(colour), StrokeThickness = wide, Width = size, Height = size > 20 ? 15 : size, Stretch = Stretch.Uniform, Margin = new Thickness(2f), IsHitTestVisible = false });
        if (click != null) plate.MouseLeftButtonDown += (sender, args) =>
        {
            if ((bool)toolInUse.GetValue(null, null)) return;
            try { click(); args.Handled = true; } catch (Exception ex) { Stop(ex); }
        };
        MapPanel.SetLocation(plate, new Location(lat, lon));
        panel.Children.Add(plate); marks.Add(plate);
    }
}
