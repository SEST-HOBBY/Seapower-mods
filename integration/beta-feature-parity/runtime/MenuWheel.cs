using System;
using Noesis;

namespace Sest.RuntimeFixes;

// The mouse wheel in every menu and window the game's interface draws, the
// game's own, other mods' and MNO's (owner, 27 Dec 2026: "across the board, the
// scroll wheel doesn't really work inside a menu or a screen").
//
// Two things were wrong, both in the interface engine (NoesisGUI 4.0.1, which
// copies WPF) and not in any one screen:
//   1. The innermost scrolling area under the pointer takes the wheel even when
//      it has nothing to scroll or already stands at its end. The page around it
//      then never moves, so the wheel is dead over every list or box that sits
//      in a longer page (mission editor, tactical doctrine, task force builder).
//   2. One notch moves 48 units, about a row and a half.
// Now a wheel turn the inner area cannot use goes to the nearest area around it
// that can, and a notch moves MenuWheelStep times as far.
//
// The turn is handed on as the engine's own wheel event, so the engine still
// does the scrolling: smooth, clamped, in the list's own unit. Whatever takes
// the wheel first keeps it: a number field, the map, a screen's own handler
// (they mark the event handled, or never let it reach a scrolling area). A wheel
// turn no area can use stays with the game, so it does not reach a map below.
internal static class MenuWheel
{
    private const string HarmonyId = "io.github.sest-hobby.menu-wheel";
    private static bool on, installed, relaying;

    // How far a notch goes, in the engine's own steps of 48 units. MNO's own
    // windows that scroll themselves (ToolUi, NativeCombatSurface) use it too.
    internal static float Step { get; private set; } = 1f;

    internal static void Start(bool enabled, string step)
    {
        if (!enabled) { Api.Log("menu wheel off (MenuWheel=0): the wheel in menus is the game's own"); return; }
        try
        {
            // The members the handler uses, asked for here: a missing one would
            // only show inside the engine's callback, on every notch.
            if (typeof(ScrollViewer).GetProperty("TargetVerticalOffset") == null || typeof(MouseWheelEventArgs).GetProperty("Orientation") == null
                || typeof(MouseWheelEventArgs).GetConstructor(new[] { typeof(object), typeof(RoutedEvent), typeof(int) }) == null)
                throw new MissingMemberException("Noesis.ScrollViewer or MouseWheelEventArgs");
            on = true;
            Step = MenuWheelRules.Step(step);
            // The engine takes handlers once it runs, before the main menu.
            if (typeof(GUI).GetField("_initialized", Api.All)?.GetValue(null) is bool ready && ready) Install();
            else Api.Postfix(Api.Method(typeof(NoesisUnity), "Init", typeof(void)), typeof(MenuWheel), nameof(Install), HarmonyId);
        }
        catch (Exception ex) { Stop("menu wheel not installed; menus scroll as the game has them", ex); }
    }

    internal static void Install()
    {
        if (!on || installed) return;
        installed = true;
        try
        {
            EventManager.RegisterClassHandler(typeof(ScrollViewer), UIElement.MouseWheelEvent, new MouseWheelEventHandler(OnWheel));
            Api.Log("menu wheel installed: a list with nothing to scroll hands the wheel to the page around it; a notch goes "
                + MenuWheelRules.Text(Step) + " times the game's (MenuWheelStep)");
        }
        catch (Exception ex) { Stop("menu wheel not installed; menus scroll as the game has them", ex); }
    }

    private static void Stop(string text, Exception ex)
    {
        on = false;
        Step = 1f;
        Api.LogFailure(text, ex);
    }

    // The engine calls this on each scrolling area from the innermost out, before
    // its own scrolling there.
    private static void OnWheel(object sender, MouseWheelEventArgs e)
    {
        if (!on || relaying || e.Handled || e.Delta == 0 || NoesisTeardown.InProgress || !(sender is ScrollViewer inner)) return;
        try
        {
            if (e.Orientation != Orientation.Vertical) return;
            bool down = e.Delta < 0;
            ScrollViewer target = inner;
            while (target != null && !Moves(target, down)) target = Around(target);
            if (target == null || (target == inner && Step == 1f)) return;
            relaying = true;
            try { target.RaiseEvent(new MouseWheelEventArgs(target, UIElement.MouseWheelEvent, MenuWheelRules.Delta(e.Delta, Step))); }
            finally { relaying = false; }
            e.Handled = true;
        }
        catch (Exception ex) { Stop("menu wheel stopped; menus scroll as the game has them", ex); }
    }

    // The offset it is on its way to, not the one it shows: scrolling is smooth.
    private static bool Moves(ScrollViewer area, bool down) =>
        MenuWheelRules.Moves(area.TargetVerticalOffset, area.ScrollableHeight, down);

    // Up the drawn tree only: an open drop-down or menu is a tree of its own, so
    // the page under it stays still.
    private static ScrollViewer Around(DependencyObject from)
    {
        for (var at = VisualTreeHelper.GetParent(from); at != null; at = VisualTreeHelper.GetParent(at))
            if (at is ScrollViewer found) return found;
        return null;
    }
}
