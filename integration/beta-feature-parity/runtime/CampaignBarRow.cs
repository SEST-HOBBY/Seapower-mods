using System;
using System.Linq;
using Noesis;

namespace Sest.RuntimeFixes;

// A row of MNO's own in the left bar of Dynamic Campaign Mod's map (owner,
// 2 January 2027: "want revamp of the buttons for fly out and combat costs").
// The bar's rows are icons with a name that shows while the bar is open, red
// under the mouse, orange while their window is open. Everything of that look
// is taken from the Economy row as it stands, so a row of ours follows the bar
// when its author changes it. On a bar without such rows it is the small box
// it was before, under Economy.
internal sealed class CampaignBarRow
{
    private readonly FrameworkElement view;
    private readonly StackPanel strip;
    private readonly RoutedEventHandler pressed;
    internal readonly ButtonBase Button;
    internal bool IsRow => Button is ToggleButton;

    private CampaignBarRow(FrameworkElement view, StackPanel strip, ButtonBase button, Action<CampaignBarRow> press)
    {
        this.view = view; this.strip = strip; Button = button;
        pressed = (s, e) => { e.Handled = true; press(this); };
        button.Click += pressed;
    }

    // "after": the row it stands under, "before": the row it stands over, both
    // by the property of DCM's they open. Null while the bar is not there yet.
    internal static CampaignBarRow Add(FrameworkElement view, string name, string label, string line, string icon, string after, string before, Action<CampaignBarRow> press)
    {
        if (view == null || !view.IsLoaded) return null;
        var rows = NativeCombatSurface.Walk(view).OfType<ToggleButton>().ToList();
        ToggleButton Opens(string property) => property == null ? null : rows.FirstOrDefault(b =>
            BindingOperations.GetBinding(b, ToggleButton.IsCheckedProperty)?.Path?.Path == property);
        var economy = Opens("EconomyOpen");
        if (economy == null || !(VisualTreeHelper.GetParent(economy) is StackPanel strip)) return null;

        ButtonBase button = Like(economy, label, line, icon);
        int at = strip.Children.IndexOf(economy) + 1;
        if (button == null) button = Box(view, label, line);
        else
        {
            int over = before == null ? -1 : At(strip, Opens(before)), under = after == null ? -1 : At(strip, Opens(after));
            if (over >= 0) at = over; else if (under >= 0) at = under + 1;
        }
        button.Name = name;
        strip.Children.Insert(at, button);
        return new CampaignBarRow(view, strip, button, press);
    }

    private static int At(StackPanel strip, ToggleButton row) => row == null ? -1 : strip.Children.IndexOf(row);

    private static ToggleButton Like(ToggleButton model, string label, string line, string icon)
    {
        var glyph = (model.Content as Panel)?.Children.OfType<Path>().FirstOrDefault()?.Style;
        if (model.Style == null || glyph == null || string.IsNullOrEmpty(model.Tag as string)) return null;
        var face = new Grid();
        face.Children.Add(new Path { Style = glyph, Data = Geometry.Parse(icon) });
        var words = (model.ToolTip as Panel)?.Children.OfType<TextBlock>().ToList();
        object tip = label + "\n" + line;
        if (words != null && words.Count >= 2)
        {
            var two = new StackPanel();
            two.Children.Add(new TextBlock { Text = label, Style = words[0].Style });
            two.Children.Add(new TextBlock { Text = line, Style = words[1].Style });
            tip = two;
        }
        return new ToggleButton { Focusable = false, Style = model.Style, Tag = label, Content = face, ToolTip = tip };
    }

    private static Button Box(FrameworkElement view, string label, string line)
    {
        var box = new Button {
            Focusable = false, Width = 44f, Height = 44f, Padding = new Thickness(0f), ToolTip = label + ": " + line,
            Content = new TextBlock { Text = label.Replace(' ', '\n'), TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, FontSize = 10f, FontWeight = FontWeight.DemiBold }
        };
        if (view.TryFindResource("ToolButton") is Style style) box.Style = style;
        return box;
    }

    internal bool In(FrameworkElement current) => ReferenceEquals(view, current);

    // Orange with its mark while what it opens is open. The click itself turns
    // it over too, so whoever presses it says afterwards how it stands.
    internal void Lit(bool on)
    {
        if (Button is ToggleButton row && row.IsChecked != on) row.IsChecked = on;
    }

    internal void Remove()
    {
        if (NoesisTeardown.InProgress) return;
        Button.Click -= pressed;
        strip.Children.Remove(Button);
    }
}
