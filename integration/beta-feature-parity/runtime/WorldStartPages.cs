using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Noesis;

namespace Sest.RuntimeFixes;

// GCO's start window on Dynamic Campaign Mod 1.0.7 (owner, 25 Dec 2026: "The
// strength and flaw character traits don't show any detail" and "section 1
// won't allow you to move the map"). Both are how 1.0.7 was built, not a
// fault in it: its rebuilt window draws the theatre as a fixed picture that
// takes no mouse, and lists strengths and flaws by name only.
//
// Section 1: drag moves the picture, the wheel zooms round the mouse, a
// right-click puts DCM's own view back. While the mouse works, the drawn
// picture is only shifted and scaled; DCM's own painter then paints the new
// view in the background, and when it is ready DCM's own Lay places the base
// and sea names on it. StartTheatre.FrameOf is answered with the new view
// during that one call and never else, so the Recap step keeps DCM's view.
//
// Section 2: beside each list, what the chosen strength or flaw says about
// the officer, or the one under the mouse while the list is open. The words
// are DCM's own from the service record (CareerRecord.Known). A player's
// strength and flaw have no effect on battles in DCM ("role-play only"), so
// the texts about what AI commanders do with a trait are not shown here.
//
// Only the GCO campaigns; nothing chosen, saved or written.
internal static class WorldStartPages
{
    private const string HarmonyId = "io.github.sest-hobby.world-start-pages";
    private const string Retained = "Dynamic Campaign Mod's own start window retained";
    private const string HintName = "SestMapHint", NoteName = "SestTraitNote";
    private static bool stopped;
    private static Type pages, box, frameType;
    private static MethodInfo show, showStep, refresh, frameOf, bases, lay, mapRefresh, ask;
    private static FieldInfo modelCampaign, campaignId, known, mapCampaign, mapPainter, mapWidth, mapHeight, mapPainted, mapPicture,
        pixels, next, latMin, latMax, lonMin, lonMax, rowId, baseMark, baseLabel;
    private static PropertyInfo modelMap, modelSetup, painted, strengths, flaws, shown, open, menuInstance, currentWindow;
    private static MethodInfo touches;
    private static MapHand hand;

    internal static void Start(Assembly native)
    {
        try { DcmAttach.When(native, "the GCO start pages", Install, Stop, onMainThread: true); }
        catch (Exception ex) { Stop(ex); }
    }

    private static void Stop(Exception ex)
    {
        bool first = !stopped;
        stopped = true;
        hand = null;
        if (first) Api.LogFailure("GCO start pages unavailable; " + Retained, ex);
    }

    private static void Install(Assembly a)
    {
        if (DcmAttach.Refusal(a, "the GCO start pages") is string refused) throw new InvalidOperationException(refused);
        if (!Bind(a))
        {
            stopped = true;
            Api.Log("GCO start pages: not needed on Dynamic Campaign Mod " + DcmAttach.Version(a) + " (its start screen has no steps)");
            return;
        }
        Api.Postfix(show, typeof(WorldStartPages), nameof(AfterShow), HarmonyId);
        Api.Postfix(showStep, typeof(WorldStartPages), nameof(AfterStep), HarmonyId);
        Api.Postfix(refresh, typeof(WorldStartPages), nameof(AfterRefresh), HarmonyId);
        Hook();
        Api.Log("GCO start pages installed: the map in section 1 moves and zooms, strengths and flaws carry a line on the officer; other campaigns' start windows unchanged");
    }

    // The two methods the map asks while a moved view is laid out.
    internal static void Hook()
    {
        Api.Postfix(frameOf, typeof(WorldStartPages), nameof(AfterFrameOf), HarmonyId);
        Api.Postfix(bases, typeof(WorldStartPages), nameof(AfterBases), HarmonyId);
    }

    // Every member is checked before anything is patched. False: the one-page start screen of 1.0.4 to 1.0.6.
    internal static bool Bind(Assembly a)
    {
        const BindingFlags all = Api.All;
        const string Ui = "DynamicCampaignMod.UI.Start.";
        pages = a.GetType(Ui + "StartPage", false);
        if (pages == null) return false;
        Type screen = a.GetType(Ui + "StartScreen", true), model = a.GetType(Ui + "StartScreenViewModel", true), map = a.GetType(Ui + "StartTheatreMap", true),
            theatre = a.GetType(Ui + "StartTheatre", true), painter = a.GetType(Ui + "StartPainter", true), asker = a.GetType(Ui + "IStartPainter", true),
            setup = a.GetType(Ui + "CareerSetupViewModel", true), drop = a.GetType(Ui + "StartDrop", true), row = a.GetType(Ui + "StartDropRow", true),
            campaign = a.GetType("DynamicCampaignMod.Core.Data.CampaignDefinition", true), record = a.GetType("DynamicCampaignMod.Core.Sim.CareerRecord", true);
        box = theatre.GetNestedType("Box", all);
        var named = theatre.GetNestedType("NamedBase", all);
        frameType = a.GetType("DynamicCampaignMod.Core.Sim.StartMap", true).GetNestedType("Frame", all);
        if (box == null || named == null || frameType == null) throw new MissingMemberException("captured StartTheatre.Box, StartTheatre.NamedBase and StartMap.Frame");

        show = Need(screen.GetMethod("Show", all, null, new[] { campaign }, null), typeof(void), "StartScreen.Show");
        showStep = Need(screen.GetMethod("ShowStep", all, null, new[] { typeof(FrameworkElement), pages, model, typeof(FrameworkElement), typeof(string) }, null), typeof(void), "StartScreen.ShowStep");
        refresh = Need(model.GetMethod("Refresh", all, null, Type.EmptyTypes, null), typeof(void), "StartScreenViewModel.Refresh");
        frameOf = Need(theatre.GetMethod("FrameOf", all, null, new[] { campaign, typeof(int), typeof(int) }, null), frameType, "StartTheatre.FrameOf");
        bases = Need(theatre.GetMethod("Bases", all, null, new[] { campaign, frameType, typeof(int), typeof(int), box }, null), typeof(List<>).MakeGenericType(named), "StartTheatre.Bases");
        lay = Need(map.GetMethod("Lay", all, null, new[] { typeof(int), typeof(int), typeof(int), box }, null), typeof(void), "StartTheatreMap.Lay");
        mapRefresh = Need(map.GetMethod("Refresh", all, null, Type.EmptyTypes, null), typeof(void), "StartTheatreMap.Refresh");
        ask = Need(asker.GetMethod("Ask", all, null, new[] { frameType, typeof(int), typeof(int) }, null), typeof(void), "IStartPainter.Ask");
        touches = Need(box.GetMethod("Touches", all, null, new[] { box, typeof(double) }, null), typeof(bool), "StartTheatre.Box.Touches");

        modelCampaign = Need(model.GetField("_campaign", all), campaign, "StartScreenViewModel._campaign");
        campaignId = Need(campaign.GetField("id", all), typeof(string), "CampaignDefinition.id");
        known = Need(record.GetField("Known", all), typeof(IReadOnlyDictionary<string, string>), "CareerRecord.Known");
        mapCampaign = Need(map.GetField("_campaign", all), campaign, "StartTheatreMap._campaign");
        mapPainter = Need(map.GetField("_painter", all), asker, "StartTheatreMap._painter");
        mapWidth = Need(map.GetField("_width", all), typeof(int), "StartTheatreMap._width");
        mapHeight = Need(map.GetField("_height", all), typeof(int), "StartTheatreMap._height");
        mapPainted = Need(map.GetField("_painted", all), typeof(int), "StartTheatreMap._painted");
        mapPicture = Need(map.GetField("_picture", all), typeof(ImageSource), "StartTheatreMap._picture");
        pixels = Need(painter.GetField("_pixels", all), typeof(Task<int[]>), "StartPainter._pixels");
        next = painter.GetField("_next", all) ?? throw new MissingMemberException("captured StartPainter._next");
        latMin = Need(frameType.GetField("LatMin", all), typeof(double), "Frame.LatMin");
        latMax = Need(frameType.GetField("LatMax", all), typeof(double), "Frame.LatMax");
        lonMin = Need(frameType.GetField("LonMin", all), typeof(double), "Frame.LonMin");
        lonMax = Need(frameType.GetField("LonMax", all), typeof(double), "Frame.LonMax");
        rowId = Need(row.GetField("Id", all), typeof(string), "StartDropRow.Id");
        baseMark = Need(named.GetField("Mark", all), box, "NamedBase.Mark");
        baseLabel = Need(named.GetField("Label", all), box, "NamedBase.Label");

        modelMap = Need(model.GetProperty("CampaignMap", all), map, "StartScreenViewModel.CampaignMap");
        modelSetup = Need(model.GetProperty("Setup", all), setup, "StartScreenViewModel.Setup");
        painted = Need(asker.GetProperty("Picture", all), typeof(ImageSource), "IStartPainter.Picture");
        strengths = Need(setup.GetProperty("Strengths", all), drop, "CareerSetupViewModel.Strengths");
        flaws = Need(setup.GetProperty("Flaws", all), drop, "CareerSetupViewModel.Flaws");
        shown = Need(drop.GetProperty("Shown", all), row, "StartDrop.Shown");
        open = Need(drop.GetProperty("Open", all), typeof(bool), "StartDrop.Open");
        if (!typeof(INotifyPropertyChanged).IsAssignableFrom(drop)) throw new MissingMemberException("captured StartDrop : INotifyPropertyChanged");

        var menu = Api.FindType("SeapowerUI.ViewModels.MenuSystemViewModel");
        menuInstance = Api.FindType("SeaPower.Singleton`1").MakeGenericType(menu).GetProperty("Instance", all);
        currentWindow = menu.GetProperty("CurrentWindow", all);
        if (menuInstance == null || currentWindow == null) throw new MissingMemberException("captured MenuSystemViewModel.Instance and CurrentWindow");
        return true;
    }

    private static MethodInfo Need(MethodInfo m, Type returns, string name) => m?.ReturnType == returns ? m : throw new MissingMemberException("captured " + name);
    private static FieldInfo Need(FieldInfo f, Type type, string name) => f?.FieldType == type ? f : throw new MissingMemberException("captured " + name);
    private static PropertyInfo Need(PropertyInfo p, Type type, string name) => p?.PropertyType == type ? p : throw new MissingMemberException("captured " + name);

    private static bool IsWorld(object definition) => definition != null && GcoCampaigns.Is(campaignId.GetValue(definition) as string);

    // ------------------------------------------------ section 1: the map

    // A view of the theatre as DCM frames it: degrees at the picture's edges.
    internal struct View
    {
        internal double LatMin, LatMax, LonMin, LonMax;
        internal double Lat => (LatMin + LatMax) / 2;
        internal double Lon => (LonMin + LonMax) / 2;
        internal double Tall => LatMax - LatMin;
        internal double Wide => LonMax - LonMin;
    }

    internal const double LeastTall = 6, MostTall = 80, MostWide = 350, Pole = 85;

    // The view behind the drawn picture once it is scaled by 'scale' and
    // shifted by (x, y): the drawn view covers width x painted, and height of
    // it, round the middle, shows. DCM's own shape is kept: a degree of
    // longitude is as wide as it is at the middle of the picture.
    internal static View Moved(View from, double scale, double x, double y, int width, int height, int painted)
    {
        double midX = (width / 2.0 - x) / scale, midY = (height / 2.0 - y) / scale;
        double lon = from.LonMin + midX / width * from.Wide;
        double lat = from.Lat - (midY - height / 2.0) / painted * from.Tall;
        double shape = (double)width / painted;
        double tall = Math.Max(LeastTall, Math.Min(MostTall, from.Tall / scale));
        double Squeeze(double at) => Math.Max(0.2, Math.Cos(at * Math.PI / 180));
        double Clamp(double at) => Math.Max(tall / 2 - Pole, Math.Min(Pole - tall / 2, at));
        lat = Clamp(lat);
        double wide = tall * shape / Squeeze(lat);
        if (wide > MostWide) { tall *= MostWide / wide; lat = Clamp(lat); wide = Math.Min(MostWide, tall * shape / Squeeze(lat)); }
        lon -= Math.Floor((lon + 180) / 360) * 360;
        return new View { LatMin = lat - tall / 2, LatMax = lat + tall / 2, LonMin = lon - wide / 2, LonMax = lon + wide / 2 };
    }

    internal static View Read(object frame) => new View { LatMin = (double)latMin.GetValue(frame), LatMax = (double)latMax.GetValue(frame), LonMin = (double)lonMin.GetValue(frame), LonMax = (double)lonMax.GetValue(frame) };
    private static void Write(object frame, View v) { latMin.SetValue(frame, v.LatMin); latMax.SetValue(frame, v.LatMax); lonMin.SetValue(frame, v.LonMin); lonMax.SetValue(frame, v.LonMax); }
    private static object Frame(View v) { object f = Activator.CreateInstance(frameType, true); Write(f, v); return f; }

    // The mouse on one start window's map, without the window: what is drawn, what is asked for and when to change over.
    internal sealed class MapHand
    {
        internal readonly object Map;
        private readonly object painter;
        private readonly Action<double, double, double> place;
        private int width, height, tall;
        private View drawn;
        private View? wanted;
        private double scale = 1, x, y;
        internal bool Dragging;
        internal View Drawn => drawn;
        internal bool Waiting => wanted.HasValue;

        // place(scale, x, y) puts the drawn picture there.
        internal MapHand(object map, Action<double, double, double> place)
        {
            Map = map;
            this.place = place;
            painter = mapPainter.GetValue(map);
        }

        private View Own() => Read(frameOf.Invoke(null, new[] { mapCampaign.GetValue(Map), width, tall }));

        // DCM lays the map out again, in its own view, when the window's size changes: start from there.
        private void Look()
        {
            int w = (int)mapWidth.GetValue(Map), h = (int)mapHeight.GetValue(Map), p = (int)mapPainted.GetValue(Map);
            if (w == width && h == height && p == tall) return;
            (width, height, tall) = (w, h, p);
            wanted = null;
            Dragging = false;
            if (w > 0 && p > 0) drawn = Own();
            Put(1, 0, 0);
        }

        private void Put(double s, double left, double top) { (scale, x, y) = (s, left, top); place(s, left, top); }

        // Nothing can be moved before the first picture is there.
        internal bool Ready { get { Look(); return width > 0 && tall > 0 && painter != null && mapPicture.GetValue(Map) != null; } }

        internal void Shift(double dx, double dy) => Put(scale, x + dx, y + dy);

        internal void Zoom(double by, double atX, double atY)
        {
            double tallNow = drawn.Tall / scale, tallNext = Math.Max(LeastTall, Math.Min(MostTall, tallNow / by));
            by = tallNow / tallNext;
            Put(scale * by, atX - (atX - x) * by, atY - (atY - y) * by);
            Ask();
        }

        internal void Ask() => Ask(Moved(drawn, scale, x, y, width, height, tall));
        internal void Home() { if (Ready) Ask(Own()); }

        private void Ask(View view)
        {
            // The painter does nothing when asked for what it painted last.
            if (!wanted.HasValue && view.Equals(drawn)) { Put(1, 0, 0); return; }
            wanted = view;
            ask.Invoke(painter, new object[] { Frame(view), width, tall });
        }

        // Four times a second, with DCM's own refresh of the window.
        internal void Tick()
        {
            Look();
            if (!wanted.HasValue || Dragging) return;
            if (pixels.DeclaringType.IsInstanceOfType(painter))
            {
                // Its getter begins the next painting when a later view was asked for meanwhile.
                // No task left: another reader of the picture (DCM's own refresh) took the finished painting first.
                if (pixels.GetValue(painter) is Task task && !task.IsCompleted) return;
                if (next.GetValue(painter) != null) { painted.GetValue(painter, null); return; }
            }
            drawn = wanted.Value;
            wanted = null;
            laying = drawn;
            try
            {
                mapWidth.SetValue(Map, 0); // else Lay sees the same size and returns
                lay.Invoke(Map, new[] { width, height, tall, Button() });
            }
            finally { laying = null; }
            mapRefresh.Invoke(Map, null);
            Put(1, 0, 0);
        }

        // The place StartScreenViewModel.Sized keeps clear for the Briefing button.
        private object Button() => Activator.CreateInstance(box, width - 161.0, 14.0, 128.0, 26.0);
    }

    private static View? laying;
    private static bool turning;

    internal static void AfterFrameOf(object __result)
    {
        if (laying is View v && __result != null) Write(__result, v);
    }

    // DCM's own view never leaves the campaign's bases, so it draws a base at
    // its written longitude only, and a campaign may write San Diego as 242.9
    // or as -117.1. A moved view can stand on either turn of the globe: the
    // bases of the turns before and after are added, clear of those there.
    internal static void AfterBases(object __0, object __1, int __2, int __3, object __4, IList __result)
    {
        if (laying == null || turning || __result == null) return;
        turning = true;
        try
        {
            View v = Read(__1);
            foreach (int turn in new[] { -360, 360 })
            {
                var there = (IList)bases.Invoke(null, new[] { __0, Frame(new View { LatMin = v.LatMin, LatMax = v.LatMax, LonMin = v.LonMin + turn, LonMax = v.LonMax + turn }), __2, __3, __4 });
                foreach (object b in there)
                    if (!__result.Cast<object>().Any(o => Meet(o, b))) __result.Add(b);
            }
        }
        finally { turning = false; }
    }

    private static bool Meet(object a, object b) =>
        new[] { baseMark, baseLabel }.Any(p => new[] { baseMark, baseLabel }.Any(q => (bool)touches.Invoke(p.GetValue(a), new[] { q.GetValue(b), 4.0 })));

    internal static void AfterRefresh(object __instance)
    {
        if (stopped || hand == null) return;
        try { if (ReferenceEquals(modelMap.GetValue(__instance, null), hand.Map)) hand.Tick(); }
        catch (Exception ex) { Stop(ex); }
    }

    internal static void AfterShow(object __0)
    {
        hand = null;
        if (stopped || !IsWorld(__0)) return;
        try
        {
            var window = currentWindow.GetValue(menuInstance.GetValue(null, null), null) as ContentControl;
            var theatre = (window?.Content as FrameworkElement)?.FindName("Theatre") as ContentControl;
            object model = window?.DataContext;
            if (theatre == null || !(theatre.Parent is Panel room) || model == null || !modelMap.DeclaringType.IsInstanceOfType(model))
                throw new MissingMemberException("captured start window's Theatre");
            Attach(theatre, room, modelMap.GetValue(model, null));
        }
        catch (Exception ex) { Stop(ex); }
    }

    private static void Attach(ContentControl theatre, Panel room, object map)
    {
        var scale = new ScaleTransform(1f, 1f);
        var shift = new TranslateTransform(0f, 0f);
        var both = new TransformGroup();
        both.Children.Add(scale);
        both.Children.Add(shift);
        Canvas canvas = null;
        var mine = new MapHand(map, (s, x, y) =>
        {
            // The picture's canvas, inside the border that clips it (template TheatrePicture).
            if (canvas == null && (canvas = First<Canvas>(theatre)) != null) canvas.RenderTransform = both;
            scale.ScaleX = scale.ScaleY = (float)s;
            shift.X = (float)x;
            shift.Y = (float)y;
        });
        hand = mine;
        Point last = default;
        void Safe(Action act) { if (stopped || !ReferenceEquals(hand, mine)) return; try { act(); } catch (Exception ex) { Stop(ex); } }
        void Let() { if (!mine.Dragging) return; mine.Dragging = false; mine.Ask(); }
        theatre.IsHitTestVisible = true;
        theatre.MouseLeftButtonDown += (s, e) => Safe(() =>
        {
            if (!mine.Ready || !theatre.CaptureMouse()) return;
            last = e.GetPosition(theatre);
            mine.Dragging = true;
            e.Handled = true;
        });
        theatre.MouseMove += (s, e) => Safe(() =>
        {
            if (!mine.Dragging) return;
            Point now = e.GetPosition(theatre);
            mine.Shift(now.X - last.X, now.Y - last.Y);
            last = now;
        });
        theatre.MouseLeftButtonUp += (s, e) => Safe(() => { Let(); theatre.ReleaseMouseCapture(); });
        theatre.LostMouseCapture += (s, e) => Safe(Let);
        theatre.MouseWheel += (s, e) => Safe(() =>
        {
            if (mine.Dragging || !mine.Ready) return;
            Point at = e.GetPosition(theatre);
            mine.Zoom(Math.Pow(1.25, Math.Max(-2, Math.Min(2, e.Delta / 120.0))), at.X, at.Y);
            e.Handled = true;
        });
        theatre.MouseRightButtonUp += (s, e) => Safe(() => { if (!mine.Dragging) mine.Home(); e.Handled = true; });

        var hint = new TextBlock { Name = HintName, Text = "Drag to move · wheel to zoom · right-click to reset", FontSize = 12f, IsHitTestVisible = false,
            Foreground = new SolidColorBrush(Color.FromArgb(255, 200, 208, 212)), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(14f, 0f, 0f, 10f) };
        hint.SetBinding(UIElement.VisibilityProperty, new Binding("MapVisibility"));
        room.Children.Add(hint);
    }

    private static T First<T>(DependencyObject from) where T : class
    {
        if (!(from is Visual top)) return null;
        for (int i = 0, n = VisualTreeHelper.GetChildrenCount(top); i < n; i++)
        {
            var child = VisualTreeHelper.GetChild(top, i);
            if ((child as T ?? First<T>(child)) is T found) return found;
        }
        return null;
    }

    // ------------------------------------------------ section 2: strength and flaw

    // "Pushing the ships hard and closing with the enemy"; empty for no flaw and for a trait DCM has no words for.
    internal static string Note(string id)
    {
        if (string.IsNullOrEmpty(id) || !((IReadOnlyDictionary<string, string>)known.GetValue(null)).TryGetValue(id, out string words) || string.IsNullOrEmpty(words)) return "";
        return char.ToUpperInvariant(words[0]) + words.Substring(1) + ".";
    }

    internal static string NoteOf(object row) => row != null && rowId.DeclaringType.IsInstanceOfType(row) ? Note(rowId.GetValue(row) as string) : "";

    internal static void AfterStep(object __0, object __1, object __2)
    {
        if (stopped || __1?.ToString() != "Officer") return;
        try
        {
            if (!IsWorld(modelCampaign.GetValue(__2))) return;
            var page = ((__0 as FrameworkElement)?.FindName("OfficerRoom") as Panel)?.Children.OfType<FrameworkElement>().FirstOrDefault();
            AddNote(page, "StrengthButton");
            AddNote(page, "FlawButton");
        }
        catch (Exception ex) { Stop(ex); }
    }

    // The button and its list share a cell whose data is the StartDrop; the column right of it is empty.
    private static void AddNote(FrameworkElement page, string button)
    {
        if (!((page?.FindName(button) as FrameworkElement)?.Parent is Grid cell) || !(cell.Parent is Grid table)) throw new MissingMemberException("captured officer page " + button);
        string name = NoteName + button;
        if (table.Children.OfType<FrameworkElement>().Any(e => e.Name == name)) return;
        var note = new TextBlock { Name = name, FontSize = 12f, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(12f, -6f, 0f, -6f), Foreground = new SolidColorBrush(Color.FromArgb(255, 200, 208, 212)),
            ToolTip = "What the fleet says about your officer, in your service record. It has no effect on battles." };
        Grid.SetColumn(note, 2);
        Grid.SetRow(note, Grid.GetRow(cell));
        table.Children.Add(note);

        object drop = null;
        void Safe(Action act) { if (stopped) return; try { act(); } catch (Exception ex) { Stop(ex); } }
        void Chosen() => note.Text = drop == null ? "" : NoteOf(shown.GetValue(drop, null));
        PropertyChangedEventHandler changed = (s, e) => Safe(Chosen);
        void Follow()
        {
            if (drop is INotifyPropertyChanged old) old.PropertyChanged -= changed;
            drop = shown.DeclaringType.IsInstanceOfType(cell.DataContext) ? cell.DataContext : null;
            if (drop is INotifyPropertyChanged now) now.PropertyChanged += changed;
            Chosen();
        }
        cell.DataContextChanged += (s, e) => Safe(Follow);
        if (cell.Children.OfType<Popup>().FirstOrDefault()?.Child is FrameworkElement list)
            list.MouseMove += (s, e) => Safe(() =>
            {
                object row = (e.Source as FrameworkElement)?.DataContext;
                if (drop != null && (bool)open.GetValue(drop, null) && row != null && rowId.DeclaringType.IsInstanceOfType(row)) note.Text = NoteOf(row);
            });
        Follow();
    }
}
