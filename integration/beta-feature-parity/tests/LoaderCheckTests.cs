using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Sest.RuntimeFixes;

// LoaderCheck: the rules here, and the plugin's own binding, reading of MNO
// Loader's table and file check on real files. The message box is only drawn
// in the game.
//   mono LoaderCheckTests.exe <flat> <SEST.RuntimeFixes.dll> <scratch folder>
namespace MNO.Loader
{
    // Stands in for MNO.Preparer's class; this test's assembly is not named
    // MNO.Preparer, so Roles must pass it over.
    public static class Preparer { public static string[] ClaimRoles() => new string[0]; }
}

static class LoaderCheckTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception(why); }

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]), scratch = Path.GetFullPath(args[2]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };

        // Where a loaded mod came from.
        Check(LoaderCheckRules.FromLoader(@"C:\Sea Power\BepInEx\cache\Keel-prepared\io.github.sest-hobby.mno-loader\3c4f\TestRange.dll"), "a copy in MNO Loader's cache folder is its own");
        Check(!LoaderCheckRules.FromLoader(@"D:\workshop\content\1286220\3857664985\plugins\MNO.Preparer.dll") && !LoaderCheckRules.FromLoader(null), "a published file is not");

        // MNO Loader's table.
        string H(char c) => new string(c, 64);
        var never = LoaderCheckRules.NeverAsPublished(new[] {
            H('a') + " adapter ClmBeta", H('b') + " hold: needs another game build", H('c') + " BepInEx pin Some Mod 1.0", H('d') + " BepInEx pin Ghost Shark 0.6.12; adapter GhostSharkEditor",
            H('e') + " nested loader entry", H('f') + " adapted companion X.dll", "short adapter X", "", null });
        Check(never.SetEquals(new[] { H('a'), H('b'), H('d'), H('f') }), "adapted and held images count, a pin or an entry alone does not");

        // The words.
        string one = LoaderCheckRules.Message(new[] { "TestRange" }), many = LoaderCheckRules.Message(new[] { "F", "B", "A", "C", "D", "E", "A" });
        Check(one.Contains("One mod runs without the changes") && one.Contains(": TestRange."), "one mod: " + one);
        Check(many.Contains("6 mods run") && many.Contains(": A, B, C, D and 2 more."), "many mods: " + many);
        Check(many.Contains("Close the game and start it again."), "it says what to do");

        // The plugin on the game's own types.
        var game = Assembly.LoadFrom(Path.Combine(refs, "Seapower-Scripts.dll"));
        var plugin = Assembly.LoadFrom(Path.GetFullPath(args[1])).GetType("Sest.RuntimeFixes.LoaderCheck", true);
        plugin.GetMethod("Bind", All).Invoke(null, new object[] { game });
        Check(plugin.GetField("messageBox", All).GetValue(null) != null, "the game's message box has every member the check fills");
        var menu = game.GetType("SeapowerUI.ViewModels.MenuSystemViewModel", true).GetMethod("Update", All, null, Type.EmptyTypes, null);
        Check(menu != null && menu.ReturnType == typeof(void), "MenuSystemViewModel.Update is there to follow");
        Check(game.GetType("SeapowerUI.MainMenuView", true).GetMember("Instance", All).Length == 1, "MainMenuView.Instance is there");
        Check(plugin.GetMethod("Roles", All).Invoke(null, new object[] { AppDomain.CurrentDomain.GetAssemblies() }) == null, "without MNO.Preparer there is no table and no message");

        Directory.CreateDirectory(scratch);
        string adapted = Path.Combine(scratch, "MissileControlMod.dll"), other = Path.Combine(scratch, "Other.dll");
        File.WriteAllText(adapted, "one"); File.WriteAllText(other, "two");
        string sha;
        using (var s = System.Security.Cryptography.SHA256.Create()) sha = BitConverter.ToString(s.ComputeHash(File.ReadAllBytes(adapted))).Replace("-", "").ToLowerInvariant();
        var found = (List<string>)plugin.GetMethod("Unfixed", All).Invoke(null, new object[] { new[] { adapted, other, Path.Combine(scratch, "gone.dll") }, new HashSet<string> { sha } });
        Check(found.SequenceEqual(new[] { "MissileControlMod" }), "a loaded file MNO Loader adapts is named, another or a missing one is not: " + string.Join(", ", found));

        Console.WriteLine("MNO Loader check: " + checks + " checks passed (rules, words, the game's message box and menu members, file check); no Unity, nothing drawn, no PC gameplay claim.");
    }
}
