using System;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Threading;
using HarmonyLib;
using SeaPower;
using UnityEngine;
using Environment = SeaPower.Environment;

namespace Sest.RuntimeFixes;

// Weather for infrared missile seekers and for sonars (owner, 24 Dec 2026).
// The numbers and their sources are in ZoneSensorRules.cs.
//
// Infrared seekers (Sea Power 0.9.3-261216, Seapower-Scripts adc9a567):
// IRSeeker.isInRange asks SensorUtils.IRSeekerLockRange for the distance the
// seeker locks at (SeekerPassiveRange times the target's heat) and the game
// applies no weather to it. A postfix multiplies that range by the air's
// transmission along the line from the seeker to the target: rain, snow and
// fog where the line runs through them, a shower's or thunderstorm's cloud,
// and the map's cloud deck by the game's own visual rule (the line crosses
// the layer, or one end is inside it). A prefix on IRSeeker.isInRange gives
// the postfix the missile's own position (the game passes the launch point);
// the other callers (the AI's launch ranges, the threat rings, flare timing)
// ask from the launcher, and get the weather over the first clear-air range
// toward the target. A target outside the clear-air range costs nothing: the
// weather is not read at all.
// The default public build 0.9.3-261116 has no IRSeekerLockRange: there the
// feature logs one line and stays out.
//
// Sonar: Environment.getOceanNoise(position) is the sea's noise every sonar
// and every homing torpedo starts from. A postfix adds, at that place, the
// sea state there in place of the map's (PerSeaStateNoise each) and the
// rain's noise at the listener's frequency, capped at the game's own
// RainNoise for its band. Prefixes on Sonar.SchedulePassiveBatch,
// Sonar.ScheduleActiveBatch and ActivePassiveSonarSeeker.searchForTarget
// say who listens (frequency, where the array is). Asked by anything else
// (the sensor display's ambient noise), a mid frequency listener at the
// place asked about.
//
// The weather is ZoneSensors.Provider's (a mission's zoned weather, DCM's
// own in a Dynamic Campaign Mod battle) and, while none runs, the game's one
// weather: rain MapRainMmH (MapThunderRainMmH with thunder), as the zoned
// field counts whole-map rain. Each of the two installs whole or not at
// all, on its own; a failure in a hook stops that one for the session with
// one log line. InfraredSeekerWeather=0 and SonarWeatherNoise=0 under
// [Runtime] leave them out.
internal static class SensorWeather
{
    private const string InfraredId = "io.github.sest-hobby.infrared-seeker-weather", SonarId = "io.github.sest-hobby.sonar-weather-noise";
    internal const double MapRainMmH = 3, MapThunderRainMmH = 12;
    // Unity world units (the game's own factors: 220.47266 ft a unit).
    internal const double MetresPerUnit = 67.200066, KmPerUnit = MetresPerUnit / 1000;

    private static bool infraredOn, infraredStopped, sonarOn, sonarStopped;
    internal static bool InfraredLive => infraredOn && !infraredStopped;
    internal static bool SonarLive => sonarOn && !sonarStopped;

    private static AccessTools.FieldRef<SeekerBase, WeaponBase> seekerWeapon;

    // Per thread: the seeker whose range is being asked; the listener whose sea noise is.
    [ThreadStatic] private static bool haveSeeker;
    [ThreadStatic] private static Vector3 seekerAt;
    [ThreadStatic] private static int listener;        // 0 none, else the game's SonarFrequency (1 LF, 2 MF, 3 HF)
    [ThreadStatic] private static double listenerKHz;
    [ThreadStatic] private static bool listenerPlaced;
    [ThreadStatic] private static Vector3 listenerAt;

    // Counters for the log.
    private static long seekerAsks, seekerRead, seekerShort, seekerBlind, seekerTicks, noiseAsks, noiseRain, noiseSea, noiseTicks;
    private static double seekerFactorSum, noiseRiseSum;
    private static readonly object gate = new object();

    internal static void Install(bool infrared, bool sonar)
    {
        if (infrared && !infraredOn && !infraredStopped)
        {
            try
            {
                foreach (var h in InfraredPlan()) h.Apply(InfraredId);
                infraredOn = true;
                Api.Log("infrared seeker weather installed: an infrared seeker's lock range falls with the rain, snow, fog and cloud between it and its target");
            }
            catch (Exception ex)
            {
                try { new Harmony(InfraredId).UnpatchSelf(); } catch { }
                infraredStopped = true;
                Api.LogFailure("infrared seeker weather not installed; infrared seekers lock at their clear-air range in any weather", ex);
            }
        }
        if (sonar && !sonarOn && !sonarStopped)
        {
            try
            {
                foreach (var h in SonarPlan()) h.Apply(SonarId);
                sonarOn = true;
                Api.Log("sonar weather noise installed: rain adds to the sea's noise at a sonar's own frequency, and each sonar hears the sea state where it is");
            }
            catch (Exception ex)
            {
                try { new Harmony(SonarId).UnpatchSelf(); } catch { }
                sonarStopped = true;
                Api.LogFailure("sonar weather noise not installed; sonars hear the game's own sea noise", ex);
            }
        }
    }

    // Every game method the two features hook; everything is resolved before
    // anything is patched. The review test reads the same plans.
    internal static HookPlan[] InfraredPlan()
    {
        var inRange = Api.Method(typeof(IRSeeker), "isInRange", typeof(bool), typeof(ObjectBase));
        var lockRange = Api.Method(typeof(SensorUtils), "IRSeekerLockRange", typeof(float), typeof(AmmunitionParameters), typeof(ObjectBase), typeof(Vector3));
        if (typeof(AmmunitionParameters).GetProperty("IRBand", Api.All)?.PropertyType != typeof(SeekerBand)) throw new MissingMemberException("AmmunitionParameters.IRBand");
        seekerWeapon = AccessTools.FieldRefAccess<SeekerBase, WeaponBase>("_ammoObject");
        var s = typeof(SensorWeather);
        return new[]
        {
            new HookPlan(inRange, s, nameof(BeforeSeekerRange), null, nameof(EndSeekerRange), null),
            new HookPlan(lockRange, s, null, nameof(AfterLockRange), null, null),
        };
    }

    internal static HookPlan[] SonarPlan()
    {
        var noise = Api.Method(typeof(Environment), "getOceanNoise", typeof(float), typeof(GeoPosition));
        var passive = typeof(Sonar).GetMethod("SchedulePassiveBatch", Api.All, null, Type.EmptyTypes, null) ?? throw new MissingMethodException("Sonar.SchedulePassiveBatch");
        var active = typeof(Sonar).GetMethod("ScheduleActiveBatch", Api.All, null, Type.EmptyTypes, null) ?? throw new MissingMethodException("Sonar.ScheduleActiveBatch");
        var torpedo = Api.Method(typeof(ActivePassiveSonarSeeker), "searchForTarget", typeof(void));
        if (typeof(Globals).GetField("_sonarEnvironmentParameters", Api.All)?.FieldType != typeof(SonarEnvironmentParameters)) throw new MissingMemberException("Globals._sonarEnvironmentParameters");
        var s = typeof(SensorWeather);
        return new[]
        {
            new HookPlan(noise, s, null, nameof(AfterOceanNoise), null, null),
            new HookPlan(passive, s, nameof(BeforePassive), null, nameof(EndListening), null),
            new HookPlan(active, s, nameof(BeforeActive), null, nameof(EndListening), null),
            new HookPlan(torpedo, s, nameof(BeforeTorpedo), null, nameof(EndListening), null),
        };
    }

    // ---- infrared seekers ----------------------------------------------------------

    internal static void BeforeSeekerRange(IRSeeker __instance)
    {
        haveSeeker = false;
        if (infraredStopped || __instance == null) return;
        try
        {
            var w = seekerWeapon(__instance);
            if (w == null) return;
            seekerAt = w.getUnityPosition();
            haveSeeker = true;
        }
        catch (Exception ex) { StopInfrared(ex); }
    }

    internal static Exception EndSeekerRange(Exception __exception)
    {
        haveSeeker = false;
        return __exception;
    }

    internal static void AfterLockRange(AmmunitionParameters ap, ObjectBase target, Vector3 fromPos, ref float __result)
    {
        if (infraredStopped || ap == null || target == null || !(__result > 0)) return;
        try
        {
            bool seeker = haveSeeker;
            Vector3 from = seeker ? seekerAt : fromPos;
            Vector3 to = target.transform.position;
            Vector3 d = to - from;
            float dist = d.magnitude;
            Interlocked.Increment(ref seekerAsks);
            // Out of the clear-air range already: weather only shortens it.
            if (seeker && dist >= __result) return;
            if (dist < 0.001f) return;
            // Asked from a launcher far away: the weather over the first clear-air range toward the target.
            if (dist > __result) to = from + d * (__result / dist);
            long start = Stopwatch.GetTimestamp();
            double factor = Transmission(from, to, ZoneSensorRules.Micron((int)ap.IRBand));
            Interlocked.Add(ref seekerTicks, Stopwatch.GetTimestamp() - start);
            Interlocked.Increment(ref seekerRead);
            lock (gate) seekerFactorSum += factor;
            if (factor >= 1) return;
            Interlocked.Increment(ref seekerShort);
            if (factor <= 0.01) Interlocked.Increment(ref seekerBlind);
            __result = (float)(__result * factor);
        }
        catch (Exception ex) { StopInfrared(ex); }
    }

    // The lock range factor for a line between two Unity world positions.
    private static double Transmission(Vector3 from, Vector3 to, double micron)
    {
        bool haveEnv = Singleton<Environment>.InstanceExists();
        var env = haveEnv ? Singleton<Environment>.Instance : null;
        double loss, cloud = 1;
        var p = ZoneSensors.Provider;
        if (p == null || !p.Infrared(from, to, micron, out loss, out cloud))
        {
            loss = 0; cloud = 1;
            if (env != null)
            {
                bool snow = env.IsSnowing;
                double rain = env.IsRaining && !snow ? (env.IsLightning ? MapThunderRainMmH : MapRainMmH) : 0;
                if (rain > 0 || snow || env.IsFog)
                    loss = ZoneSensorRules.InfraredLossUniform((to - from).magnitude * KmPerUnit, from.y * MetresPerUnit, to.y * MetresPerUnit, rain, snow, env.IsFog, micron,
                                                               MissionWeatherField.FrontRainTopM);
            }
        }
        double factor = ZoneSensorRules.InfraredFactor(loss) * cloud;
        if (env != null) factor *= Deck(env, from.y, to.y);
        return factor;
    }

    // The map's cloud deck, by the game's own rule for visual and IR sensors
    // (SensorUtils.ModifyVisualIdentificationRangeByEnvironmentalConditions):
    // heights in Unity units, the factor when the line crosses the layer or
    // one end is inside it.
    private static double Deck(Environment env, float y1, float y2)
    {
        string c = env.CloudsCoverage;
        if (string.IsNullOrEmpty(c) || c == "clear") return 1;
        float lo = 15.874985f, hi;
        double f;
        if (c.Contains("scattered")) { hi = 43.089245f; f = 0.5; }
        else if (c.Contains("broken")) { hi = 65.76779f; f = 0.25; }
        else if (c.Contains("overcast"))
        {
            if (!Singleton<CloudsManager>.InstanceExists()) return 1;
            var cp = Singleton<CloudsManager>.Instance.getCloudParameters();
            if (cp == null) return 1;
            lo = cp._cloudLayerBlendStartHeight; hi = cp._cloudLayerBlendEndHeight; f = 0.001;
        }
        else return 1;
        return ZoneSensorRules.DeckOnLine(y1, y2, lo, hi) ? f : 1;
    }

    private static void StopInfrared(Exception ex)
    {
        bool first = !infraredStopped;
        infraredStopped = true;
        haveSeeker = false;
        if (first) Api.LogFailure("infrared seeker weather stopped; infrared seekers lock at their clear-air range in any weather", ex);
    }

    // ---- sonar ---------------------------------------------------------------------

    private static void Listen(Sonar sonar, bool active)
    {
        listener = 0;
        if (sonarStopped || sonar == null) return;
        try
        {
            var sp = sonar._sp;
            if (sp == null) return;
            int band; double kHz;
            if (active)
            {
                // The game's own choice for an active sonar (Sonar.ScheduleActiveBatch).
                bool second = sp._secondaryActiveFrequency != SonarParameters.SonarFrequency.Undefined;
                var f = second ? sp._secondaryActiveFrequency : sp._frequency == SonarParameters.SonarFrequency.LF ? SonarParameters.SonarFrequency.MF : sp._frequency;
                band = (int)f;
                kHz = second ? sp._secondaryActiveFrequencyKHz : sp._frequency == SonarParameters.SonarFrequency.LF ? 2 : sp._frequency == SonarParameters.SonarFrequency.MF ? 8 : sp._frequencyKHz;
            }
            else { band = (int)sp._frequency; kHz = sp._frequencyKHz; }
            if (band < 1 || band > 3) band = 2;
            listenerKHz = ZoneSensorRules.SonarKHz(band, kHz);
            listenerPlaced = sonar._parentSonarSystem != null;
            if (listenerPlaced) listenerAt = sonar._parentSonarSystem.SensorPosition;
            listener = band;
        }
        catch (Exception ex) { StopSonar(ex); }
    }

    internal static void BeforePassive(Sonar __instance) => Listen(__instance, false);
    internal static void BeforeActive(Sonar __instance) => Listen(__instance, true);

    internal static void BeforeTorpedo()
    {
        listener = 0;
        if (sonarStopped) return;
        listenerKHz = ZoneSensorRules.SonarKHz(3, 0);
        listenerPlaced = false;
        listener = 3;
    }

    internal static Exception EndListening(Exception __exception)
    {
        listener = 0;
        return __exception;
    }

    internal static void AfterOceanNoise(Environment __instance, GeoPosition geoPosition, ref float __result)
    {
        if (sonarStopped || __instance == null) return;
        try
        {
            var env = Globals._sonarEnvironmentParameters;
            if (env == null) return;
            long start = Stopwatch.GetTimestamp();
            int band = listener != 0 ? listener : 2;
            double kHz = listener != 0 ? listenerKHz : ZoneSensorRules.SonarKHz(2, 0);
            int mapSea = __instance.SeaState, sea = mapSea;
            double rain;
            var p = ZoneSensors.Provider;
            if (p != null && p.Point(listener != 0 && listenerPlaced ? listenerAt : geoPosition.ToUnity(), out ZonePoint z))
            {
                sea = Math.Max(0, Math.Min(12, z.Weather.SeaState));
                rain = z.RainMmH;
            }
            else rain = __instance.IsRaining && !__instance.IsSnowing ? (__instance.IsLightning ? MapThunderRainMmH : MapRainMmH) : 0;
            double add = (sea - mapSea) * env._perSeaStateNoise;
            double rise = 0;
            if (rain > 0)
                rise = Math.Min(Math.Max(0, env._rainNoise * SonarAcoustics.RainNoiseBandFactor((SonarParameters.SonarFrequency)band)), ZoneSensorRules.SonarRainRiseDb(kHz, sea, rain));
            Interlocked.Increment(ref noiseAsks);
            if (sea != mapSea) Interlocked.Increment(ref noiseSea);
            if (rise > 0.05) { Interlocked.Increment(ref noiseRain); lock (gate) noiseRiseSum += rise; }
            if (add + rise != 0) __result = (float)(__result + add + rise);
            Interlocked.Add(ref noiseTicks, Stopwatch.GetTimestamp() - start);
        }
        catch (Exception ex) { StopSonar(ex); }
    }

    private static void StopSonar(Exception ex)
    {
        bool first = !sonarStopped;
        sonarStopped = true;
        listener = 0;
        if (first) Api.LogFailure("sonar weather noise stopped; sonars hear the game's own sea noise", ex);
    }

    // One line for the log with the work it took since the last one, and the counters back to zero.
    internal static string Report()
    {
        long a = Interlocked.Exchange(ref seekerAsks, 0), r = Interlocked.Exchange(ref seekerRead, 0), s = Interlocked.Exchange(ref seekerShort, 0),
             b = Interlocked.Exchange(ref seekerBlind, 0), st = Interlocked.Exchange(ref seekerTicks, 0), n = Interlocked.Exchange(ref noiseAsks, 0),
             nr = Interlocked.Exchange(ref noiseRain, 0), ns = Interlocked.Exchange(ref noiseSea, 0), nt = Interlocked.Exchange(ref noiseTicks, 0);
        double fs, rs;
        lock (gate) { fs = seekerFactorSum; seekerFactorSum = 0; rs = noiseRiseSum; noiseRiseSum = 0; }
        string N(long v) => v.ToString("N0", CultureInfo.InvariantCulture);
        string Ms(long ticks) => (ticks * 1000.0 / Stopwatch.Frequency).ToString("0.0", CultureInfo.InvariantCulture) + " ms";
        string ir = !InfraredLive ? "infrared seeker weather off" :
            N(a) + " infrared lock ranges asked, " + N(r) + " in clear-air range and read against the weather (" + N(s) + " shortened, " + N(b) + " of them blind, mean range x" +
            (r > 0 ? (fs / r).ToString("0.00", CultureInfo.InvariantCulture) : "1.00") + ", " + Ms(st) + " of work)";
        string so = !SonarLive ? "sonar weather noise off" :
            N(n) + " sonar sea noise reads (" + N(nr) + " with rain noise, mean +" + (nr > 0 ? (rs / nr).ToString("0.0", CultureInfo.InvariantCulture) : "0.0") + " dB, " + N(ns) +
            " at another sea state than the map's, " + Ms(nt) + " of work)";
        return ir + "; " + so;
    }
}
