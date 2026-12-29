using System;
using System.Globalization;

namespace Sest.RuntimeFixes;

// MenuWheel.cs without the game or its interface.
internal static class MenuWheelRules
{
    internal const float DefaultStep = 2f;   // 96 units, about three rows: what Windows moves by default
    private const float Least = 0.5f, Most = 6f;
    private const float Edge = 0.5f;         // an offset this near its end is at its end

    internal static float Step(string text)
    {
        if (!float.TryParse((text ?? "").Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var step) || float.IsNaN(step)) return DefaultStep;
        return Math.Max(Least, Math.Min(Most, step));
    }

    internal static string Text(float step) => step.ToString("0.##", CultureInfo.InvariantCulture);

    internal static bool Moves(float offset, float scrollable, bool down) =>
        scrollable > Edge && (down ? offset < scrollable - Edge : offset > Edge);

    // Never to nothing: a fine wheel or a touch pad sends turns of a few units.
    internal static int Delta(int delta, float step)
    {
        int scaled = (int)Math.Round(delta * step, MidpointRounding.AwayFromZero);
        return scaled != 0 ? scaled : Math.Sign(delta);
    }
}
