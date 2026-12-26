// Room on the thread pool for Keel's calls.
//
// Keel 0.9.1 hands every Prepare call to the shared thread pool (Task.Run) and
// gives up on the whole pass when one has not answered after 30 seconds. On
// 25 December 2026 three starts ended that way. mno-timing.txt of the third
// names the cause: MNO's own work on the DLL was 0.7 s, but the call was let
// in about 39 s after the one before it, nine seconds after Keel had given up.
// The game was then in its load steps "Loading Unit Metadata" and "Caching
// Data Files": a Parallel loop over every unit and ini file. Such a loop takes
// every place the pool has, and every place added while it runs, and keeps
// them until all of it is done. Raising the pool's minimum alone (the first
// form of this class) only gave those loops more places.
//
// So a pass holds a few places of its own from beginning to end. A holder is a
// job that rests for a moment, puts itself back at the end of the pool's queue
// and ends. Its thread then takes the oldest job in that queue, and Parallel's
// extra work is not in it: a waiting Prepare call goes first, else the next
// holder. The game's loops never get these places and lose none they had.
//
// BeginPass has no time limit and runs on the main thread, so it waits there
// until the holders are in, should the pool be full already. The pool's
// minimum is raised by the number of holders for the pass and put back.
//
// A thread of its own notes once a second how full the pool is. When Keel's
// next call takes long to arrive, that goes to the game's log.
using System;
using System.Diagnostics;
using System.Text;
using System.Threading;

namespace MNO.Loader;

internal sealed class WorkerRoom
{
    internal const int Places = 4;
    internal const int RestMs = 20;
    internal const int EntryMs = 45000;     // the longest BeginPass waits for its places
    internal const int IdleMs = 60000;      // no call for so long: Keel has given up
    internal const int LateMs = 5000;       // a gap between two calls worth a line
    private const int SampleMs = 1000, MostNotes = 12;

    private readonly object gate = new();
    private readonly ManualResetEvent over = new(false);
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private readonly Action<string> say;
    private readonly int before, raised, io, most;
    private readonly StringBuilder notes = new();
    private int left, resting, noted, asked;
    private long last;                      // when the last call ended (or the pass began)
    private bool inCall, done, told;

    private WorkerRoom(int before, int io, int raised, int most, int calls, Action<string> say)
    {
        this.before = before; this.io = io; this.raised = raised; this.most = most; left = calls; this.say = say;
    }

    internal static WorkerRoom Make(int calls, Action<string> say)
    {
        try {
            ThreadPool.GetMinThreads(out int workers, out int io);
            ThreadPool.GetMaxThreads(out int most, out _);
            int raised = Math.Min(most, Math.Max(workers, Busy(most)) + Places);
            var room = new WorkerRoom(workers, io, raised, most, calls, say);
            if (raised > workers) ThreadPool.SetMinThreads(raised, io);
            for (int i = 0; i < Places; i++) ThreadPool.QueueUserWorkItem(room.Hold);
            // All of them within the first second, or any one after it.
            for (long now = 0; now < EntryMs; now = room.clock.ElapsedMilliseconds) {
                if (Volatile.Read(ref room.resting) >= (now < 1000 ? Places : 1)) break;
                Thread.Sleep(2);
            }
            room.last = room.clock.ElapsedMilliseconds;
            if (room.last >= LateMs) say?.Invoke("the thread pool was full when the pass began; its places came after " + room.last + " ms (" + room.State() + ")");
            new Thread(room.Watch) { IsBackground = true, Name = "MNO Loader worker room" }.Start();
            return room;
        }
        catch (Exception) { return null; }   // the pass itself never depends on this
    }

    private static int Busy(int most) { ThreadPool.GetAvailableThreads(out int free, out _); return most - free; }

    private string State()
    {
        ThreadPool.GetMinThreads(out int min, out _);
        return Busy(most) + " pool threads busy, " + Volatile.Read(ref resting) + " of them held for this pass, minimum " + min;
    }

    private void Hold(object _)
    {
        Interlocked.Increment(ref resting);
        bool ended = over.WaitOne(RestMs);
        if (!ended) ThreadPool.QueueUserWorkItem(Hold);   // before this thread is free: the queue is never without one
        Interlocked.Decrement(ref resting);
    }

    private void Watch()
    {
        try {
            while (!over.WaitOne(SampleMs)) {
                long now = clock.ElapsedMilliseconds;
                bool idle;
                string line = null;
                lock (gate) {
                    long gap = now - last;
                    idle = !inCall && gap >= IdleMs;
                    if (gap >= LateMs && noted < MostNotes) { noted++; notes.Append("; at ").Append(now).Append(" ms ").Append(State()); }
                    if (!told && gap >= 2 * LateMs) {
                        told = true;
                        line = (inCall ? "call " + asked + " is still being worked on after " : "no call from Keel for ") + gap + " ms; " + State();
                    }
                }
                if (line != null) say?.Invoke(line);
                if (idle) { Restore(); return; }
            }
        }
        catch (Exception) { }
    }

    // A call came in; the time since the last one ended, which is the main thread's frame and the wait for a place.
    internal long Entered()
    {
        string line = null;
        long gap;
        lock (gate) {
            long now = clock.ElapsedMilliseconds;
            gap = now - last;
            last = now; inCall = true; asked++; told = false;
            if (gap >= LateMs) line = "call " + asked + " came in " + gap + " ms after the one before it ended" + notes;
            notes.Clear(); noted = 0;
        }
        if (line != null) say?.Invoke(line);
        return gap;
    }

    internal long Now => clock.ElapsedMilliseconds;

    internal void Answered()
    {
        lock (gate) {
            last = clock.ElapsedMilliseconds; inCall = false; told = false;
            if (done || left <= 0 || --left > 0) return;
        }
        Restore();
    }

    internal void Restore()
    {
        lock (gate) {
            if (done) return;
            done = true;
            over.Set();
            try {
                // Only what this class set: another mod may have changed it since.
                ThreadPool.GetMinThreads(out int now, out _);
                if (now == raised) ThreadPool.SetMinThreads(before, io);
            }
            catch (Exception) { }
        }
    }
}
