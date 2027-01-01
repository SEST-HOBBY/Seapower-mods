// MNO Loader's own review of author plugins that arrived after R16 (Keel
// only). The R16 fork's tables (integration/beta-anchorchain/source) stay as
// they were reviewed on 0.9.3-261130; what MNO decides about an image first
// seen under Keel lives here, so the fork and its tests do not change.
//
// 16 Dec 2026, Sea Power 0.9.3-261204b (d407c91e), Keel 0.9.0, from the
// 15 Dec PC capture (the same hashes Keel reported in the 16 Dec playtest):
//
//  - Boeing MQ-28A/N Ghost Bat 2.0.3 (Workshop 3855033344, 8e521cb7): ADAPT.
//    Its Guardian break turn calls ObjectBase.LaunchChaff(bool), a signature
//    the 0.9.0 default branch has. 0.9.3 has LaunchChaff(bool message,
//    DecoyBand band = Both) only, so Mono cannot compile
//    MQ28HarmonyPatches.ExecuteActiveGuardianIntercept: the first time an
//    escorting MQ-28 reacts to a missile, its postfix on
//    Aircraft.OnFixedUpdate throws MissingMethodException into
//    GameMain.PerformFixedUpdate, whose unit loop has no guard, so the
//    remaining units skip that physics step (again on every guardian scan).
//    The one call gets the game's own default band (Both), as the game's
//    own chaff key does (InputHandler: LaunchChaff(message: true))
//    (launch-chaff-band). Its one Assembly.Location read, for
//    animations/mq28_visual03_curves.bin beside the DLL, goes through the
//    shared locations rule, so the adapted copy in Keel's cache still finds
//    the Workshop folder.
//  - ADM-160-N MALD-N decoy 2.4.5 (3855256787, 73198a9f): reviewed, runs as
//    published. Its one missing lookup, SensorUtils.CheckVisualIdentification,
//    is null-checked; on 0.9.3 the visual reveal comes through
//    CheckClassificationOrIdentification(distance, thruthDistance), which its
//    IdentifyPrefix already handles. Every other hook resolved and logged
//    ready in the 16 Dec session.
//  - Echidna Data Eggs 0.2.26 and Echidna ECM mast power 0.2.26 (3843495110,
//    144c9b58 and f23da8a0): reviewed, run as published. Both started clean
//    on 16 Dec; Keel finds no missing member. The opt-in free-purchase
//    experiment is hash-gated to another game build and guarded (it unpatches
//    itself), so it stays off here. ECM mast power 0.2.9 (7a50ebd3), the R16
//    pin, is no longer the Workshop image.
//
// Reviewed means the decompiled image was read against 0.9.3-261204b and its
// startup was seen in a Keel log; it does not mean the mod's gameplay was
// tested. A new upload of any of these changes its hash: it then loads as
// published, with MNO's "not reviewed" note, until it is reviewed again.
using System;
using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace AnchorChain;

public static partial class BetaAssemblyPolicy
{
    internal const string MQ28GhostBatHash = "8e521cb7be6a4c958ed975a89b921c056a76d639a2fa7c6305fc92d2ff5e6195";
    internal const string MQ28GhostBatAudit = "launch-chaff-band=1, locations=1";
    private const string MQ28Patches = "MQ28LoyalWingmanAI.MQ28HarmonyPatches";

    // BepInEx images MNO reviewed under Keel, beside the fork's
    // WorkshopBepInPlugins. Same shape and the same metadata check.
    internal static readonly Dictionary<string, WorkshopBepInPlugin> KeelReviewedBepInPlugins = new(StringComparer.Ordinal) {
        [MQ28GhostBatHash] = new() { WorkshopId = "3855033344", File = "MQ28LoyalWingmanAI.dll",
            Guid = "com.seapower.mq28ghostbat.ai", Name = "Boeing MQ-28A/N Ghost Bat Loyal Wingman, Guardian AI & Visual03 Rig",
            Version = "2.0.3", TypeName = "MQ28LoyalWingmanAI.MQ28LoyalWingmanPlugin" },
        ["73198a9f5d4e848d98e55bd23727b9b38aab94c25f26a558ff3a24c9eb458ab5"] = new() { WorkshopId = "3855256787",
            File = "ADM160N_Decoy.dll", Guid = "local.adm160n.decoy", Name = "ADM-160-N MALD-N decoy", Version = "2.4.5",
            TypeName = "Adm160nDecoy" },
        ["144c9b58ca6c274f99fa1860a67ed1bc944cea3fe6c8f4a049c09396a49dae21"] = new() { WorkshopId = "3843495110",
            File = "Echidna.DataEggs.VisualAlpha.dll", Guid = "ran.echidna.dataeggs.visualalpha", Name = "Echidna Data Eggs",
            Version = "0.2.26", TypeName = "Ran.Echidna.VisualAlpha.EchidnaVisualEggs", KeelStarterMarker = true },
        ["f23da8a0ccdbd5ecee1bff0de066a40c61468db44a2efceea8ea5af5096c7734"] = new() { WorkshopId = "3843495110",
            File = "EchidnaRadarPower.dll", Guid = "ran.echidna.radarpower", Name = "Echidna ECM mast power", Version = "0.2.26",
            TypeName = "Ran.Echidna.EchidnaRadarPower", KeelStarterMarker = true },
        // MQ-25A Stingray 1.3.1 (18 Dec 2026): animation, drogue, wheel and
        // RAT controller. Reviewed and run as published: it patches the
        // model hierarchy and the loadout list, and the one member the beta
        // lacks (SupplySystem._activeAerialRefuelReceiver) it looks up and
        // null-checks itself. PC 18 Dec, 0.9.3-261216b: running under Keel.
        ["271d738208dc56275963d216588c2641c6ffa831e7ff2f0600e421e98b78c342"] = new() { WorkshopId = "3851166726",
            File = "MQ25StingrayPlugin.dll", Guid = "com.polarstar.mq25stingray",
            Name = "MQ-25 Stingray Animation, Drogue, Wheel & RAT Controller", Version = "1.3.1",
            TypeName = "MQ25StingrayPlugin.MQ25StingrayBepInPlugin" },
    };

    // The fork's pins first (they were reviewed first), then MNO's own.
    internal static WorkshopBepInPlugin MnoBepInFor(string hash) =>
        WorkshopBepInFor(hash) ?? (hash != null && KeelReviewedBepInPlugins.TryGetValue(hash, out var pin) ? pin : null);

    private static ImageAdapter MQ28GhostBatAdapter() => new ImageAdapter {
        Name = "MQ28GhostBat", Hashes = new[] { MQ28GhostBatHash },
        RequireNative = MQ28GhostBatRequireNative,
        RewriteCall = MQ28GhostBatRewriteCall,
        ExpectedAudit = MQ28GhostBatAudit,
    };

    private static void MQ28GhostBatRequireNative(ModuleDefinition native)
    {
        CurrentNativeSnapshot(native);
        var band = native.GetType("SeaPower.DecoyBand");
        var both = band?.Fields.SingleOrDefault(f => f.Name == "Both");
        var launches = native.GetType("SeaPower.ObjectBase")?.Methods.Where(m => m.Name == "LaunchChaff").ToList();
        var launch = launches?.Count == 1 ? launches[0] : null;
        if (band == null || !band.IsEnum || both == null || !both.HasConstant || !Equals(both.Constant, 2) || launch == null ||
            !launch.IsPublic || launch.IsStatic || launch.ReturnType.FullName != "System.Void" ||
            !ParameterTypes(launch, "System.Boolean", "SeaPower.DecoyBand") ||
            !launch.Parameters[1].IsOptional || !launch.Parameters[1].HasConstant || !Equals(launch.Parameters[1].Constant, 2))
            throw new InvalidOperationException("Inspected 261204b SeaPower.ObjectBase::LaunchChaff(bool, DecoyBand = Both) contract changed");
    }

    private static bool MQ28GhostBatRewriteCall(AdapterScope scope, TypeDefinition type, MethodDefinition method, Instruction instruction, MethodReference call)
    {
        if (call.DeclaringType.FullName != "SeaPower.ObjectBase" || call.Name != "LaunchChaff") return false;
        // The 16 Dec image has one call, in the Guardian break turn, as
        // callvirt LaunchChaff(false) on the MQ-28 itself.
        if (type.FullName != MQ28Patches || method.Name != "ExecuteActiveGuardianIntercept" || !call.HasThis ||
            call.ReturnType.FullName != "System.Void" || !ParameterTypes(call, "System.Boolean") ||
            instruction.OpCode != OpCodes.Callvirt || instruction.Previous?.OpCode != OpCodes.Ldc_I4_0)
            throw new InvalidOperationException("Uninspected MQ-28 chaff call in " + type.FullName + "::" + method.Name);
        AppendDefaults(scope.Module, scope.Native, method, instruction, call, "launch-chaff-band");
        scope.Count("launch-chaff-band");
        return true;
    }

    // For the tests and the claims: MNO's own Keel-only additions.
    internal static string[] KeelOnlyAdapterNames() => new[] { "MQ28GhostBat", "ClmBeta", "ClmSelector", "GhostSharkEditor", "JmsdfLaunch", "JmsdfSonar",
        "ControlsSettings", "Unrep", "AlpineGameList", "AlpineGameContract", "Construction", "RocArmedForces",
        "PlanAcBombPhysics", "PlanAcGroundModule", "PlanAcModernSensors", "PlanAcSubAmmunition" };
}
