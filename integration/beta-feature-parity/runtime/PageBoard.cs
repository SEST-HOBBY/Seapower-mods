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
        if (ReferenceEquals(view, shown) && !dirty) return;
        shown = view; dirty = false;
        ToolUi.Set(lead, view.Lead ?? "");
        ToolUi.Show(lead, !string.IsNullOrEmpty(view.Lead));
        ToolUi.Set(status, Resting);
        Cards(view.Cards);
        list.Children.Clear();
        foreach (var line in PageBoardRules.Lines(view.DetailRows, turned)) list.Children.Add(Make(line));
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
            case PageLineKind.Choice:
                // Label, the two arrows and the value side by side.
                left.Children.Add(new TextBlock { Text = now.Text, MinWidth = 72f, FontSize = 12f, Foreground = normal, VerticalAlignment = VerticalAlignment.Center });
                left.Children.Add(ToolUi.Button("<", null, () => now.Step(-1)));
                left.Children.Add(ToolUi.Button(">", null, () => now.Step(1)));
                ToolUi.Set(text, now.Value); ToolUi.Set(value, "");
                text.Margin = new Thickness(8f, 0f, 0f, 0f);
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
