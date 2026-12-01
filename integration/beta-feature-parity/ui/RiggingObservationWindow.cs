using System;

namespace Sest.UiFixes
{
    // Main-thread-only bookkeeping. No Unity APIs, strong receiver references,
    // growing collections, or allocation on an already-known receiver's call.
    internal sealed class RiggingObservationWindow
    {
        internal const int ReceiverLimit = 32, PendingLimit = 32, FrameLimit = 8;
        internal const int ExactCallLimit = 16, StallLimit = 4;

        internal struct Token
        {
            internal int Epoch, Slot;
            internal long Ticket;
            internal bool Valid { get { return Ticket != 0; } }
        }
        internal struct ReceiverSummary
        {
            internal int Id;
            internal bool WeaklyReachable;
            internal long Calls, Completed, Throws, Ticks, Maximum, Frames;
        }
        internal struct Stall
        {
            internal int ReportFrame, PreviousFrame;
            internal double WallMilliseconds;
            internal bool PreviousObserved, PreviousComplete;
            internal long Calls, Completed, Throws, Ticks, Maximum;
        }
        internal sealed class Snapshot
        {
            internal bool Enabled, Saturated;
            internal bool CurrentFrameObserved;
            internal int Epoch, TrackedIdentities, WeaklyReachableIdentities;
            internal int CurrentFrame, PendingInvocations;
            internal long DeferredCalls;
            internal long ClosedFrames, CompleteFrames, IncompleteFrames, CompleteFrameCalls;
            internal long Calls, Completed, Throws, Ticks, Maximum, NestedCalls;
            internal long NullReceiverCalls, ReceiverOverflowCalls, PendingOverflowCalls;
            internal long FrameBufferOverflows, OutOfOrderObservations, MissingFrameObservations;
            internal long LateCompletions, CrossFrameCompletions, InvalidDurations, InvalidWallSamples, UntimedOriginalExceptions;
            internal long SlowIntervals, OmittedSlowIntervals;
            internal long[] CallsPerFrame;
            internal ReceiverSummary[] Receivers;
            internal Stall[] Stalls;
        }
        sealed class Frame
        {
            internal bool Used, Observed, FirstPartial, Incomplete;
            internal int Number, Open;
            internal long Generation, Calls, Completed, Throws, Ticks, Maximum, Nested;
            internal readonly long[] CallsByReceiver = new long[ReceiverLimit];
            internal readonly long[] CompletedByReceiver = new long[ReceiverLimit];
            internal readonly long[] ThrowsByReceiver = new long[ReceiverLimit];
            internal readonly long[] TicksByReceiver = new long[ReceiverLimit];
            internal readonly long[] MaximumByReceiver = new long[ReceiverLimit];
            internal void Clear()
            {
                Used = Observed = FirstPartial = Incomplete = false; Open = 0;
                Calls = Completed = Throws = Ticks = Maximum = Nested = 0;
                Array.Clear(CallsByReceiver, 0, ReceiverLimit);
                Array.Clear(CompletedByReceiver, 0, ReceiverLimit);
                Array.Clear(ThrowsByReceiver, 0, ReceiverLimit);
                Array.Clear(TicksByReceiver, 0, ReceiverLimit);
                Array.Clear(MaximumByReceiver, 0, ReceiverLimit);
            }
        }
        struct Pending
        {
            internal bool Used;
            internal int FrameSlot, Receiver;
            internal long FrameGeneration, Started, Ticket;
        }

        readonly WeakReference[] receivers = new WeakReference[ReceiverLimit];
        readonly ReceiverSummary[] receiverTotals = new ReceiverSummary[ReceiverLimit];
        readonly Frame[] frames = new Frame[FrameLimit];
        readonly Pending[] pending = new Pending[PendingLimit];
        readonly long[] histogram = new long[ExactCallLimit + 2];
        readonly Stall[] stalls = new Stall[StallLimit];
        Snapshot totals = new Snapshot();
        int epoch, receiverCount, pendingCount, stallCount;
        int lastObserved, firstFrame;
        bool hasObservation;
        long nextTicket, nextGeneration;
        internal bool Enabled { get; private set; }
        internal static bool IsOptIn(string text)
        { return text != null && text.Length <= 64 && text.Trim() == "1"; }

        internal RiggingObservationWindow(bool enabled)
        {
            for (int i = 0; i < frames.Length; i++) frames[i] = new Frame();
            Reset(enabled);
        }
        internal void Reset(bool enabled)
        {
            // Epoch invalidates finalizers belonging to an ended mission.
            epoch = epoch == int.MaxValue ? 1 : epoch + 1;
            Enabled = enabled; receiverCount = pendingCount = stallCount = 0;
            nextTicket = nextGeneration = 0; hasObservation = false;
            Array.Clear(receivers, 0, receivers.Length);
            Array.Clear(receiverTotals, 0, receiverTotals.Length);
            Array.Clear(pending, 0, pending.Length);
            Array.Clear(histogram, 0, histogram.Length);
            Array.Clear(stalls, 0, stalls.Length);
            foreach (var frame in frames) frame.Clear();
            totals = new Snapshot();
        }
        void Add(ref long field, long value)
        {
            if (value < 0 || field > long.MaxValue - value)
            { field = long.MaxValue; totals.Saturated = true; }
            else field += value;
        }
        int Receiver(object receiver)
        {
            if (ReferenceEquals(receiver, null)) { Add(ref totals.NullReceiverCalls, 1); return -1; }
            for (int i = 0; i < receiverCount; i++)
                if (ReferenceEquals(receivers[i].Target, receiver)) return i;
            // Do not recycle dead IDs: allocation is capped for the whole mission,
            // and a destroyed/recreated object must never inherit an old identity.
            if (receiverCount == ReceiverLimit) { Add(ref totals.ReceiverOverflowCalls, 1); return -1; }
            int result = receiverCount++;
            receivers[result] = new WeakReference(receiver);
            receiverTotals[result].Id = result + 1;
            return result;
        }
        int Slot(int number) { return (int)((uint)number % FrameLimit); }
        Frame Find(int number)
        {
            var frame = frames[Slot(number)];
            return frame.Used && frame.Number == number ? frame : null;
        }
        Frame Get(int number)
        {
            var frame = frames[Slot(number)];
            if (frame.Used && frame.Number == number) return frame;
            if (frame.Used)
            {
                Add(ref totals.FrameBufferOverflows, 1);
                Close(frame, false);
            }
            frame.Clear(); frame.Used = true; frame.Number = number;
            frame.FirstPartial = !hasObservation || number == firstFrame;
            frame.Generation = ++nextGeneration;
            return frame;
        }
        internal Token Begin(object receiver, int frameNumber, long timestamp)
        {
            if (!Enabled || !hasObservation) return default(Token);
            if (frameNumber < lastObserved)
            { Add(ref totals.OutOfOrderObservations, 1); return default(Token); }
            var frame = Get(frameNumber);
            Add(ref frame.Calls, 1);
            int receiverIndex = Receiver(receiver);
            if (receiverIndex >= 0) Add(ref frame.CallsByReceiver[receiverIndex], 1);
            if (pendingCount != 0) Add(ref frame.Nested, 1);
            int slot = -1;
            for (int i = 0; i < pending.Length; i++) if (!pending[i].Used) { slot = i; break; }
            if (slot < 0 || nextTicket == long.MaxValue)
            {
                Add(ref totals.PendingOverflowCalls, 1); frame.Incomplete = true;
                return default(Token);
            }
            pending[slot] = new Pending { Used = true, FrameSlot = Slot(frameNumber),
                FrameGeneration = frame.Generation, Receiver = receiverIndex,
                Started = timestamp, Ticket = ++nextTicket };
            pendingCount++; frame.Open++;
            return new Token { Epoch = epoch, Slot = slot, Ticket = nextTicket };
        }
        // Return the exact exception passed into our Harmony finalizer. Other
        // owners may have created/transformed it or skipped the original body.
        internal Exception Complete(Token token, int frameNumber, long timestamp, Exception original)
        {
            if (!Enabled || !token.Valid || token.Epoch != epoch || token.Slot < 0 || token.Slot >= pending.Length)
                return original;
            var call = pending[token.Slot];
            if (!call.Used || call.Ticket != token.Ticket) return original;
            pending[token.Slot] = default(Pending); pendingCount--;
            var frame = frames[call.FrameSlot];
            if (!frame.Used || frame.Generation != call.FrameGeneration)
            {
                Add(ref totals.LateCompletions, 1);
                if (original != null) Add(ref totals.UntimedOriginalExceptions, 1);
                return original;
            }
            frame.Open--;
            if (frame.Number != frameNumber)
            {
                Add(ref totals.CrossFrameCompletions, 1); frame.Incomplete = true;
                if (original != null) Add(ref totals.UntimedOriginalExceptions, 1);
                return original;
            }
            if (timestamp < call.Started || (call.Started < 0 && timestamp > long.MaxValue + call.Started))
            {
                Add(ref totals.InvalidDurations, 1); frame.Incomplete = true;
                if (original != null) Add(ref totals.UntimedOriginalExceptions, 1);
                return original;
            }
            long elapsed = timestamp - call.Started;
            Add(ref frame.Completed, 1); Add(ref frame.Ticks, elapsed);
            frame.Maximum = Math.Max(frame.Maximum, elapsed);
            if (original != null) Add(ref frame.Throws, 1);
            if (call.Receiver >= 0)
            {
                int i = call.Receiver;
                Add(ref frame.CompletedByReceiver[i], 1); Add(ref frame.TicksByReceiver[i], elapsed);
                frame.MaximumByReceiver[i] = Math.Max(frame.MaximumByReceiver[i], elapsed);
                if (original != null) Add(ref frame.ThrowsByReceiver[i], 1);
            }
            return original;
        }
        bool CompleteFrame(Frame frame, bool adjacentBoundary)
        {
            return adjacentBoundary && frame.Observed && !frame.FirstPartial && !frame.Incomplete &&
                frame.Open == 0 && frame.Completed == frame.Calls;
        }
        void Close(Frame frame, bool adjacentBoundary)
        {
            bool complete = CompleteFrame(frame, adjacentBoundary);
            Add(ref totals.ClosedFrames, 1);
            Add(ref totals.Calls, frame.Calls); Add(ref totals.Completed, frame.Completed);
            Add(ref totals.Throws, frame.Throws); Add(ref totals.Ticks, frame.Ticks);
            Add(ref totals.NestedCalls, frame.Nested); totals.Maximum = Math.Max(totals.Maximum, frame.Maximum);
            if (complete)
            {
                Add(ref totals.CompleteFrames, 1); Add(ref totals.CompleteFrameCalls, frame.Calls);
                Add(ref histogram[(int)Math.Min(ExactCallLimit + 1L, frame.Calls)], 1);
            }
            else Add(ref totals.IncompleteFrames, 1);
            for (int i = 0; i < receiverCount; i++)
            {
                if (frame.CallsByReceiver[i] == 0) continue;
                Add(ref receiverTotals[i].Frames, 1); Add(ref receiverTotals[i].Calls, frame.CallsByReceiver[i]);
                Add(ref receiverTotals[i].Completed, frame.CompletedByReceiver[i]);
                Add(ref receiverTotals[i].Throws, frame.ThrowsByReceiver[i]);
                Add(ref receiverTotals[i].Ticks, frame.TicksByReceiver[i]);
                receiverTotals[i].Maximum = Math.Max(receiverTotals[i].Maximum, frame.MaximumByReceiver[i]);
            }
            frame.Clear();
        }
        void RememberStall(int frameNumber, double milliseconds, Frame previous)
        {
            Add(ref totals.SlowIntervals, 1);
            var value = new Stall { ReportFrame = frameNumber, PreviousFrame = frameNumber - 1,
                WallMilliseconds = milliseconds, PreviousObserved = previous != null,
                PreviousComplete = previous != null && CompleteFrame(previous, true) };
            if (previous != null)
            {
                value.Calls = previous.Calls; value.Completed = previous.Completed; value.Throws = previous.Throws;
                value.Ticks = previous.Ticks; value.Maximum = previous.Maximum;
            }
            int insert = 0;
            while (insert < stallCount && stalls[insert].WallMilliseconds >= milliseconds) insert++;
            if (insert >= StallLimit) return;
            int last = Math.Min(stallCount, StallLimit - 1);
            for (int i = last; i > insert; i--) stalls[i] = stalls[i - 1];
            stalls[insert] = value; if (stallCount < StallLimit) stallCount++;
        }
        internal void ObserveFrame(int frameNumber, double wallSeconds)
        {
            if (!Enabled) return;
            if (hasObservation && frameNumber <= lastObserved)
            {
                if (frameNumber < lastObserved) Add(ref totals.OutOfOrderObservations, 1);
                return; // Duplicate GameMain callbacks never double-count a frame.
            }
            if (!hasObservation)
            {
                hasObservation = true; firstFrame = frameNumber; lastObserved = frameNumber;
                Get(frameNumber).Observed = true;
                return; // No earlier interval/receiver work was observed.
            }
            long gap = (long)frameNumber - lastObserved - 1;
            if (gap > 0) Add(ref totals.MissingFrameObservations, gap);
            var previous = Find(frameNumber - 1);
            if (wallSeconds <= 0 || double.IsNaN(wallSeconds) || double.IsInfinity(wallSeconds))
                Add(ref totals.InvalidWallSamples, 1);
            else if (wallSeconds > 0.05) RememberStall(frameNumber, wallSeconds * 1000, previous);
            // Frame F's callbacks can occur on either side of our GameMain
            // postfix. Close only frames older than F, retaining F across reports.
            foreach (var frame in frames)
                if (frame.Used && frame.Number < frameNumber) Close(frame, frame.Number == frameNumber - 1);
            lastObserved = frameNumber; Get(frameNumber).Observed = true;
        }
        internal Snapshot TakeSnapshot()
        {
            var result = totals; totals = new Snapshot();
            result.Enabled = Enabled; result.Epoch = epoch; result.TrackedIdentities = receiverCount;
            var current = hasObservation ? Find(lastObserved) : null;
            result.CurrentFrameObserved = current != null;
            result.CurrentFrame = lastObserved; result.DeferredCalls = current == null ? 0 : current.Calls;
            result.PendingInvocations = pendingCount;
            result.CallsPerFrame = (long[])histogram.Clone(); Array.Clear(histogram, 0, histogram.Length);
            result.Receivers = new ReceiverSummary[receiverCount];
            for (int i = 0; i < receiverCount; i++)
            {
                result.Receivers[i] = receiverTotals[i];
                result.Receivers[i].WeaklyReachable = receivers[i].IsAlive;
                if (result.Receivers[i].WeaklyReachable) result.WeaklyReachableIdentities++;
                receiverTotals[i] = new ReceiverSummary { Id = i + 1 };
            }
            result.Stalls = new Stall[stallCount]; Array.Copy(stalls, result.Stalls, stallCount);
            result.OmittedSlowIntervals = Math.Max(0, result.SlowIntervals - stallCount);
            Array.Clear(stalls, 0, stalls.Length); stallCount = 0;
            return result;
        }
    }
}
