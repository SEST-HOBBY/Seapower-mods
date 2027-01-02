using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using SeaPower;

// Time compression in a heavy battle: the steps a frame (WarpSteps.cs) and the
// unit classes a contact can be (ContactClasses.cs). The classes are compared with
// the game's own rule (StateClassificationUpdate's job: Overlaps, then SetBit),
// called here one by one. The hooks need the engine.
// WarpTests.exe <flat references> <SEST.RuntimeFixes.dll>
static class WarpTests
{
    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        Go(Assembly.LoadFrom(Path.GetFullPath(args[1])));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static void Go(Assembly rt) => WarpChecks.Run(rt);
}

static class WarpChecks
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static void Check(bool ok, string what) { checks++; if (!ok) throw new Exception("FAILED: " + what); }

    internal static void Run(Assembly rt)
    {
        Steps(rt.GetType("Sest.RuntimeFixes.WarpSteps", true));
        Classes(rt.GetType("Sest.RuntimeFixes.ContactClasses", true));
        Console.WriteLine("Warp: " + checks + " checks passed");
    }

    static void Steps(Type type)
    {
        // Read from the code: the class itself needs the engine to start.
        var start = PatchProcessor.GetOriginalInstructions(typeof(GameTime).TypeInitializer);
        int cap = start.FindIndex(i => i.opcode == System.Reflection.Emit.OpCodes.Stsfld && ((FieldInfo)i.operand).Name == "_physicsTimeScaleCap");
        Check(cap > 0 && start[cap - 1].opcode == System.Reflection.Emit.OpCodes.Ldc_I4_S && Convert.ToInt32(start[cap - 1].operand) == 10, "the game makes ten steps at most");
        Func<float, int> fewest = c => (int)type.GetMethod("Fewest", All).Invoke(null, new object[] { c, 10 });
        foreach (float c in new[] { 0f, 0.5f, 1f, 2f, 3f, 20f, 30f, 50f, 100f, 3000f }) Check(fewest(c) == 10, c + "x is the game's own");
        Check(fewest(5f) == 3 && fewest(10f) == 5, "three steps at 5x, five at 10x");
        foreach (float c in new[] { 4f, 5f, 7f, 10f }) Check(c / fewest(c) / 30f <= 20f / 10 / 30f + 1e-6f, c + "x: no step longer than the game's at 20x");

        Type t = type.GetNestedType("Pace", All);
        object pace = Activator.CreateInstance(t, true);
        MethodInfo next = t.GetMethod("Next", All);
        Func<float, float, float, int> run = (seconds, rate, speed) =>
        {
            int now = 0;
            for (int i = 0; i < seconds * rate; i++) now = (int)next.Invoke(pace, new object[] { 1f / rate, speed, 10 });
            return now;
        };
        Check(run(3, 60, 10) == 10, "fast frames: the game's ten steps");
        Check(run(0.5f, 5, 10) == 10, "not within half a second");
        Check(run(2, 5, 10) == 5, "slow frames at 10x: five steps");
        Check(run(10, 38, 10) == 5, "between slow and fast nothing changes");
        Check(run(4, 60, 10) == 6, "room for more: one step more after three seconds");
        Check(run(20, 60, 10) == 10, "and back to the game's own in the end");
        Check(run(2, 5, 10) == 5 && run(1, 5, 20) == 10, "20x: the game's own at once");
        Check(run(3, 5, 5) == 3 && run(12, 60, 5) == 10, "5x: three steps, then the game's own");
        Check(run(3, 5, 1) == 10, "1x is never touched");

        type.GetMethod("Start", All).Invoke(null, new object[] { typeof(GameMain).Assembly, false });
        Check(Harmony.GetPatchInfo(typeof(GameTime).GetMethod("OnStart", All)) == null, "WarpSteps=0 puts no hook in");
    }

    static ClassInformation Game((int id, DetectedSignature sig)[] classes, (int first, int count) range, DetectedSignature shown)
    {
        ClassInformation sig = default;
        for (int i = range.first; i < range.first + range.count && (!classes[i].sig.Overlaps(shown) || sig.SetBit(classes[i].id)); i++) { }
        return sig;
    }

    static bool Same(ClassInformation a, ClassInformation b)
    {
        var x = a.Bits; var y = b.Bits;
        if (x.Length != y.Length || a.overrideIdentification != b.overrideIdentification || a._preventTaskforceAnalysis != b._preventTaskforceAnalysis || a.isFalse != b.isFalse) return false;
        for (int i = 0; i < x.Length; i++) if (x[i] != y[i]) return false;
        return true;
    }

    static DetectedSignature Sig(params int[] bits)
    {
        DetectedSignature sig = default;
        foreach (int b in bits) ClassInfoUtils.SetBit(ref sig, b);
        return sig;
    }

    static void Classes(Type type)
    {
        Type t = type.GetNestedType("Table", All);
        MethodInfo ask = t.GetMethod("Classes", All);
        var random = new Random(7);
        // Bits near the front are common to many classes, as a kind's are.
        Func<int> bit = () => random.Next(3) == 0 ? random.Next(4032) : random.Next(60);
        const int n = 1200;
        var classes = new (int, DetectedSignature)[n];
        for (int i = 0; i < n; i++) classes[i] = (i * 3, Sig(Enumerable.Range(0, random.Next(0, 20)).Select(_ => bit()).ToArray()));
        var kinds = new[] { (0, 500), (500, 0), (500, 700), (0, 0) };
        object table = Activator.CreateInstance(t, All, null, new object[] { classes, kinds }, null);
        var shown = new List<DetectedSignature> { default, Sig(4031), Sig(0) };
        for (int i = 0; i < 150; i++) shown.Add(Sig(Enumerable.Range(0, random.Next(1, 4)).Select(_ => bit()).ToArray()));
        DetectedSignature padded = Sig(5); ClassInfoUtils.EnsureLength(ref padded, 40); shown.Add(padded);
        int matched = 0;
        for (int round = 0; round < 2; round++)
            foreach (DetectedSignature s in shown)
                for (int k = 0; k < kinds.Length; k++)
                {
                    ClassInformation want = Game(classes, kinds[k], s), got = (ClassInformation)ask.Invoke(table, new object[] { k, s });
                    Check(Same(want, got), "the game's own answer, kind " + k);
                    if (want.Bits.Length > 0) matched++;
                }
        Check(matched > 200, "many of them fit some class (" + matched + ")");
        int worked = (int)t.GetProperty("WorkedOut", All).GetValue(table);
        Check(worked <= shown.Count * kinds.Length, "the second round is all from memory");

        // A class past the game's limit: the game gives up with an empty answer.
        var over = new[] { (3, Sig(1)), (4032, Sig(1)), (5, Sig(1)) };
        object small = Activator.CreateInstance(t, All, null, new object[] { over, new[] { (0, 3) } }, null);
        ClassInformation empty = (ClassInformation)ask.Invoke(small, new object[] { 0, Sig(1) });
        Check(empty._preventTaskforceAnalysis && empty.Bits.Length == 0, "past the limit: an empty answer that says so");

        // How long, for the log of the test.
        var big = Enumerable.Range(0, 4000).Select(i => (i, Sig(random.Next(40), random.Next(4000), random.Next(4000)))).ToArray();
        object full = Activator.CreateInstance(t, All, null, new object[] { big, new[] { (0, 4000) } }, null);
        DetectedSignature one = Sig(5);
        var clock = Stopwatch.StartNew(); Game(big, (0, 4000), one); double game = clock.Elapsed.TotalMilliseconds;
        ask.Invoke(full, new object[] { 0, Sig(6) });
        clock.Restart(); ask.Invoke(full, new object[] { 0, one }); double first = clock.Elapsed.TotalMilliseconds;
        clock.Restart(); for (int i = 0; i < 1000; i++) ask.Invoke(full, new object[] { 0, one }); double again = clock.Elapsed.TotalMilliseconds / 1000;
        Console.WriteLine("  one detection, 4,000 classes: the game's rule " + game.ToString("F2") + " ms here (without Burst), worked out " + first.ToString("F3") + " ms, from memory " + again.ToString("F4") + " ms");

        type.GetMethod("Start", All).Invoke(null, new object[] { typeof(GameMain).Assembly, false });
        Check(Harmony.GetPatchInfo(typeof(StateClassificationUpdate).GetMethod("OnUpdate", All)) == null, "ContactClasses=0 puts no hook in");
        Check(typeof(StateClassificationUpdate).GetFields(All).Count(f => f.FieldType == typeof(Unity.Entities.EntityQuery)) == 1, "one query in the game's system");
        foreach (string m in new[] { "OnUpdate", "OnStartRunning" }) Check(typeof(StateClassificationUpdate).GetMethod(m, All, null, Type.EmptyTypes, null)?.ReturnType == typeof(void), m + " is as expected");
        Check(typeof(StateClassificationUpdate).GetField("bucketedSignatures", All)?.FieldType == typeof(Unity.Collections.NativeArray<(int, DetectedSignature)>) && typeof(StateClassificationUpdate).GetField("kindOffsets", All)?.FieldType == typeof(Unity.Collections.NativeArray<Unity.Mathematics.int2>), "the game's two lists are as expected");
    }
}
