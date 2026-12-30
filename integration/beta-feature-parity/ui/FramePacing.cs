using System;
using System.Diagnostics;
using System.Globalization;
using UnityEngine;

namespace Sest.UiFixes
{
    internal static class FramePacing
    {
        static readonly FrameWindow window = new FrameWindow();
        static int lastFrame = -1;
        static long reportId, pacingEpoch, windowId, previousBoundary;
        static bool hasBoundary;
        internal static void Clear()
        {
            window.Clear(); lastFrame = -1;
            if (pacingEpoch != long.MaxValue) pacingEpoch++;
            windowId = 0; hasBoundary = false;
            StutterDiagnostics.Reset();
        }
        internal static void Tick()
        {
            if (!PerformanceReview.Live || lastFrame == Time.frameCount) return;
            lastFrame = Time.frameCount;
            window.Add(Time.unscaledDeltaTime);
            StutterDiagnostics.Tick(Time.unscaledDeltaTime);
            BattleProfile.Tick();
        }
        internal static void Report()
        {
            if (window.Count == 0) return;
            // Report-only clocks. Unity's sampled frame duration and monotonic
            // report spacing are separate measurements; neither is CPU time.
            long boundary = Stopwatch.GetTimestamp();
            string utc = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture);
            string gap = !hasBoundary || boundary < previousBoundary ? "unavailable" :
                ((boundary - previousBoundary) / (double)Stopwatch.Frequency).ToString("R", CultureInfo.InvariantCulture);
            if (reportId != long.MaxValue) reportId++;
            if (windowId != long.MaxValue) windowId++;
            ContactsFix.Log("Frame pacing (30 s; wall time, not a CPU/GPU attribution): " + window.Count + " frames, " +
                (window.Count / window.Seconds).ToString("F1", CultureInfo.InvariantCulture) + " fps avg, p95 " + (window.P95Ms == 1000 ? ">=1000" : "<=" + window.P95Ms) + " ms, max " +
                window.MaxMs.ToString("F1", CultureInfo.InvariantCulture) + " ms, >50ms " + window.Over50 +
                "; actual VSync=" + QualitySettings.vSyncCount + "; target=" + Application.targetFrameRate +
                "; focused=" + Application.isFocused + "; resolution=" + Screen.width + "x" + Screen.height +
                "; report_schema=1; report_id=" + reportId.ToString(CultureInfo.InvariantCulture) +
                "; pacing_epoch=" + pacingEpoch.ToString(CultureInfo.InvariantCulture) +
                "; window_id=" + windowId.ToString(CultureInfo.InvariantCulture) + "; report_utc=" + utc +
                "; report_monotonic_ticks=" + boundary.ToString(CultureInfo.InvariantCulture) +
                "; stopwatch_frequency=" + Stopwatch.Frequency.ToString(CultureInfo.InvariantCulture) +
                "; report_gap_seconds=" + gap +
                "; window_seconds=" + window.Seconds.ToString("R", CultureInfo.InvariantCulture) +
                "; window_frames=" + window.Count.ToString(CultureInfo.InvariantCulture) +
                "; ids_saturated=" + (reportId == long.MaxValue || pacingEpoch == long.MaxValue || windowId == long.MaxValue) + ".");
            previousBoundary = boundary; hasBoundary = true;
            StutterDiagnostics.Report();
            BattleProfile.Report();
            CostCatalogueCache.Report();
            window.Clear();
        }
    }
}
