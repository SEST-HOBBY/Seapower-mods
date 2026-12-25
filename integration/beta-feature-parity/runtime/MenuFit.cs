using System;
using System.Collections.Generic;
using Noesis;

namespace Sest.RuntimeFixes;

// A submenu taller than the window (the tactical map's Map Layers, once the
// mods have added their entries to the game's own) runs off the bottom edge:
// its last entries can be neither seen nor clicked, and the menu does not
// scroll. Such a submenu is drawn smaller, just enough to fit. A submenu that
// fits is never touched. Any failure leaves the menus as the game made them.
//
// The menu sits in the title bar of the map's own SeapowerUI.Window
// (MapScreenView): a Menu with one entry, the three bars, whose entries are
// the submenus. It is found from the tactical map upwards, once per map, and
// then only asked once a frame whether it is open: the game's menus do not
// report their opening to handlers registered from here.
internal static class MenuFit
{
    private const float Smallest = 0.5f;
    private const float Margin = 14f;      // the popup's border and a little air, in window units
    private const int Tries = 20;
    private static readonly List<MenuItem> tops = new List<MenuItem>();
    private static WeakReference searched;
    private static int tries, reports;
    private static float nextTry;
    private static bool stopped, told;

    internal static void Install() => Api.Log("menu fit: a submenu of the tactical map taller than the window is drawn smaller to fit it");

    // Main thread, once a frame.
    internal static void Tick()
    {
        if (stopped) return;
        if (NoesisTeardown.InProgress) { tops.Clear(); return; }
        try
        {
            var map = MissionWeatherMap.Map;
            if (map == null) { tops.Clear(); searched = null; return; }
            if (!ReferenceEquals(searched?.Target, map)) { searched = new WeakReference(map); tops.Clear(); tries = 0; nextTry = 0; }
            if (tops.Count == 0) { Find(map); return; }
            foreach (var top in tops)
            {
                if (!top.IsSubmenuOpen) continue;
                for (int i = 0; i < top.Items.Count; i++)
                    if (top.Items[i] is MenuItem item && item.IsSubmenuOpen) Fit(item);
            }
        }
        catch (Exception ex)
        {
            stopped = true;
            tops.Clear();
            Api.LogFailure("menu fit stopped; menus stay as the game draws them", ex);
        }
    }

    private static void Find(FrameworkElement map)
    {
        float now = UnityEngine.Time.realtimeSinceStartup;
        if (tries >= Tries || now < nextTry) return;
        nextTry = now + 1f;
        tries++;
        // Pop-Out Windows may move the map to a view of its own: then the search starts at that view's top.
        DependencyObject at = map, window = map;
        while (at != null)
        {
            window = at;
            if (at.GetType().FullName == "SeapowerUI.Window") break;
            at = VisualTreeHelper.GetParent(at);
        }
        Collect(window, 0);
        if (tops.Count > 0) Api.Log("menu fit: the map's menu found (" + tops[0].Items.Count + " entries, in " + window.GetType().Name + ")");
        else if (tries == Tries) Api.Log("menu fit: the map's menu was not found in " + window.GetType().Name + "; it stays as the game draws it");
    }

    private static void Collect(DependencyObject from, int depth)
    {
        if (from == null || depth > 60) return;
        if (from is Menu menu)
        {
            for (int i = 0; i < menu.Items.Count; i++)
                if (menu.Items[i] is MenuItem top && top.Items.Count > 0) tops.Add(top);
            return;
        }
        int n = VisualTreeHelper.GetChildrenCount(from);
        for (int i = 0; i < n; i++) Collect(VisualTreeHelper.GetChild(from, i), depth + 1);
    }

    // The new scale of a menu now drawn at `scale` from `top` to `bottom` in a
    // window of this height. A menu that ends above the window's edge keeps its scale.
    internal static float Scale(float scale, float top, float bottom, float window)
    {
        float height = bottom - top, room = window - Margin - Math.Max(0f, top);
        if (!(scale > 0) || !(height > 0) || !(room > 0) || !(window > 0) || float.IsInfinity(height)) return scale > 0 ? scale : 1f;
        return bottom <= window - Margin / 2 ? scale : Math.Max(Smallest, scale * room / height);
    }

    private static float Y(FrameworkElement e, float at) => e.PointToScreen(new Point(0, at)).Y;

    // Looked at every frame while the submenu is open: the popup may move once it got smaller.
    private static void Fit(MenuItem item)
    {
        FrameworkElement first = null, last = null;
        int shown = 0;
        for (int i = 0; i < item.Items.Count; i++)
        {
            // Entries the game hides from the menu are collapsed and have no height.
            if (!(item.ItemContainerGenerator.ContainerFromIndex(i) is FrameworkElement e) || !(e.ActualHeight > 0)) continue;
            if (first == null) first = e;
            last = e;
            shown++;
        }
        if (first == null || !(VisualTreeHelper.GetParent(first) is FrameworkElement panel)) return;
        var content = first.View?.Content ?? item.View?.Content;
        if (content == null || !(content.ActualHeight > 0)) return;
        float edge = Y(content, 0), window = Y(content, content.ActualHeight) - edge;
        float top = Y(first, 0) - edge, bottom = Y(last, last.ActualHeight) - edge;
        float now = panel.LayoutTransform is ScaleTransform set ? set.ScaleY : 1f;
        float scale = Scale(now, top, bottom, window);
        if (Math.Abs(scale - now) > 0.004f) panel.LayoutTransform = new ScaleTransform(scale, scale);
        if (told || shown < 12 || (scale == now && now == 1f && reports >= 2)) return;
        if (scale != now) told = true; else reports++;
        Api.Log("menu fit: a menu of " + shown + " entries from " + top.ToString("0") + " to " + bottom.ToString("0") + " in a window of " + window.ToString("0")
            + (scale == now ? " fits" : ", drawn at " + (scale * 100).ToString("0") + " %"));
    }
}
