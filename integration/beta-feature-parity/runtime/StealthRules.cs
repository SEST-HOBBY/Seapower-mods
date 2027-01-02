using System;

namespace Sest.RuntimeFixes;

// How much of a SAM's chance is left against a small radar target (StealthStrikes.cs).
internal static class StealthRules
{
    // A radar follows a target out to a distance that goes with the fourth root
    // of its radar size, so a small one is under fire for that share of the way
    // in. From 1 m2 up (fighters, bombers, helicopters) nothing changes; 0.01 m2
    // gives a third, 0.001 m2 (B-2, F-35) a sixth, never under a tenth.
    internal const double PlainM2 = 1.0, Least = 0.1;
    internal const int Infrared = 1;

    internal static double Share(double rcsM2) => !(rcsM2 > 0) || rcsM2 >= PlainM2 ? 1 : Math.Max(Least, Math.Pow(rcsM2 / PlainM2, 0.25));
}
