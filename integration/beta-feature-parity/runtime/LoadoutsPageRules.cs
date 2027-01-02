using System;
using System.Collections.Generic;
using System.Linq;

namespace Sest.RuntimeFixes;

// The list of the Loadouts page (LoadoutsPage.cs): what is in it, in which
// order, and what the player's search leaves. No game types here.
internal static class LoadoutsPageRules
{
    internal sealed class Unit
    {
        internal string Ini, Name, Nation;
        internal bool Aircraft;
        internal string Line;       // as the list shows it, told apart from others of its name
    }

    // By name. Two mods' aircraft of one name are told apart by their files.
    internal static List<Unit> Order(IEnumerable<Unit> units)
    {
        var all = units.ToList();
        foreach (var same in all.GroupBy(u => (u.Aircraft, (u.Name ?? "").ToUpperInvariant())))
        {
            bool one = same.Count() == 1;
            foreach (var u in same) u.Line = string.IsNullOrWhiteSpace(u.Name) ? u.Ini : one ? u.Name : u.Name + "  (" + u.Ini + ")";
        }
        return all.OrderBy(u => u.Line, StringComparer.OrdinalIgnoreCase).ToList();
    }

    internal static List<string> Nations(IEnumerable<Unit> units, bool aircraft) =>
        units.Where(u => u.Aircraft == aircraft && !string.IsNullOrEmpty(u.Nation)).Select(u => u.Nation).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();

    // Every word of the search is in the name or the file's name.
    internal static List<Unit> Find(IEnumerable<Unit> ordered, bool aircraft, string nation, string search, Func<Unit, bool> only)
    {
        var words = (search ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(Plain).Where(w => w.Length > 0).ToList();
        return ordered.Where(u => u.Aircraft == aircraft
            && (string.IsNullOrEmpty(nation) || string.Equals(u.Nation, nation, StringComparison.OrdinalIgnoreCase))
            && (only == null || only(u))
            && (words.Count == 0 || In(Plain(u.Name) + " " + Plain(u.Ini), words))).ToList();
    }
    private static bool In(string text, List<string> words) => words.All(w => text.IndexOf(w, StringComparison.Ordinal) >= 0);

    // "fa18" finds F/A-18 and "su57" Su-57.
    private static string Plain(string s) => new string((s ?? "").Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

    internal static string Count(int found, bool aircraft)
    {
        string what = aircraft ? "aircraft" : found == 1 ? "ship or submarine" : "ships and submarines";
        return found == 0 ? "Nothing found." : found + " " + what + ".";
    }
}
