using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Threading;
using HarmonyLib;
using SeaPower;
using UnityEngine;
using Environment = SeaPower.Environment;

namespace Sest.RuntimeFixes;

// Zoned weather for the game's sensors (owner, 19 Dec 2026: "different
// weather on different portions of the map ... you could be hiding behind a
// storm or flying through thicker cloud / rain"). The game holds one weather
// for the whole map and its sensors read it; while a zoned weather is running
// (MissionWeather.cs sets Provider), these hooks give each check the weather
// where it happens instead. The numbers and the reasons are in
// ZoneSensorRules.cs; the weather along a line in MissionWeatherField.
//
// Sea Power 0.9.3-261216 (Seapower-Scripts adc9a567):
// - SensorUtils.ModifyVisualIdentificationRangeByEnvironmentalConditions
//   (every visual and IR range: SensorSystemVisual, TV seekers, bombs, the
//   UI's estimates): a prefix samples the line from ownPosition to
//   targetPosition; its Environment.IsRaining, IsSnowing and IsFog reads
//   (a transpiler swaps the three getters, found by what they are) answer
//   for that line, so the game's own factors apply where the weather is; a
//   postfix multiplies a shower's or thunderstorm's cloud along the line and
//   a thunderstorm core's heavy rain. The cloud cover and the sea state stay
//   the game's.
// - SensorUtils.IsBlindingConditions (fog or snow blinds crews and day-only
//   seekers): its IsFog and IsSnowing reads answer for the unit asked about
//   (a prefix on SensorUtils.CrewCanSeeTargets(unit) and on
//   ObjectBase.CrewVisionBlocksAmmo sets it); asked with no unit
//   (LowLevelFlight.IsNight), for the mission's whole-map weather, never the
//   weather where the camera happens to be.
// - RadarCalculator.createRadarEcho (search radars, AI radar checks, active
//   radar seekers): a prefix multiplies its lowAltitudeRangeFactor argument,
//   which the game applies to the detection range just before jamming, by
//   the rain fade along the line and the rain clutter at the target for the
//   radar's wavelength, and, for a surface contact, by the sea clutter at the
//   target's sea state in place of the map's.
// - RadarCalculator.GetFCRDetectionRange(Vector3, float, SensorSystemRadar,
//   ObjectBase, options) (fire control radars): a postfix multiplies the
//   range by the rain fade and clutter.
// Infrared missile seekers and sonars read the same provider through
// SensorWeather.cs. Ship motion, flight decks and guns still read the one
// weather.
// Every hook is a no-op while Provider is null (Dynamic Campaign Mod battles
// keep their own view weather, LocalWeatherView.cs). Any failure in a hook
// stops the zoned sensors for the session with one log line; the game's own
// checks then run as they were. The weather reads are snapshots, so a check
// on another thread is safe; the line context is per thread.
internal interface IZoneWeather
{
    // The weather along a line of sight between two Unity world positions.
    bool Line(Vector3 a, Vector3 b, out OpticalPath path);
    // The weather at a Unity world position.
    bool Point(Vector3 a, out ZonePoint point);
    // Two-way rain loss for a radar at freqGHz from a to b, the rain rate and sea state at b.
    bool Radar(Vector3 a, Vector3 b, double freqGHz, out double lossDb, out double targetRainMmH, out int targetSeaState);
    // One-way loss for an infrared seeker at `micron` from a to b, and the storm cloud on the line.
    bool Infrared(Vector3 a, Vector3 b, double micron, out double lossDb, out double cloudFactor);
    // The mission's whole-map weather (as the game would hold it without zones).
    bool Map(out ViewWeather weather);
}

internal static class ZoneSensors
{
    private const string HarmonyId = "io.github.sest-hobby.zone-sensors";
    internal static volatile IZoneWeather Provider;
    private static bool installed, stopped;
    internal static bool Live => installed && !stopped;

    // Per thread: the line or point the current check is about.
    [ThreadStatic] private static int mode;            // 0 none, 1 line, 2 point
    [ThreadStatic] private static OpticalPath line;
    [ThreadStatic] private static ZonePoint point;

    // Counters for the log (Interlocked: checks may run off the main thread).
    private static long lines, rainLines, fogLines, cloudLines, heavyLines, echoes, fadedEchoes, cluttered, seaCorrected, fcr, blindAsks;
    private static double fadeSum;

    private static readonly MethodInfo getRaining = AccessTools.PropertyGetter(typeof(Environment), nameof(Environment.IsRaining));
    private static readonly MethodInfo getSnowing = AccessTools.PropertyGetter(typeof(Environment), nameof(Environment.IsSnowing));
    private static readonly MethodInfo getFog = AccessTools.PropertyGetter(typeof(Environment), nameof(Environment.IsFog));

    internal static void Install()
    {
        if (installed || stopped) return;
        try
        {
            foreach (var h in Plan()) h.Apply(HarmonyId);
            installed = true;
            Api.Log("zoned weather sensors installed: visual and IR ranges, crew blinding, radar echoes and fire control ranges follow the weather where each check happens while a mission's zoned weather runs");
        }
        catch (Exception ex)
        {
            // All or nothing: a half-patched game reads the one weather everywhere.
            try { new Harmony(HarmonyId).UnpatchSelf(); } catch { }
            Stop("zoned weather sensors not installed; every sensor reads the game's one weather", ex);
        }
    }

    // Every game method this feature hooks, with ZoneSensors' callbacks.
    // Every target is resolved and checked before anything is patched; the
    // review test reads the same plan.
    internal static HookPlan[] Plan()
    {
        var utils = typeof(SensorUtils);
        var visual = Api.Method(utils, "ModifyVisualIdentificationRangeByEnvironmentalConditions", typeof(float),
            typeof(ObjectBase), typeof(float), typeof(Vector3), typeof(Vector3), typeof(float), typeof(bool), typeof(bool), typeof(bool));
        var blinding = Api.Method(utils, "IsBlindingConditions", typeof(bool));
        var crew = Api.Method(utils, "CrewCanSeeTargets", typeof(bool), typeof(ObjectBase));
        var ammo = Api.Method(typeof(ObjectBase), "CrewVisionBlocksAmmo", typeof(bool), typeof(AmmunitionParameters), typeof(ObjectBase));
        var echo = Api.Method(typeof(RadarCalculator), "createRadarEcho", typeof(bool), typeof(Vector3), typeof(ObjectBase), typeof(float), typeof(float), typeof(float),
            typeof(List<SensorSystemECM>), typeof(Globals.Frequency), typeof(Crew), typeof(SensorEcho).MakeByRefType(), typeof(bool), typeof(float), typeof(bool), typeof(ObjectBase),
            typeof(bool), typeof(SensorEcho), typeof(RadarParameters), typeof(float));
        var fcrRange = Api.Method(typeof(RadarCalculator), "GetFCRDetectionRange", typeof(float), typeof(Vector3), typeof(float), typeof(SensorSystemRadar), typeof(ObjectBase), typeof(ObjectBase.SensorRangeOptions));
        if (getRaining == null || getSnowing == null || getFog == null) throw new MissingMemberException("Environment.IsRaining/IsSnowing/IsFog");
        Count(visual, getRaining, getSnowing, getFog);
        Count(blinding, getSnowing, getFog);
        var z = typeof(ZoneSensors);
        return new[]
        {
            new HookPlan(visual, z, nameof(BeforeVisual), nameof(AfterVisual), nameof(EndCheck), nameof(SwapLine)),
            new HookPlan(blinding, z, null, null, null, nameof(SwapPoint)),
            new HookPlan(crew, z, nameof(BeforeCrew), null, nameof(EndCheck), null),
            new HookPlan(ammo, z, nameof(BeforeAmmo), null, nameof(EndCheck), null),
            new HookPlan(echo, z, nameof(BeforeEcho), null, null, null),
            new HookPlan(fcrRange, z, null, nameof(AfterFcr), null, null),
        };
    }

    private static void Stop(string label, Exception ex)
    {
        bool first = !stopped;
        stopped = true;
        Provider = null;
        if (first) Api.LogFailure(label, ex);
    }

    // How many calls of each getter a method has; throws when one is missing.
    private static void Count(MethodBase target, params MethodInfo[] getters)
    {
        var body = PatchProcessor.GetOriginalInstructions(target);
        foreach (var g in getters)
            if (!body.Any(i => (i.opcode == OpCodes.Callvirt || i.opcode == OpCodes.Call) && Equals(i.operand, g)))
                throw new MissingMemberException(target.Name + " no longer reads Environment." + g.Name.Substring(4));
    }

    private static IEnumerable<CodeInstruction> Swap(IEnumerable<CodeInstruction> input, params (MethodInfo getter, string with)[] swaps)
    {
        foreach (var i in input)
        {
            if (i.opcode == OpCodes.Callvirt || i.opcode == OpCodes.Call)
                foreach (var (getter, with) in swaps)
                    if (Equals(i.operand, getter))
                    {
                        // Environment.get_X() on the instance becomes ZoneSensors.X(Environment):
                        // the same value on the stack in, a bool out.
                        var r = new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(ZoneSensors), with));
                        r.labels.AddRange(i.labels);
                        r.blocks.AddRange(i.blocks);
                        yield return r;
                        goto next;
                    }
            yield return i;
        next:;
        }
    }

    internal static IEnumerable<CodeInstruction> SwapLine(IEnumerable<CodeInstruction> input) =>
        Swap(input, (getRaining, nameof(Raining)), (getSnowing, nameof(Snowing)), (getFog, nameof(Foggy)));

    internal static IEnumerable<CodeInstruction> SwapPoint(IEnumerable<CodeInstruction> input) =>
        Swap(input, (getSnowing, nameof(Snowing)), (getFog, nameof(Foggy)));

    // The swapped getters. No context: the mission's whole-map weather while
    // zones run, else the game's own value.
    internal static bool Raining(Environment env) => mode == 1 ? line.Rain : mode == 2 ? point.Weather.Rain : Map(env, out var w) ? w.Rain : env.IsRaining;
    internal static bool Snowing(Environment env) => mode == 1 ? line.Snow : mode == 2 ? point.Weather.Snow : Map(env, out var w) ? w.Snow : env.IsSnowing;
    internal static bool Foggy(Environment env) => mode == 1 ? line.Fog : mode == 2 ? point.Weather.Fog : Map(env, out var w) ? w.Fog : env.IsFog;

    private static bool Map(Environment env, out ViewWeather w)
    {
        w = default;
        var p = Provider;
        if (p == null || stopped) return false;
        try { return p.Map(out w); }
        catch (Exception ex) { Stop("zoned weather sensors stopped; every sensor reads the game's one weather", ex); return false; }
    }

    internal static void BeforeVisual(Vector3 ownPosition, Vector3 targetPosition)
    {
        mode = 0;
        var p = Provider;
        if (p == null || stopped) return;
        try
        {
            if (!p.Line(ownPosition, targetPosition, out line)) return;
            mode = 1;
            Interlocked.Increment(ref lines);
            if (line.Rain || line.Snow) Interlocked.Increment(ref rainLines);
            if (line.Fog) Interlocked.Increment(ref fogLines);
            if (line.CloudFactor < 1) Interlocked.Increment(ref cloudLines);
            if (line.HeavyRain) Interlocked.Increment(ref heavyLines);
        }
        catch (Exception ex) { mode = 0; Stop("zoned weather sensors stopped; every sensor reads the game's one weather", ex); }
    }

    internal static void AfterVisual(ref float __result, bool ignoreClouds)
    {
        if (mode != 1) return;
        double f = 1;
        if (line.HeavyRain) f *= ZoneSensorRules.HeavyRainVisual;
        if (!ignoreClouds) f *= line.CloudFactor;
        if (f < 1) __result = (float)(__result * f);
    }

    internal static Exception EndCheck(Exception __exception)
    {
        mode = 0;
        return __exception;
    }

    private static void PointOf(Vector3 at)
    {
        mode = 0;
        var p = Provider;
        if (p == null || stopped) return;
        try
        {
            if (p.Point(at, out point)) { mode = 2; Interlocked.Increment(ref blindAsks); }
        }
        catch (Exception ex) { mode = 0; Stop("zoned weather sensors stopped; every sensor reads the game's one weather", ex); }
    }

    internal static void BeforeCrew(ObjectBase unit) { mode = 0; if (Provider == null || stopped || unit == null) return; PointOf(unit.transform.position); }

    internal static void BeforeAmmo(ObjectBase __instance) { mode = 0; if (Provider == null || stopped || __instance == null) return; PointOf(__instance.transform.position); }

    // lowAltitudeRangeFactor is applied to the range just before jamming.
    internal static void BeforeEcho(Vector3 sourcePosition, ObjectBase potentialContact, float waveLength, ref float lowAltitudeRangeFactor)
    {
        var p = Provider;
        if (p == null || stopped || potentialContact == null) return;
        try
        {
            double f = ZoneSensorRules.GHz(waveLength);
            if (!p.Radar(sourcePosition, potentialContact.transform.position, f, out double loss, out double rain, out int sea)) return;
            Interlocked.Increment(ref echoes);
            double factor = ZoneSensorRules.RadarFactor(f, loss, rain);
            if (loss > 0.5) Interlocked.Increment(ref fadedEchoes);
            if (rain > 0 && ZoneSensorRules.ClutterFactor(f, rain) < 0.99) Interlocked.Increment(ref cluttered);
            bool surface = potentialContact is Vessel || (potentialContact is Submarine && !potentialContact.isSubmerged());
            if (surface && Singleton<Environment>.InstanceExists())
            {
                double c = ZoneSensorRules.SeaClutterCorrection(Singleton<Environment>.Instance.SeaState, sea);
                if (Math.Abs(c - 1) > 1e-6) { factor *= c; Interlocked.Increment(ref seaCorrected); }
            }
            lock (counterGate) fadeSum += factor;
            if (Math.Abs(factor - 1) > 1e-6) lowAltitudeRangeFactor = (float)(lowAltitudeRangeFactor * factor);
        }
        catch (Exception ex) { Stop("zoned weather sensors stopped; every sensor reads the game's one weather", ex); }
    }

    private static readonly object counterGate = new object();

    internal static void AfterFcr(Vector3 sourcePosition, SensorSystemRadar radarSystem, ObjectBase targetObject, ref float __result)
    {
        var p = Provider;
        if (p == null || stopped || targetObject == null || radarSystem?._radar?._rp == null) return;
        try
        {
            double f = ZoneSensorRules.GHz(radarSystem._radar._rp._waveLength);
            if (!p.Radar(sourcePosition, targetObject.transform.position, f, out double loss, out double rain, out _)) return;
            Interlocked.Increment(ref fcr);
            double factor = ZoneSensorRules.RadarFactor(f, loss, rain);
            if (factor < 1) __result = (float)(__result * factor);
        }
        catch (Exception ex) { Stop("zoned weather sensors stopped; every sensor reads the game's one weather", ex); }
    }

    // One line for the log, and the counters back to zero.
    internal static string Report()
    {
        long l = Interlocked.Exchange(ref lines, 0), r = Interlocked.Exchange(ref rainLines, 0), fo = Interlocked.Exchange(ref fogLines, 0),
             c = Interlocked.Exchange(ref cloudLines, 0), h = Interlocked.Exchange(ref heavyLines, 0), e = Interlocked.Exchange(ref echoes, 0),
             fe = Interlocked.Exchange(ref fadedEchoes, 0), cl = Interlocked.Exchange(ref cluttered, 0), sc = Interlocked.Exchange(ref seaCorrected, 0),
             fc = Interlocked.Exchange(ref fcr, 0), b = Interlocked.Exchange(ref blindAsks, 0);
        double sum;
        lock (counterGate) { sum = fadeSum; fadeSum = 0; }
        string N(long v) => v.ToString("N0", CultureInfo.InvariantCulture);
        return N(l) + " lines of sight (" + N(r) + " through rain or snow, " + N(h) + " through a thunderstorm core, " + N(fo) + " through fog, " + N(c) + " through storm cloud); " +
               N(e) + " radar echoes (" + N(fe) + " faded by rain, " + N(cl) + " in rain clutter, " + N(sc) + " with the target's own sea clutter, mean range x" +
               (e > 0 ? (sum / e).ToString("0.00", CultureInfo.InvariantCulture) : "1.00") + "); " + N(fc) + " fire control ranges; " + N(b) + " crew vision checks";
    }
}

// One Harmony hook: a game method and the callbacks (method names on Owner,
// null for none). MissionWeather and ZoneSensors install from these; the
// review test checks every callback's parameters against its target.
internal sealed class HookPlan
{
    internal readonly MethodBase Target;
    internal readonly Type Owner;
    internal readonly string Before, After, Finalizer, Transpiler;

    internal HookPlan(MethodBase target, Type owner, string before, string after, string finalizer, string transpiler)
    {
        Target = target; Owner = owner; Before = before; After = after; Finalizer = finalizer; Transpiler = transpiler;
    }

    internal void Apply(string harmonyId) => Api.Hooks(Target, Owner, Before, After, harmonyId, Finalizer, Transpiler);
}
