// What the F11 window of the GCO map would show, read without a window: the
// lines of a page, and for each line with something to choose or to press
// (PageChoice) its value, a step of it, and its buttons by their words.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

internal sealed class PageView
{
    private const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    private readonly Assembly rt;
    internal readonly List<string> Lines = new List<string>();
    internal readonly Dictionary<string, Action<int>> Steps = new Dictionary<string, Action<int>>();
    internal readonly Dictionary<string, string> Values = new Dictionary<string, string>();
    internal readonly Dictionary<string, Action> Buttons = new Dictionary<string, Action>(); // "line: button"
    internal readonly List<KeyValuePair<string, Action<int>>> Rows = new List<KeyValuePair<string, Action<int>>>();
    internal readonly HashSet<string> Locked = new HashSet<string>();
    internal Action Changed = () => { };

    internal PageView(Assembly rt) { this.rt = rt; }
    private Type R(string name) => rt.GetType("Sest.RuntimeFixes." + name, true);
    private static object Get(object of, string name) => of.GetType().GetField(name, All).GetValue(of);

    internal static object Call(Type t, string name, params object[] with) { try { return t.GetMethod(name, All).Invoke(null, with); } catch (TargetInvocationException ex) { System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(ex.InnerException).Throw(); throw; } }

    internal void Clear() { Lines.Clear(); Steps.Clear(); Values.Clear(); Buttons.Clear(); Rows.Clear(); Locked.Clear(); }

    // One view, drawn by draw and added to what was read before.
    internal void Add(Action<object> draw)
    {
        object view = Activator.CreateInstance(R("CampaignCosts").GetNestedType("CostView", All), true);
        view.GetType().GetField("Changed", All).SetValue(view, (Action)(() => Changed()));
        draw(view);
        foreach (object card in (IEnumerable)Get(view, "Cards")) { string t = "[" + Get(card, "Name") + ": " + Get(card, "Value") + " (" + Get(card, "Note") + ")]"; Lines.Add(t); Rows.Add(new KeyValuePair<string, Action<int>>(t, null)); }
        foreach (object row in (IEnumerable)Get(view, "DetailRows"))
        {
            object c = Get(row, "Choice");
            string whole = (string)row.GetType().GetProperty("Whole", All).GetValue(row, null);
            if (c == null) { Lines.Add(whole); bool head = Get(row, "Kind").ToString() == "Section"; Rows.Add(new KeyValuePair<string, Action<int>>((head ? "== " : "   ") + whole, null)); continue; }
            Choice(c);
        }
    }
    internal void Choice(object c)
    {
        var buttons = (List<KeyValuePair<string, Action>>)Get(c, "Buttons");
        string label = (string)Get(c, "Label"), value = (string)Get(c, "Value") ?? "";
        if (label == "") label = buttons[0].Key;
        string key = label; while (Values.ContainsKey(key)) key += "'";
        Action<int> step = by => { try { c.GetType().GetMethod("Step", All).Invoke(c, new object[] { by }); } catch (TargetInvocationException ex) { throw ex.InnerException; } };
        Values[key] = value;
        if ((bool)Get(c, "Locked")) Locked.Add(key); else Steps[key] = step;
        foreach (var b in buttons) Buttons[key + ": " + b.Key] = b.Value;
        Rows.Add(new KeyValuePair<string, Action<int>>(" > " + label + ": " + value, step));
        if (Get(c, "Note") is string note) { Lines.Add(note); Rows.Add(new KeyValuePair<string, Action<int>>("   " + note, null)); }
    }
    internal void Orders(IEnumerable orders)
    {
        foreach (object o in orders)
        {
            Lines.Add("# " + Get(o, "Title") + " | " + Get(o, "Note") + " | " + Get(o, "Lock")); Rows.Add(new KeyValuePair<string, Action<int>>("== " + ((string)Get(o, "Title")).ToUpperInvariant(), null));
            if (Get(o, "Draw") is Delegate draw) Add(v => draw.DynamicInvoke(v));
        }
    }
    internal void Said() { if (R("PageOrders").GetProperty("Said", All).GetValue(null, null) is string said) { Lines.Add(said); Rows.Add(new KeyValuePair<string, Action<int>>("   " + said, null)); } }
}
