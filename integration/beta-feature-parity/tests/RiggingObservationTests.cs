using System;
using System.Runtime.CompilerServices;
using System.Threading;

namespace Sest.UiFixes
{
    static class RiggingObservationTests
    {
        static int checks;
        static void Check(bool value, string why) { checks++; if (!value) throw new Exception(why); }
        sealed class EqualReceiver
        {
            public override bool Equals(object other) { return other is EqualReceiver; }
            public override int GetHashCode() { return 1; }
        }
        static RiggingObservationWindow Ready(int frame = 1)
        {
            var result = new RiggingObservationWindow(true);
            result.ObserveFrame(frame - 1, 0.01); result.ObserveFrame(frame, 0.01);
            result.TakeSnapshot(); return result;
        }
        static void Call(RiggingObservationWindow tracker, object receiver, int frame, long start, long end, Exception original = null)
        {
            var token = tracker.Begin(receiver, frame, start);
            Check(ReferenceEquals(tracker.Complete(token, frame, end, original), original), "Original exception identity must survive finalization");
        }
        [MethodImpl(MethodImplOptions.NoInlining)]
        static WeakReference AddWeakReceiver(RiggingObservationWindow tracker)
        {
            var value = new object(); var weak = new WeakReference(value);
            Call(tracker, value, 1, 10, 20); return weak;
        }
        static void Main()
        {
            foreach (string on in new[] { "1", "1\r\n", " \t1\n" })
                Check(RiggingObservationWindow.IsOptIn(on), "The single token 1 must allow surrounding file whitespace");
            foreach (string off in new[] { null, "", "0", "true", "1 extra", "11", new string(' ', 65) + "1" })
                Check(!RiggingObservationWindow.IsOptIn(off), "Missing, oversized or other flag content must remain disabled");
            var error = new InvalidOperationException("original failure");
            var disabled = new RiggingObservationWindow(false);
            disabled.ObserveFrame(1, 0.2);
            var absent = disabled.Begin(new object(), 1, 10);
            Check(!absent.Valid, "Disabled observation must create no invocation token");
            Check(ReferenceEquals(disabled.Complete(absent, 1, 20, error), error), "Disabled finalization must preserve original failure");
            var snapshot = disabled.TakeSnapshot();
            Check(!snapshot.Enabled && snapshot.Calls == 0 && snapshot.TrackedIdentities == 0 && snapshot.SlowIntervals == 0,
                "Disabled observation must collect no identity, timing or interval data");

            var initial = new RiggingObservationWindow(true);
            Check(!initial.Begin(new object(), 10, 1).Valid, "Before the first Unity-frame observation, timing is unobserved");
            initial.ObserveFrame(10, 0.02); Call(initial, new object(), 10, 5, 10);
            initial.ObserveFrame(11, 0.06); snapshot = initial.TakeSnapshot();
            Check(snapshot.ClosedFrames == 1 && snapshot.IncompleteFrames == 1 && snapshot.CompleteFrames == 0,
                "The activation frame is partial and must not claim a complete calls-per-frame sample");
            Check(snapshot.Stalls.Length == 1 && snapshot.Stalls[0].PreviousObserved && !snapshot.Stalls[0].PreviousComplete,
                "An initial partial-frame stall remains explicitly incomplete");

            var tracker = Ready(); var first = new EqualReceiver(); var second = new EqualReceiver();
            Call(tracker, first, 1, 10, 20); Call(tracker, second, 1, 30, 50); Call(tracker, first, 1, 60, 90);
            tracker.ObserveFrame(2, 0.02); snapshot = tracker.TakeSnapshot();
            Check(snapshot.CompleteFrames == 1 && snapshot.CallsPerFrame[3] == 1 && snapshot.CompleteFrameCalls == 3,
                "Three invocations in one closed frame must create exactly one histogram entry");
            Check(snapshot.TrackedIdentities == 2 && snapshot.Receivers[0].Calls == 2 && snapshot.Receivers[1].Calls == 1,
                "Receiver identity must use references despite identical Equals/GetHashCode");
            Check(snapshot.Receivers[0].Id != snapshot.Receivers[1].Id && snapshot.Receivers[0].Ticks == 40,
                "Receiver counts and durations must remain separate");
            tracker.ObserveFrame(3, 0.02); snapshot = tracker.TakeSnapshot();
            Check(snapshot.CallsPerFrame[0] == 1 && snapshot.CompleteFrames == 1 && snapshot.Calls == 0,
                "An observed frame without any Rigging calls is zero, not an absent sample");

            tracker = Ready();
            var outer = tracker.Begin(first, 1, 10); var inner = tracker.Begin(second, 1, 12);
            Check(tracker.Complete(inner, 1, 15, null) == null, "Nested invocation should complete independently");
            Check(ReferenceEquals(tracker.Complete(outer, 1, 20, error), error), "Thrown original must survive reentrant observations");
            tracker.Complete(outer, 1, 21, error); // A repeated finalizer must be ignored.
            tracker.ObserveFrame(2, 0.08); snapshot = tracker.TakeSnapshot();
            Check(snapshot.Calls == 2 && snapshot.Completed == 2 && snapshot.Throws == 1 && snapshot.NestedCalls == 1,
                "Reentrant calls and a thrown original must be counted exactly once");
            Check(snapshot.Ticks == 13 && snapshot.Maximum == 10 && snapshot.CallsPerFrame[2] == 1,
                "Nested elapsed times remain explicit; no stack-singleton state may overwrite the outer call");
            Check(snapshot.Stalls[0].ReportFrame == 2 && snapshot.Stalls[0].PreviousFrame == 1 && snapshot.Stalls[0].Ticks == 13,
                "A wall interval reported at F must label method work from F-1 without native-counter attribution");

            tracker = Ready(); outer = tracker.Begin(first, 1, 10);
            snapshot = tracker.TakeSnapshot();
            Check(snapshot.ClosedFrames == 0 && snapshot.Calls == 0, "Reporting mid-frame must retain that frame and open token");
            Check(snapshot.CurrentFrameObserved && snapshot.CurrentFrame == 1 && snapshot.DeferredCalls == 1 && snapshot.PendingInvocations == 1,
                "An unfinished reporting frame and invocation must be disclosed rather than presented as zero work");
            Call(tracker, second, 1, 12, 15);
            tracker.Complete(outer, 1, 20, null); tracker.ObserveFrame(2, 0.02);
            snapshot = tracker.TakeSnapshot();
            Check(snapshot.CompleteFrames == 1 && snapshot.CallsPerFrame[2] == 1 && snapshot.Receivers[0].Calls == 1,
                "Callbacks on both sides of a report boundary must stay in one frame cohort");
            Call(tracker, first, 2, 21, 25); tracker.ObserveFrame(3, 0.02); var later = tracker.TakeSnapshot();
            Check(later.TrackedIdentities == 2 && later.Receivers[0].Id == snapshot.Receivers[0].Id && later.Receivers[0].Calls == 1,
                "IDs must remain stable across windows while per-window totals reset");

            tracker = Ready(); outer = tracker.Begin(first, 1, 10); tracker.Reset(true);
            tracker.ObserveFrame(99, 0.01); tracker.ObserveFrame(100, 0.01); tracker.TakeSnapshot();
            inner = tracker.Begin(second, 100, 20);
            Check(ReferenceEquals(tracker.Complete(outer, 100, 25, error), error), "An old mission token must preserve the original exception");
            tracker.Complete(inner, 100, 30, null); tracker.ObserveFrame(101, 0.02); snapshot = tracker.TakeSnapshot();
            Check(snapshot.Calls == 1 && snapshot.Completed == 1 && snapshot.TrackedIdentities == 1 && snapshot.Throws == 0,
                "Reset must invalidate old tokens even when their pending slots are reused");
            tracker.Reset(false); Check(!tracker.Begin(first, 101, 50).Valid, "Disabling must stop future identity collection");

            tracker = Ready(); var held = new object[RiggingObservationWindow.ReceiverLimit + 1];
            for (int i = 0; i < held.Length; i++) { held[i] = new object(); Call(tracker, held[i], 1, i, i + 1); }
            tracker.ObserveFrame(2, 0.02); snapshot = tracker.TakeSnapshot();
            Check(snapshot.TrackedIdentities == RiggingObservationWindow.ReceiverLimit && snapshot.ReceiverOverflowCalls == 1,
                "Identity storage must stop growing at the receiver cap and disclose untracked calls");
            Check(snapshot.CallsPerFrame[RiggingObservationWindow.ExactCallLimit + 1] == 1 && snapshot.CompleteFrameCalls == held.Length,
                "Calls beyond histogram precision belong in its labelled overflow bin, retaining the actual call total");
            GC.KeepAlive(held);

            tracker = Ready(); var tokens = new RiggingObservationWindow.Token[RiggingObservationWindow.PendingLimit + 1];
            for (int i = 0; i < tokens.Length; i++) tokens[i] = tracker.Begin(first, 1, i);
            for (int i = tokens.Length - 1; i >= 0; i--) tracker.Complete(tokens[i], 1, 100, null);
            tracker.ObserveFrame(2, 0.02); snapshot = tracker.TakeSnapshot();
            Check(snapshot.PendingOverflowCalls == 1 && snapshot.Calls == tokens.Length && snapshot.Completed == tokens.Length - 1,
                "Pending-call overflow must be bounded and distinguish started from completed observations");
            Check(snapshot.CompleteFrames == 0 && snapshot.IncompleteFrames == 1,
                "A frame with an untracked invocation must not enter the complete histogram");

            tracker = Ready(); outer = tracker.Begin(first, 1, 10); inner = tracker.Begin(second, 1 + RiggingObservationWindow.FrameLimit, 20);
            tracker.Complete(outer, 1, 30, error); tracker.Complete(inner, 1 + RiggingObservationWindow.FrameLimit, 40, null);
            snapshot = tracker.TakeSnapshot();
            Check(snapshot.FrameBufferOverflows == 1 && snapshot.LateCompletions == 1 && snapshot.UntimedOriginalExceptions == 1,
                "A bounded frame-slot collision must not attach a late completion to a different frame");

            tracker = Ready(); outer = tracker.Begin(first, 1, 10);
            Check(ReferenceEquals(tracker.Complete(outer, 2, 20, error), error), "Cross-frame originals still propagate");
            tracker.ObserveFrame(2, 0.1); snapshot = tracker.TakeSnapshot();
            Check(snapshot.CrossFrameCompletions == 1 && snapshot.UntimedOriginalExceptions == 1 && snapshot.IncompleteFrames == 1,
                "A cross-frame duration is unassigned, not invented as a same-frame measurement");
            Check(!snapshot.Stalls[0].PreviousComplete, "Cross-frame interval examples must retain the incomplete marker");

            tracker = Ready(); Call(tracker, first, 1, 20, 10, error); tracker.ObserveFrame(2, double.NaN);
            snapshot = tracker.TakeSnapshot();
            Check(snapshot.InvalidDurations == 1 && snapshot.InvalidWallSamples == 1 && snapshot.Completed == 0 && snapshot.Ticks == 0,
                "Invalid timing values must never become plausible zero/negative duration observations");
            tracker = Ready(); Call(tracker, first, 1, 0, long.MaxValue); Call(tracker, first, 1, 0, 100);
            tracker.ObserveFrame(2, 0.02); snapshot = tracker.TakeSnapshot();
            Check(snapshot.Saturated && snapshot.Ticks == long.MaxValue && snapshot.Ticks >= 0,
                "Counter overflow must saturate visibly rather than wrap negative");

            tracker = Ready(); tracker.ObserveFrame(1, 10); tracker.ObserveFrame(0, 10);
            Check(!tracker.Begin(first, 0, 0).Valid, "Earlier-frame callbacks must not rewrite a closed chronology");
            tracker.ObserveFrame(6, 0.2); snapshot = tracker.TakeSnapshot();
            Check(snapshot.MissingFrameObservations == 4 && snapshot.OutOfOrderObservations == 2 && snapshot.SlowIntervals == 1,
                "Missing frames, out-of-order callbacks and duplicate ticks must remain distinguishable");
            Check(!snapshot.Stalls[0].PreviousObserved, "A missing previous frame must be labelled unavailable, not zero calls");

            tracker = Ready();
            for (int i = 1; i <= 7; i++) { Call(tracker, first, i, i * 100, i * 100 + 5); tracker.ObserveFrame(i + 1, 0.05 + i * 0.01); }
            snapshot = tracker.TakeSnapshot();
            Check(snapshot.SlowIntervals == 7 && snapshot.Stalls.Length == RiggingObservationWindow.StallLimit && snapshot.OmittedSlowIntervals == 3,
                "Stall output must be capped with an explicit omitted count");
            Check(snapshot.Stalls[0].ReportFrame == 8 && snapshot.Stalls[3].ReportFrame == 5,
                "Bounded interval examples must retain the four largest observations deterministically");
            tracker.ObserveFrame(9, 0.01); snapshot = tracker.TakeSnapshot();
            Check(snapshot.Stalls.Length == 0 && snapshot.SlowIntervals == 0 && snapshot.CallsPerFrame[0] == 1,
                "Report reset must clear example/history totals while preserving the current-frame boundary");

            tracker = Ready(); WeakReference weak = null;
            // Mono may conservatively keep a dead local in the current stack.
            // A joined short-lived thread removes that stack without weakening
            // the assertion that the tracker itself must hold only weak refs.
            var creator = new Thread(() => weak = AddWeakReceiver(tracker));
            creator.Start(); creator.Join(); creator = null;
            GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
            Check(!weak.IsAlive, "The tracker must not strongly retain an observed receiver");
            tracker.ObserveFrame(2, 0.02); snapshot = tracker.TakeSnapshot();
            Check(snapshot.TrackedIdentities == 1 && snapshot.WeaklyReachableIdentities == 0 && !snapshot.Receivers[0].WeaklyReachable,
                "A collected receiver keeps its historical identity without being described as live");
            Console.WriteLine("Rigging observation checks passed: " + checks);
        }
    }
}
