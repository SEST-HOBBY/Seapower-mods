using System;
using System.Collections.Generic;
using System.Linq;

namespace Sest.RuntimeFixes;

// The other pages of the GCO map's F11 window (Overview, Forces, Service, Land
// war, Nuclear) in the look of the cost board (owner, 30 Dec 2026: "update this
// in the GCO menu to the new combat costs like in game"). A page still writes
// its report as rows; this file turns them into cards, headings that open and
// close, and rows with their value at the right. PageBoard.cs draws them. No
// game or interface types.
internal sealed class PageCard
{
    internal string Name, Value, Note;
    internal int Tone;         // 0 our side, 1 the enemy, 2 neither
}

internal enum PageLineKind { Group, Sub, Row, Strong, Text, Note, Choice }

internal sealed class PageLine
{
    internal PageLineKind Kind;
    internal string Key, Text, Value, Hint;
    internal bool Open;
    internal string[] Colours;
    internal Action<int> Step;
}

internal static class PageBoardRules
{
    // A longer last part is a sentence, not a value.
    internal const int ValueAtMost = 24;

    private static readonly string[] kept = { "USD", "GCO", "MNO", "DCM", "NATO" };

    // Turned: the headings the player opened or closed against their first state.
    internal static List<PageLine> Lines(IList<CostReportLine> rows, HashSet<string> turned)
    {
        var lines = new List<PageLine>();
        var keys = new HashSet<string>(StringComparer.Ordinal);
        bool section = false, open = true, sub = true;
        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            bool heading = row.Kind == CostLineKind.Section || row.Kind == CostLineKind.Help;
            bool group = row.Kind == CostLineKind.Mission && i + 1 < rows.Count && Holds(rows[i + 1].Kind);
            if (heading || group)
            {
                if (heading) { section = true; sub = true; }
                else if (section && !open) continue;
                var parts = Parts(row.Text);
                string key = (heading ? "s:" : "m:") + parts[0];
                while (!keys.Add(key)) key += "'";
                bool now = (row.Kind != CostLineKind.Help) != turned.Contains(key);
                if (heading) open = now; else sub = now;
                lines.Add(new PageLine { Kind = heading || !section ? PageLineKind.Group : PageLineKind.Sub, Key = key, Open = now, Text = heading ? Sentence(parts[0]) : parts[0],
                    Value = row.Value ?? string.Join("  |  ", parts.Skip(1).Select(p => heading ? Sentence(p) : p)), Hint = row.Hint ?? "Click to " + (now ? "close" : "open") + "." });
                continue;
            }
            if (row.Kind == CostLineKind.Mission || row.Kind == CostLineKind.Ribbon) sub = true;
            if (!open || !sub || row.Kind == CostLineKind.Spacer) continue;
            var line = new PageLine { Text = row.Text.Trim(), Value = row.Value ?? "", Hint = row.Hint };
            switch (row.Kind)
            {
                case CostLineKind.Choice:
                    int at = line.Text.IndexOf(": ", StringComparison.Ordinal);
                    line.Kind = PageLineKind.Choice; line.Step = row.Step;
                    if (at > 0) { line.Value = line.Text.Substring(at + 2); line.Text = line.Text.Substring(0, at); }
                    break;
                case CostLineKind.Mission:
                case CostLineKind.Ribbon:
                    line.Kind = PageLineKind.Strong; line.Colours = row.Colours;
                    if (row.Value == null) Split(line);
                    break;
                case CostLineKind.Item:
                case CostLineKind.Category:
                    line.Kind = PageLineKind.Row;
                    if (row.Value == null) Split(line);
                    break;
                case CostLineKind.Basis:
                case CostLineKind.Time:
                case CostLineKind.Breakdown:
                    line.Kind = PageLineKind.Note;
                    break;
                default:
                    line.Kind = PageLineKind.Text;
                    break;
            }
            lines.Add(line);
        }
        return lines;
    }

    // What stands under a heading, not beside it.
    private static bool Holds(CostLineKind next) => next == CostLineKind.Item || next == CostLineKind.Amount || next == CostLineKind.Body || next == CostLineKind.Choice;

    private static List<string> Parts(string text)
    {
        var parts = text.Split('|').Select(p => p.Trim()).Where(p => p.Length > 0).ToList();
        if (parts.Count == 0) parts.Add("");
        return parts;
    }

    // "Name | type | $1B": the last part goes to the right if it is short.
    private static void Split(PageLine line)
    {
        var parts = Parts(line.Text);
        string last = parts[parts.Count - 1];
        if (parts.Count < 2 || last.Length > ValueAtMost || last.EndsWith(".", StringComparison.Ordinal)) { line.Text = string.Join("  |  ", parts); return; }
        line.Value = last;
        line.Text = string.Join("  |  ", parts.Take(parts.Count - 1));
    }

    // A heading in capitals, as the cost board writes its own.
    internal static string Sentence(string text)
    {
        if (string.IsNullOrEmpty(text) || text.Any(char.IsLower) || !text.Any(char.IsLetter)) return text;
        string s = string.Join(" ", text.Split(' ').Select(w => Array.IndexOf(kept, w) >= 0 ? w : w.ToLowerInvariant()));
        return char.ToUpperInvariant(s[0]) + s.Substring(1);
    }
}
