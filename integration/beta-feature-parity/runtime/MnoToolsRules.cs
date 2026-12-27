using System;
using System.Collections.Generic;

namespace Sest.RuntimeFixes;

// The switches and keys of MNO's own tools (no game types).
internal static class MnoToolsRules
{
    // 0 off; 1 on, but standing aside while the mod it can take the place of runs; 2 on beside it.
    internal static bool On(string option, bool otherRuns) => option == "2" || option != "0" && !otherRuns;

    internal sealed class Chord { internal bool Ctrl, Shift, Alt; internal string Key; }

    // "Ctrl+F6", "Shift+Alt+K"; null for "none" and for what is no key.
    internal static Chord Parse(string text, Func<string, bool> isKey)
    {
        var c = new Chord();
        foreach (string raw in (text ?? "").Split('+'))
        {
            string p = raw.Trim();
            switch (p.ToLowerInvariant())
            {
                case "ctrl": case "control": c.Ctrl = true; break;
                case "shift": c.Shift = true; break;
                case "alt": c.Alt = true; break;
                default:
                    if (c.Key != null || p.Length == 0 || !isKey(p)) return null;
                    c.Key = p;
                    break;
            }
        }
        return c.Key == null ? null : c;
    }

    internal static string Text(Chord c) => (c.Ctrl ? "Ctrl+" : "") + (c.Alt ? "Alt+" : "") + (c.Shift ? "Shift+" : "") + c.Key;

    internal static string Hint(string contacts, string strike)
    {
        var o = new List<string>();
        if (contacts != null) o.Add(contacts + " opens the contacts window");
        if (strike != null) o.Add(strike + " the strike planner");
        return o.Count == 0 ? null : "MNO: " + string.Join(", ", o) + ".";
    }
}
