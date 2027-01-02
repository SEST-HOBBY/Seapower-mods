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
// - A panel at the lower left of the map: who sees me, what do I see, or all of
//   it, over a line of the coming twelve hours with every look on it. Click a
//   look to see it on the map, drag the line to see the satellites at that time.
//   The choices are kept for the next time.
// - Beside an enemy chosen on the map, the next looks at him, and a button that
//   turns a satellite to him: the order of F11, Orders.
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
    private static Border bar, card;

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
        if (card != null && VisualTreeHelper.GetParent(card) is Panel o) o.Children.Remove(card);
        canvas = null; bar = card = null; dragging = false;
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
        if (card != null) ToolUi.Show(card, false);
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
        object session = mirror.GetValue(null, null), there = Singleton<CampaignViewModel>.Instance.SelectedGroup, chosen = there == null || session == null ? null : moverOf.Invoke(session, new[] { there });
        var sent = new List<SpaceCraft>();
        sight = WorldSpace.Sight(sim, chosen, at, sent, (there as CampaignCity)?.Name);
        if (choice.PickOrbit != null && sight != null && choice.PickAt < sight.Now.AddMinutes(-3)) choice.Pick(null); // it is over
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
        if (sight == null) { picture = null; Lay(new SpacePicture()); Beside(default, false); return; }
        var camera = new SpaceCamera(middle.Latitude, middle.Longitude, m.M11 * EarthMetres, m.M12 * EarthMetres, m.M21 * EarthMetres, m.M22 * EarthMetres, m.OffsetX, m.OffsetY, map.ActualWidth, map.ActualHeight);
        List<double[]> ground = null;
        foreach (var c in sight.Crafts)
        {
            bool sends = choice.Hours <= 0 && beams.TryGetValue(c.Orbit.Id, out double until) && until > now;
            c.Beam = sends ? SpaceViewRules.Way(c, sight.Crafts, ground ?? (ground = WorldSpace.Receivers(sim)), at) : null;
        }
        picture = SpaceViewRules.Draw(camera, at, sight.Crafts, sight.Far, choice, sight.Scene);
        Lay(picture);
        bool up = camera.Project(SpaceVector.At(sight.Target?.Lat ?? 0, sight.Target?.Lon ?? 0), out double tx, out double ty) && tx > 0 && ty > 0 && tx < camera.Width && ty < camera.Height;
        Beside(new Point((float)tx, (float)ty), up);
        notes?.Refresh();
        cost = clock.Elapsed.TotalSeconds;
        nextDraw = now + Math.Max(0.066, IceMapStyle.ProjectGap(0, cost * 1000));
    }

    // ---- Ink -------------------------------------------------------------------------------

    private static readonly List<Noesis.Path> areaPaths = new List<Noesis.Path>(), linePaths = new List<Noesis.Path>();
    private static readonly List<Border> labels = new List<Border>();
    private static readonly Dictionary<int, SolidColorBrush> inks = new Dictionary<int, SolidColorBrush>();
    private static int inkVersion = int.MinValue;
    private static readonly Color[] usual = { Color.FromArgb(255, 110, 200, 255), Color.FromArgb(255, 255, 106, 88), Color.FromArgb(255, 255, 192, 74), Color.FromArgb(255, 223, 231, 238) };

    // In the colours the player chose for his side and the enemy's.
    private static SolidColorBrush Ink(SpaceInk ink, int alpha)
    {
        int key = (int)ink * 256 + alpha;
        if (inks.TryGetValue(key, out var known)) return known;
        var c = colourOf == null || ink == SpaceInk.Plain ? usual[(int)ink] : (Color)colourOf.Invoke(null, new[] { meanings[(int)ink], (object)usual[(int)ink] });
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
            if (labels.Count <= n) { var made = ToolUi.Parse<Border>(LabelXaml); labels.Add(made); words.Children.Add(made); }
            var box = labels[n++]; var lines = (StackPanel)box.Child; TextBlock first = (TextBlock)lines.Children[0], second = (TextBlock)lines.Children[1];
            lines.Orientation = l.Stack ? Orientation.Vertical : Orientation.Horizontal;
            lines.HorizontalAlignment = l.Stack ? HorizontalAlignment.Center : HorizontalAlignment.Left;
            first.HorizontalAlignment = second.HorizontalAlignment = l.Stack ? HorizontalAlignment.Center : HorizontalAlignment.Left;
            second.Margin = new Thickness(l.Stack || l.Rest.Length == 0 ? 0f : 6f, 0f, 0f, 0f);
            ToolUi.Set(first, l.Head); ToolUi.Set(second, l.Rest); ToolUi.Show(second, l.Rest.Length > 0);
            // A chip says by its edge whose satellites it is about, a mark by its ring.
            box.BorderThickness = new Thickness(l.Stack ? 0f : 3f, 0f, 0f, 0f); box.BorderBrush = Ink(l.Ink, 255);
            box.MinWidth = (float)l.Width; box.Height = (float)l.Height;
            Canvas.SetLeft(box, (float)l.X); Canvas.SetTop(box, (float)l.Y);
            ToolUi.Show(box, true);
        }
        for (; n < labels.Count; n++) ToolUi.Show(labels[n], false);
    }

    internal const string LabelXaml = "<Border" + ToolUi.Ns + " IsHitTestVisible='False' Background='#C0101418' CornerRadius='2' Padding='4,0,5,0'><StackPanel VerticalAlignment='Center'>" +
        "<TextBlock FontSize='11.5' FontWeight='Bold' Foreground='#F2F5F8' VerticalAlignment='Center'/><TextBlock FontSize='11' Foreground='#B7C2CC' VerticalAlignment='Center'/></StackPanel></Border>";

    // ---- Words -------------------------------------------------------------------------------

    private static string Under(double x, double y)
    {
        if (!mine || hidden || picture == null || sight == null || !(SpaceViewRules.Nearest(picture, x, y) is SpaceMark m)) return null;
        return m.Craft != null ? SpaceViewRules.Words(m.Craft, shownAt, sight.Next(m.Craft, shownAt), m.Craft.Ours && sight.Target != null ? sight.Target.Name : sight.Force, sight.Delay, sight.Now.AddHours(SpaceViewRules.AheadHours)) : SpaceViewRules.Words(m.Far);
    }

    // ---- The panel -----------------------------------------------------------------------------

    private static string ChoiceFile => System.IO.Path.Combine(MnoWindow.Folder, "satellite-view.txt");
    private static bool read, dragging;
    private const float Long = 560f, From = 84f, Row = 21f; // the line: its length, where it begins, and the height of a row

    internal const string BarXaml = "<Border" + ToolUi.Ns + " Background='#EB0D1217' BorderBrush='{DynamicResource Brush.Border.Normal}' BorderThickness='1' CornerRadius='4' Padding='8,6' HorizontalAlignment='Left' VerticalAlignment='Bottom'><StackPanel>" +
        "<StackPanel Orientation='Horizontal'><StackPanel Name='Views' Orientation='Horizontal'/><StackPanel Name='More' Orientation='Horizontal' Margin='10,0,0,0'/></StackPanel>" +
        "<StackPanel Name='Body'><Grid Margin='2,7,0,3' Width='656' HorizontalAlignment='Left'><TextBlock Name='Title' FontSize='12.5' FontWeight='Bold' Foreground='White' TextTrimming='CharacterEllipsis' HorizontalAlignment='Left' VerticalAlignment='Center' MaxWidth='420'/>" +
        "<StackPanel Orientation='Horizontal' HorizontalAlignment='Right' VerticalAlignment='Center'><TextBlock Name='Time' FontSize='12' Foreground='#B7C2CC' VerticalAlignment='Center'/><StackPanel Name='Back'/></StackPanel></Grid>" +
        "<Canvas Name='Line' Width='664' Height='80' HorizontalAlignment='Left'><Canvas Name='Under'/><Canvas Name='Marks' IsHitTestVisible='False'/><Border Name='Surface' Background='#01000000'/></Canvas>" +
        "<TextBlock Name='Note' FontSize='11.5' Foreground='#B7C2CC' Margin='2,2,0,0' Width='656' TextWrapping='Wrap' HorizontalAlignment='Left'/></StackPanel>" +
        "</StackPanel></Border>";
    internal const string GapXaml = "<Border" + ToolUi.Ns + " CornerRadius='3' IsHitTestVisible='False'><Border CornerRadius='3' Background='#D0141B21' Padding='6,0,6,1' HorizontalAlignment='Center' VerticalAlignment='Center'><TextBlock FontSize='11.5' FontWeight='Bold'/></Border></Border>";

    private static TextBlock title, time, note;
    private static StackPanel body;
    private static Canvas marks;
    private static Border surface, gap, head;
    private static Button back;
    private static SpaceLine line;
    private static readonly List<Border> ticks = new List<Border>();
    private static readonly List<TextBlock> hours = new List<TextBlock>();
    private static Brush silent, dark, pale, grey, amber, white, none, lit; // made with the first panel: not before the game has its interface
    private static Brush Solid(byte a, byte r, byte g, byte b) => new SolidColorBrush(Color.FromArgb(a, r, g, b));

    private static void Say(DateTime at)
    {
        if (bar == null) return;
        ToolUi.Show(body, sight != null && choice.Timeline && choice.Mode != SpaceViewMode.Off);
        if (sight == null) return;
        line = SpaceViewRules.Timeline(sight.Scene, at, choice, sight.Force, sight.Route?.Moves == true, sight.Knows, sight.Target, sight.Delay);
        ToolUi.Set(title, line.Title); ToolUi.Set(note, line.Note);
        int n = 0;
        foreach (var t in line.Ticks)
        {
            if (ticks.Count <= n) { var made = new Border { CornerRadius = new CornerRadius(2f), IsHitTestVisible = false, BorderThickness = new Thickness(1f), Width = 14f, Height = 19f, Child = new Border { Width = 6f, Height = 13f, CornerRadius = new CornerRadius(1.5f), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } }; ticks.Add(made); marks.Children.Add(made); }
            var box = ticks[n++];
            box.BorderBrush = t.Focus ? white : none; box.Background = t.Focus ? lit : none;
            ((Border)box.Child).Background = Ink(t.Ours ? SpaceInk.Ours : SpaceInk.Theirs, t.Look.Orbit.Service == SpaceService.Signals ? 150 : 255);
            Canvas.SetLeft(box, From + (float)t.Share * Long - 7f); Canvas.SetTop(box, t.Row * Row + 1f);
            ToolUi.Show(box, true);
        }
        for (; n < ticks.Count; n++) ToolUi.Show(ticks[n], false);
        for (int i = 0; i < hours.Count; i++) ToolUi.Set(hours[i], line.Hour(2 * i));
        ToolUi.Show(gap, line.Gap != null);
        if (line.Gap != null)
        {
            bool ours = choice.Mode == SpaceViewMode.Ours; var words = (TextBlock)((Border)gap.Child).Child;
            gap.Background = ours ? dark : silent; words.Foreground = ours ? grey : pale; ToolUi.Set(words, line.Gap);
            // Too short for its words: they stand on the strip all the same, over its middle.
            double wide = Math.Max(1, (line.GapTo - line.GapFrom) * Long), need = line.Gap.Length * 6.4 + 14, left = From + line.GapFrom * Long;
            gap.Width = (float)wide; Canvas.SetLeft(gap, (float)left);
            double over = Math.Max(0, need - wide) / 2, shift = Math.Max(From - (left - over), Math.Min(0, From + Long - (left + wide + over)));
            ((Border)gap.Child).Margin = new Thickness((float)(-over + shift), 0f, (float)(-over - shift), 0f);
        }
        Head(at);
    }

    // The time the map shows, as the mouse moves it.
    private static void Head(DateTime at)
    {
        bool later = choice.Hours > 0;
        ToolUi.Set(time, (later ? "The map shows " : "Now ") + SpaceViewRules.Clock(at, sight?.Now ?? at)); time.Foreground = later ? amber : grey;
        ToolUi.Show(back, later);
        Canvas.SetLeft(head, From + (float)(choice.Hours / SpaceViewChoice.HoursMost) * Long - 1f);
    }

    private static void Press(Point p)
    {
        int row = (int)Math.Floor(p.Y / Row);
        if (line?.Hit(p.X - 8f, row, Long) is SpaceTick t) { choice.Pick(t.Look); dirty = true; nextSight = 0; return; }
        if (!surface.CaptureMouse()) return;
        dragging = true;
        Drag(p);
    }

    private static void Drag(Point p)
    {
        double to = SpaceLine.Hours(p.X - 8f, Long);
        choice.Pick(null);
        if (to == choice.Hours) return;
        choice.Hours = to; dirty = true;
        nextSight = Math.Min(nextSight, Clock + 0.1);
        Head(WorldSpace.SimNow(sim).AddHours(to));
    }

    // Just above the map in the campaign screen's grid: every window and bar lies over it.
    private static void Build()
    {
        if (!(CampaignView.Instance?.Content is Grid screen) || screen.Children.Count == 0) return;
        Read();
        choice.Hours = 0; choice.Pick(null); dragging = false; line = null;
        if (silent == null)
        {
            silent = Solid(0x36, 0x63, 0xC9, 0x8A); dark = Solid(0x30, 0xA8, 0xB2, 0xBC); pale = Solid(0xFF, 0x9B, 0xE8, 0xB8); grey = Solid(0xFF, 0xC3, 0xCC, 0xD4);
            amber = Solid(0xFF, 0xFF, 0xC0, 0x4A); white = Solid(0xFF, 0xFF, 0xFF, 0xFF); none = Solid(0, 0, 0, 0); lit = Solid(0x30, 0xFF, 0xFF, 0xFF);
        }
        var made = ToolUi.Parse<Border>(BarXaml);
        title = ToolUi.Find<TextBlock>(made, "Title"); time = ToolUi.Find<TextBlock>(made, "Time"); note = ToolUi.Find<TextBlock>(made, "Note"); body = ToolUi.Find<StackPanel>(made, "Body");
        marks = ToolUi.Find<Canvas>(made, "Marks"); surface = ToolUi.Find<Border>(made, "Surface"); var under = ToolUi.Find<Canvas>(made, "Under");
        StackPanel views = ToolUi.Find<StackPanel>(made, "Views"), more = ToolUi.Find<StackPanel>(made, "More");
        void Safe(Action act) { if (stopped || !ReferenceEquals(bar, made)) return; try { act(); } catch (Exception ex) { Stop(ex); } }

        var modes = new List<KeyValuePair<SpaceViewMode, ToggleButton>>();
        void Mode(SpaceViewMode mode, string text, string tip)
        {
            var b = ToolUi.Toggle(text, tip, choice.Mode == mode, _ => Safe(() =>
            {
                choice.Mode = mode; choice.Pick(null);
                foreach (var m in modes) m.Value.IsChecked = m.Key == mode;
                ToolUi.Show(more, mode != SpaceViewMode.Off);
                Chosen();
            }));
            modes.Add(new KeyValuePair<SpaceViewMode, ToggleButton>(mode, b)); views.Children.Add(b);
        }
        Mode(SpaceViewMode.Threats, "Threats to me", "The enemy's satellites that come over your forces, and when they see the group you chose on the map.");
        Mode(SpaceViewMode.Ours, "My coverage", "Our satellites, what they found, and when they see the enemy you chose on the map.");
        Mode(SpaceViewMode.All, "All", "Both sides' satellites with their orbits.");
        Mode(SpaceViewMode.Off, "Off", "No satellites on the map.");
        void More(string text, string tip, bool now, Action<bool> set) => more.Children.Add(ToolUi.Toggle(text, tip, now, v => Safe(() => { set(v); Chosen(); })));
        More("Timeline", "The looks of the coming twelve hours. Click a mark to see that look on the map; drag along the line to see the satellites at that time.", choice.Timeline, v => { choice.Timeline = v; if (!v) { choice.Hours = 0; choice.Pick(null); } });
        More("Strip", "The strip of sea the next satellite will see, or the one you clicked on the timeline.", choice.Strip, v => choice.Strip = v);
        More("Ships", "Rings round the ships our satellites found, and round the places where the enemy's saw yours. They stay where the look was and empty in six hours.", choice.Ships, v => choice.Ships = v);
        ToolUi.Show(more, choice.Mode != SpaceViewMode.Off);

        ticks.Clear(); hours.Clear();
        gap = ToolUi.Parse<Border>(GapXaml); gap.Height = 3 * Row; under.Children.Add(gap); Canvas.SetTop(gap, 0f);
        string[] kinds = { "Radar", "Camera", "Signals" }, tips = { "Radar satellites look to both sides, by day and night and through cloud.", "Camera satellites fly lowest. They need daylight and a clear sky.", "Signals satellites find only who radiates." };
        for (int i = 0; i < 3; i++)
        {
            var kind = SpaceViewRules.Rows[i]; float y = i * Row;
            var rule = new Border { Width = Long, Height = 1f, Background = lit, IsHitTestVisible = false }; under.Children.Add(rule); Canvas.SetLeft(rule, From); Canvas.SetTop(rule, y + 10f);
            // The symbol it has on the map.
            var symbol = new SpacePicture(); SpaceViewRules.Symbol(symbol, kind, SpaceInk.Plain, 1, 10, y + 10.5, 1, 0, 0.55);
            foreach (var a in symbol.Areas) under.Children.Add(new Noesis.Path { IsHitTestVisible = false, Fill = Ink(SpaceInk.Plain, a.Alpha), Data = Shape(a.Rings, true) });
            foreach (var l in symbol.Strokes) under.Children.Add(new Noesis.Path { IsHitTestVisible = false, Stroke = Ink(SpaceInk.Plain, l.Alpha), StrokeThickness = 1f, Data = Shape(l.Lines, false) });
            var b = ToolUi.Toggle(kinds[i], tips[i] + " Click to take them off the map or put them back.", choice.Shows(kind), v => Safe(() => { choice.Show(kind, v); Chosen(); }));
            b.Width = 54f; b.Height = 19f; b.Padding = new Thickness(2f, 0f, 2f, 0f); b.Margin = new Thickness(0f); under.Children.Add(b); Canvas.SetLeft(b, 21f); Canvas.SetTop(b, y + 1f);
        }
        for (int i = 0; i <= 6; i++)
        {
            var t = new TextBlock { FontSize = 11f, Foreground = grey, Width = 40f, TextAlignment = TextAlignment.Center, IsHitTestVisible = false }; hours.Add(t); under.Children.Add(t);
            Canvas.SetLeft(t, From + i * Long / 6f - 20f); Canvas.SetTop(t, 3 * Row + 2f);
        }
        head = new Border { Width = 2f, Height = 3 * Row + 1f, Background = amber, IsHitTestVisible = false }; marks.Children.Add(head); Canvas.SetLeft(head, From - 1f);
        // Eight more at each end, for the hand.
        surface.Width = Long + 16f; surface.Height = 80f; Canvas.SetLeft(surface, From - 8f);
        surface.ToolTip = "Click a mark to see that look on the map. Drag along the line to see where the satellites will be; the campaign's clock does not move.";
        var mine = surface;
        surface.MouseLeftButtonDown += (s, e) => Safe(() => { Press(e.GetPosition(mine)); e.Handled = true; });
        surface.MouseMove += (s, e) => Safe(() => { if (dragging) Drag(e.GetPosition(mine)); });
        surface.MouseLeftButtonUp += (s, e) => Safe(() => { if (!dragging) return; dragging = false; mine.ReleaseMouseCapture(); e.Handled = true; });
        surface.LostMouseCapture += (s, e) => Safe(() => dragging = false);
        back = ToolUi.Button("Back to now", "The map shows the campaign's own time again.", () => Safe(() => { choice.Hours = 0; choice.Pick(null); Head(WorldSpace.SimNow(sim)); dirty = true; nextSight = 0; }));
        back.Margin = new Thickness(8f, 0f, 0f, 0f); ToolUi.Find<StackPanel>(made, "Back").Children.Add(back);

        float size = (float)(double)scale.GetValue(null, null);
        made.LayoutTransform = new ScaleTransform(size, size);
        made.Margin = new Thickness(64f * size, 0f, 0f, 60f * size);
        Over(screen, made);
        bar = made;
        card = Carded(screen, size);
        nextSight = 0;
    }

    private static void Over(Grid screen, Border made)
    {
        Grid.SetRowSpan(made, Math.Max(1, screen.RowDefinitions.Count)); Grid.SetColumnSpan(made, Math.Max(1, screen.ColumnDefinitions.Count));
        screen.Children.Insert(1, made);
    }

    // ---- The card beside an enemy --------------------------------------------------------------

    internal const string CardXaml = "<Border" + ToolUi.Ns + " Background='#EB0D1217' BorderBrush='{DynamicResource Brush.Border.Normal}' BorderThickness='1' CornerRadius='4' Padding='10,7' HorizontalAlignment='Left' VerticalAlignment='Top' Visibility='Collapsed'><StackPanel>" +
        "<TextBlock Name='Who' FontSize='12.5' FontWeight='Bold' Foreground='White' Margin='0,0,0,4' MaxWidth='290' TextTrimming='CharacterEllipsis' HorizontalAlignment='Left'/>" +
        "<StackPanel Orientation='Horizontal' Margin='0,0,0,6'><TextBlock Name='When' FontSize='12' FontWeight='Bold'/><TextBlock Name='By' FontSize='12' Foreground='#B7C2CC' Margin='16,0,0,0'/></StackPanel>" +
        "<StackPanel Name='Order'/></StackPanel></Border>";
    private static TextBlock who, when, by;
    private static Button order;
    private static float cardSize;

    private static Border Carded(Grid screen, float size)
    {
        var made = ToolUi.Parse<Border>(CardXaml);
        who = ToolUi.Find<TextBlock>(made, "Who"); when = ToolUi.Find<TextBlock>(made, "When"); by = ToolUi.Find<TextBlock>(made, "By");
        order = ToolUi.Button("", "As on F11, Orders: each look you ask for counts against those your rank has in a day.", () =>
        {
            if (stopped || !ReferenceEquals(card, made) || !(sight?.Target is SpaceTarget t) || t.Place == null || !t.May) return;
            try { WorldSpace.TurnTo(sim, t); dirty = true; nextSight = 0; } catch (Exception ex) { Stop(ex); }
        });
        order.Height = 24f; order.Margin = new Thickness(0f); ToolUi.Find<StackPanel>(made, "Order").Children.Add(order);
        made.LayoutTransform = new ScaleTransform(size, size); cardSize = size;
        Over(screen, made);
        return made;
    }

    // at: on the map. Left of the enemy where there is room, else right of him.
    private static void Beside(Point at, bool seen)
    {
        if (card == null) return;
        var target = sight?.Target;
        bool on = seen && target?.Place != null && choice.Mode == SpaceViewMode.Ours;
        ToolUi.Show(card, on);
        if (!on) return;
        var lines = SpaceViewRules.Card(sight.Scene, target, sight.Delay);
        ToolUi.Set(who, "Satellites over " + target.Name); ToolUi.Set(when, string.Join("\n", lines.Select(l => l[0]))); ToolUi.Set(by, string.Join("\n", lines.Select(l => l[1])));
        when.Foreground = Ink(SpaceInk.Ours, 255);
        ToolUi.Set(order, target.Order); if (order.IsEnabled != target.May) order.IsEnabled = target.May;
        var screen = (UIElement)VisualTreeHelper.GetParent(card); var p = Map.TranslatePoint(at, screen);
        float wide = card.ActualWidth > 0 ? card.ActualWidth * cardSize : 300f * cardSize, x = p.X - wide - 54f * cardSize;
        card.Margin = new Thickness(x > 70f * cardSize ? x : p.X + 54f * cardSize, Math.Max(60f * cardSize, p.Y + 8f), 0f, 0f);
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
