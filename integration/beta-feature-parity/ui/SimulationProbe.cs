using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Sest.UiFixes
{
    // Only the four once-per-step boundaries are patched, never individual units.
    // The remainder includes the unit loop AND any unmeasured work or waiting.
    internal static class SimulationProbe
    {
        struct Entry
        {
            internal int Frame, Ordinal, Collections, FullCollections;
            internal double Ms, MissionDelta, Speed;
            internal long Complete, Update, Replay, Start;
            internal bool Sweep, Fault;
        }
        static readonly Entry[] entries = new Entry[12];
        static readonly MethodInfo[] phases = new MethodInfo[4];
        static bool enabled, ownersReported, startFocus;
        static int seen, frame = -1, ordinal, gc, fullGc, paused, unfocused, changes;
        static double missionStart, stepStart, speed;
        static long boundary;
        [ThreadStatic] static bool inside;
        [ThreadStatic] static Entry current;
        const string Owner = "io.github.sest-hobby.step-probe";
        static string F(double value) => value.ToString("0.######", CultureInfo.InvariantCulture);
        static double Ms(long ticks) => ticks * 1000.0 / Stopwatch.Frequency;
        internal static void Install(MethodInfo target)
        {
            try
            {
                string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                    "AppData", "LocalLow", "Triassic Games", "Sea Power", "SEST", "step-probe-v1.txt");
                if (!File.Exists(path) || new FileInfo(path).Length > 64 ||
                    !RiggingObservationWindow.IsOptIn(File.ReadAllText(path))) return;
                string[] types = { "JobPerformer", "GameFixedUpdater", "RollingReplay.RollingReplayManager", "JobPerformer" };
                string[] names = { "CompleteFixedUpdateJobs", "fixedUpdate", "OnFixedStep", "StartFixedUpdateJobs" };
                for (int i = 0; i < phases.Length; i++)
                {
                    var type = target.DeclaringType.Assembly.GetType("SeaPower." + types[i], true);
                    phases[i] = type.GetMethod(names[i], ContactsFix.All, null, Type.EmptyTypes, null);
                    if (phases[i] == null || phases[i].ReturnType != typeof(void)) throw new MissingMethodException(names[i]);
                }
                var harmony = new Harmony(Owner);
                try
                {
                    foreach (var method in phases)
                        harmony.Patch(method, prefix: new HarmonyMethod(typeof(SimulationProbe), nameof(EnterPhase)),
                            finalizer: new HarmonyMethod(typeof(SimulationProbe), nameof(ExitPhase)));
                    enabled = true;
                }
                catch { harmony.UnpatchSelf(); throw; }
            }
            catch (Exception e) { ContactsFix.Log("Step probe unavailable: " + e.GetType().Name); }
        }
        public static void EnterPhase(out long __state) { __state = inside ? Stopwatch.GetTimestamp() : 0; }
        public static Exception ExitPhase(MethodBase __originalMethod, long __state, Exception __exception)
        {
            if (__state != 0 && inside)
            {
                long ticks = Stopwatch.GetTimestamp() - __state;
                if (__originalMethod == phases[0]) current.Complete += ticks;
                else if (__originalMethod == phases[1]) current.Update += ticks;
                else if (__originalMethod == phases[2]) current.Replay += ticks;
                else if (__originalMethod == phases[3]) current.Start += ticks;
            }
            return __exception;
        }
        internal static void Begin()
        {
            if (!enabled) return;
            try
            {
                int f = Time.frameCount;
                if (frame != f) { ordinal = 0; frame = f; }
                current = new Entry { Frame = f, Ordinal = ++ordinal, Speed = SeaPower.GameTime.TimeCompression,
                    Sweep = TerrainCleanup.SweepPending };
                stepStart = SeaPower.GameTime.missionElapsedTime;
                gc = GC.CollectionCount(0);
                fullGc = GC.CollectionCount(GC.MaxGeneration);
                inside = true;
            }
            catch { inside = enabled = false; }
        }
        internal static void End(long elapsed, bool fault)
        {
            if (!inside) return;
            inside = false;
            if (Ms(elapsed) < 250) return;
            try
            {
                current.Ms = Ms(elapsed);
                current.Collections = GC.CollectionCount(0) - gc;
                current.FullCollections = GC.CollectionCount(GC.MaxGeneration) - fullGc;
                current.MissionDelta = SeaPower.GameTime.missionElapsedTime - stepStart;
                current.Fault = fault;
                int index = seen++;
                // Preserve the first eleven and the slowest of all remaining steps.
                if (index >= entries.Length && current.Ms <= entries[entries.Length - 1].Ms) return;
                entries[Math.Min(index, entries.Length - 1)] = current;
            }
            catch { enabled = false; }
        }
        internal static void Reset()
        {
            seen = paused = unfocused = changes = 0;
            frame = -1;
            inside = false;
            boundary = 0;
            try
            {
                startFocus = Application.isFocused;
                speed = SeaPower.GameTime.TimeCompression;
                missionStart = SeaPower.GameTime.missionElapsedTime;
                boundary = Stopwatch.GetTimestamp();
            }
            catch { }
        }
        internal static void Frame()
        {
            if (boundary == 0) return;
            try
            {
                if (!Application.isFocused) unfocused++;
                if (SeaPower.GameTime.IsPaused()) paused++;
                double now = SeaPower.GameTime.TimeCompression;
                if (now != speed) { changes++; speed = now; }
            }
            catch { boundary = 0; }
        }
        internal static void Report(long calls)
        {
            long now = Stopwatch.GetTimestamp();
            double missionNow = 0;
            bool sampled = false;
            try
            {
                missionNow = SeaPower.GameTime.missionElapsedTime;
                sampled = true;
                if (boundary != 0 && now > boundary)
                {
                    double wall = (now - boundary) / (double)Stopwatch.Frequency;
                    double delta = missionNow - missionStart;
                    ContactsFix.Log("Simulation clock: wall_s=" + F(wall) + "; mission_delta_s=" + F(delta) +
                        "; mission_per_wall=" + (delta < 0 ? "reset" : F(delta / wall)) + "; calls_per_wall_s=" + F(calls / wall) +
                        "; compression_end=" + F(speed) + "; observed_changes=" + changes + "; paused_updates=" + paused +
                        "; focus_start=" + startFocus + "; focus_end=" + Application.isFocused + "; unfocused_updates=" + unfocused +
                        "; fixed_s=" + F(Time.fixedDeltaTime) + "; max_delta_s=" + F(Time.maximumDeltaTime) +
                        "; scale=" + F(Time.timeScale) + "; probe=" + enabled);
                }
                if (!enabled) return;
                if (!ownersReported)
                {
                    ownersReported = true;
                    foreach (var m in phases)
                    {
                        var info = Harmony.GetPatchInfo(m);
                        if (info != null) ContactsFix.Log("Step probe owners: " + m.Name + "=" + string.Join(",", info.Owners.Where(o => o != Owner)));
                    }
                }
                int stored = Math.Min(seen, entries.Length);
                ContactsFix.Log("Steps >=250ms: seen=" + seen + "; stored=" + stored);
                for (int i = 0; i < stored; i++)
                {
                    var e = entries[i];
                    ContactsFix.Log("Long step: frame=" + e.Frame + "; ordinal=" + e.Ordinal + "; ms=" + F(e.Ms) +
                        "; complete_jobs_ms=" + F(Ms(e.Complete)) + "; global_ms=" + F(Ms(e.Update)) +
                        "; replay_ms=" + F(Ms(e.Replay)) + "; start_jobs_ms=" + F(Ms(e.Start)) +
                        "; remaining_ms=" + F(e.Ms - Ms(e.Complete + e.Update + e.Replay + e.Start)) +
                        "; gc0=" + e.Collections + "; gc_max_gen=" + e.FullCollections + "; mission_delta_s=" + F(e.MissionDelta) +
                        "; compression=" + F(e.Speed) + "; sweep_at_start=" + e.Sweep + "; fault=" + e.Fault);
                }
            }
            catch (Exception) { enabled = false; }
            finally
            {
                Reset();
                // Attribute the cost of report logging to the next wall interval.
                if (sampled && boundary != 0) { boundary = now; missionStart = missionNow; }
            }
        }
    }
}
