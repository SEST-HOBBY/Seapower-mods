using System;
using Noesis;
using SeaPower;

namespace Sest.RuntimeFixes;

// The few controls MNO's tool windows are made of, in the game's own colours
// (its theme's brushes) at the size of its Formation Manager.
internal static class ToolUi
{
    internal const string Ns = " xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'";
    internal const string ButtonXaml = "<Button" + Ns + " Height='20' Margin='1' Padding='6,0' FontSize='11' Focusable='False'/>";
    internal const string ToggleXaml = "<ToggleButton" + Ns + " Height='20' Margin='1' Padding='6,0' FontSize='11' Focusable='False'/>";

    internal static T Parse<T>(string xaml) where T : class => GUI.ParseXaml(xaml) as T ?? throw new InvalidOperationException("a tool window control could not be made");
    internal static T Find<T>(FrameworkElement root, string name) where T : class => root.FindName(name) as T ?? throw new MissingMemberException("tool window control " + name);

    // While a name is typed its letters are not the game's keys (pause, speed,
    // windows): the switch the game's own text boxes set. Taken back only by
    // the box that set it, also when its window goes while the box has focus.
    internal static void Typing(TextBox box)
    {
        box.GotKeyboardFocus += (s, e) => Typing(box, true);
        box.LostKeyboardFocus += (s, e) => Typing(box, false);
        box.Unloaded += (s, e) => Typing(box, false);
    }

    internal static void Typing(TextBox box, bool on)
    {
        if (NoesisTeardown.InProgress || !Singleton<InputHandler>.InstanceExists()) return;
        var keys = Singleton<InputHandler>.Instance;
        if (!on && !ReferenceEquals(keys.typingElement, box)) return;
        keys.typingActive = on;
        keys.typingElement = on ? box : null;
    }

    internal static Button Button(string text, string tip, Action click)
    {
        var b = Parse<Button>(ButtonXaml);
        b.Content = text;
        b.ToolTip = tip;
        b.Click += (s, e) => { click(); e.Handled = true; };
        return b;
    }

    internal static ToggleButton Toggle(string text, string tip, bool on, Action<bool> click)
    {
        var b = Parse<ToggleButton>(ToggleXaml);
        b.Content = text;
        b.ToolTip = tip;
        b.IsChecked = on;
        b.Click += (s, e) => { click(b.IsChecked == true); e.Handled = true; };
        return b;
    }

    // Only what changed is written: each write makes the window lay out again.
    internal static void Set(TextBlock t, string text) { text = text ?? ""; if (t.Text != text) t.Text = text; }
    internal static void Set(Button b, string text) { if (!(b.Content is string s) || s != text) b.Content = text; }
    internal static void Show(UIElement e, bool on)
    {
        var v = on ? Visibility.Visible : Visibility.Collapsed;
        if (e.Visibility != v) e.Visibility = v;
    }

    private static SolidColorBrush[] sides;
    // Unknown, hostile, neutral, friendly: the colours of the map's symbols.
    internal static Brush Side(ContactSide s)
    {
        if (sides == null) sides = new[] { Solid(0xF2, 0xD7, 0x6A), Solid(0xFF, 0x7B, 0x6E), Solid(0x8E, 0xDB, 0x95), Solid(0x86, 0xBE, 0xFF) };
        return sides[(int)s];
    }
    private static SolidColorBrush Solid(byte r, byte g, byte b) => new SolidColorBrush(Color.FromArgb(255, r, g, b));

    internal static void Wheel(ScrollViewer scroll, MouseWheelEventArgs e)
    {
        scroll.ScrollToVerticalOffset(Math.Max(0f, Math.Min(scroll.ScrollableHeight, scroll.VerticalOffset - e.Delta * 0.4f * MenuWheel.Step)));
        e.Handled = true;
    }
}
