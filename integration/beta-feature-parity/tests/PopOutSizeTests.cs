using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Sest.RuntimeFixes;

// Popped-out windows no larger than their monitor (PopOutSizeLimit.cs), on the
// author's own SeaPowerPopOut.dll.
// PopOutSizeTests.exe <flat references> <SEST.RuntimeFixes.dll> <SeaPowerPopOut.dll>
// No Unity and no interface engine: the windows themselves are not drawn. The
// loop below is Pop-Out's own arithmetic round a window that fills its picture.
static class PopOutSizeTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static void Check(bool ok, string what) { checks++; if (!ok) throw new Exception("FAILED: " + what); }

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        Rules();
        Run(Assembly.LoadFrom(Path.GetFullPath(args[1])), Path.GetFullPath(args[2]));
        Console.WriteLine("PASS " + checks + " checks");
    }

    static void Rules()
    {
        const float none = float.PositiveInfinity;
        Check(PopOutSizeRules.Fills(float.NaN, 600, false, false) && PopOutSizeRules.Fills(800, float.NaN, false, false), "a window without a size of its own fills");
        Check(PopOutSizeRules.Fills(800, 600, true, false) && PopOutSizeRules.Fills(800, 600, false, true), "a maximized window fills");
        Check(!PopOutSizeRules.Fills(800, 600, false, false), "a window with its own size does not");
        Check(PopOutSizeRules.Limit(true, 2560, 5120, 1f) == 2560 && PopOutSizeRules.Limit(false, 2560, 5120, 1f) == 5120, "monitor for one that fills, desktop for the rest");
        Check(PopOutSizeRules.Limit(true, 2560, 5120, 1.25f) == 2048, "in the window's own units");
        Check(PopOutSizeRules.Limit(false, 2560, 0, 1f) == 2560, "an unknown desktop is at least the monitor");
        foreach (float bad in new[] { 0f, -1f, float.NaN, none }) Check(PopOutSizeRules.Limit(true, 2560, 5120, bad) == 0, "no limit from a scale of " + bad);
        Check(PopOutSizeRules.Limit(true, 0, 0, 1f) == 0, "no limit without a monitor");
        Check(PopOutSizeRules.Allowed(none, 2560, 0) == 2560 && PopOutSizeRules.Allowed(900, 2560, 0) == 900, "only ever lowered");
        Check(PopOutSizeRules.Allowed(none, 0, 0) == none, "without a limit the window is left alone");
        Check(PopOutSizeRules.Allowed(none, 300, 500) == 500, "never below the window's smallest size");

        // As on 28 December 2026: without the limit 16384 x 16384.
        Check(Picture(1f, false).Equals((16384, 16384)), "without the limit the picture reaches Pop-Out's largest");
        foreach (float scale in new[] { 1f, 1.134f, 1.5f })
        {
            var held = Picture(scale, true);
            Check(held.Item1 <= 5120 && held.Item2 <= 4096, "with the limit at scale " + scale + " the picture stays at " + held);
        }
    }

    // FloatingBoard.LayOut and Grow for one window that fills its picture.
    static (int, int) Picture(float scale, bool limited)
    {
        int width = 1024, height = 1024;
        float gap = 480f * scale;
        for (int frame = 0; frame < 300; frame++)
        {
            float w = width / scale, h = height / scale;
            if (limited)
            {
                w = Math.Min(w, PopOutSizeRules.Allowed(float.PositiveInfinity, PopOutSizeRules.Limit(true, 2560, 5120, scale), 0));
                h = Math.Min(h, PopOutSizeRules.Allowed(float.PositiveInfinity, PopOutSizeRules.Limit(true, 1400, 1440, scale), 0));
            }
            float slot = (float)Math.Ceiling(w * scale / 512f) * 512f;
            width = Grown(gap + slot + gap, width);
            height = Grown(h * scale + 2f * gap, height);
        }
        return (width, height);
    }

    static int Grown(float wanted, int now) { return Math.Min(16384, (int)Math.Ceiling(Math.Max(wanted, now) / 1024f) * 1024); }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static void Run(Assembly runtime, string file)
    {
        var limit = runtime.GetType("Sest.RuntimeFixes.PopOutSizeLimit", true);
        var game = typeof(SeaPower.ObjectBase).Assembly;
        Func<string, bool> flag = name => (bool)limit.GetField(name, All).GetValue(null);
        Action<bool> start = on => limit.GetMethod("Start", All).Invoke(null, new object[] { game, on });
        start(false);
        Check(!flag("waiting"), "PopOutSizeLimit=0 waits for nothing");
        // Pop-Out loads after MNO, as in the game.
        start(true);
        Check(flag("waiting") && !flag("stopped"), "without Pop-Out it waits");
        var pop = Assembly.LoadFrom(file);
        limit.GetMethod("Poll", All).Invoke(null, null);
        Check(!flag("waiting") && !flag("stopped"), "every member is there in the author's DLL");

        var board = pop.GetType("SeaPowerPopOut.FloatingBoard", true);
        Check((limit.GetField("texture", All).GetValue(null) as FieldInfo)?.FieldType.Name == "RenderTexture", "Pop-Out's picture is found for the log");
        var layOut = board.GetMethod("LayOut", All);
        var patches = Harmony.GetPatchInfo(layOut);
        Check(patches != null && patches.Prefixes.Count == 1 && patches.Prefixes[0].PatchMethod.Name == "Before" && patches.Postfixes.Count == 0, "one prefix on LayOut");
        Check(patches.Prefixes[0].PatchMethod.ReturnType == typeof(void), "which cannot stop Pop-Out's own step");
        var body = PatchProcessor.GetOriginalInstructions(layOut, (ILGenerator)null);
        Check(body.Any(i => (i.operand as MethodInfo)?.Name == "Grow"), "LayOut is what makes the picture larger");
        var grow = PatchProcessor.GetOriginalInstructions(board.GetMethod("Grow", All), (ILGenerator)null);
        Check(grow.Any(i => i.opcode == OpCodes.Ldc_I4 && (int)i.operand == 16384), "up to 16384");
        var update = PatchProcessor.GetOriginalInstructions(board.GetMethod("Update", All), (ILGenerator)null);
        Check(update.Any(i => Equals(i.operand, layOut)), "Pop-Out runs it with each update");

        // A fault stops the limit, not Pop-Out.
        limit.GetMethod("Before", All).Invoke(null, new object[] { new object() });
        Check(flag("stopped"), "a fault switches the limit off without reaching Pop-Out");
    }
}
