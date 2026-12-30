using System;
using System.Collections.Generic;
using System.Reflection;
using SeaPower;
using SeapowerUI;
using SeapowerUI.ViewModels;
using UnityEngine;

namespace Sest.RuntimeFixes;

// Several weapons in flight, one new target (owner, 30 Dec 2026: "is there a
// way to group select or highlight an area [...] to easily retarget a salvo of
// missiles"). The game selects and retargets one weapon at a time.
//   - Shift and a drag with the left button draw a box on the tactical map;
//     the player's own weapons in it that can still take a target are selected.
//   - Shift and a click on one of them adds it or takes it out.
//   - A right-click on a contact, or on open sea, is then given to all of them.
//   - Selecting anything else ends the group.
// One of the group is the game's own selected object, so its cursor, its panel
// and its rules are the usual ones. Each weapon gets the very calls a
// right-click makes for one (WeaponBase.RetargetWeapon and
// RetargetWeaponToGeoPosition): datalink, wire, guidance channels, fitting
// target and what other mods add there (Euromod's SATCOM) all still decide.
// On any fault the map goes back to the game's own behaviour.
internal static class SalvoSelect
{
    private const string HarmonyId = "io.github.sest-hobby.salvo-select";
    // Time for a selection made here to reach the game's own record of it.
    private const double Settle = 0.5, NoteFor = 6;

    private static readonly List<WeaponBase> group = new List<WeaponBase>();
    private static WeaponBase lead;
    private static MapControl.MapBase dragged;
    private static float x0, y0, x1, y1;
    private static bool stopped, faultTold;
    private static double settled, noteUntil;
    private static string note;
    private static Overlay overlay;

    private static double Now => (double)System.Diagnostics.Stopwatch.GetTimestamp() / System.Diagnostics.Stopwatch.Frequency;

    internal static HookPlan[] Plan(Assembly game)
    {
        TacticalMapHost.Bind(game);
        var broker = Api.Type(game, "SeapowerUI.ViewModels.InteractionStateBroker");
        return new[]
        {
            new HookPlan(Api.Method(broker, "MouseEvent", typeof(void), typeof(object), typeof(Noesis.MouseEventArgs)), typeof(SalvoSelect), nameof(BeforeMouse), null, null, null),
            new HookPlan(Api.Method(broker, "MouseUp", typeof(void), typeof(object), typeof(Noesis.MouseButtonEventArgs)), typeof(SalvoSelect), nameof(BeforeMouseUp), null, null, null),
            new HookPlan(Api.Method(Api.Type(game, "SeapowerUI.SceneEdit.Behaviours.MapDragger"), "MapDrag", typeof(void), typeof(object), typeof(Noesis.DragDeltaEventArgs)), typeof(SalvoSelect), nameof(BeforeMapDrag), null, null, null),
            new HookPlan(Api.Method(Api.Type(game, "SeapowerUI.ViewModels.UnitSelectedState"), "HandleWeapon", typeof(bool), typeof(WeaponBase), typeof(GeoPosition), typeof(object)), typeof(SalvoSelect), nameof(BeforeWeapon), null, null, null)
        };
    }

    internal static void Install(Assembly game) { foreach (var h in Plan(game)) h.Apply(HarmonyId); }

    internal static void Reset()
    {
        EndBox();
        group.Clear();
        lead = null; note = null;
        overlay?.Detach();
        overlay = null;
    }

    private static void Stop(Exception ex)
    {
        if (stopped) return;
        stopped = true;
        try { Reset(); } catch { }
        Api.LogFailure("selecting several weapons on the map stopped; one at a time works as before", ex);
    }

    // ---- the box ----

    private static bool Held(KeyCode left, KeyCode right) => Input.GetKey(left) || Input.GetKey(right);

    private static bool BattleMap(MapControl.MapBase map)
    {
        var main = Globals._mainGameViewModel;
        object model = map.DataContext;
        return main != null && model != null && (ReferenceEquals(model, main.Map?.DisplayMap) || ReferenceEquals(model, main.SecondMap?.DisplayMap));
    }

    // Not while the game waits for something else on the map: a target, a drawing.
    private static bool Idle(InteractionStateBroker broker)
    {
        string state = broker.InteractionState?.GetType().Name;
        return (state == "UnitSelectedState" || state == "DefaultInteractionState") && !SeaPower.RollingReplay.RollingReplayManager.IsActive;
    }

    internal static bool BeforeMouse(InteractionStateBroker __instance, object sender, Noesis.MouseEventArgs args)
    {
        if (stopped) return true;
        try
        {
            var map = sender as MapControl.MapBase;
            if (map == null) return true;
            if (dragged != null)
            {
                if (!ReferenceEquals(dragged, map)) return true;
                if (args.LeftButton != Noesis.MouseButtonState.Pressed) { EndBox(); return true; }
                if (args is Noesis.MouseButtonEventArgs other && other.ChangedButton == Noesis.MouseButton.Right) EndBox();
                else if (!(args is Noesis.MouseWheelEventArgs)) { var p = args.GetPosition(map); x1 = p.X; y1 = p.Y; }
                args.Handled = true;
                return false;
            }
            if (!(args is Noesis.MouseButtonEventArgs press) || press.ChangedButton != Noesis.MouseButton.Left || press.LeftButton != Noesis.MouseButtonState.Pressed ||
                !Held(KeyCode.LeftShift, KeyCode.RightShift) || Held(KeyCode.LeftControl, KeyCode.RightControl) || Held(KeyCode.LeftAlt, KeyCode.RightAlt) ||
                !TacticalPicture.Playing || !BattleMap(map) || !Idle(__instance)) return true;
            var at = args.GetPosition(map);
            // A press on another unit's symbol stays the game's.
            var under = At(map, at.X, at.Y, m => true);
            if (under != null && !(Own(under) is WeaponBase)) return true;
            dragged = map;
            x0 = x1 = at.X; y0 = y1 = at.Y;
            map.CaptureMouse();
            args.Handled = true;
            return false;
        }
        catch (Exception ex) { Stop(ex); return true; }
    }

    internal static bool BeforeMouseUp(object sender, Noesis.MouseButtonEventArgs args)
    {
        if (stopped || dragged == null || args.ChangedButton != Noesis.MouseButton.Left || !ReferenceEquals(dragged, sender)) return true;
        try
        {
            var map = dragged;
            EndBox();
            var p = args.GetPosition(map);
            if (SalvoSelectRules.IsBox(x0, y0, p.X, p.Y)) Box(map, p.X, p.Y);
            else if (Own(At(map, p.X, p.Y, m => Own(m) is WeaponBase)) is WeaponBase w) Toggle(w);
        }
        catch (Exception ex) { Stop(ex); }
        return true;
    }

    // The map must not move under the box.
    internal static bool BeforeMapDrag() => stopped || dragged == null;

    private static void EndBox()
    {
        var map = dragged;
        dragged = null;
        if (map != null) map.ReleaseMouseCapture();
    }

    private static void Box(MapControl.MapBase map, float x, float y)
    {
        var found = new List<WeaponBase>();
        int cannot = 0;
        foreach (var m in Symbols())
        {
            if (!(Own(m) is WeaponBase w) || !Place(map, m, out double mx, out double my) || !SalvoSelectRules.Inside(mx, my, x0, y0, x, y)) continue;
            if (Takes(w)) found.Add(w); else if (w is Missile || w is Torpedo) cannot++;
        }
        Tell(SalvoSelectRules.Picked(found.Count, cannot));
        if (found.Count == 0) return;
        group.Clear();
        group.AddRange(found);
        if (Selected() is WeaponBase now && group.Contains(now)) { lead = now; settled = Now + Settle; }
        else Lead(group[0]);
    }

    private static void Toggle(WeaponBase w)
    {
        if (group.Remove(w))
        {
            if (group.Count > 0 && ReferenceEquals(w, lead)) Lead(group[0]);
            Tell(group.Count > 0 ? SalvoSelectRules.Picked(group.Count, 0) : null);
            return;
        }
        if (!Takes(w)) { Tell(SalvoSelectRules.Picked(0, 1)); return; }
        // The one the player had selected already is the first of the group.
        if (group.Count == 0 && Selected() is WeaponBase first && !ReferenceEquals(first, w) && TacticalPicture.Ours(first) && Takes(first)) { group.Add(first); lead = first; settled = Now + Settle; }
        group.Add(w);
        if (group.Count == 1) Lead(w);
        Tell(SalvoSelectRules.Picked(group.Count, 0));
    }

    // ---- the weapons ----

    private static IEnumerable<MapUnitViewModel> Symbols()
    {
        var all = Globals._mainGameViewModel?.Map?.MapKnownUnits?.AllUnits;
        if (all == null) yield break;
        foreach (var m in all) if (m?.Unit?.BaseObject != null) yield return m;
    }

    private static ObjectBase Own(MapUnitViewModel m) => m != null && TacticalPicture.Ours(m.Unit.BaseObject) ? m.Unit.BaseObject : null;

    private static bool Place(MapControl.MapBase map, MapUnitViewModel m, out double x, out double y) =>
        TacticalMapHost.ToView(map, m.Location._latitude, m.Location._longitude, out x, out y);

    private static MapUnitViewModel At(MapControl.MapBase map, double x, double y, Func<MapUnitViewModel, bool> wanted)
    {
        MapUnitViewModel best = null;
        double least = SalvoSelectRules.Near;
        foreach (var m in Symbols())
        {
            if (!Place(map, m, out double mx, out double my)) continue;
            double d = Math.Sqrt((mx - x) * (mx - x) + (my - y) * (my - y));
            if (d < least && wanted(m)) { least = d; best = m; }
        }
        return best;
    }

    private static bool Flying(WeaponBase w) => TacticalPicture.Ours(w) && w.isLaunched();

    private static bool Takes(WeaponBase w)
    {
        if (!Flying(w) || w._ap == null) return false;
        var target = w.CurrentIntendedTargetObject;
        return SalvoSelectRules.Takes(w._ap._isRetargetable, w.CanRetarget(), w is Missile m && m._onWire, target != null && w.CanRetargetTo(target));
    }

    private static ObjectBase Selected()
    {
        var picked = Globals._mainGameViewModel?.Map?.SelectedObject?.Value;
        return picked is Vehicle v ? v.Object : picked as ObjectBase;
    }

    // As a left click on its symbol.
    private static void Lead(WeaponBase w)
    {
        lead = w;
        settled = Now + Settle;
        foreach (var m in Symbols())
            if (ReferenceEquals(m.Unit.BaseObject, w)) { m.Selected = true; return; }
    }

    // ---- the order ----

    // The game's right-click with a weapon selected.
    internal static bool BeforeWeapon(WeaponBase weapon, GeoPosition position, object hit, ref bool __result)
    {
        if (stopped || group.Count < 2 || !group.Contains(weapon)) return true;
        try
        {
            if (hit is MapUnitViewModel m)
            {
                // Close to the target its symbol lies under the missiles' own.
                if (Own(m) != null) m = Contact(position);
                if (m == null) Tell("That is one of yours: nothing changed");
                else Order(w => { w.RetargetWeapon(m.Unit.BaseObject); return ReferenceEquals(w.CurrentIntendedTargetObject, m.Unit.BaseObject); }, false);
            }
            else if (hit is MapViewModel)
                Order(w =>
                {
                    // An interceptor on its way to an aircraft is not sent to the sea.
                    if (w._ap._targetType == Ammunition.Target.AAW) return false;
                    w.RetargetWeaponToGeoPosition(position);
                    var aim = w.AimPointGeoPosition;
                    return Math.Abs(aim._latitude - position._latitude) < 1e-6 && Math.Abs(aim._longitude - position._longitude) < 1e-6;
                }, true);
            __result = true;
            return false;
        }
        catch (Exception ex) { Stop(ex); return true; }
    }

    private static MapUnitViewModel Contact(GeoPosition position)
    {
        var map = overlay?.Map;
        if (map == null || !TacticalMapHost.ToView(map, position._latitude, position._longitude, out double x, out double y)) return null;
        return At(map, x, y, m => Own(m) == null && !(m.Unit.BaseObject is WeaponBase));
    }

    private static void Order(Func<WeaponBase, bool> give, bool point)
    {
        int took = 0, of = 0;
        foreach (var w in group.ToArray())
        {
            if (!Flying(w)) continue;
            of++;
            // One weapon's fault, perhaps another mod's, is not the others'.
            try { if (give(w)) took++; }
            catch (Exception ex) { if (!faultTold) { faultTold = true; Api.LogFailure("a weapon of a group did not take its new target", ex); } }
        }
        Tell(SalvoSelectRules.Ordered(took, of, point));
    }

    private static void Tell(string text) { note = text; noteUntil = Now + NoteFor; }

    // ---- every frame ----

    internal static void Tick(double now)
    {
        if (stopped) return;
        try
        {
            if (group.Count > 0) Keep(now);
            if (now >= noteUntil) note = null;
            if (dragged == null && group.Count == 0 && note == null) { overlay?.Show(false); return; }
            if (dragged != null && !ReferenceEquals(overlay?.Map, dragged)) { overlay?.Detach(); overlay = Overlay.Attach(dragged); }
            overlay?.Draw();
        }
        catch (Exception ex) { Stop(ex); }
    }

    private static void Keep(double now)
    {
        if (SeaPower.RollingReplay.RollingReplayManager.IsActive) { group.Clear(); lead = null; return; }
        bool lost = !Flying(lead);
        group.RemoveAll(w => !Flying(w));
        if (group.Count == 0) { lead = null; return; }
        if (Selected() is WeaponBase w && group.Contains(w)) { lead = w; return; }
        if (lost) Lead(group[0]);
        else if (now > settled) { group.Clear(); lead = null; note = null; }
    }

    // The Noesis side: only ever created in the game.
    private sealed class Overlay
    {
        private const float Mark = 26;
        internal MapControl.MapBase Map;
        private Noesis.Panel host;
        private Noesis.Canvas canvas;
        private Noesis.Rectangle box;
        private Noesis.TextBlock text;
        private readonly List<Noesis.Rectangle> marks = new List<Noesis.Rectangle>();
        private static Noesis.SolidColorBrush Ink(byte a, byte r, byte g, byte b) => new Noesis.SolidColorBrush(Noesis.Color.FromArgb(a, r, g, b));
        private readonly Noesis.Brush line = Ink(230, 255, 214, 102);

        internal static Overlay Attach(MapControl.MapBase map)
        {
            var o = new Overlay { Map = map, canvas = new Noesis.Canvas { IsHitTestVisible = false, Name = "MnoSalvoSelect" } };
            o.box = new Noesis.Rectangle { IsHitTestVisible = false, Stroke = o.line, StrokeThickness = 1, Fill = Ink(36, 255, 214, 102) };
            o.text = new Noesis.TextBlock { IsHitTestVisible = false, FontSize = 13, Foreground = o.line, StrokeThickness = 2.5f, Stroke = Ink(220, 10, 14, 20) };
            o.canvas.Children.Add(o.box);
            o.canvas.Children.Add(o.text);
            o.host = TacticalMapHost.Attach(map, o.canvas, false, "selecting several weapons", out _);
            return o.host == null ? null : o;
        }

        internal void Show(bool on) => ToolUi.Show(canvas, on);
        internal void Detach() { try { host.Children.Remove(canvas); } catch { } }

        private static void Put(Noesis.UIElement e, double x, double y) { Noesis.Canvas.SetLeft(e, (float)x); Noesis.Canvas.SetTop(e, (float)y); }

        internal void Draw()
        {
            Show(Map.IsVisible);
            if (!Map.IsVisible) return;
            var o = Map.TranslatePoint(new Noesis.Point(0, 0), canvas);
            double w = Map.ActualWidth, h = Map.ActualHeight;
            bool drawing = dragged != null && SalvoSelectRules.IsBox(x0, y0, x1, y1);
            ToolUi.Show(box, drawing);
            if (drawing)
            {
                Put(box, o.X + Math.Min(x0, x1), o.Y + Math.Min(y0, y1));
                box.Width = Math.Abs(x1 - x0); box.Height = Math.Abs(y1 - y0);
            }
            int n = 0;
            double right = double.NegativeInfinity, top = double.PositiveInfinity;
            if (group.Count > 0)
                foreach (var m in Symbols())
                {
                    if (!(m.Unit.BaseObject is WeaponBase one) || !group.Contains(one) || !Place(Map, m, out double x, out double y) || x < 0 || y < 0 || x > w || y > h) continue;
                    if (marks.Count == n)
                    {
                        var r = new Noesis.Rectangle { IsHitTestVisible = false, Width = Mark, Height = Mark, RadiusX = 4, RadiusY = 4, Stroke = line, StrokeThickness = 1.5f };
                        marks.Add(r);
                        canvas.Children.Add(r);
                    }
                    ToolUi.Show(marks[n], true);
                    Put(marks[n++], o.X + x - Mark / 2, o.Y + y - Mark / 2);
                    right = Math.Max(right, x); top = Math.Min(top, y);
                }
            for (int i = n; i < marks.Count; i++) ToolUi.Show(marks[i], false);
            string say = note ?? (group.Count > 0 ? SalvoSelectRules.Picked(group.Count, 0) : null);
            ToolUi.Show(text, say != null);
            if (say == null) return;
            ToolUi.Set(text, say);
            // Beside the group, or where the box ended when nothing is selected.
            if (n == 0) { right = x1; top = y1; }
            Put(text, o.X + Math.Max(4, Math.Min(right + Mark, w - text.ActualWidth - 8)), o.Y + Math.Max(4, Math.Min(top - Mark, h - 24)));
        }
    }
}
