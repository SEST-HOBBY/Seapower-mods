using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Data = System.Collections.Generic.Dictionary<string, System.Collections.Generic.Dictionary<string, string>>;
using Load = Sest.RuntimeFixes.OwnAirLoadsRules.Load;
using Place = Sest.RuntimeFixes.OwnAirLoadsRules.Place;
using Air = Sest.RuntimeFixes.OwnAirLoadsRules;

namespace Sest.RuntimeFixes;

internal static class EncyclopediaLoadsRules
{
    internal sealed class Pylon
    {
        internal readonly List<Place> Places = new();
        internal readonly List<(double Side, double Height, double Along)> Markers = new();
    }

    // The whole ordered vector identifies a fit. Keep empty positions, rack
    // suffixes and any intentional left/right differences in the author's data.
    internal sealed class Fit
    {
        internal readonly Pylon Pylon;
        internal readonly string Author; // null only for a synthetic Empty
        internal readonly string[] Stores;
        internal bool Empty => Stores.All(s => s.Length == 0);

        internal Fit(Data data, Pylon pylon, string author)
        {
            Pylon = pylon;
            Author = author;
            Stores = pylon.Places.Select(p => author == null ? "" : Air.Hung(data, author, p.First)).ToArray();
        }

        internal bool Matches(Data data, Load load) =>
            Stores.SequenceEqual(Pylon.Places.Select(p => Air.Now(data, load, p)));
    }

    // Gaps between neighbours, not distance from the first rack in a group.
    private static IEnumerable<List<Place>> Bands(IEnumerable<Place> places, Func<Place, double> axis, double gap)
    {
        var band = new List<Place>();
        double last = 0;
        foreach (var p in places.OrderBy(axis))
        {
            if (band.Count != 0 && axis(p) - last > gap + 1e-12)
            {
                yield return band;
                band = new List<Place>();
            }
            band.Add(p);
            last = axis(p);
        }
        if (band.Count != 0) yield return band;
    }

    internal static List<Pylon> Pylons(Data data)
    {
        var result = new List<Pylon>();
        foreach (var span in Bands(Air.Places(data), p => Math.Abs(p.Side), 0.0055))
        // A clear longitudinal break (> ~1.7 m) gives tandem stations
        // independent rows. Small offsets on the same rack stay together.
        foreach (var group in Bands(span, p => -p.Along, 0.025))
        {
            var pylon = new Pylon();
            pylon.Places.AddRange(group);
            var points = group.SelectMany(p => p.Stations.Select(s => Point(data[p.System][s]))).ToList();
            // Use a real station near each side's centre. A mate need not
            // be an exact reflection. The USN centre tank is at -0.0005.
            foreach (var side in points.GroupBy(v => Math.Abs(v.Side) <= 0.0005 ? 0 : Math.Sign(v.Side)))
            {
                double x = side.Average(v => v.Side), z = side.Average(v => v.Along);
                pylon.Markers.Add(side.OrderBy(v => Math.Abs(v.Side - x) + Math.Abs(v.Along - z)).First());
            }
            result.Add(pylon);
        }
        return result;
    }

    private static (double Side, double Height, double Along) Point(string value)
    {
        var parts = value.Split(',');
        double At(int i) => i < parts.Length && double.TryParse(parts[i], NumberStyles.Float,
            CultureInfo.InvariantCulture, out double v) ? v : 0;
        return (At(0), At(1), At(2));
    }

    internal static List<Fit> Fits(Data data, Pylon pylon)
    {
        var result = new List<Fit>();
        foreach (string author in Air.Loadouts(data))
        {
            var fit = new Fit(data, pylon, author);
            if (!result.Any(f => f.Stores.SequenceEqual(fit.Stores))) result.Add(fit);
        }
        if (!result.Any(f => f.Empty)) result.Add(new Fit(data, pylon, null));
        return result.OrderByDescending(f => f.Empty).ToList();
    }

    internal static void Choose(Data data, Load load, IEnumerable<Place> places, Pylon pylon, Fit fit)
    {
        if (fit.Pylon != pylon) throw new ArgumentException("Fit belongs to another pylon.");
        // Places() may have been called separately. Match by station identity.
        var byKey = places.ToDictionary(p => p.First, StringComparer.Ordinal);
        var here = pylon.Places.Select(p => byKey[p.First]).ToArray();
        // The vector already resolves competing racks. Hang writes both
        // stations, but must not run SameSpot across adjacent pylons.
        var none = Array.Empty<Place>();
        foreach (var p in here) Air.Hang(data, load, none, p, "");
        for (int i = 0; i < here.Length; i++)
            if (fit.Stores[i].Length > 0) Air.Hang(data, load, none, here[i], fit.Stores[i]);
    }

    // Count each station, including both halves of an Air.Place. A pair
    // generally matches, but e.g. RAAF StrikePrecision has only Station11.
    internal static string Label(Fit fit, Func<string, string, string> weapon)
    {
        if (fit.Empty) return "Empty";
        var left = new List<string>();
        var right = new List<string>();
        var centre = new List<string>();
        for (int i = 0; i < fit.Stores.Length; ++i)
        {
            if (fit.Stores[i].Length == 0) continue;
            var p = fit.Pylon.Places[i];
            string name = weapon(p.System, fit.Stores[i]);
            if (p.Stations.Count > 1) { left.Add(name); right.Add(name); }
            else if (Math.Abs(p.Side) <= 0.0005) centre.Add(name);
            else (p.Side < 0 ? left : right).Add(name);
        }
        string Show(List<string> names) => string.Join(" + ", names.GroupBy(n => n)
            .Select(g => g.Count() == 1 ? g.Key : g.Count() + " x " + g.Key));
        var lines = new List<string>();
        if (centre.Count > 0) lines.Add(Show(centre));
        if (left.Count > 0 && left.OrderBy(n => n).SequenceEqual(right.OrderBy(n => n)))
            lines.Add(Show(left) + " each side");
        else
        {
            if (left.Count > 0) lines.Add("L " + Show(left));
            if (right.Count > 0) lines.Add("R " + Show(right));
        }
        return string.Join(" / ", lines);
    }

    internal static bool Project(float x, float y, float depth, float width, float height,
        float uiWidth, float uiHeight, out float left, out float top)
    {
        left = top = 0;
        if (!(depth > 0 && width > 0 && height > 0 && uiWidth > 0 && uiHeight > 0 &&
            x >= 0 && x <= width && y >= 0 && y <= height)) return false;
        left = uiWidth * (x / width);
        top = uiHeight * (1f - y / height);
        return true;
    }

    // For display only: the weapon StoreGhosts draws for a dated entry. It takes
    // the last one in the aircraft's list, which is the newest in every file of
    // the collection (2 Jan 2027: 299 lists), and nothing for "None". The load
    // and the preview keep the entry itself.
    internal static string Drawn(Data data, string store)
    {
        if (!store.StartsWith("DateBased_", StringComparison.OrdinalIgnoreCase)) return store;
        int pipe = store.IndexOf('|');
        string key = (pipe < 0 ? store : store.Substring(0, pipe)).Trim();
        if (!data.TryGetValue("WeaponSystems", out var systems) || !systems.TryGetValue(key, out string choices)) return store;
        string file = null;
        foreach (var parts in choices.Split('|').Select(c => c.Split(',')))
            if (parts.Length > 1) file = parts[1].Trim();
        if (string.IsNullOrEmpty(file)) return store;
        return file.Equals("None", StringComparison.OrdinalIgnoreCase) ? "" : file + (pipe < 0 ? "" : store.Substring(pipe));
    }

    internal static (string Text, string Key) PreviewText(Data data, Load load)
    {
        var copy = data.ToDictionary(s => s.Key, s => new Dictionary<string, string>(s.Value, s.Value.Comparer), data.Comparer);
        var temp = load.Copy();
        var used = new List<string> { load.Key };
        if (copy.TryGetValue("WeaponSystems", out var systems) && systems.TryGetValue("AvailableLoadouts", out string list))
            used.AddRange(list.Split(',').Select(s => s.Trim()));
        // Also avoid unlisted sections left from a prior loadout.
        foreach (string section in copy.Keys)
        {
            int at = section.IndexOf(Air.KeyStart, StringComparison.OrdinalIgnoreCase);
            if (at >= 0) used.Add(section.Substring(at));
        }
        temp.Key = Air.KeyFor("Preview", used);
        temp.Deleted = false;
        // A weapon the aircraft lost in an update goes back to the base's, as in the game.
        string why = Air.Apply(copy, temp, out _);
        if (why != null) throw new InvalidOperationException(why);
        var text = new StringBuilder();
        foreach (var section in copy)
        {
            text.Append('[').Append(section.Key).Append("]\n");
            foreach (var value in section.Value) text.Append(value.Key).Append('=').Append(value.Value).Append('\n');
            text.Append('\n');
        }
        return (text.ToString(), temp.Key);
    }
}
