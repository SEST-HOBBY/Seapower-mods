using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Sest.RuntimeFixes;

// A save of Dynamic Campaign Mod (DCM) names every ship and aircraft by its
// unit file. When a mod's author renames a unit, DCM refuses every save made
// before with "this game has no ..." and the Load button falls back to the menu
// (owner, 31 Dec 2026: an autosave of 30 Dec with usn_mh-60r_p2, renamed to
// usn_mh-60r_musn by Modern US Navy v.703 the day after).
//
// So the text of a save is read with the old names replaced by the new ones
// (SaveUnitRenameRules.cs), before DCM reads it. Only a name the game no longer
// has is replaced, and only by one it has: with the mod not yet updated, or
// without it, the save is read as it is. The file is not changed; the next save
// of that game is written with the new names. Any campaign of DCM, not only
// GCO. SaveUnitRenames=0 in [Runtime] leaves it out; pairs there are added to
// the list.
//
// The same is done for the campaign itself, campaign.json, when DCM reads it:
// a listed rename MNO has not followed yet no longer stops the campaign. And a
// rename nobody has listed is looked for (SaveUnitRenameRules.Derive; switch
// UnitRenameGuard=0): the campaign opens with the unit's new name, a line in
// the log says so, and saves of it are read the same way.
internal static class SaveUnitRenames
{
    private const string HarmonyId = "io.github.sest-hobby.save-unit-renames";
    private static List<KeyValuePair<string, string>> renames;
    private static MethodInfo unknown;
    private static FieldInfo units;
    private static bool stopped, guard = true;
    // What the guard found for a campaign, kept for its saves: old name > new name.
    private static readonly Dictionary<string, string> found = new Dictionary<string, string>(StringComparer.Ordinal);

    internal static void Start(Assembly native, string option, string guardOption)
    {
        guard = guardOption != "0";
        if (option == "0") { Api.Log("saves from before a unit was renamed: left as Dynamic Campaign Mod reads them (SaveUnitRenames=0)"); return; }
        renames = SaveUnitRenameRules.Known.Concat(SaveUnitRenameRules.Parse(option)).ToList();
        DcmAttach.When(native, "saves from before a unit was renamed", Install, Stop);
    }

    private static void Stop(Exception ex)
    {
        if (stopped) return;
        stopped = true;
        Api.LogFailure("saves from before a unit was renamed are read as Dynamic Campaign Mod reads them", ex);
    }

    internal static void Install(Assembly a)
    {
        Type text = typeof(string), save = Api.Type(a, "DynamicCampaignMod.Core.State.CampaignSave"), state = Api.Type(a, "DynamicCampaignMod.Core.State.CampaignState"),
            definition = Api.Type(a, "DynamicCampaignMod.Core.Data.CampaignDefinition"), header = save.GetNestedType("Header", Api.All) ?? throw new MissingMemberException(save.FullName, "Header");
        Type catalog = Api.Type(a, "DynamicCampaignMod.Game.Units.UnitCatalog");
        unknown = WorldScore.M(catalog, "Unknown", typeof(List<string>), typeof(IEnumerable<string>));
        units = catalog.GetField("_units", Api.All);
        if (guard && !(units != null && typeof(System.Collections.IDictionary).IsAssignableFrom(units.FieldType)))
        {
            guard = false;
            Api.Log("a unit renamed by its author: this Dynamic Campaign Mod keeps its unit list another way, so only the listed renames are followed");
        }
        renames = renames ?? SaveUnitRenameRules.Known.ToList();
        Api.Hooks(WorldScore.M(save, "Read", state, text, definition, header.MakeByRefType(), text.MakeByRefType()), typeof(SaveUnitRenames), nameof(BeforeRead), null, HarmonyId);
        Api.Hooks(WorldScore.M(definition, "FromText", definition, text, text, text, text), typeof(SaveUnitRenames), nameof(BeforeDefinition), null, HarmonyId);
        Api.Log("saves from before a unit was renamed: " + renames.Count + " old names are read as the new ones (" + string.Join(", ", renames.Select(r => r.Key + " > " + r.Value)) + ")");
    }

    private static bool Has(string unit) => ((List<string>)unknown.Invoke(null, new object[] { new[] { unit } })).Count == 0;

    // Every unit the game has, as DCM lists them (it builds the list on the first question).
    // name > the folder of its file ("aircraft", "vessels", ...).
    private static Dictionary<string, string> All()
    {
        Has("-");
        var list = new Dictionary<string, string>(StringComparer.Ordinal);
        if (!(units.GetValue(null) is System.Collections.IDictionary known)) return list;
        foreach (System.Collections.DictionaryEntry unit in known)
            if (unit.Key is string name) list[name] = unit.Value?.GetType().GetField("Item1")?.GetValue(unit.Value) as string ?? "";
        return list;
    }

    // The text with the listed renames, then with what the guard finds for the
    // names after the member (a campaign's "unit", a save's "UnitIni").
    private static string Read(string text, string member, List<string> done)
    {
        text = SaveUnitRenameRules.Apply(text, renames.Concat(found), Has, done);
        if (!guard) return text;
        var named = SaveUnitRenameRules.Named(text, member);
        if (named.Count == 0 || named.All(Has)) return text;
        string read = text;
        var all = All();
        var pairs = SaveUnitRenameRules.Derive(named, Has, all.Keys, u => SaveUnitRenameRules.Mentions(read, u), u => all[u].IndexOf("aircraft", StringComparison.OrdinalIgnoreCase) >= 0);
        foreach (var pair in pairs) found[pair.Key] = pair.Value;
        return SaveUnitRenameRules.Apply(text, pairs, Has, done);
    }

    internal static void BeforeRead(ref string __0)
    {
        if (stopped || __0 == null) return;
        try
        {
            var done = new List<string>();
            __0 = SaveUnitRenameRules.PlainFits(Read(__0, "UnitIni", done), done);
            if (done.Count > 0) Api.Log("a save from before a unit was renamed, read with the new names: " + string.Join("; ", done));
        }
        catch (Exception ex) { Stop(ex); }
    }

    // CampaignDefinition.FromText(json, path, regionsText, hullNamesText)
    internal static void BeforeDefinition(ref string __0, string __1)
    {
        if (stopped || __0 == null) return;
        try
        {
            var done = new List<string>();
            __0 = Read(__0, "unit", done);
            if (done.Count > 0) Api.Log("a campaign that names a unit its author has renamed (" + __1 + "), read with the new names: " + string.Join("; ", done));
        }
        catch (Exception ex) { Stop(ex); }
    }
}
