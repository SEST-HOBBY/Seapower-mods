using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Sest.RuntimeFixes;

// The rules of the BASES list (BaseList.cs) without the game: which bases come
// first, what a search finds, the line under a name, where the list stands and
// when a base opened from it needs the map closer.
internal static class BaseListRules
{
    internal sealed class Entry
    {
        internal string Name = "", Field, Nation = "", Kind = "";     // Kind: NavalBase, Port or AirBase
        internal double Lat, Lon, Miles;
        internal int Ships, Squadrons;
        internal bool Lesson, His;                                    // a base the lesson points at; the career's own command
        internal object Place;
    }

    internal const int Most = 200;

    // Dynamic Campaign Mod's names on the map are whole at 24 pixels a degree
    // and more, its markers of ports and airfields at 16. Closer than that the
    // player's own zoom stays; from further out the map goes to 6, the zoom at
    // which DCM itself opens a campaign.
    internal const double ReadablePixels = 24;
    internal const float CloseZoom = 6f;
    internal static bool TooFarOut(double pixelsPerDegree) => pixelsPerDegree > 0 && pixelsPerDegree < ReadablePixels;

    internal static double MilesBetween(double lat1, double lon1, double lat2, double lon2)
    {
        double r = Math.PI / 180, a = Math.Sin((lat2 - lat1) * r / 2), b = Math.Sin((lon2 - lon1) * r / 2);
        double h = a * a + Math.Cos(lat1 * r) * Math.Cos(lat2 * r) * b * b;
        return 2 * 3440.065 * Math.Asin(Math.Min(1, Math.Sqrt(h)));
    }

    // Lower case, letters and figures only, one space between words: "Al-Khadim"
    // is found by "al khadim", accents do not matter.
    internal static string Plain(string text)
    {
        var plain = new StringBuilder();
        foreach (char raw in Apart((text ?? "").ToLowerInvariant()))
        {
            char c = raw == 'ł' ? 'l' : raw == 'ø' ? 'o' : raw == 'đ' ? 'd' : raw == 'ı' ? 'i' : raw;
            if (char.IsLetterOrDigit(c)) plain.Append(c);
            else if (c != '\'' && c != '’' && char.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark && plain.Length > 0 && plain[plain.Length - 1] != ' ') plain.Append(' ');
        }
        return plain.ToString().Trim();
    }

    // Accents apart from their letters; plain names need none of it.
    private static string Apart(string text)
    {
        if (text.All(c => c < 128)) return text;
        try { return text.Normalize(NormalizationForm.FormD); }
        catch (Exception) { return text; }
    }

    // How well a base answers the search: 0 its name begins with it, 1 a word of
    // the name does, 2 every word asked for begins a word of the name, its
    // airfield's name, its nation or its kind, 3 the words stand somewhere in
    // them; -1 not at all.
    internal static int Match(Entry e, string search)
    {
        string asked = Plain(search), name = Plain(e.Name);
        if (asked.Length == 0 || name.StartsWith(asked, StringComparison.Ordinal)) return 0;
        if ((" " + name).Contains(" " + asked)) return 1;
        string all = " " + name + " " + Plain(e.Field) + " " + Plain(e.Nation) + " " + Plain(What(e));
        var words = asked.Split(' ');
        if (words.All(w => all.Contains(" " + w))) return 2;
        return words.All(w => all.Contains(w)) ? 3 : -1;
    }

    // The list for a search: the better match first; among equals the lesson's
    // base, then the career's own command, then the nearest to the map's middle.
    internal static List<Entry> Order(IEnumerable<Entry> all, string search, double lat, double lon)
    {
        var found = new List<KeyValuePair<int, Entry>>();
        foreach (var e in all)
        {
            int match = Match(e, search);
            if (match < 0) continue;
            e.Miles = MilesBetween(lat, lon, e.Lat, e.Lon);
            found.Add(new KeyValuePair<int, Entry>(match, e));
        }
        return found.OrderBy(f => f.Key).ThenBy(f => Group(f.Value)).ThenBy(f => f.Value.Miles).ThenBy(f => f.Value.Name, StringComparer.Ordinal).Select(f => f.Value).ToList();
    }

    internal static int Group(Entry e) => e.Lesson ? 0 : e.His ? 1 : 2;

    // The heading over the first base of a group. None while a search runs, and
    // none over the only group.
    internal static string Heading(int group, bool only) => only && group == 2 ? "NEAREST FIRST" : group == 0 ? "FOR THIS LESSON" : group == 1 ? "YOUR COMMAND" : "THE OTHERS, NEAREST FIRST";

    internal static string What(Entry e) => e.Kind == "AirBase" ? "airfield" : (e.Kind == "Port" ? "port" : "naval base") + (e.Field != null ? " and airfield" : "");

    // "US · naval base and airfield · 6 ships, 1 squadron"
    internal static string Line(Entry e)
    {
        var there = new List<string>();
        if (e.Ships > 0) there.Add(e.Ships + (e.Ships == 1 ? " ship" : " ships"));
        if (e.Squadrons > 0) there.Add(e.Squadrons + (e.Squadrons == 1 ? " squadron" : " squadrons"));
        return string.Join(" · ", new[] { e.Nation, What(e), string.Join(", ", there) }.Where(x => !string.IsNullOrEmpty(x)));
    }

    // Under the rows: what is not shown, or that nothing was found.
    internal static string Foot(int found, string search)
    {
        if (found == 0) return Plain(search).Length == 0 ? "Your side holds no base." : "No base of your side has this name.";
        return found > Most ? (found - Most) + " more. Type a name to find them." : "";
    }

    internal struct Box { internal double X, Y, Width, Height; }

    // The left and top edge of the list: right above its button, inside the
    // window area, and clear of the lesson card, which stays readable.
    internal static void Stand(double button, double width, double height, double hostWidth, double hostHeight, Box? card, out double x, out double y)
    {
        const double gap = 8;
        x = Math.Max(gap, Math.Min(button - width / 2, hostWidth - width - gap));
        y = Math.Max(0, hostHeight - height);
        if (!(card is Box c) || c.Width <= 0 || c.Height <= 0) return;
        if (x + width <= c.X || x >= c.X + c.Width || y + height <= c.Y || y >= c.Y + c.Height) return;
        if (c.X - gap - width >= 0) x = c.X - gap - width;
        else if (c.X + c.Width + gap + width <= hostWidth) x = c.X + c.Width + gap;
    }
}
