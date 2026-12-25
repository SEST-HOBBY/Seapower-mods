// Room on the thread pool for Keel's calls.
//
// Keel 0.9.1 hands every Prepare call to the shared thread pool (Task.Run) and
// gives up on the whole pass when one has not answered after 30 seconds. Two
// starts on 25 December 2026 ended that way although MNO's own work for all
// the DLLs is about four seconds: Keel had stopped waiting for the loading
// screen (its 180 s ran out), so the pass ran while the game was still loading
// units, and the one call that failed had not finished after a 31 s frame.
// Mono's pool lets only a few pieces of work run at once (the number of
// processors to begin with) and adds one place about every half second, so
// work the game queued first can keep a call waiting. That this is what
// happened is an inference; the log does not name the cause.
//
// So for the length of a pass the pool's minimum is raised, and put back when
// the last DLL Keel offered was asked about, or after three minutes. On Mono
// the new minimum counts only once the pool next adjusts itself, which it does
// as work finishes, never while it is full: about a second of empty jobs makes
// it adjust at once (tests/WorkerRoomTests.cs measures both). It helps when the
// pool fills up during the pass, not when it was full before.
using System;
using System.Threading;

namespace MNO.Loader;

internal sealed class WorkerRoom
{
    internal const int Extra = 32;
    internal const int LongestMs = 180000;
    private const int Nudges = 100, NudgeMs = 10;

    private readonly object gate = new();
    private readonly int before, raised, io;
    private int left;
    private bool done;
    private Timer timer;

    private WorkerRoom(int before, int io, int raised, int calls)
    {
        this.before = before; this.io = io; this.raised = raised; left = calls;
    }

    internal static WorkerRoom Make(int calls)
    {
        try {
            ThreadPool.GetMinThreads(out int workers, out int io);
            ThreadPool.GetMaxThreads(out int most, out _);
            int raised = Math.Min(most, Math.Max(workers, Environment.ProcessorCount + Extra));
            var room = new WorkerRoom(workers, io, raised, calls);
            if (raised <= workers || !ThreadPool.SetMinThreads(raised, io)) { room.done = true; return room; }
            room.timer = new Timer(_ => room.Restore(), null, LongestMs, Timeout.Infinite);
            new Thread(room.Nudge) { IsBackground = true, Name = "MNO Loader worker room" }.Start();
            return room;
        }
        catch (Exception) { return null; }   // the pass itself never depends on this
    }

    private void Nudge()
    {
        for (int i = 0; i < Nudges; i++) {
            lock (gate) { if (done) return; }
            ThreadPool.QueueUserWorkItem(_ => { });
            Thread.Sleep(NudgeMs);
        }
    }

    internal void Answered()
    {
        lock (gate) { if (done || left <= 0 || --left > 0) return; }
        Restore();
    }

    internal void Restore()
    {
        lock (gate) {
            if (done) return;
            done = true;
            timer?.Dispose();
            try {
                // Only what this class set: another mod may have changed it since.
                ThreadPool.GetMinThreads(out int now, out _);
                if (now == raised) ThreadPool.SetMinThreads(before, io);
            }
            catch (Exception) { }
        }
    }
}
