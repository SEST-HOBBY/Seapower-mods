// src/Preparer/WorkerRoom.cs, through MNO.Preparer.dll as Keel calls it: while
// the game's load steps run a Parallel loop over all its files (the game's
// UnitMetadataProvider and IniPreloader do), a Prepare call handed over by
// Task.Run must come in at once, and everything must be as before afterwards.
//
//   mono WorkerRoomTests.exe <MNO build folder> <references folder> <scratch folder> plain|during|before|calm
//
// plain   the fault: the same loop without a pass; a new job waits for its end
// during  the loop starts while the pass is open (the start of 25 December 2026)
// before  the loop runs already when the pass begins
// calm    no loop: the pool's minimum, a second pass, a pass Keel gave up
// One process each, because the pool remembers how far a run made it grow.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

static class WorkerRoomTests
{
    const int LoopMs = 12000;
    static int checks, failures;
    static MethodInfo begin, prepare;
    static object preparer;
    static string managed, cache;

    static void Check(bool ok, string what)
    {
        checks++;
        if (!ok) { failures++; Console.WriteLine("FAIL " + what); }
    }

    static int Minimum() { ThreadPool.GetMinThreads(out int workers, out _); return workers; }
    static int Busy() { ThreadPool.GetAvailableThreads(out int free, out _); ThreadPool.GetMaxThreads(out int most, out _); return most - free; }

    static void Begin(int dlls) => begin.Invoke(preparer, new object[] { new Dictionary<string, object> {
        ["GameManagedPath"] = managed, ["CacheRoot"] = cache, ["ContractVersion"] = 1, ["Dlls"] = new object[dlls] } });
    static object Ask() => prepare.Invoke(preparer, new object[] { new Dictionary<string, object> { ["OriginalPath"] = Path.Combine(managed, "mscorlib.dll") } });

    // The game's own form: Task.Run(() => Parallel.For(...)), a little reading and a lot of work for each file.
    static Task Loop()
    {
        var clock = Stopwatch.StartNew();
        var loop = Task.Run(() => Parallel.For(0, 1000000, (i, state) => {
            if (clock.ElapsedMilliseconds > LoopMs) { state.Stop(); return; }
            if (i % 8 == 0) Thread.Sleep(1);
            Thread.SpinWait(20000);
        }));
        Thread.Sleep(3000);   // it has every place it can get
        return loop;
    }

    static int Main(string[] args)
    {
        string build = Path.GetFullPath(args[0]), mode = args[3];
        managed = Path.Combine(Path.GetFullPath(args[1]), "managed");
        cache = Path.Combine(Path.GetFullPath(args[2]), mode);
        var type = Assembly.LoadFrom(Path.Combine(build, "MNO.Preparer.dll")).GetType("MNO.Loader.Preparer", true);
        preparer = Activator.CreateInstance(type);
        begin = type.GetMethod("BeginPass"); prepare = type.GetMethod("Prepare");
        int before = Minimum();
        const int calls = 60;
        string report = "";
        if (mode == "plain") {
            var loop = Loop();
            var clock = Stopwatch.StartNew();
            Task.Run(() => 1).Wait();
            long waited = clock.ElapsedMilliseconds;
            Check(waited > 5000, "without a pass a new job waits for the game's loop");
            report = "a new job waited " + waited + " ms, " + Busy() + " threads busy";
            loop.Wait();
        }
        else if (mode == "calm") {
            Begin(3);
            Check(Minimum() > before && Minimum() <= Math.Max(before, Busy()) + 4, "a pass raises the pool's minimum by its places (" + before + " -> " + Minimum() + ")");
            Ask(); Ask();
            Check(Minimum() != before, "the minimum stays raised until the last DLL");
            Ask();
            Check(Minimum() == before, "and is put back after it (" + Minimum() + ")");
            Begin(5); Begin(1); Ask();
            Check(Minimum() == before, "a second pass puts back the first value, not its own (" + Minimum() + ")");
            Thread.Sleep(300);
            Check(Busy() <= 1, "and no place is held any more (" + Busy() + " busy)");
            var one = File.ReadAllLines(Path.Combine(cache, "mno-timing.txt"));
            Check(one.Length == 4 && one[3].Split('\t').Length == 6, "the timing file says when each call came in");
        }
        else {
            Task loop = null;
            var entry = Stopwatch.StartNew();
            if (mode == "before") loop = Loop();
            entry.Restart();
            Begin(calls + 1);
            long begun = entry.ElapsedMilliseconds;
            Task.Run((Func<object>)Ask).Wait();   // compiled and warm
            if (mode == "during") loop = Loop();
            var waits = new List<long>();
            int beside = 0;
            for (int i = 0; i < calls; i++) {
                var clock = Stopwatch.StartNew();
                long inside = 0;
                var call = Task.Run(() => { long came = clock.ElapsedMilliseconds; Ask(); inside = came; });
                if (!call.Wait(30000)) { Check(false, "call " + i + " answered within Keel's 30 s"); break; }
                waits.Add(inside);
                if (!loop.IsCompleted) beside++;
                Thread.Sleep(i % 10 == 0 ? 300 : 15);   // frames, some of them long
            }
            Check(waits.Count == calls && waits.Max() < 2000, "every call comes in at once (longest wait " + waits.Max() + " ms)");
            if (mode == "during") Check(beside >= 5, "while the loop runs (" + beside + " of " + calls + ")");
            else Check(begun > 1000 && begun < 45000, "BeginPass waits for its places while the pool is full (" + begun + " ms)");
            loop.Wait();
            Check(Minimum() == before, "the minimum is put back (" + Minimum() + ")");
            report = "BeginPass " + begun + " ms; " + beside + " of " + calls + " calls beside the loop, longest wait for a place " + waits.Max() + " ms";
        }
        Console.WriteLine(mode + ": " + report + (report == "" ? "" : "; ") + "worker room checks: " + (checks - failures) + "/" + checks + (failures == 0 ? " checks passed" : ""));
        return failures == 0 ? 0 : 1;
    }
}
