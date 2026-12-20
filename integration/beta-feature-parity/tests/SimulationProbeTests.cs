// Compile alone with ui/SimulationProbe.cs and Harmony, without Unity or the game.
// Use a disposable HOME and put 1 in AppData/LocalLow/Triassic Games/Sea Power/SEST/step-probe-v1.txt there.
using System;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using Sest.UiFixes;
namespace UnityEngine
{
    static class Time { public static int frameCount = 27; public static float fixedDeltaTime = .02f, maximumDeltaTime = .3f, timeScale = 1; }
    static class Application { public static bool isFocused = true; }
}
namespace SeaPower
{
    static class GameTime { public static double missionElapsedTime, TimeCompression = 5; public static bool IsPaused() => false; }
    static class JobPerformer
    {
        [MethodImpl(MethodImplOptions.NoInlining)] public static void CompleteFixedUpdateJobs() { Thread.Sleep(300); }
        [MethodImpl(MethodImplOptions.NoInlining)] public static void StartFixedUpdateJobs() { throw new ApplicationException("preserve"); }
    }
    static class GameFixedUpdater { [MethodImpl(MethodImplOptions.NoInlining)] public static void fixedUpdate() { Thread.Sleep(5); } }
    namespace RollingReplay { static class RollingReplayManager { [MethodImpl(MethodImplOptions.NoInlining)] public static void OnFixedStep() { GameTime.missionElapsedTime += .02; } } }
}
namespace Sest.UiFixes
{
    static class TerrainCleanup { public static bool SweepPending => false; }
    static class RiggingObservationWindow { public static bool IsOptIn(string text) => text.Trim() == "1"; }
    static class ContactsFix
    {
        internal const BindingFlags All = BindingFlags.Public | BindingFlags.Static;
        internal static string output = "";
        internal static void Log(string s) { output += s + "\n"; }
    }
}
static class SimulationProbeTests
{
    static void Check(bool ok) { if (!ok) throw new Exception(ContactsFix.output); }
    static void Main()
    {
        SimulationProbe.Install(typeof(SimulationProbeTests).GetMethod("Main", BindingFlags.NonPublic | BindingFlags.Static));
        SimulationProbe.Reset();
        SimulationProbe.Frame();
        SimulationProbe.Begin();
        SeaPower.GameFixedUpdater.fixedUpdate();
        SimulationProbe.End(Stopwatch.Frequency / 200, false);
        SimulationProbe.Begin();
        long start = Stopwatch.GetTimestamp();
        SeaPower.JobPerformer.CompleteFixedUpdateJobs();
        SeaPower.RollingReplay.RollingReplayManager.OnFixedStep();
        SimulationProbe.End(Stopwatch.GetTimestamp() - start, false);
        Check(ContactsFix.output == "");
        SimulationProbe.Report(2);
        string s = ContactsFix.output;
        Check(s.Contains("seen=1; stored=1") && s.Contains("ordinal=2") && s.Contains("mission_delta_s=0.02"));
        Check(double.Parse(s.Split(new[]{"complete_jobs_ms="}, StringSplitOptions.None)[1].Split(';')[0], System.Globalization.CultureInfo.InvariantCulture) >= 275);
        ContactsFix.output = "";
        for (int i = 0; i < 15; i++)
        {
            SimulationProbe.Begin();
            if (i == 0)
            {
                GC.Collect();
                try { SeaPower.JobPerformer.StartFixedUpdateJobs(); Check(false); }
                catch (ApplicationException e) { Check(e.Message == "preserve"); }
            }
            SimulationProbe.End(i == 14 ? Stopwatch.Frequency * 3 : Stopwatch.Frequency / 2, i == 0);
        }
        SimulationProbe.Report(15);
        s = ContactsFix.output;
        Check(s.Contains("seen=15; stored=12") && s.Contains("fault=True") && s.Contains("ms=3000;"));
        Check(!s.Split(new[]{"Long step:"},StringSplitOptions.None)[1].Contains("gc_max_gen=0;"));
        ContactsFix.output = "";
        SimulationProbe.Report(0);
        Check(ContactsFix.output.Contains("seen=0; stored=0"));
        Console.WriteLine("PASS phase timing, 5ms exclusion, 300ms delay, clock, GC, exception, overflow and reset");
    }
}
