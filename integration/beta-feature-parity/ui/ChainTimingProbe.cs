using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using HarmonyLib;
using UnityEngine;

namespace Sest.UiFixes
{
    // P-6 (compatibility review 20 Dec 2026, section 3.3): opt-in timing of the
    // Harmony chains on the seven fixed-step targets several mods share, to
    // say whether a long step sits in the other mods' prefixes, the original
    // body (with any transpiled code and nested patched calls) or the
    // postfixes. Off unless LocalLow\Triassic Games\Sea Power\SEST\
    // step-probe-chains-v1.txt holds 1 (read once at start): then nothing is
    // patched and nothing runs.
    //
    // Each target gets four hooks that bracket everyone else's:
    //   prefix   priority int.MaxValue (first)   t0
    //   prefix   priority int.MinValue (last)    t1, and whether a bool prefix
    //                                            already skipped the original
    //   postfix  priority int.MaxValue (first)   t2, the end of the body
    //   finalizer priority int.MinValue (last)   t3, the end of the postfixes
    // A per-target depth counter times only the outermost call of a target
    // (a target that runs itself again is counted as nested, not twice). A
    // call whose prefixes skipped the original counts as "original skipped",
    // with no intervals. Main thread only (worker calls are counted). Per call
    // it reads Stopwatch.GetTimestamp and adds into preallocated slots: no
    // allocation. The fixed step (GameMain.PerformFixedUpdate) is bracketed
    // the same way; a step of 250 ms or more keeps its per-target split in one
    // of 12 preallocated records, and one line per window of 30 s is written
    // from GameMain.Update, never from inside a step.
    internal static class ChainTimingProbe
    {
        internal const string HarmonyId = "io.github.sest-hobby.step-probe-chains";
        internal const string FlagFile = "step-probe-chains-v1.txt";
        internal const double LongStepMs = 250;
        internal const int MaxLongSteps = 12;

        internal sealed class Chain
        {
            internal readonly string Name;
            internal int Depth;
            internal long T0, T1, T2;
            internal bool PrefixesDone, Skipping, BodyDone;
            // this step
            internal long Calls, Skipped, Nested, Faulted, Prefix, Body, Postfix;
            // this window
            internal long WindowCalls, WindowSkipped, WindowNested, WindowPrefix, WindowBody, WindowPostfix;
            internal Chain(string name) { Name = name; }
        }

        internal sealed class LongStep
        {
            internal double Ms;
            internal int Frame;
            internal long[] Calls, Skipped, Prefix, Body, Postfix;
            internal LongStep(int targets) { Calls = new long[targets]; Skipped = new long[targets]; Prefix = new long[targets]; Body = new long[targets]; Postfix = new long[targets]; }
        }

        static Chain[] chains = new Chain[0];
        static readonly Dictionary<MethodBase, int> slots = new Dictionary<MethodBase, int>();
        static LongStep[] longSteps = new LongStep[0];
        static int stored, seen, mainThread = -1;
        static long offThread, stepStart;
        static float nextReport;
        static bool enabled, failed;

        internal static bool Enabled => enabled;
        internal static IReadOnlyList<Chain> Chains => chains;

        internal static string FlagPath() => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            "AppData", "LocalLow", "Triassic Games", "Sea Power", "SEST", FlagFile);

        // The seven targets of section 3.3, by declaring type.
        internal static List<KeyValuePair<string, MethodBase>> GameTargets()
        {
            var list = new List<KeyValuePair<string, MethodBase>>();
            void Add(string name, Type type, Func<MethodInfo, bool> which)
            {
                var m = type?.GetMethods(ContactsFix.All | BindingFlags.DeclaredOnly).FirstOrDefault(x => !x.ContainsGenericParameters && which(x));
                if (m == null) throw new MissingMethodException(name);
                list.Add(new KeyValuePair<string, MethodBase>(name, m));
            }
            Add("Missile.OnFixedUpdate", typeof(SeaPower.Missile), m => m.Name == "OnFixedUpdate" && m.GetParameters().Length == 0);
            Add("Vessel.OnFixedUpdate", typeof(SeaPower.Vessel), m => m.Name == "OnFixedUpdate" && m.GetParameters().Length == 0);
            Add("Submarine.OnFixedUpdate", typeof(SeaPower.Submarine), m => m.Name == "OnFixedUpdate" && m.GetParameters().Length == 0);
            Add("Aircraft.OnFixedUpdate", typeof(SeaPower.Aircraft), m => m.Name == "OnFixedUpdate" && m.GetParameters().Length == 0);
            Add("ObjectBase.OnFixedUpdate", typeof(SeaPower.ObjectBase), m => m.Name == "OnFixedUpdate" && m.GetParameters().Length == 0);
            Add("Compartments.UpdateWantedVelocityInKnots", typeof(SeaPower.Compartments), m => m.Name == "UpdateWantedVelocityInKnots");
            Add("ObjectBase.SetSpeedCommand", typeof(SeaPower.ObjectBase), m => m.Name == "SetSpeedCommand" && m.GetParameters().Length == 1
                && m.GetParameters()[0].ParameterType.IsByRef && m.GetParameters()[0].ParameterType.GetElementType()?.Name == "SpeedRequest");
            return list;
        }

        internal static void Install()
        {
            string flag = FlagPath(), status = "absent";
            try
            {
                if (File.Exists(flag))
                {
                    status = new FileInfo(flag).Length <= 64 && RiggingObservationWindow.IsOptIn(File.ReadAllText(flag)) ? "1" : "disabled (content is not 1)";
                }
            }
            catch (Exception e) { status = "unavailable: " + e.GetType().Name; }
            if (status != "1")
            {
                ContactsFix.Log("Step probe chains disabled; opt-in=" + flag + " (content 1; read once, restart after changing); flag=" + status + ". Nothing patched.");
                return;
            }
            var harmony = new Harmony(HarmonyId);
            try
            {
                var targets = GameTargets();
                InstallOn(harmony, targets);
                var step = typeof(SeaPower.GameMain).GetMethod("PerformFixedUpdate", ContactsFix.All) ?? throw new MissingMethodException("GameMain.PerformFixedUpdate");
                harmony.Patch(step, prefix: Hook(nameof(StepBegin), int.MaxValue), finalizer: Hook(nameof(StepEnd), int.MinValue));
                harmony.Patch(typeof(SeaPower.GameMain).GetMethod("Update", ContactsFix.All), postfix: Hook(nameof(Report), Priority.Normal));
                nextReport = Time.unscaledTime + 30;
                ContactsFix.Log("Step probe chains enabled: " + targets.Count + " shared fixed-step targets timed as prefix chain, body and postfix chain for steps of "
                    + LongStepMs + " ms or more; one line per 30 s. Observer overhead is included.");
                foreach (var t in targets)
                {
                    var info = Harmony.GetPatchInfo(t.Value);
                    var owners = info == null ? new string[0] : info.Owners.Where(o => o != HarmonyId).Distinct().ToArray();
                    ContactsFix.Log("Step probe chain owners: " + t.Key + " = " + (owners.Length == 0 ? "(none besides the probe)" : string.Join(",", owners)));
                }
            }
            catch (Exception e)
            {
                harmony.UnpatchSelf(); enabled = false; slots.Clear(); chains = new Chain[0];
                ContactsFix.Log("Step probe chains inactive: " + e.GetType().Name + ": " + e.Message);
            }
        }

        // Also the review test's entry: the same four hooks on any targets.
        internal static void InstallOn(Harmony harmony, IList<KeyValuePair<string, MethodBase>> targets)
        {
            mainThread = Thread.CurrentThread.ManagedThreadId;
            chains = targets.Select(t => new Chain(t.Key)).ToArray();
            longSteps = Enumerable.Range(0, MaxLongSteps).Select(_ => new LongStep(targets.Count)).ToArray();
            slots.Clear();
            for (int i = 0; i < targets.Count; i++)
            {
                slots[targets[i].Value] = i;
                harmony.Patch(targets[i].Value, prefix: Hook(nameof(Enter), int.MaxValue), postfix: Hook(nameof(BodyEnd), int.MaxValue), finalizer: Hook(nameof(Leave), int.MinValue));
                harmony.Patch(targets[i].Value, prefix: Hook(nameof(PrefixesEnd), int.MinValue));
            }
            stored = seen = 0; offThread = 0;
            enabled = true;
        }

        static HarmonyMethod Hook(string name, int priority) => new HarmonyMethod(typeof(ChainTimingProbe).GetMethod(name, ContactsFix.All)) { priority = priority };

        static Chain Slot(MethodBase original)
        {
            if (!enabled || failed) return null;
            if (Thread.CurrentThread.ManagedThreadId != mainThread) { Interlocked.Increment(ref offThread); return null; }
            return slots.TryGetValue(original, out int i) ? chains[i] : null;
        }

        public static void Enter(MethodBase __originalMethod)
        {
            var c = Slot(__originalMethod);
            if (c == null) return;
            if (++c.Depth > 1) { c.Nested++; return; }
            c.PrefixesDone = c.Skipping = c.BodyDone = false;
            c.T0 = Stopwatch.GetTimestamp();
        }

        public static void PrefixesEnd(MethodBase __originalMethod, bool __runOriginal)
        {
            var c = Slot(__originalMethod);
            if (c == null || c.Depth != 1) return;
            c.T1 = Stopwatch.GetTimestamp();
            c.PrefixesDone = true;
            c.Skipping = !__runOriginal;
        }

        public static void BodyEnd(MethodBase __originalMethod)
        {
            var c = Slot(__originalMethod);
            if (c == null || c.Depth != 1) return;
            c.T2 = Stopwatch.GetTimestamp();
            c.BodyDone = true;
        }

        // Void finalizer: Harmony rethrows the game's exception as it was.
        public static void Leave(MethodBase __originalMethod, Exception __exception)
        {
            var c = Slot(__originalMethod);
            if (c == null || c.Depth == 0) return;
            if (c.Depth-- > 1) return;
            Account(c, Stopwatch.GetTimestamp(), __exception != null);
        }

        // One outermost call, from its marks (pure; the tests drive it).
        internal static void Account(Chain c, long t3, bool faulted)
        {
            c.Calls++;
            if (!c.PrefixesDone || c.Skipping) { c.Skipped++; return; }
            if (faulted || !c.BodyDone) { c.Faulted++; c.Prefix += c.T1 - c.T0; c.Body += t3 - c.T1; return; }
            c.Prefix += c.T1 - c.T0; c.Body += c.T2 - c.T1; c.Postfix += t3 - c.T2;
        }

        public static void StepBegin()
        {
            if (!enabled || Thread.CurrentThread.ManagedThreadId != mainThread) return;
            foreach (var c in chains) { c.Calls = c.Skipped = c.Nested = c.Faulted = c.Prefix = c.Body = c.Postfix = 0; }
            stepStart = Stopwatch.GetTimestamp();
        }

        public static void StepEnd()
        {
            if (!enabled || stepStart == 0 || Thread.CurrentThread.ManagedThreadId != mainThread) return;
            EndStep(Stopwatch.GetTimestamp() - stepStart, Time.frameCount);
            stepStart = 0;
        }

        internal static void EndStep(long ticks, int frame)
        {
            for (int i = 0; i < chains.Length; i++)
            {
                var c = chains[i];
                c.WindowCalls += c.Calls; c.WindowSkipped += c.Skipped; c.WindowNested += c.Nested;
                c.WindowPrefix += c.Prefix; c.WindowBody += c.Body; c.WindowPostfix += c.Postfix;
            }
            double ms = ticks * 1000.0 / Stopwatch.Frequency;
            if (ms < LongStepMs) return;
            seen++;
            if (stored >= longSteps.Length) return;
            var r = longSteps[stored++];
            r.Ms = ms; r.Frame = frame;
            for (int i = 0; i < chains.Length; i++)
            { r.Calls[i] = chains[i].Calls; r.Skipped[i] = chains[i].Skipped; r.Prefix[i] = chains[i].Prefix; r.Body[i] = chains[i].Body; r.Postfix[i] = chains[i].Postfix; }
        }

        public static void Report()
        {
            if (!enabled || Time.unscaledTime < nextReport) return;
            nextReport = Time.unscaledTime + 30;
            try { foreach (string line in Lines()) ContactsFix.Log(line); }
            catch (Exception e) { failed = true; ContactsFix.Log("Step probe chains stopped: " + e.GetType().Name + ": " + e.Message); }
            Clear();
        }

        static string Ms(long ticks) => (ticks * 1000.0 / Stopwatch.Frequency).ToString("F2", System.Globalization.CultureInfo.InvariantCulture);

        // The window's lines (allocates; only at the report).
        internal static List<string> Lines()
        {
            var lines = new List<string>();
            lines.Add("Step probe chains (30 s; prefix chain / body / postfix chain ms, nested in \"simulation\"): " + string.Join(" | ", chains.Select(c =>
                c.Name + " " + c.WindowCalls + "x " + Ms(c.WindowPrefix) + "/" + Ms(c.WindowBody) + "/" + Ms(c.WindowPostfix)
                + (c.WindowSkipped > 0 ? ", original skipped " + c.WindowSkipped : "") + (c.WindowNested > 0 ? ", nested " + c.WindowNested : ""))) +
                (offThread > 0 ? " | off main thread " + offThread : ""));
            lines.Add("Step probe chains long steps (>=" + LongStepMs + " ms): seen=" + seen + "; stored=" + stored + (stored == 0 ? "" : "; " + string.Join(" || ",
                longSteps.Take(stored).Select(r => "frame " + r.Frame + " " + r.Ms.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + " ms: " + string.Join(", ",
                    Enumerable.Range(0, chains.Length).Where(i => r.Calls[i] > 0).Select(i => chains[i].Name + " " + r.Calls[i] + "x " + Ms(r.Prefix[i]) + "/" + Ms(r.Body[i]) + "/" + Ms(r.Postfix[i])
                        + (r.Skipped[i] > 0 ? " skipped " + r.Skipped[i] : "")))))));
            return lines;
        }

        internal static void Clear()
        {
            foreach (var c in chains) { c.WindowCalls = c.WindowSkipped = c.WindowNested = c.WindowPrefix = c.WindowBody = c.WindowPostfix = 0; }
            stored = seen = 0; offThread = 0;
        }
    }
}
