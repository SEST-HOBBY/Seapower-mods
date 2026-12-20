using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;

// P-6 / T-6 (ui/ChainTimingProbe.cs): the opt-in chain timing under Mono with
// real Harmony, on stand-in methods (no Unity, no game step):
//  - three other-owner prefixes and postfixes that busy-wait known times: the
//    prefix chain, body and postfix chain shares are each within 1 ms;
//  - a base call inside an override is timed on its own target, and a target
//    that runs itself again is counted once, as nested;
//  - a skipping bool prefix makes the call "original skipped";
//  - 1,000,000 timed calls allocate nothing;
//  - long-step records are bounded and reported;
//  - with the flag absent nothing is patched on the seven game targets.
//   mono ChainTimingProbeTests.exe <flat refs> SEST.ContactsFix.dll
static class ChainTimingProbeTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception("FAILED: " + why); }
    static Type probe;

    static void Busy(double ms) { long end = Stopwatch.GetTimestamp() + (long)(ms * Stopwatch.Frequency / 1000.0); while (Stopwatch.GetTimestamp() < end) { } }
    static double Ms(long ticks) => ticks * 1000.0 / Stopwatch.Frequency;

    [MethodImpl(MethodImplOptions.NoInlining)] public static void Timed() { Busy(3); }
    public static void Pre1() { Busy(2); }
    public static void Pre2() { Busy(2); }
    public static void Pre3() { Busy(2); }
    public static void Post1() { Busy(1); }
    public static void Post2() { Busy(1); }
    public static void Post3() { Busy(1); }

    public class Base { [MethodImpl(MethodImplOptions.NoInlining)] public virtual void Step() { Busy(2); } }
    public class Derived : Base { [MethodImpl(MethodImplOptions.NoInlining)] public override void Step() { Busy(1); base.Step(); } }
    [MethodImpl(MethodImplOptions.NoInlining)] public static void Recurse(int n) { if (n > 0) Recurse(n - 1); }

    [MethodImpl(MethodImplOptions.NoInlining)] public static int Skipped() { return 1; }
    public static bool Refuse() { return false; }

    static int sink;
    [MethodImpl(MethodImplOptions.NoInlining)] public static void Cheap() { sink++; }

    static object Chain(int i) => ((IList)probe.GetProperty("Chains", All).GetValue(null))[i];
    static long L(object o, string f) => (long)o.GetType().GetField(f, All).GetValue(o);
    static void StepBegin() => probe.GetMethod("StepBegin", All).Invoke(null, null);
    static void EndStep(long ticks, int frame) => probe.GetMethod("EndStep", All).Invoke(null, new object[] { ticks, frame });
    static List<string> Lines() => (List<string>)probe.GetMethod("Lines", All).Invoke(null, null);

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        var ui = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        probe = ui.GetType("Sest.UiFixes.ChainTimingProbe", true);

        // Off by default: no flag file, so Install patches nothing on the game targets.
        string flag = (string)probe.GetMethod("FlagPath", All).Invoke(null, null);
        Check(Path.GetFileName(flag) == "step-probe-chains-v1.txt" && flag.Replace('\\', '/').Contains("LocalLow/Triassic Games/Sea Power/SEST/"), "the opt-in flag file: " + flag);
        var gameTargets = (IList)probe.GetMethod("GameTargets", All).Invoke(null, null);
        Check(gameTargets.Count == 7, "the seven shared fixed-step targets resolve on this game build");
        if (!File.Exists(flag))
        {
            try { probe.GetMethod("Install", All).Invoke(null, null); }
            catch (TargetInvocationException) { }   // its one log line needs Unity's Debug.Log
            Check(!(bool)probe.GetProperty("Enabled", All).GetValue(null), "flag absent: not enabled");
            foreach (object t in gameTargets)
            {
                var m = (MethodBase)t.GetType().GetProperty("Value").GetValue(t);
                var info = Harmony.GetPatchInfo(m);
                Check(info == null || !info.Owners.Contains("io.github.sest-hobby.step-probe-chains"), "flag absent: no probe patch on " + m.DeclaringType.Name + "." + m.Name);
            }
        }
        else Console.WriteLine("NOTE: " + flag + " exists on this machine; the off-by-default check is not run");

        var other = new Harmony("test.other-mod");
        MethodInfo M(string name) => typeof(ChainTimingProbeTests).GetMethod(name, All);
        var timed = M(nameof(Timed));
        foreach (var p in new[] { "Pre1", "Pre2", "Pre3" }) other.Patch(timed, prefix: new HarmonyMethod(M(p)));
        foreach (var p in new[] { "Post1", "Post2", "Post3" }) other.Patch(timed, postfix: new HarmonyMethod(M(p)));
        other.Patch(M(nameof(Skipped)), prefix: new HarmonyMethod(M(nameof(Refuse))));
        var baseStep = typeof(Base).GetMethod("Step"); var derivedStep = typeof(Derived).GetMethod("Step");
        var targets = new List<KeyValuePair<string, MethodBase>> {
            new KeyValuePair<string, MethodBase>("Timed", timed), new KeyValuePair<string, MethodBase>("Base.Step", baseStep),
            new KeyValuePair<string, MethodBase>("Derived.Step", derivedStep), new KeyValuePair<string, MethodBase>("Recurse", M(nameof(Recurse))),
            new KeyValuePair<string, MethodBase>("Skipped", M(nameof(Skipped))), new KeyValuePair<string, MethodBase>("Cheap", M(nameof(Cheap))) };
        var harmony = new Harmony("io.github.sest-hobby.step-probe-chains");
        probe.GetMethod("InstallOn", All).Invoke(null, new object[] { harmony, targets });
        Check((bool)probe.GetProperty("Enabled", All).GetValue(null), "installed on the stand-ins");
        var order = Harmony.GetPatchInfo(timed);
        Check(order.Prefixes.Max(p => p.priority) == int.MaxValue && order.Prefixes.Min(p => p.priority) == int.MinValue && order.Postfixes.Max(p => p.priority) == int.MaxValue
            && order.Finalizers.Single().priority == int.MinValue, "the probe brackets the other mods' patches by priority");

        // Shares, 5 calls: prefixes 6 ms, body 3 ms, postfixes 3 ms each call.
        StepBegin();
        for (int i = 0; i < 5; i++) Timed();
        var c = Chain(0);
        Check(L(c, "Calls") == 5 && L(c, "Skipped") == 0, "five timed calls");
        double pre = Ms(L(c, "Prefix")) / 5, body = Ms(L(c, "Body")) / 5, post = Ms(L(c, "Postfix")) / 5;
        Console.WriteLine("per call: prefix chain " + pre.ToString("F2") + " ms, body " + body.ToString("F2") + " ms, postfix chain " + post.ToString("F2") + " ms");
        Check(Math.Abs(pre - 6) <= 1 && Math.Abs(body - 3) <= 1 && Math.Abs(post - 3) <= 1, "prefix chain, body and postfix chain each within 1 ms");

        // A base call is timed on its own target; recursion is nested, not twice.
        var d = new Derived();
        for (int i = 0; i < 3; i++) d.Step();
        var dc = Chain(2); var bc = Chain(1);
        Check(L(dc, "Calls") == 3 && L(bc, "Calls") == 3 && L(dc, "Nested") == 0 && L(bc, "Nested") == 0, "override and base each counted once per call");
        Check(Math.Abs(Ms(L(dc, "Body")) / 3 - 3) <= 1 && Math.Abs(Ms(L(bc, "Body")) / 3 - 2) <= 1, "the override's body holds the base call; the base is timed on its own");
        Recurse(2);
        var rc = Chain(3);
        Check(L(rc, "Calls") == 1 && L(rc, "Nested") == 2, "a target that runs itself again: one call, two nested");

        // A skipping bool prefix.
        for (int i = 0; i < 4; i++) Skipped();
        var sc = Chain(4);
        Check(L(sc, "Calls") == 4 && L(sc, "Skipped") == 4 && L(sc, "Prefix") == 0 && L(sc, "Body") == 0 && L(sc, "Postfix") == 0, "original skipped: counted, no intervals");

        // 1,000,000 timed calls allocate nothing.
        for (int i = 0; i < 1000; i++) Cheap();
        GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
        long before = GC.GetTotalMemory(false); int collections = GC.CollectionCount(0);
        for (int i = 0; i < 1000000; i++) Cheap();
        long grown = GC.GetTotalMemory(false) - before;
        Check(L(Chain(5), "Calls") == 1001000, "every call counted");
        Check(GC.CollectionCount(0) == collections && grown < 64 * 1024, "1,000,000 calls: no collection, heap grew " + grown + " bytes");

        // Long steps: bounded records, reported.
        EndStep((long)(0.3 * Stopwatch.Frequency), 7);
        var lines = Lines();
        Check(lines.Count == 2 && lines[0].Contains("Timed 5x") && lines[0].Contains("Skipped 4x") && lines[0].Contains("original skipped 4") && lines[0].Contains("Recurse 1x") && lines[0].Contains("nested 2"),
            "the window line: " + lines[0]);
        Check(lines[1].Contains("seen=1; stored=1") && lines[1].Contains("frame 7 300.0 ms") && lines[1].Contains("Timed 5x"), "the long-step line: " + lines[1]);
        for (int i = 0; i < 13; i++) EndStep((long)(0.26 * Stopwatch.Frequency), 8 + i);
        Check(Lines()[1].Contains("seen=14; stored=12"), "at most 12 records, every long step counted");
        EndStep((long)(0.1 * Stopwatch.Frequency), 30);
        Check(Lines()[1].Contains("seen=14; stored=12"), "a short step is not a long step");
        probe.GetMethod("Clear", All).Invoke(null, null);
        Check(Lines()[1].Contains("seen=0; stored=0"), "cleared after the report");
        Console.WriteLine("step probe chains: " + checks + " checks passed");
    }
}
