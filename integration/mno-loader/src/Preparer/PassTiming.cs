// MNO Loader 1.2: where a Keel pass spends its time, for the load-time work
// (19 Dec 2026: Keel reported 4.9 to 9.9 s for this pack on the owner's PC,
// with no breakdown). Each pass rewrites one text file in Keel's cache folder
// for this pack (CacheRoot, BepInEx\cache\Keel-prepared\<PreparerId>\):
//
//   mno-timing.txt
//     format=2
//     begin-pass-ms=<BeginPass, including reading the game's Seapower-Scripts.dll>
//     native=<first 8 of the game build's SHA-256>
//     <ms>\t<decision>\t<Workshop folder or parent folder>\t<file>\t<at>\t<gap>     (one per Prepare, in Keel's order;
//       at: ms from the start of the pass to the call coming in, gap: ms since the call before it ended)
//
// Diagnostics only: nothing here changes a decision, Keel's report or a
// cached image, and every write is guarded, so a locked or read-only file
// costs the timing lines and nothing else.
using System;
using System.IO;
using System.Text;

namespace MNO.Loader;

internal sealed class PassTiming
{
    internal const string FileName = "mno-timing.txt";

    private readonly string path;

    private PassTiming(string path) { this.path = path; }

    internal static PassTiming Begin(string cacheRoot, long beginPassMs, string nativeSha)
    {
        try {
            string file = Path.Combine(cacheRoot, FileName);
            var text = new StringBuilder();
            text.Append("format=2\n");
            text.Append("begin-pass-ms=").Append(beginPassMs).Append('\n');
            text.Append("native=").Append(String.IsNullOrEmpty(nativeSha) ? "(none)" : nativeSha.Substring(0, Math.Min(8, nativeSha.Length))).Append('\n');
            File.WriteAllText(file, text.ToString(), new UTF8Encoding(false));
            return new PassTiming(file);
        }
        catch {
            return null;
        }
    }

    internal void Prepared(long ms, string decision, string source, long at, long gap)
    {
        try {
            string file = Path.GetFileName(source) ?? "";
            string folder = new FileInfo(source).Directory?.Name ?? "";
            File.AppendAllText(path, ms + "\t" + Clean(decision) + "\t" + Clean(folder) + "\t" + Clean(file) + "\t" + at + "\t" + gap + "\n", new UTF8Encoding(false));
        }
        catch {
        }
    }

    private static string Clean(string value) => (value ?? "").Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');
}
