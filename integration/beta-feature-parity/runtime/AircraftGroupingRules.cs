namespace Sest.RuntimeFixes;

// When the aircraft of a formation share one symbol on the tactical map (no game types).
internal static class AircraftGroupingRules
{
    // The game's own distance is 39 pixels, which joins symbols that nearly
    // touch. Above 200 its search for neighbours would start to cost more.
    internal const float Game = 39.375f, Default = 110f, Max = 200f;

    internal static float Reach(string option) =>
        float.TryParse(option, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v) && v > 0
            ? System.Math.Max(Game, System.Math.Min(Max, v)) : Default;

    // Only a flight of aircraft alone: a ship must not swallow the helicopter
    // flying from it. While a wingman is selected the flight stays open, so the
    // unit being ordered can be seen; the leader's symbol is the group's own.
    internal static bool Wide(bool on, int units, bool allAir, bool wingmanSelected) => on && units > 1 && allAir && !wingmanSelected;

    internal static bool Choice(string saved, bool first) => saved == null ? first : saved.Trim() == "1";
}
