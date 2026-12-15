using System;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

static partial class BetaApiTests
{
    // WorldRussianNavy.cs puts a prefix on Dynamic Campaign Mod's
    // CommanderBook.NavyOfNation(string) that asks for "Soviet" in place of
    // "Russia" when the book has no Russian navy. Pinned here: the method and
    // the two fields the prefix reads, NavyOfNation's own test
    // (nations.Contains), every method that calls it (the prefix changes what
    // they get for Russia, so a new caller is reviewed first), and the methods
    // that read a navy's nations themselves, which the prefix leaves as DCM
    // wrote them (the Admiralty's flags and the intel dossier show the Soviet
    // navy's first nation, as for GCO's Russian fleets). Read from the image
    // with Cecil only; the same on DCM 1.0.4 (b816459d) and 1.0.5 (c6b7b7b1)
    // except FillSituation, which 1.0.5 added.
    static void WorldRussianNavyPins(ModuleDefinition dcm)
    {
        const string Book = "DynamicCampaignMod.Core.Data.CommanderBook", Navy = "DynamicCampaignMod.Core.Data.NavyDefinition";
        var book = dcm.GetType(Book);
        var navy = dcm.GetType(Navy);
        Check(book != null && navy != null, "Russian navy: CommanderBook and NavyDefinition exist");
        var lookup = book.Methods.SingleOrDefault(m => m.Name == "NavyOfNation");
        Check(lookup != null && lookup.IsPublic && !lookup.IsStatic && lookup.HasBody && lookup.ReturnType.FullName == Navy &&
              lookup.Parameters.Count == 1 && lookup.Parameters[0].ParameterType.FullName == "System.String",
              "Russian navy: CommanderBook.NavyOfNation(string) is a public instance method that returns a NavyDefinition");
        var navies = book.Fields.SingleOrDefault(f => f.Name == "navies");
        Check(navies != null && navies.IsPublic && !navies.IsStatic && navies.FieldType.FullName == "System.Collections.Generic.List`1<" + Navy + ">",
              "Russian navy: CommanderBook.navies is a public List<NavyDefinition>");
        var nations = navy.Fields.SingleOrDefault(f => f.Name == "nations");
        Check(nations != null && nations.IsPublic && !nations.IsStatic && nations.FieldType.FullName == "System.Collections.Generic.List`1<System.String>",
              "Russian navy: NavyDefinition.nations is a public List<string>");

        // NavyOfNation: null for a null nation, else the first of navies whose nations contain it.
        var il = lookup.Body.Instructions;
        Check(il.Any(i => i.OpCode == OpCodes.Ldfld && i.Operand is FieldReference f && f.Resolve() == navies) &&
              il.Count(i => i.OpCode == OpCodes.Call && i.Operand is MethodReference m && m.Name == "FirstOrDefault" && m.DeclaringType.FullName == "System.Linq.Enumerable") == 1 &&
              il.Count(i => i.OpCode == OpCodes.Ldnull) == 1 && il.Count(i => i.OpCode.Code == Code.Brfalse_S || i.OpCode.Code == Code.Brfalse) == 1,
              "Russian navy: NavyOfNation answers null for a null nation and otherwise the first of CommanderBook.navies that matches");
        var tests = il.Where(i => i.OpCode == OpCodes.Ldftn).Select(i => ((MethodReference)i.Operand).Resolve()).ToList();
        Check(tests.Count == 1 && tests[0].HasBody &&
              tests[0].Body.Instructions.Any(i => i.OpCode == OpCodes.Ldfld && i.Operand is FieldReference f && f.Resolve() == nations) &&
              tests[0].Body.Instructions.Any(i => i.Operand is MethodReference m && m.Name == "Contains" && m.DeclaringType.FullName == "System.Collections.Generic.List`1<System.String>"),
              "Russian navy: NavyOfNation's test is the navy's nations.Contains(nation)");

        var bodies = Types(dcm.Types).SelectMany(t => t.Methods).Where(m => m.HasBody).ToList();
        string Name(MethodDefinition m) => m.DeclaringType.FullName + "::" + m.Name;
        var callers = bodies.Where(m => m.Body.Instructions.Any(i => i.Operand is MethodReference c && c.Resolve() == lookup))
            .Select(Name).Distinct().OrderBy(n => n, StringComparer.Ordinal).ToList();
        var expected = new[] {
            "DynamicCampaignMod.Core.Sim.Awards/<AlliedAwards>d__36::MoveNext",
            "DynamicCampaignMod.Core.Sim.Commanders::NavyFor",
            "DynamicCampaignMod.Core.Sim.EnemyCommanders::NavyFor",
            "DynamicCampaignMod.Core.Sim.PlayerCommander/<>c__DisplayClass23_0::<Default>b__0",
            "DynamicCampaignMod.Core.Sim.PlayerCommander::NavyOf",
            "DynamicCampaignMod.UI.Report.PaperViewModel::NavyIdOf",
            "DynamicCampaignMod.UI.Start.CareerSetupViewModel/<>c__DisplayClass12_0::<.ctor>b__3",
            "DynamicCampaignMod.UI.Start.CareerSetupViewModel::.ctor",
            "DynamicCampaignMod.UI.Start.StartScreenViewModel::.ctor" }.OrderBy(n => n, StringComparer.Ordinal).ToList();
        Check(callers.SequenceEqual(expected), "Russian navy: NavyOfNation's callers are the nine reviewed (actual: " + string.Join(", ", callers) + ")");

        // A Career officer's saved navy comes first (PlayerCommander.NavyOf(state, player) asks Navy(player.Navy) before the nation).
        var player = dcm.GetType("DynamicCampaignMod.Core.Sim.PlayerCommander")?.Methods
            .SingleOrDefault(m => m.Name == "NavyOf" && m.Parameters.Count == 2 && m.Parameters[1].ParameterType.Name == "PlayerCharacter");
        var calls = player?.Body.Instructions.Where(i => i.Operand is MethodReference).Select(i => ((MethodReference)i.Operand).Name).ToList();
        Check(calls != null && calls.IndexOf("Navy") >= 0 && calls.IndexOf("NavyOf") > calls.IndexOf("Navy"),
              "Russian navy: a Career officer's saved navy is asked before the nation's");

        bool v105 = dcm.GetType("DynamicCampaignMod.Game.Session.GameFiles")?.Methods.Any(m => m.Name == "UseModFolderFallback") == true;
        var readers = bodies.Where(m => m != tests[0] && m.Body.Instructions.Any(i => i.OpCode == OpCodes.Ldfld && i.Operand is FieldReference f && f.Resolve() == nations))
            .Select(Name).Distinct().OrderBy(n => n, StringComparer.Ordinal).ToList();
        var own = new[] {
            "DynamicCampaignMod.Core.Data.CommanderBook::Validate",
            "DynamicCampaignMod.Core.Intel.IntelBoard/<>c__DisplayClass40_0::<SideOfPerson>b__1",
            "DynamicCampaignMod.Core.Intel.IntelBoard::DossierOf",
            "DynamicCampaignMod.UI.Strategy.AdmiraltyViewModel::BuildRoster",
            "DynamicCampaignMod.UI.Strategy.AdmiraltyViewModel::FillBox" }
            .Concat(v105 ? new[] { "DynamicCampaignMod.UI.Strategy.AdmiraltyViewModel::FillSituation" } : new string[0])
            .OrderBy(n => n, StringComparer.Ordinal).ToList();
        Check(readers.SequenceEqual(own), "Russian navy: the methods that read a navy's nations themselves are the reviewed " + own.Count + " (actual: " + string.Join(", ", readers) + ")");
    }
}
