using System;
using System.IO;
using System.Reflection;
using HarmonyLib;
using SeaPower;

namespace Sest.RuntimeFixes;

// Test builds only, independently opt in before launch. Never replace the
// exception or write the curve. Capture identity only when the command fails.
internal static class AircraftFaultProbe
{
    private static int reports;
    internal static void Install()
    {
        try
        {
            string path = Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile),
                "AppData", "LocalLow", "Triassic Games", "Sea Power", "SEST", "aircraft-fault-v1.txt");
            if (!File.Exists(path) || new FileInfo(path).Length > 64 || File.ReadAllText(path).Trim() != "1") return;
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            var method = typeof(Aircraft).GetMethod("setTelegraph", flags | BindingFlags.DeclaredOnly, null, new[] { typeof(int) }, null);
            if (method == null || method.ReturnType != typeof(void) ||
                typeof(AircraftParameters).GetField("_machLimitCurve", flags)?.FieldType != typeof(UnityEngine.AnimationCurve))
                throw new MissingMemberException("Aircraft telegraph or Mach limit field");
            new Harmony("io.github.sest-hobby.aircraft-fault-probe").Patch(method,
                finalizer: new HarmonyMethod(typeof(AircraftFaultProbe), nameof(Observe)));
            Api.Log("Aircraft fault probe enabled for setTelegraph (first 8 failures).");
        }
        catch (Exception e) { Api.LogFailure("Aircraft fault probe unavailable", e); }
    }

    public static void Observe(Aircraft __instance, int __0, Exception __exception)
    {
        if (__exception == null || reports >= 8) return;
        try
        {
            reports++;
            var data = __instance?._obp;
            var aircraft = data as AircraftParameters;
            string curve = aircraft == null ? "unknown" : ReferenceEquals(aircraft._machLimitCurve, null) ? "missing" : "present";
            Api.Log("Aircraft telegraph fault: ini=" + (data?._objectIniName ?? "unknown") +
                "; parameters=" + (data?.GetType().Name ?? "missing") + "; mach_curve=" + curve +
                "; telegraph=" + __0 + "; error=" + __exception.GetType().Name);
        }
        catch (Exception) { /* Logging must not mask the original fault. */ }
    }
}
