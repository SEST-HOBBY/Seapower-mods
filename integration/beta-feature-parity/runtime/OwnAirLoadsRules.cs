using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Sest.RuntimeFixes;

// The player's own aircraft loadouts: what may hang where, and the sections
// the game needs for one. No game types here; OwnAirLoads.cs has the why.
//
// An aircraft file has stations (a place on the airframe) and loadouts, each
// of which hangs one thing on some of the stations. Here a station may take
// anything that any of the SAME aircraft's loadouts hangs on it, so every
// weapon is one its author fitted there, at the place they fitted it. What the
// author switches by loadout (pylons and pods shown, sensors removed, how many
// go in a salvo) follows the weapons.
internal static class OwnAirLoadsRules
{
    internal const string KeyStart = "My_";
    internal const int Retired = 9999;      // a year no mission reaches: not offered, still known to old saves

    internal sealed class Load
    {
        internal string Unit, Base, Key, Name;
        internal bool Deleted;
        // "WeaponSystem1/Station3" -> what hangs there ("" = nothing).
        internal readonly Dictionary<string, string> Changes = new Dictionary<string, string>(StringComparer.Ordinal);
        internal Load Copy()
        {
            var c = new Load { Unit = Unit, Base = Base, Key = Key, Name = Name, Deleted = Deleted };
            foreach (var x in Changes) c.Changes[x.Key] = x.Value;
            return c;
        }
    }

    // One line of the builder: a station, or the same one on both wings.
    internal sealed class Place
    {
        internal string System;
        internal readonly List<string> Stations = new List<string>();
        internal double Side, Height, Along;     // file units from the middle
        internal readonly List<string> Options = new List<string>();
        internal string First => System + "/" + Stations[0];
    }

    private static readonly Regex Numbered = new Regex("^(WeaponSystem[0-9]+)$", RegexOptions.CultureInvariant);
    private static readonly Regex Station = new Regex("^Station[0-9]+$", RegexOptions.CultureInvariant);

    private static string Get(IDictionary<string, Dictionary<string, string>> data, string section, string key)
    {
        if (!data.TryGetValue(section, out var s) || s == null) return "";
        if (s.TryGetValue(key, out string v)) return (v ?? "").Trim();
        foreach (var x in s) if (string.Equals(x.Key, key, StringComparison.OrdinalIgnoreCase)) return (x.Value ?? "").Trim();
        return "";
    }

    private static List<string> Words(string value) => value.Split(',').Select(w => w.Trim()).Where(w => w.Length > 0).ToList();

    internal static List<string> Hardpoints(IDictionary<string, Dictionary<string, string>> data) =>
        data.Keys.Where(k => Numbered.IsMatch(k) && Get(data, k, "Type").Equals("Hardpoint", StringComparison.OrdinalIgnoreCase)).OrderBy(k => int.Parse(k.Substring(12), CultureInfo.InvariantCulture)).ToList();

    // The author's loadouts with something on a station; never one of the player's.
    internal static List<string> Loadouts(IDictionary<string, Dictionary<string, string>> data)
    {
        var points = Hardpoints(data);
        return Words(Get(data, "WeaponSystems", "AvailableLoadouts")).Concat(new[] { "Default" }).Distinct(StringComparer.Ordinal)
            .Where(l => !l.StartsWith(KeyStart, StringComparison.Ordinal) && points.Any(p => data.ContainsKey(p + l))).ToList();
    }

    internal static string FirstArmed(IDictionary<string, Dictionary<string, string>> data)
    {
        var all = Loadouts(data);
        return all.FirstOrDefault(l => l.IndexOf("Empty", StringComparison.OrdinalIgnoreCase) < 0 && l.IndexOf("Ferry", StringComparison.OrdinalIgnoreCase) < 0) ?? all.FirstOrDefault();
    }

    internal static string Hung(IDictionary<string, Dictionary<string, string>> data, string loadout, string place)
    {
        int slash = place.IndexOf('/');
        return Get(data, place.Substring(0, slash) + loadout, place.Substring(slash + 1));
    }

    internal static List<Place> Places(IDictionary<string, Dictionary<string, string>> data)
    {
        var loadouts = Loadouts(data);
        var places = new List<Place>();
        foreach (string system in Hardpoints(data))
        {
            var open = new List<Place>();
            foreach (string station in data[system].Keys.Where(k => Station.IsMatch(k)).OrderBy(k => int.Parse(k.Substring(7), CultureInfo.InvariantCulture)))
            {
                var options = loadouts.Select(l => Get(data, system + l, station)).Where(v => v.Length > 0).Distinct(StringComparer.Ordinal).ToList();
                if (options.Count == 0) continue;
                var at = Point(Get(data, system, station));
                // The other wing's: same place mirrored, same choice of weapons.
                var mate = Math.Abs(at.X) < 0.0005 ? null : open.FirstOrDefault(p => p.Stations.Count == 1 && Math.Abs(p.Side + at.X) < 0.0006 && Math.Abs(p.Height - at.Y) < 0.0006 && Math.Abs(p.Along - at.Z) < 0.0006
                    && p.Options.Count == options.Count && p.Options.All(options.Contains) && loadouts.All(l => Get(data, system + l, p.Stations[0]) == Get(data, system + l, station)));
                if (mate != null) { mate.Stations.Add(station); continue; }
                var place = new Place { System = system, Side = at.X, Height = at.Y, Along = at.Z };
                place.Stations.Add(station);
                place.Options.AddRange(options);
                open.Add(place);
            }
            places.AddRange(open);
        }
        return places.OrderByDescending(p => Math.Round(Math.Abs(p.Side), 3)).ThenBy(p => p.First, StringComparer.Ordinal).ToList();
    }

    private static (double X, double Y, double Z) Point(string value)
    {
        var n = value.Split(',').Select(s => double.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double d) ? d : 0).ToList();
        return (n.Count > 0 ? n[0] : 0, n.Count > 1 ? n[1] : 0, n.Count > 2 ? n[2] : 0);
    }

    // Two stations an author never uses together at one spot of the airframe:
    // the same pylon written twice, for a missile and for a bomb rack.
    internal static bool SameSpot(IDictionary<string, Dictionary<string, string>> data, Place a, Place b)
    {
        if (ReferenceEquals(a, b) || Math.Abs(Math.Abs(a.Side) - Math.Abs(b.Side)) > 0.010 || Math.Abs(a.Along - b.Along) > 0.060) return false;
        return !Loadouts(data).Any(l => Hung(data, l, a.First).Length > 0 && Hung(data, l, b.First).Length > 0);
    }

    // What hangs at a place in a load being made.
    internal static string Now(IDictionary<string, Dictionary<string, string>> data, Load load, Place place) =>
        load.Changes.TryGetValue(place.First, out string v) ? v : Hung(data, load.Base, place.First);

    // Puts something at a place, and takes down what hung at the same spot.
    // Returns the places that were emptied for it.
    internal static List<Place> Hang(IDictionary<string, Dictionary<string, string>> data, Load load, IEnumerable<Place> places, Place place, string what)
    {
        Write(data, load, place, what);
        var cleared = new List<Place>();
        if (what.Length == 0) return cleared;
        foreach (var other in places)
        {
            if (Now(data, load, other).Length == 0 || !SameSpot(data, place, other)) continue;
            Write(data, load, other, "");
            cleared.Add(other);
        }
        return cleared;
    }

    private static void Write(IDictionary<string, Dictionary<string, string>> data, Load load, Place place, string what)
    {
        foreach (string station in place.Stations)
        {
            string key = place.System + "/" + station;
            if (Hung(data, load.Base, key) == what) load.Changes.Remove(key); else load.Changes[key] = what;
        }
    }

    internal static string KeyFor(string name, IEnumerable<string> taken)
    {
        var text = new StringBuilder();
        bool gap = false;
        foreach (char c in name ?? "")
        {
            if (c < 128 && char.IsLetterOrDigit(c)) { if (gap && text.Length > 0) text.Append('_'); gap = false; text.Append(c); }
            else gap = true;
        }
        // The game takes any section with these words in its name for its own
        // Empty and Ferry loadouts.
        string body = text.Length == 0 ? "load" : text.ToString(0, Math.Min(28, text.Length)).Replace("Empty", "empty").Replace("Ferry", "ferry").TrimEnd('_');
        var used = new HashSet<string>(taken, StringComparer.OrdinalIgnoreCase);
        string key = KeyStart + body;
        for (int i = 2; used.Contains(key); i++) key = KeyStart + body + "_" + i.ToString(CultureInfo.InvariantCulture);
        return key;
    }

    // Writes the load into an aircraft's data as one more loadout. Null when
    // done (or already there); else why not, and nothing is changed. A weapon
    // the author has since taken off a station gives way to the base loadout's.
    internal static string Apply(IDictionary<string, Dictionary<string, string>> data, Load load, out int dropped)
    {
        dropped = 0;
        if (!data.TryGetValue("WeaponSystems", out var all)) return "the aircraft has no weapon systems";
        var loadouts = Loadouts(data);
        if (!loadouts.Contains(load.Base)) return "the aircraft no longer has the loadout " + load.Base + " it was made from";
        var places = Places(data);
        var hung = new List<(Place Place, string What)>();
        var write = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
        foreach (string section in data.Keys.ToList())
            if (section.Length > load.Base.Length && section.EndsWith(load.Base, StringComparison.Ordinal) && char.IsDigit(section[section.Length - load.Base.Length - 1]))
                write[section.Substring(0, section.Length - load.Base.Length) + load.Key] = new Dictionary<string, string>(data[section], data[section].Comparer);
        foreach (var place in places)
        {
            if (!load.Changes.TryGetValue(place.First, out string what)) continue;
            if (what.Length > 0 && !place.Options.Contains(what)) { dropped++; continue; }
            if (!write.TryGetValue(place.System + load.Key, out var section)) write[place.System + load.Key] = section = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string station in place.Stations) if (what.Length > 0) section[station] = what; else section.Remove(station);
            if (what.Length > 0) hung.Add((place, what));
        }
        // Who hangs this weapon there: the author's loadouts to copy the rest from.
        var givers = hung.Select(h => loadouts.Where(l => Hung(data, l, h.Place.First) == h.What).ToList()).ToList();

        foreach (string system in Hardpoints(data))
        {
            if (!write.TryGetValue(system + load.Key, out var section)) continue;
            string hide = section.Keys.FirstOrDefault(k => k.Equals("SubModelsToHide", StringComparison.OrdinalIgnoreCase)) ?? "SubModelsToHide";
            var hidden = Follow(Words(Get(data, system + load.Base, hide)), givers, l => Words(Get(data, system + l, "SubModelsToHide")));
            hidden.UnionWith(Unused(data, load.Base, loadouts, places, system, section, hidden));
            if (hidden.Count > 0) section[hide] = string.Join(",", hidden); else section.Remove(hide);
            foreach (string time in new[] { "ReadyUpTime", "CoolDownTime" })
            {
                double most = givers.Select(g => g.Select(l => Number(Get(data, system + l, time))).DefaultIfEmpty(0).Min()).Concat(new[] { Number(Get(data, system + load.Base, time)) }).Max();
                if (most > 0) section[time] = most.ToString(CultureInfo.InvariantCulture);
            }
            var salvos = Get(data, system + load.Base, "SalvoFireAmount").Split('|').Where(s => s.Length > 0).ToList();
            for (int i = 0; i < hung.Count; i++)
                if (hung[i].Place.System == system)
                    foreach (string s in givers[i].SelectMany(l => Get(data, system + l, "SalvoFireAmount").Split('|')))
                        if (s.Split(',')[0].Trim() == hung[i].What.Split('|')[0] && !salvos.Any(o => o.Split(',')[0].Trim() == s.Split(',')[0].Trim())) salvos.Add(s);
            if (salvos.Count > 0) section["SalvoFireAmount"] = string.Join("|", salvos);
        }
        // A load changed since: what the last one wrote goes first.
        foreach (string section in data.Keys.Where(k => k.Length > load.Key.Length && k.EndsWith(load.Key, StringComparison.Ordinal) && char.IsDigit(k[k.Length - load.Key.Length - 1])).ToList()) data.Remove(section);
        foreach (string name in new[] { "_SensorsToRemove", "_SubModelsToHide" }) all.Remove(load.Key + name);
        foreach (var s in write) data[s.Key] = s.Value;
        foreach (string name in new[] { "_SensorsToRemove", "_SubModelsToHide" })
        {
            var gone = Follow(Words(Get(data, "WeaponSystems", load.Base + name)), givers, l => Words(Get(data, "WeaponSystems", l + name)));
            if (gone.Count > 0) all[load.Key + name] = string.Join(",", gone);
        }
        foreach (string key in all.Keys.Where(k => k.StartsWith(load.Base + "_", StringComparison.Ordinal)).ToList())
            if (!loadouts.Any(l => l.Length > load.Base.Length && key.StartsWith(l + "_", StringComparison.Ordinal)))
            {
                string copy = load.Key + key.Substring(load.Base.Length);
                if (!all.ContainsKey(copy) && !key.EndsWith("_SensorsToRemove", StringComparison.Ordinal) && !key.EndsWith("_SubModelsToHide", StringComparison.Ordinal)) all[copy] = all[key];
            }
        int year = load.Deleted ? Retired : givers.Select(g => g.Select(l => (int)Number(Get(data, "WeaponSystems", "LoadoutDate_" + l))).DefaultIfEmpty(0).Min())
            .Concat(new[] { (int)Number(Get(data, "WeaponSystems", "LoadoutDate_" + load.Base)) }).Max();
        if (year > 0) all["LoadoutDate_" + load.Key] = year.ToString(CultureInfo.InvariantCulture); else all.Remove("LoadoutDate_" + load.Key);
        string tags = Get(data, "WeaponSystems", "LoadoutTags_" + load.Base);
        if (tags.Length == 0 && (load.Base == "AirToAir" || load.Base == "AirToAirLongRange" || load.Base == "AirToAirIntercept")) tags = "AirToAir";
        if (tags.Length > 0) all["LoadoutTags_" + load.Key] = tags;
        var listed = Words(Get(data, "WeaponSystems", "AvailableLoadouts"));
        // An aircraft whose only loadout is Default names none; the list must keep it.
        if (listed.Count == 0) listed.Add("Default");
        if (!listed.Contains(load.Key)) listed.Add(load.Key);
        all["AvailableLoadouts"] = string.Join(",", listed);
        return null;
    }

    private static double Number(string value) => double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double d) ? d : 0;

    // What the base loadout leaves out stays out, unless every one of the
    // author's loadouts with a newly hung weapon has it.
    private static HashSet<string> Follow(IEnumerable<string> left, List<List<string>> givers, Func<string, List<string>> leftBy) =>
        new HashSet<string>(left.Where(x => !givers.Any(g => g.Count > 0 && g.All(l => !leftBy(l).Contains(x)))), StringComparer.Ordinal);

    // A pylon the base shows only for stations that were emptied.
    private static IEnumerable<string> Unused(IDictionary<string, Dictionary<string, string>> data, string was, List<string> loadouts, List<Place> places, string system, Dictionary<string, string> section, HashSet<string> hidden)
    {
        var by = loadouts.ToDictionary(l => l, l => new HashSet<string>(Words(Get(data, system + l, "SubModelsToHide")), StringComparer.Ordinal));
        var here = places.Where(p => p.System == system).ToList();
        foreach (string part in by.Values.SelectMany(x => x).Distinct().ToList())
        {
            if (hidden.Contains(part)) continue;
            // The stations never used while the part is hidden: those that need it.
            var need = here.Where(p => { var use = loadouts.Where(l => Hung(data, l, p.First).Length > 0).ToList(); return use.Count > 0 && use.All(l => !by[l].Contains(part)); }).ToList();
            if (need.Any(p => Hung(data, was, p.First).Length > 0) && need.All(p => !section.TryGetValue(p.Stations[0], out string v) || v.Length == 0)) yield return part;
        }
    }

    // ---- the file

    internal static string Encode(IEnumerable<Load> loads)
    {
        var text = new StringBuilder("# MNO: your own aircraft loadouts. One [loadout] each; made in the game.\n");
        foreach (var l in loads)
        {
            text.Append("\n[loadout]\nunit=").Append(l.Unit).Append("\nbase=").Append(l.Base).Append("\nkey=").Append(l.Key).Append("\nname=").Append(Line(l.Name)).Append('\n');
            if (l.Deleted) text.Append("deleted=1\n");
            foreach (var c in l.Changes.OrderBy(c => c.Key, StringComparer.Ordinal)) text.Append("at ").Append(c.Key).Append('=').Append(c.Value).Append('\n');
        }
        return text.ToString();
    }

    private static string Line(string s) => (s ?? "").Replace('\n', ' ').Replace('\r', ' ').Trim();

    internal static List<Load> Parse(string text)
    {
        var loads = new List<Load>();
        Load now = null;
        foreach (string raw in (text ?? "").Split('\n'))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line[0] == '#') continue;
            if (line == "[loadout]") { loads.Add(now = new Load()); continue; }
            int eq = line.IndexOf('=');
            if (now == null || eq <= 0) continue;
            string key = line.Substring(0, eq), value = line.Substring(eq + 1).Trim();
            if (key == "unit") now.Unit = value;
            else if (key == "base") now.Base = value;
            else if (key == "key") now.Key = value;
            else if (key == "name") now.Name = value;
            else if (key == "deleted") now.Deleted = value == "1";
            else if (key.StartsWith("at ", StringComparison.Ordinal) && key.IndexOf('/') > 3) now.Changes[key.Substring(3)] = value;
        }
        loads.RemoveAll(l => string.IsNullOrEmpty(l.Unit) || string.IsNullOrEmpty(l.Base) || string.IsNullOrEmpty(l.Key) || !l.Key.StartsWith(KeyStart, StringComparison.Ordinal));
        foreach (var l in loads) if (string.IsNullOrEmpty(l.Name)) l.Name = l.Key;
        return loads;
    }
}
