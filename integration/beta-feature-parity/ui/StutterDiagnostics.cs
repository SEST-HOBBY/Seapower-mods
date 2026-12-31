using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using HarmonyLib;
using Unity.Profiling;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEngine;

namespace Sest.UiFixes
{
    // Observe existing work. Never skip an original method, force a collection,
    // change a graphics setting, or enable the full Unity profiler.
    internal static class StutterDiagnostics
    {
        internal struct Stamp
        {
            internal long Time, Bytes;
            internal RiggingObservationWindow.Token Rigging;
        }
        sealed class MethodSample
        {
            internal readonly string Name;
            internal long Count, Ticks, Maximum, Bytes;
            internal MethodSample(MethodBase method) { Name = method.DeclaringType.FullName + "." + method.Name; }
            internal void Clear() { Count = Ticks = Maximum = Bytes = 0; }
        }
        sealed class Counter
        {
            internal string Name;
            internal ProfilerMarkerDataUnit Unit;
            internal ProfilerRecorder Recorder;
            internal long Count, Nonzero, Total, Maximum, Last;
            internal void Tick()
            {
                if (!Recorder.Valid || !Recorder.IsRunning) return;
                long value = Recorder.LastValue;
                if (value < 0) return;
                Count++; if (value > 0) Nonzero++; Total += value; Maximum = Math.Max(Maximum, value); Last = value;
            }
            internal void Clear() { Count = Nonzero = Total = Maximum = Last = 0; }
        }
        static readonly Dictionary<MethodBase, MethodSample> methods = new Dictionary<MethodBase, MethodSample>();
        static readonly List<Counter> counters = new List<Counter>();
        static readonly string[] wantedCounters = {
            "Main Thread", "Render Thread", "PlayerLoop", "GC.Collect", "GarbageCollector.CollectIncremental",
            "Gfx.WaitForPresentOnGfxThread", "Gfx.WaitForRenderThread", "GfxDevice.WaitForRenderThread", "WaitForTargetFPS",
            "CPU Main Thread Frame Time", "CPU Render Thread Frame Time", "CPU Main Thread Present Wait Time",
            "GPU Frame Time", "GC Allocated In Frame", "GC Used Memory", "GC Reserved Memory"
        };
        static Func<long> allocated;
        static bool active, failed, installed;
        static int frames, previous0, previous1, previous2, delta0, delta1, delta2, slowWithCollection;
        static long previousBytes, allocatedBytes;
        static string incremental = "unavailable";
        const string RiggingType = "Rats.Rigging.RigHost";
        static bool riggingRequested, riggingFailed, riggingIdentityReported;
        static string riggingFlag, riggingFlagStatus, riggingReviewedHash;
        static MethodInfo riggingMethod;
        static RiggingObservationWindow rigging;
        static int mainThread;
        static long riggingOffThread;

        internal static void Install()
        {
            if (installed) return;
            var hooks = new Harmony("io.github.sest-hobby.stutter-observations");
            try
            {
                ReadRiggingOptIn();
                var allocation = typeof(GC).GetMethod("GetAllocatedBytesForCurrentThread", Type.EmptyTypes);
                if (allocation != null)
                {
                    try { allocated = (Func<long>)Delegate.CreateDelegate(typeof(Func<long>), allocation); long before = allocated();
                        var probe = new byte[1024];
                        long after = allocated();
                        GC.KeepAlive(probe);
                        if (after <= before) allocated = null; }
                    catch { allocated = null; }
                }
                foreach (var known in DiagnosticModules.Known)
                {
                    var assembly = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == known[0]);
                    if (assembly == null) continue;
                    try
                    {
                        // SEST's own two stay pinned; another author's new version is timed too.
                        string reviewedHash = known[0].StartsWith("SEST.", StringComparison.Ordinal)
                            ? ContactsFix.RequireAny(assembly, known.Skip(1).ToArray())
                            : ContactsFix.RequireFit(assembly, known[0], "timing observations", known.Skip(1).ToArray());
                        if (known[0] == "SeaPowerRigging") riggingReviewedHash = reviewedHash;
                        foreach (var type in assembly.GetTypes())
                            if (typeof(MonoBehaviour).IsAssignableFrom(type))
                                foreach (var method in type.GetMethods(ContactsFix.All | BindingFlags.DeclaredOnly))
                                    if (!method.IsStatic && !method.ContainsGenericParameters && !method.IsAbstract &&
                                        method.ReturnType == typeof(void) && method.GetParameters().Length == 0 &&
                                        (method.Name == "Update" || method.Name == "LateUpdate" || method.Name == "FixedUpdate" || method.Name == "OnGUI" || RigTick(method)))
                                        Watch(hooks, method);
                        if (known[0] == "SEST.RuntimeFixes")
                            foreach (var pair in new[] { "F11CombatCosts.AfterTick", "F11CombatCosts.SyncWindow", "CampaignCosts.Prices", "CampaignCosts.LiveView", "NativeCombatSurface.Tick", "PopOutBridge.EnsureBound" })
                            {
                                int split = pair.LastIndexOf('.');
                                var type = assembly.GetType("Sest.RuntimeFixes." + pair.Substring(0, split), true);
                                Watch(hooks, type.GetMethod(pair.Substring(split + 1), ContactsFix.All));
                            }
                    }
                    catch (Exception e) { ContactsFix.Log("Stutter observations skipped " + known[0] + ": " + e.Message); }
                }
                foreach (var type in new[] { typeof(SeaPower.GameMain), typeof(SeaPower.CameraManager) })
                    foreach (var method in type.GetMethods(ContactsFix.All | BindingFlags.DeclaredOnly))
                        if (method.ReturnType == typeof(void) && method.GetParameters().Length == 0 &&
                            (method.Name == "Update" || method.Name == "LateUpdate" || method.Name == "FixedUpdate" ||
                             method.Name == "OnUpdate" || method.Name == "OnLateUpdate"))
                            Watch(hooks, method);
                WatchRuntimeHooks(hooks);
                // The parts of the game's fixed step (GameMain.PerformFixedUpdate),
                // so that a long one says where its time went.
                foreach (var part in new[] { new[] { "JobPerformer", "CompleteFixedUpdateJobs" }, new[] { "JobPerformer", "StartFixedUpdateJobs" },
                    new[] { "GameFixedUpdater", "fixedUpdate" }, new[] { "TaskforceManager", "OnFixedUpdate" }, new[] { "AI", "OnFixedUpdate" }, new[] { "RollingReplayManager", "OnFixedStep" } })
                {
                    var type = typeof(SeaPower.GameMain).Assembly.GetType("SeaPower." + part[0]);
                    var found = type == null ? new MethodInfo[0] : type.GetMethods(ContactsFix.All | BindingFlags.DeclaredOnly).Where(m => m.Name == part[1] && !m.IsAbstract).ToArray();
                    if (found.Length == 1) Watch(hooks, found[0]);
                    else ContactsFix.Log("Stutter observations: " + part[0] + "." + part[1] + " is not timed on this game version");
                }
                foreach (var method in typeof(NoesisView).GetMethods(ContactsFix.All | BindingFlags.DeclaredOnly))
                    if (method.Name == "RenderOffscreen") Watch(hooks, method);
                installed = true;
                ContactsFix.Log("Stutter observations installed: " + methods.Count + " timing hooks; main-thread allocation counter " + (allocated != null ? "available" : "unavailable") + ". Original methods and GC policy retained.");
                ContactsFix.Log("Rigging detail observations " + (!riggingRequested ? "disabled" : riggingMethod == null ? "unavailable: reviewed RigHost.Update was not hooked" : "enabled") +
                    "; opt-in=" + riggingFlag + " (content 1, surrounding whitespace ignored; read once, restart after changing); flag=" + riggingFlagStatus +
                    ". Weak receiver IDs and bounded frame correlation only; aggregate observations retained. Observer overhead is included; hook counts/exceptions do not prove original-body execution or failure source.");
            }
            catch (Exception e)
            {
                hooks.UnpatchSelf(); methods.Clear(); riggingMethod = null;
                ContactsFix.Log("Stutter observations inactive: " + e.Message);
            }
        }
        // The R.A.T.S. mods share one Update (Rats.Rigging.RigHost), so its time
        // says nothing about which of them used it; each one's work is its Tick.
        static bool RigTick(MethodInfo method)
        {
            return method.Name == "Tick" && method.GetBaseDefinition().DeclaringType.FullName == RiggingType && method.DeclaringType.FullName != RiggingType;
        }
        // SeaPower.GameMain.Update is timed with every hook on it, so MNO's own
        // hooks would read as the game's time. Time each of them as well.
        static void WatchRuntimeHooks(Harmony hooks)
        {
            try
            {
                var info = Harmony.GetPatchInfo(typeof(SeaPower.GameMain).GetMethod("Update", ContactsFix.All));
                if (info == null) return;
                foreach (var patch in info.Prefixes.Concat(info.Postfixes))
                    if (patch.PatchMethod.DeclaringType.Assembly.GetName().Name == "SEST.RuntimeFixes") Watch(hooks, patch.PatchMethod);
            }
            catch (Exception e) { ContactsFix.Log("Stutter observations: MNO's own GameMain.Update hooks are not timed: " + e.Message); }
        }
        static void Watch(Harmony hooks, MethodInfo method)
        {
            if (method == null || methods.ContainsKey(method)) return;
            methods.Add(method, new MethodSample(method));
            bool detail = riggingRequested && riggingReviewedHash != null && method.DeclaringType.FullName == RiggingType &&
                method.DeclaringType.Assembly.GetName().Name == "SeaPowerRigging" && method.Name == "Update";
            try
            {
                hooks.Patch(method, prefix: new HarmonyMethod(typeof(StutterDiagnostics), detail ? nameof(BeginRigging) : nameof(Begin)),
                    finalizer: new HarmonyMethod(typeof(StutterDiagnostics), nameof(Finish)));
                if (detail) riggingMethod = method;
            }
            catch { methods.Remove(method); throw; }
        }
        static void ReadRiggingOptIn()
        {
            riggingFlag = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                "AppData", "LocalLow", "Triassic Games", "Sea Power", "SEST", "rigging-diagnostics-v1.txt");
            riggingRequested = false; riggingFlagStatus = "absent";
            try
            {
                if (!File.Exists(riggingFlag)) return;
                if (new FileInfo(riggingFlag).Length > 64) { riggingFlagStatus = "invalid (over 64 bytes)"; return; }
                riggingRequested = RiggingObservationWindow.IsOptIn(File.ReadAllText(riggingFlag));
                riggingFlagStatus = riggingRequested ? "1" : "disabled (content is not 1)";
            }
            catch (Exception e) { riggingFlagStatus = "unavailable: " + e.GetType().Name; }
        }
        public static void Begin(out Stamp __state)
        {
            __state = default;
            try
            {
                if (!active || !PerformanceReview.Live) return;
                __state.Bytes = allocated != null ? allocated() : 0;
                __state.Time = Stopwatch.GetTimestamp();
            }
            catch (Exception e) { __state = default; Disable(e); }
        }
        public static void BeginRigging(object __instance, out Stamp __state)
        {
            Begin(out __state);
            if (__state.Time == 0 || rigging == null || !rigging.Enabled || riggingFailed) return;
            // Never call Time.frameCount, Unity object methods or the pure tracker
            // on a worker thread. The existing aggregate hook remains observational.
            if (Thread.CurrentThread.ManagedThreadId != mainThread)
            { Interlocked.Increment(ref riggingOffThread); return; }
            try { __state.Rigging = rigging.Begin(__instance, Time.frameCount, __state.Time); }
            catch (Exception e) { StopRigging(e); }
        }
        public static Exception Finish(MethodBase __originalMethod, Stamp __state, Exception __exception)
        {
            try
            {
                if (__state.Time != 0 && methods.TryGetValue(__originalMethod, out var sample))
                {
                    long ended = Stopwatch.GetTimestamp();
                    long ticks = ended - __state.Time;
                    sample.Count++; sample.Ticks += ticks; sample.Maximum = Math.Max(sample.Maximum, ticks);
                    if (allocated != null) sample.Bytes += Math.Max(0, allocated() - __state.Bytes);
                    if (__state.Rigging.Valid && rigging != null && !riggingFailed)
                    {
                        if (Thread.CurrentThread.ManagedThreadId != mainThread) Interlocked.Increment(ref riggingOffThread);
                        else
                            try { rigging.Complete(__state.Rigging, Time.frameCount, ended, __exception); }
                            catch (Exception e) { StopRigging(e); }
                    }
                }
            }
            catch (Exception e) { Disable(e); }
            return __exception;
        }
        static void StopRigging(Exception error)
        {
            // Called only from the verified main-thread integration points.
            riggingFailed = true;
            try { if (rigging != null) rigging.Reset(false); } catch { }
            FailureLog("Rigging detail observations stopped; original behavior and aggregate observations retained", error);
        }
        static void FailureLog(string message, Exception error)
        {
            // Cleanup/logging must not escape a prefix/finalizer and replace the
            // game's exception. Unity logging is never attempted on a worker.
            if (Thread.CurrentThread.ManagedThreadId != mainThread) return;
            try { ContactsFix.Log(message + ": " + error.GetType().Name + ": " + error.Message); }
            catch { }
        }
        static string Short(string value, int limit = 240)
        { return value == null ? "unavailable" : value.Length <= limit ? value : value.Substring(0, limit) + "..."; }
        static void RiggingIdentity()
        {
            if (riggingIdentityReported || riggingMethod == null) return;
            riggingIdentityReported = true;
            var module = riggingMethod.Module;
            int matchingAssemblies = AppDomain.CurrentDomain.GetAssemblies().Count(a => a.GetName().Name == module.Assembly.GetName().Name);
            ContactsFix.Log("Rigging detail module snapshot: assembly=" + Short(module.Assembly.FullName) +
                "; path=" + Short(module.Assembly.Location, 512) + "; mvid=" + module.ModuleVersionId +
                "; reviewed_sha256=" + riggingReviewedHash + "; same_name_loaded_assemblies=" + matchingAssemblies +
                "; method=" + RiggingType + ".Update; unity_frame=" + Time.frameCount + ". Only the reviewed module identified here is observed.");
            try
            {
                var info = Harmony.GetPatchInfo(riggingMethod);
                if (info == null) { ContactsFix.Log("Rigging detail Harmony snapshot: unavailable (no patch info)."); return; }
                var owners = new List<string>();
                int inspected = 0, omittedOwners = 0;
                foreach (var group in new[] { info.Prefixes, info.Postfixes, info.Transpilers, info.Finalizers })
                    foreach (var patch in group)
                    {
                        if (inspected == 64) break;
                        inspected++;
                        string owner = Short(patch.owner, 160);
                        if (!owners.Contains(owner) && owners.Count < 16) owners.Add(owner);
                        else if (!owners.Contains(owner)) omittedOwners++;
                    }
                int omitted = omittedOwners + info.Prefixes.Count + info.Postfixes.Count + info.Transpilers.Count + info.Finalizers.Count - inspected;
                ContactsFix.Log("Rigging detail Harmony snapshot: prefixes=" + info.Prefixes.Count + "; postfixes=" + info.Postfixes.Count +
                    "; transpilers=" + info.Transpilers.Count + "; finalizers=" + info.Finalizers.Count +
                    "; owners=" + (owners.Count == 0 ? "none observed" : string.Join(", ", owners)) +
                    "; omitted_owner_entries=" + omitted + ". Snapshot only; later patch changes are not observed.");
            }
            catch (Exception e) { ContactsFix.Log("Rigging detail Harmony snapshot: unavailable (" + e.GetType().Name + ")."); }
        }
        static void Start()
        {
            mainThread = Thread.CurrentThread.ManagedThreadId;
            var available = new List<ProfilerRecorderHandle>();
            ProfilerRecorderHandle.GetAvailable(available);
            foreach (var handle in available)
            {
                var description = ProfilerRecorderHandle.GetDescription(handle);
                if (!wantedCounters.Contains(description.Name)) continue;
                var recorder = new ProfilerRecorder(handle, 1, ProfilerRecorderOptions.Default | ProfilerRecorderOptions.StartImmediately);
                if (recorder.Valid && recorder.IsRunning)
                    counters.Add(new Counter { Name = description.Name, Unit = description.UnitType, Recorder = recorder });
                else recorder.Dispose();
            }
            try { incremental = UnityEngine.Scripting.GarbageCollector.isIncremental.ToString(); } catch { }
            previous0 = GC.CollectionCount(0); previous1 = GC.CollectionCount(1); previous2 = GC.CollectionCount(2);
            previousBytes = allocated != null ? allocated() : 0;
            active = true;
            if (riggingRequested && riggingMethod != null && !riggingFailed)
            {
                try
                {
                    if (rigging == null) rigging = new RiggingObservationWindow(true);
                    else rigging.Reset(true);
                    rigging.ObserveFrame(Time.frameCount, 0);
                    RiggingIdentity();
                }
                catch (Exception e) { StopRigging(e); }
            }
            ContactsFix.Log("Stutter counter availability: " + (counters.Count == 0 ? "none in this player" : string.Join(", ", counters.Select(c => c.Name + " [" + c.Unit + "]"))) + "; incremental GC=" + incremental + ". Missing counters are unavailable, not zero. First window includes diagnostic startup.");
        }
        internal static void Tick(float wallSeconds)
        {
            if (!installed || failed || !PerformanceReview.Live) return;
            try
            {
                if (!active) { Start(); return; }
                frames++;
                int a = GC.CollectionCount(0), b = GC.CollectionCount(1), c = GC.CollectionCount(2);
                int d0 = Math.Max(0, a - previous0), d1 = Math.Max(0, b - previous1), d2 = Math.Max(0, c - previous2);
                delta0 += d0; delta1 += d1; delta2 += d2;
                if (wallSeconds > 0.05f && (d0 > 0 || d1 > 0 || d2 > 0)) slowWithCollection++;
                previous0 = a; previous1 = b; previous2 = c;
                if (allocated != null)
                {
                    long bytes = allocated(); allocatedBytes += Math.Max(0, bytes - previousBytes); previousBytes = bytes;
                }
                foreach (var counter in counters) counter.Tick();
                if (rigging != null && rigging.Enabled && !riggingFailed)
                    try { rigging.ObserveFrame(Time.frameCount, wallSeconds); }
                    catch (Exception e) { StopRigging(e); }
            }
            catch (Exception e) { Disable(e); }
        }
        internal static void Report()
        {
            if (!active || failed) return;
            try
            {
                double ms = 1000.0 / Stopwatch.Frequency;
                ContactsFix.Log("Stutter memory (between Update observations; GC/frame overlap is correlation): frames=" + frames +
                    "; collections gen0/1/2=" + delta0 + "/" + delta1 + "/" + delta2 +
                    "; >50ms observations with collection=" + slowWithCollection +
                    "; main-thread allocated=" + (allocated != null ? (allocatedBytes / 1048576.0).ToString("F2") + " MiB" : "unavailable") +
                    "; incremental GC=" + incremental + ".");
                var measured = methods.Values.Where(s => s.Count != 0).ToArray();
                ContactsFix.Log("Stutter UI methods (elapsed; nested; do not add): " + string.Join(" | ", measured.OrderByDescending(s => s.Maximum).Take(10).Select(s =>
                    s.Name + " " + s.Count + "x avg " + (s.Ticks * ms / s.Count).ToString("F3", CultureInfo.InvariantCulture) + " max " + (s.Maximum * ms).ToString("F2") + " ms")));
                if (frames > 0)
                    ContactsFix.Log("Stutter cost a frame (elapsed; nested; do not add): " + string.Join(" | ", measured.OrderByDescending(s => s.Ticks).Take(14).Select(s =>
                        s.Name + " " + (s.Ticks * ms / frames).ToString("F2", CultureInfo.InvariantCulture) + " ms")));
                if (allocated != null)
                    ContactsFix.Log("Stutter UI allocations (nested; main thread): " + string.Join(" | ", measured.OrderByDescending(s => s.Bytes).Take(6).Select(s => s.Name + " " + (s.Bytes / 1048576.0).ToString("F2") + " MiB")));
                foreach (var counter in counters.Where(c => c.Count != 0))
                    ContactsFix.Log("Stutter native counter: " + counter.Name + "; unit=" + counter.Unit + "; polls=" + counter.Count +
                        "; last=" + counter.Last + "; max=" + counter.Maximum + "; nonzero=" + counter.Nonzero + "; nonzero_avg=" + (counter.Nonzero == 0 ? 0 : counter.Total / counter.Nonzero) + ". Marker values may persist between events; waits are not CPU/GPU attribution.");
                if (rigging != null && rigging.Enabled && !riggingFailed)
                    try { ReportRigging(ms); }
                    catch (Exception e) { StopRigging(e); }
                ClearWindow();
            }
            catch (Exception e) { Disable(e); }
        }
        static void ReportRigging(double millisecondsPerTick)
        {
            var summary = rigging.TakeSnapshot();
            var histogram = new StringBuilder();
            for (int i = 0; i < summary.CallsPerFrame.Length; i++)
                if (summary.CallsPerFrame[i] != 0)
                {
                    if (histogram.Length != 0) histogram.Append(",");
                    histogram.Append(i).Append(i > RiggingObservationWindow.ExactCallLimit ? "+:" : ":").Append(summary.CallsPerFrame[i]);
                }
            ContactsFix.Log("Rigging detail window: schema=1; epoch=" + summary.Epoch + "; closed_frames=" + summary.ClosedFrames +
                "; complete_frames=" + summary.CompleteFrames + "; incomplete_frames=" + summary.IncompleteFrames +
                "; complete_frame_calls=" + summary.CompleteFrameCalls + "; calls_per_frame_histogram=" +
                (summary.CompleteFrames == 0 ? "unavailable" : histogram.ToString()) +
                "; started=" + summary.Calls + "; completed=" + summary.Completed + "; hook_exceptions=" + summary.Throws +
                "; nested_calls=" + summary.NestedCalls + "; tracked_ids=" + summary.TrackedIdentities +
                "; receiver_ids_in_window=" + summary.Receivers.Count(r => r.Calls != 0) +
                "; weakly_reachable_ids=" + summary.WeaklyReachableIdentities +
                "; deferred_frame=" + (summary.CurrentFrameObserved ? summary.CurrentFrame.ToString() : "unavailable") +
                "; deferred_calls_so_far=" + (summary.CurrentFrameObserved ? summary.DeferredCalls.ToString() : "unavailable") +
                "; pending_invocations=" + summary.PendingInvocations +
                "; off_thread_hook_observations=" + Interlocked.Exchange(ref riggingOffThread, 0) +
                "; null_receiver_calls=" + summary.NullReceiverCalls + "; receiver_overflow_calls=" + summary.ReceiverOverflowCalls +
                "; pending_overflow_calls=" + summary.PendingOverflowCalls + "; frame_buffer_overflows=" + summary.FrameBufferOverflows +
                "; missing_frame_observations=" + summary.MissingFrameObservations + "; out_of_order=" + summary.OutOfOrderObservations +
                "; late_completions=" + summary.LateCompletions + "; cross_frame_completions=" + summary.CrossFrameCompletions +
                "; untimed_hook_exceptions=" + summary.UntimedOriginalExceptions +
                "; invalid_durations=" + summary.InvalidDurations + "; invalid_wall_samples=" + summary.InvalidWallSamples +
                "; saturated=" + summary.Saturated + ". Only closed complete frames enter the histogram; current frame carries into the next report.");
            string receiverText = summary.Receivers.All(r => r.Calls == 0) ? "unavailable (no tracked calls in closed frames)" :
                string.Join(" | ", summary.Receivers.Where(r => r.Calls != 0).Select(r => "id=" + r.Id +
                    ",weak=" + r.WeaklyReachable + ",frames=" + r.Frames + ",started=" + r.Calls + ",completed=" + r.Completed +
                    ",hook_throws=" + r.Throws + ",avg_ms=" + (r.Completed == 0 ? "unavailable" : (r.Ticks * millisecondsPerTick / r.Completed).ToString("F3", CultureInfo.InvariantCulture)) +
                    ",max_ms=" + (r.Completed == 0 ? "unavailable" : (r.Maximum * millisecondsPerTick).ToString("F3", CultureInfo.InvariantCulture))));
            ContactsFix.Log("Rigging detail receivers (managed reference identity within this mission, not provider ownership or Unity instance IDs; weak reachability is not Unity lifecycle): " + receiverText);
            ContactsFix.Log("Rigging detail interval examples: slow_intervals=" + summary.SlowIntervals +
                "; omitted=" + summary.OmittedSlowIntervals + "; examples=" +
                (summary.Stalls.Length == 0 ? "none observed" : string.Join(" | ", summary.Stalls.Select(s =>
                    "wall_report_frame=" + s.ReportFrame + ",wall_ms=" + s.WallMilliseconds.ToString("F3", CultureInfo.InvariantCulture) +
                    ",previous_method_frame=" + s.PreviousFrame + ",observed=" + s.PreviousObserved + ",complete=" + s.PreviousComplete +
                    (s.PreviousObserved ? ",started=" + s.Calls + ",completed=" + s.Completed + ",hook_throws=" + s.Throws +
                    ",nested_elapsed_ms=" + (s.Ticks * millisecondsPerTick).ToString("F3", CultureInfo.InvariantCulture) +
                    ",max_call_ms=" + (s.Maximum * millisecondsPerTick).ToString("F3", CultureInfo.InvariantCulture) : ",method_timing=unavailable")))) +
                ". Previous-frame association only, not CPU/GPU attribution; native last/max counters are not joined to these examples. Nested durations are not additive.");
        }
        static void ClearWindow()
        {
            frames = delta0 = delta1 = delta2 = slowWithCollection = 0; allocatedBytes = 0;
            foreach (var sample in methods.Values) sample.Clear();
            foreach (var counter in counters) counter.Clear();
        }
        static void Disable(Exception e)
        {
            failed = true;
            try { End(); } catch { }
            FailureLog("Stutter observations stopped; original behavior retained", e);
        }
        internal static void Reset() { End(); failed = false; ClearWindow(); }
        internal static void End()
        {
            active = false;
            try { if (rigging != null) rigging.Reset(false); } catch { riggingFailed = true; }
            Interlocked.Exchange(ref riggingOffThread, 0);
            foreach (var counter in counters)
                try { counter.Recorder.Dispose(); } catch { }
            counters.Clear();
        }
    }
}
