using System;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

static partial class BetaApiTests
{
    // WorldCommanderBook.cs writes one field of the inspected Dynamic Campaign
    // Mod 1.0.4 and relies on where that image reads it. Read from the image
    // with Cecil only.
    static void WorldCommanderBookPins(ModuleDefinition dcm)
    {
        const string Book = "DynamicCampaignMod.Core.Data.CommanderBook", Awards = "DynamicCampaignMod.Core.Data.AwardBook";
        const string Definition = "DynamicCampaignMod.Core.Data.CampaignDefinition";
        var book = dcm.GetType(Book);
        var awards = dcm.GetType(Awards);
        var definition = dcm.GetType(Definition);
        var menu = dcm.GetType("DynamicCampaignMod.Game.Patches.CampaignMenuPatch");
        Check(book != null && awards != null && definition != null && menu != null, "Commander book: CommanderBook, AwardBook, CampaignDefinition and CampaignMenuPatch exist");
        var fallback = book.Fields.SingleOrDefault(f => f.Name == "Fallback");
        Check(fallback != null && fallback.IsPublic && fallback.IsStatic && !fallback.IsInitOnly && !fallback.IsLiteral && fallback.FieldType.FullName == "System.String",
              "Commander book: CommanderBook.Fallback is a public static string that may be written");
        Check(book.Fields.Any(f => f.Name == "Builtin" && f.IsPublic && f.IsStatic && f.FieldType.FullName == Book), "Commander book: CommanderBook.Builtin is the public static built-in book");

        // DCM itself never assigns the field, and reads it in the two lookups only.
        var bodies = Types(dcm.Types).SelectMany(t => t.Methods).Where(m => m.HasBody).ToList();
        Check(!bodies.Any(m => m.Body.Instructions.Any(i => (i.OpCode == OpCodes.Stsfld || i.OpCode == OpCodes.Ldsflda) && i.Operand is FieldReference f && f.Resolve() == fallback)),
              "Commander book: Dynamic Campaign Mod 1.0.4 never assigns CommanderBook.Fallback");
        var readers = bodies.Where(m => m.Body.Instructions.Any(i => i.OpCode == OpCodes.Ldsfld && i.Operand is FieldReference f && f.Resolve() == fallback))
            .Select(m => m.DeclaringType.FullName + "." + m.Name).OrderBy(n => n, StringComparer.Ordinal).ToList();
        Check(readers.SequenceEqual(new[] { Awards + ".ForCampaign", Book + ".ForCampaign" }), "Commander book: only CommanderBook.ForCampaign and AwardBook.ForCampaign read the field");
        foreach (var (type, folder, file) in new[] { (book, "commanders", "navies.json"), (awards, "career", "awards.json") })
        {
            var lookup = type.Methods.SingleOrDefault(m => m.Name == "ForCampaign");
            Check(lookup != null && lookup.IsPublic && lookup.IsStatic && lookup.ReturnType.FullName == type.FullName && lookup.Parameters.Count == 1 &&
                  lookup.Parameters[0].ParameterType.FullName == "System.String", "Commander book: " + type.Name + ".ForCampaign(string) is public static and returns the book");
            var il = lookup.Body.Instructions;
            var words = il.Where(i => i.OpCode == OpCodes.Ldstr).Select(i => (string)i.Operand).Where(s => s.Length > 0).ToList();
            // The campaign's own mod folder first, the fallback second, the built-in book last.
            Check(words.SequenceEqual(new[] { folder, file }) && il[0].OpCode == OpCodes.Ldnull &&
                  il.Count(i => i.Operand is MethodReference c && c.Name == "GetDirectoryName") == 3 &&
                  il.Count(i => i.Operand is MethodReference c && c.Name == "Load" && c.DeclaringType.FullName == type.FullName) == 1 &&
                  il.Last(i => i.OpCode == OpCodes.Ldsfld).Operand is FieldReference last && last.Name == "Builtin" && last.DeclaringType.FullName == type.FullName,
                  "Commander book: " + type.Name + ".ForCampaign tries <mod>/" + folder + "/" + file + " three folders above the campaign file, then the fallback, then Builtin");
        }

        // No stale definition: Load asks ForCampaign every time, and the
        // commanders and awards fields are written there and in the
        // constructor only; starting a campaign loads its definition afresh.
        var load = definition.Methods.SingleOrDefault(m => m.Name == "Load" && m.IsStatic && m.Parameters.Count == 1 && m.Parameters[0].ParameterType.FullName == "System.String");
        Check(load != null && load.ReturnType.FullName == Definition, "Commander book: CampaignDefinition.Load(string) is static and returns the definition");
        foreach (var (field, type) in new[] { ("commanders", Book), ("awards", Awards) })
        {
            var writers = bodies.Where(m => m.Body.Instructions.Any(i => i.OpCode == OpCodes.Stfld && i.Operand is FieldReference f && f.Name == field && f.DeclaringType.FullName == Definition))
                .Select(m => m.Name).OrderBy(n => n, StringComparer.Ordinal).ToList();
            Check(writers.SequenceEqual(new[] { ".ctor", "Load" }), "Commander book: CampaignDefinition." + field + " is written by the constructor and Load only");
            Check(load.Body.Instructions.Any(i => i.OpCode == OpCodes.Call && i.Operand is MethodReference c && c.Name == "ForCampaign" && c.DeclaringType.FullName == type &&
                  i.Next.OpCode == OpCodes.Stfld && ((FieldReference)i.Next.Operand).Name == field), "Commander book: Load stores " + type.Split('.').Last() + ".ForCampaign's answer in " + field);
            Check(definition.Fields.Single(f => f.Name == field).CustomAttributes.Any(a => a.AttributeType.Name == "JsonIgnoreAttribute"), "Commander book: CampaignDefinition." + field + " is never read from or written to JSON");
        }
        var callers = bodies.Where(m => m.Body.Instructions.Any(i => i.Operand is MethodReference c && c.Resolve() == load))
            .Select(m => m.DeclaringType.FullName + "." + m.Name).OrderBy(n => n, StringComparer.Ordinal).ToList();
        Check(callers.SequenceEqual(new[] { menu.FullName + ".Postfix", menu.FullName + ".Start" }), "Commander book: only the campaign menu's listing and its Start load a definition");
        var start = menu.Methods.Single(m => m.Name == "Start");
        var calls = start.Body.Instructions.Where(i => i.OpCode == OpCodes.Call && i.Operand is MethodReference).Select(i => ((MethodReference)i.Operand).Name).ToList();
        Check(start.Parameters.Count == 1 && start.Parameters[0].ParameterType.FullName == "System.String" && calls.IndexOf("Load") >= 0 && calls.IndexOf("Show") == calls.IndexOf("Load") + 1,
              "Commander book: CampaignMenuPatch.Start(path) loads the definition afresh and hands it to StartScreen.Show");

        // With a real book Load refuses a fleet navy the book does not list.
        Check(load.Body.Instructions.Any(i => i.OpCode == OpCodes.Ldstr && (string)i.Operand == "\", which commanders/navies.json doesn't list.") &&
              load.Body.Instructions.Any(i => i.OpCode == OpCodes.Ldfld && i.Operand is FieldReference f && f.Name == "sectorNavies") &&
              load.Body.Instructions.Any(i => i.OpCode == OpCodes.Ldfld && i.Operand is FieldReference f && f.Name == "navy" && f.DeclaringType.Name == "FleetDefinition"),
              "Commander book: with a real book Load checks every fleet's navy and sectorNavies (tools/tests/test_world_commander_book.py pins the pack's campaigns)");
    }
}
