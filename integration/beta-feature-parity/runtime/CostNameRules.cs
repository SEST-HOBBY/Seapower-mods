using System;

namespace Sest.RuntimeFixes;

// CostNames.cs without the game: where a name stands and what of it is shown.
internal static class CostNameRules
{
    internal static string Id(string reference)
    {
        reference = (reference ?? "").Trim().Replace('\\', '/');
        reference = reference.Substring(reference.LastIndexOf('/') + 1);
        return reference.EndsWith(".ini", StringComparison.OrdinalIgnoreCase) ? reference.Substring(0, reference.Length - 4) : reference;
    }

    // A round's entry is "name,nickname,type" in one section; a unit has a
    // section of its own whose Default is "name,class".
    internal static string Name(string kind, string id, Func<string, string, string, string> read)
    {
        string file = kind == "weapon" ? "ammunition_names" : kind == "vessel" ? "vessel_names" : kind == "aircraft" ? "aircraft_names" : "land_units_names";
        string text = kind == "weapon" ? read(file, "AmmunitionNames", id) : read(file, id, "Default");
        if (string.IsNullOrWhiteSpace(text) || text.StartsWith("MISSING", StringComparison.OrdinalIgnoreCase)) return id;
        string[] parts = text.Split(',');
        string name = parts[0].Trim();
        if (name.Length == 0) return id;
        string nick = kind == "weapon" && parts.Length > 1 ? parts[1].Trim() : "";
        return nick.Length > 0 && name.IndexOf(nick, StringComparison.OrdinalIgnoreCase) < 0 ? name + " " + nick : name;
    }
}
