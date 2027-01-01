using System;
using System.Collections.Generic;

namespace Sest.RuntimeFixes;

// MNO's one box beside the cursor on a map (MapCursorRules.cs says why and
// where it stands). The tactical map's layers (sea ice, mission weather,
// storms) and the campaign map's satellites each offer a section instead of drawing a text of their own: its
// first line is the heading, the rest its detail. The box follows the mouse
// over the map (one PreviewMouseMove handler on the map for all of them),
// asks each layer for its text at that point, and stands clear of R.A.T.S.
// Topographic Map's cursor height box when that shows (MapReadouts.Topo).
// Topographic Map's handler is on the map's parent, so by the time this one
// runs (a tunnelling event reaches the map after its parent) its box is
// already where it will be drawn.
//
// The box is a Noesis Canvas of its own, last in the map's parent Panel, so
// it is over the map and every layer's drawing, and takes no mouse input.
// Its look follows the other boxes there (Topographic Map's readout, Dynamic
// Campaign Mod's weather readout): a dark panel, 12 px text, bold headings.
// Only ever created in the game (Noesis needs its native runtime); the
// managed tests check the rules and that no layer keeps a cursor text of its
// own.
internal sealed class MapCursorNotes
{
    // A section's text for a point of the map, in the map's own view
    // coordinates; null where the layer has nothing to say.
    internal delegate string Source(double x, double y);

    internal const string CanvasName = "SEST_CursorNotes";
    private static readonly List<MapCursorNotes> all = new List<MapCursorNotes>();
    private static bool attachLogged, clearLogged, failureLogged;

    // Heading colours by section (MapCursorRules.Ice, Weather, Storm, Space): the
    // layers' own, as their texts had them.
    private static readonly byte[][] Headings = { new byte[] { 225, 245, 255 }, new byte[] { 230, 240, 255 }, new byte[] { 240, 240, 240 }, new byte[] { 255, 255, 255 } };

    internal readonly Noesis.FrameworkElement Map;
    private readonly Noesis.Panel host;
    private readonly Noesis.Canvas canvas;
    private readonly Noesis.Border box;
    private readonly Noesis.StackPanel[] sections = new Noesis.StackPanel[MapCursorRules.Slots];
    private readonly Noesis.TextBlock[] heads = new Noesis.TextBlock[MapCursorRules.Slots];
    private readonly Noesis.TextBlock[] bodies = new Noesis.TextBlock[MapCursorRules.Slots];
    private readonly Source[] sources = new Source[MapCursorRules.Slots];
    private readonly Noesis.MouseEventHandler moved, left;
    private readonly Noesis.SizeChangedEventHandler sized;
    private Noesis.Point at;
    private bool over, attached;
    private int lines, shown;

    // A layer's section (MapCursorRules.Ice, Weather, Storm or Space) in the box of
    // this map, which is made on first use. Null when the map is in no Panel
    // to draw in, or the box could not be made (one log line): the layer then
    // has no cursor text, its drawing is not touched.
    internal static MapCursorNotes Offer(Noesis.FrameworkElement map, int slot, Source text)
    {
        if (map == null) return null;
        try
        {
            MapCursorNotes notes = null;
            foreach (MapCursorNotes known in all)
                if (ReferenceEquals(known.Map, map)) { notes = known; break; }
            if (notes == null)
            {
                if (!(Noesis.VisualTreeHelper.GetParent(map) is Noesis.Panel parent)) return null;
                notes = new MapCursorNotes(map, parent);
                all.Add(notes);
                if (!attachLogged)
                {
                    attachLogged = true;
                    Api.Log("map cursor notes: the sea ice, mission weather and storm layers share one box beside the cursor on the tactical map (in " + parent.GetType().Name + ")");
                }
            }
            notes.sources[slot] = text;
            return notes;
        }
        catch (Exception error)
        {
            if (!failureLogged)
            {
                failureLogged = true;
                Api.LogFailure("map cursor notes: no box beside the cursor on this map; the layers draw as before, without their cursor text", error);
            }
            return null;
        }
    }

    private MapCursorNotes(Noesis.FrameworkElement map, Noesis.Panel parent)
    {
        Map = map;
        host = parent;
        canvas = new Noesis.Canvas { IsHitTestVisible = false, Name = CanvasName };
        var stack = new Noesis.StackPanel { Orientation = Noesis.Orientation.Vertical };
        for (int i = 0; i < MapCursorRules.Slots; i++)
        {
            byte[] c = Headings[i];
            heads[i] = new Noesis.TextBlock
            {
                Foreground = new Noesis.SolidColorBrush(Noesis.Color.FromArgb(255, c[0], c[1], c[2])), FontSize = 12, FontWeight = Noesis.FontWeights.Bold, IsHitTestVisible = false
            };
            bodies[i] = new Noesis.TextBlock
            {
                Foreground = new Noesis.SolidColorBrush(Noesis.Color.FromArgb(255, 205, 212, 220)), FontSize = 12, IsHitTestVisible = false
            };
            sections[i] = new Noesis.StackPanel { Orientation = Noesis.Orientation.Vertical, Visibility = Noesis.Visibility.Collapsed };
            sections[i].Children.Add(heads[i]);
            sections[i].Children.Add(bodies[i]);
            stack.Children.Add(sections[i]);
        }
        box = new Noesis.Border
        {
            Background = new Noesis.SolidColorBrush(Noesis.Color.FromArgb(215, 16, 20, 24)), CornerRadius = new Noesis.CornerRadius(3f),
            Padding = new Noesis.Thickness(6f, 3f, 6f, 3f), Child = stack, IsHitTestVisible = false, Visibility = Noesis.Visibility.Collapsed
        };
        canvas.Children.Add(box);
        moved = OnMove;
        left = (s, e) => { over = false; Set(box, false); };
        // Drawn at another size than it was placed by: placed again.
        sized = (s, e) =>
        {
            try { if (attached && over && box.Visibility == Noesis.Visibility.Visible) Place(); }
            catch (Exception error) { Failed(error); }
        };
        host.Children.Add(canvas);
        Map.PreviewMouseMove += moved;
        Map.MouseLeave += left;
        box.SizeChanged += sized;
        attached = true;
    }

    // The layer is gone from this map; the box goes with the last of them.
    internal void Withdraw(int slot)
    {
        sources[slot] = null;
        foreach (Source source in sources)
            if (source != null) { Refresh(); return; }
        all.Remove(this);
        over = false;
        if (!attached) return;
        attached = false;
        try { Map.PreviewMouseMove -= moved; Map.MouseLeave -= left; box.SizeChanged -= sized; } catch { }
        try { host.Children.Remove(canvas); } catch { }
    }

    // A layer was switched off or lost what it drew: its section goes now,
    // not at the next move of the mouse.
    internal void Refresh()
    {
        if (!attached) return;
        try { Update(); }
        catch (Exception error) { Failed(error); }
    }

    private void OnMove(object sender, Noesis.MouseEventArgs e)
    {
        try
        {
            at = e.GetPosition(Map);
            over = true;
            Update();
        }
        catch (Exception error) { Failed(error); }
    }

    private void Failed(Exception error)
    {
        try { Set(box, false); } catch { }
        if (failureLogged) return;
        failureLogged = true;
        Api.LogFailure("map cursor notes: the box beside the cursor could not be drawn this time", error);
    }

    private static void Set(Noesis.UIElement element, bool visible)
    {
        Noesis.Visibility v = visible ? Noesis.Visibility.Visible : Noesis.Visibility.Collapsed;
        if (element.Visibility != v) element.Visibility = v;
    }

    private void Update()
    {
        bool any = false;
        lines = shown = 0;
        for (int i = 0; i < sources.Length; i++)
        {
            string text = null;
            if (over && sources[i] != null)
            {
                try { text = sources[i](at.X, at.Y); }
                catch { text = null; }
            }
            if (string.IsNullOrEmpty(text)) { Set(sections[i], false); continue; }
            MapCursorRules.Split(text, out string head, out string body);
            if (heads[i].Text != head) heads[i].Text = head;
            if (body != null && bodies[i].Text != body) bodies[i].Text = body;
            Set(bodies[i], body != null);
            var margin = new Noesis.Thickness(0f, any ? (float)MapCursorRules.SectionGap : 0f, 0f, 0f);
            if (sections[i].Margin != margin) sections[i].Margin = margin;
            Set(sections[i], true);
            any = true;
            lines += MapCursorRules.Lines(text);
            shown++;
        }
        Set(box, any);
        if (any) Place();
    }

    // Measured now, with this move's texts (as Dynamic Campaign Mod measures
    // its own readouts before it places them), so the box is placed by the
    // size it will be drawn at; by its lines where that gives nothing.
    private void Place()
    {
        double width = 0, height = 0;
        try
        {
            box.Measure(new Noesis.Size(float.PositiveInfinity, float.PositiveInfinity));
            Noesis.Size wanted = box.DesiredSize;
            width = wanted.Width; height = wanted.Height;
        }
        catch { width = height = 0; }
        if (!(width > 0) || double.IsInfinity(width)) width = box.ActualWidth;
        if (!(height > 0) || double.IsInfinity(height)) height = Math.Max(box.ActualHeight, MapCursorRules.EstimateHeight(lines, shown));
        bool other = MapReadouts.Topo(Map, out double otherTop, out double otherBottom);
        if (other && !clearLogged)
        {
            clearLogged = true;
            Api.Log("map cursor notes: R.A.T.S. Topographic Map's cursor height box is showing; MNO's box stands clear of it");
        }
        double top = MapCursorRules.Vertical(at.Y, height, Map.ActualHeight, MapCursorRules.Above, MapCursorRules.Below, true, other, otherTop, otherBottom);
        double leftEdge = MapCursorRules.Left(at.X, width, Map.ActualWidth);
        Noesis.Point place = Map.TranslatePoint(new Noesis.Point((float)leftEdge, (float)top), canvas);
        Noesis.Canvas.SetLeft(box, place.X);
        Noesis.Canvas.SetTop(box, place.Y);
    }
}
