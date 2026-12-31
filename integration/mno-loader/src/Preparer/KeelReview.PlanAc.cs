// PLA & PLAN & PLAAF AC expansion pack (Workshop 3789188689, misaka; files of
// the 30 Dec 2026 update, read from the PC that day) on the beta
// 0.9.3-261216 (adc9a567).
//
// The pack ships eight Anchor Chain plugins. Its author builds them for the
// default branch (0.9.3-261116, 5e9d1a19) and said on 31 Dec 2026 that the
// pack does not follow the beta. On 261116 every game member the eight name is
// there. On the beta four of them name a member the game has since re-signed:
//
//  - Mod Bomb Physics (ModBombPhysicsMod.dll, db8067c6): the flight model that
//    turns the pack's glide bombs (JDAM, JSOW, SDB and the Chinese glide
//    bombs, which the pack's data files make Type=Bomb) into gliding weapons
//    with a launch envelope. Three of its hooks meet two changed signatures:
//      ObjectBase.GetMaxEngagementRanges(ObjectBase, Ammunition, bool, bool,
//      bool, Vector3?) has a seventh parameter, bool rangeOnly = false. The
//      plugin calls the six-parameter form in its WeaponSystemHardpoint
//      .CheckMaxRange prefix, so Mono cannot compile that prefix and every
//      range check of every hardpoint weapon would throw (MNO's Runtime
//      takes the prefix off at mission load for that reason, BrokenPatches,
//      1.2.19); and it looks the method up by the six-type list for its
//      postfix, gets null, and the postfix that gives the glide bombs their
//      range is not installed.
//      WeaponEntry.GetSalvoCommands(ObjectBase, AmmunitionParameters,
//      ReactiveProperty<string>, bool) has a fifth parameter,
//      List<(ContextMenuItem Item, int Index)> launchSpeedLabels = null. The
//      plugin looks it up by the four-type list, gets null, and its salvo
//      menu for the glide bombs is not installed.
//    So on the beta the bombs fly by the plugin's model but are offered and
//    released by the game's plain bomb rules.
//  - Sub Ammunition (SubAmmunitionMod.dll, 11db359c): weapons that carry and
//    release other weapons. It looks GetSalvoCommands up by the same
//    four-type list for a postfix that adds a carrier's own entries to the
//    weapon menu (search depth for a carried torpedo, sonobuoy mode); on the
//    beta that postfix is not installed. Its 23 declared hooks and its other
//    lookups find their game methods there.
//  - Modern Sensors (ModernSensorsMod.dll, fb54c93e): among its parts are the
//    decoy extras, a decoy round that carries its own sensors and model. It
//    builds them when the round is made and switches them on in a postfix of
//    ChaffCloud.launchChaffEffect(WeaponSystemChaff, GameObject, GameObject),
//    which has a fourth parameter on the beta, int cartridges = 1. The
//    three-type lookup gets null, the plugin logs that the feature is off,
//    and a launched decoy keeps its model hidden and its sensors off. Its
//    other six hooks (seeker and radar LPI, missile warning and its map
//    mark, the decoy's making and its frame update) find their game methods
//    on the beta as they are.
//  - Ground Module Target (GroundModuleTargetMod.dll, b4fc72ba): the player
//    picks one module of a land target. Its clean-up reads AI._objectToDestroy
//    as a field; the beta has it as a property. Mono cannot compile
//    GmtForcedTargets.IsTrackedByPlayerAttack, the plugin's own try/catch
//    takes the exception as "this pick is over", and a module pick is dropped
//    at the next clean-up, half a second after it was made. Radar picks for
//    anti-radiation missiles do not reach that method and work.
//
// The fix writes what a build against the beta writes, and nothing else:
//
//  - the one call gets the game's own default for the new parameter
//    (rangeOnly: false, the full answer the six-parameter form gave;
//    engagement-ranges);
//  - each of the four lookups gets the new parameter's type at the end of its
//    list (engagement-ranges-lookup, salvo-menu-lookup in two plugins,
//    chaff-launch-lookup). The hooks behind them name only __instance,
//    __result and the parameters targetObject, ammo, bearingFirePos, obj, ap,
//    modeProperty and isWaypointEdit, which have the same names, places and
//    types on the beta; the checks below assert them. The bomb physics'
//    salvo prefix answers for the pack's own bombs only and returns its own
//    menu; the list the beta added is filled for torpedo speed entries alone,
//    and the game's own bomb menu leaves it empty too;
//  - the one field read becomes a call of the property's getter
//    (attack-property), the same rewrite the Dynamic Campaign Mod gets.
//
// The four plugins read their own folder through Assembly.Location (the
// feature switches' fallback path, the texts and the log beside the DLL); the
// shared locations rule keeps that pointing at the Workshop folder.
//
// The other four plugins of the pack (PlanAcManagerMod, KinematicRangeUncap,
// SecondThrustMod, WobbleStageControl) name no member the beta lacks, and
// every game member they hook or look up by name is there with the same
// signature as on 261116; MNO does not claim them and they load as published.
// Every other hook and lookup of the four plugins here is unchanged for the
// same reason. (31 Dec 2026: every string the eight images hold was compared
// with the members whose signature differs between the two game builds.)
//
// Each hash is pinned, and the adapters run only on a game build
// data/game-builds.json lists whose shapes the checks below accept. On the
// default branch, on any other build and after any new upload of the pack the
// plugins load as their author published them. Nothing here has run in the
// game.
using System;
using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace AnchorChain;

public static partial class BetaAssemblyPolicy
{
    internal const string PlanAcBombPhysicsHash = "db8067c6aeab71c9d7aff35dd389a3bcbffb19564a1718c64e078dd38af02961";
    internal const string PlanAcGroundModuleHash = "b4fc72baf225441f2ed0c777eb069896990f117f48fea2d455a660b7f7e0b68f";
    internal const string PlanAcModernSensorsHash = "fb54c93ecdfb02669505ddaea0605ada96501adbf732125778475fcaa9fd84bb";
    internal const string PlanAcSubAmmunitionHash = "11db359c9131cf63150756428d5650a8b6948c0c23122fd5d52c91e388d185ed";
    internal const string PlanAcBombPhysicsAudit = "engagement-ranges=1, engagement-ranges-lookup=1, locations=2, salvo-menu-lookup=1";
    internal const string PlanAcGroundModuleAudit = "attack-property=1, locations=2";
    internal const string PlanAcModernSensorsAudit = "chaff-launch-lookup=1, locations=2";
    internal const string PlanAcSubAmmunitionAudit = "locations=2, salvo-menu-lookup=1";

    private const string PlanAcBombPatches = "ModBombPhysicsMod.";
    private const string PlanAcEngagementRange = "SeaPower.ObjectBase/EngagementRange";
    private const string PlanAcSalvoMenu = "TrulyObservableCollection`1<SeapowerUI.ViewModels.ContextMenuItem>";
    private const string PlanAcSpeedLabels = "System.Collections.Generic.List`1<System.ValueTuple`2<SeapowerUI.ViewModels.ContextMenuItem,System.Int32>>";
    private static readonly string[] PlanAcRangesLookup = { "SeaPower.ObjectBase", "SeaPower.Ammunition", "System.Boolean", "System.Boolean",
        "System.Boolean", "System.Nullable`1<UnityEngine.Vector3>" };
    private static readonly string[] PlanAcSalvoLookup = { "SeaPower.ObjectBase", "SeaPower.AmmunitionParameters",
        "UniRx.ReactiveProperty`1<System.String>", "System.Boolean" };
    private static readonly string[] PlanAcChaffLookup = { "SeaPower.WeaponSystemChaff", "UnityEngine.GameObject", "UnityEngine.GameObject" };

    private static ImageAdapter PlanAcBombPhysicsAdapter() => new ImageAdapter {
        Name = "PlanAcBombPhysics", Hashes = new[] { PlanAcBombPhysicsHash },
        RequireNative = native => { PlanAcRangesNative(native); PlanAcSalvoNative(native); },
        RewriteMethod = PlanAcBombPhysicsRewrite,
        RewriteCall = PlanAcBombPhysicsRewriteCall,
        ExpectedAudit = PlanAcBombPhysicsAudit,
    };

    private static ImageAdapter PlanAcGroundModuleAdapter() => new ImageAdapter {
        Name = "PlanAcGroundModule", Hashes = new[] { PlanAcGroundModuleHash },
        RequireNative = native => PlanAcAttackNative(native),
        RewriteMethod = PlanAcGroundModuleRewrite,
        ExpectedAudit = PlanAcGroundModuleAudit,
    };

    private static ImageAdapter PlanAcModernSensorsAdapter() => new ImageAdapter {
        Name = "PlanAcModernSensors", Hashes = new[] { PlanAcModernSensorsHash },
        RequireNative = native => PlanAcChaffNative(native),
        RewriteMethod = PlanAcModernSensorsRewrite,
        ExpectedAudit = PlanAcModernSensorsAudit,
    };

    private static ImageAdapter PlanAcSubAmmunitionAdapter() => new ImageAdapter {
        Name = "PlanAcSubAmmunition", Hashes = new[] { PlanAcSubAmmunitionHash },
        RequireNative = native => PlanAcSalvoNative(native),
        RewriteMethod = PlanAcSubAmmunitionRewrite,
        ExpectedAudit = PlanAcSubAmmunitionAudit,
    };

    // One GetMaxEngagementRanges, the six parameters the plugin knows under
    // the names its postfix binds, then bool rangeOnly = false.
    internal static MethodDefinition PlanAcRangesNative(ModuleDefinition native)
    {
        CurrentNativeSnapshot(native);
        var found = native.GetType("SeaPower.ObjectBase")?.Methods.Where(m => m.Name == "GetMaxEngagementRanges").ToList();
        var m = found?.Count == 1 ? found[0] : null;
        if (m == null || m.IsStatic || !m.IsPublic || m.ReturnType.FullName != PlanAcEngagementRange ||
            !ParameterTypes(m, PlanAcRangesLookup.Concat(new[] { "System.Boolean" }).ToArray()) ||
            m.Parameters[0].Name != "targetObject" || m.Parameters[1].Name != "ammo" || m.Parameters[5].Name != "bearingFirePos" ||
            m.Parameters[6].Name != "rangeOnly" || !m.Parameters[6].IsOptional || !m.Parameters[6].HasConstant || !Equals(m.Parameters[6].Constant, false))
            throw new InvalidOperationException("Inspected 261216 ObjectBase.GetMaxEngagementRanges(..., bool rangeOnly = false) contract changed");
        return m;
    }

    // One static GetSalvoCommands, the four parameters the plugins know under
    // the names their hooks bind, then the optional list of speed entries.
    internal static MethodDefinition PlanAcSalvoNative(ModuleDefinition native)
    {
        CurrentNativeSnapshot(native);
        var found = native.GetType("SeapowerUI.ViewModels.WeaponEntry")?.Methods.Where(m => m.Name == "GetSalvoCommands" && m.IsStatic).ToList();
        var m = found?.Count == 1 ? found[0] : null;
        if (m == null || m.ReturnType.FullName != PlanAcSalvoMenu || !ParameterTypes(m, PlanAcSalvoLookup.Concat(new[] { PlanAcSpeedLabels }).ToArray()) ||
            m.Parameters[0].Name != "obj" || m.Parameters[1].Name != "ap" || m.Parameters[2].Name != "modeProperty" || m.Parameters[3].Name != "isWaypointEdit" ||
            m.Parameters[4].Name != "launchSpeedLabels" || !m.Parameters[4].IsOptional || !m.Parameters[4].HasConstant || m.Parameters[4].Constant != null)
            throw new InvalidOperationException("Inspected 261216 WeaponEntry.GetSalvoCommands(..., launchSpeedLabels = null) contract changed");
        return m;
    }

    // AI._objectToDestroy is a public property of the same type and no longer
    // a field; _objectToAttack, read beside it, is still a field.
    internal static MethodDefinition PlanAcAttackNative(ModuleDefinition native)
    {
        CurrentNativeSnapshot(native);
        var ai = native.GetType("SeaPower.AI");
        var found = ai?.Methods.Where(m => m.Name == "get__objectToDestroy").ToList();
        var m = found?.Count == 1 ? found[0] : null;
        if (m == null || m.IsStatic || !m.IsPublic || m.Parameters.Count != 0 || m.ReturnType.FullName != "SeaPower.ObjectBase" ||
            ai.Fields.Any(f => f.Name == "_objectToDestroy") ||
            !ai.Fields.Any(f => f.Name == "_objectToAttack" && f.IsPublic && !f.IsStatic && f.FieldType.FullName == "SeaPower.ObjectBase"))
            throw new InvalidOperationException("Inspected 261216 AI._objectToDestroy property contract changed");
        return m;
    }

    // One launchChaffEffect, the three parameters the plugin knows, then
    // int cartridges = 1. Its postfix names only __instance.
    internal static MethodDefinition PlanAcChaffNative(ModuleDefinition native)
    {
        CurrentNativeSnapshot(native);
        var found = native.GetType("SeaPower.ChaffCloud")?.Methods.Where(m => m.Name == "launchChaffEffect").ToList();
        var m = found?.Count == 1 ? found[0] : null;
        if (m == null || m.IsStatic || m.ReturnType.FullName != "System.Void" ||
            !ParameterTypes(m, PlanAcChaffLookup.Concat(new[] { "System.Int32" }).ToArray()) ||
            m.Parameters[3].Name != "cartridges" || !m.Parameters[3].IsOptional || !m.Parameters[3].HasConstant || !Equals(m.Parameters[3].Constant, 1))
            throw new InvalidOperationException("Inspected 261216 ChaffCloud.launchChaffEffect(..., int cartridges = 1) contract changed");
        return m;
    }

    private static bool PlanAcBombPhysicsRewrite(AdapterScope scope, TypeDefinition type, MethodDefinition method)
    {
        if (method.Name != "TargetMethod") return false;
        if (type.FullName == PlanAcBombPatches + "Patch_GetMaxEngagementRanges") {
            ExtendInlineTypeLookup(method, "GetMaxEngagementRanges", PlanAcRangesLookup, scope.Module.TypeSystem.Boolean);
            scope.Count("engagement-ranges-lookup");
        }
        else if (type.FullName == PlanAcBombPatches + "Patch_WeaponEntrySalvoCommands") {
            var added = PlanAcSalvoNative(scope.Native).Parameters[4].ParameterType;
            ExtendInlineTypeLookup(method, "GetSalvoCommands", PlanAcSalvoLookup, scope.Module.ImportReference(added));
            scope.Count("salvo-menu-lookup");
        }
        return false;
    }

    private static bool PlanAcBombPhysicsRewriteCall(AdapterScope scope, TypeDefinition type, MethodDefinition method, Instruction instruction, MethodReference call)
    {
        if (call.DeclaringType.FullName != "SeaPower.ObjectBase" || call.Name != "GetMaxEngagementRanges") return false;
        // The 30 Dec image has one call, in the launch range check of a
        // hardpoint, as callvirt on the carrying unit with all six arguments.
        if (type.FullName != PlanAcBombPatches + "Patch_HardpointCheckMaxRange" || method.Name != "Prefix" || !call.HasThis ||
            call.ReturnType.FullName != PlanAcEngagementRange || !ParameterTypes(call, PlanAcRangesLookup) || instruction.OpCode != OpCodes.Callvirt)
            throw new InvalidOperationException("Uninspected engagement range call in " + type.FullName + "::" + method.Name);
        AppendDefaults(scope.Module, scope.Native, method, instruction, call, "engagement-ranges");
        scope.Count("engagement-ranges");
        return true;
    }

    private static bool PlanAcModernSensorsRewrite(AdapterScope scope, TypeDefinition type, MethodDefinition method)
    {
        // The 30 Dec image installs its hooks in one method, each by a lookup.
        if (type.FullName != "ModernSensorsMod.Patches" || method.Name != "Apply") return false;
        ExtendInlineTypeLookup(method, "launchChaffEffect", PlanAcChaffLookup, scope.Module.TypeSystem.Int32);
        scope.Count("chaff-launch-lookup");
        return false;
    }

    private static bool PlanAcSubAmmunitionRewrite(AdapterScope scope, TypeDefinition type, MethodDefinition method)
    {
        // The 30 Dec image installs its looked-up hooks in one method.
        if (type.FullName != "SubAmmunitionMod.SubAmmunitionPatches" || method.Name != "Apply") return false;
        var added = PlanAcSalvoNative(scope.Native).Parameters[4].ParameterType;
        ExtendInlineTypeLookup(method, "GetSalvoCommands", PlanAcSalvoLookup, scope.Module.ImportReference(added));
        scope.Count("salvo-menu-lookup");
        return false;
    }

    private static bool PlanAcGroundModuleRewrite(AdapterScope scope, TypeDefinition type, MethodDefinition method)
    {
        foreach (var i in method.Body.Instructions) {
            if (i.Operand is not FieldReference field || field.DeclaringType.FullName != "SeaPower.AI" || field.Name != "_objectToDestroy") continue;
            // The 30 Dec image reads it once, to ask whether a unit is still
            // told to destroy the picked target.
            if (type.FullName != "GroundModuleTargetMod.GmtForcedTargets" || method.Name != "IsTrackedByPlayerAttack" ||
                i.OpCode != OpCodes.Ldfld || field.FieldType.FullName != "SeaPower.ObjectBase")
                throw new InvalidOperationException("Uninspected use of AI._objectToDestroy in " + type.FullName + "::" + method.Name);
            i.OpCode = OpCodes.Callvirt;
            i.Operand = scope.Module.ImportReference(PlanAcAttackNative(scope.Native));
            scope.Count("attack-property");
        }
        return false;
    }

    // name, then new Type[] { typeof(known)... } built on the stack (dup,
    // index, ldtoken, GetTypeFromHandle, stelem.ref for each), then null for
    // the generic arguments and AccessTools.Method(Type, string, Type[],
    // Type[]): the array gets one more element, typeof(added), after the
    // known ones. (KeelReview.Jmsdf.cs does the same for an array kept in a
    // local.)
    private static void ExtendInlineTypeLookup(MethodDefinition method, string name, string[] known, TypeReference added)
    {
        Exception Changed() => new InvalidOperationException("Uninspected lookup of " + name + " in " + method.FullName);
        var body = method.Body;
        var names = body.Instructions.Where(i => i.OpCode == OpCodes.Ldstr && Equals(i.Operand, name)).ToList();
        if (names.Count != 1) throw Changed();
        var size = names[0].Next;
        var array = size?.Next;
        if (SmallInt(size) != known.Length || array?.OpCode != OpCodes.Newarr || ((TypeReference)array.Operand).FullName != "System.Type") throw Changed();
        var list = new List<Instruction> { size, array };
        Instruction at = array;
        MethodReference of = null;
        for (int n = 0; n < known.Length; n++) {
            var keep = at.Next; var index = keep?.Next; var token = index?.Next; var handle = token?.Next; var put = handle?.Next;
            if (keep?.OpCode != OpCodes.Dup || SmallInt(index) != n || token?.OpCode != OpCodes.Ldtoken ||
                (token.Operand as TypeReference)?.FullName != known[n] || handle?.OpCode != OpCodes.Call ||
                (handle.Operand as MethodReference)?.Name != "GetTypeFromHandle" || put?.OpCode != OpCodes.Stelem_Ref) throw Changed();
            list.AddRange(new[] { keep, index, token, handle, put });
            of = (MethodReference)handle.Operand; at = put;
        }
        // The finished array goes straight to the lookup.
        var none = at.Next;
        if (none?.OpCode != OpCodes.Ldnull || none.Next?.OpCode != OpCodes.Call || none.Next.Operand is not MethodReference lookup ||
            lookup.DeclaringType.FullName != "HarmonyLib.AccessTools" || lookup.Name != "Method" ||
            !ParameterTypes(lookup, "System.Type", "System.String", "System.Type[]", "System.Type[]")) throw Changed();
        list.Add(none);
        // Nothing jumps into the middle of the list, and no try or handler
        // begins or ends there.
        if (body.Instructions.Any(i => i.Operand is Instruction target && list.Contains(target) ||
            i.Operand is Instruction[] targets && targets.Any(list.Contains)) ||
            body.ExceptionHandlers.Any(h => new[] { h.TryStart, h.TryEnd, h.HandlerStart, h.HandlerEnd, h.FilterStart }.Any(list.Contains))) throw Changed();
        var il = body.GetILProcessor();
        size.OpCode = OpCodes.Ldc_I4; size.Operand = known.Length + 1;
        foreach (var extra in new[] { il.Create(OpCodes.Dup), il.Create(OpCodes.Ldc_I4, known.Length), il.Create(OpCodes.Ldtoken, added),
            il.Create(OpCodes.Call, of), il.Create(OpCodes.Stelem_Ref) }) { il.InsertAfter(at, extra); at = extra; }
    }
}
