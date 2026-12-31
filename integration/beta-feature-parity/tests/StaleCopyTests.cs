using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Sest.RuntimeFixes;

// MNO's whole copies of other authors' unit files (runtime/StaleCopies.cs,
// StaleCopyRules.cs, CopiesData.g.cs from tools/build_copy_manifest.py).
//   every recorded copy: the fingerprints are those of the edition's file and
//     of the captured author's file, and the author's file read as the game
//     reads it (a copy of IniHandler.ReadFileToIni's rules) plus MNO's changes
//     is, key for key, what the game reads from MNO's copy
//   an author's update (a new key, a changed value, a renamed section): the
//     author's file is chosen and the result is the author's new unit with
//     MNO's changes on top
//   the cases that keep MNO's copy
//   the game members the hooks take
//   mono StaleCopyTests.exe <flat refs> SEST.RuntimeFixes.dll <repository root> <scratch folder>
static class StaleCopyTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception("FAILED: " + why); }

    // One file read as SeaPower.IniHandler.ReadFileToIni reads it (decompiled
    // from the stable beta; its type cannot start outside Unity): comment
    // lines, "//" and "#" tails, a section named twice read once, the first
    // value of a key kept, keys without case.
    static Dictionary<string, Dictionary<string, string>> GameRead(string path)
    {
        var ini = new Dictionary<string, Dictionary<string, string>>();
        Dictionary<string, string> current = null;
        var seen = new List<string>();
        foreach (string raw in File.ReadAllLines(path))
        {
            string text = raw.Trim();
            if (Regex.IsMatch(text, "^(//|#|;)")) continue;
            text = text.Split(new[] { "//", "#" }, StringSplitOptions.None)[0].Trim();
            Match match = Regex.Match(text, "^\\[(.+)\\]");
            if (match.Success)
            {
                string name = match.Groups[1].Value;
                if (Regex.Match(name, "^[ =\\-*]").Success || seen.Contains(name)) { current = null; continue; }
                if (ini.ContainsKey(name)) { current = ini[name]; continue; }
                current = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                seen.Add(name);
                ini.Add(name, current);
                continue;
            }
            if (current == null) continue;
            string[] parts = text.Split('=');
            if (parts.Length < 2) continue;
            string key = parts[0].Trim(), value = string.Join("=", parts.Skip(1).Select(x => x.Trim()));
            if (!current.ContainsKey(key)) current.Add(key, value);
        }
        return ini;
    }

    static string Differs(Dictionary<string, Dictionary<string, string>> a, Dictionary<string, Dictionary<string, string>> b)
    {
        foreach (var s in a)
        {
            if (!b.TryGetValue(s.Key, out var other)) { if (s.Value.Count > 0) return "[" + s.Key + "] only on one side"; continue; }
            foreach (var k in s.Value)
                if (!other.TryGetValue(k.Key, out string v) || v != k.Value) return "[" + s.Key + "] " + k.Key + ": " + k.Value + " / " + (v ?? "(none)");
        }
        return null;
    }
    static string Unequal(Dictionary<string, Dictionary<string, string>> a, Dictionary<string, Dictionary<string, string>> b) => Differs(a, b) ?? Differs(b, a);

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]), root = Path.GetFullPath(args[2]), work = Path.GetFullPath(args[3]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        var game = Assembly.LoadFrom(Path.Combine(refs, "Seapower-Scripts.dll"));
        var rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        var iniType = game.GetType("SeaPower.IniHandler", true);
        Check(iniType.GetMethod("ReadFileToIni", All) != null, "the game still reads unit files through IniHandler.ReadFileToIni");
        Directory.CreateDirectory(work);

        // The hooks' members on this game build.
        var stale = rt.GetType("Sest.RuntimeFixes.StaleCopies", true);
        try { stale.GetMethod("Bind", All).Invoke(null, new object[] { game }); }
        catch (TargetInvocationException e) { throw new Exception("FAILED: StaleCopies.Bind on this game build: " + e.InnerException.Message); }
        checks++;
        var getFile = (MethodInfo)stale.GetField("getFile", All).GetValue(null);
        Check(getFile.DeclaringType.FullName == "SeaPower.FileManager" && getFile.GetParameters()[0].Name == "path", "FileManager.GetFile(string path, ...): the postfix takes path by name");
        Check(iniType.GetField("_filePath", All)?.FieldType == typeof(string), "IniHandler._filePath, which the open postfix takes");
        foreach (string hook in new[] { "Resolved", "Opened", "Reset" }) Check(stale.GetMethod(hook, All) != null, "StaleCopies." + hook);
        Check((string)rt.GetType("Sest.RuntimeFixes.CopiesData", true).GetField("Sha256", All).GetValue(null) == CopiesData.Sha256, "the Runtime under test carries this list");

        // Every recorded copy.
        var copies = StaleCopyRules.Read(CopiesData.Text);
        Check(copies.Count == CopiesData.Files && copies.Count >= 150, "the list reads back whole (" + copies.Count + " copies)");
        string dist = Path.Combine(root, "integration", "dist", "SEST_Integration"), mods = Path.Combine(root, "mods-source");
        int keys = 0;
        foreach (var copy in copies.Values)
        {
            string folder = Path.Combine(mods, copy.Mod, Path.GetDirectoryName(copy.Path));
            string theirs = Directory.GetFiles(folder).Single(f => string.Equals(Path.GetFileName(f), Path.GetFileName(copy.Path), StringComparison.OrdinalIgnoreCase));
            string mine = Directory.GetFiles(Path.Combine(dist, Path.GetDirectoryName(copy.Path))).SingleOrDefault(f => string.Equals(Path.GetFileName(f), Path.GetFileName(copy.Path), StringComparison.OrdinalIgnoreCase));
            Check(mine != null, copy.Path + " is in the edition");
            Check(StaleCopyRules.Fingerprint(File.ReadAllBytes(mine), out _) == copy.Mine, copy.Path + ": the fingerprint of MNO's copy");
            Check(StaleCopyRules.Fingerprint(File.ReadAllBytes(theirs), out bool directives) == copy.Theirs && !directives, copy.Path + ": the fingerprint of the author's file");
            var data = GameRead(theirs);
            keys += StaleCopyRules.Apply(data, copy);
            string off = Unequal(data, GameRead(mine));
            Check(off == null, copy.Path + ": the author's file plus MNO's changes is MNO's copy; " + off);
            Check(StaleCopyRules.Apply(data, copy) == 0, copy.Path + ": a second pass changes nothing");
            // Unchanged author's file: MNO's copy stays.
            Check(StaleCopyRules.Judge(copy, mine, new[] { mine, theirs }, File.ReadAllBytes, out string why) == null && why == null, copy.Path + ": an unchanged author's file keeps MNO's copy");
        }

        // An author's update, on a hull with a supply block or reload lines.
        var hull = copies.Values.Where(c => c.Path.StartsWith("vessels/") && c.Changes.Count(x => x.Set) >= 5).OrderBy(c => c.Path, StringComparer.Ordinal).First();
        string copyFile = Directory.GetFiles(Path.Combine(dist, "vessels")).Single(f => string.Equals(Path.GetFileName(f), Path.GetFileName(hull.Path), StringComparison.OrdinalIgnoreCase));
        string source = Directory.GetFiles(Path.Combine(mods, hull.Mod, "vessels")).Single(f => string.Equals(Path.GetFileName(f), Path.GetFileName(hull.Path), StringComparison.OrdinalIgnoreCase));
        string authorDir = Path.Combine(work, hull.Mod, "vessels"), otherDir = Path.Combine(work, "1111111111", "vessels");
        Directory.CreateDirectory(authorDir); Directory.CreateDirectory(otherDir);
        string updated = Path.Combine(authorDir, Path.GetFileName(hull.Path));
        var before = GameRead(source);
        string firstSection = before.First(s => s.Value.Count > 0 && !hull.Changes.Any(c => c.Section == s.Key)).Key;
        string firstKey = before[firstSection].Keys.First();
        var text = File.ReadAllLines(source).ToList();
        int at = text.FindIndex(l => l.Trim().StartsWith("[" + firstSection + "]"));
        int line = text.FindIndex(at + 1, l => l.Trim().StartsWith(firstKey));
        text[line] = firstKey + "=ChangedByTheAuthor";
        text.Add("[AddedByTheAuthor]");
        text.Add("NewKey=1");
        File.WriteAllLines(updated, text);
        string chosen = StaleCopyRules.Judge(hull, copyFile, new[] { copyFile, updated }, File.ReadAllBytes, out _);
        Check(chosen == updated, hull.Path + ": the author's changed file is read in place of MNO's copy");
        var now = GameRead(updated);
        Check(StaleCopyRules.Apply(now, hull) >= 5, "MNO's changes go on top of it");
        Check(now[firstSection][firstKey] == "ChangedByTheAuthor" && now["AddedByTheAuthor"]["NewKey"] == "1", "the author's new value and new section come through");
        foreach (var c in hull.Changes.Where(c => c.Set)) Check(now[c.Section][c.Key] == c.Value, "MNO's [" + c.Section + "] " + c.Key + " is kept");
        var expected = GameRead(copyFile);
        expected[firstSection][firstKey] = "ChangedByTheAuthor";
        expected["AddedByTheAuthor"] = new Dictionary<string, string> { ["NewKey"] = "1" };
        Check(Unequal(now, expected) == null, "the result is MNO's copy with exactly the author's two changes: " + Unequal(now, expected));
        // A comment or a blank line is no change.
        File.WriteAllLines(updated, new[] { "// a note by the author", "" }.Concat(File.ReadAllLines(source)).Select(l => l + "  "));
        Check(StaleCopyRules.Judge(hull, copyFile, new[] { copyFile, updated }, File.ReadAllBytes, out _) == null, "comments, blank lines and trailing spaces are no change");

        // What keeps MNO's copy.
        File.WriteAllLines(updated, text);
        string other = Path.Combine(otherDir, Path.GetFileName(hull.Path));
        File.WriteAllLines(other, text);
        Check(StaleCopyRules.Judge(hull, copyFile, new[] { copyFile }, File.ReadAllBytes, out _) == null, "the author's mod is not on: MNO's copy stays");
        Check(StaleCopyRules.Judge(hull, copyFile, new[] { copyFile, other, updated }, File.ReadAllBytes, out _) == null, "another mod's file lies between: MNO's copy stays");
        Check(StaleCopyRules.Judge(hull, other, new[] { other, copyFile, updated }, File.ReadAllBytes, out _) == null, "another mod's file on top is left alone");
        Check(StaleCopyRules.Judge(hull, updated, new[] { updated }, File.ReadAllBytes, out _) == null, "the author's file on top is left alone");
        string edited = Path.Combine(work, "edited.ini");
        File.WriteAllLines(edited, File.ReadAllLines(copyFile).Concat(new[] { "[Local]", "Edit=1" }));
        Check(StaleCopyRules.Judge(hull, edited, new[] { edited, updated }, File.ReadAllBytes, out _) == null, "a copy that is not the one the list was made from stays");
        File.WriteAllLines(updated, new[] { "#!alias other_unit" }.Concat(text));
        Check(StaleCopyRules.Judge(hull, copyFile, new[] { copyFile, updated }, File.ReadAllBytes, out string said) == null && said.Contains("#! directives"), "an author's file with #! directives keeps MNO's copy and says so");
        Check(StaleCopyRules.Judge(hull, copyFile, new[] { copyFile, Path.Combine(authorDir, "gone.ini") }, f => File.Exists(f) ? File.ReadAllBytes(f) : null, out _) == null, "an author's file that cannot be read keeps MNO's copy");

        // A key MNO left out goes only while it still has the value MNO saw.
        var dropper = new StaleCopyRules.Copy();
        dropper.Changes.Add(new StaleCopyRules.Change(false, "A", "Old", "1"));
        var d1 = new Dictionary<string, Dictionary<string, string>> { ["A"] = new Dictionary<string, string> { ["Old"] = "1", ["Keep"] = "2" } };
        var d2 = new Dictionary<string, Dictionary<string, string>> { ["A"] = new Dictionary<string, string> { ["Old"] = "5" } };
        Check(StaleCopyRules.Apply(d1, dropper) == 1 && !d1["A"].ContainsKey("Old") && d1["A"]["Keep"] == "2", "a key MNO left out is taken out");
        Check(StaleCopyRules.Apply(d2, dropper) == 0 && d2["A"]["Old"] == "5", "unless the author has given it a new value");
        Check(StaleCopyRules.Normal("\\Vessels\\X.INI") == "vessels/x.ini" && StaleCopyRules.Normal("/vessels/x.ini") == "vessels/x.ini", "paths are compared as the game asks for them");

        Console.WriteLine("Copied unit files: " + checks + " checks passed (" + copies.Count + " copies read by the game's rules, " + keys
            + " changed keys put back key for key; an author's update, and what keeps MNO's copy; FileManager.GetFile, GetAllMatchingFiles and IniHandler.invalidateCache bound); no Unity, no PC gameplay claim.");
    }
}
