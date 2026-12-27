using System;
using System.Collections.Generic;
using SeaPower;

namespace Sest.RuntimeFixes;

// The names the game shows for a round or a unit, from its own language files,
// for the cost window. Read once each; a name the game lacks stays as its id.
internal static class CostNames
{
    private static readonly Dictionary<string, string> known = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    private static string language;
    private static bool failed;

    // kind: weapon, vessel, aircraft or land, as in the price lists.
    internal static string Of(string kind, string reference)
    {
        if (failed) return reference;
        try
        {
            string now = Singleton<LanguageResourceHandler>.Instance.Language;
            if (language != now) { known.Clear(); language = now; }
            string id = CostNameRules.Id(reference), key = kind + ":" + id;
            if (!known.TryGetValue(key, out string name))
            {
                name = CostNameRules.Name(kind, id, Read);
                known[key] = name;
            }
            return name;
        }
        catch (Exception ex)
        {
            failed = true;
            Api.LogFailure("the cost window shows ids instead of names", ex);
            return reference;
        }
    }

    private static string Read(string file, string section, string key)
    {
        var ini = LocalizationLoader.OpenVirtualLocalizationFile("language_" + language, file, file);
        string text = ini == null ? null : ini.readValue(section, key, (string)null, false);
        if (string.IsNullOrEmpty(text) && language != "en")
        {
            ini = LocalizationLoader.OpenVirtualLocalizationFile("language_en", file, file);
            text = ini == null ? null : ini.readValue(section, key, (string)null, false);
        }
        return text;
    }
}
