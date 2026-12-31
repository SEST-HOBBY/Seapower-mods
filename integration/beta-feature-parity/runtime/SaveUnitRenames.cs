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
internal static class SaveUnitRenames
{
    private const string HarmonyId = "io.github.sest-hobby.save-unit-renames";
    private static List<KeyValuePair<string, string>> renames;
    private static MethodInfo unknown;
    private static bool stopped;

    internal static void Start(Assembly native, string option)
    {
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
        unknown = WorldScore.M(Api.Type(a, "DynamicCampaignMod.Game.Units.UnitCatalog"), "Unknown", typeof(List<string>), typeof(IEnumerable<string>));
        renames = renames ?? SaveUnitRenameRules.Known.ToList();
        Api.Hooks(WorldScore.M(save, "Read", state, text, definition, header.MakeByRefType(), text.MakeByRefType()), typeof(SaveUnitRenames), nameof(BeforeRead), null, HarmonyId);
        Api.Log("saves from before a unit was renamed: " + renames.Count + " old names are read as the new ones (" + string.Join(", ", renames.Select(r => r.Key + " > " + r.Value)) + ")");
    }

    private static bool Has(string unit) => ((List<string>)unknown.Invoke(null, new object[] { new[] { unit } })).Count == 0;

    internal static void BeforeRead(ref string __0)
    {
        if (stopped || __0 == null) return;
        try
        {
            var done = new List<string>();
            __0 = SaveUnitRenameRules.Apply(__0, renames, Has, done);
            if (done.Count > 0) Api.Log("a save from before a unit was renamed, read with the new names: " + string.Join("; ", done));
        }
        catch (Exception ex) { Stop(ex); }
    }
}
