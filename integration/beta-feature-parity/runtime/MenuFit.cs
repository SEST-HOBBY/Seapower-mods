using System;
using Noesis;

namespace Sest.RuntimeFixes;

// A submenu taller than the window (the tactical map's Map Layers, once the
// mods have added their entries to the game's own) runs off the bottom edge:
// its last entries can be neither seen nor clicked, and the menu does not
// scroll. Such a submenu is drawn smaller, just enough to fit. A submenu that
// fits is never touched. Any failure leaves the menus as the game made them.
internal static class MenuFit
{
    private const int Frames = 90;         // a hovered entry opens its submenu after a short delay; its popup is laid out later still
    private const float Smallest = 0.5f;
    private static MenuItem opened;
    private static int framesLeft;
    private const float Chrome = 12f;      // the popup's border and padding
    private static bool stopped, told;
    private static string waiting = "";
    private static int reports;

    internal static void Install()
    {
        // By the open event and by the pointer entering an entry: whichever comes first.
        EventManager.RegisterClassHandler(typeof(MenuItem), MenuItem.SubmenuOpenedEvent, new RoutedEventHandler(Opened), true);
        EventManager.RegisterClassHandler(typeof(MenuItem), UIElement.MouseEnterEvent, new MouseEventHandler(Entered), true);
        Api.Log("menu fit: a submenu taller than the window is drawn smaller to fit it");
    }

    private static void Opened(object sender, RoutedEventArgs args) => Watch(sender);
    private static void Entered(object sender, MouseEventArgs args) => Watch(sender);

    private static void Watch(object sender)
    {
        if (stopped || NoesisTeardown.InProgress || !(sender is MenuItem item) || !item.HasItems) return;
        opened = item;
        framesLeft = Frames;
        waiting = "it did not open";
    }

    // Main thread, once a frame.
    internal static void Tick()
    {
        if (opened == null || stopped) return;
        if (NoesisTeardown.InProgress) { opened = null; return; }
        try
        {
            if (Fit(opened)) opened = null;
            else if (--framesLeft <= 0)
            {
                if (reports < 4 && waiting != "it did not open") { reports++; Api.Log("menu fit: a menu of " + opened.Items.Count + " entries was left as it is: " + waiting); }
                opened = null;
            }
        }
        catch (Exception ex)
        {
            stopped = true;
            opened = null;
            Api.LogFailure("menu fit stopped; menus stay as the game draws them", ex);
        }
    }

    // The scale that fits a menu of this height into the window; 1 when it fits already.
    internal static float Scale(float menu, float window) =>
        !(menu > 0) || !(window > 0) || menu <= window ? 1f : Math.Max(Smallest, window / menu);

    private static float OnScreen(FrameworkElement e) => e.PointToScreen(new Point(0, e.ActualHeight)).Y - e.PointToScreen(new Point(0, 0)).Y;

    // True when done with this menu; false to look again next frame (not laid out yet).
    private static bool Fit(MenuItem item)
    {
        if (!item.IsSubmenuOpen) return false;
        int count = item.Items.Count;
        // The entries' own height: the popup itself may already be cut to the window.
        float entries = 0;
        FrameworkElement panel = null, first = null;
        for (int i = 0; i < count; i++)
        {
            if (!(item.ItemContainerGenerator.ContainerFromIndex(i) is FrameworkElement e) || !(e.ActualHeight > 0)) { waiting = "entry " + i + " is not laid out"; return false; }
            entries += e.ActualHeight + e.Margin.Top + e.Margin.Bottom;
            if (first == null) first = e;
            if (panel == null) panel = VisualTreeHelper.GetParent(e) as FrameworkElement;
        }
        float window = item.View?.Content?.ActualHeight ?? 0;
        if (panel == null || !(window > 0)) { waiting = panel == null ? "its panel was not found" : "the window's height is unknown"; return false; }
        // The game's UI scale sits between the window and the menu, so the entries' height is taken to the
        // window's units by one entry's height on screen. Entries keep their own height under the panel's
        // scale; its part in the height on screen is taken out, so an earlier fit does not count twice.
        float own = first.ActualHeight, shown = OnScreen(first) / OnScreen(item.View.Content) * window;
        float earlier = panel.LayoutTransform is ScaleTransform set ? set.ScaleY : 1f;
        float units = shown / own / earlier;
        if (!(units > 0) || float.IsInfinity(units)) { waiting = "its size on screen is unknown"; return false; }
        float scale = Scale((entries + Chrome) * units, window);
        if (scale < 1f)
        {
            panel.LayoutTransform = new ScaleTransform(scale, scale);
            if (!told)
            {
                told = true;
                Api.Log("menu fit: a menu of " + count + " entries (" + ((entries + Chrome) * units).ToString("0") + " high) drawn at " + (scale * 100).ToString("0") + " % to fit the window (" + window.ToString("0") + ")");
            }
        }
        else
        {
            if (earlier != 1f) panel.LayoutTransform = new ScaleTransform(1f, 1f);
            if (count >= 20 && reports < 4) { reports++; Api.Log("menu fit: a menu of " + count + " entries (" + ((entries + Chrome) * units).ToString("0") + " high) fits the window (" + window.ToString("0") + ")"); }
        }
        return true;
    }
}
