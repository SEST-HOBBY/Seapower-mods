using System;
using System.Globalization;

namespace Sest.RuntimeFixes;

// Zoned weather for sensors, the pure part (tests/MissionWeatherTests.cs runs
// it): what the weather between two units does to a radar. ZoneSensors.cs
// binds the game; MissionWeatherField.Optical and RadarLossDb sample the
// weather along the line.
//
// The game's own sensor model (Sea Power 0.9.3-261216, SensorUtils and
// RadarCalculator) reads one weather for the whole map:
// - visual and IR (SensorUtils.ModifyVisualIdentificationRangeByEnvironmentalConditions):
//   rain x0.75, snow x0.5, fog x0.33 when either end is below the cloud
//   base; the cloud cover when the line crosses the cloud layer; the sea
//   state for a submarine's masts. ZoneSensors gives it the weather along
//   each line instead, with the game's own factors, and adds a shower's or a
//   thunderstorm's cloud where the line runs through one (x0.25 as the
//   game's broken cover, x0.001 as its overcast) and x0.5 more in a
//   thunderstorm's core (heavy rain, no factor of the game's own).
// - radar (RadarCalculator.createRadarEcho): no rain at all; sea clutter
//   from the one sea state for surface contacts (x(1 - 0.05 x sea state)
//   above sea state 1). ZoneSensors adds, for each radar band:
//   * rain fade: ITU-R P.838-3 specific attenuation gamma = k R^alpha dB/km
//     (horizontal polarisation) along the line, both ways; the detection
//     range scales with the fourth root of the signal, so x10^(-loss/40).
//   * rain clutter at the target, when it sits in rain: x(1 - c(f) log10(1 + R)),
//     at least 0.3, with c(f) = 0.3 (1 - exp(-(f/8 GHz)^2)): rain backscatter
//     grows with the fourth power of the frequency, so this is a C, X, Ku
//     and Ka band problem and hardly an S band one; the cap stays modest
//     because Doppler processing removes much of it. An MNO estimate, not
//     a measured figure.
//   * sea clutter from the sea state at the target instead of the map's.
internal static class ZoneSensorRules
{
    // ITU-R P.838-3 (03/2005), Table 5 values for horizontal polarisation:
    // frequency GHz, kH, alphaH. Between rows: log k and alpha linear in log f.
    // Checked against the itur Python package's P.838-3 model (19 Dec 2026).
    internal static readonly double[] F = { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 12, 15, 20, 25, 30, 35, 40 };
    internal static readonly double[] K = { 0.0000259, 0.0000847, 0.0001390, 0.0001071, 0.0002162, 0.0007056, 0.001915, 0.004115, 0.007535, 0.01217, 0.02386, 0.04481, 0.09164, 0.1571, 0.2403, 0.3374, 0.4431 };
    internal static readonly double[] Alpha = { 0.9691, 1.0664, 1.2322, 1.6009, 1.6969, 1.5900, 1.4810, 1.3905, 1.3155, 1.2571, 1.1825, 1.1233, 1.0568, 0.9991, 0.9485, 0.9047, 0.8673 };

    internal const double SpeedOfLight = 299792458;

    // A wavelength in metres (the game's RadarParameters._waveLength) as GHz; NaN when not positive.
    internal static double GHz(double waveLengthM) => waveLengthM > 0 ? SpeedOfLight / waveLengthM / 1e9 : double.NaN;

    // k and alpha at a frequency (clamped to 1..40 GHz).
    internal static void Coefficients(double freqGHz, out double k, out double alpha)
    {
        double f = Math.Max(F[0], Math.Min(F[F.Length - 1], freqGHz));
        int i = 0;
        while (i < F.Length - 2 && f > F[i + 1]) i++;
        double a = (Math.Log10(f) - Math.Log10(F[i])) / (Math.Log10(F[i + 1]) - Math.Log10(F[i]));
        k = Math.Pow(10, Math.Log10(K[i]) + a * (Math.Log10(K[i + 1]) - Math.Log10(K[i])));
        alpha = Alpha[i] + a * (Alpha[i + 1] - Alpha[i]);
    }

    // One-way specific attenuation, dB/km; 0 for no rain, a frequency that
    // is not known, or below 1 GHz (VHF and UHF radars do not see rain).
    internal static double RainDbPerKm(double freqGHz, double rainMmH)
    {
        if (!(rainMmH > 0) || double.IsNaN(freqGHz) || freqGHz < 1) return 0;
        Coefficients(freqGHz, out double k, out double alpha);
        return k * Math.Pow(rainMmH, alpha);
    }

    // The detection range factor for a two-way loss in dB.
    internal static double FadeFactor(double twoWayLossDb) => twoWayLossDb > 0 ? Math.Pow(10, -twoWayLossDb / 40) : 1;

    internal const double ClutterFloor = 0.3;

    // The detection range factor for a target sitting in rain.
    internal static double ClutterFactor(double freqGHz, double rainMmH)
    {
        if (!(rainMmH > 0) || double.IsNaN(freqGHz) || freqGHz < 1) return 1;
        double c = 0.3 * (1 - Math.Exp(-(freqGHz / 8) * (freqGHz / 8)));
        return Math.Max(ClutterFloor, 1 - c * Math.Log10(1 + rainMmH));
    }

    // The game's sea clutter factor for a surface contact at a sea state.
    internal static double SeaClutter(int seaState) => seaState > 1 ? 1 - 0.05 * seaState : 1;

    // The range factor that turns the game's sea clutter (map sea state)
    // into the one at the target (never divides by 0: the game's factor is
    // at least 0.4 at sea state 12).
    internal static double SeaClutterCorrection(int mapSeaState, int targetSeaState) =>
        SeaClutter(Math.Max(0, Math.Min(12, targetSeaState))) / SeaClutter(Math.Max(0, Math.Min(12, mapSeaState)));

    // Rain fade and clutter together, for a radar at `freqGHz`.
    internal static double RadarFactor(double freqGHz, double twoWayLossDb, double targetRainMmH) =>
        FadeFactor(twoWayLossDb) * ClutterFactor(freqGHz, targetRainMmH);

    // A band word for the log ("X band 9.4 GHz").
    internal static string Band(double freqGHz)
    {
        if (double.IsNaN(freqGHz)) return "unknown band";
        string b = freqGHz < 0.3 ? "VHF" : freqGHz < 1 ? "UHF" : freqGHz < 2 ? "L" : freqGHz < 4 ? "S" : freqGHz < 8 ? "C" : freqGHz < 12 ? "X" : freqGHz < 18 ? "Ku" : freqGHz < 27 ? "K" : "Ka";
        return b + " band " + freqGHz.ToString("0.0", CultureInfo.InvariantCulture) + " GHz";
    }

    // The game's visual factor for a thunderstorm's core along the line (heavy rain).
    internal const double HeavyRainVisual = 0.5;

    // ---- infrared seekers (SensorWeather.cs) -----------------------------------
    //
    // The game's own rule (Sea Power 0.9.3-261216, IRSeeker.isInRange and
    // SensorUtils.IRSeekerLockRange): an IR seeker locks inside
    // SeekerPassiveRange times the target's heat, whatever the weather. A
    // passive seeker needs a fixed signal: the target's radiance falls with
    // the square of the distance and with the air's transmission along the
    // line, so through weather that costs A dB one way the seeker locks at
    // the clear-air range x 10^(-A/20). A is summed along the line only
    // where it runs through weather:
    // - rain: 1.076 R^0.67 dB/km (R mm/h; Carbonneau's coefficients, the
    //   rain relation of ITU-R P.1814 for optical links). Drops are far larger
    //   than any IR wavelength, so every band loses the same.
    // - snow: ITU-R P.1814 (2007) wet snow, a S^0.72 dB/km with
    //   a = 1.023e-4 x wavelength (nm) + 3.7855, at SnowMmH liquid water an hour.
    // - fog: 17 / V dB/km at 0.55 um for a visibility of V km, times
    //   (wavelength / 0.55 um)^-q with Kim's q (0 under 0.5 km, V - 0.5 to
    //   1 km, 0.16 V + 0.34 to 6 km): thick fog is as dense in IR as to the
    //   eye, thin fog lets the long waves through. The game's fog has no
    //   visibility, so FogVisibilityKm stands for it (an MNO estimate), in a
    //   layer FogTopM deep.
    // - cloud: opaque, as the game's own visual rule has it (its cloud
    //   factors are used as they are).
    // The numbers: rain of 3 mm/h 2.25 dB/km, 12 mm/h 5.69, 55 mm/h 15.8;
    // fog 14.4 (near IR), 11.7 (mid), 8.9 (long) dB/km; snow 6.6 to 7.9.
    // A seeker that locks at 10 nm in clear air locks at 2.7 nm looking
    // through steady rain all the way, 1.5 nm through a thunderstorm's rain,
    // 0.8 nm in its core, 0.9 nm in fog; one that only looks through a
    // 2 nm shower on the way loses a third of its range.
    internal const double FogVisibilityKm = 0.8, FogTopM = 300, SnowMmH = 2;

    // SeekerBand as the game numbers it: 0 unspecified (the game reads it as mid IR), 1 near, 2 mid, 3 long.
    internal static double Micron(int seekerBand) => seekerBand == 1 ? 2.0 : seekerBand == 3 ? 10.0 : 4.0;

    internal static double InfraredRainDbPerKm(double rainMmH) => rainMmH > 0 ? 1.076 * Math.Pow(rainMmH, 0.67) : 0;

    internal static double InfraredSnowDbPerKm(double micron) => (1.023e-4 * micron * 1000 + 3.7855) * Math.Pow(SnowMmH, 0.72);

    internal static double KimQ(double visibilityKm) =>
        visibilityKm < 0.5 ? 0 : visibilityKm < 1 ? visibilityKm - 0.5 : visibilityKm < 6 ? 0.16 * visibilityKm + 0.34 : visibilityKm < 50 ? 1.3 : 1.6;

    internal static double FogDbPerKm(double micron, double visibilityKm = FogVisibilityKm) =>
        17.0 / visibilityKm * Math.Pow(micron / 0.55, -KimQ(visibilityKm));

    // The lock range factor for a one-way loss in dB.
    internal static double InfraredFactor(double oneWayLossDb) => oneWayLossDb > 0 ? Math.Pow(10, -oneWayLossDb / 20) : 1;

    // How much of a straight line between two heights lies below `topM`, 0..1.
    internal static double ShareBelow(double h1, double h2, double topM)
    {
        double lo = Math.Min(h1, h2), hi = Math.Max(h1, h2);
        if (hi <= topM) return 1;
        if (lo >= topM) return 0;
        return (topM - lo) / (hi - lo);
    }

    // The game's cloud deck rule for a line between two heights (the same
    // unit as the layer's): it crosses the layer, or one end is inside it.
    internal static bool DeckOnLine(double y1, double y2, double lo, double hi) =>
        (y1 > lo && y1 < hi) || (y2 > lo && y2 < hi) || (y1 > hi && y2 < lo) || (y1 < lo && y2 > hi);

    // One weather over the whole line (no zoned weather running): the loss
    // of a line `km` long between two heights. Rain and snow below
    // `rainTopM`, fog in its layer.
    internal static double InfraredLossUniform(double km, double h1, double h2, double rainMmH, bool snow, bool fog, double micron, double rainTopM)
    {
        double loss = 0;
        if (snow) loss += InfraredSnowDbPerKm(micron) * km * ShareBelow(h1, h2, rainTopM);
        else if (rainMmH > 0) loss += InfraredRainDbPerKm(rainMmH) * km * ShareBelow(h1, h2, rainTopM);
        if (fog) loss += FogDbPerKm(micron) * km * ShareBelow(h1, h2, FogTopM);
        return loss;
    }

    // The distance at which a seeker with clear-air range `clearKm` locks
    // looking through weather that costs `dbPerKm` all the way: the d with
    // d x 10^(dbPerKm d / 20) = clearKm (for the notes and the tests; the
    // game check itself compares one distance at a time).
    internal static double InfraredRangeKm(double clearKm, double dbPerKm)
    {
        if (!(dbPerKm > 0)) return clearKm;
        double lo = 0, hi = clearKm;
        for (int i = 0; i < 60; i++)
        {
            double mid = (lo + hi) / 2;
            if (mid * Math.Pow(10, dbPerKm * mid / 20) < clearKm) lo = mid; else hi = mid;
        }
        return lo;
    }

    // ---- sonar (SensorWeather.cs) -----------------------------------------------
    //
    // The game's own rule (Environment.getOceanNoise, Sonar's batches): the
    // sea's noise is BaseAmbientOceanNoise + PerSeaStateNoise x the map's one
    // sea state; rain adds RainNoise (20 dB) by a power sum, which under an
    // ambient of 75 dB and more adds nothing at all (SonarAcoustics.LogAddDB
    // drops a level 20 dB under the other). So rain is silent to the game's
    // sonars, and every sonar hears the one sea state.
    //
    // Here the sea's noise at a sonar rises by what rain adds to the wind's
    // noise at that sonar's frequency, both as spectrum levels (dB re 1 uPa^2/Hz):
    // - wind: 94.5 - (50/3) log10(f Hz) + 30 log10(sea state + 1) (the
    //   Knudsen spectra as Urick gives them, in Kurahashi and Gratta's form:
    //   44.5 dB at 1 kHz in a calm, about 17 dB less each decade);
    // - rain: 42.4 + 15.4 log10(R mm/h) at 5 kHz (Ma, Nystuen and Lien 2005,
    //   the relation rain gauges under water measure rain by), level from
    //   1 to 10 kHz (rain's spectrum is nearly white there), falling above
    //   10 kHz as the wind's does and below 1 kHz by RainLowSlopeDb a decade
    //   (rain's bubbles ring at kHz; an MNO estimate);
    // - the rise is 10 log10(1 + 10^((rain - wind) / 10)): rain that is
    //   quieter than the sea adds little, a downpour on a calm sea a lot.
    // The numbers: sea state 3, a mid frequency sonar at 3.5 kHz: 3 mm/h
    // +1.5 dB, 12 mm/h +6.6, 55 mm/h +15.8; a low frequency sonar at 300 Hz
    // under the same 55 mm/h +0.2; sea state 6 at 3.5 kHz and 12 mm/h +2.2.
    // SensorWeather caps the rise at the game's own RainNoise for the band
    // (environment.ini: 20 dB, x0.25 low and x1.5 high frequency).
    // The noise is the same at any depth (it comes down from the whole
    // surface above; the game's own rule faded it out by 250 ft).
    internal const double RainLowSlopeDb = 20;

    internal static double WindNoiseDb(double kHz, int seaState) =>
        94.5 - 50.0 / 3 * Math.Log10(Math.Max(kHz, 0.01) * 1000) + 30 * Math.Log10(Math.Max(0, seaState) + 1);

    internal static double RainNoiseDb(double kHz, double rainMmH)
    {
        if (!(rainMmH > 0)) return double.NegativeInfinity;
        double level = 42.4 + 15.4 * Math.Log10(rainMmH);
        if (kHz > 10) level -= 50.0 / 3 * Math.Log10(kHz / 10);
        else if (kHz < 1) level -= RainLowSlopeDb * Math.Log10(1 / Math.Max(kHz, 0.01));
        return level;
    }

    // What rain adds to a sonar's sea noise, dB (0 when dry).
    internal static double SonarRainRiseDb(double kHz, int seaState, double rainMmH)
    {
        if (!(rainMmH > 0)) return 0;
        return 10 * Math.Log10(1 + Math.Pow(10, (RainNoiseDb(kHz, rainMmH) - WindNoiseDb(kHz, seaState)) / 10));
    }

    // A frequency for a sonar: its own when the unit's file gives one, else
    // the middle of its band (the game's SonarFrequency: 1 LF, 2 MF, 3 HF).
    internal static double SonarKHz(int band, double ownKHz) => ownKHz > 0 ? ownKHz : band == 1 ? 0.3 : band == 3 ? 20 : 3.5;
}
