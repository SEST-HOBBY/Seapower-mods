using System;

namespace Sest.UiFixes
{
    // MNO's two Formation Manager filters. Group Manager 0.2.23 filters ships,
    // submarines, aircraft and helicopters with a four-bit mask and always shows
    // the game's land units. These two bits split those land units into ground
    // units and bases, by the game's own LandUnitSubType.
    public sealed class FormationLandFilterState
    {
        public const int None = 0, Ground = 1, Bases = 2, Both = Ground | Bases;
        public const int AuthorAll = 15; // Ships, submarines, aircraft, helicopters.

        public int Mask { get; private set; } = Both;
        public bool HidesAny { get { return Mask != Both; } }
        public bool Shows(int kind) { return kind == None || (Mask & kind) != 0; }

        public void Restore(string value)
        {
            int parsed;
            Mask = value != null && int.TryParse(value.Trim(), out parsed) && parsed >= None && parsed <= Both ? parsed : Both;
        }

        public string Encode() { return Mask.ToString(System.Globalization.CultureInfo.InvariantCulture); }

        public bool Set(int kind, bool shown)
        {
            int next = shown ? Mask | kind : Mask & ~kind;
            if (next == Mask) return false;
            Mask = next;
            return true;
        }

        // The Layers entry "Group Manager - Ground units" and Ctrl+Shift+G (MNO
        // 1.2.2) switch every land row at once: both of these follow.
        public bool SetAll(bool shown) { return Set(Both, shown); }

        // Right click on one of MNO's two buttons, as on the author's four: only
        // this one; the same again: every other one. Returns the author's mask.
        public int Only(int kind, int authorMask)
        {
            if (authorMask == 0 && Mask == kind) { Mask = Both & ~kind; return AuthorAll; }
            Mask = kind;
            return 0;
        }

        // After a right click on one of the author's four buttons its mask holds
        // one bit (only that one) or the other three (every other one).
        public bool FollowAuthor(int authorMask)
        {
            authorMask &= AuthorAll;
            int bits = 0;
            for (int i = 0; i < 4; i++) if ((authorMask & (1 << i)) != 0) bits++;
            int next = bits == 1 ? None : (bits == 3 ? Both : Mask);
            if (next == Mask) return false;
            Mask = next;
            return true;
        }

        // The game's LandUnitSubType by name: AirBase, Installation, MobileUnit,
        // AAA, SAM, MissileSite, Radar, Port, Bridge, OilRig. A sub-type the game
        // could not read loads as AirBase, so a unit that can move is never a base.
        public static int Kind(string subType, bool mobile)
        {
            if (mobile || subType == null) return Ground;
            switch (subType.Trim().ToLowerInvariant())
            {
                case "airbase":
                case "port":
                case "installation":
                case "bridge":
                case "oilrig":
                    return Bases;
                default:
                    return Ground;
            }
        }
    }
}
