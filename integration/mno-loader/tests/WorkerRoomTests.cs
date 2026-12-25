// src/Preparer/WorkerRoom.cs, through MNO.Preparer.dll as Keel calls it: with
// the shared thread pool full of waiting work, a Prepare call handed over by
// Task.Run must run far sooner during a pass than without one, and the pool's minimum must
// be back to what it was afterwards.
//
//   mono WorkerRoomTests.exe <MNO build folder> <references folder> <scratch folder> plain|pass
//
// plain is the fault: the same queue without a pass. Two runs, because the
// pool remembers how far one run made it grow.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

static class WorkerRoomTests
{
    static int checks, failures;

    static void Check(bool ok, string what)
    {
        checks++;
        if (!ok) { failures++; Console.WriteLine("FAIL " + what); }
    }

    static int Minimum() { ThreadPool.GetMinThreads(out int workers, out _); return workers; }

    // How long a new job waits behind this many that do not finish.
    static long Wait(int blocked, Func<object> job)
    {
        using var release = new ManualResetEvent(false);
        using var ended = new CountdownEvent(blocked);
        for (int i = 0; i < blocked; i++) ThreadPool.QueueUserWorkItem(_ => { release.WaitOne(); ended.Signal(); });
        var clock = Stopwatch.StartNew();
        Check(Task.Run(job).Wait(25000), "the job ran within 25 s");
        long took = clock.ElapsedMilliseconds;
        release.Set();
        ended.Wait();
        return took;
    }

    static int Main(string[] args)
    {
        string build = Path.GetFullPath(args[0]), managed = Path.Combine(Path.GetFullPath(args[1]), "managed"), cache = Path.GetFullPath(args[2]);
        var type = Assembly.LoadFrom(Path.Combine(build, "MNO.Preparer.dll")).GetType("MNO.Loader.Preparer", true);
        var preparer = Activator.CreateInstance(type);
        var begin = type.GetMethod("BeginPass"); var prepare = type.GetMethod("Prepare");
        void Begin(int dlls) => begin.Invoke(preparer, new object[] { new Dictionary<string, object> {
            ["GameManagedPath"] = managed, ["CacheRoot"] = cache, ["ContractVersion"] = 1, ["Dlls"] = new object[dlls] } });
        object Ask() => prepare.Invoke(preparer, new object[] { new Dictionary<string, object> { ["OriginalPath"] = Path.Combine(managed, "mscorlib.dll") } });
        if (args[3] == "pass") { Begin(1); Ask(); }   // compiled and warm

        int before = Minimum();
        if (args[3] == "plain") {
            long plain = Wait(before + 16, () => 1);
            Check(plain > 5000, "without a pass a new job waits long behind the game's queue");
            Console.WriteLine("behind " + (before + 16) + " waiting jobs without a pass: " + plain + " ms; worker room checks: " + (checks - failures) + "/" + checks);
            return failures == 0 ? 0 : 1;
        }
        Begin(3);
        Check(Minimum() == Math.Max(before, Environment.ProcessorCount + 32), "a pass raises the pool's minimum (" + before + " -> " + Minimum() + ")");
        Thread.Sleep(1500);   // the pool adjusts itself in the pass's first second
        long during = Wait(before + 16, Ask);
        Console.WriteLine("behind " + (before + 16) + " waiting jobs during a pass: " + during + " ms");
        Check(during < 3000, "a Prepare call behind the game's queue runs soon during a pass");
        Ask();
        Check(Minimum() != before, "the minimum stays raised until the last DLL");
        Ask();
        Check(Minimum() == before, "and is put back after it (" + Minimum() + ")");
        Begin(5); Begin(1);
        Check(Minimum() > before, "a second pass raises it again");
        Ask();
        Check(Minimum() == before, "and puts back the first value, not its own (" + Minimum() + ")");
        Console.WriteLine("worker room checks: " + (checks - failures) + "/" + checks + (failures == 0 ? " checks passed" : ""));
        return failures == 0 ? 0 : 1;
    }
}
