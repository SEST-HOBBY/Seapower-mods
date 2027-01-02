using System;
using System.Linq;

namespace Sest.RuntimeFixes;

// Words about a division asked for in a Career, free of the game.
// A division's name carries its front behind an arrow: "Finnish armored
// division → Baltic (Vilnius 2)". No ship's or aircraft's name has one.
internal static class GroundRequestRules
{
    private const string Arrow = " \u2192 ";

    internal static bool Division(string name)
    {
        int at = name?.IndexOf(Arrow, StringComparison.Ordinal) ?? -1;
        return at > 0 && name.IndexOf("division", 0, at, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    internal static string Plain(string name) => Division(name) ? name.Substring(0, name.IndexOf(Arrow, StringComparison.Ordinal)) : name;

    // "Baltic (Vilnius 2)": the Baltic front (Vilnius 2).
    internal static string Front(string name)
    {
        if (!Division(name)) return null;
        string to = name.Substring(name.IndexOf(Arrow, StringComparison.Ordinal) + Arrow.Length).Trim();
        int open = to.IndexOf(" (", StringComparison.Ordinal);
        string where = open > 0 ? to.Substring(0, open) : to, rest = open > 0 ? to.Substring(open) : "";
        return where.Length == 0 ? "the front" : "the " + where + (where.EndsWith("front", StringComparison.OrdinalIgnoreCase) ? "" : " front") + rest;
    }

    internal static string A(string word)
    {
        if (string.IsNullOrEmpty(word)) return "a";
        bool vowel = "AEIOUaeiou".IndexOf(word[0]) >= 0;
        foreach (string sound in new[] { "US", "UK", "UAE", "Uk", "Uni", "Eu", "uni", "eu" }) if (word.StartsWith(sound, StringComparison.Ordinal)) vowel = false;
        return (vowel ? "an " : "a ") + word;
    }

    internal static string Granted(string name) =>
        "Approved: " + A(Plain(name)) + " for " + Front(name) + ". It leaves as soon as it has mustered.";

    // A sentence with the arrow in it, as the superior says it in every other answer.
    internal static string Said(string text, params string[] names)
    {
        foreach (string name in names.Where(Division)) text = text?.Replace(name, Plain(name) + " for " + Front(name));
        return text;
    }

    internal static string Subject(string name) => "YOUR REQUEST FOR " + (Division(name) ? A(Plain(name)) + " FOR " + Front(name) : A(name)).ToUpperInvariant();

    // The offer a commander took in place of what he had asked for.
    internal static string Taken(string offer, string asked) =>
        offer + ", in place of the " + (Plain(offer) == Plain(asked) ? "one asked for" : Plain(asked));

    internal static string Kind(string type, string name)
    {
        if (type == null) return null;
        int at = type.IndexOf("pick the nation", StringComparison.OrdinalIgnoreCase);
        if (at >= 0) type = type.Substring(0, at).TrimEnd(' ', '\u00b7', ',');
        return name != null && name.Contains("armored") ? type.Replace("armour", "armored").Replace("Armour", "Armored") : type;
    }

    // "Vs north koreans" on a division for the Baltic: the figures compare with the
    // enemy's average division, whatever its first nation is.
    internal static string Label(string label) =>
        label != null && label.StartsWith("vs ", StringComparison.OrdinalIgnoreCase) ? "Against them" : label;

    internal const string OneNote = "You can have one request under way.";
    internal static string Note(string note) => note?.Replace(OneNote, "You can have one request for a ship or aircraft under way. Divisions are counted apart.");
}
