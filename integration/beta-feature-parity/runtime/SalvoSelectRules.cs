using System;

namespace Sest.RuntimeFixes;

// The arithmetic and the words of SalvoSelect.cs; no game types.
internal static class SalvoSelectRules
{
    // Less than this many pixels between press and release is a click, not a box.
    internal const double Slack = 6;
    // How near the pointer a symbol has to be to count as pointed at.
    internal const double Near = 16;

    internal static bool IsBox(double x0, double y0, double x1, double y1) => Math.Max(Math.Abs(x1 - x0), Math.Abs(y1 - y0)) >= Slack;

    internal static bool Inside(double x, double y, double x0, double y0, double x1, double y1) =>
        x >= Math.Min(x0, x1) && x <= Math.Max(x0, x1) && y >= Math.Min(y0, y1) && y <= Math.Max(y0, y1);

    // The game's own answer decides; a weapon that may not be retargeted at all never joins.
    internal static bool Takes(bool retargetable, bool can, bool onWire, bool canAgain) => retargetable && (can || onWire || canAgain);

    internal static string Count(int n) => n == 1 ? "1 weapon" : n + " weapons";

    internal static string Picked(int picked, int cannot)
    {
        if (picked == 0) return cannot == 0 ? "None of your weapons in flight there" : cannot == 1 ? "That weapon can't take a new target" : "Those " + cannot + " weapons can't take a new target";
        return Count(picked) + " selected" + (cannot > 0 ? " (" + cannot + " more can't be retargeted)" : "") + ": right-click a target";
    }

    internal static string Ordered(int took, int of, bool point)
    {
        string where = point ? "sent to that point" : "sent to the new target";
        return took == of ? Count(of) + " " + where : took == 0 ? "None of the " + of + " could be " + where : took + " of " + of + " " + where;
    }
}
