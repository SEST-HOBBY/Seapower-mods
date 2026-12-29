using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;

namespace Sest.RuntimeFixes;

// The pure part of EditorDefaults.cs: which date a new mission starts on, how
// far the editor's year list runs, which of the game's own lists are lists of
// places, and how a list outside the game folder is named so that the
// editor's own loader reads it. No game or Unity types, so the review tests
// run it without the game.
internal static class EditorDefaultsRules
{
    // SeapowerUI.ViewModels.DateTimeViewModel._dateTimeUsed as Sea Power
    // 0.9.3 sets it (builds 261130 and 261216): every new mission starts here.
    internal static readonly DateTime GameDefault = new DateTime(1985, 6, 26, 10, 0, 0);

    // The year list runs at least this many years past the later of this
    // year and the start year, so a mission can be set after "today", and
    // never ends before ListedThrough (MNO's near-future units and campaigns).
    internal const int YearsAhead = 10;
    internal const int ListedThrough = 2040;

    // EditorModernDate: 1 (or nothing) = the PC's date today, 0 = the game's
    // 1985, YYYY-MM-DD = that day. Always at the game's own 10:00. False =
    // leave the game's default, with the reason in note when the value was
    // not understood.
    internal static bool StartDate(string option, DateTime now, out DateTime start, out string note)
    {
        start = GameDefault;
        note = null;
        string text = (option ?? string.Empty).Trim();
        if (text == "0") return false;
        if (text.Length == 0 || text == "1")
        {
            start = new DateTime(now.Year, now.Month, now.Day, GameDefault.Hour, 0, 0);
            return true;
        }
        DateTime day;
        if (DateTime.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out day))
        {
            start = new DateTime(day.Year, day.Month, day.Day, GameDefault.Hour, 0, 0);
            return true;
        }
        note = "EditorModernDate=" + text + " is not 1, 0 or a date as YYYY-MM-DD";
        return false;
    }

    internal static int Through(int thisYear, int startYear)
    {
        return Math.Max(ListedThrough, Math.Max(thisYear, startYear) + YearsAhead);
    }

    // The years to add after the editor's own list (language file,
    // [MissionEditor] FirstYear + YearsFromStart: 1947..1991 as the game
    // ships, 1947..2031 with a mod that raises it) so that it runs through
    // "through". Nothing when the list is not a plain run of rising years
    // (another mod reshaped it: its list stays as it is) or already reaches.
    internal static int[] MoreYears(IList listed, int through)
    {
        if (listed == null || listed.Count == 0) return new int[0];
        int last = 0;
        for (int i = 0; i < listed.Count; i++)
        {
            if (!(listed[i] is int)) return new int[0];
            int year = (int)listed[i];
            if (i > 0 && year != last + 1) return new int[0];
            last = year;
        }
        if (through <= last || through - last > 500) return new int[0];
        int[] more = new int[through - last];
        for (int i = 0; i < more.Length; i++) more[i] = last + 1 + i;
        return more;
    }

    // What a list of places may say about a place (the keys of the game's
    // own city lists, 0.9.3-261216). A list with any other key defines
    // something else: a port or airfield with its unit and traffic, scenery,
    // a route, a label.
    private static readonly HashSet<string> PlaceKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "Location", "Nation", "ShowAs", "Ports", "Port", "Airports", "Airport", "Installations", "Installation",
        "StartingLogistics", "LogisticsGrowthPerDay",
    };

    // True when the lines are a list of places as the mission editor's city
    // loader reads one: at least one place, every place with a Location and
    // a Nation (the game's route points have a Location only), and no key
    // that belongs to another kind of list. A section with no keys at all is
    // a heading (the game's own cities.ini has three) and is let through.
    internal static bool IsPlaceList(IEnumerable<string> lines)
    {
        int places = 0;
        bool inSection = false, location = false, nation = false, any = false;
        foreach (string raw in lines)
        {
            string line = Content(raw);
            if (line.Length == 0) continue;
            if (line[0] == '[')
            {
                if (line[line.Length - 1] != ']') return false;
                if (inSection && any)
                {
                    if (!location || !nation) return false;
                    places++;
                }
                inSection = true; location = false; nation = false; any = false;
                continue;
            }
            int equals = line.IndexOf('=');
            if (equals <= 0) continue;
            if (!inSection) return false;
            string key = line.Substring(0, equals).Trim();
            if (!PlaceKeys.Contains(key)) return false;
            any = true;
            if (string.Equals(key, "Location", StringComparison.OrdinalIgnoreCase)) location = true;
            if (string.Equals(key, "Nation", StringComparison.OrdinalIgnoreCase)) nation = true;
        }
        if (inSection && any)
        {
            if (!location || !nation) return false;
            places++;
        }
        return places > 0;
    }

    // A line as the game's ini reader keeps it: cut at "//" and "#", and a
    // line that starts with ";" is a comment.
    internal static string Content(string raw)
    {
        string line = raw ?? string.Empty;
        int cut = line.IndexOf("//", StringComparison.Ordinal);
        if (cut >= 0) line = line.Substring(0, cut);
        cut = line.IndexOf('#');
        if (cut >= 0) line = line.Substring(0, cut);
        line = line.Trim();
        return line.StartsWith(";", StringComparison.Ordinal) ? string.Empty : line;
    }

    // One spelling for a list the editor names: \campaigns\Cities.ini,
    // campaigns/cities.ini and /campaigns//cities.ini are the same list.
    internal static string Key(string reference)
    {
        return string.Join("/", Parts(reference ?? string.Empty, true)).ToLowerInvariant();
    }

    // EditorWorldPlaces: 1 (or nothing) = every list, 0 = none, or the lists
    // to show by name, comma separated: "game" for the game's own lists and
    // the name of an MNO list without ".ini". Null = every list.
    internal static HashSet<string> Wanted(string option, out bool on)
    {
        string text = (option ?? string.Empty).Trim();
        on = text != "0";
        if (!on || text.Length == 0 || text == "1") return null;
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string part in text.Split(','))
            if (part.Trim().Length > 0) names.Add(part.Trim());
        on = names.Count > 0;
        return names;
    }

    internal static bool Wants(HashSet<string> wanted, string name)
    {
        return wanted == null || wanted.Contains(name);
    }

    // The editor's lists with "more" after them, each list once (by Key).
    internal static string[] Extend(string[] listed, IEnumerable<string> more)
    {
        var all = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        if (listed != null)
            foreach (string reference in listed)
            {
                all.Add(reference);
                seen.Add(Key(reference));
            }
        foreach (string reference in more)
            if (!string.IsNullOrEmpty(reference) && seen.Add(Key(reference))) all.Add(reference);
        return all.ToArray();
    }

    // The path from a folder to a file as the editor's loader needs it. The
    // loader joins <game>/StreamingAssets/original with the name it is given
    // (MissionEditorViewModel.LoadCityData), so a list outside that folder is
    // named by the way there: "../../../workshop/content/..." for a Workshop
    // mod, which Steam keeps in the same library as the game. Null when
    // there is no such way: another drive or share, or a path that is not
    // absolute. Works on Windows and Unix spellings alike.
    internal static string Relative(string fromFolder, string toFile)
    {
        string fromRoot, toRoot;
        string[] from = Absolute(fromFolder, out fromRoot), to = Absolute(toFile, out toRoot);
        if (from == null || to == null || to.Length == 0) return null;
        if (!string.Equals(fromRoot, toRoot, StringComparison.OrdinalIgnoreCase)) return null;
        int same = 0;
        while (same < from.Length && same < to.Length - 1 && string.Equals(from[same], to[same], StringComparison.OrdinalIgnoreCase)) same++;
        var parts = new List<string>();
        for (int i = same; i < from.Length; i++) parts.Add("..");
        for (int i = same; i < to.Length; i++) parts.Add(to[i]);
        return string.Join("/", parts.ToArray());
    }

    // The parts of a path with "." and ".." worked out. A ".." that leaves
    // the top is kept when "above" (a name relative to a folder) and makes
    // the answer null otherwise (an absolute path has nothing above it).
    private static string[] Parts(string path, bool above)
    {
        var parts = new List<string>();
        foreach (string part in path.Replace('\\', '/').Split('/'))
        {
            if (part.Length == 0 || part == ".") continue;
            if (part == "..")
            {
                if (parts.Count > 0 && parts[parts.Count - 1] != "..") parts.RemoveAt(parts.Count - 1);
                else if (above) parts.Add("..");
                else return null;
                continue;
            }
            parts.Add(part);
        }
        return parts.ToArray();
    }

    // Root ("C:", "//server/share" or "/") and parts of an absolute path;
    // null when the path is not absolute.
    private static string[] Absolute(string path, out string root)
    {
        root = null;
        if (string.IsNullOrEmpty(path)) return null;
        string text = path.Replace('\\', '/');
        string rest;
        if (text.StartsWith("//", StringComparison.Ordinal))
        {
            string[] share = text.Substring(2).Split(new[] { '/' }, 3);
            if (share.Length < 2 || share[0].Length == 0 || share[1].Length == 0) return null;
            root = "//" + share[0] + "/" + share[1];
            rest = share.Length == 3 ? share[2] : string.Empty;
        }
        else if (text.Length >= 3 && char.IsLetter(text[0]) && text[1] == ':' && text[2] == '/')
        {
            root = text.Substring(0, 2);
            rest = text.Substring(3);
        }
        else if (text[0] == '/')
        {
            root = "/";
            rest = text.Substring(1);
        }
        else return null;
        return Parts(rest, false);
    }
}
