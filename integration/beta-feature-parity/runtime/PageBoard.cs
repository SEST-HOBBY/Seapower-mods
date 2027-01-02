using System;
using System.Collections.Generic;
using System.Linq;
using Noesis;

namespace Sest.RuntimeFixes;

// Draws PageBoardRules' cards and lines in the GCO map's F11 window, with the
// cost board's colours, sizes and headings (CostBoard.cs). A page changes only
// when its report does or a heading is clicked, so it is made anew then.
internal sealed class PageBoard
{
    private const string HostXaml = "<Grid" + ToolUi.Ns + "><Grid.RowDefinitions><RowDefinition Height='Auto'/><RowDefinition Height='Auto'/><RowDefinition Height='*'/><RowDefinition Height='Auto'/></Grid.RowDefinitions>" +
        "<TextBlock Name='Lead' FontSize='12' TextWrapping='Wrap' Margin='2,0,2,4' Foreground='{DynamicResource Brush.Foreground.Normal}'/>" +
        "<Grid Name='Cards' Grid.Row='1' Margin='0,0,0,2'/>" +
        "<ScrollViewer Name='Scroll' Grid.Row='2' VerticalScrollBarVisibility='Auto' HorizontalScrollBarVisibility='Disabled' CanContentScroll='False' Focusable='False'><StackPanel Name='List' Background='Transparent' Margin='0,0,8,0'/></ScrollViewer>" +
        "<Border Name='Foot' Grid.Row='3' Background='{DynamicResource Brush.Window.BackgroundDark}' BorderBrush='{DynamicResource Brush.Border.Normal}' BorderThickness='0,1,0,0' Padding='5,2'>" +
        "<TextBlock Name='Status' Height='16' FontSize='11' TextTrimming='CharacterEllipsis' Foreground='{DynamicResource Brush.Foreground.Normal}'/></Border></Grid>";

    private const string CardXaml = "<Border" + ToolUi.Ns + " BorderThickness='1' BorderBrush='{DynamicResource Brush.Border.Normal}' Background='{DynamicResource Brush.Window.BackgroundDark}' Padding='8,4,8,6' Margin='0,0,0,4'>" +
        "<StackPanel><TextBlock Name='Name' FontSize='11' Foreground='{DynamicResource Brush.Foreground.Normal}'/><TextBlock Name='Value' FontSize='18' FontWeight='DemiBold' TextWrapping='Wrap'/><TextBlock Name='Note' FontSize='11' Margin='0,2,0,0' TextWrapping='Wrap' Foreground='{DynamicResource Brush.Foreground.Normal}'/></StackPanel></Border>";

    private const string LineXaml = "<Border" + ToolUi.Ns + " Background='Transparent' Padding='6,2'><Grid><Grid.ColumnDefinitions><ColumnDefinition Width='Auto'/><ColumnDefinition Width='*'/><ColumnDefinition Width='Auto'/></Grid.ColumnDefinitions>" +
        "<StackPanel Name='Left' Orientation='Horizontal' VerticalAlignment='Center'/><TextBlock Name='Text' Grid.Column='1' FontSize='12' TextWrapping='Wrap' VerticalAlignment='Center'/>" +
        "<TextBlock Name='Value' Grid.Column='2' FontSize='12' Margin='12,0,0,0' HorizontalAlignment='Right' VerticalAlignment='Center'/></Grid></Border>";

    private const string ArrowXaml = "<Path" + ToolUi.Ns + " Width='8' Height='6' Data='M 0 0 L 8 0 L 4 6 Z' Margin='0,0,6,0' VerticalAlignment='Center' Fill='{DynamicResource Brush.Foreground.Normal}' RenderTransformOrigin='0.5,0.5'/>";

    internal readonly Grid Root;
    internal readonly ScrollViewer Scroll;
    private readonly FrameworkElement theme;
    private readonly Action redraw;
    private readonly TextBlock lead, status;
    private readonly Grid cards;
    private readonly StackPanel list;
    private readonly HashSet<string> turned;
    private readonly Brush normal, bright, header, hover, clear = new SolidColorBrush(Color.FromArgb(0, 0, 0, 0));
    private readonly Brush[] tones;
    private const string Resting = "Click a heading to open or close it.";
    private CampaignCosts.CostView shown;
    private bool dirty;
    private float width = -1;

    // turned outlives the window; redraw asks for the next tick at once.
    internal PageBoard(FrameworkElement theme, HashSet<string> turned, Action redraw)
    {
        this.theme = theme; this.turned = turned; this.redraw = redraw;
        normal = Theme("Brush.Foreground.Normal", "#949AA1"); bright = Theme("Brush.Foreground.Highlight", "#D7D7D7");
        header = Theme("Brush.Window.Header", "#1E1F22"); hover = Theme("Brush.Button.Background", "#393D40");
        tones = new[] { Ink("#B7DEC5"), Ink("#E3C4B0"), bright };
        Root = ToolUi.Parse<Grid>(HostXaml);
        lead = ToolUi.Find<TextBlock>(Root, "Lead"); status = ToolUi.Find<TextBlock>(Root, "Status");
        cards = ToolUi.Find<Grid>(Root, "Cards"); list = ToolUi.Find<StackPanel>(Root, "List"); Scroll = ToolUi.Find<ScrollViewer>(Root, "Scroll");
        ToolUi.Set(status, Resting);
    }

    private static Brush Ink(string c) => new SolidColorBrush(Color.FromRgb(Convert.ToByte(c.Substring(1, 2), 16), Convert.ToByte(c.Substring(3, 2), 16), Convert.ToByte(c.Substring(5, 2), 16)));
    private Brush Theme(string key, string otherwise) => theme.TryFindResource(key) as Brush ?? Ink(otherwise);

    // Called with every tick of the open window; the same report costs nothing.
    internal void Show(CampaignCosts.CostView view, float inside)
    {
        if (inside > 60f && Math.Abs(inside - width) >= 0.5f) { width = inside; dirty = true; }
        // A list that is open stays as it is until something is picked or pressed: a new report every campaign hour would close it under the hand.
        if (!dirty && (ReferenceEquals(view, shown) || listOf != null && shown != null && view.Place == shown.Place)) return;
        if (shown == null || view.Place != shown.Place) { listOf = null; typed = ""; Scroll.ScrollToVerticalOffset(0f); }
        shown = view; dirty = false; Inner = null; search = null;
        ToolUi.Set(lead, view.Lead ?? "");
        ToolUi.Show(lead, !string.IsNullOrEmpty(view.Lead));
        ToolUi.Set(status, Resting);
        Cards(view.Cards);
        list.Children.Clear();
        if (view.Back != null) list.Children.Add(Back(view));
        foreach (var line in PageBoardRules.Lines(view.DetailRows, turned)) list.Children.Add(Make(line));
        search?.Focus();
    }

    // ---- Something to choose or to press (PageChoice) ------------------------------------

    private const string LockShape = "M 2 5 L 2 3.5 A 2.5 2.5 0 0 1 7 3.5 L 7 5 L 6 5 L 6 3.5 A 1.5 1.5 0 0 0 3 3.5 L 3 5 Z M 0.5 5 L 8.5 5 L 8.5 11 L 0.5 11 Z";
    private const float FormLabel = 92f, ListHeight = 196f;
    private const int MostRows = 60;
    private string listOf, typed = "";        // the list that is open, and what was typed into it
    private TextBox search;
    internal ScrollViewer Inner { get; private set; } // the open list: the wheel turns it where the mouse is over it

    // What was pressed is carried out at once; the page is drawn anew with the next tick.
    private void Act(Action what) { listOf = null; typed = ""; dirty = true; what(); redraw(); }

    // The one that stands out has brighter words only: a lit button is a choice that is made (Lit).
    private Button Press(string text, Action what, bool main = false) { var b = ToolUi.Button(text, null, () => Act(what)); b.Height = 24f; b.FontSize = 12f; b.Padding = new Thickness(9f, 0f, 9f, 0f); if (main) { b.Foreground = bright; b.FontWeight = FontWeight.DemiBold; } return b; }
    private ToggleButton Lit(string text, bool on, Action what) { var b = ToolUi.Toggle(text, null, on, _ => Act(what)); b.Height = 24f; b.FontSize = 12f; b.Padding = new Thickness(9f, 0f, 9f, 0f); return b; }
    private FrameworkElement[] Buttons(PageChoice c) => c.Buttons.Select((x, i) => (FrameworkElement)Press(x.Key, x.Value, i == c.Main)).ToArray();
    private TextBlock Words(string text, float size, Brush ink) => new TextBlock { Text = text, FontSize = size, Foreground = ink, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };

    private FrameworkElement Back(CampaignCosts.CostView view)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0f, 2f, 0f, 6f) };
        row.Children.Add(Press("Back", view.Return));
        row.Children.Add(new TextBlock { Text = view.Back, FontSize = 15f, FontWeight = FontWeight.DemiBold, Foreground = bright, Margin = new Thickness(10f, 0f, 0f, 0f), VerticalAlignment = VerticalAlignment.Center });
        return row;
    }

    private Border Choice(PageChoice c)
    {
        var root = new Border { Background = clear, Padding = new Thickness(c.Form ? 6f : 20f, 3f, 6f, 3f) };
        var rows = new StackPanel();
        root.Child = rows;
        var grid = new Grid();
        rows.Children.Add(grid);
        bool right = !c.Form && c.Names == null;       // the words take the room, what can be pressed stands at the right
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = c.Form ? new GridLength(FormLabel, GridUnitType.Pixel) : new GridLength(1f, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = c.Form ? new GridLength(1f, GridUnitType.Star) : new GridLength(1f, GridUnitType.Auto) });
        var said = new StackPanel { VerticalAlignment = c.Form ? VerticalAlignment.Top : VerticalAlignment.Center, Margin = new Thickness(0f, c.Form && c.Label.Length > 0 ? 5f : 0f, 8f, 0f) };
        if (c.Label.Length > 0) said.Children.Add(Words(c.Label, 12f, c.Form || c.Locked ? normal : bright));
        if (right && !string.IsNullOrEmpty(c.Note)) said.Children.Add(Words(c.Note, 11f, normal));
        grid.Children.Add(said);

        Panel control;
        if (c.Names != null && c.List) control = List(c);
        else
        {
            control = c.Form || c.Names != null ? new WrapPanel() : (Panel)new StackPanel { Orientation = Orientation.Horizontal };
            if (c.Names != null)
                for (int i = 0; i < c.Names.Count; i++)
                {
                    int n = i;
                    var one = Lit(c.Names[i], i == c.Now, () => c.Pick(n));
                    // A control that is off shows no tip of its own: what holds it says why in the last line.
                    var hold = new Border { Background = clear, Child = one };
                    if (!c.May(i))
                    {
                        // The game's colour for a button that is off cannot be read on this page.
                        one.IsEnabled = false; one.Content = new TextBlock { Text = c.Names[i], FontSize = one.FontSize, Foreground = normal };
                        string why = c.Off[i];
                        hold.MouseEnter += (s, e) => ToolUi.Set(status, why); hold.MouseLeave += (s, e) => ToolUi.Set(status, Resting);
                    }
                    control.Children.Add(hold);
                }
            else if (!string.IsNullOrEmpty(c.Value))
            {
                var value = Words(c.Value, 12f, bright); value.Margin = new Thickness(0f, 0f, 8f, 0f);
                control.Children.Add(value);
                if (c.Locked) control.Children.Add(new Path { Data = Geometry.Parse(LockShape), Fill = normal, Width = 9f, Height = 11f, Margin = new Thickness(0f, 0f, c.Buttons.Count > 0 ? 8f : 2f, 0f), VerticalAlignment = VerticalAlignment.Center });
            }
            foreach (var b in Buttons(c)) control.Children.Add(b);
        }
        control.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(control, 1);
        grid.Children.Add(control);
        if (!right && !string.IsNullOrEmpty(c.Note)) { var note = Words(c.Note, 11f, normal); note.Margin = new Thickness(c.Form ? FormLabel + 2f : 0f, 2f, 0f, 2f); rows.Children.Add(note); }
        return root;
    }

    // The value with an arrow; clicked, the names stand under it, with a line to type in where there are many.
    private StackPanel List(PageChoice c)
    {
        var all = new StackPanel();
        string key = shown.Place + "|" + c.Label;
        bool open = listOf == key;
        var face = new Grid();
        face.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1f, GridUnitType.Star) });
        face.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1f, GridUnitType.Auto) });
        face.Children.Add(new TextBlock { Text = c.Value, FontSize = 12f, Foreground = bright, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
        var arrow = ToolUi.Parse<Path>(ArrowXaml); arrow.Margin = new Thickness(8f, 0f, 2f, 0f); arrow.RenderTransform = new RotateTransform(open ? 180f : 0f);
        Grid.SetColumn(arrow, 1); face.Children.Add(arrow);
        var box = new Border { Background = Theme("Brush.Window.BackgroundDark", "#0F1114"), BorderBrush = Theme("Brush.Border.Normal", "#3A3E44"), BorderThickness = new Thickness(1f), Padding = new Thickness(8f, 4f, 6f, 4f), Child = face };
        if (!c.Form) box.MinWidth = 210f;
        box.MouseEnter += (s, e) => box.Background = hover;
        box.MouseLeave += (s, e) => box.Background = Theme("Brush.Window.BackgroundDark", "#0F1114");
        box.MouseLeftButtonDown += (s, e) => { listOf = open ? null : key; typed = ""; dirty = true; redraw(); e.Handled = true; };
        all.Children.Add(box);
        if (!open) return all;

        var names = new StackPanel();
        Inner = new ScrollViewer { Content = names, MaxHeight = ListHeight, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, CanContentScroll = false, Focusable = false };
        var inside = new StackPanel();
        List<int> found = null;
        void Fill()
        {
            names.Children.Clear();
            found = c.Found(typed);
            foreach (int i in found.Take(MostRows)) names.Children.Add(Name(c, i));
            if (found.Count == 0) names.Children.Add(Small("Nothing fits what you typed."));
            if (found.Count > MostRows) names.Children.Add(Small((found.Count - MostRows) + " more: type to find them."));
        }
        if (c.Names.Count >= PageChoice.SearchFrom)
        {
            var line = ToolUi.Parse<Grid>(SearchXaml);
            search = ToolUi.Find<TextBox>(line, "Search");
            var hint = ToolUi.Find<TextBlock>(line, "Hint");
            search.Text = typed; ToolUi.Show(hint, typed.Length == 0);
            PageTyping.Watch(search); ToolUi.Typing(search);
            var field = search;
            search.TextChanged += (s, e) => { if (field.Text == typed) return; typed = field.Text; ToolUi.Show(hint, typed.Length == 0); Fill(); Inner?.ScrollToVerticalOffset(0f); };
            search.PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape) { e.Handled = true; Act(() => { }); }
                else if (e.Key == Key.Return && found.FirstOrDefault(c.May) is int first && found.Contains(first)) { e.Handled = true; Act(() => c.Pick(first)); }
            };
            inside.Children.Add(line);
        }
        Fill();
        inside.Children.Add(Inner);
        all.Children.Add(new Border { BorderBrush = Theme("Brush.Border.Normal", "#3A3E44"), BorderThickness = new Thickness(1f, 0f, 1f, 1f), Background = Theme("Brush.Window.BackgroundDark", "#0F1114"), Child = inside });
        return all;
    }

    private const string SearchXaml = "<Grid" + ToolUi.Ns + " Height='28'><TextBox Name='Search' Padding='6,2' FontSize='12' VerticalContentAlignment='Center' MaxLength='40'/>" +
        "<TextBlock Name='Hint' Text='Type a name or a country' Margin='10,0,0,0' FontSize='12' VerticalAlignment='Center' IsHitTestVisible='False' Foreground='{DynamicResource Brush.Foreground.Normal}'/></Grid>";

    private TextBlock Small(string text) { var t = Words(text, 11f, normal); t.Margin = new Thickness(8f, 4f, 8f, 4f); return t; }

    private Border Name(PageChoice c, int i)
    {
        var line = new Grid();
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1f, GridUnitType.Auto) });
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1f, GridUnitType.Star) });
        bool now = i == c.Now, may = c.May(i);
        var name = new TextBlock { Text = c.Names[i], FontSize = 12f, FontWeight = now ? FontWeight.DemiBold : FontWeight.Normal, Foreground = may ? bright : normal, VerticalAlignment = VerticalAlignment.Center };
        line.Children.Add(name);
        string more = may ? c.More?[i] : c.Off[i];
        if (!string.IsNullOrEmpty(more))
        {
            var words = new TextBlock { Text = more, FontSize = 11f, Foreground = normal, TextTrimming = TextTrimming.CharacterEllipsis, TextAlignment = TextAlignment.Right, Margin = new Thickness(12f, 0f, 0f, 0f), VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(words, 1); line.Children.Add(words);
        }
        Brush rest = now ? header : clear;
        var row = new Border { Background = rest, Padding = new Thickness(8f, 3f, 10f, 3f), Child = line };
        if (!may) return row;
        row.MouseEnter += (s, e) => row.Background = hover;
        row.MouseLeave += (s, e) => row.Background = rest;
        row.MouseLeftButtonDown += (s, e) => { e.Handled = true; Act(() => c.Pick(i)); };
        return row;
    }

    private void Cards(List<PageCard> all)
    {
        cards.Children.Clear(); cards.ColumnDefinitions.Clear(); cards.RowDefinitions.Clear();
        if (all.Count == 0) return;
        int across = all.Count > 3 && width < 700f ? 2 : all.Count;
        for (int i = 0; i < across; i++) cards.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1f, GridUnitType.Star) });
        for (int i = 0; i < all.Count; i++)
        {
            if (i % across == 0) cards.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1f, GridUnitType.Auto) });
            var card = ToolUi.Parse<Border>(CardXaml);
            ToolUi.Set(ToolUi.Find<TextBlock>(card, "Name"), all[i].Name);
            var value = ToolUi.Find<TextBlock>(card, "Value");
            ToolUi.Set(value, all[i].Value);
            value.Foreground = tones[all[i].Tone];
            var note = ToolUi.Find<TextBlock>(card, "Note");
            ToolUi.Set(note, all[i].Note);
            ToolUi.Show(note, !string.IsNullOrEmpty(all[i].Note));
            card.Margin = new Thickness(i % across == 0 ? 0f : 4f, 0f, 0f, 4f);
            Grid.SetColumn(card, i % across); Grid.SetRow(card, i / across);
            cards.Children.Add(card);
        }
    }

    private Border Make(PageLine now)
    {
        if (now.Kind == PageLineKind.Choice) return Choice(now.Choice);
        var root = ToolUi.Parse<Border>(LineXaml);
        var left = ToolUi.Find<StackPanel>(root, "Left");
        TextBlock text = ToolUi.Find<TextBlock>(root, "Text"), value = ToolUi.Find<TextBlock>(root, "Value");
        ToolUi.Set(text, now.Text); ToolUi.Set(value, now.Value);
        text.Foreground = value.Foreground = bright;
        bool heading = now.Kind == PageLineKind.Group || now.Kind == PageLineKind.Sub;
        float indent = heading ? now.Kind == PageLineKind.Sub ? 14f : 0f : now.Kind == PageLineKind.Strong ? 8f : 20f;
        left.Margin = new Thickness(indent, 0f, 0f, 0f);
        Brush rest = now.Kind == PageLineKind.Group ? header : clear;
        root.Background = rest;
        switch (now.Kind)
        {
            case PageLineKind.Group:
            case PageLineKind.Sub:
                var arrow = ToolUi.Parse<Path>(ArrowXaml);
                arrow.RenderTransform = new RotateTransform(now.Open ? 0f : -90f);
                left.Children.Add(arrow);
                text.FontWeight = FontWeight.DemiBold;
                if (now.Kind == PageLineKind.Group) { text.FontSize = value.FontSize = 13f; value.FontWeight = FontWeight.DemiBold; root.Margin = new Thickness(0f, 3f, 0f, 0f); }
                root.MouseLeftButtonDown += (s, e) => { if (!turned.Remove(now.Key)) turned.Add(now.Key); dirty = true; redraw(); e.Handled = true; };
                break;
            case PageLineKind.Strong:
                text.FontWeight = FontWeight.DemiBold;
                root.Margin = new Thickness(0f, 3f, 0f, 0f);
                if (now.Colours != null)
                {
                    foreach (string colour in now.Colours) left.Children.Add(new Border { Width = 12f, Height = 14f, Background = Ink(colour) });
                    left.Children.Add(new Border { Width = 8f });
                    value.Foreground = tones[0];
                }
                break;
            case PageLineKind.Note:
                text.FontSize = 11f;
                text.Foreground = normal;
                break;
        }
        if (heading || now.Hint != null)
        {
            root.MouseEnter += (s, e) => { root.Background = hover; ToolUi.Set(status, now.Hint ?? Resting); };
            root.MouseLeave += (s, e) => { root.Background = rest; ToolUi.Set(status, Resting); };
        }
        return root;
    }
}
