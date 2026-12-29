using System;
using System.Collections.Generic;

namespace Sest.RuntimeFixes;

internal enum ContactKind { Air, Helicopter, Surface, Submarine, Land, Missile, Torpedo, Buoy }
internal enum ContactSide { Unknown, Hostile, Neutral, Friendly }
internal enum ContactColumn { Track, Kind, Name, Bearing, Range, Course, Speed, Height, Closest, Seen }

// One contact as the player's side holds it: what its report says, never what
// the unit really is.
internal sealed class ContactRow
{
    internal object Key;                    // the game's ObjectBase, for look-ups
    internal int Track;
    internal ContactKind Kind;
    internal ContactSide Side;
    internal string Type = "", Name = "", Sensors = "";
    internal double East, North;            // nm from the reference unit
    internal double Bearing = double.NaN, Range = double.NaN, Course = double.NaN, Knots = double.NaN, Feet = double.NaN;
    internal double ClosestNm = double.NaN, ClosestSeconds = double.NaN;
    internal double Age;                    // seconds since a sensor last held it; 0 = held now
    internal bool Live;
}

// Sorting and filtering of the contacts window (no game types).
internal static class ContactListRules
{
    // The filter buttons: which kinds each one covers.
    internal static readonly string[] Groups = { "Air", "Surface", "Subs", "Land", "Weapons" };
    internal static int Group(ContactKind k) => k switch
    {
        ContactKind.Air or ContactKind.Helicopter => 0,
        ContactKind.Surface => 1,
        ContactKind.Submarine => 2,
        ContactKind.Land => 3,
        _ => 4
    };

    internal static string KindText(ContactKind k) => k switch
    {
        ContactKind.Air => "Air", ContactKind.Helicopter => "Helo", ContactKind.Surface => "Ship", ContactKind.Submarine => "Sub",
        ContactKind.Land => "Land", ContactKind.Missile => "Missile", ContactKind.Torpedo => "Torpedo", _ => "Buoy"
    };

    // hiddenGroups and hiddenSides are bit sets; lost = also those no sensor holds.
    internal static bool Shows(ContactRow r, int hiddenGroups, int hiddenSides, bool lost) =>
        (hiddenGroups & 1 << Group(r.Kind)) == 0 && (hiddenSides & 1 << (int)r.Side) == 0 && (lost || r.Live);

    // Empty cells always come last, whichever way the column runs; equal rows
    // stay in track order, so the list does not jump about.
    internal static void Sort(List<ContactRow> rows, ContactColumn by, bool descending)
    {
        int N(double a, double b)
        {
            bool x = double.IsNaN(a), y = double.IsNaN(b);
            if (x || y) return x == y ? 0 : x ? 1 : -1;
            return descending ? b.CompareTo(a) : a.CompareTo(b);
        }
        int S(string a, string b)
        {
            bool x = string.IsNullOrEmpty(a), y = string.IsNullOrEmpty(b);
            if (x || y) return x == y ? 0 : x ? 1 : -1;
            int c = string.Compare(a, b, StringComparison.OrdinalIgnoreCase);
            return descending ? -c : c;
        }
        rows.Sort((a, b) =>
        {
            int c = by switch
            {
                ContactColumn.Kind => N((int)a.Kind, (int)b.Kind),
                ContactColumn.Name => S(a.Name, b.Name),
                ContactColumn.Bearing => N(a.Bearing, b.Bearing),
                ContactColumn.Range => N(a.Range, b.Range),
                ContactColumn.Course => N(a.Course, b.Course),
                ContactColumn.Speed => N(a.Knots, b.Knots),
                ContactColumn.Height => N(a.Feet, b.Feet),
                ContactColumn.Closest => N(a.ClosestNm, b.ClosestNm),
                ContactColumn.Seen => N(a.Age, b.Age),
                _ => N(a.Track, b.Track)
            };
            return c != 0 ? c : a.Track.CompareTo(b.Track);
        });
    }

    // "3.2 in 14 min"; empty when the two are opening.
    internal static string ClosestText(ContactRow r) =>
        double.IsNaN(r.ClosestNm) ? "" : TacticalRules.Range(r.ClosestNm) + " in " + TacticalRules.Clock(r.ClosestSeconds);

    // The list keeps its place when it is shorter than before.
    internal static int FirstRow(double offset, double rowHeight, int rows, int shown) =>
        Math.Max(0, Math.Min((int)Math.Floor(offset / rowHeight), Math.Max(0, rows - shown)));

    // The saved choices: "1|sort|descending|groups|sides|lost".
    internal static string Encode(ContactColumn sort, bool descending, int groups, int sides, bool lost) =>
        "1|" + (int)sort + "|" + (descending ? 1 : 0) + "|" + groups + "|" + sides + "|" + (lost ? 1 : 0);

    internal static bool Parse(string text, out ContactColumn sort, out bool descending, out int groups, out int sides, out bool lost)
    {
        sort = ContactColumn.Range; descending = false; groups = 0; sides = 0; lost = true;
        var p = (text ?? "").Trim().Split('|');
        var v = new int[6];
        if (p.Length != 6) return false;
        for (int i = 0; i < 6; i++) if (!int.TryParse(p[i], out v[i])) return false;
        if (v[0] != 1 || v[1] < 0 || v[1] > (int)ContactColumn.Seen || v[3] < 0 || v[3] > 31 || v[4] < 0 || v[4] > 15) return false;
        sort = (ContactColumn)v[1]; descending = v[2] == 1; groups = v[3]; sides = v[4]; lost = v[5] == 1;
        return true;
    }
}
