using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Sest.RuntimeFixes;

// The gridded weather data sets on disk (WeatherGridRules.cs has the format
// and the sampling): every *.json in
// LocalLow\Triassic Games\Sea Power\SEST\weather-grids\, written beforehand
// by tools/fetch_weather_grid.py. The game never goes online.
//
// At each mission start the folder is listed and every file's header read
// (its numbers are skipped, not parsed); the file whose lattice holds the
// mission's map centre deepest inside it is then read in full, once: a file
// stays in memory, by its path, size and time stamp, until another replaces
// it, so replaying or reloading a mission reads nothing again. A file that
// does not read is reported once in the log and passed over.
internal static class WeatherGrids
{
    internal const string FolderName = "weather-grids";
    internal const long MaxBytes = 32L * 1024 * 1024;

    private static string keptKey;
    private static WeatherGrid kept;
    // Headers already read this session, by path, size and time stamp.
    private static readonly Dictionary<string, WeatherGrid> headers = new Dictionary<string, WeatherGrid>(StringComparer.Ordinal);

    private static string KeyOf(FileInfo info) => info.FullName + "|" + info.Length + "|" + info.LastWriteTimeUtc.Ticks;

    // Every readable header in the folder (Path set), in name order.
    internal static List<WeatherGrid> Headers(string folder, Action<string> report)
    {
        var list = new List<WeatherGrid>();
        if (folder == null || !Directory.Exists(folder)) return list;
        foreach (string path in Directory.GetFiles(folder, "*.json").OrderBy(p => p, StringComparer.Ordinal))
        {
            try
            {
                var info = new FileInfo(path);
                if (info.Length > MaxBytes) { report?.Invoke(info.Name + ": larger than 32 MB, skipped"); continue; }
                string key = KeyOf(info);
                if (!headers.TryGetValue(key, out var g))
                {
                    g = WeatherGrid.Parse(File.ReadAllText(path), true, out string error);
                    if (g == null) { report?.Invoke(info.Name + ": " + error + "; skipped"); continue; }
                    g.Path = path;
                    if (headers.Count > 256) headers.Clear();
                    headers[key] = g;
                }
                list.Add(g);
            }
            catch (Exception e) { report?.Invoke(Path.GetFileName(path) + ": " + e.GetType().Name + ": " + e.Message + "; skipped"); }
        }
        return list;
    }

    // A file in full (from memory when it is the one kept); null and a report when it does not read.
    internal static WeatherGrid Read(string path, Action<string> report)
    {
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists) return null;
            string key = KeyOf(info);
            if (kept != null && key == keptKey) return kept;
            if (info.Length > MaxBytes) { report?.Invoke(info.Name + ": larger than 32 MB, skipped"); return null; }
            var g = WeatherGrid.Parse(File.ReadAllText(path), false, out string error);
            if (g == null) { report?.Invoke(info.Name + ": " + error + "; skipped"); return null; }
            g.Path = path;
            kept = g; keptKey = key;
            return g;
        }
        catch (Exception e)
        {
            report?.Invoke(Path.GetFileName(path) + ": " + e.GetType().Name + ": " + e.Message + "; skipped");
            return null;
        }
    }

    // The data set for a mission centred there, read in full; null when no file covers it.
    internal static WeatherGrid For(string folder, double lat, double lon, Action<string> report)
    {
        var list = Headers(folder, report);
        while (list.Count > 0)
        {
            var pick = WeatherGrid.Choose(list, lat, lon);
            if (pick == null) return null;
            var full = Read(pick.Path, report);
            if (full != null) return full;
            list.Remove(pick);   // its numbers do not read: the next best
        }
        return null;
    }

    // A file by name (a save's), read in full; null when it is gone or does not read.
    internal static WeatherGrid Named(string folder, string fileName, Action<string> report)
    {
        if (string.IsNullOrEmpty(folder) || string.IsNullOrEmpty(fileName) || fileName.IndexOfAny(new[] { '/', '\\', ':' }) >= 0) return null;
        return Read(Path.Combine(folder, fileName), report);
    }
}
