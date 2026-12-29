using System;
using System.Linq;
using Noesis;
using SeapowerUI;

namespace Sest.RuntimeFixes;

// The gallery's button on each of the game's screens that come before a battle.
// Each method gets the screen as the game has just made it, before it is drawn
// (the first main menu: on show already, GalleryLink.AddToOpenScreens), so
// everything is reached through names, contents and children, not through
// what is drawn. A screen that is not built as expected throws: it then stays
// as the game makes it (GalleryLink.cs).
internal static class GalleryButtons
{
    // An open book, drawn for MNO.
    private const string Book = "M12,5 C9,3 5,3 2,4 L2,19 C5,18 9,18 12,20 C15,18 19,18 22,19 L22,4 C19,3 15,3 12,5 Z M11.3,6.6 L11.3,17.9 C9,16.9 6,16.7 3.4,17.2 L3.4,5.1 C6,4.5 9,4.9 11.3,6.6 Z M12.7,6.6 C15,4.9 18,4.5 20.6,5.1 L20.6,17.2 C18,16.7 15,16.9 12.7,17.9 Z";

    // Under the main menu's own ENCYCLOPEDIA entry.
    internal static void MainMenu(UserControl view, Action open, string tip)
    {
        var list = (view.FindName("scrollViewer") as ScrollViewer)?.Content as Panel ?? throw new MissingMemberException("the main menu's list");
        Button entry = list.Children.OfType<Button>().FirstOrDefault(b =>
            BindingOperations.GetBinding(b, ContentControl.ContentProperty)?.Path?.Path?.Contains("[mainmenuencyclopedia]") == true)
            ?? throw new MissingMemberException("the main menu's encyclopedia entry");
        var ours = Make("MNO GALLERY", tip, open);
        ours.Style = entry.Style;
        ours.FontSize = entry.FontSize;
        list.Children.Insert(list.Children.IndexOf(entry) + 1, ours);
    }

    // Scenarios and Campaigns: at the right end of the title's line.
    internal static void Page(UserControl view, Action open, string tip)
    {
        var page = view.Content as MenuPage ?? throw new MissingMemberException("the menu page");
        var title = page.Header as TextBlock ?? throw new MissingMemberException("the menu page's title");
        var line = new Grid();
        var ours = TitleButton(open, tip);
        page.Header = null;
        line.Children.Add(title);
        line.Children.Add(ours);
        page.Header = line;
    }

    // Instant Action: the same place, in the screen's own first row.
    internal static void InstantAction(UserControl view, Action open, string tip)
    {
        var left = (view.Content as Grid)?.Children.OfType<Grid>().FirstOrDefault() ?? throw new MissingMemberException("Instant Action's settings");
        if (!(left.Children.Count > 0 && left.Children[0] is TextBlock title && Grid.GetRow(title) == 0)) throw new MissingMemberException("Instant Action's title");
        left.Children.Add(TitleButton(open, tip));
    }

    // A mission's briefing: the free place between Menu and Play.
    internal static void Briefing(UserControl view, Action open, string tip)
    {
        var row = Inside(view.Content).OfType<Button>().FirstOrDefault(b => BindingOperations.GetBinding(b, ButtonBase.CommandProperty)?.Path?.Path == "PlayCommand")?.Parent as Grid
            ?? throw new MissingMemberException("the briefing's buttons");
        if (row.ColumnDefinitions.Count != 5 || row.Children.OfType<UIElement>().Any(e => Grid.GetColumn((FrameworkElement)e) == 2)) throw new MissingMemberException("the briefing's free place");
        var ours = Make("MNO Gallery", tip, open);
        Grid.SetColumn(ours, 2);
        row.Children.Add(ours);
    }

    // The mission editor: the last button of its toolbar, after the game's own reference.
    internal static void Editor(UserControl view, Action open, string tip)
    {
        var bar = view.FindName("MissionEditorToolbar") as ToolBar ?? throw new MissingMemberException("the mission editor's toolbar");
        var ours = Make(null, tip, open);
        var face = new StackPanel { Orientation = Orientation.Horizontal };
        var colour = view.TryFindResource("Brush.Foreground.Normal") as Brush;
        face.Children.Add(new Path { Data = Geometry.Parse(Book), Width = 21f, Height = 21f, Stretch = Stretch.Uniform, Fill = colour, Margin = new Thickness(0f, 0f, 6f, 0f) });
        face.Children.Add(new TextBlock { Text = "MNO Gallery", VerticalAlignment = VerticalAlignment.Center });
        ours.Content = face;
        if (view.TryFindResource("MissionEditorCommandButton") is Style style) ours.Style = style;
        bar.Items.Add(ours);
    }

    // The game's Task Force campaigns: the right end of the bar above the map.
    internal static void TaskForce(UserControl view, Action open, string tip)
    {
        var beside = view.FindName("LinearCampaignSituationButton") as Button ?? throw new MissingMemberException("the campaign's bar");
        var bar = (beside.Parent as FrameworkElement)?.Parent as StackPanel ?? throw new MissingMemberException("the campaign's bar");
        var ours = Make("MNO Gallery", tip, open);
        ours.Style = beside.Style;
        ours.Height = beside.Height;
        ours.Padding = beside.Padding;
        bar.Children.Add(ours);
    }

    private static Button Make(string text, string tip, Action open)
    {
        var button = new Button { Focusable = false, ToolTip = tip };
        if (text != null) button.Content = text;
        button.Click += (sender, args) => { open(); args.Handled = true; };
        return button;
    }

    // The titles' text style would reach a text in the button, so size and margin are its own.
    private static Button TitleButton(Action open, string tip)
    {
        var button = Make(null, tip, open);
        button.Content = new TextBlock { Text = "MNO Gallery", FontSize = 14f, Margin = new Thickness(0f) };
        button.HorizontalAlignment = HorizontalAlignment.Right;
        button.VerticalAlignment = VerticalAlignment.Center;
        button.Margin = new Thickness(0f, 0f, 20f, 0f);
        button.Padding = new Thickness(12f, 6f, 12f, 6f);
        return button;
    }

    private static System.Collections.Generic.IEnumerable<object> Inside(object at)
    {
        yield return at;
        if (at is Panel panel) { foreach (object child in panel.Children) foreach (object o in Inside(child)) yield return o; }
        else if (at is Decorator box) { if (box.Child != null) foreach (object o in Inside(box.Child)) yield return o; }
    }
}
