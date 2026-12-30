using System;
using System.Collections.Generic;
using System.Globalization;

namespace Sest.UiFixes
{
    // The rules of MNO's own Formation Manager layout (FormationBoard.cs), kept
    // free of the game and of Noesis so that they are tested on their own.
    [Flags]
    public enum BoardKind { None = 0, Ships = 1, Submarines = 2, Aircraft = 4, Helicopters = 8, Ground = 16, Bases = 32, All = 63 }

    public enum BoardZone { Middle, Before, After }

    public enum BoardAction { None, Join, TargetJoins, FormUp, Reorder, Detach }

    // What the player saved: which kinds show, small or detailed tiles, and how
    // solid the background is.
    public sealed class BoardSettings
    {
        public BoardKind Shown { get; private set; } = BoardKind.All;
        public bool Compact { get; private set; }
        // Percent. Text, symbols and frames stay solid at every step.
        public int Background { get; private set; } = 100;
        static readonly int[] steps = { 100, 75, 50, 25 };

        public bool Shows(BoardKind kind) { return kind == BoardKind.None || (Shown & kind) != 0; }
        public void Toggle(BoardKind kind) { Shown = (Shown ^ kind) & BoardKind.All; }
        public void ToggleSize() { Compact = !Compact; }
        // The next step, more see-through or (right click) less, round and round.
        public void Fade(bool back = false)
        {
            int at = Array.IndexOf(steps, Background);
            Background = steps[(at + (back ? steps.Length - 1 : 1)) % steps.Length];
        }

        // Right click on a filter: only this kind; the same again: all of them.
        public void Only(BoardKind kind) { Shown = Shown == kind ? BoardKind.All : kind; }

        public string Encode()
        {
            return "shown=" + ((int)Shown).ToString(CultureInfo.InvariantCulture) + ";tiles=" + (Compact ? "compact" : "detail") +
                ";back=" + Background.ToString(CultureInfo.InvariantCulture);
        }

        public void Restore(string text)
        {
            Shown = BoardKind.All; Compact = false; Background = 100;
            foreach (string part in (text ?? "").Split(new[] { ';', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int at = part.IndexOf('=');
                if (at < 0) continue;
                string key = part.Substring(0, at).Trim(), value = part.Substring(at + 1).Trim();
                if (key == "tiles") Compact = value == "compact";
                else if (key == "shown" && int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int mask) && mask <= (int)BoardKind.All)
                    Shown = (BoardKind)mask;
                else if (key == "back" && int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int solid) && Array.IndexOf(steps, solid) >= 0)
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
