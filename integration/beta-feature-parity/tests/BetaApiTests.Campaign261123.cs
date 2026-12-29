using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using AnchorChain;
using Mono.Cecil;
using Mono.Cecil.Cil;

static partial class BetaApiTests
{
    // Dynamic Campaign Mod 1.0.4 (b816459d), 1.0.5 (c6b7b7b1, 15 Dec 2026
    // capture) and 1.0.6 (b0d6664b, 18 Dec 2026) on 0.9.3-261130 and later: the private image names none of the
    // six members 261123 removed, every bridge sits at its inspected site, and
    // the image loads. 1.0.5 reads Assembly.Location once more; the adapter's
    // own per-image audit says so (locations=5), as for 1.0.6.
    static void R6_Campaign261123(R6Context context)
    {
        string source = Path.Combine(context.Workshop, "3813157776", "DynamicCampaignMod.dll");
        byte[] original = File.ReadAllBytes(source);
        string hash; using (var sha = System.Security.Cryptography.SHA256.Create()) hash = BitConverter.ToString(sha.ComputeHash(original)).Replace("-", "").ToLowerInvariant();
        const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Static;
        var inspected = (string[])typeof(BetaAssemblyPolicy).GetField("CampaignHashes", Hidden).GetValue(null);
        string version = hash == (string)typeof(BetaAssemblyPolicy).GetField("Campaign107Hash", Hidden).GetValue(null) ? "1.0.7" :
            hash == (string)typeof(BetaAssemblyPolicy).GetField("Campaign106Hash", Hidden).GetValue(null) ? "1.0.6" :
            hash == (string)typeof(BetaAssemblyPolicy).GetField("Campaign105Hash", Hidden).GetValue(null) ? "1.0.5" : "1.0.4";
        Check(inspected.Contains(hash) && inspected.Length == 4, "Campaign fixture is an inspected Dynamic Campaign Mod image (" + version + ", " + hash.Substring(0, 8) + ")");
        var messages = new List<string>();
        string prepared = BetaAssemblyPolicy.Prepare(source, context.Native, context.Cache, messages.Add);
        Check(prepared != null && prepared != source && File.Exists(prepared), "Dynamic Campaign Mod " + version + " is admitted through its 261123 adapter");
        Check(original.SequenceEqual(File.ReadAllBytes(source)), "Original campaign DLL retained byte for byte");
        var adapted = messages.Where(m => m.Contains("ADAPTED DynamicCampaignMod")).ToList();
        string audit = InspectedCampaignAudit(source, context.Native);
        string common = (string)typeof(BetaAssemblyPolicy).GetField("Campaign261123Audit", Hidden).GetValue(null);
        string own = version != "1.0.4" ? common.Replace("locations=4", "locations=5") : common;
        bool arity;
        using (var game = ModuleDefinition.ReadModule(context.Native))
            arity = (bool)typeof(BetaAssemblyPolicy).GetMethod("LaunchTaskTakesPreparation", Hidden).Invoke(null, new object[] { game });
        // 261216 re-signs FlightDeck.createLaunchTask; the one call site gains the game's default there only.
        if (arity) own = own.Replace("group-brush=2, locations=", "group-brush=2, launch-task-arity=1, locations=");
        Check(audit == own, "The " + version + " image has its own inspected audit on this game build" + (arity ? " (createLaunchTask with missionPreparation)" : "") + ": " + audit);
        Check(adapted.Count == 1 && adapted[0].Contains(audit), "Campaign audit is the inspected 261123 audit: " + string.Join(" | ", messages));
        if (prepared == null || prepared == source) return;
        string[] gone = { "SeaPower.CampaignMain::GetVisualPostureAndColour", "SeapowerUI.ViewModels.GroupOfUnits::set_UnitColorBrush",
            "SeapowerUI.ViewModels.GroupOfUnits::get_UnitColorBrush", "SeapowerUI.ViewModels.MapDrawingLayer::.ctor()",
            "MapControl.MapTileLayer", "Seapower.SceneEditor.Scheduler",
            "MapControl.MapTerrainBackground::.ctor(SeaPower.LiveMap.MapPalette,SeaPower.LiveMap.MapTerrainEdits)" };
        var sites = new Dictionary<string, int>();
        using (var after = ModuleDefinition.ReadModule(prepared, new ReaderParameters { AssemblyResolver = context.Resolver })) {
            var names = new List<string>();
            names.AddRange(after.GetTypeReferences().Select(t => t.FullName));
            names.AddRange(after.GetMemberReferences().Select(m => m.FullName));
            foreach (var t in Types(after.Types)) foreach (var m in t.Methods.Where(x => x.HasBody)) {
                names.AddRange(m.Body.Variables.Select(v => v.VariableType.FullName));
                foreach (var i in m.Body.Instructions) {
                    if (i.Operand is MemberReference r) names.Add(r.FullName);
                    if (i.Operand is MethodReference c && c.DeclaringType.FullName == "AnchorChain.BetaCompatibilityCalls")
                        sites[c.Name] = sites.TryGetValue(c.Name, out int n) ? n + 1 : 1;
                }
            }
            foreach (var g in gone)
                Check(!names.Any(n => n.Replace(" ", "").Contains(g.Replace(" ", ""))), "The 261123 image no longer names " + g);
        }
        int Site(string name) => sites.TryGetValue(name, out int n) ? n : 0;
        Check(Site("CampaignSideLook") == 8, "Side colour bridged at its 8 inspected sites");
        Check(Site("CampaignGroupBrush") == 2, "Group brush bridged at its 2 inspected sites");
        Check(Site("NewCampaignDrawingLayer") == 1, "Drawing layer bridged at its one site");
        Check(Site("CampaignFlatTileLayer") == 2, "Flat-tile lookup bridged at its 2 sites");
        Check(Site("CampaignGlobeToDispose") == 1, "Globe failure guard at its one site");
        using (var after = ModuleDefinition.ReadModule(prepared, new ReaderParameters { AssemblyResolver = context.Resolver })) {
            var launches = Types(after.Types).SelectMany(t => t.Methods).Where(m => m.HasBody).SelectMany(m => m.Body.Instructions
                .Where(i => i.Operand is MethodReference r && r.DeclaringType.FullName == "SeaPower.FlightDeck" && r.Name == "createLaunchTask")
                .Select(i => (Method: m.DeclaringType.FullName + "::" + m.Name, Arity: ((MethodReference)i.Operand).Parameters.Count))).ToList();
            Check(launches.Count == 1 && launches[0].Method == "DynamicCampaignMod.Game.Battle.BattleSession::LaunchFromDeck" &&
                launches[0].Arity == (arity ? 8 : 7), "The battle AI's deck launch calls the createLaunchTask this game build has (" +
                String.Join(", ", launches.Select(l => l.Method + "/" + l.Arity)) + ")");
        }
        var assembly = Assembly.LoadFile(prepared);
        Check(assembly.GetTypes().Length > 100, "Adapted Dynamic Campaign Mod completes CLR type discovery on 261123");
        Check(BetaAssemblyPolicy.OriginalLocation(assembly) == source, "Campaign original asset provenance retained");
    }

    // The audit the campaign adapter expects for this DCM image on this game
    // build (its own per-image entry, or the common 261123 audit, plus any
    // rule only that build needs).
    static string InspectedCampaignAudit(string source, string nativePath)
    {
        string hash; using (var sha = System.Security.Cryptography.SHA256.Create()) hash = BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(source))).Replace("-", "").ToLowerInvariant();
        object adapter = typeof(BetaAssemblyPolicy).GetMethod("AdapterFor", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] { hash });
        if (adapter == null) return null;
        using var native = ModuleDefinition.ReadModule(nativePath);
        return (string)adapter.GetType().GetMethod("ExpectedAuditOn", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(adapter, new object[] { hash, native });
    }
}
