using System;
using System.Collections.Generic;
using System.Security.Cryptography;

namespace Sest.RuntimeFixes;

// The rules of StaleCopies.cs, without the game: reading the recorded copies
// (CopiesData.g.cs, tools/build_copy_manifest.py), the fingerprint of a unit
// file, and putting MNO's changes on top of the author's data.
internal static class StaleCopyRules
{
    internal sealed class Change
    {
        internal readonly bool Set;
        internal readonly string Section, Key, Value;
        internal Change(bool set, string section, string key, string value) { Set = set; Section = section; Key = key; Value = value; }
    }

    internal sealed class Copy
    {
        internal string Path, Mod, Theirs, Mine;
        internal readonly List<Change> Changes = new List<Change>();
    }

    // Path (lowercase, forward slashes, no leading slash) -> the copy.
    internal static Dictionary<string, Copy> Read(string text)
    {
        var all = new Dictionary<string, Copy>(StringComparer.Ordinal);
        Copy current = null;
        foreach (string line in text.Split('\n'))
        {
            string[] f = line.Split('\t');
            if (f.Length == 5 && f[0] == "F") all[f[1]] = current = new Copy { Path = f[1], Mod = f[2], Theirs = f[3], Mine = f[4] };
            else if (f.Length == 4 && current != null && (f[0] == "+" || f[0] == "-")) current.Changes.Add(new Change(f[0] == "+", f[1], f[2], f[3]));
            else if (line.Length > 0) throw new FormatException("copies list: " + line);
        }
        return all;
    }

    internal static string Normal(string path) => (path ?? string.Empty).Replace('\\', '/').TrimStart('/').ToLowerInvariant();

    private static bool Trimmed(byte b) => b == 0x20 || b == 0x09 || b == 0xEF || b == 0xBB || b == 0xBF;

    // The lines that count, as tools/build_copy_manifest.py content(): trimmed,
    // no blank lines, no comment lines. directives: a #! line is among them.
    internal static string Fingerprint(byte[] raw, out bool directives)
    {
        directives = false;
        using (var sha = SHA256.Create())
        {
            var newline = new byte[] { 0x0A };
            bool first = true;
            int at = 0;
            var line = new List<byte>(256);
            while (at <= raw.Length)
            {
                if (at < raw.Length && raw[at] != 0x0A) { if (raw[at] != 0x0D) line.Add(raw[at]); at++; continue; }
                at++;
                int from = 0, to = line.Count;
                while (from < to && Trimmed(line[from])) from++;
                while (to > from && Trimmed(line[to - 1])) to--;
                int n = to - from;
                bool skip = n == 0 || line[from] == (byte)';' || (n >= 2 && line[from] == (byte)'/' && line[from + 1] == (byte)'/')
                    || (line[from] == (byte)'#' && !(n >= 2 && line[from + 1] == (byte)'!'));
                if (!skip)
                {
                    if (line[from] == (byte)'#') directives = true;
                    if (!first) sha.TransformBlock(newline, 0, 1, null, 0);
                    byte[] kept = line.GetRange(from, n).ToArray();
                    sha.TransformBlock(kept, 0, kept.Length, null, 0);
                    first = false;
                }
                line.Clear();
            }
            sha.TransformFinalBlock(new byte[0], 0, 0);
            return BitConverter.ToString(sha.Hash).Replace("-", "").ToLowerInvariant();
        }
    }

    // MNO's changes on the data the game read from the author's file. A set
    // key takes MNO's value (as MNO's whole copy gave it); a key MNO left out
    // goes only while it still has the value MNO saw. Returns how many keys
    // changed; a second pass over the same data changes nothing.
    internal static int Apply(Dictionary<string, Dictionary<string, string>> data, Copy copy)
    {
        int changed = 0;
        foreach (Change c in copy.Changes)
        {
            data.TryGetValue(c.Section, out var section);
            if (c.Set)
            {
                if (section == null) data[c.Section] = section = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                if (!section.TryGetValue(c.Key, out string now) || now != c.Value) { section[c.Key] = c.Value; changed++; }
            }
            else if (section != null && section.TryGetValue(c.Key, out string now) && now == c.Value)
            {
                section.Remove(c.Key);
                changed++;
            }
        }
        return changed;
    }

    // What to do with a copy, from the files the game would read for its path,
    // highest first. Null: keep MNO's copy (why says so when it is worth a log
    // line). Else the author's file to read in its place.
    internal static string Judge(Copy copy, string winner, IList<string> candidates, Func<string, byte[]> read, out string why)
    {
        why = null;
        int at = -1;
        for (int i = 0; i < candidates.Count; i++)
            if (string.Equals(Slashes(candidates[i]), Slashes(winner), StringComparison.OrdinalIgnoreCase)) { at = i; break; }
        if (at < 0 || at + 1 >= candidates.Count) return null;
        byte[] mine = read(winner);
        // Another mod's file on top, or a pack that is not the one this list was made from.
        if (mine == null || Fingerprint(mine, out _) != copy.Mine) return null;
        string next = candidates[at + 1];
        if (Slashes(next).IndexOf("/" + copy.Mod + "/", StringComparison.OrdinalIgnoreCase) < 0) return null;
        byte[] theirs = read(next);
        if (theirs == null) return null;
        if (Fingerprint(theirs, out bool directives) == copy.Theirs) return null;
        if (directives) { why = "its author's new file uses #! directives, so MNO's copy stays"; return null; }
        return next;
    }

    private static string Slashes(string path) => (path ?? string.Empty).Replace('\\', '/');
}
