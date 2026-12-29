using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Noesis;
using SeaPower;
using SeapowerUI;

namespace Sest.RuntimeFixes;

// MNO's contacts window: every contact of the player's side in a list that
// sorts by any column and filters by kind and side, with one contact's details
// below it and which of the player's units can reach it. What is shown comes
// from the plotting table (TacticalPicture.cs); sorting and filtering are
// ContactListRules.cs.
//
// Cost: the list is read twice a second and only while the window is open; only
// the rows in view have controls, and only a text that changed is written. The
// question "who can reach it" asks one unit a tick, for the one contact chosen.
internal static class ContactsWindow
{
    private const double Every = 0.5, ReachPause = 4;
    private const float RowHeight = 18;
    private const int MaxReach = 12;

    private const string Columns = "<Grid.ColumnDefinitions><ColumnDefinition Width='46'/><ColumnDefinition Width='50'/><ColumnDefinition Width='*'/><ColumnDefinition Width='42'/><ColumnDefinition Width='46'/><ColumnDefinition Width='42'/><ColumnDefinition Width='46'/><ColumnDefinition Width='56'/><ColumnDefinition Width='88'/><ColumnDefinition Width='58'/></Grid.ColumnDefinitions>";
    private static readonly string[] Heads = { "Track", "Kind", "Type and name", "Brg", "nm", "Crs", "kt", "ft", "Closest", "Seen" };
    private static readonly string[] Tips =
    {
        "Track number on the map", "What kind of contact", "As its report gives it", "Bearing from your unit", "Range from your unit, nautical miles", "Its course", "Its speed, knots", "Its height, feet",
        "How near it passes your unit, and when, if both hold course and speed", "When a sensor of your side last held it"
    };

    private const string RootXaml = "<Grid" + ToolUi.Ns + "><Grid.RowDefinitions><RowDefinition Height='Auto'/><RowDefinition Height='Auto'/><RowDefinition Height='*'/><RowDefinition Height='Auto'/></Grid.RowDefinitions>" +
        "<Border Background='{DynamicResource Brush.Window.BackgroundDark}' BorderBrush='{DynamicResource Brush.Border.Normal}' BorderThickness='0,0,0,1' Padding='2'><WrapPanel Name='Tools'/></Border>" +
        "<Border Grid.Row='1' Background='{DynamicResource Brush.Window.Header}'><Grid Name='Heads' Margin='4,0,16,0'>" + Columns + "</Grid></Border>" +
        "<ScrollViewer Name='Scroll' Grid.Row='2' VerticalScrollBarVisibility='Visible' HorizontalScrollBarVisibility='Disabled' CanContentScroll='False' Focusable='False'><Canvas Name='List' Background='Transparent' VerticalAlignment='Top' HorizontalAlignment='Left'/></ScrollViewer>" +
        "<Border Grid.Row='3' Background='{DynamicResource Brush.Window.BackgroundDark}' BorderBrush='{DynamicResource Brush.Border.Normal}' BorderThickness='0,1,0,0' Padding='5,3'><StackPanel>" +
        "<TextBlock Name='Status' FontSize='11' TextWrapping='Wrap' Foreground='{DynamicResource Brush.Foreground.Normal}'/>" +
        "<StackPanel Name='Detail' Visibility='Collapsed'><TextBlock Name='Title' FontSize='13' TextWrapping='Wrap' Margin='0,3,0,1'/>" +
        "<TextBlock Name='Facts' FontSize='11' TextWrapping='Wrap' Foreground='{DynamicResource Brush.Foreground.Normal}'/>" +
        "<TextBlock Name='Fit' FontSize='11' TextWrapping='Wrap' MaxHeight='62' TextTrimming='WordEllipsis' Foreground='{DynamicResource Brush.Foreground.Normal}'/>" +
        "<WrapPanel Name='Acts' Margin='0,3,0,3'/>" +
        "<TextBlock Name='ReachHead' FontSize='11' Foreground='{DynamicResource Brush.Foreground.Highlight}'/>" +
        "<ScrollViewer Name='ReachScroll' MaxHeight='110' VerticalScrollBarVisibility='Auto' HorizontalScrollBarVisibility='Disabled' CanContentScroll='False' Focusable='False'><StackPanel Name='Reach'/></ScrollViewer></StackPanel></StackPanel></Border></Grid>";

    private const string HeadXaml = "<Button" + ToolUi.Ns + " Height='18' Margin='0' Padding='0' FontSize='10' HorizontalContentAlignment='Left' Focusable='False' Background='Transparent' BorderThickness='0'/>";
    private const string RowXaml = "<Border" + ToolUi.Ns + " Height='18' Background='Transparent'><Grid Name='Cells' Margin='4,0,2,0'>" + Columns + "</Grid></Border>";
    private const string CellXaml = "<TextBlock" + ToolUi.Ns + " FontSize='11' VerticalAlignment='Center' TextTrimming='CharacterEllipsis' Foreground='{DynamicResource Brush.Foreground.Normal}'/>";
    private const string ReachXaml = "<TextBlock" + ToolUi.Ns + " FontSize='11' TextTrimming='CharacterEllipsis' Foreground='{DynamicResource Brush.Foreground.Normal}'/>";

    private sealed class RowView
    {
        internal Border Root;
        internal TextBlock[] Cells = new TextBlock[10];
        internal object Key;
        internal ContactSide Side = (ContactSide)(-1);
        internal bool? Chosen, Live;
    }

    private static readonly MnoWindow window = new MnoWindow(new MnoContactsViewModel(), "contacts-window.txt",
        () => new CostWindowState { X = 12, Y = 110, Width = 760, Height = 520, DefaultWidth = 760, DefaultHeight = 520, MinWidth = 560, MinHeight = 320 },
        Build, Dropped, () => open = false);

    private static bool open, dirty, loaded;
    private static ContactColumn sort = ContactColumn.Range;
    private static bool descending, lost = true;
    private static int hiddenGroups, hiddenSides;
    private static double nextRead, nextReach;
    private static float lastOffset = -1, lastHeight, lastWidth;
    private static List<ContactRow> rows = new List<ContactRow>();
    private static int total;
    private static ObjectBase chosen, reachFor;
    private static Queue<ObjectBase> reachLeft;
    private static readonly List<ReachRow> found = new List<ReachRow>();
    private static List<ReachRow> reach = new List<ReachRow>();
    private static Action asked;             // what a click asked for; the next Tick does it

    private static Canvas list;
    private static ScrollViewer scroll;
    private static StackPanel detail, reachPanel;
    private static TextBlock status, title, facts, fit, reachHead;
    private static Button[] heads;
    private static Button hostile, neutral, friendly;
    private static readonly List<RowView> pool = new List<RowView>();
    private static readonly List<TextBlock> reachPool = new List<TextBlock>();

    // The contact chosen here, or on the game's map.
    internal static ObjectBase Chosen => TacticalPicture.Contact(chosen) != null ? chosen : TacticalPicture.SelectedContact();
    internal static bool IsOpen => open;
    internal static void Toggle() { open = !open; dirty = true; }

    internal static void Reset()
    {
        open = false; chosen = null; reachFor = null; reachLeft = null; found.Clear(); reach.Clear(); rows.Clear(); asked = null;
        window.Close();
    }

    private static string ChoicesFile => System.IO.Path.Combine(MnoWindow.Folder, "contacts-choices.txt");

    private static void Load()
    {
        if (loaded) return;
        loaded = true;
        try { if (File.Exists(ChoicesFile)) ContactListRules.Parse(File.ReadAllText(ChoicesFile), out sort, out descending, out hiddenGroups, out hiddenSides, out lost); }
        catch (Exception ex) { Api.LogFailure("contacts window: the saved sorting could not be read", ex); }
    }

    private static void Keep()
    {
        dirty = true;
        try { Directory.CreateDirectory(MnoWindow.Folder); File.WriteAllText(ChoicesFile, ContactListRules.Encode(sort, descending, hiddenGroups, hiddenSides, lost)); }
        catch (Exception ex) { Api.LogFailure("contacts window: the sorting stays in memory", ex); }
    }

    internal static void Tick(double now)
    {
        var ask = asked;
        asked = null;
        ask?.Invoke();
        if (open) Load();
        if (!window.Tick(open, now)) return;
        var from = TacticalPicture.Reference();
        bool read = dirty || now >= nextRead;
        if (read)
        {
            nextRead = now + Every;
            dirty = false;
            var all = TacticalPicture.Rows(from);
            total = all.Count;
            rows = all.Where(r => ContactListRules.Shows(r, hiddenGroups, hiddenSides, lost)).ToList();
            ContactListRules.Sort(rows, sort, descending);
            if (chosen != null && TacticalPicture.Contact(chosen) == null) chosen = null;
        }
        StepReach(now);
        if (read || scroll.VerticalOffset != lastOffset || scroll.ViewportHeight != lastHeight || scroll.ViewportWidth != lastWidth) DrawRows();
        if (read) { DrawHeads(); DrawDetail(from); }
    }

    // One unit a tick; a full round is shown at once, then rests a few seconds.
    private static void StepReach(double now)
    {
        if (!ReferenceEquals(reachFor, chosen)) { reachFor = chosen; reachLeft = null; found.Clear(); reach.Clear(); nextReach = 0; }
        var target = TacticalPicture.Contact(chosen);
        if (target == null) return;
        if (reachLeft == null)
        {
            if (now < nextReach) return;
            reachLeft = new Queue<ObjectBase>(TacticalPicture.Shooters());
            found.Clear();
        }
        if (reachLeft.Count > 0)
        {
            var u = reachLeft.Dequeue();
            if (TacticalPicture.Ours(u)) { var best = TacticalPicture.Reach(u, target).FirstOrDefault(); if (best != null) found.Add(best); }
        }
        if (reachLeft.Count > 0) return;
        reach = found.OrderByDescending(r => r.InRange).ThenBy(r => double.IsNaN(r.Flight) ? double.MaxValue : r.Flight).ToList();
        reachLeft = null;
        nextReach = now + ReachPause;
    }

    private static FrameworkElement Build()
    {
        var root = ToolUi.Parse<Grid>(RootXaml);
        list = ToolUi.Find<Canvas>(root, "List"); scroll = ToolUi.Find<ScrollViewer>(root, "Scroll");
        detail = ToolUi.Find<StackPanel>(root, "Detail"); reachPanel = ToolUi.Find<StackPanel>(root, "Reach");
        status = ToolUi.Find<TextBlock>(root, "Status"); title = ToolUi.Find<TextBlock>(root, "Title"); facts = ToolUi.Find<TextBlock>(root, "Facts");
        fit = ToolUi.Find<TextBlock>(root, "Fit"); reachHead = ToolUi.Find<TextBlock>(root, "ReachHead");
        var reachScroll = ToolUi.Find<ScrollViewer>(root, "ReachScroll");
        scroll.PreviewMouseWheel += (s, e) => ToolUi.Wheel(scroll, e);
        reachScroll.PreviewMouseWheel += (s, e) => ToolUi.Wheel(reachScroll, e);

        var tools = ToolUi.Find<WrapPanel>(root, "Tools");
        for (int i = 0; i < ContactListRules.Groups.Length; i++)
        {
            int bit = 1 << i;
            tools.Children.Add(ToolUi.Toggle(ContactListRules.Groups[i], "Show or hide", (hiddenGroups & bit) == 0, on => asked += () => { hiddenGroups = on ? hiddenGroups & ~bit : hiddenGroups | bit; Keep(); }));
        }
        var sides = new[] { ContactSide.Hostile, ContactSide.Unknown, ContactSide.Neutral, ContactSide.Friendly };
        foreach (var side in sides)
        {
            int bit = 1 << (int)side;
            var b = ToolUi.Toggle(side.ToString(), "Show or hide", (hiddenSides & bit) == 0, on => asked += () => { hiddenSides = on ? hiddenSides & ~bit : hiddenSides | bit; Keep(); });
            b.Foreground = ToolUi.Side(side);
            if (side == ContactSide.Hostile) b.Margin = new Thickness(8, 1, 1, 1);
            tools.Children.Add(b);
        }
        var old = ToolUi.Toggle("Lost", "Also contacts that no sensor holds now", lost, on => asked += () => { lost = on; Keep(); });
        old.Margin = new Thickness(8, 1, 1, 1);
        tools.Children.Add(old);

        var headGrid = ToolUi.Find<Grid>(root, "Heads");
        heads = new Button[Heads.Length];
        for (int i = 0; i < Heads.Length; i++)
        {
            var by = (ContactColumn)i;
            var b = heads[i] = ToolUi.Parse<Button>(HeadXaml);
            b.ToolTip = Tips[i] + ". Click to sort";
            b.Click += (s, e) => { asked += () => { if (sort == by) descending = !descending; else { sort = by; descending = false; } Keep(); }; e.Handled = true; };
            Grid.SetColumn(b, i);
            headGrid.Children.Add(b);
        }

        var acts = ToolUi.Find<WrapPanel>(root, "Acts");
        acts.Children.Add(ToolUi.Button("Show on map", "Centre the tactical map on it", () => asked += ShowOnMap));
        acts.Children.Add(hostile = ToolUi.Button("Hostile", "Mark it hostile", () => asked += () => Mark(RelationsState.Hostile)));
        acts.Children.Add(neutral = ToolUi.Button("Neutral", "Mark it neutral", () => asked += () => Mark(RelationsState.Neutral)));
        acts.Children.Add(friendly = ToolUi.Button("Friendly", "Mark it friendly", () => asked += () => Mark(RelationsState.Friendly)));
        if (MnoTools.StrikeOn) acts.Children.Add(ToolUi.Button("Plan a strike", "Open the strike planner on it", () => asked += () => { if (TacticalPicture.Contact(chosen) != null) StrikePlanner.Plan(chosen); }));
        dirty = true;
        lastOffset = -1;
        return root;
    }

    private static void Dropped()
    {
        list = null; scroll = null; detail = reachPanel = null; status = title = facts = fit = reachHead = null; heads = null; hostile = neutral = friendly = null;
        pool.Clear();
        reachPool.Clear();
    }

    private static void ShowOnMap()
    {
        var v = TacticalPicture.Contact(chosen);
        if (v == null) return;
        Globals._mainGameViewModel.NavigateToContact(v);
        if (Globals._mainGameViewModel.Map?.SelectedObject != null) Globals._mainGameViewModel.Map.SelectedObject.Value = v;
    }

    // As the map's own menu does, and only while the side is not known.
    private static void Mark(RelationsState state)
    {
        var v = TacticalPicture.Contact(chosen);
        if (v == null || v.UnitTaskforce.Value != null) return;
        v.OverrideRelationship(state);
        dirty = true;
    }

    private static void DrawHeads()
    {
        for (int i = 0; i < heads.Length; i++) ToolUi.Set(heads[i], Heads[i] + ((int)sort == i ? (descending ? " ▼" : " ▲") : ""));
    }

    private static void DrawRows()
    {
        lastOffset = scroll.VerticalOffset; lastHeight = scroll.ViewportHeight; lastWidth = scroll.ViewportWidth;
        float height = rows.Count * RowHeight;
        if (list.Height != height) list.Height = height;
        if (lastWidth > 60 && list.Width != lastWidth) list.Width = lastWidth;
        int shown = Math.Min(rows.Count, (int)Math.Ceiling(lastHeight / RowHeight) + 2);
        int first = ContactListRules.FirstRow(lastOffset, RowHeight, rows.Count, shown);
        while (pool.Count < shown) pool.Add(NewRow());
        for (int i = 0; i < pool.Count; i++)
        {
            var v = pool[i];
            ToolUi.Show(v.Root, i < shown);
            if (i >= shown) { v.Key = null; continue; }
            var r = rows[first + i];
            float top = (first + i) * RowHeight;
            if (Canvas.GetTop(v.Root) != top) Canvas.SetTop(v.Root, top);
            if (lastWidth > 60 && v.Root.Width != lastWidth) v.Root.Width = lastWidth;
            v.Key = r.Key;
            ToolUi.Set(v.Cells[0], r.Track.ToString());
            ToolUi.Set(v.Cells[1], ContactListRules.KindText(r.Kind));
            ToolUi.Set(v.Cells[2], r.Type.Length > 0 ? r.Type + "  " + r.Name : r.Name);
            ToolUi.Set(v.Cells[3], TacticalRules.Degrees(r.Bearing));
            ToolUi.Set(v.Cells[4], TacticalRules.Range(r.Range));
            ToolUi.Set(v.Cells[5], TacticalRules.Degrees(r.Course));
            ToolUi.Set(v.Cells[6], TacticalRules.Knots(r.Knots));
            ToolUi.Set(v.Cells[7], TacticalRules.Feet(r.Feet));
            ToolUi.Set(v.Cells[8], ContactListRules.ClosestText(r));
            ToolUi.Set(v.Cells[9], TacticalRules.Age(r.Age));
            if (v.Side != r.Side) { v.Side = r.Side; v.Cells[0].Foreground = v.Cells[2].Foreground = ToolUi.Side(r.Side); }
            if (v.Live != r.Live) { v.Live = r.Live; v.Root.Opacity = r.Live ? 1f : 0.6f; }
            bool on = ReferenceEquals(r.Key, chosen);
            if (v.Chosen != on)
            {
                v.Chosen = on;
                if (on) v.Root.SetResourceReference(Border.BackgroundProperty, "Brush.Button.Background");
                else v.Root.Background = Brushes.Transparent;
            }
        }
    }

    private static RowView NewRow()
    {
        var v = new RowView { Root = ToolUi.Parse<Border>(RowXaml) };
        var cells = ToolUi.Find<Grid>(v.Root, "Cells");
        for (int i = 0; i < v.Cells.Length; i++)
        {
            var t = v.Cells[i] = ToolUi.Parse<TextBlock>(CellXaml);
            Grid.SetColumn(t, i);
            cells.Children.Add(t);
        }
        v.Root.MouseLeftButtonDown += (s, e) =>
        {
            var key = v.Key as ObjectBase;
            bool twice = e.ClickCount == 2;
            asked += () => { chosen = key; dirty = true; if (twice) ShowOnMap(); };
            e.Handled = true;
        };
        list.Children.Add(v.Root);
        return v;
    }

    private static void DrawDetail(ObjectBase from)
    {
        ToolUi.Set(status, (rows.Count == total ? total + (total == 1 ? " contact" : " contacts") : rows.Count + " of " + total + " contacts") +
            (from == null ? "" : ". Bearings and ranges from " + from.DisplayNameShort) + (chosen == null && total > 0 ? ". Click a contact for its details" : ""));
        var v = TacticalPicture.Contact(chosen);
        var r = v == null ? null : TacticalPicture.Row(v, from);
        ToolUi.Show(detail, r != null);
        if (r == null) return;
        ToolUi.Set(title, TacticalPicture.Label(v) + "  (" + r.Side.ToString().ToLowerInvariant() + ")");
        title.Foreground = ToolUi.Side(r.Side);
        var parts = new List<string>();
        if (!double.IsNaN(r.Range)) parts.Add("Bears " + TacticalRules.Degrees(r.Bearing) + ", " + TacticalRules.Range(r.Range) + " nm");
        parts.Add(double.IsNaN(r.Knots) ? "course and speed not known, or stopped" : "course " + TacticalRules.Degrees(r.Course) + " at " + TacticalRules.Knots(r.Knots) + " kt");
        if (!double.IsNaN(r.Feet)) parts.Add(TacticalRules.Feet(r.Feet) + " ft");
        if (!double.IsNaN(r.ClosestNm)) parts.Add("passes at " + TacticalRules.Range(r.ClosestNm) + " nm in " + TacticalRules.Clock(r.ClosestSeconds));
        parts.Add(r.Live ? (r.Sensors.Length > 0 ? "held by " + r.Sensors : "held now") : "last held " + TacticalRules.Age(r.Age) + " ago");
        ToolUi.Set(facts, string.Join("; ", parts) + ".");
        bool known = TacticalPicture.ClassKnown(v) && v.Object.isUnit();
        string sensors = known ? TacticalPicture.SensorNames(v.Object) : "", weapons = known ? TacticalPicture.WeaponNames(v.Object) : "";
        ToolUi.Set(fit, !known ? "Sensors and armament: not known until its class is reported." :
            "Sensors: " + (sensors.Length > 0 ? sensors : "none listed") + "\nArmament: " + (weapons.Length > 0 ? weapons : "none listed"));
        bool open = v.UnitTaskforce.Value == null;
        ToolUi.Show(hostile, open); ToolUi.Show(neutral, open); ToolUi.Show(friendly, open);

        int near = reach.Count(x => x.InRange);
        ToolUi.Set(reachHead, reach.Count == 0 ? (reachLeft != null ? "Checking which of your units can reach it..." : "None of your units carries a weapon for it.")
            : near == 0 ? "None of your units is in range now:" : near + (near == 1 ? " of your units is in range:" : " of your units are in range:"));
        int n = Math.Min(MaxReach, reach.Count);
        while (reachPool.Count < n) { var t = ToolUi.Parse<TextBlock>(ReachXaml); reachPool.Add(t); reachPanel.Children.Add(t); }
        for (int i = 0; i < reachPool.Count; i++)
        {
            ToolUi.Show(reachPool[i], i < n);
            if (i >= n) continue;
            var x = reach[i];
            bool there = x.Shooter != null;
            ToolUi.Set(reachPool[i], (there ? x.Shooter.DisplayNameShort : "") + ": " + x.Weapon + " (" + x.Rounds + "), " + TacticalRules.Range(x.RangeNm) + " of " + TacticalRules.Range(x.MaxNm) + " nm, " +
                (x.InRange ? "flight " + TacticalRules.Clock(x.Flight) : x.Issue));
            float o = x.InRange ? 1f : 0.65f;
            if (reachPool[i].Opacity != o) reachPool[i].Opacity = o;
        }
    }
}
