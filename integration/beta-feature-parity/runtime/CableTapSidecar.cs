using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Sest.RuntimeFixes;

// sest-cable-taps.json, beside a Dynamic Campaign Mod campaign's
// campaign.json (written by integration/world-sandbox/world_cable_taps.py,
// which says where each cable lies and why): for each side the player may
// take, the enemy cable DCM's cable-tap order names. Pure C#, no DCM types:
// WorldCableTap.cs copies one entry into DCM's CableTapDefinition. Any
// fault rejects the whole file with one reason; the campaign then keeps the
// "cableTap" its campaign.json gives.
internal sealed class CableTapSpec
{
    internal string Name, Sea, Story;
    internal double Lat, Lon;
}

internal static class CableTapSidecar
{
    internal const string FileName = "sest-cable-taps.json";
    internal const string Format = "1";
    private static readonly string[] RootKeys = { "format", "campaign", "note", "taps" };
    private static readonly string[] TapKeys = { "name", "sea", "story", "lat", "lon" };

    // The taps by player side, or null and an error; never throws. A file
    // written for another campaign id is refused.
    internal static Dictionary<string, CableTapSpec> Parse(string text, string campaignId, out string error)
    {
        error = null;
        try
        {
            var root = StormSidecar.ParseJson(text) as Dictionary<string, object>;
            if (root == null) throw new FormatException("the file is not a JSON object");
            Keys(root, "file", RootKeys, new[] { "format", "campaign", "taps" });
            if (Text(root, "format", "file", 8) != Format) throw new FormatException("format is not \"" + Format + "\"");
            string campaign = Text(root, "campaign", "file", 120);
            if (campaignId != null && campaign != campaignId)
                throw new FormatException("written for campaign " + campaign + ", not " + campaignId);
            if (root.TryGetValue("note", out var note) && !(note is string)) throw new FormatException("note must be text");
            var taps = root["taps"] as Dictionary<string, object> ?? throw new FormatException("taps must be an object");
            if (taps.Count < 1 || taps.Count > 8) throw new FormatException("taps must name 1 to 8 sides");
            var result = new Dictionary<string, CableTapSpec>(StringComparer.Ordinal);
            foreach (var pair in taps)
            {
                string side = pair.Key, where = "taps." + side;
                if (side.Length < 1 || side.Length > 16 || side.Any(c => !(c >= 'a' && c <= 'z' || c >= '0' && c <= '9' || c == '_' || c == '-')))
                    throw new FormatException(where + ": a side id is 1-16 of a-z, 0-9, _ and -");
                var row = pair.Value as Dictionary<string, object> ?? throw new FormatException(where + ": not an object");
                Keys(row, where, TapKeys, TapKeys);
                var tap = new CableTapSpec
                {
                    Name = Text(row, "name", where, 40),
                    Sea = Text(row, "sea", where, 40),
                    Story = Text(row, "story", where, 400),
                    Lat = Number(row, "lat", where, -90, 90),
                    Lon = Number(row, "lon", where, -360, 360),
                };
                result.Add(side, tap);
            }
            return result;
        }
        catch (Exception ex) when (ex is FormatException || ex is InvalidCastException || ex is KeyNotFoundException)
        {
            error = ex.Message;
            return null;
        }
    }

    private static void Keys(Dictionary<string, object> row, string where, string[] allowed, string[] required)
    {
        foreach (var k in row.Keys)
            if (Array.IndexOf(allowed, k) < 0) throw new FormatException(where + ": unknown key \"" + k + "\"");
        foreach (var k in required)
            if (!row.ContainsKey(k)) throw new FormatException(where + ": \"" + k + "\" is missing");
    }

    private static string Text(Dictionary<string, object> row, string key, string where, int most)
    {
        if (!(row[key] is string s) || s.Trim().Length == 0 || s.Length > most || s.Any(char.IsControl))
            throw new FormatException(where + ": " + key + " must be 1-" + most.ToString(CultureInfo.InvariantCulture) + " characters of text");
        return s;
    }

    private static double Number(Dictionary<string, object> row, string key, string where, double lo, double hi)
    {
        if (!(row[key] is double v) || double.IsNaN(v) || v < lo || v > hi)
            throw new FormatException(where + ": " + key + " must be a number from " + lo.ToString(CultureInfo.InvariantCulture) + " to " + hi.ToString(CultureInfo.InvariantCulture));
        return v;
    }
}
