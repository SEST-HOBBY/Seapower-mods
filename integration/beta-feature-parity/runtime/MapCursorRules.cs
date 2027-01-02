using System;

namespace Sest.RuntimeFixes;

// Where the text beside the map cursor goes (owner, 23 Dec 2026, a GCO
// battle: "ui overlapping"; R.A.T.S. Topographic Map's depth box lay on MNO's
// storm text, the ice text just above them). Until then every layer put its
// own text at its own fixed spot beside the cursor: the sea ice and the
// mission weather both 40 px above it (on each other where a mission has
// both), the storms 12 px below it, where Topographic Map's cursor height box
// (20 px below) and, on the campaign map, Dynamic Campaign Mod's weather box
// (16 px below) are too.
//
// Now there is one rule for all of them, and no Noesis or Unity in it:
// - MNO's layers share one box (MapCursorNotes), one section each in the
//   order of Slots, so they cannot lie on each other;
// - a box stands above or below the cursor, never across it, and never
//   nearer than Clear to the other box at that cursor (Vertical): beside the
//   cursor on the side the other box leaves free, else beyond the other box;
// - without another box MNO's notes stand above the cursor, where the ice
//   text always stood, so they do not jump when Topographic Map's readout is
//   switched on or off.
// The other box is read where it is (MapReadouts), never predicted: a later
// Topographic Map that puts its box elsewhere is still kept clear of.
internal static class MapCursorRules
{
    // The sections of MNO's box, top to bottom.
    internal const int Ice = 0, Weather = 1, Storm = 2, Space = 3, Slots = 4;

    // Pixels. Beside, BesideLeft, Above and Below are Topographic Map's own
    // distances from the cursor, so the two boxes line up; Clear is the gap
    // Dynamic Campaign Mod keeps between its own readouts.
    internal const double Beside = 18, BesideLeft = 12, Above = 12, Below = 20, Clear = 4, Edge = 4;

    // Before a box has been drawn once its height is not known: Topographic
    // Map's readout is taken as its tallest (three lines), MNO's own by its
    // lines (a 12 px line of the game's font is about 17 px high; counted
    // short, so the box is never placed further from the cursor than it
    // will be).
    internal const double UnknownHeight = 62, LineHeight = 16, BoxPadding = 6, SectionGap = 3;

    // MNO's box by its texts, until it has been measured.
    internal static double EstimateHeight(int lines, int sections) =>
        lines <= 0 ? 0 : lines * LineHeight + Math.Max(0, sections - 1) * SectionGap + BoxPadding;

    internal static int Lines(string text)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        int lines = 1;
        foreach (char c in text) if (c == '\n') lines++;
        return lines;
    }

    // A section's text: its first line is the heading, the rest its detail
    // (null when there is none).
    internal static void Split(string text, out string head, out string body)
    {
        text = text ?? "";
        int cut = text.IndexOf('\n');
        head = (cut < 0 ? text : text.Substring(0, cut)).TrimEnd('\r');
        body = cut < 0 ? null : text.Substring(cut + 1);
        if (body != null && body.Trim().Length == 0) body = null;
    }

    internal static bool Fits(double top, double height, double viewHeight) => top >= Edge && top + height <= viewHeight - Edge;

    private static double Overflow(double top, double height, double viewHeight) =>
        Math.Max(0, Edge - top) + Math.Max(0, top + height - (viewHeight - Edge));

    // The top edge of a box `height` high at a cursor at `y` in a view
    // `viewHeight` high. `above` and `below` are the box's own distances from
    // the cursor (its bottom edge above it, its top edge below it).
    // With another box at the same cursor (`other`, from otherTop to
    // otherBottom; below the cursor when its middle is): beside the cursor on
    // the free side, else beyond the other box; never closer to it than Clear.
    // Without one: above the cursor when `preferAbove`, else below; the other
    // side when it does not fit. When nothing fits the view, the choice that
    // sticks out least.
    internal static double Vertical(double y, double height, double viewHeight, double above, double below, bool preferAbove,
        bool other, double otherTop, double otherBottom)
    {
        double first, second;
        if (!other)
        {
            double up = y - above - height, down = y + below;
            first = preferAbove ? up : down;
            second = preferAbove ? down : up;
        }
        else if (otherTop + otherBottom >= 2 * y)
        {
            first = Math.Min(y - above, otherTop - Clear) - height;
            second = otherBottom + Clear;
        }
        else
        {
            first = Math.Max(y + below, otherBottom + Clear);
            second = otherTop - Clear - height;
        }
        if (Fits(first, height, viewHeight)) return first;
        if (Fits(second, height, viewHeight)) return second;
        return Overflow(second, height, viewHeight) < Overflow(first, height, viewHeight) ? second : first;
    }

    // The left edge: right of the cursor, left of it when the box would leave
    // the view there and fits on the left.
    internal static double Left(double x, double width, double viewWidth)
    {
        double right = x + Beside, left = x - BesideLeft - width;
        return right + width > viewWidth - Edge && left >= Edge ? left : right;
    }

    // For a box that is placed by its distance from the cursor (Dynamic
    // Campaign Mod's: an alignment and a margin about the cursor's place):
    // true with the distance of its bottom edge above the cursor, false with
    // the distance of its top edge below it.
    internal static bool AboveCursor(double y, double top, double height, out double distance)
    {
        bool up = top + height / 2 < y;
        distance = Math.Max(0, up ? y - (top + height) : top - y);
        return up;
    }
}
