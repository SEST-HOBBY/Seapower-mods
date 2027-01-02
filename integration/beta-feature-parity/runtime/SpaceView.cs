using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Noesis;
using SeaPower;
using SeapowerUI;
using SeapowerUI.ViewModels;

namespace Sest.RuntimeFixes;

// The satellites of Global Command Operations on the campaign globe, as orbits
// in space (owner, 1 January 2027). The lines were Dynamic Campaign Mod's: flat
// tracks on the ground for the next passes, fed by WorldSpace.cs. In a campaign
// with MNO's satellites this draws in their place; everywhere else DCM's own
// layer stays as it is.
//
// - What is drawn and where: SpaceViewRules.cs. What is known: WorldSpaceView.cs,
//   from the campaign's own orbits, passes and clock. This file puts the two on
//   the map.
// - DCM's own switch "Satellite passes" (the map's Intel layers) still turns it
//   all on and off, and it goes where DCM's layer goes.
// - A small bar at the lower left of the map: what to show, which satellites,
//   whose, and up to twelve hours ahead. The choices are kept for the next time.
// - Drawn anew when the map or the clock moved, a few paths for the lot. What a
//   drawing costs is measured, and a slow one is drawn less often.
// - A fault ends this alone: DCM's lines come back.
internal static class SpaceView
{
    private const string HarmonyId = "io.github.sest-hobby.space-view", Feature = "the GCO satellite view";
    private const double EarthMetres = 6378137;
    private static bool on, stopped, failedToKeep;
    private static FieldInfo layerSim, layerRoot, layerLines, layerPanel, layerRevision;
    private static PropertyInfo layerHidden, mirror, scale;
    private static MethodInfo moverOf, letGo, colourOf, colourVersion;
    private static MethodInfo options, keepOptions;
    private static FieldInfo wanted; // DCM's own switch "Satellite passes"
    private static object[] meanings; // ours, the enemy's, a warning

    internal static void Start(Assembly native) => DcmAttach.When(native, Feature, Install, Stop);

    internal static void Bind(Assembly a)
    {
        const string Ui = "DynamicCampaignMod.UI.";
        Type layerType = Api.Type(a, Ui + "Map.SatelliteLayer"), session = Api.Type(a, "DynamicCampaignMod.Game.Session.CampaignSession"), mirrorType = Api.Type(a, "DynamicCampaignMod.Game.Mirror.MapMirror"),
            mover = Api.Type(a, "DynamicCampaignMod.Core.State.Mover"), colours = a.GetType(Ui + "Kit.ModColours", false);
        PropertyInfo P(Type t, string n, Type type)
        {
            var p = t.GetProperty(n, Api.All);
            if (p == null || p.PropertyType != type || p.GetGetMethod(true) == null) throw new MissingMemberException(t.FullName, n);
            return p;
        }
        layerSim = WorldScore.F(layerType, "_sim", Api.Type(a, "DynamicCampaignMod.Core.Sim.CampaignSim"));
        layerRoot = WorldScore.F(layerType, "_root", typeof(Grid)); layerLines = WorldScore.F(layerType, "_lines", typeof(Canvas)); layerPanel = WorldScore.F(layerType, "_panel", typeof(MapControl.MapPanel)); layerRevision = WorldScore.F(layerType, "_revision", typeof(int));
        layerHidden = P(layerType, "Hidden", typeof(bool)); mirror = P(session, "Mirror", mirrorType); scale = P(Api.Type(a, Ui + "Kit.UiScale"), "Factor", typeof(double));
        moverOf = WorldScore.M(mirrorType, "MoverOf", mover, typeof(object)); letGo = WorldScore.M(Api.Type(a, Ui + "Map.GlobeLines"), "LetGo", typeof(void), typeof(Panel));
        if (colours != null) // from DCM 1.0.6 on the player can choose his sides' colours
        {
            Type meaning = Api.Type(a, "DynamicCampaignMod.Core.Sim.MapColours").GetNestedType("Meaning", Api.All) ?? throw new MissingMemberException("MapColours.Meaning");
            colourOf = WorldScore.M(colours, "Of", typeof(Color), meaning, typeof(Color)); colourVersion = P(colours, "Version", typeof(int)).GetGetMethod(true);
            meanings = new[] { "Ours", "Enemy", "Warning" }.Select(n => Enum.Parse(meaning, n)).ToArray();
        }
        Type kept = Api.Type(a, "DynamicCampaignMod.Game.Session.ModOptions");
        options = P(kept, "Current", kept).GetGetMethod(true); wanted = WorldScore.F(kept, "ShowSatellites", typeof(bool)); keepOptions = WorldScore.M(kept, "Save", typeof(void));
        WorldSpace.BindSight(a);
        attach = WorldScore.M(layerType, "Attach", typeof(void)); detach = WorldScore.M(layerType, "Detach", typeof(void)); refresh = WorldScore.M(layerType, "Refresh", typeof(void));
        frame = WorldScore.M(Api.Type(a, Ui + "CampaignUI"), "Frame", typeof(void));
    }
    private static MethodInfo attach, detach, refresh, frame;

    private static void Install(Assembly a)
    {
        if (DcmAttach.Refusal(a, "the GCO satellite view") is string refused)
        {
            Api.Log("GCO satellite view not installed: " + refused);
            return;
        }
        Bind(a);
        Type me = typeof(SpaceView);
        Api.Postfix(attach, me, nameof(AfterAttach), HarmonyId);
        Api.Hooks(detach, me, nameof(BeforeDetach), null, HarmonyId);
        Api.Hooks(refresh, me, nameof(BeforeRefresh), null, HarmonyId);
        Api.Postfix(frame, me, nameof(AfterFrame), HarmonyId);
        on = true;
        Api.Log("GCO satellite view installed: orbits round the globe in place of the flat tracks, with the map's switch \"Satellite passes\"");
    }

    private static void Stop(Exception ex)
    {
        if (stopped) return;
        stopped = true;
        Api.LogFailure("GCO satellite view stopped; the map shows Dynamic Campaign Mod's flat tracks", ex);
        try { Release(true); } catch { }
    }

    // ---- In the place of DCM's layer ---------------------------------------------------

    private static object layer, sim;
    private static bool mine, hidden;      // this draws and DCM's layer does not; DCM's switch is off or a battle is on
    private static Canvas canvas, areas, lines, words;
    private static Border bar;

    internal static void AfterAttach(object __instance)
    {
        if (!on || stopped) return;
        try { Release(false); layer = __instance; sim = layerSim.GetValue(__instance); }
        catch (Exception ex) { Stop(ex); }
    }

    internal static void BeforeDetach(object __instance)
    {
        if (ReferenceEquals(layer, __instance)) try { Release(false); } catch (Exception ex) { Stop(ex); }
    }

    // back: DCM's layer goes on, and draws its tracks anew.
    private static void Release(bool back)
    {
        object old = layer; bool was = mine;
        mine = false; layer = sim = null; sight = null; picture = null; beams.Clear();
        notes?.Withdraw(MapCursorRules.Space); notes = null;
        if (canvas != null && VisualTreeHelper.GetParent(canvas) is Panel p) p.Children.Remove(canvas);
        if (bar != null && VisualTreeHelper.GetParent(bar) is Panel q) q.Children.Remove(bar);
        canvas = null; bar = null;
        if (back && was && old != null) layerRevision.SetValue(old, -1);
    }

    // The map DCM's own layer hangs on.
    private static MapControl.MapBase Map => layer == null ? null : (layerPanel.GetValue(layer) as MapControl.MapPanel)?.ParentMap;
    private static bool Globe(MapControl.MapBase map) => map?.MapProjection is MapControl.OrthographicProjection;

    // False: DCM's layer does not draw.
    internal static bool BeforeRefresh(object __instance)
    {
        if (!on || stopped || !ReferenceEquals(layer, __instance)) return true;
        try
        {
            if (!(layerRoot.GetValue(layer) is Grid root)) return true;
            if (!WorldSpace.Shows(sim) || !Globe(Map))
            {
                if (mine) { mine = false; layerRevision.SetValue(layer, -1); ToolUi.Show(canvas, false); Gone(); }
                return true;
            }
            if (!mine)
            {
                var flat = (Canvas)layerLines.GetValue(layer);
                letGo.Invoke(null, new object[] { flat });
                flat.Children.Clear();
                ((MapControl.MapPanel)layerPanel.GetValue(layer)).Children.Clear();
                if (canvas == null) Make(root);
                ToolUi.Show(canvas, true);
                mine = true; dirty = true;
            }
            Begin();
            hidden = (bool)layerHidden.GetValue(layer, null);
            ToolUi.Show(root, !hidden);
            if (hidden) Gone();
            return false;
        }
        catch (Exception ex) { Stop(ex); return true; }
    }

    // DCM's switch is off until the player finds it among the map's layers. The
    // satellites are there from the start (owner, 1 January 2027: "passes should be
    // shown on the map"); turned on once, and what the player does then is kept.
    private static void Begin()
    {
        Read();
        if (choice.Begun) return;
        choice.Begun = true;
        object current = options.Invoke(null, null);
        if (!(bool)wanted.GetValue(current)) { wanted.SetValue(current, true); keepOptions.Invoke(current, null); }
        Keep();
    }

    private static void Read()
    {
        if (read) return;
        read = true;
        try { if (File.Exists(ChoiceFile)) choice.Take(SpaceViewChoice.Parse(File.ReadAllText(ChoiceFile))); }
        catch (Exception ex) { Api.LogFailure("GCO satellite view: the saved choices could not be read", ex); }
    }

    // The bar and the words under the cursor go with the picture.
    private static void Gone()
    {
        if (bar != null) ToolUi.Show(bar, false);
        if (picture == null) return;
        picture = null; dirty = true;
        notes?.Refresh();
    }

    private static void Make(Grid root)
    {
        canvas = new Canvas { IsHitTestVisible = false, Name = "SEST_Satellites" };
        areas = new Canvas { IsHitTestVisible = false }; lines = new Canvas { IsHitTestVisible = false }; words = new Canvas { IsHitTestVisible = false };
        canvas.Children.Add(areas); canvas.Children.Add(lines); canvas.Children.Add(words);
        root.Children.Add(canvas);
        areaPaths.Clear(); linePaths.Clear(); labels.Clear();
    }

    // ---- Every frame ---------------------------------------------------------------------

    private static readonly SpaceViewChoice choice = new SpaceViewChoice();
    private static MapCursorNotes notes;
    private static SpaceSight sight;
    private static SpacePicture picture;
    private static bool dirty;
    private static double nextSight, nextDraw, cost;
    private static DateTime shownAt;
    private static double[] view = new double[0];
    private static readonly Dictionary<string, double> beams = new Dictionary<string, double>(); // by group, until when they are drawn
    private const double BeamSeconds = 3;
    private static double Clock => (double)System.Diagnostics.Stopwatch.GetTimestamp() / System.Diagnostics.Stopwatch.Frequency;

    internal static void AfterFrame()
    {
        if (!mine || stopped) return;
        try
        {
            if (hidden) return;
            var map = Map;
            if (!Globe(map)) return;
            double now = Clock;
            if (bar == null) Build();
            if (bar != null) ToolUi.Show(bar, true);
            if (notes == null || !ReferenceEquals(notes.Map, map)) { notes?.Withdraw(MapCursorRules.Space); notes = MapCursorNotes.Offer(map, MapCursorRules.Space, Under); }
            DateTime at = WorldSpace.SimNow(sim).AddHours(choice.Hours);
            if (now >= nextSight) Look(now, at);
            Draw(map, now, at);
        }
        catch (Exception ex) { Stop(ex); }
    }

    private static void Look(double now, DateTime at)
    {
        nextSight = now + 1;
        object session = mirror.GetValue(null, null), chosen = Singleton<CampaignViewModel>.Instance.SelectedGroup;
        if (chosen != null) chosen = session == null ? null : moverOf.Invoke(session, new[] { chosen });
        var sent = new List<SpaceCraft>();
        sight = WorldSpace.Sight(sim, chosen, at, sent);
        foreach (var c in sent) beams[c.Orbit.Id] = now + BeamSeconds;
        dirty = true;
        Say(at);
    }

    private static void Draw(MapControl.MapBase map, double now, DateTime at)
    {
        var m = map.ViewTransform.MapToViewMatrix;
        var middle = map.MapProjection.Center;
        var origin = map.TranslatePoint(new Point(0, 0), (UIElement)VisualTreeHelper.GetParent(canvas));
        var seen = new[] { middle.Latitude, middle.Longitude, m.M11, m.M12, m.M21, m.M22, m.OffsetX, m.OffsetY, map.ActualWidth, map.ActualHeight, origin.X, origin.Y };
        bool moved = !seen.SequenceEqual(view), later = at != shownAt;
        if (!dirty && !moved && !later) return;
        // The map must not run ahead of the satellites while it is moved; the clock may.
        if (now < nextDraw && !(moved && cost < 0.006)) return;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        view = seen; shownAt = at; dirty = false;
        canvas.Margin = new Thickness(origin.X, origin.Y, 0f, 0f);
        if (sight == null) { picture = null; Lay(new SpacePicture()); return; }
        var camera = new SpaceCamera(middle.Latitude, middle.Longitude, m.M11 * EarthMetres, m.M12 * EarthMetres, m.M21 * EarthMetres, m.M22 * EarthMetres, m.OffsetX, m.OffsetY, map.ActualWidth, map.ActualHeight);
        List<double[]> ground = null;
        foreach (var c in sight.Crafts)
        {
            bool sends = choice.Hours <= 0 && beams.TryGetValue(c.Orbit.Id, out double until) && until > now;
            c.Beam = sends ? SpaceViewRules.Way(c, sight.Crafts, ground ?? (ground = WorldSpace.Receivers(sim)), at) : null;
        }
        picture = SpaceViewRules.Draw(camera, at, sight.Crafts, sight.Far, choice, sight.Scene(sight.Coming, o => sight.Crafts.Any(c => c.Ours && ReferenceEquals(c.Orbit, o))));
        Lay(picture);
        notes?.Refresh();
        cost = clock.Elapsed.TotalSeconds;
        nextDraw = now + Math.Max(0.066, IceMapStyle.ProjectGap(0, cost * 1000));
    }

    // ---- Ink -------------------------------------------------------------------------------

    private static readonly List<Noesis.Path> areaPaths = new List<Noesis.Path>(), linePaths = new List<Noesis.Path>();
    private static readonly List<Border> labels = new List<Border>();
    private static readonly Dictionary<int, SolidColorBrush> inks = new Dictionary<int, SolidColorBrush>();
    private static int inkVersion = int.MinValue;
    private static readonly Color[] usual = { Color.FromArgb(255, 110, 200, 255), Color.FromArgb(255, 255, 106, 88), Color.FromArgb(255, 255, 192, 74) };

    // In the colours the player chose for his side and the enemy's.
    private static SolidColorBrush Ink(SpaceInk ink, int alpha)
    {
        int key = (int)ink * 256 + alpha;
        if (inks.TryGetValue(key, out var known)) return known;
        var c = colourOf == null ? usual[(int)ink] : (Color)colourOf.Invoke(null, new[] { meanings[(int)ink], (object)usual[(int)ink] });
        return inks[key] = new SolidColorBrush(Color.FromArgb((byte)alpha, c.R, c.G, c.B));
    }

    private static Noesis.Path Nth(List<Noesis.Path> paths, Canvas on, int i)
    {
        while (paths.Count <= i) { var p = new Noesis.Path { IsHitTestVisible = false }; paths.Add(p); on.Children.Add(p); }
        return paths[i];
    }

    private static Geometry Shape(List<double[]> parts, bool closed)
    {
        var g = new StreamGeometry { FillRule = FillRule.Nonzero };
        using (var c = g.Open())
            foreach (var part in parts)
            {
                c.BeginFigure(new Point((float)part[0], (float)part[1]), closed, closed);
                for (int i = 2; i + 1 < part.Length; i += 2) c.LineTo(new Point((float)part[i], (float)part[i + 1]), true, false);
            }
        return g;
    }

    private static void Lay(SpacePicture p)
    {
        int version = colourVersion == null ? 0 : (int)colourVersion.Invoke(null, null);
        if (version != inkVersion) { inkVersion = version; inks.Clear(); }
        int n = 0;
        foreach (var a in p.Areas) { var path = Nth(areaPaths, areas, n++); path.Fill = Ink(a.Ink, a.Alpha); path.Data = Shape(a.Rings, true); ToolUi.Show(path, true); }
        for (; n < areaPaths.Count; n++) ToolUi.Show(areaPaths[n], false);
        n = 0;
        foreach (var s in p.Strokes) { var path = Nth(linePaths, lines, n++); path.Stroke = Ink(s.Ink, s.Alpha); path.StrokeThickness = s.Width; path.Data = Shape(s.Lines, false); ToolUi.Show(path, true); }
        for (; n < linePaths.Count; n++) ToolUi.Show(linePaths[n], false);
        n = 0;
        foreach (var l in p.Labels)
        {
            if (labels.Count <= n)
            {
                var made = new Border { IsHitTestVisible = false, Background = new SolidColorBrush(Color.FromArgb(190, 16, 20, 24)), CornerRadius = new CornerRadius(2f), Padding = new Thickness(4f, 0f, 4f, 1f), Child = new TextBlock { FontSize = 11f } };
                labels.Add(made); words.Children.Add(made);
            }
            var box = labels[n++]; var text = (TextBlock)box.Child;
            ToolUi.Set(text, l.Text); text.Foreground = Ink(l.Ink, 240);
            Canvas.SetLeft(box, (float)l.X); Canvas.SetTop(box, (float)l.Y);
            ToolUi.Show(box, true);
        }
        for (; n < labels.Count; n++) ToolUi.Show(labels[n], false);
    }

    // ---- Words -------------------------------------------------------------------------------

    private static string Under(double x, double y)
    {
        if (!mine || hidden || picture == null || sight == null || !(SpaceViewRules.Nearest(picture, x, y) is SpaceMark m)) return null;
        return m.Craft != null ? SpaceViewRules.Words(m.Craft, shownAt, sight.Next(m.Craft, shownAt), sight.Force, sight.Delay, sight.Now.AddHours(SpaceViewRules.AheadHours)) : SpaceViewRules.Words(m.Far);
    }

    private static TextBlock head, body, time;
    private static StackPanel list;
    private static Slider ahead;

    private static void Say(DateTime at)
    {
        if (bar == null) return;
        ToolUi.Show(list, sight != null && choice.Looks && choice.Mode != SpaceViewMode.Off);
        ToolUi.Set(time, SpaceViewRules.Ahead(choice.Hours, at));
        if (sight == null) return;
        var words = SpaceViewRules.Panel(sight.Force, sight.Enemy, sight.Own, sight.Now, sight.Knows, sight.Route?.Moves == true);
        ToolUi.Set(head, words[0]); ToolUi.Set(body, string.Join("\n", words.Skip(1)));
    }

    // ---- The bar -------------------------------------------------------------------------------

    private static string ChoiceFile => System.IO.Path.Combine(MnoWindow.Folder, "satellite-view.txt");
    private static bool read;

    internal const string BarXaml = "<Border" + ToolUi.Ns + " Background='#E0101418' BorderBrush='{DynamicResource Brush.Border.Normal}' BorderThickness='1' CornerRadius='3' Padding='6,4' HorizontalAlignment='Left' VerticalAlignment='Bottom'><StackPanel>" +
        "<StackPanel Name='List' Margin='1,0,1,5' IsHitTestVisible='False'><TextBlock Name='Head' FontSize='12' FontWeight='Bold' Foreground='White'/><TextBlock Name='Body' FontSize='12' Foreground='#CDD4DC'/></StackPanel>" +
        "<StackPanel Name='Shows' Orientation='Horizontal'/><StackPanel Name='Kinds' Orientation='Horizontal'/>" +
        "<StackPanel Orientation='Horizontal'><Slider Name='Ahead' Width='150' Minimum='0' Maximum='12' SmallChange='0.25' LargeChange='1' TickFrequency='0.25' IsSnapToTickEnabled='True' IsMoveToPointEnabled='True' Focusable='False' VerticalAlignment='Center' Margin='2,2,8,0'/><TextBlock Name='Time' FontSize='12' Foreground='White' VerticalAlignment='Center'/></StackPanel>" +
        "</StackPanel></Border>";

    // Just above the map in the campaign screen's grid: every window and bar lies over it.
    private static void Build()
    {
        if (!(CampaignView.Instance?.Content is Grid screen) || screen.Children.Count == 0) return;
        Read();
        choice.Hours = 0;
        var made = ToolUi.Parse<Border>(BarXaml);
        head = ToolUi.Find<TextBlock>(made, "Head"); body = ToolUi.Find<TextBlock>(made, "Body"); list = ToolUi.Find<StackPanel>(made, "List"); time = ToolUi.Find<TextBlock>(made, "Time"); ahead = ToolUi.Find<Slider>(made, "Ahead");
        StackPanel shows = ToolUi.Find<StackPanel>(made, "Shows"), kinds = ToolUi.Find<StackPanel>(made, "Kinds");
        var modes = new List<ToggleButton>();
        void Mode(SpaceViewMode mode, string text, string tip)
        {
            modes.Add(ToolUi.Toggle(text, tip, choice.Mode == mode, _ =>
            {
                choice.Mode = mode;
                for (int i = 0; i < modes.Count; i++) modes[i].IsChecked = i == (int)mode;
                Chosen();
            }));
            shows.Children.Add(modes[modes.Count - 1]);
        }
        Mode(SpaceViewMode.Off, "Off", "No satellites on the map.");
        Mode(SpaceViewMode.Threats, "Threats only", "Only the enemy's satellites that look at your forces within " + SpaceViewRules.SoonMinutes.ToString("0") + " minutes.");
        Mode(SpaceViewMode.All, "All satellites", "Both sides' satellites. Those that do not come over your forces soon are faint.");
        shows.Children.Add(ToolUi.Toggle("Next looks", "The list of the next looks at the group you chose on the map, along its planned route.", choice.Looks, v => { choice.Looks = v; Chosen(); }));
        shows.Children.Add(ToolUi.Toggle("Passes", "The strips on the map that the next satellites will see, with the time they come over the group you chose, where its route takes it by then: a small ring shows the place.", choice.Passes, v => { choice.Passes = v; Chosen(); }));
        shows.Children.Add(ToolUi.Toggle("Ships", "Brackets round the ships our satellites found, and round the places where the enemy's satellites saw those you command. They stay where the look was and fade for six hours. The nearest have words.", choice.Ships, v => { choice.Ships = v; Chosen(); }));
        void Kind(string text, string tip, bool now, Action<bool> set) => kinds.Children.Add(ToolUi.Toggle(text, tip, now, v => { set(v); Chosen(); }));
        Kind("Cameras", "Camera satellites (diamonds), the lowest. They need daylight and a clear sky.", choice.Camera, v => choice.Camera = v);
        Kind("Radar", "Radar satellites (squares). They look to both sides, by day and night and through cloud.", choice.Radar, v => choice.Radar = v);
        Kind("Signals", "Signals satellites (dots). They find only who radiates.", choice.Signals, v => choice.Signals = v);
        Kind("Ours", "Our satellites.", choice.Ours, v => choice.Ours = v);
        Kind("Enemy", "The enemy's satellites.", choice.Theirs, v => choice.Theirs = v);
        ahead.ToolTip = "Where the satellites will be, up to twelve hours from now. The campaign's clock does not move.";
        ahead.ValueChanged += (s, e) =>
        {
            choice.Hours = Math.Max(0, Math.Min(SpaceViewChoice.HoursMost, Math.Round(ahead.Value * 4) / 4));
            dirty = true;
            nextSight = Math.Min(nextSight, Clock + 0.1);
        };
        float size = (float)(double)scale.GetValue(null, null);
        made.LayoutTransform = new ScaleTransform(size, size);
        made.Margin = new Thickness(64f * size, 0f, 0f, 60f * size);
        Grid.SetRowSpan(made, Math.Max(1, screen.RowDefinitions.Count)); Grid.SetColumnSpan(made, Math.Max(1, screen.ColumnDefinitions.Count));
        screen.Children.Insert(1, made);
        bar = made;
        nextSight = 0;
    }

    private static void Chosen()
    {
        dirty = true; nextSight = 0;
        Keep();
    }

    private static void Keep()
    {
        try { Directory.CreateDirectory(MnoWindow.Folder); File.WriteAllText(ChoiceFile, choice.Encode()); }
        catch (Exception ex) { if (!failedToKeep) { failedToKeep = true; Api.LogFailure("GCO satellite view: the choices stay until the game is closed", ex); } }
    }
}
