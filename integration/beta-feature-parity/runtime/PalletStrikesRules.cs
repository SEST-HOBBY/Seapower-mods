using System;
using System.Globalization;

namespace Sest.RuntimeFixes;

// What a pallet box holds, read from its own ammunition file (no list of
// boxes, so another mod's boxes count too): a missile whose submunition
// launchers all release one and the same round, which flies much faster than
// the box sinks. A missile that sheds chaff on its way (the R-500 of Warsaw
// Pact, 550 kn) is not a box: what it releases has no speed of its own.
internal sealed class PalletBox
{
    internal string Round;
    internal int Count;
    // The box's own MaxVelocity: how it sinks under its parachute.
    internal double Knots;

    // value(section, key): the file's text for a key, null or "" when absent.
    // Null when the file is not a box.
    internal static PalletBox Read(Func<string, string, string> value)
    {
        if (!Clean(value("General", "Type")).Equals("Missile", StringComparison.OrdinalIgnoreCase)) return null;
        int launchers = (int)Number(value("Models", "NumberOfSubmunitionLaunchers"));
        double knots = Number(value("Guidance", "MaxVelocity"));
        if (launchers < 1 || launchers > 100 || knots <= 0) return null;
        string round = null;
        int count = 0;
        for (int i = 1; i <= launchers; i++)
        {
            string ammo = Clean(value("Models", "Submunition" + i + "Ammunition"));
            int n = (int)Number(value("Models", "Submunition" + i + "Count"));
            if (ammo.Length == 0 || n < 1 || (round != null && round != ammo)) return null;
            round = ammo;
            count += n;
        }
        return new PalletBox { Round = round, Count = count, Knots = knots };
    }

    // The round does the flying: at least twice the box's speed.
    internal bool Carries(double roundKnots) => roundKnots >= 2 * Knots;

    private static string Clean(string text) => (text ?? "").Split(new[] { "//" }, StringSplitOptions.None)[0].Trim();

    private static double Number(string text) =>
        double.TryParse(Clean(text), NumberStyles.Float, CultureInfo.InvariantCulture, out double n) ? n : 0;
}
