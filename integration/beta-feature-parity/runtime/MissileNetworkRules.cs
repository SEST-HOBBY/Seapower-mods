using System;
using System.Collections.Generic;

namespace Sest.RuntimeFixes;

// Which missiles take updates from their side in flight, and when
// (MissileNetwork.cs does it in the game). No game types here, so the rules can
// be tested on their own.
internal static class MissileNetworkRules
{
    // A weapon family with a published link in flight that other units of its
    // side can use. Satellite: the link needs nobody of its side near it.
    internal sealed class Family
    {
        internal readonly string Name;
        internal readonly bool Satellite;
        internal readonly string[] Marks;
        internal Family(string name, bool satellite, params string[] marks) { Name = name; Satellite = satellite; Marks = marks; }
    }

    // Known by what is in the ammunition file's name, small letters and digits
    // only, so the same weapon in any mod is found, also in one MNO has never
    // seen. The published source of each is in docs/features/network-guidance.md;
    // a weapon without one is not here (RBS15, NSM, Exocet, Type 17, YJ-62,
    // Kalibr, Oniks and others fly as the game has them).
    internal static readonly Family[] Families =
    {
        new Family("AIM-120D", false, "aim120d"),
        new Family("AIM-260", false, "aim260"),
        new Family("SM-6 and AIM-174B", false, "rim174", "aim174"),
        new Family("Meteor", false, "meteor"),
        new Family("PL-15", false, "pl15"),
        new Family("PL-17", false, "pl17"),
        new Family("Barak 8", false, "barak8", "mrsam"),
        new Family("Astra", false, "astra"),
        new Family("40N6", false, "40n6"),
        new Family("LRASM", false, "gm158c", "lrasm"),
        new Family("Harpoon Block II+", false, "gm84n", "gm84q"),
        new Family("JSM", false, "jsm"),
        new Family("JSOW C-1", false, "agm154c1"),
        new Family("Tomahawk Block IV and V", true, "gm109e", "gm109m"),
        new Family("YJ-18", false, "yj18"),
        new Family("YJ-12", false, "yj12", "cm302"),
        new Family("YJ-83 and C-802A", false, "yj83", "c802a"),
        new Family("SOM-J", false, "somj"),
        new Family("Atmaca", false, "atmaca"),
        new Family("Type 12, long range", true, "12ssm"),
        new Family("Otomat Mk2 Block IV", false, "otomatmk2blk4", "otomatmk2block4"),
        new Family("Teseo Mk2/E", true, "otomatmk2e", "teseomk2e"),
        new Family("Gabriel V", false, "gabriel5", "gabrielv", "bluespear", "seaserpent"),
    };

    // Seconds of game time between two updates of a missile.
    internal const double Every = 2;

    // The game's own link takes the target's place at an age below 0.0001 s and
    // reckons on from the last known one above it. The update goes in the second
    // way, so a missile that is out of touch again flies on from it.
    internal const double Age = 0.001;

    // A unit is on the network from this data link tier on: the game's own tier
    // for a modern ship or aircraft, and what it needs to share out targets.
    internal const int Tier = 4;

    // A ship's or a ground station's aerial above the water, in feet.
    internal const double MastFeet = 100;

    internal static string Plain(string id)
    {
        if (string.IsNullOrEmpty(id)) return "";
        var kept = new char[id.Length];
        int n = 0;
        foreach (char c in id)
        {
            char low = char.ToLowerInvariant(c);
            if ((low >= 'a' && low <= 'z') || (low >= '0' && low <= '9')) kept[n++] = low;
        }
        return new string(kept, 0, n);
    }

    internal static Family Of(string id)
    {
        string plain = Plain(id);
        foreach (var family in Families)
            foreach (string mark in family.Marks)
                if (Has(plain, mark)) return family;
        return null;
    }

    // A mark's number is a whole number in the name: yj12 is not in yj125, nor
    // 40n6 in 140n6.
    private static bool Has(string plain, string mark)
    {
        for (int at = plain.IndexOf(mark, StringComparison.Ordinal); at >= 0; at = plain.IndexOf(mark, at + 1, StringComparison.Ordinal))
        {
            int end = at + mark.Length;
            bool before = at > 0 && char.IsDigit(mark[0]) && char.IsDigit(plain[at - 1]);
            bool after = end < plain.Length && char.IsDigit(mark[mark.Length - 1]) && char.IsDigit(plain[end]);
            if (!before && !after) return true;
        }
        return false;
    }

    // The launcher's own link comes first, as in the game. LauncherLinks: the
    // game keeps this missile's link to its launcher at all. OwnFinish: the game
    // lets it go on by its own seeker once that link is gone, so there is no wait.
    internal static bool LauncherHasIt(bool launcherLinks, bool lost, bool lostForever, bool ownFinish)
    {
        if (!launcherLinks || lostForever) return false;
        // Ten seconds in which the launcher can get its link back; its radar
        // channel stays kept for that time.
        return !lost || !ownFinish;
    }

    // The game's own kinds of link are 0 to 3 (none, radio command, wire, data
    // link). Another number is a mod author's own kind, with that author's rules:
    // Euromod's SATCOM is 4, a missile that flies to a fixed point which the
    // player can change. Those missiles are left to their author.
    internal const int LastOfTheGame = 3;
    internal static bool AuthorsOwnLink(int kind) => kind < 0 || kind > LastOfTheGame;

    // Mods that hook where the game reckons a missile's target to be, but only
    // for missiles with a link of their own kind (Harmony names).
    internal static readonly string[] OwnMissilesOnly = { "io.github.euromod.satcom.harmony" };

    // Whoever else hooks that place guides missiles in flight by rules of its
    // own, such as Euromod's Extended Guidance: then MNO stands back. Returns
    // that mod's Harmony name, or null.
    internal static string OtherGuidance(IEnumerable<string> hooks)
    {
        if (hooks == null) return null;
        foreach (string name in hooks)
            if (name != null && !name.StartsWith("io.github.sest-hobby.", StringComparison.Ordinal) && Array.IndexOf(OwnMissilesOnly, name) < 0) return name;
        return null;
    }

    // Radio line of sight over the sea, in nautical miles, heights in feet.
    internal static double RadioNm(double feet, double otherFeet) => 1.23 * (Math.Sqrt(Math.Max(0, feet)) + Math.Sqrt(Math.Max(0, otherFeet)));

    // A unit on the network, where it can be heard from.
    internal struct Node
    {
        internal float X, Z;
        // How far its aerial sees on its own, in the game's own length.
        internal float Sight;
    }

    internal const float UnitsInNm = 27.559496f;
    internal const double FeetInUnit = 6076.115 / 27.559496;

    internal static float Sight(double feet) => (float)(RadioNm(feet, 0) * UnitsInNm);

    internal static bool Hears(List<Node> net, float x, float z, float sight)
    {
        for (int i = 0; i < net.Count; i++)
        {
            Node node = net[i];
            float dx = node.X - x, dz = node.Z - z, reach = node.Sight + sight;
            if (dx * dx + dz * dz <= reach * reach) return true;
        }
        return false;
    }
}
