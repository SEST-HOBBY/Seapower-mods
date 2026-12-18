using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace Sest.RuntimeFixes;

// Cached real-world weather for MNO missions: the files
// tools/fetch_live_weather.py writes (format mno-live-weather/1) into
// LocalLow\Triassic Games\Sea Power\SEST\live-weather\. The game never goes
// online: a player (or the PC's scheduled task) fetches beforehand, and the
// runtime only reads what is on disk. Pure C# apart from the folder scan.
//
// The tool already turns the source's numbers into the game's terms (sea
// state 0-12 from wind and wave height, eight wind points, cloud cover names
// the game accepts, fog from visibility), so the mapping is in one place and
// tested in Python (tools/tests/test_fetch_live_weather.py). Every hour
// keeps the measured numbers too, for the forecast text and Tacview.
//
// Time: a reanalysis or forecast that covers the mission's own clock is used
// hour for hour ("exact"). Otherwise (a 2028 scenario played with today's
// weather) the series is played from the first hour whose time of day is the
// mission start's ("anchored"), so night and day still match.
internal sealed class LiveWeatherFile
{
    internal const string Format = "mno-live-weather/1";
    internal string Path, Name, Kind, Source, Licence;
    internal DateTime Retrieved;
    internal double Lat, Lon, RadiusNm;
    internal readonly List<DateTime> Utc = new List<DateTime>();
    internal readonly List<MetocState> Hours = new List<MetocState>();

    // The tool's source already says forecast or reanalysis.
    internal string SourceLine => Source + ", retrieved " + Retrieved.ToString("yyyy-MM-dd HH:mm'Z'", CultureInfo.InvariantCulture);
}

internal static class MetocLive
{
    internal const string FolderName = "live-weather";

    // null and an error on any problem; never throws.
    internal static LiveWeatherFile Parse(string text, out string error)
    {
        error = null;
        try
        {
            var root = StormSidecar.ParseJson(text) as Dictionary<string, object> ?? throw new FormatException("not a JSON object");
            string S(Dictionary<string, object> o, string k, bool required = true)
            {
                if (!o.TryGetValue(k, out var v) || v == null) { if (required) throw new FormatException(k + " missing"); return null; }
                return v as string ?? throw new FormatException(k + " is not text");
            }
            double D(Dictionary<string, object> o, string k, double lo, double hi, bool required = true)
            {
                if (!o.TryGetValue(k, out var v) || v == null) { if (required) throw new FormatException(k + " missing"); return double.NaN; }
                if (!(v is double d) || d < lo || d > hi) throw new FormatException(k + " must be a number from " + lo + " to " + hi);
                return d;
            }
            bool B(Dictionary<string, object> o, string k) => o.TryGetValue(k, out var v) && v is bool b ? b : throw new FormatException(k + " must be true or false");
            if (S(root, "format") != LiveWeatherFile.Format) throw new FormatException("format is not " + LiveWeatherFile.Format);
            var f = new LiveWeatherFile
            {
                Kind = S(root, "kind"), Source = S(root, "source"), Licence = S(root, "licence"), Name = S(root, "name", false) ?? "",
                Lat = D(root, "lat", -90, 90), Lon = D(root, "lon", -180, 180), RadiusNm = D(root, "radius_nm", 1, 1000),
                Retrieved = Utc(S(root, "retrieved_utc"), "retrieved_utc"),
            };
            if (f.Kind != "forecast" && f.Kind != "reanalysis") throw new FormatException("kind must be forecast or reanalysis");
            var hours = root.TryGetValue("hours", out var h) ? h as List<object> : null;
            if (hours == null || hours.Count < 1 || hours.Count > 24 * 32) throw new FormatException("hours must hold 1 to 768 hours");
            DateTime last = DateTime.MinValue;
            foreach (var item in hours)
            {
                var o = item as Dictionary<string, object> ?? throw new FormatException("an hour is not an object");
                var t = Utc(S(o, "utc"), "utc");
                if (last != DateTime.MinValue && t != last.AddHours(1)) throw new FormatException("hours must run forward one hour apart");
                last = t;
                string wind = S(o, "wind_from");
                if (Array.IndexOf(Metoc.Points, wind) < 0) throw new FormatException("wind_from must be one of N NE E SE S SW W NW");
                string clouds = S(o, "clouds");
                if (Array.IndexOf(LocalWeatherPolicy.CloudCovers, clouds) < 0) throw new FormatException("clouds must be one of " + string.Join(" ", LocalWeatherPolicy.CloudCovers));
                f.Utc.Add(t);
                f.Hours.Add(new MetocState
                {
                    SeaState = (int)D(o, "sea_state", 0, 12), Wind = wind, WindKnots = D(o, "wind_kt", 0, 200), GustKnots = D(o, "gust_kt", 0, 250, false),
                    WaveMetres = D(o, "wave_m", 0, 30, false), VisibilityKm = D(o, "vis_km", 0, 100, false),
                    Rain = B(o, "rain"), Snow = B(o, "snow"), Thunder = B(o, "thunder"), Fog = B(o, "fog"), Clouds = clouds,
                });
            }
            return f;
        }
        catch (Exception e)
        {
            error = e.Message;
            return null;
        }
    }

    private static DateTime Utc(string s, string what)
    {
        if (!DateTime.TryParseExact(s, "yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var t))
            throw new FormatException(what + " must read like 2026-12-18T06:00:00Z");
        return DateTime.SpecifyKind(t, DateTimeKind.Utc);
    }

    // Great-circle nautical miles.
    internal static double DistanceNm(double lat1, double lon1, double lat2, double lon2)
    {
        double r = Math.PI / 180, dLat = (lat2 - lat1) * r, dLon = (lon2 - lon1) * r;
        double a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) + Math.Cos(lat1 * r) * Math.Cos(lat2 * r) * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        return 3440.065 * 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
    }

    // The nearest file whose area covers the point; null when none does.
    internal static LiveWeatherFile Choose(IEnumerable<LiveWeatherFile> files, double lat, double lon) =>
        files.Where(f => f != null && DistanceNm(f.Lat, f.Lon, lat, lon) <= f.RadiusNm)
             .OrderBy(f => DistanceNm(f.Lat, f.Lon, lat, lon)).ThenByDescending(f => f.Retrieved).FirstOrDefault();

    // Where in the file the mission starts: the exact hour when the file
    // covers the mission clock (Exact), else the first hour with the same time
    // of day as the start; -1 when neither exists.
    internal static int Anchor(LiveWeatherFile f, DateTime missionStart, out bool exact)
    {
        exact = false;
        if (f == null || f.Utc.Count == 0) return -1;
        var start = DateTime.SpecifyKind(missionStart, DateTimeKind.Utc);
        if (start >= f.Utc[0] && start < f.Utc[f.Utc.Count - 1].AddHours(1))
        {
            exact = true;
            int i = f.Utc.FindLastIndex(t => t <= start);
            return Math.Max(0, i);
        }
        return f.Utc.FindIndex(t => t.Hour == start.Hour);
    }

    // The state at a time after the start (hour steps; null past the end).
    internal static bool At(LiveWeatherFile f, int anchor, DateTime missionStart, DateTime clock, out MetocState state, out int index)
    {
        state = default;
        index = -1;
        if (f == null || anchor < 0) return false;
        double hours = (clock - missionStart).TotalHours;
        if (hours < 0) hours = 0;
        index = anchor + (int)Math.Floor(hours + (missionStart.Minute + missionStart.Second / 60.0) / 60.0);
        if (index < 0 || index >= f.Hours.Count) return false;
        state = f.Hours[index];
        return true;
    }

    // Every valid file in the folder (bad ones are reported once each).
    internal static List<LiveWeatherFile> Load(string folder, Action<string> report)
    {
        var list = new List<LiveWeatherFile>();
        if (folder == null || !Directory.Exists(folder)) return list;
        foreach (string path in Directory.GetFiles(folder, "*.json").OrderBy(p => p, StringComparer.Ordinal))
        {
            try
            {
                var info = new FileInfo(path);
                if (info.Length > 4 * 1024 * 1024) { report?.Invoke(info.Name + ": larger than 4 MB, skipped"); continue; }
                var f = Parse(File.ReadAllText(path), out string error);
                if (f == null) { report?.Invoke(info.Name + ": " + error + "; skipped"); continue; }
                f.Path = path;
                list.Add(f);
            }
            catch (Exception e) { report?.Invoke(System.IO.Path.GetFileName(path) + ": " + e.GetType().Name + ": " + e.Message + "; skipped"); }
        }
        return list;
    }
}
