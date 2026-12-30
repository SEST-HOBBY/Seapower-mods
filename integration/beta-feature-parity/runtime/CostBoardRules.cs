using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Sest.RuntimeFixes;

// The F11 cost window as a board to click on (owner, 27 Dec 2026: "a fairly
// intuitive and interactive menu", scrolling like the Formation Manager).
// This file decides which lines it shows, in which order and with which
// words; CostBoard.cs draws them. No game or interface types.
internal enum CostGroup { Weapons, Ships, Aircraft, Land, Stores }

internal enum CostSort { Name, Count, Each, Total }

internal sealed class CostEntry
{
    internal CostGroup Group;
    internal string Reference, Name, Source;
    internal long Count;
    internal decimal? Each;
    internal decimal? Total => Each.HasValue ? Each.Value * Count : (decimal?)null;
}

internal sealed class CostSideSheet
{
    internal string Side;
    internal string Campaign, CampaignHint;    // the whole campaign with this mission; null outside one
    internal readonly CombatAmount[] Amounts = Enumerable.Range(0, CostBoardRules.Groups).Select(i => new CombatAmount()).ToArray();
    internal readonly List<CostEntry> Entries = new List<CostEntry>();
    internal CombatAmount Total => CombatAmount.Sum(Amounts);
}

// One battle: the current one, or one that is over.
internal sealed class CostSheet
{
    internal string Key, Title, When;
    internal readonly List<CostSideSheet> Sides = new List<CostSideSheet>();
    internal CostSideSheet Side(string name) => Sides.FirstOrDefault(s => s.Side == name);
}

internal sealed class CostBoardSettings
{
    internal string Side = "";                 // "" = both
    internal int Hidden;                       // a bit for each CostGroup left out
    internal CostSort Sort = CostSort.Total;
    internal bool Descending = true;
    internal bool Together;                    // a campaign's battles added up
    // Lines the player opened or closed against their first state.
    internal readonly HashSet<string> Turned = new HashSet<string>(StringComparer.Ordinal);

    internal bool Shows(CostGroup g) => (Hidden & (1 << (int)g)) == 0;

    // A click on the column in use turns the order round; another column starts
    // with its natural order: names from A, numbers from the largest.
    internal void By(CostSort sort)
    {
        Descending = sort == Sort ? !Descending : sort != CostSort.Name;
        Sort = sort;
    }

    internal void Turn(string key) { if (!Turned.Remove(key)) Turned.Add(key); }
    internal void Only(string side) => Side = Side == side ? "" : side;

    internal string Encode() => string.Join("|", "1", Side, Hidden.ToString(CultureInfo.InvariantCulture), Sort, Descending ? "1" : "0", Together ? "1" : "0");

    internal static CostBoardSettings Parse(string text)
    {
        var s = new CostBoardSettings();
        string[] p = (text ?? "").Trim().Split('|');
        if (p.Length != 6 || p[0] != "1" || !int.TryParse(p[2], NumberStyles.None, CultureInfo.InvariantCulture, out int hidden) || !Enum.TryParse(p[3], out CostSort sort) || !Enum.IsDefined(typeof(CostSort), sort)) return s;
        if (p[1] == "Player" || p[1] == "Enemy") s.Side = p[1];
        s.Hidden = hidden & ((1 << CostBoardRules.Groups) - 1);
        if (s.Hidden == (1 << CostBoardRules.Groups) - 1) s.Hidden = 0;
        s.Sort = sort; s.Descending = p[4] == "1"; s.Together = p[5] == "1";
        return s;
    }
}

internal enum CostBoardLineKind { Battle, Group, Row, Note }

internal sealed class CostBoardLine
{
    internal CostBoardLineKind Kind;
    internal string Key, Text, Count, Each, Total, Hint, Side;
    internal CostGroup Group;
    internal bool Open;
    internal float Share;      // of the dearest row in its group, 0 to 1
}

internal static class CostBoardRules
{
    internal const int Groups = 5;
    internal const int RowsAtMost = 150;       // in one group; the rest is one line
    internal static readonly string[] Names = { "Weapons", "Ships", "Aircraft", "Land units", "Stores" };
    internal static readonly string[] Titles = { "Weapons fired", "Ships lost", "Aircraft lost", "Land units lost", "Stores lost aboard" };
    internal static readonly string[] Colours = { "#D8A03A", "#5B9BD5", "#63B9A8", "#A3B565", "#A58AC7" };

    internal static string SideName(string side) => side == "Player" ? "Your side" : side;

    // Several battles as one: the same thing in two of them is one line.
    internal static CostSheet Add(IEnumerable<CostSheet> sheets)
    {
        var all = new CostSheet { Key = "all", Title = "All battles" };
        foreach (var sheet in sheets)
            foreach (var side in sheet.Sides)
            {
                var into = all.Side(side.Side);
                if (into == null) all.Sides.Add(into = new CostSideSheet { Side = side.Side });
                for (int i = 0; i < Groups; i++) into.Amounts[i].Merge(side.Amounts[i]);
                foreach (var e in side.Entries)
                {
                    var had = into.Entries.FirstOrDefault(x => x.Group == e.Group && x.Reference == e.Reference && x.Each == e.Each);
                    if (had != null) had.Count += e.Count;
                    else into.Entries.Add(new CostEntry { Group = e.Group, Reference = e.Reference, Name = e.Name, Source = e.Source, Count = e.Count, Each = e.Each });
                }
            }
        return all;
    }

    internal static List<CostEntry> Sorted(IEnumerable<CostEntry> entries, CostSort by, bool descending)
    {
        var list = entries.ToList();
        list.Sort((a, b) =>
        {
            int n;
            if (by == CostSort.Name) n = 0;
            else if (by == CostSort.Count) n = a.Count.CompareTo(b.Count);
            else
            {
                // Without a price, always last.
                decimal? x = by == CostSort.Each ? a.Each : a.Total, y = by == CostSort.Each ? b.Each : b.Total;
                if (x.HasValue != y.HasValue) return x.HasValue ? -1 : 1;
                n = x.HasValue ? x.Value.CompareTo(y.Value) : 0;
            }
            if (n != 0) return descending ? -n : n;
            n = string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
            if (n == 0) n = string.CompareOrdinal(a.Reference, b.Reference);
            return by == CostSort.Name && descending ? -n : n;
        });
        return list;
    }

    internal static string Exact(decimal? v) => v.HasValue ? "$" + v.Value.ToString("#,0.##", CultureInfo.InvariantCulture) : "no price";
    internal static string Money(decimal? v) => v.HasValue ? CombatAmount.Money(v.Value) : "?";

    // The full window's list: every group starts open, and a campaign with its
    // latest battle open. The compact panel has no list (Glance).
    internal static List<CostBoardLine> Lines(IList<CostSheet> sheets, CostBoardSettings s)
    {
        var lines = new List<CostBoardLine>();
        bool battles = sheets.Count > 0 && sheets[0].Key != "live" && !s.Together;
        IEnumerable<CostSheet> shown = s.Together && sheets.Count > 1 ? new[] { Add(sheets) } : sheets;
        if (sheets.Count == 0)
            lines.Add(new CostBoardLine { Kind = CostBoardLineKind.Note, Key = "n:none", Text = "No battle fought yet. After each battle, everything fired and lost on both sides is listed here with its price." });
        int at = 0;
        foreach (var sheet in shown)
        {
            if (battles)
            {
                string key = "b:" + sheet.Key;
                bool open = (at++ == 0) != s.Turned.Contains(key);
                lines.Add(new CostBoardLine { Kind = CostBoardLineKind.Battle, Key = key, Text = sheet.Title, Each = sheet.When, Open = open,
                    Total = string.Join("  |  ", sheet.Sides.Where(x => s.Side.Length == 0 || x.Side == s.Side).Select(x => SideName(x.Side) + " " + x.Total.Text)),
                    Hint = "Click to " + (open ? "close" : "open") + " this battle" });
                if (!open) continue;
            }
            int before = lines.Count;
            foreach (var side in sheet.Sides)
            {
                if (s.Side.Length > 0 && side.Side != s.Side) continue;
                for (int i = 0; i < Groups; i++)
                {
                    var group = (CostGroup)i;
                    var amount = side.Amounts[i];
                    if (!s.Shows(group) || amount.Count == 0 && !amount.Incomplete) continue;
                    string key = "g:" + sheet.Key + ":" + side.Side + ":" + i;
                    bool open = !s.Turned.Contains(key);
                    lines.Add(new CostBoardLine { Kind = CostBoardLineKind.Group, Key = key, Side = side.Side, Group = group, Open = open,
                        Text = SideName(side.Side) + ": " + Titles[i].Substring(0, 1).ToLowerInvariant() + Titles[i].Substring(1),
                        Count = amount.Count.ToString("N0", CultureInfo.InvariantCulture), Total = amount.Text,
                        Hint = Exact(amount.Known) + (amount.Incomplete ? " and more: some prices or numbers are missing" : "") + ". Click to " + (open ? "close" : "open") + "." });
                    if (!open) continue;
                    var rows = Sorted(side.Entries.Where(e => e.Group == group), s.Sort, s.Descending);
                    decimal most = rows.Count == 0 ? 0 : rows.Max(e => e.Total ?? 0);
                    foreach (var e in rows.Take(RowsAtMost))
                        lines.Add(new CostBoardLine { Kind = CostBoardLineKind.Row, Key = key + ":" + e.Reference, Side = side.Side, Group = group, Text = e.Name,
                            Count = e.Count.ToString("N0", CultureInfo.InvariantCulture), Each = Money(e.Each), Total = Money(e.Total),
                            Share = most > 0 ? (float)((e.Total ?? 0) / most) : 0f,
                            Hint = e.Name + ": " + e.Count.ToString("N0", CultureInfo.InvariantCulture) + (e.Each.HasValue ? " x " + Exact(e.Each) + " = " + Exact(e.Total) : ", no price") + ". From " + (e.Source ?? "no price list") + "." });
                    if (rows.Count > RowsAtMost)
                        lines.Add(new CostBoardLine { Kind = CostBoardLineKind.Note, Key = key + "::more", Text = (rows.Count - RowsAtMost) + " more; the total counts them." });
                    if (amount.MissingRecords > 0)
                        lines.Add(new CostBoardLine { Kind = CostBoardLineKind.Note, Key = key + "::gap", Text = "Some numbers were not recorded." });
                }
            }
            if (lines.Count == before)
                lines.Add(new CostBoardLine { Kind = CostBoardLineKind.Note, Key = "n:" + sheet.Key, Text = s.Side.Length > 0 || s.Hidden != 0 ? "Nothing here with this choice. Press Show all." : "Nothing fired or lost yet." });
        }
        return lines;
    }

    // Every line that can open, all one way.
    internal static void Fold(IList<CostSheet> sheets, CostBoardSettings s, bool open)
    {
        // A closed battle hides its groups, so twice at most.
        for (int pass = 0; pass < 2; pass++)
            foreach (var l in Lines(sheets, s))
                if ((l.Kind == CostBoardLineKind.Group || l.Kind == CostBoardLineKind.Battle) && l.Open != open) s.Turn(l.Key);
    }

    internal const string Nothing = "-";

    // One group of one side in the compact panel.
    internal static string Glance(CostSideSheet side, int group)
    {
        var amount = side?.Amounts[group];
        return amount == null || amount.Count == 0 && !amount.Incomplete ? Nothing : amount.Text;
    }

    // How a side's total is made up, for the bar under it.
    internal static float[] Parts(CostSideSheet side)
    {
        decimal all = side == null ? 0 : side.Total.Known;
        var parts = new float[Groups];
        if (all > 0) for (int i = 0; i < Groups; i++) parts[i] = (float)(side.Amounts[i].Known / all);
        return parts;
    }
}
