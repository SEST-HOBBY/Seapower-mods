"""Exercise beta diagnostics without Unity or game binaries.

The stable 0.8.7 source and DLL retain their recorded historical provenance;
these candidate-only diagnostics and fixtures belong to the beta lane.
"""
from pathlib import Path
import re
import subprocess
import tempfile
import unittest

from tools.tests.test_contacts_fix import mono_toolchain

ROOT = Path(__file__).resolve().parents[2]
BETA = ROOT / "integration/beta-feature-parity/ui"
TESTS = ROOT / "integration/beta-feature-parity/tests"


class RiggingObservations(unittest.TestCase):
    def test_frame_report_boundaries_retain_sample_precision_and_clock_scope(self):
        toolchain = mono_toolchain()
        if toolchain is None:
            self.skipTest("no Mono: install mono-mcs or set SEST_MONO_PREFIX")
        compiler, runtime, env = toolchain
        # Run the actual FramePacing/FrameWindow code. Minimal API substitutes
        # keep this report/format/reset check independent of a Unity player.
        fixture = r'''
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
namespace UnityEngine {
    static class Time { public static int frameCount; public static float unscaledDeltaTime; }
    static class QualitySettings { public static int vSyncCount = 2; }
    static class Application { public static int targetFrameRate = 120; public static bool isFocused = true; }
    static class Screen { public static int width = 2560, height = 1440; }
}
namespace Sest.UiFixes {
    static class PerformanceReview { internal static bool Live = true; }
    static class StutterDiagnostics {
        internal static int Reports;
        internal static void Reset() { }
        internal static void Tick(float seconds) { }
        internal static void Report() { Reports++; }
    }
    static class CostCatalogueCache { internal static void Report() { } }
    static class BattleProfile { internal static void Tick() { } internal static void Report() { } }
    static class ContactsFix {
        internal static List<string> Lines = new List<string>();
        internal static void Log(string line) { Lines.Add(line); }
    }
    static class FrameReportTests {
        static int checks;
        static void Check(bool value, string reason) { checks++; if (!value) throw new Exception(reason); }
        static Dictionary<string,string> Fields(int index) {
            var fields = new Dictionary<string,string>();
            foreach (string part in ContactsFix.Lines[index].Split(';')) {
                int split = part.IndexOf('=');
                if (split >= 0) fields[part.Substring(0, split).Trim()] = part.Substring(split + 1).Trim().TrimEnd('.');
            }
            return fields;
        }
        static long Integer(Dictionary<string,string> fields, string name) {
            return long.Parse(fields[name], CultureInfo.InvariantCulture);
        }
        static double Number(Dictionary<string,string> fields, string name) {
            return double.Parse(fields[name], CultureInfo.InvariantCulture);
        }
        static void Main() {
            Thread.CurrentThread.CurrentCulture = new CultureInfo("fr-FR");
            FramePacing.Clear(); FramePacing.Report();
            Check(ContactsFix.Lines.Count == 0, "Empty windows do not create report IDs or log lines");
            UnityEngine.Time.frameCount = 10; UnityEngine.Time.unscaledDeltaTime = 0.01f;
            FramePacing.Tick(); FramePacing.Tick();
            UnityEngine.Time.frameCount = 11; UnityEngine.Time.unscaledDeltaTime = 0.02f;
            FramePacing.Tick(); FramePacing.Report();
            var first = Fields(0);
            Check(first["report_schema"] == "1", "Versioned metadata is on the existing summary");
            Check(first["window_frames"] == "2", "Duplicate callbacks do not add frame samples");
            Check(Number(first, "window_seconds") == (double)0.01f + (double)0.02f,
                "Round-trip sample denominator is not rounded to the displayed FPS precision");
            Check(first["report_gap_seconds"] == "unavailable", "First report does not fabricate an earlier clock boundary");
            Check(Integer(first, "stopwatch_frequency") > 0, "Stopwatch units are explicit");
            Check(DateTime.ParseExact(first["report_utc"], "O", CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind).Kind == DateTimeKind.Utc, "Boundary uses parseable invariant UTC");
            Check(ContactsFix.Lines[0].Contains("66.7 fps avg") && ContactsFix.Lines[0].Contains("max 20.0 ms"),
                "Displayed frame decimals remain invariant under a comma-decimal locale");
            Check(first["ids_saturated"] == "False", "ID exhaustion is explicit");
            UnityEngine.Time.frameCount = 12; UnityEngine.Time.unscaledDeltaTime = 0.03f;
            FramePacing.Tick(); FramePacing.Report();
            var second = Fields(1);
            Check(Integer(second, "report_id") == Integer(first, "report_id") + 1 &&
                Integer(second, "window_id") == Integer(first, "window_id") + 1 &&
                second["pacing_epoch"] == first["pacing_epoch"], "Consecutive reports identify adjacent windows");
            Check(second["window_frames"] == "1" && Number(second, "window_seconds") == (double)0.03f,
                "The new window does not reuse prior samples");
            long delta = Integer(second, "report_monotonic_ticks") - Integer(first, "report_monotonic_ticks");
            Check(delta >= 0 && Number(second, "report_gap_seconds") == delta / (double)Integer(second, "stopwatch_frequency"),
                "Report spacing is the recorded monotonic difference, independent of synthetic Unity deltas");
            FramePacing.Clear();
            UnityEngine.Time.frameCount = 20; UnityEngine.Time.unscaledDeltaTime = 0.01f;
            FramePacing.Tick(); FramePacing.Report();
            var reset = Fields(2);
            Check(Integer(reset, "report_id") == Integer(second, "report_id") + 1 && reset["window_id"] == "1" &&
                Integer(reset, "pacing_epoch") > Integer(second, "pacing_epoch"), "Reset starts a new window generation, retaining process report IDs");
            Check(reset["report_gap_seconds"] == "unavailable", "Reset does not join clocks across a mission boundary");
            Check(StutterDiagnostics.Reports == 3 && ContactsFix.Lines.Count == 3,
                "Metadata adds no extra report log lines and retains existing diagnostic calls");
            Console.WriteLine("Frame report checks passed: " + checks);
        }
    }
}
'''
        with tempfile.TemporaryDirectory(prefix="mno-frame-reports-") as directory:
            source = Path(directory) / "FrameReportTests.cs"
            source.write_text(fixture, encoding="utf-8")
            target = Path(directory) / "FrameReportTests.exe"
            build = subprocess.run(compiler + ["-nologo", "-optimize+", "-target:exe", f"-out:{target}",
                                   str(BETA / "FramePacing.cs"), str(BETA / "FrameWindow.cs"), str(source)],
                                   env=env, capture_output=True, text=True, timeout=120)
            self.assertEqual(build.returncode, 0, build.stdout + build.stderr)
            run = subprocess.run([runtime, str(target)], env=env, capture_output=True, text=True, timeout=60)
            self.assertEqual(run.returncode, 0, run.stdout + run.stderr)
            self.assertRegex(run.stdout, r"Frame report checks passed: \d+")

    def test_bounded_observation_fixtures(self):
        toolchain = mono_toolchain()
        if toolchain is None:
            self.skipTest("no Mono: install mono-mcs or set SEST_MONO_PREFIX")
        compiler, runtime, env = toolchain
        with tempfile.TemporaryDirectory(prefix="mno-rigging-observations-") as directory:
            target = Path(directory) / "RiggingObservationTests.exe"
            build = subprocess.run(compiler + ["-nologo", "-optimize+", "-target:exe", f"-out:{target}"] +
                                   [str(BETA / "RiggingObservationWindow.cs"), str(TESTS / "RiggingObservationTests.cs")],
                                   env=env, capture_output=True, text=True, timeout=120)
            self.assertEqual(build.returncode, 0, build.stdout + build.stderr)
            run = subprocess.run([runtime, str(target)], env=env, capture_output=True, text=True, timeout=60)
            self.assertEqual(run.returncode, 0, run.stdout + run.stderr)
            receipt = re.search(r"^Rigging observation checks passed: (\d+)$", run.stdout, re.M)
            self.assertIsNotNone(receipt, run.stdout + run.stderr)
            self.assertGreater(int(receipt[1]), 0)


if __name__ == "__main__":
    unittest.main()
