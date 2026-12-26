using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;

namespace Sest.RuntimeFixes;

// Three windows of Dynamic Campaign Mod 1.0.7 as Expanded Ground Forces 2.7.1
// leaves them (Workshop 3847479552, made for an earlier version). Text in, text
// out: null means the window needs nothing. A window that has none of the
// faults, because the add-on is absent or has been updated, is never changed.
internal static class GroundOrderLineRules
{
    internal const string Shipyard = "ShipyardWindow.xaml", Orders = "StandingOrders.xaml", Bar = "StrategyBar.xaml";
    internal const string DivisionsButton = "MnoGroundDivisions";
    private const string Manager = "EgbDivisionManager", Icons = "EgbNatoIcons";

    internal static bool Knows(string file) => file == Shipyard || file == Orders || file == Bar;

    internal static string Repair(string file, string xaml)
    {
        if (xaml == null) return null;
        if (file == Shipyard) return xaml.Contains(Manager) ? OrderLine(xaml) : null;
        if (file == Orders) return xaml.Contains(Icons) ? IconsNote(xaml) : null;
        return file == Bar ? DivisionsRow(xaml) : null;
    }

    // The add-on puts its division manager button after the order line's grid.
    // In 1.0.7 that grid is all a border holds, and a border shows its last
    // child only: points, text and the Request button were gone. Both go into
    // one panel, the button under the line, so nothing moves while it is hidden.
    private static string OrderLine(string xaml)
    {
        var all = Read(xaml);
        var button = all.FirstOrDefault(e => e.Name == Manager);
        if (button?.Parent?.Kind != "Border") return null;
        var children = all.Where(e => e.Parent == button.Parent && !e.Kind.Contains(".")).ToList();
        if (children.Count != 2 || children[1] != button) return null;
        int line = children[0].Start, from = button.Start;
        int close = xaml.IndexOf("</Button>", from, StringComparison.Ordinal);
        if (close < 0) return null;
        int to = close + "</Button>".Length;
        string moved = xaml.Substring(from, to - from).Replace("<Button ", "<Button DockPanel.Dock=\"Bottom\" ");
        return xaml.Substring(0, line) + "<DockPanel>" + moved + xaml.Substring(line, from - line) + "</DockPanel>" + xaml.Substring(to);
    }

    // The note under the add-on's "NATO icons" box asks for a style that 1.0.7
    // no longer has. The window has another one for the same kind of note.
    private static string IconsNote(string xaml)
    {
        const string gone = "Style=\"{StaticResource Hint}\"";
        if (!xaml.Contains(gone) || xaml.Contains("x:Key=\"Hint\"") || !xaml.Contains("x:Key=\"About\"")) return null;
        return xaml.Replace(gone, "Style=\"{StaticResource About}\"");
    }

    // The add-on looks for the headings of the old left bar to place its "Your
    // divisions" button. 1.0.7's bar has rows of icons and no headings. The row
    // goes under Fronts; GroundOrderLine.cs connects it.
    private static string DivisionsRow(string xaml)
    {
        if (xaml.Contains(DivisionsButton) || !xaml.Contains("x:Key=\"BarRow\"") || !xaml.Contains("x:Key=\"Glyph\"")) return null;
        var fronts = Read(xaml).FirstOrDefault(e => e.Kind == "ToggleButton" && e.Tag == "Fronts");
        if (fronts?.Parent?.Kind != "StackPanel") return null;
        int close = xaml.IndexOf("</ToggleButton>", fronts.Start, StringComparison.Ordinal);
        if (close < 0) return null;
        return xaml.Insert(close + "</ToggleButton>".Length,
            "\n<ToggleButton x:Name=\"" + DivisionsButton + "\" Focusable=\"False\" Style=\"{StaticResource BarRow}\" Tag=\"Divisions\">" +
            "<ToggleButton.ToolTip><StackPanel><TextBlock Text=\"Your divisions\" Style=\"{StaticResource TipName}\"/>" +
            "<TextBlock Text=\"The divisions you command, and orders to send them.\" Style=\"{StaticResource TipLine}\"/></StackPanel></ToggleButton.ToolTip>" +
            "<Grid><Path Style=\"{StaticResource Glyph}\" Data=\"M 3,6 L 19,6 L 19,18 L 3,18 Z M 3,6 L 19,18 M 19,6 L 3,18\"/></Grid></ToggleButton>");
    }

    private sealed class Element
    {
        internal string Kind, Name, Tag;
        internal int Start;
        internal Element Parent;
    }

    private static readonly char[] LineEnds = { '\r', '\n' };

    // The elements in the order of the text, each with where its "<" stands.
    private static List<Element> Read(string xaml)
    {
        var all = new List<Element>();
        var open = new Stack<Element>();
        int line = 1, from = 0;
        using (var reader = XmlReader.Create(new StringReader(xaml)))
        {
            var at = (IXmlLineInfo)reader;
            while (reader.Read())
            {
                if (reader.NodeType == XmlNodeType.EndElement) { open.Pop(); continue; }
                if (reader.NodeType != XmlNodeType.Element) continue;
                for (; line < at.LineNumber; line++)
                {
                    from = xaml.IndexOfAny(LineEnds, from);
                    from += xaml[from] == '\r' && from + 1 < xaml.Length && xaml[from + 1] == '\n' ? 2 : 1;
                }
                var e = new Element
                {
                    Kind = reader.LocalName, Start = from + at.LinePosition - 2, Parent = open.Count == 0 ? null : open.Peek(),
                    Name = reader.GetAttribute("x:Name") ?? reader.GetAttribute("Name"), Tag = reader.GetAttribute("Tag")
                };
                if (e.Start < 0 || xaml[e.Start] != '<') throw new InvalidDataException("the start of " + e.Kind + " was not found");
                all.Add(e);
                if (!reader.IsEmptyElement) open.Push(e);
            }
        }
        return all;
    }
}
