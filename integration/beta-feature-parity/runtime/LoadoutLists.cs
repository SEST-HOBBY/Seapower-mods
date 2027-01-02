using System;
using Noesis;

namespace Sest.RuntimeFixes;

// Finds the lists the saved and own loadouts stand beside, in any window of
// the game or of Dynamic Campaign Mod, as they come onto the screen. Called
// once Noesis runs (MapPreferences.Bind), with StoresLinks.
internal static class LoadoutLists
{
    internal static bool Ships, Aircraft;

    internal static void Install()
    {
        if (!Ships && !Aircraft) return;
        foreach (var type in new[] { typeof(ItemsControl), typeof(ComboBox) })
        {
            // Loaded puts them there with the window; the mouse is the second way in.
            EventManager.RegisterClassHandler(type, FrameworkElement.LoadedEvent, new RoutedEventHandler((s, e) => Seen(s)));
            EventManager.RegisterClassHandler(type, UIElement.MouseEnterEvent, new MouseEventHandler((s, e) => Seen(s)));
        }
    }

    internal static void Seen(object sender)
    {
        if (NoesisTeardown.InProgress || !(sender is ItemsControl list)) return;
        if (Ships) SavedLoadouts.Seen(list);
        if (Aircraft) OwnAirLoadsView.Seen(list);
    }
}
