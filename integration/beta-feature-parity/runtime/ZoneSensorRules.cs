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
}
