using System;
using System.Collections.Generic;
using System.Linq;
using Noesis;

namespace Sest.RuntimeFixes;

// Draws CostBoardRules' lines in the F11 cost window: two cards with each
// side's total, buttons for what to show, columns to sort by, and a list whose
// battles and groups open with a click, over a line that explains what is under
// the mouse. The look is that of MNO's Formation Manager layout. A control is
// made once per line and only what changed is written, so a click lands and the
// list keeps its place while the battle goes on.
// The compact panel is the two cards over one amount for each group: no list,
// no buttons, and always both sides (owner, 30 Dec 2026: the two views were
// "not different at all, really").
internal sealed class CostBoard
{
    private const string HostXaml = "<Grid" + ToolUi.Ns + " Name='SestCostBoardHost'><Grid.RowDefinitions><RowDefinition Height='Auto'/><RowDefinition Height='Auto'/><RowDefinition Height='Auto'/><RowDefinition Height='Auto'/><RowDefinition Height='*'/><RowDefinition Height='Auto'/></Grid.RowDefinitions>" +
        "<TextBlock Name='Lead' FontSize='11' TextWrapping='Wrap' Margin='2,0,2,4' Foreground='{DynamicResource Brush.Foreground.Normal}'/>" +
        "<Grid Name='Sides' Grid.Row='1' Margin='0,0,0,4'><Grid.ColumnDefinitions><ColumnDefinition Width='*'/><ColumnDefinition Width='4'/><ColumnDefinition Width='*'/></Grid.ColumnDefinitions></Grid>" +
        "<Border Name='ToolRow' Grid.Row='2' Background='{DynamicResource Brush.Window.BackgroundDark}' BorderBrush='{DynamicResource Brush.Border.Normal}' BorderThickness='1' Padding='2'><WrapPanel Name='Tools'/></Border>" +
        "<Border Name='Heads' Grid.Row='3' Background='{DynamicResource Brush.Window.Header}' Padding='6,0,14,0'/>" +
        "<ScrollViewer Name='Scroll' Grid.Row='4' VerticalScrollBarVisibility='Auto' HorizontalScrollBarVisibility='Disabled' CanContentScroll='False' Focusable='False'><StackPanel><Grid Name='Glance' Margin='6,0,8,0' Visibility='Collapsed'/><StackPanel Name='List' Background='Transparent' Margin='0,0,8,0'/></StackPanel></ScrollViewer>" +
        "<Border Name='Foot' Grid.Row='5' Background='{DynamicResource Brush.Window.BackgroundDark}' BorderBrush='{DynamicResource Brush.Border.Normal}' BorderThickness='0,1,0,0' Padding='5,2'>" +
        "<TextBlock Name='Status' Height='28' FontSize='11' TextWrapping='Wrap' TextTrimming='CharacterEllipsis' Foreground='{DynamicResource Brush.Foreground.Normal}'/></Border></Grid>";

    private const string SideXaml = "<Border" + ToolUi.Ns + " BorderThickness='1' BorderBrush='{DynamicResource Brush.Border.Normal}' Background='{DynamicResource Brush.Window.BackgroundDark}' Padding='8,4,8,6'>" +
        "<StackPanel><TextBlock Name='Name' FontSize='11' Foreground='{DynamicResource Brush.Foreground.Normal}'/><TextBlock Name='Total' FontSize='18' FontWeight='DemiBold' TextTrimming='CharacterEllipsis'/><Grid Name='Bar' Height='5' Margin='0,3,0,0'/><TextBlock Name='Campaign' FontSize='11' Margin='0,4,0,0' TextTrimming='CharacterEllipsis' Visibility='Collapsed' Foreground='{DynamicResource Brush.Foreground.Normal}'/></StackPanel></Border>";

    // The four columns are the same in the headings and in every line.
    private const string Columns = "<Grid.ColumnDefinitions><ColumnDefinition Width='*'/><ColumnDefinition Width='52'/><ColumnDefinition Width='70'/><ColumnDefinition Width='86'/></Grid.ColumnDefinitions>";

    // The arrow is drawn: the game's letters have none.
    private const string HeadXaml = "<StackPanel" + ToolUi.Ns + " Orientation='Horizontal'><TextBlock Name='Text' FontSize='11'/><Path Name='Sorted' Width='7' Height='5' Data='M 0 0 L 8 0 L 4 6 Z' Stretch='Fill' Margin='4,0,0,0' VerticalAlignment='Center' Fill='{DynamicResource Brush.Foreground.Highlight}' RenderTransformOrigin='0.5,0.5'/></StackPanel>";

    private const string LineXaml = "<Border" + ToolUi.Ns + " Background='Transparent' Padding='6,2'><Grid>" + Columns +
        "<StackPanel Name='Left' Orientation='Horizontal'><Path Name='Arrow' Width='8' Height='6' Data='M 0 0 L 8 0 L 4 6 Z' Margin='0,0,6,0' VerticalAlignment='Center' Fill='{DynamicResource Brush.Foreground.Normal}' RenderTransformOrigin='0.5,0.5'/>" +
        "<Rectangle Name='Mark' Width='8' Height='8' Margin='0,0,6,0' VerticalAlignment='Center'/></StackPanel>" +
        "<TextBlock Name='Text' TextTrimming='CharacterEllipsis' VerticalAlignment='Center'/>" +
        "<TextBlock Name='Count' Grid.Column='1' HorizontalAlignment='Right' VerticalAlignment='Center'/><TextBlock Name='Each' Grid.Column='2' HorizontalAlignment='Right' VerticalAlignment='Center'/><TextBlock Name='Total' Grid.Column='3' HorizontalAlignment='Right' VerticalAlignment='Center'/>" +
        "<Rectangle Name='Share' Grid.ColumnSpan='4' Height='2' HorizontalAlignment='Left' VerticalAlignment='Bottom' Margin='22,0,0,-2' Opacity='0.55' IsHitTestVisible='False'/></Grid></Border>";

    // One group in the compact panel: its colour and name, then both sides' amounts.
    private const string GlanceXaml = "<Grid" + ToolUi.Ns + " Margin='0,2'><Grid.ColumnDefinitions><ColumnDefinition Width='*'/><ColumnDefinition Width='88'/><ColumnDefinition Width='88'/></Grid.ColumnDefinitions>" +
        "<StackPanel Orientation='Horizontal'><Rectangle Name='Mark' Width='8' Height='8' Margin='0,0,6,0' VerticalAlignment='Center'/><TextBlock Name='Text' FontSize='11' VerticalAlignment='Center' Foreground='{DynamicResource Brush.Foreground.Normal}'/></StackPanel>" +
        "<TextBlock Name='Player' Grid.Column='1' FontSize='12' HorizontalAlignment='Right' VerticalAlignment='Center'/><TextBlock Name='Enemy' Grid.Column='2' FontSize='12' HorizontalAlignment='Right' VerticalAlignment='Center'/></Grid>";

    private sealed class Line
    {
        internal Border Root;
        internal Grid Cells;
        internal StackPanel Left;
        internal Path Arrow;
        internal Rectangle Mark, Share;
        internal TextBlock Text, Count, Each, Total;
        internal CostBoardLine Shown;
        internal bool Narrow;
        internal float Width = -1;
        internal int Used;
    }

    private sealed class SideCard { internal string Side; internal Border Root; internal TextBlock Name, Total, Campaign; internal Grid Bar; internal string BarKey; }

    internal readonly Grid Root;
    internal readonly ScrollViewer Scroll;
    private readonly FrameworkElement theme;
    private readonly CostBoardSettings settings;
    private readonly Action save;
    private readonly Action<Exception> failed;
    private readonly TextBlock lead, status;
    private readonly WrapPanel tools;
    private readonly StackPanel list;
    private readonly Grid glance;
    private readonly TextBlock[] glancePlayer = new TextBlock[CostBoardRules.Groups], glanceEnemy = new TextBlock[CostBoardRules.Groups];
    private readonly Border toolRow, headRow, foot;
    private readonly Grid heads;
    private readonly SideCard[] sides;
    private readonly ToggleButton[] groups = new ToggleButton[CostBoardRules.Groups];
    private readonly Button[] columns = new Button[4];
    private readonly Path[] sorted = new Path[4];
    private readonly TextBlock[] columnNames = new TextBlock[4];
    private readonly Button together, fold, all;
    private readonly Dictionary<string, Line> made = new Dictionary<string, Line>(StringComparer.Ordinal);
    private readonly List<Line> order = new List<Line>();
    private readonly Brush normal, bright, header, hover, border, chosen, clear = new SolidColorBrush(Color.FromArgb(0, 0, 0, 0));
    private readonly Brush[] colours, sideInk;
    private IList<CostSheet> sheets = new CostSheet[0];
    private string leadText, resting = "";
    private bool compact, dirty, drawn;
    private int pass;
    private float width = -1;

    internal CostBoard(FrameworkElement theme, CostBoardSettings settings, Action save, Action<Exception> failed)
    {
        this.theme = theme; this.settings = settings; this.save = save; this.failed = failed;
        normal = Theme("Brush.Foreground.Normal", "#949AA1"); bright = Theme("Brush.Foreground.Highlight", "#D7D7D7");
        header = Theme("Brush.Window.Header", "#1E1F22"); hover = Theme("Brush.Button.Background", "#393D40");
        border = Theme("Brush.Border.Normal", "#3F4147"); chosen = Theme("Brush.Border.FocusAccent", "#C04A3C");
        colours = CostBoardRules.Colours.Select(Ink).ToArray();
        sideInk = new[] { Ink("#B7DEC5"), Ink("#E3C4B0") };
        Root = ToolUi.Parse<Grid>(HostXaml);
        lead = ToolUi.Find<TextBlock>(Root, "Lead"); status = ToolUi.Find<TextBlock>(Root, "Status");
        tools = ToolUi.Find<WrapPanel>(Root, "Tools"); list = ToolUi.Find<StackPanel>(Root, "List"); Scroll = ToolUi.Find<ScrollViewer>(Root, "Scroll");
        var both = ToolUi.Find<Grid>(Root, "Sides");
        sides = new[] { MakeSide(both, "Player", 0), MakeSide(both, "Enemy", 2) };
        for (int i = 0; i < groups.Length; i++)
        {
            int at = i;
            groups[i] = ToolUi.Toggle(CostBoardRules.Names[i], null, settings.Shows((CostGroup)i), on => { settings.Hidden ^= 1 << at; Changed(); });
            Explain(groups[i], () => "Show or hide: " + CostBoardRules.Titles[at].ToLowerInvariant() + ". Right-click for only these.");
            groups[i].MouseRightButtonDown += (s, e) =>
            {
                int only = ((1 << CostBoardRules.Groups) - 1) & ~(1 << at);
                settings.Hidden = settings.Hidden == only ? 0 : only;
                Changed(); e.Handled = true;
            };
            tools.Children.Add(groups[i]);
        }
        fold = Tool("Close all", () => "Open or close every group in the list", () => { CostBoardRules.Fold(sheets, settings, !AnyOpen); Changed(); });
        fold.Margin = new Thickness(8f, 1f, 1f, 1f);
        together = Tool("Add up battles", () => settings.Together ? "Show each battle of the campaign by itself" : "Show the whole campaign as one list", () => { settings.Together = !settings.Together; Changed(); });
        all = Tool("Show all", () => "Both sides and every group again", () => { settings.Side = ""; settings.Hidden = 0; Changed(); });
        heads = ToolUi.Parse<Grid>("<Grid" + ToolUi.Ns + ">" + Columns + "</Grid>");
        toolRow = ToolUi.Find<Border>(Root, "ToolRow"); headRow = ToolUi.Find<Border>(Root, "Heads"); foot = ToolUi.Find<Border>(Root, "Foot");
        headRow.Child = heads;
        for (int i = 0; i < columns.Length; i++)
        {
            var sort = (CostSort)i;
            columns[i] = ToolUi.Button("", null, () => { settings.By(sort); Changed(); });
            columns[i].Background = clear; columns[i].BorderThickness = new Thickness(0f); columns[i].Padding = new Thickness(0f); columns[i].Margin = new Thickness(0f);
            columns[i].HorizontalAlignment = i == 0 ? HorizontalAlignment.Left : HorizontalAlignment.Right;
            string by = new[] { "name", "number", "price of one", "total" }[i];
            Explain(columns[i], () => "Sort by " + by + "; click again for the other way round");
            Grid.SetColumn(columns[i], i);
            var inside = ToolUi.Parse<StackPanel>(HeadXaml);
            columnNames[i] = ToolUi.Find<TextBlock>(inside, "Text"); sorted[i] = ToolUi.Find<Path>(inside, "Sorted");
            columnNames[i].Text = new[] { "Name", "Number", "Each", "Total" }[i];
            columns[i].Content = inside;
            heads.Children.Add(columns[i]);
        }
        glance = ToolUi.Find<Grid>(Root, "Glance");
        for (int i = 0; i < CostBoardRules.Groups; i++)
        {
            var row = ToolUi.Parse<Grid>(GlanceXaml);
            ToolUi.Find<Rectangle>(row, "Mark").Fill = colours[i];
            ToolUi.Find<TextBlock>(row, "Text").Text = CostBoardRules.Names[i];
            glancePlayer[i] = ToolUi.Find<TextBlock>(row, "Player"); glanceEnemy[i] = ToolUi.Find<TextBlock>(row, "Enemy");
            glance.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1f, GridUnitType.Auto) });
            Grid.SetRow(row, i);
            glance.Children.Add(row);
        }
    }

    private bool AnyOpen => order.Any(l => l.Shown.Kind == CostBoardLineKind.Group && l.Shown.Open);

    private static Brush Ink(string c) => new SolidColorBrush(Color.FromRgb(Convert.ToByte(c.Substring(1, 2), 16), Convert.ToByte(c.Substring(3, 2), 16), Convert.ToByte(c.Substring(5, 2), 16)));
    private Brush Theme(string key, string otherwise) => theme.TryFindResource(key) as Brush ?? Ink(otherwise);

    private Button Tool(string text, Func<string> tip, Action click)
    {
        var b = ToolUi.Button(text, null, click);
        Explain(b, tip);
        tools.Children.Add(b);
        return b;
    }

    // The line below says what the thing under the mouse is or does.
    private void Explain(UIElement e, Func<string> text)
    {
        e.MouseEnter += (s, a) => ToolUi.Set(status, text());
        e.MouseLeave += (s, a) => ToolUi.Set(status, resting);
    }

    private SideCard MakeSide(Grid into, string side, int column)
    {
        var root = ToolUi.Parse<Border>(SideXaml);
        var card = new SideCard { Side = side, Root = root, Name = ToolUi.Find<TextBlock>(root, "Name"), Total = ToolUi.Find<TextBlock>(root, "Total"), Bar = ToolUi.Find<Grid>(root, "Bar"), Campaign = ToolUi.Find<TextBlock>(root, "Campaign") };
        card.Name.Text = CostBoardRules.SideName(side);
        card.Total.Foreground = sideInk[side == "Player" ? 0 : 1];
        for (int i = 0; i < CostBoardRules.Groups; i++)
        {
            card.Bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0f, GridUnitType.Star) });
            var part = new Rectangle { Fill = colours[i] };
            Grid.SetColumn(part, i);
            card.Bar.Children.Add(part);
        }
        root.MouseLeftButtonDown += (s, e) => { if (compact) return; settings.Only(side); Changed(); e.Handled = true; };
        Explain(root, () => SideHint(side));
        Grid.SetColumn(root, column);
        into.Children.Add(root);
        return card;
    }

    private CostSideSheet Of(string side) => (sheets.Count == 1 ? sheets[0] : sum ?? (sum = CostBoardRules.Add(sheets))).Side(side);
    private CostSheet sum;

    private string SideHint(string side)
    {
        var s = Of(side);
        if (s == null) return CostBoardRules.SideName(side) + ": nothing recorded";
        var parts = Enumerable.Range(0, CostBoardRules.Groups).Where(i => s.Amounts[i].Count > 0 || s.Amounts[i].Incomplete).Select(i => CostBoardRules.Names[i] + " " + s.Amounts[i].Text);
        return CostBoardRules.SideName(side) + ": " + string.Join(", ", parts) + ". " + (s.CampaignHint == null ? "" : s.CampaignHint + ". ") + "Click to show " + (settings.Side == side ? "both sides." : "only this side.");
    }

    private void Changed()
    {
        // Runs inside a click: what goes wrong is handed to the window's own tick.
        try
        {
            dirty = true;
            save?.Invoke();
            Draw();
        }
        catch (Exception ex) { failed(ex); }
    }

    // A new report, or the window's other size. The same report costs nothing.
    internal void Show(IList<CostSheet> now, string leadLine, string rest, bool small)
    {
        if (ReferenceEquals(now, sheets) && small == compact && drawn) return;
        if (small != compact) Scroll.ScrollToVerticalOffset(0f);
        sheets = now; sum = null; compact = small; leadText = leadLine; dirty = true; drawn = true;
        string before = resting;
        resting = rest ?? "";
        if (status.Text == null || status.Text.Length == 0 || status.Text == before) ToolUi.Set(status, resting);
        Draw();
    }

    // The widths the lines have; called with the window's.
    internal void Size(float inside)
    {
        if (Math.Abs(inside - width) < 0.5f) return;
        width = inside;
        dirty = true;
        Draw();
    }

    private bool Narrow => width > 0 && width < 430;

    private void Draw()
    {
        if (!dirty) return;
        dirty = false;
        ToolUi.Set(lead, leadText);
        ToolUi.Show(lead, !string.IsNullOrEmpty(leadText) && !compact);
        foreach (var c in sides)
        {
            var s = Of(c.Side);
            ToolUi.Set(c.Total, s == null ? "$0" : s.Total.Text);
            ToolUi.Set(c.Campaign, s?.Campaign ?? "");
            ToolUi.Show(c.Campaign, s?.Campaign != null);
            var parts = CostBoardRules.Parts(s);
            string key = string.Join(",", parts.Select(p => p.ToString("0.000")));
            if (key != c.BarKey) { c.BarKey = key; for (int i = 0; i < parts.Length; i++) c.Bar.ColumnDefinitions[i].Width = new GridLength(parts[i], GridUnitType.Star); }
            c.Root.BorderBrush = !compact && settings.Side == c.Side ? chosen : border;
            c.Root.Opacity = compact || settings.Side.Length == 0 || settings.Side == c.Side ? 1f : 0.5f;
        }
        foreach (var part in new UIElement[] { toolRow, headRow, foot, list }) ToolUi.Show(part, !compact);
        ToolUi.Show(glance, compact);
        if (compact)
        {
            Glance(glancePlayer, Of("Player"), 0);
            Glance(glanceEnemy, Of("Enemy"), 1);
            return;
        }
        for (int i = 0; i < groups.Length; i++)
        {
            bool on = settings.Shows((CostGroup)i);
            if (groups[i].IsChecked != on) groups[i].IsChecked = on;
        }
        ToolUi.Show(together, sheets.Count > 1);
        ToolUi.Set(together, settings.Together ? "Battle by battle" : "Add up battles");
        ToolUi.Show(all, settings.Side.Length > 0 || settings.Hidden != 0);
        for (int i = 0; i < columns.Length; i++)
        {
            bool used = (int)settings.Sort == i;
            columnNames[i].Foreground = used ? bright : normal;
            ToolUi.Show(sorted[i], used);
            if (used) sorted[i].RenderTransform = new RotateTransform(settings.Descending ? 0f : 180f);
        }
        Narrowed(heads);

        pass++;
        order.Clear();
        foreach (var l in CostBoardRules.Lines(sheets, settings))
        {
            string key = l.Key;
            while (made.TryGetValue(key, out var taken) && taken.Used == pass) key += "'";
            if (!made.TryGetValue(key, out var line)) made[key] = line = Make();
            line.Used = pass;
            Write(line, l);
            order.Add(line);
        }
        ToolUi.Show(fold, order.Any(l => l.Shown.Kind != CostBoardLineKind.Note));
        ToolUi.Set(fold, AnyOpen ? "Close all" : "Open all");
        bool same = list.Children.Count == order.Count;
        for (int i = 0; same && i < order.Count; i++) same = ReferenceEquals(list.Children[i], order[i].Root);
        if (!same)
        {
            list.Children.Clear();
            foreach (var l in order) list.Children.Add(l.Root);
        }
        if (made.Count > order.Count + 400)
            foreach (string gone in made.Where(p => p.Value.Used != pass).Select(p => p.Key).ToList()) made.Remove(gone);
    }

    private void Glance(TextBlock[] cells, CostSideSheet side, int ink)
    {
        for (int i = 0; i < cells.Length; i++)
        {
            string text = CostBoardRules.Glance(side, i);
            ToolUi.Set(cells[i], text);
            cells[i].Foreground = text == CostBoardRules.Nothing ? normal : sideInk[ink];
        }
    }

    private void Narrowed(Grid cells)
    {
        float each = Narrow ? 0f : 70f;
        if (cells.ColumnDefinitions[2].Width.Value != each) cells.ColumnDefinitions[2].Width = new GridLength(each);
    }

    private Line Make()
    {
        var root = ToolUi.Parse<Border>(LineXaml);
        var l = new Line
        {
            Root = root, Cells = (Grid)root.Child, Left = ToolUi.Find<StackPanel>(root, "Left"), Arrow = ToolUi.Find<Path>(root, "Arrow"), Mark = ToolUi.Find<Rectangle>(root, "Mark"), Share = ToolUi.Find<Rectangle>(root, "Share"),
            Text = ToolUi.Find<TextBlock>(root, "Text"), Count = ToolUi.Find<TextBlock>(root, "Count"), Each = ToolUi.Find<TextBlock>(root, "Each"), Total = ToolUi.Find<TextBlock>(root, "Total")
        };
        root.MouseEnter += (s, e) => { root.Background = hover; ToolUi.Set(status, l.Shown.Hint ?? resting); };
        root.MouseLeave += (s, e) => { root.Background = Rest(l); ToolUi.Set(status, resting); };
        root.MouseLeftButtonDown += (s, e) =>
        {
            if (l.Shown.Kind != CostBoardLineKind.Group && l.Shown.Kind != CostBoardLineKind.Battle) return;
            settings.Turn(l.Shown.Key);
            Changed();
            ToolUi.Set(status, l.Shown.Hint ?? resting);
            e.Handled = true;
        };
        return l;
    }

    private Brush Rest(Line l) => l.Shown.Kind == CostBoardLineKind.Group || l.Shown.Kind == CostBoardLineKind.Battle ? header : clear;

    private void Write(Line l, CostBoardLine now)
    {
        var was = l.Shown;
        l.Shown = now;
        bool battle = now.Kind == CostBoardLineKind.Battle, group = now.Kind == CostBoardLineKind.Group, note = now.Kind == CostBoardLineKind.Note;
        if (was == null || was.Kind != now.Kind)
        {
            float size = battle || group ? 12f : 11f;
            foreach (var t in new[] { l.Text, l.Count, l.Each, l.Total }) { t.FontSize = size; t.Foreground = note ? normal : bright; }
            if (!note) l.Count.Foreground = l.Each.Foreground = normal;
            if (battle || group) l.Text.FontWeight = l.Total.FontWeight = FontWeight.DemiBold;
            if (group) { l.Text.Foreground = l.Total.Foreground = sideInk[now.Side == "Player" ? 0 : 1]; l.Mark.Fill = colours[(int)now.Group]; }
            if (now.Kind == CostBoardLineKind.Row) l.Share.Fill = colours[(int)now.Group];
            ToolUi.Show(l.Arrow, battle || group);
            ToolUi.Show(l.Mark, group);
            ToolUi.Show(l.Share, now.Kind == CostBoardLineKind.Row);
            l.Text.Margin = new Thickness(battle ? 14f : group ? 28f : 28f, 0f, 4f, 0f);
            l.Text.TextWrapping = note ? TextWrapping.Wrap : TextWrapping.NoWrap;
            Grid.SetColumnSpan(l.Text, note ? 4 : 1);
            l.Root.Margin = new Thickness(0f, battle ? 6f : group ? 2f : 0f, 0f, 0f);
            // A battle's totals need more than one column.
            if (battle) { Grid.SetColumn(l.Total, 0); Grid.SetColumnSpan(l.Total, 4); Grid.SetColumn(l.Each, 0); Grid.SetColumnSpan(l.Each, 4); Grid.SetColumnSpan(l.Text, 4); Stack(l); }
            l.Root.Background = Rest(l);
        }
        if ((battle || group) && (was == null || was.Open != now.Open)) l.Arrow.RenderTransform = new RotateTransform(now.Open ? 0f : -90f);
        ToolUi.Set(l.Text, now.Text); ToolUi.Set(l.Count, now.Count); ToolUi.Set(l.Each, now.Each); ToolUi.Set(l.Total, now.Total);
        if (l.Narrow != Narrow) { l.Narrow = Narrow; if (!battle) Narrowed(l.Cells); }
        if (now.Kind == CostBoardLineKind.Row)
        {
            float bar = Math.Max(0f, (width - 68f) * now.Share);
            if (Math.Abs(bar - l.Width) > 0.5f) l.Share.Width = l.Width = bar;
        }
    }

    // Name and date in the first row of a battle's heading, both totals below.
    private static void Stack(Line l)
    {
        l.Text.VerticalAlignment = VerticalAlignment.Top;
        l.Each.VerticalAlignment = VerticalAlignment.Top;
        l.Total.HorizontalAlignment = HorizontalAlignment.Left;
        l.Total.Margin = new Thickness(14f, 17f, 0f, 2f);
        l.Text.Margin = new Thickness(14f, 0f, 120f, 0f);
        l.Left.VerticalAlignment = VerticalAlignment.Top;
        l.Arrow.Margin = new Thickness(0f, 6f, 6f, 0f);
    }
}
