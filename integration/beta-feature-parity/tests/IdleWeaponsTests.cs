using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using HarmonyLib;
using SeaPower;

// Unfired weapons called once in 32 steps (IdleWeapons.cs), on the game's own
// GameMain loops and weapon classes. The weapons' own methods need Unity, so MNO's
// decision is counted here, call by call, not the methods themselves.
// IdleWeaponsTests.exe <flat references> <SEST.RuntimeFixes.dll>
static class IdleWeaponsTests
{
    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        Go(args);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static void Go(string[] args) { IdleWeaponsChecks.Run(Assembly.LoadFrom(Path.GetFullPath(args[1]))); }
}

static class IdleWeaponsChecks
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static void Check(bool ok, string what) { checks++; if (!ok) throw new Exception("FAILED: " + what); }
    static readonly Dictionary<object, int> calls = new Dictionary<object, int>(new Same());
    // Unity's own comparison needs the engine.
    sealed class Same : IEqualityComparer<object> { bool IEqualityComparer<object>.Equals(object a, object b) => ReferenceEquals(a, b); int IEqualityComparer<object>.GetHashCode(object o) => RuntimeHelpers.GetHashCode(o); }
    static void Nothing() { }
    static int Calls(object o) => calls.TryGetValue(o, out int n) ? n : 0;

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void Run(Assembly rt)
    {
        Type type = rt.GetType("Sest.RuntimeFixes.IdleWeapons", true);
        var loops = new[] { ("PerformFixedUpdate", "OnFixedUpdate", "FixedLoop", "NextStep", "Fixed"), ("Update", "OnUpdateEveryFrame", "FrameLoop", "NextFrame", "EveryFrame") };

        type.GetMethod("Start", All).Invoke(null, new object[] { false });
        foreach (var l in loops) Check(Harmony.GetPatchInfo(typeof(GameMain).GetMethod(l.Item1, All)) == null, "IdleWeapons=0 puts no hook on " + l.Item1);

        foreach (var l in loops)
        {
            MethodInfo target = typeof(GameMain).GetMethod(l.Item1, All);
            List<CodeInstruction> before = PatchProcessor.GetOriginalInstructions(target);
            var after = ((IEnumerable<CodeInstruction>)type.GetMethod(l.Item3, All).Invoke(null, new object[] { PatchProcessor.GetOriginalInstructions(target) })).ToList();
            Check(after.Count == before.Count + 1 && ((MethodInfo)after[0].operand).Name == l.Item4, l.Item1 + ": one call more, at the start");
            int changed = 0;
            for (int i = 0; i < before.Count; i++)
            {
                if (before[i].opcode == after[i + 1].opcode && (Equals(before[i].operand, after[i + 1].operand) || before[i].operand is Label || before[i].operand is LocalBuilder)) continue;
                changed++;
                Check(((MethodInfo)before[i].operand).Name == l.Item2 && ((MethodInfo)after[i + 1].operand).Name == l.Item5, l.Item1 + ": only the call of " + l.Item2 + " differs");
            }
            Check(changed == 1, l.Item1 + ": one call changed");
            bool threw = false;
            try { type.GetMethod(l.Item3, All).Invoke(null, new object[] { new List<CodeInstruction> { new CodeInstruction(OpCodes.Ret) } }); }
            catch (TargetInvocationException e) { threw = e.InnerException is InvalidOperationException; }
            Check(threw, l.Item1 + ": another loop is refused");
        }

        var harmony = new Harmony("test");
        type.GetMethod("Start", All).Invoke(null, new object[] { true });
        foreach (var l in loops)
        {
            if (Harmony.GetPatchInfo(typeof(GameMain).GetMethod(l.Item1, All)) == null)
            {
                // Some runtimes outside Unity cannot compile GameMain.Update again at
                // all. That only counts if a hook that changes nothing fails too.
                bool any = true;
                try { harmony.Patch(typeof(GameMain).GetMethod(l.Item1, All), new HarmonyMethod(typeof(IdleWeaponsChecks).GetMethod("Nothing", All))); }
                catch (Exception e) { any = false; Console.WriteLine("  " + l.Item1 + " takes no hook at all here: " + (e.InnerException ?? e).Message.Split('\n')[0]); }
                Check(!any, l.Item1 + " takes MNO's hook where it takes others");
                continue;
            }
            Patches patches = Harmony.GetPatchInfo(typeof(GameMain).GetMethod(l.Item1, All));
            Check(patches != null && patches.Transpilers.Count == 1 && patches.Transpilers[0].owner == "io.github.sest-hobby.idle-weapons", l.Item1 + " runs with MNO's loop");
        }

        var skip = (Func<ObjectBase, uint, bool>)Delegate.CreateDelegate(typeof(Func<ObjectBase, uint, bool>), type.GetMethod("Skip", All));
        FieldInfo launched = typeof(WeaponBase).GetField("_isLaunched", All), dropped = typeof(WeaponBase).GetField("_discardedFromLauncher", All);
        foreach (var l in loops)
        {
            var tick = (Action)Delegate.CreateDelegate(typeof(Action), type.GetMethod(l.Item4, All));
            FieldInfo counter = type.GetField(l.Item4 == "NextStep" ? "step" : "frame", All);
            uint turn = 0;
            Action next = () => { tick(); uint was = turn; turn = (uint)counter.GetValue(null); Check(was == 0 || turn == was + 1, "one turn further"); };
            Action<ObjectBase> visit = o => { if (!skip(o, turn)) calls[o] = Calls(o) + 1; };
            // The method that stands in the loop asks Skip, and then calls the game's.
            var body = PatchProcessor.GetOriginalInstructions(type.GetMethod(l.Item5, All)).Select(c => c.operand as MethodInfo).Where(m => m != null).Select(m => m.Name).ToArray();
            Check(body.SequenceEqual(new[] { "Skip", l.Item2 }), l.Item5 + " calls " + l.Item2 + " unless it is skipped");
            foreach (Type t in new[] { typeof(Missile), typeof(Bomb), typeof(Torpedo) })
            {
                var idle = Enumerable.Range(0, 640).Select(_ => (WeaponBase)FormatterServices.GetUninitializedObject(t)).ToArray();
                calls.Clear();
                int most = 0;
                for (int s = 0; s < 320; s++)
                {
                    int was = calls.Values.Sum();
                    next();
                    foreach (WeaponBase w in idle) visit(w);
                    most = Math.Max(most, calls.Values.Sum() - was);
                    if (s % 32 == 31) Check(idle.All(w => Calls(w) == (s + 1) / 32), t.Name + ": every unfired one has its turn once in 32");
                }
                Check(most < 60, t.Name + ": the turns are spread, not " + most + " of 640 at once");

                WeaponBase one = idle[0];
                calls.Clear(); next(); launched.SetValue(one, true); visit(one);
                Check(Calls(one) == 1, t.Name + ": called in the step in which it is launched");
                for (int s = 0; s < 100; s++) { next(); visit(one); }
                Check(Calls(one) == 101, t.Name + ": launched, called in every step");
                WeaponBase fallen = idle[1], sub = idle[2];
                dropped.SetValue(fallen, true); sub._isSubmunition = true;
                calls.Clear();
                for (int s = 0; s < 100; s++) { next(); visit(fallen); visit(sub); }
                Check(Calls(fallen) == 100 && Calls(sub) == 100, t.Name + ": dropped ones and submunitions in every step");
            }
            foreach (Type t in new[] { typeof(Vessel), typeof(Aircraft), typeof(ChaffCloud), typeof(UnguidedRocket) })
            {
                var unit = (ObjectBase)FormatterServices.GetUninitializedObject(t);
                calls.Clear();
                for (int s = 0; s < 100; s++) { next(); visit(unit); }
                Check(Calls(unit) == 100, t.Name + " is called in every step");
            }
        }
        Console.WriteLine("IdleWeapons: " + checks + " checks passed");
    }
}
