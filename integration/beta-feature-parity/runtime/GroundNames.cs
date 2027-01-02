using System;
using System.Collections.Generic;
using System.Linq;

namespace Sest.RuntimeFixes;

// Expanded Ground Forces (Workshop 3847479552) names divisions for 1985: a German
// one is "West German", and countries it does not know keep the country's own
// name ("Russia armored division"). In Global Command Operations, which is set in
// 2028, the names follow the present. Other campaigns keep the add-on's words.
internal static class GroundNames
{
    private const string HarmonyId = "io.github.sest-hobby.ground-names";
    private static bool tried, today;

    // A campaign of MNO's is being played.
    internal static bool Today => today;

    internal static readonly Dictionary<string, string> Words = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["Germany"] = "German", ["Russia"] = "Russian", ["Belarus"] = "Belarusian", ["Estonia"] = "Estonian",
        ["Latvia"] = "Latvian", ["Lithuania"] = "Lithuanian", ["RoC"] = "Taiwanese",
    };

    // Called when a campaign's land grid is read: before the add-on names its
    // first division and after every mod has loaded.
    internal static void Campaign(bool gco)
    {
        today = gco;
        if (tried || !gco) return;
        tried = true;
        try
        {
            var addOn = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "DCMGroundForces");
            if (addOn == null) return;
            var word = addOn.GetType("DCMGroundForces.GroundForces", true).GetMethod("Adjective", Api.All, null, new[] { typeof(string) }, null);
            if (word?.IsStatic != true || word.ReturnType != typeof(string)) throw new MissingMethodException("captured GroundForces.Adjective");
            Api.Postfix(word, typeof(GroundNames), nameof(After), HarmonyId);
        }
        catch (Exception ex) { Api.LogFailure("division names of GCO left as Expanded Ground Forces has them", ex); }
    }

    internal static void After(string __0, ref string __result)
    {
        if (today && __0 != null && Words.TryGetValue(__0, out string word)) __result = word;
    }
}
