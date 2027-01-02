using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Sest.RuntimeFixes;

// The player's own loadouts as the gallery's page reads them (no game types):
// what hangs on an aircraft or lies in a ship's cells, and the file's text.
internal static class GallerySheetRules
{
    internal const string FileName = "my-loadouts.js";

    internal sealed class Entry
    {
        internal string Unit, Kind, Name;
        internal readonly Dictionary<string, int> Stores = new Dictionary<string, int>(StringComparer.Ordinal);
        internal void Add(string id, int count)
        {
            if (string.IsNullOrEmpty(id) || count <= 0) return;
            Stores.TryGetValue(id, out int now);
            Stores[id] = now + count;
        }
    }

    // An own aircraft loadout: the base loadout's stations with the player's
    // changes. Null when the aircraft no longer has the base loadout.
    internal static Entry Aircraft(IDictionary<string, Dictionary<string, string>> data, OwnAirLoadsRules.Load load)
    {
        if (data == null || load.Deleted || !OwnAirLoadsRules.Loadouts(data).Contains(load.Base)) return null;
        var entry = new Entry { Unit = load.Unit, Kind = "aircraft", Name = load.Name };
        foreach (var place in OwnAirLoadsRules.Places(data))
        {
            string what = OwnAirLoadsRules.Now(data, load, place);
            // As Apply: a weapon the author has since taken off a place gives way to the base loadout's.
            if (what.Length > 0 && !place.Options.Contains(what)) what = OwnAirLoadsRules.Hung(data, load.Base, place.First);
            entry.Add(Round(data, what), place.Stations.Count);
        }
        return entry;
    }

    // "usaf_aim-120d|aim-120d-34" is a round and its rack; a DateBased_ name
    // is a list of rounds by year, of which a present-day mission gets the last.
    private static string Round(IDictionary<string, Dictionary<string, string>> data, string what)
    {
        string id = what.Split('|')[0].Trim();
        if (!id.StartsWith("DateBased_", StringComparison.OrdinalIgnoreCase)) return id;
        foreach (var section in data.Values)
            foreach (var x in section)
                if (string.Equals(x.Key, id, StringComparison.OrdinalIgnoreCase))
                    return (x.Value ?? "").Split('|', ',').Select(t => t.Trim()).LastOrDefault(t => t.Length > 0 && !double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out _)) ?? "";
        return "";
    }

    internal static Entry Ship(SavedLoadoutsRules.Saved saved)
    {
        var entry = new Entry { Unit = saved.Unit, Kind = "ship", Name = saved.Name };
        foreach (var pool in saved.Pools) foreach (var round in pool.Rounds) entry.Add(round.Key, round.Value);
        return entry;
    }

    // A script and not plain data: a browser lets a page opened from a folder
    // read no other file there. Plain ASCII, so no name can end the text early.
    internal static string Script(IEnumerable<Entry> entries, Func<string, string> name)
    {
        var text = new StringBuilder("// Written by MNO when the gallery is opened from the game: your own loadouts.\nwindow.MNO_MY_LOADOUTS={\"loadouts\":[");
        bool first = true;
        foreach (var e in entries)
        {
            text.Append(first ? "\n" : ",\n").Append("{\"unit\":").Append(Quote(e.Unit)).Append(",\"kind\":").Append(Quote(e.Kind)).Append(",\"name\":").Append(Quote(e.Name)).Append(",\"stores\":[");
            text.Append(string.Join(",", e.Stores.Select(s => "[" + Quote(s.Key) + "," + s.Value.ToString(CultureInfo.InvariantCulture) + "," + Quote(name(s.Key)) + "]"))).Append("]}");
            first = false;
        }
        return text.Append("\n]};\n").ToString();
    }

    private static string Quote(string value)
    {
        var text = new StringBuilder("\"");
        foreach (char c in value ?? "")
            if (c >= ' ' && c < 127 && c != '"' && c != '\\' && c != '<') text.Append(c);
            else text.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
        return text.Append('"').ToString();
    }
}
