using System;
using System.Collections.Generic;
using System.Linq;

namespace Sest.RuntimeFixes;

// One line of the GCO map's F11 window with something to choose or to press
// (owner, 2 Jan 2027: the menu "should be refined and also maybe limited in
// terms of what you can do and change"). One of:
//   Names    one of several: side by side, or a list with a search where there
//            are many. A name that cannot be had now says why (Off).
//   Buttons  what can be done about this line.
//   Locked   the value only, with a lock.
// PageBoard.cs draws it. No game or interface types.
internal sealed class PageChoice
{
    internal string Label, Value, Note;       // Note: smaller, under the label or the control
    internal IList<string> Names, More, Off;  // More: at the right of each name in a list
    internal int Now = -1;
    internal Action<int> Set;
    internal bool Long, Locked, Form;         // Long: a list however few; Form: the control under each other at one width
    internal readonly List<KeyValuePair<string, Action>> Buttons = new List<KeyValuePair<string, Action>>();
    internal int Main = -1;                   // the button that stands out

    internal const int SideBySide = 5, Letters = 46;
    internal bool List => Names != null && (Long || Names.Count > SideBySide || Names.Sum(n => n.Length) > Letters);
    internal const int SearchFrom = 9;        // this many names get a line to type in

    internal PageChoice Button(string text, Action press, bool main = false)
    {
        if (main) Main = Buttons.Count;
        Buttons.Add(new KeyValuePair<string, Action>(text, press));
        return this;
    }

    internal bool May(int i) => Off == null || i >= Off.Count || Off[i] == null;
    internal void Pick(int i) { if (i >= 0 && i < Names.Count && May(i)) Set(i); }

    // One step through what can be had, or the first button (the last one for
    // a step back): how a line is worked without a window.
    internal void Step(int by)
    {
        if (Locked) return;
        if (Names == null) { if (Buttons.Count > 0) { if (by > 0) Buttons[0].Value(); else if (Buttons.Count > 1) Buttons[Buttons.Count - 1].Value(); } return; }
        int n = Names.Count, at = Now < 0 ? by > 0 ? -1 : 0 : Now;
        for (int i = 0; i < n; i++) { at = ((at + by) % n + n) % n; if (May(at)) { Set(at); return; } }
    }

    // The names that hold every word typed, in their order.
    internal List<int> Found(string typed)
    {
        var words = (typed ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        return Enumerable.Range(0, Names.Count).Where(i => words.All(w => Has(Names[i], w) || More != null && Has(More[i], w))).ToList();
    }
    private static bool Has(string text, string word) => text != null && text.IndexOf(word, StringComparison.CurrentCultureIgnoreCase) >= 0;
}
