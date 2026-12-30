using System;
using System.Collections.Generic;
using System.Globalization;

namespace Sest.UiFixes
{
    // The rules of MNO's own Formation Manager layout (FormationBoard.cs), kept
    // free of the game and of Noesis so that they are tested on their own.
    [Flags]
    public enum BoardKind { None = 0, Ships = 1, Submarines = 2, Aircraft = 4, Helicopters = 8, Ground = 16, Bases = 32, All = 63 }

    // The order of the list: the game's own (which the player can drag), or by a reading.
    public enum BoardSort { List, Name, Type, Fuel, Threat }

    // What a row is sorted by. Fuel: the lowest of a formation, -1 without a tank.
    public struct BoardRow { public string Name, Type; public int Kind; public float Fuel; public bool Threat; }

    public enum BoardZone { Middle, Before, After }

    public enum BoardAction { None, Join, TargetJoins, FormUp, Reorder, Detach }

    // What the player saved: which kinds show, how many lines a tile has, how
    // wide the columns are and how solid the background is.
    public sealed class BoardSettings
    {
        public BoardKind Shown { get; private set; } = BoardKind.All;
        // Lines of a unit's tile: 1 the name, 2 with class, speed and height,
        // 3 with its order, fuel and weapons as well.
        public int Lines { get; private set; } = 2;
        public bool Compact { get { return Lines == 1; } }
        // Widths the player dragged, in the window's units. 0: as many equal
        // columns as fit, which is how a new player sees it.
        public float CardWidth { get; private set; }
        public float TileWidth { get; private set; }
        public BoardSort Sort { get; private set; }
        public void NextSort() { Sort = (BoardSort)(((int)Sort + 1) % 5); }
        public const float MinCard = 200, MaxCard = 900, MinTile = 80, MaxTile = 500;
        // Percent. Text, symbols and frames stay solid at every step.
        public int Background { get; private set; } = 100;

        public bool Shows(BoardKind kind) { return kind == BoardKind.None || (Shown & kind) != 0; }
        public void Toggle(BoardKind kind) { Shown = (Shown ^ kind) & BoardKind.All; }
        // Detail, compact, full and round.
        public void ToggleSize() { Lines = Lines == 2 ? 1 : Lines == 1 ? 3 : 2; }
        public void SetLines(int lines) { Lines = Math.Max(1, Math.Min(3, lines)); }
        public void SetCardWidth(float width) { CardWidth = Kept(width, MinCard, MaxCard); }
        public void SetTileWidth(float width) { TileWidth = Kept(width, MinTile, MaxTile); }
        static float Kept(float width, float least, float most)
        {
            if (float.IsNaN(width) || width <= 0) return 0;
            return (float)Math.Round(Math.Max(least, Math.Min(most, width)));
        }
        // The next step, more see-through or (right click) less, round and round.
        public void Fade(bool back = false)
        {
            Background = WindowFadeRules.Next(Background, back);
        }

        // Right click on a filter: only this kind; the same again: all of them.
        public void Only(BoardKind kind) { Shown = Shown == kind ? BoardKind.All : kind; }

        public string Encode()
        {
            return "shown=" + ((int)Shown).ToString(CultureInfo.InvariantCulture) + ";tiles=" + (Lines == 1 ? "compact" : Lines == 3 ? "full" : "detail") +
                ";back=" + Background.ToString(CultureInfo.InvariantCulture) +
                (CardWidth > 0 ? ";card=" + CardWidth.ToString("0", CultureInfo.InvariantCulture) : "") +
                (TileWidth > 0 ? ";tile=" + TileWidth.ToString("0", CultureInfo.InvariantCulture) : "") +
                (Sort != BoardSort.List ? ";sort=" + Sort.ToString().ToLowerInvariant() : "");
        }

        public void Restore(string text)
        {
            Shown = BoardKind.All; Lines = 2; Background = 100; CardWidth = TileWidth = 0; Sort = BoardSort.List;
            foreach (string part in (text ?? "").Split(new[] { ';', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int at = part.IndexOf('=');
                if (at < 0) continue;
                string key = part.Substring(0, at).Trim(), value = part.Substring(at + 1).Trim();
                if (key == "tiles") Lines = value == "compact" ? 1 : value == "full" ? 3 : 2;
                else if (key == "sort") Sort = value == "name" ? BoardSort.Name : value == "type" ? BoardSort.Type : value == "fuel" ? BoardSort.Fuel : value == "threat" ? BoardSort.Threat : BoardSort.List;
                else if ((key == "card" || key == "tile") && float.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out float width))
                { if (key == "card") SetCardWidth(width); else SetTileWidth(width); }
                else if (key == "shown" && int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int mask) && mask <= (int)BoardKind.All)
                    Shown = (BoardKind)mask;
                else if (key == "back" && int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int solid) && WindowFadeRules.IsStep(solid))
                    Background = solid;
            }
        }
    }

    // Keeps the layout's picks and the unit selected on the map together. The
    // game selects one unit at a time: a click on a formation's symbol selects
    // its leader. A map selection replaces the picks, except when it is only the
    // answer to a click in this layout, which may have picked a whole formation.
    public sealed class BoardFollow<T> where T : class
    {
        T asked;
        public T Current { get; private set; }

        // Before the layout selects a unit on the map.
        public void Asked(T unit) { asked = ReferenceEquals(unit, Current) ? null : unit; }

        // listed: the unit is one the layout shows. An enemy contact or nothing
        // selected leaves the picks as they are. True: show this unit as picked.
        public bool Seen(T unit, bool listed)
        {
            if (ReferenceEquals(unit, Current)) return false;
            Current = unit;
            bool own = unit != null && ReferenceEquals(unit, asked);
            asked = null;
            return listed && !own;
        }

        public void Clear() { asked = Current = null; }
    }

    // What is being dragged over what. Counts are of units the board shows.
    public struct BoardDrag
    {
        public int Units;             // units held
        public int InFormations;      // of those, how many are in a formation now
        public int WholeFormations;   // formations of two or more held with every unit
        public bool OneFormation;     // exactly one formation, held whole
        public bool OneRow;           // one entry of the list: a whole formation or one single unit
        public bool OntoSelf;         // the target is part of what is held
        public bool TargetFormation;  // the target is a formation, otherwise a single unit
        public int AlreadyThere;      // units held that are in the target already
        public string Blocked;        // why they cannot fly or sail together, or null
        public string Name, Target;   // for the line that says what a drop does
    }

    public struct BoardPlan
    {
        public BoardAction Action;
        public bool Confirm;
        public string Text;
        internal static BoardPlan Say(BoardAction action, string text, bool confirm = false)
        {
            return new BoardPlan { Action = action, Text = text, Confirm = confirm };
        }
    }

    public static class FormationBoardRules
    {
        // The outer quarter of an entry, at most 12 px, moves it in the list;
        // the middle joins.
        public static BoardZone Zone(float position, float size, bool reorder)
        {
            if (!reorder || !(size > 0)) return BoardZone.Middle;
            float edge = Math.Min(12f, size * 0.25f);
            if (position < edge) return BoardZone.Before;
            return position > size - edge ? BoardZone.After : BoardZone.Middle;
        }

        public static BoardPlan OnTarget(BoardDrag drag, BoardZone zone)
        {
            if (drag.Units == 0) return BoardPlan.Say(BoardAction.None, "");
            if (drag.OntoSelf && (drag.OneRow || !drag.TargetFormation))
                return BoardPlan.Say(BoardAction.None, "Drop on another formation or unit to join it");
            if (zone != BoardZone.Middle && drag.OneRow)
                return BoardPlan.Say(BoardAction.Reorder, "Move " + drag.Name + (zone == BoardZone.Before ? " before " : " after ") + drag.Target);
            if (drag.TargetFormation && drag.AlreadyThere == drag.Units)
                return BoardPlan.Say(BoardAction.None, "Already in " + drag.Target);
            if (drag.Blocked != null) return BoardPlan.Say(BoardAction.None, drag.Blocked);
            if (!drag.TargetFormation && drag.OneFormation)
                return BoardPlan.Say(BoardAction.TargetJoins, drag.Target + " joins " + drag.Name);
            // Two formations become one: the held one is gone afterwards, so ask.
            bool merge = drag.WholeFormations > 0;
            if (drag.TargetFormation)
                return BoardPlan.Say(BoardAction.Join, (merge ? "Merge " : "Add ") + drag.Name + (merge ? " into " : " to ") + drag.Target, merge);
            return BoardPlan.Say(BoardAction.FormUp, "Form up " + drag.Name + " on " + drag.Target, merge);
        }

        // Empty space in the window: what is held leaves its formation. Two or
        // more units that fit together become a formation of their own.
        public static BoardPlan OnEmpty(BoardDrag drag)
        {
            if (drag.Units == 0) return BoardPlan.Say(BoardAction.None, "");
            if (drag.OneFormation) return BoardPlan.Say(BoardAction.None, "Drop on another formation or unit to join it");
            if (drag.Units == 1)
                return drag.InFormations == 1 ? BoardPlan.Say(BoardAction.Detach, "Detach " + drag.Name)
                    : BoardPlan.Say(BoardAction.None, "Drop on another formation or unit to join it");
            if (drag.Blocked == null)
                return BoardPlan.Say(BoardAction.FormUp, "New formation of " + drag.Name, drag.WholeFormations > 0);
            return drag.InFormations > 0 ? BoardPlan.Say(BoardAction.Detach, "Detach " + drag.Name) : BoardPlan.Say(BoardAction.None, drag.Blocked);
        }

        // The largest width to allow the window. The game stops it at 400
        // (Settings_UI_Tactical.ini, MaxSize), so a player can only stretch it
        // up and down. A window without a width of its own takes that of its
        // contents and keeps the game's limit: dragging an edge gives it one.
        public static float Widest(float width, float now, float game, float host)
        {
            return Finite(width) && width > 0 && Finite(host) && host > game ? host : now;
        }

        // As many equal columns of at least the wanted width as fit.
        public static float Column(float available, float wanted)
        {
            if (!(available > 0) || float.IsInfinity(available)) return wanted;
            if (available <= wanted) return (float)Math.Floor(available);
            return (float)Math.Floor(available / Math.Floor(available / wanted));
        }

        // Which of two rows comes first. Threat: those under attack first. Fuel: the emptiest first, units without
        // a tank last. Equal rows keep the order of the game's list.
        public static int Compare(BoardRow a, BoardRow b, BoardSort sort)
        {
            int by = 0;
            if (sort == BoardSort.Fuel) by = (a.Fuel < 0 ? 2f : a.Fuel).CompareTo(b.Fuel < 0 ? 2f : b.Fuel);
            else if (sort == BoardSort.Threat) by = b.Threat.CompareTo(a.Threat);
            else if (sort == BoardSort.Type)
            {
                by = a.Kind.CompareTo(b.Kind);
                if (by == 0) by = string.Compare(a.Type ?? "", b.Type ?? "", StringComparison.OrdinalIgnoreCase);
            }
            if (by == 0 && sort != BoardSort.List) by = string.Compare(a.Name ?? "", b.Name ?? "", StringComparison.OrdinalIgnoreCase);
            return by;
        }

        // Every word typed is in one of the texts, in any case.
        public static bool Matches(string typed, params string[] texts)
        {
            foreach (string word in (typed ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                bool found = false;
                foreach (string text in texts) if (text != null && text.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0) { found = true; break; }
                if (!found) return false;
            }
            return true;
        }

        // The short word a weapon is counted under, by the game's own type and
        // target names; null for what is not counted (guns, decoys, buoys, tanks).
        public static string Store(string type, string target)
        {
            switch (type)
            {
                case "Missile": return target == "AAW" ? "AA" : target == "ASW" ? "ASW" : "AS";
                case "ASROC": case "RBU": case "AirDepthCharge": return "ASW";
                case "Torpedo": return "Torp";
                case "Bomb": case "Cluster": return "Bomb";
                case "AerialRocket": case "MLRS": return "Rkt";
                default: return null;
            }
        }

        static readonly string[] stores = { "AA", "AS", "ASW", "Torp", "Bomb", "Rkt" };

        // "AA 12  AS 8", always in the same order; "" for a unit with nothing left.
        public static string Stores(IDictionary<string, int> left)
        {
            var parts = new List<string>();
            foreach (string word in stores)
                if (left.TryGetValue(word, out int count) && count > 0) parts.Add(word + " " + count.ToString(CultureInfo.InvariantCulture));
            return string.Join("  ", parts);
        }

        // From one place to another over the globe: true bearing and nautical miles.
        public static float Bearing(double fromLat, double fromLon, double toLat, double toLon)
        {
            const double rad = Math.PI / 180;
            double a = fromLat * rad, b = toLat * rad, d = (toLon - fromLon) * rad;
            double degrees = Math.Atan2(Math.Sin(d) * Math.Cos(b), Math.Cos(a) * Math.Sin(b) - Math.Sin(a) * Math.Cos(b) * Math.Cos(d)) / rad;
            return (float)((degrees + 360) % 360);
        }

        public static float Miles(double fromLat, double fromLon, double toLat, double toLon)
        {
            const double rad = Math.PI / 180;
            double a = Math.Sin((toLat - fromLat) * rad / 2), b = Math.Sin((toLon - fromLon) * rad / 2);
            double h = a * a + Math.Cos(fromLat * rad) * Math.Cos(toLat * rad) * b * b;
            return (float)(2 * 3440.065 * Math.Asin(Math.Min(1, Math.Sqrt(h))));
        }

        // "045°  12 nm"; tenths below ten miles.
        public static string Away(float bearing, float miles)
        {
            if (!Finite(bearing) || !Finite(miles)) return "";
            return Course(bearing) + "  " + Number(miles, miles < 10 ? "0.0" : "#,0") + " nm";
        }

        // A column of the width the player dragged, never wider than its room;
        // without one, equal columns that fill the room.
        public static float Sized(float available, float usual, float dragged)
        {
            if (!(dragged > 0)) return Column(available, usual);
            if (!(available > 0) || float.IsInfinity(available)) return dragged;
            return (float)Math.Floor(Math.Min(dragged, available));
        }

        // A tile's lines after its lower edge was dragged: one more or less for
        // each 12 units.
        public static int Lines(int from, float dragged)
        {
            if (float.IsNaN(dragged)) return from;
            return Math.Max(1, Math.Min(3, from + (int)Math.Round(dragged / 12)));
        }

        static string Number(double value, string format) { return value.ToString(format, CultureInfo.InvariantCulture); }
        static bool Finite(float value) { return !float.IsNaN(value) && !float.IsInfinity(value); }

        public static string Speed(float knots) { return Finite(knots) ? Number(Math.Round(Math.Abs(knots)), "0") + " kt" : ""; }

        public static string Course(float degrees)
        {
            if (!Finite(degrees)) return "";
            int whole = (int)Math.Round(degrees) % 360;
            return Number(whole < 0 ? whole + 360 : whole, "000") + "°";
        }

        // Feet, as the game writes heights: aircraft to the hundred, and a dived
        // submarine's depth to the ten. Nothing for a unit at the surface.
        public static string Height(float feet, BoardKind kind)
        {
            if (!Finite(feet)) return "";
            if ((kind & (BoardKind.Aircraft | BoardKind.Helicopters)) != 0)
                return Number(Math.Max(0, Math.Round(feet / 100) * 100), "#,0") + " ft";
            if (kind == BoardKind.Submarines && feet < -30) return Number(Math.Round(-feet / 10) * 10, "#,0") + " ft deep";
            return "";
        }

        // 0 to 1, or -1 where the unit has no such value.
        public static float Share(float value, float full)
        {
            if (!Finite(value) || !Finite(full) || full < 0.1f) return -1;
            return Math.Max(0, Math.Min(1, value / full));
        }

        public static string Percent(float share) { return share < 0 ? "" : Number(Math.Round(share * 100), "0") + " %"; }

        // 0 good, 1 watch, 2 bad: the colours of the two thin bars.
        public static int Level(float share) { return share < 0 || share > 0.6f ? 0 : share > 0.3f ? 1 : 2; }

        // "Mixed" where the units of a formation differ, the shared value otherwise.
        public static string Shared(IEnumerable<string> values)
        {
            string found = null;
            foreach (string value in values)
            {
                if (found == null) found = value;
                else if (found != value) return "Mixed";
            }
            return found ?? "";
        }

        // "2 x F/A-18E, 1 x EA-18G", in the order the units stand.
        public static string Summary(IEnumerable<string> types)
        {
            var order = new List<string>(); var counts = new Dictionary<string, int>();
            foreach (string type in types)
            {
                if (string.IsNullOrEmpty(type)) continue;
                if (counts.TryGetValue(type, out int n)) counts[type] = n + 1;
                else { counts[type] = 1; order.Add(type); }
            }
            for (int i = 0; i < order.Count; i++) order[i] = counts[order[i]] + " x " + order[i];
            return string.Join(", ", order);
        }

        public static string Joined(params string[] parts)
        {
            var kept = new List<string>();
            foreach (string part in parts) if (!string.IsNullOrEmpty(part)) kept.Add(part);
            return string.Join("  ", kept);
        }
    }
}
