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
        Wait(list);
    }

    // The game makes its stores editor with the window, before there is a ship
    // in it: the list is loaded with no data behind it, and never loaded again
    // when the ship comes. So the lists of an editor are looked at once more
    // when their data changes.
    private static void Wait(ItemsControl list)
    {
        if (list.GetType() != typeof(ItemsControl)) return;
        string path = BindingOperations.GetBinding(list, ItemsControl.ItemsSourceProperty)?.Path?.Path;
        if (path != "Groups" && path != "Loadouts") return;
        list.DataContextChanged -= Changed;
        list.DataContextChanged += Changed;
    }

    private static void Changed(object sender, DependencyPropertyChangedEventArgs args)
    {
        if (!NoesisTeardown.InProgress && sender is ItemsControl list && list.DataContext != null) Seen(list);
    }
}
