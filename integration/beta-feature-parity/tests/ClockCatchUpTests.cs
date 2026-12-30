using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;

// Two steps in a slow frame at normal speed (ClockCatchUp.cs).
// ClockCatchUpTests.exe <flat references> <SEST.RuntimeFixes.dll>
static class ClockCatchUpTests
{
    const BindingFlags All = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static void Check(bool ok, string what) { checks++; if (!ok) throw new Exception("FAILED: " + what); }

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        Go(Assembly.LoadFrom(Path.GetFullPath(args[1])));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static void Go(Assembly rt)
    {
        Type type = rt.GetType("Sest.RuntimeFixes.ClockCatchUp", true);
        Func<string, int> steps = v => (int)type.GetMethod("Steps", All).Invoke(null, new object[] { v });
        Check(steps("2") == 2 && steps("4") == 4, "two to four steps");
        foreach (string v in new[] { "0", "1", "5", "-2", "x", "" }) Check(steps(v) == 0, "'" + v + "' is off");
        Func<float, float, int, float> longest = (g, c, s) => (float)type.GetMethod("Longest", All).Invoke(null, new object[] { g, c, s });
        const float game = 0.0333333f;
        Check(Math.Abs(longest(game, 1f, 2) - 2f / 30f) < 1e-6 && Math.Abs(longest(game, 0.5f, 2) - 2f / 30f) < 1e-6, "1x and slower: two steps");
        foreach (float c in new[] { 0f, 2f, 3f, 10f, 20f }) Check(longest(game, c, 2) == game, c + "x and pause: the game's own");
        Check(longest(0.2f, 1f, 2) == 0.2f, "a longer one of the game's stays");
        // The hook itself is on GameMain.Update, which only compiles in the game:
        // its line in the log shows it there.
        MethodInfo frame = typeof(SeaPower.GameMain).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);
        type.GetMethod("Start", All).Invoke(null, new object[] { typeof(SeaPower.GameMain).Assembly, "0" });
        Check(frame != null && Harmony.GetPatchInfo(frame) == null, "ClockCatchUp=0 puts no hook in");
        Console.WriteLine("ClockCatchUp: " + checks + " checks passed");
    }
}
