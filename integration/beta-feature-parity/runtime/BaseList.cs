using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using Noesis;
using SeaPower;
using SeapowerUI;
using SeapowerUI.ViewModels;
using GameWindow = SeapowerUI.Window;

namespace Sest.RuntimeFixes;

// Getting to a base in one step (owner, 30 Dec 2026, in the tutorial's lesson at
// Souda Bay: "should be an easier experience and should translate to actual GCO
// gameplay and UI upgrade").
//
// Dynamic Campaign Mod opens a base by a quick double-click on its symbol, 16 to
// 21 pixels wide, and takes the symbols off the map when it is zoomed out. On
// GCO's globe the player first has to know where the base lies.
//
// Here, for every Dynamic Campaign Mod campaign:
// 1. BASES in the bottom bar, beside WEATHER and FORMATIONS: the bases of the
//    player's side with a search box. One click on a name (or Enter for the
//    first) opens the base, by DCM's own way, and brings the map to it. The
//    base a lesson points at comes first, then the career's own command, then
//    the nearest to the middle of the map.
// 2. On the map a second click on a base that is already chosen opens it, at any
//    pace. A quick double-click works as before.
// 3. The base a lesson points at keeps its symbol, name and orange brackets when
//    the map is zoomed out, and BASES is lit in the same orange until the base
//    has been opened.
//
// The rules are BaseListRules.cs. View only: nothing in the campaign, its save
// or DCM's files changes, and what DCM refuses (an open report, a contact) stays
// refused. A fault switches the feature off with one log line.
internal static class BaseList
{
    private const string HarmonyId = "io.github.sest-hobby.base-list";
    private const string Feature = "bases list and second click on the campaign map";
    private const string Core = "DynamicCampaignMod.Core.", Ui = "DynamicCampaignMod.UI.";
    private const string ScaleKey = "window:sest-bases";

    private static bool on, told;
    private static double nextLook;
    private static double Clock => (double)Stopwatch.GetTimestamp() / Stopwatch.Frequency;

    internal static void Start(Assembly native)
    {
        try { DcmAttach.When(native, Feature, Install, Stop); }
        catch (Exception ex) { Stop(ex); }
    }

    private static void Stop(Exception ex)
    {
        on = false;
        if (!told) Api.LogFailure(Feature + " unavailable; Dynamic Campaign Mod's own double-click stays", ex);
        told = true;
        try { TakeDown(); } catch (Exception) { }
    }

    // ------------------------------------------------ Dynamic Campaign Mod's side

    private static MethodInfo frame, openBase, typing, baseMarkers, colocatedAirfield, ownerOf, isPlayerSide, hisBase, nationName, scaleApply, scaleForget, fallbacks, windowOf, hostSize, labelFade, markerFade;
    private static PropertyInfo reportOpen, pixelsPerDegree, toolInUse;
    private static FieldInfo uiSim, uiScene, uiBaseScreen, uiAlways, uiLayer, uiMirror, simState, stateDefinition, taskForces, squadrons,
        layerMarkers, layerPointed, mBase, mAirfield, mRoot, mLabel, mCity, bId, bName, bNation, bKind, bLat, bLon,
        tPort, tSide, tShips, tConvoy, sBase, sSide, sFrames;
    private static PropertyInfo screenBase, screenField;

    internal static void Install(Assembly a)
    {
        if (DcmAttach.Refusal(a, "bases list and second click on the campaign map") is string refused) throw new InvalidOperationException(refused);
        Bind(a);
        on = true;
        // CampaignUI.Frame runs with every picture of the campaign map, and not
        // during a battle. No hook on BaseLayer: compiling one runs its static
        // constructor, which makes brushes, long before the UI library is up.
        Api.Postfix(frame, typeof(BaseList), nameof(AfterFrame), HarmonyId);
        Api.Log(Feature + " installed on Dynamic Campaign Mod " + DcmAttach.Version(a) + ": BASES in the bottom bar, one click on a name opens the base; view only");
    }

    internal static void Bind(Assembly a)
    {
        var ui = Api.Type(a, Ui + "CampaignUI");
        var sim = Api.Type(a, Core + "Sim.CampaignSim");
        var state = Api.Type(a, Core + "State.CampaignState");
        var definition = Api.Type(a, Core + "Data.CampaignDefinition");
        var place = Api.Type(a, Core + "Data.BaseDefinition");
        var layer = Api.Type(a, Ui + "Map.BaseLayer");
        var marker = layer.GetNestedType("Marker", Api.All) ?? throw new MissingMemberException("captured BaseLayer.Marker");
        var force = Api.Type(a, Core + "State.TaskForce");
        var squadron = Api.Type(a, Core + "State.Squadron");
        var screen = Api.Type(a, Ui + "Base.BaseScreenViewModel");
        var windows = Api.Type(a, Ui + "Kit.WindowService");
        var scale = Api.Type(a, Ui + "Kit.UiScale");

        frame = M(ui, "Frame", false, typeof(void));
        openBase = M(ui, "OpenBase", false, typeof(void), place);
        typing = M(ui, "Typing", true, typeof(void), typeof(UIElement));
        reportOpen = P(ui, "ReportOrEndOpen", typeof(bool));
        uiSim = F(ui, "_sim", sim);
        uiScene = F(ui, "_scene");
        uiBaseScreen = F(ui, "_baseScreen", screen);
        uiAlways = F(ui, "_bottomAlways", typeof(FrameworkElement));
        uiLayer = F(ui, "_baseLayer", layer);
        uiMirror = F(ui, "_mirror");
        pixelsPerDegree = P(uiMirror.FieldType, "PixelsPerDegree", typeof(double));
        screenBase = P(screen, "Base", place);
        screenField = P(screen, "Field", place);
        simState = F(sim, "State", state);
        stateDefinition = F(state, "Definition", definition);
        taskForces = F(state, "TaskForces", typeof(List<>).MakeGenericType(force));
        squadrons = F(state, "Squadrons", typeof(List<>).MakeGenericType(squadron));
        ownerOf = M(state, "OwnerOf", false, typeof(string), typeof(string));
        isPlayerSide = M(state, "IsPlayerSide", false, typeof(bool), typeof(string));
        baseMarkers = M(Api.Type(a, Core + "Sim.MapLabelSet"), "BaseMarkers", true, typeof(IEnumerable<>).MakeGenericType(place), definition);
        colocatedAirfield = M(definition, "ColocatedAirfield", false, place, place);
        hisBase = M(Api.Type(a, Core + "Sim.CommandMarkers"), "HisBase", true, typeof(bool), state, typeof(string));
        nationName = M(Api.Type(a, Core + "Sim.CareerRecord"), "NationName", true, typeof(string), typeof(string));
        layerMarkers = F(layer, "_markers", typeof(List<>).MakeGenericType(marker));
        layerPointed = F(layer, "_pointed", typeof(ISet<string>));
        mBase = F(marker, "Base", place);
        mAirfield = F(marker, "Airfield", place);
        mRoot = F(marker, "Root", typeof(FrameworkElement));
        mLabel = F(marker, "Label", typeof(FrameworkElement));
        mCity = F(marker, "City", typeof(CampaignCity));
        bId = F(place, "id", typeof(string));
        bName = F(place, "name", typeof(string));
        bNation = F(place, "nation", typeof(string));
        bKind = F(place, "kind");
        bLat = F(place, "lat", typeof(double));
        bLon = F(place, "lon", typeof(double));
        tPort = F(force, "PortId", typeof(string));
        tSide = F(force, "SideId", typeof(string));
        tShips = F(force, "Ships");
        tConvoy = F(force, "Convoy");
        sBase = F(squadron, "BaseId", typeof(string));
        sSide = F(squadron, "SideId", typeof(string));
        sFrames = F(squadron, "Airframes");
        if (!typeof(ICollection).IsAssignableFrom(tShips.FieldType) || !typeof(ICollection).IsAssignableFrom(sFrames.FieldType)) throw new MissingMemberException("captured TaskForce.Ships and Squadron.Airframes");
        toolInUse = Api.Type(a, Ui + "Map.DrawingTools").GetProperty("InUse", Api.All);
        if (toolInUse?.PropertyType != typeof(bool) || !toolInUse.GetGetMethod(true).IsStatic) throw new MissingMemberException("captured DrawingTools.InUse");
        windowOf = M(windows, "WindowOf", true, typeof(GameWindow), typeof(string));
        hostSize = M(windows, "HostSize", true, typeof(ValueTuple<float, float>));
        scaleApply = M(scale, "Apply", true, typeof(void), typeof(string), typeof(FrameworkElement));
        scaleForget = M(scale, "Forget", true, typeof(void), typeof(string));
        fallbacks = M(Api.Type(a, Ui + "Kit.GameTheme"), "Fallbacks", true, typeof(int), typeof(FrameworkElement), typeof(string));
        labelFade = M(Api.Type(a, Core + "Data.MapLabelFade"), "Opacity", true, typeof(double), typeof(double));
        markerFade = M(Api.Type(a, Core + "Data.BaseMarkerFade"), "Opacity", true, typeof(double), typeof(double), typeof(bool));
    }

    private static FieldInfo F(Type t, string name, Type expected = null)
    {
        FieldInfo f = null;
        for (var at = t; at != null && f == null; at = at.BaseType) f = at.GetField(name, Api.All);
        if (f == null || f.IsStatic || (expected != null && f.FieldType != expected)) throw new MissingMemberException("captured " + t.Name + "." + name);
        return f;
    }

    private static PropertyInfo P(Type t, string name, Type expected)
    {
        var p = t.GetProperty(name, Api.All);
        if (p == null || p.PropertyType != expected || !p.CanRead || p.GetGetMethod(true).IsStatic) throw new MissingMemberException("captured " + t.Name + "." + name);
        return p;
    }

    private static MethodInfo M(Type t, string name, bool isStatic, Type returns, params Type[] args)
    {
        var m = t.GetMethod(name, Api.All, null, args, null);
        if (m == null || m.IsStatic != isStatic || m.ReturnType != returns) throw new MissingMemberException("captured " + t.Name + "." + name);
        return m;
    }

    // ------------------------------------------------ with every picture of the map

    // Postfix on CampaignUI.Frame(), after DCM has faded its markers.
    internal static void AfterFrame(object __instance)
    {
        if (!on || NoesisTeardown.InProgress) return;
        try
        {
            object layer = uiLayer.GetValue(__instance);
            if (!ReferenceEquals(ui, __instance)) { ui = __instance; chosen = null; }
            if (layer != null) KeepPointed(__instance, layer);
            OpenChosen();
            if (Clock < nextLook) return;
            nextLook = Clock + 0.25;
            if (layer != null) Listen(layer);
            EnsureButton(uiAlways.GetValue(__instance) as FrameworkElement);
            Upkeep();
        }
        catch (Exception ex) { Stop(ex); }
    }

    private static object ui;                                        // the campaign screen the list and the clicks belong to

    // Dynamic Campaign Mod opens nothing over a report or a contact.
    private static bool Refused => uiScene.GetValue(ui) != null || (bool)reportOpen.GetValue(ui, null);

    private static object State => simState.GetValue(uiSim.GetValue(ui));
    private static string Id(object place) => place == null ? null : (string)bId.GetValue(place);
    private static bool Ours(object state, object place) => place != null && (bool)isPlayerSide.Invoke(state, new[] { ownerOf.Invoke(state, new object[] { Id(place) }) });

    // ------------------------------------------------ the map: lesson bases and the second click

    private static readonly HashSet<object> heard = new HashSet<object>();
    private static readonly List<object> held = new List<object>();
    private static object heardLayer;
    private static ISet<string> heldFor;

    private static bool Pointed(ISet<string> lesson, object marker)
    {
        string airfield = Id(mAirfield.GetValue(marker));
        return lesson.Contains(Id(mBase.GetValue(marker))) || (airfield != null && lesson.Contains(airfield));
    }

    // The base a lesson points at stays on the map from any height. DCM hands
    // the layer a new set with every lesson, and none when lessons end.
    private static void KeepPointed(object screen, object layer)
    {
        var lesson = layerPointed.GetValue(layer) as ISet<string>;
        if (lesson == null && held.Count == 0) return;
        if (!ReferenceEquals(lesson, heldFor))
        {
            var before = held.ToList();
            held.Clear();
            heldFor = lesson;
            if (lesson != null) held.AddRange(((IEnumerable)layerMarkers.GetValue(layer)).Cast<object>().Where(m => Pointed(lesson, m)));
            double ppd = (double)pixelsPerDegree.GetValue(uiMirror.GetValue(screen), null);
            foreach (object marker in before.Where(m => !held.Contains(m)))
            {
                bool naval = bKind.GetValue(mBase.GetValue(marker)).ToString() == "NavalBase";
                Show(mRoot.GetValue(marker) as FrameworkElement, (float)(double)markerFade.Invoke(null, new object[] { ppd, naval }));
                Show(mLabel.GetValue(marker) as FrameworkElement, (float)(double)labelFade.Invoke(null, new object[] { ppd }));
            }
        }
        foreach (object marker in held)
        {
            Show(mRoot.GetValue(marker) as FrameworkElement, 1f);
            Show(mLabel.GetValue(marker) as FrameworkElement, 1f);
        }
    }

    private static void Show(FrameworkElement e, float opacity)
    {
        if (e == null) return;
        if (e.Opacity != opacity) e.Opacity = opacity;
        var v = opacity > 0f ? Visibility.Visible : Visibility.Collapsed;
        if (e.Visibility != v) e.Visibility = v;
    }

    private static void Listen(object layer)
    {
        if (!ReferenceEquals(layer, heardLayer)) { heard.Clear(); heardLayer = layer; }
        foreach (object marker in (IEnumerable)layerMarkers.GetValue(layer))
        {
            if (heard.Contains(marker) || !(mRoot.GetValue(marker) is FrameworkElement root)) continue;
            heard.Add(marker);
            object at = marker;
            root.PreviewMouseLeftButtonDown += (s, e) => Clicked(at, e);
        }
    }

    // Before DCM's own handler, which chooses the base with the first click and
    // opens it with a quick double-click. Here the click on a chosen base opens
    // it too, but only once no quick second click can follow: that one would
    // land in the window just opened. Where a ship or a flight lies at the same
    // spot, DCM goes round them and this is not asked.
    private const double Pause = 0.35;
    private static object chosen;                                    // the marker clicked again
    private static double opensAt;

    private static void Clicked(object marker, MouseButtonEventArgs e)
    {
        chosen = null;
        if (!on || e.Handled || e.ClickCount != 1) return;
        try
        {
            if (!Chosen(marker) || (bool)toolInUse.GetValue(null, null) || Refused || !Ours(State, mBase.GetValue(marker))) return;
            chosen = marker;
            opensAt = Clock + Pause;
        }
        catch (Exception ex) { Stop(ex); }
    }

    private static bool Chosen(object marker) => mCity.GetValue(marker) is CampaignCity city && ReferenceEquals(Singleton<CampaignViewModel>.Instance.SelectedGroup, city);

    private static void OpenChosen()
    {
        if (chosen == null || Clock < opensAt) return;
        object marker = chosen;
        chosen = null;
        if (!Chosen(marker) || (bool)toolInUse.GetValue(null, null) || Refused || !Ours(State, mBase.GetValue(marker))) return;
        openBase.Invoke(ui, new[] { mBase.GetValue(marker) });
    }

    // ------------------------------------------------ the button

    private static readonly string ButtonXaml = "<ToggleButton" + ToolUi.Ns + " Focusable='False' Tag='BASES'>"
        + "<ToggleButton.ToolTip><StackPanel><TextBlock Name='Title' Text='Bases'/><TextBlock Name='Line' Text='All bases of your side. One click on a name opens it.'/></StackPanel></ToggleButton.ToolTip>"
        + "<Path Data='M 11,20 C 6,13 4,11 4,7.5 A 7,6.5 0 1 1 18,7.5 C 18,11 16,13 11,20 Z M 13,7.5 A 2,2 0 1 1 9,7.5 A 2,2 0 1 1 13,7.5'/></ToggleButton>";

    private static FrameworkElement strip;
    private static ToggleButton button;
    private static SolidColorBrush orange;
    private static object answered;                                  // the lesson's bases once one of them was opened

    internal static ToggleButton MakeButton(FrameworkElement bar)
    {
        var made = ToolUi.Parse<ToggleButton>(ButtonXaml);
        // The styles of WEATHER and FORMATIONS, from the bar itself.
        made.Style = bar.TryFindResource("BarToggle") as Style ?? throw new MissingMemberException("captured bottom bar style BarToggle");
        ((Path)made.Content).Style = bar.TryFindResource("BarGlyph") as Style ?? throw new MissingMemberException("captured bottom bar style BarGlyph");
        var tip = (StackPanel)made.ToolTip;
        if (bar.TryFindResource("TipName") is Style name) ((TextBlock)tip.Children[0]).Style = name;
        if (bar.TryFindResource("TipLine") is Style line) ((TextBlock)tip.Children[1]).Style = line;
        return made;
    }

    private static void EnsureButton(FrameworkElement bar)
    {
        if (ReferenceEquals(bar, strip) && (bar == null || button != null)) return;
        Close();
        strip = bar;
        button = null;
        if (!(bar is StackPanel panel)) return;
        var made = MakeButton(bar);
        made.Click += (s, e) => { e.Handled = true; Safe(Toggled); };
        int first = 0;
        while (first < panel.Children.Count && !(panel.Children[first] is ToggleButton)) first++;
        panel.Children.Insert(first, made);
        button = made;
    }

    private static void Toggled()
    {
        if (window != null) Close();
        else if (!Refused) Open();
        Light();
    }

    // Down while the list is open; orange while a lesson's base waits.
    private static void Light()
    {
        if (button == null) return;
        bool open = window != null;
        if ((button.IsChecked == true) != open) button.IsChecked = open;
        var lesson = heardLayer == null ? null : layerPointed.GetValue(heardLayer) as ISet<string>;
        object screen = uiBaseScreen.GetValue(ui);
        if (lesson == null) answered = null;
        else if (screen != null && (lesson.Contains(Id(screenBase.GetValue(screen, null))) || lesson.Contains(Id(screenField.GetValue(screen, null)) ?? ""))) answered = lesson;
        bool call = lesson != null && !ReferenceEquals(answered, lesson) && LessonBase(lesson);
        if (call == (button.BorderBrush == (Brush)orange && orange != null)) return;
        if (call)
        {
            if (orange == null) orange = new SolidColorBrush(Color.FromArgb(255, 240, 160, 48));
            button.Foreground = orange;
            button.BorderBrush = orange;
        }
        else
        {
            button.ClearValue(Control.ForegroundProperty);
            button.ClearValue(Control.BorderBrushProperty);
        }
    }

    // Does the lesson point at a base the list has? Some point at the enemy's.
    private static bool LessonBase(ISet<string> lesson)
    {
        object state = State;
        foreach (object marker in (IEnumerable)layerMarkers.GetValue(heardLayer))
            if (Pointed(lesson, marker) && Ours(state, mBase.GetValue(marker))) return true;
        return false;
    }

    // ------------------------------------------------ the list

    // The colours are the game theme's; the row is grey under the mouse, as in
    // Dynamic Campaign Mod's own lists.
    internal static readonly string ListXaml = "<Grid" + ToolUi.Ns + @" xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' Width='372' Height='440' Margin='8' TextElement.Foreground='{DynamicResource Brush.Foreground.Highlight}' TextElement.FontSize='13'>
<Grid.Resources><Style x:Key='Row' TargetType='{x:Type Button}'>
<Setter Property='Focusable' Value='False'/><Setter Property='HorizontalContentAlignment' Value='Stretch'/>
<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='{x:Type Button}'><Grid Background='Transparent'>
<Border x:Name='Hover' Background='{DynamicResource Brush.Item.BackgroundOver}' Visibility='Collapsed'/><Border Height='1' VerticalAlignment='Bottom' Background='#FF303237'/><ContentPresenter Margin='8,5'/></Grid>
<ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Hover' Property='Visibility' Value='Visible'/></Trigger></ControlTemplate.Triggers>
</ControlTemplate></Setter.Value></Setter></Style></Grid.Resources>
<Grid.RowDefinitions><RowDefinition Height='Auto'/><RowDefinition Height='*'/><RowDefinition Height='Auto'/></Grid.RowDefinitions>
<Grid Height='28' Margin='0,0,0,6'><TextBox x:Name='Search' Padding='8,0,30,0' FontSize='13' VerticalContentAlignment='Center' MaxLength='60'/>
<TextBlock x:Name='Hint' Text='Type a name, a nation, or port or airfield' Margin='12,0,0,0' FontSize='12' VerticalAlignment='Center' IsHitTestVisible='False' Foreground='{DynamicResource Brush.Foreground.Normal}'/>
<Button x:Name='Clear' Content='×' Width='22' Height='22' Margin='0,0,3,0' Padding='0' HorizontalAlignment='Right' VerticalAlignment='Center' Focusable='False' ToolTip='Clear the search' Visibility='Collapsed'/></Grid>
<ScrollViewer x:Name='Scroll' Grid.Row='1' VerticalScrollBarVisibility='Auto' HorizontalScrollBarVisibility='Disabled' Focusable='False'><StackPanel x:Name='Rows'/></ScrollViewer>
<TextBlock x:Name='Foot' Grid.Row='2' Margin='8,6,0,0' FontSize='12' TextWrapping='Wrap' Foreground='{DynamicResource Brush.Foreground.Normal}' Visibility='Collapsed'/></Grid>";

    // As on DCM's base markers.
    private const string Anchor = "M 10 8 A 1 1 0 0 0 10 2 M 10 2 A 1 1 0 0 0 10 8 M 6 10 L 9 10 L 9 16 C 7 16 6 16 5 14 L 7 14 L 3 10 L 3 14 C 4 17 6 18 10 18 C 14 18 16 17 17 14 L 17 10 L 13 14 L 15 14 C 14 16 13 16 11 16 L 11 10 L 14 10 L 14 8 L 6 8 L 6 10";
    private const string Plane = "M 9.5 2 L 11 4 L 11 7 L 16 12 L 16 14 L 11 14 L 11 15 L 13 17 L 13 18 L 10 18 L 10 16 L 9 16 L 9 18 L 6 18 L 6 17 L 8 15 L 8 14 L 3 14 L 3 12 L 8 7 L 8 4 L 9.5 2";

    // The list's controls, apart from the game: the test draws them too.
    internal sealed class Board
    {
        internal readonly Grid Root;
        internal readonly TextBox Search;
        internal readonly StackPanel Rows;
        internal readonly ScrollViewer Scroll;
        internal BaseListRules.Entry First;
        private readonly TextBlock hint, foot;
        private readonly Button clear;
        private readonly Style row;
        private readonly Action<BaseListRules.Entry> pick;
        private readonly Brush quiet = new SolidColorBrush(Color.FromArgb(255, 148, 154, 161)), head = new SolidColorBrush(Color.FromArgb(255, 124, 129, 137)), lit = new SolidColorBrush(Color.FromArgb(255, 240, 160, 48));
        private readonly Geometry anchor = Geometry.Parse(Anchor), plane = Geometry.Parse(Plane);

        internal Board(Action<BaseListRules.Entry> pick, Action changed)
        {
            this.pick = pick;
            Root = ToolUi.Parse<Grid>(ListXaml);
            Search = ToolUi.Find<TextBox>(Root, "Search");
            Rows = ToolUi.Find<StackPanel>(Root, "Rows");
            Scroll = ToolUi.Find<ScrollViewer>(Root, "Scroll");
            hint = ToolUi.Find<TextBlock>(Root, "Hint");
            foot = ToolUi.Find<TextBlock>(Root, "Foot");
            clear = ToolUi.Find<Button>(Root, "Clear");
            row = Root.Resources["Row"] as Style ?? throw new MissingMemberException("bases list row style");
            Search.TextChanged += (s, e) => changed();
            clear.Click += (s, e) => { e.Handled = true; Search.Text = ""; Search.Focus(); };
            Scroll.PreviewMouseWheel += (s, e) => ToolUi.Wheel(Scroll, e);
        }

        internal void Fill(List<BaseListRules.Entry> found)
        {
            string asked = Search.Text ?? "";
            bool searching = BaseListRules.Plain(asked).Length > 0;
            ToolUi.Show(hint, asked.Length == 0);
            ToolUi.Show(clear, asked.Length > 0);
            Rows.Children.Clear();
            First = found.FirstOrDefault();
            bool only = found.All(e => BaseListRules.Group(e) == 2);
            int group = -1;
            foreach (var e in found.Take(BaseListRules.Most))
            {
                if (!searching && BaseListRules.Group(e) != group)
                {
                    group = BaseListRules.Group(e);
                    Rows.Children.Add(new TextBlock { Text = BaseListRules.Heading(group, only), FontSize = 11f, Foreground = head, Margin = new Thickness(8f, Rows.Children.Count == 0 ? 2f : 10f, 0f, 3f) });
                }
                Rows.Children.Add(Row(e));
            }
            string rest = BaseListRules.Foot(found.Count, asked);
            ToolUi.Set(foot, rest);
            ToolUi.Show(foot, rest.Length > 0);
            Scroll.ScrollToVerticalOffset(0f);
        }

        private Button Row(BaseListRules.Entry e)
        {
            var icons = new StackPanel { Orientation = Orientation.Horizontal, Width = 40f, VerticalAlignment = VerticalAlignment.Center };
            if (e.Kind != "AirBase") icons.Children.Add(Icon(anchor, e));
            if (e.Kind == "AirBase" || e.Field != null) icons.Children.Add(Icon(plane, e));
            var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var name = new TextBlock { Text = e.Name, TextTrimming = TextTrimming.CharacterEllipsis };
            if (e.Lesson || e.His) name.Foreground = lit;
            words.Children.Add(name);
            words.Children.Add(new TextBlock { Text = BaseListRules.Line(e), FontSize = 11f, Foreground = quiet, TextTrimming = TextTrimming.CharacterEllipsis });
            var line = new Grid();
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40f) });
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1f, GridUnitType.Star) });
            Grid.SetColumn(words, 1);
            line.Children.Add(icons);
            line.Children.Add(words);
            var b = new Button { Style = row, Content = line, Focusable = false };
            b.Click += (s, args) => { args.Handled = true; pick(e); };
            return b;
        }

        private FrameworkElement Icon(Geometry data, BaseListRules.Entry e) =>
            new Path { Data = data, Stretch = Stretch.Uniform, Width = 14f, Height = 14f, Margin = new Thickness(0f, 0f, 4f, 0f), Fill = e.Lesson || e.His ? lit : quiet };
    }

    private static GameWindow window;
    private static Board board;
    private static List<BaseListRules.Entry> all;
    private static object screenBefore;
    private static bool moved, typed;

    private static WindowHost Home => CampaignView.Instance == null ? null : NativeCombatSurface.Host(CampaignView.Instance);

    private static void Open()
    {
        if (CampaignView.Instance == null) return;
        all = Gather(State, heardLayer == null ? null : layerPointed.GetValue(heardLayer) as ISet<string>);
        screenBefore = uiBaseScreen.GetValue(ui);
        moved = false;
        var made = new Board(Pick, Fill);
        board = made;
        fallbacks.Invoke(null, new object[] { made.Root, "bases list" });
        scaleApply.Invoke(null, new object[] { ScaleKey, made.Root });
        // The letters typed are not the map's keys: DCM's own switch for that.
        made.Search.GotKeyboardFocus += (s, e) => Safe(() => { typed = true; TellTyping(made.Search); });
        made.Search.LostKeyboardFocus += (s, e) => EndTyping();
        made.Root.Unloaded += (s, e) => EndTyping();
        made.Search.PreviewKeyDown += (s, e) => Safe(() => OnKey(e));
        var opened = new GameWindow { Header = "Bases", Content = made.Root, CanResize = false, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        opened.DataContext = opened;
        opened.Draggable = true;
        opened.Dragged += (s, e) => moved = true;
        opened.Loaded += (s, e) => Safe(() => { Settle(); made.Search.Focus(); });
        opened.SizeChanged += (s, e) => Safe(Settle);
        window = opened;
        Fill();
        WindowHostCommands.OpenWindowCommand.Execute(opened, CampaignView.Instance);
    }

    // Handlers run inside the UI library, which must not see an exception.
    private static void Safe(Action act)
    {
        if (!on) return;
        try { act(); }
        catch (Exception ex) { Stop(ex); }
    }

    private static void TellTyping(UIElement box) => typing.Invoke(null, new object[] { box });

    private static void EndTyping()
    {
        if (!typed) return;
        typed = false;
        try { TellTyping(null); }
        catch (Exception ex) { Stop(ex); }
    }

    private static void OnKey(KeyEventArgs e)
    {
        if (e.Key == Noesis.Key.Escape) { e.Handled = true; Close(); Light(); }
        else if (e.Key == Noesis.Key.Return && board?.First != null) { e.Handled = true; Pick(board.First); }
    }

    // The player's own bases, each port with the airfield beside it, as DCM's
    // markers have them.
    private static List<BaseListRules.Entry> Gather(object state, ISet<string> lesson)
    {
        object definition = stateDefinition.GetValue(state);
        var ships = new Dictionary<string, int>();
        foreach (object force in (IEnumerable)taskForces.GetValue(state))
            if (tPort.GetValue(force) is string port && tConvoy.GetValue(force) == null && (bool)isPlayerSide.Invoke(state, new[] { tSide.GetValue(force) }))
                ships[port] = (ships.TryGetValue(port, out int n) ? n : 0) + ((ICollection)tShips.GetValue(force)).Count;
        var flying = new Dictionary<string, int>();
        foreach (object squadron in (IEnumerable)squadrons.GetValue(state))
            if (sBase.GetValue(squadron) is string home && ((ICollection)sFrames.GetValue(squadron)).Count > 0 && (bool)isPlayerSide.Invoke(state, new[] { sSide.GetValue(squadron) }))
                flying[home] = (flying.TryGetValue(home, out int n) ? n : 0) + 1;
        var found = new List<BaseListRules.Entry>();
        foreach (object marked in (IEnumerable)baseMarkers.Invoke(null, new[] { definition }))
        {
            object place = marked, field = colocatedAirfield.Invoke(definition, new[] { marked });
            if (!Ours(state, field)) field = null;
            // A port can be lost while its airfield still holds.
            if (!Ours(state, place)) { place = field; field = null; }
            if (place == null) continue;
            string id = Id(place), beside = Id(field);
            int Count(Dictionary<string, int> of) => (of.TryGetValue(id, out int a) ? a : 0) + (beside != null && of.TryGetValue(beside, out int b) ? b : 0);
            found.Add(new BaseListRules.Entry
            {
                Place = place, Name = (string)bName.GetValue(place) ?? id, Field = field == null ? null : (string)bName.GetValue(field) ?? "",
                Nation = (string)nationName.Invoke(null, new[] { bNation.GetValue(place) }), Kind = bKind.GetValue(place).ToString(),
                Lat = (double)bLat.GetValue(place), Lon = (double)bLon.GetValue(place), Ships = Count(ships), Squadrons = Count(flying),
                Lesson = lesson != null && (lesson.Contains(id) || (beside != null && lesson.Contains(beside))),
                His = (bool)hisBase.Invoke(null, new[] { state, id }) || (beside != null && (bool)hisBase.Invoke(null, new[] { state, beside }))
            });
        }
        return found;
    }

    private static void Fill()
    {
        try
        {
            var middle = Singleton<CampaignViewModel>.Instance.Map.Map.Center;
            board.Fill(BaseListRules.Order(all, board.Search.Text, middle._latitude, middle._longitude));
        }
        catch (Exception ex) { Stop(ex); }
    }

    private static void Pick(BaseListRules.Entry e)
    {
        try
        {
            double ppd = (double)pixelsPerDegree.GetValue(uiMirror.GetValue(ui), null);
            Close();
            Light();
            if (Refused || !Ours(State, e.Place)) return;
            openBase.Invoke(ui, new[] { e.Place });
            object screen = uiBaseScreen.GetValue(ui);
            if (screen == null || !(ReferenceEquals(screenBase.GetValue(screen, null), e.Place) || ReferenceEquals(screenField.GetValue(screen, null), e.Place)) || !BaseListRules.TooFarOut(ppd)) return;
            // DCM has put the base in the middle; from far out its symbol and its
            // ships would still not show when the window is closed again.
            var map = Singleton<CampaignViewModel>.Instance.Map.Map;
            map.Zoom = BaseListRules.CloseZoom;
            map.Center = new GeoPosition(e.Lat, e.Lon);
        }
        catch (Exception ex) { Stop(ex); }
    }

    // Four times a second: the X on the window, a contact, a report or another
    // way to a base end the list.
    private static void Upkeep()
    {
        if (window != null)
        {
            var home = Home;
            object screen = uiBaseScreen.GetValue(ui);
            if (home == null || !home.Windows.Contains(window)) Forget();
            else if (Refused || (screen != null && !ReferenceEquals(screen, screenBefore))) Close();
            else Settle();
        }
        Light();
    }

    private static void Settle()
    {
        if (window == null || moved || button == null || window.ActualWidth <= 0 || window.ActualHeight <= 0) return;
        var host = (ValueTuple<float, float>)hostSize.Invoke(null, null);
        BaseListRules.Box? card = null;
        if (windowOf.Invoke(null, new object[] { "lesson" }) is GameWindow lesson)
            card = new BaseListRules.Box { X = lesson.X, Y = lesson.Y, Width = lesson.ActualWidth, Height = lesson.ActualHeight };
        float at = button.TranslatePoint(new Point(button.ActualWidth / 2f, 0f), CampaignView.Instance).X;
        BaseListRules.Stand(at, window.ActualWidth, window.ActualHeight, host.Item1, host.Item2, card, out double x, out double y);
        if (Math.Abs(window.X - x) > 0.5 || float.IsNaN(window.X)) window.X = (float)x;
        if (Math.Abs(window.Y - y) > 0.5 || float.IsNaN(window.Y)) window.Y = (float)y;
    }

    private static void Close()
    {
        var closing = window;
        Forget();
        if (closing == null || CampaignView.Instance == null) return;
        if (Home?.Windows.Contains(closing) == true) WindowHostCommands.CloseWindowCommand.Execute(closing, CampaignView.Instance);
    }

    private static void Forget()
    {
        if (window == null) return;
        window = null;
        board = null;
        all = null;
        screenBefore = null;
        EndTyping();
        scaleForget.Invoke(null, new object[] { ScaleKey });
    }

    private static void TakeDown()
    {
        if (NoesisTeardown.InProgress) return;
        Close();
        if (button != null) (strip as Panel)?.Children.Remove(button);
        button = null;
        strip = null;
    }
}
