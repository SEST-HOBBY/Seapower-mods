// MV-22 Deck Operations 1.1.37 (OspreyDeckOps.dll, fcbe4762, Workshop
// 3806466625) on 0.9.3-261130 (d3efd98f). Mod.TriggerEntryPoint looks up five
// patch targets and throws "An MV-22 deck operations patch target was not
// found." when any is missing; its own catch then removes its patches and
// logs "[MV-22 Deck Operations] Patches disabled". Four resolve on 261123.
// The fifth is AccessTools.Method(typeof(Utils), "GetLoadouts",
// new[] { typeof(IniHandler) }), and 261123 has only
// Utils.GetLoadouts(IniHandler ini, [opt] bool addDefault = false), so the
// whole plugin stayed off. This adapter widens that one Type[] to
// (IniHandler, bool). The author's postfix DeckLoadoutsReadyUp(IniHandler __0,
// Dictionary<string, Loadout> __result) binds by index and by result, so it
// fits the 261123 signature unchanged. It sets the MV-22 ready-up times on
// the dictionary GetLoadouts returns, which on 261123 is a fresh copy for
// every call and for either addDefault value, so the hook behaves as written.
// Every other lookup in the image (GetTaxiPath, FindValidRoutes, _startTime,
// getObjectToLaunch, the eleven onEnter phases, OnUpdate, onUpdate,
// AlignAtElevator.IsFinished and stoppingEngines) resolves on 261123 as
// written. SEST's own Cecil code; the image reads no Assembly.Location, so
// its private cache copy is safe.
using System;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace AnchorChain;

public static partial class BetaAssemblyPolicy
{
    internal const string OspreyDeckOpsHash = "fcbe476223a1cc394911f0bd82451da810949f9791b73b2a3f0902641e3e406e";
    internal const string OspreyDeckOpsAudit = "loadouts-lookup=1";

    private static ImageAdapter OspreyDeckOpsAdapter() => new ImageAdapter {
        Name = "OspreyDeckOps", Hashes = new[] { OspreyDeckOpsHash },
        RequireNative = OspreyDeckOpsRequireNative,
        RewriteMethod = OspreyDeckOpsRewrite,
        ExpectedAudit = OspreyDeckOpsAudit,
    };

    private static bool OspreyDeckOpsRewrite(AdapterScope scope, TypeDefinition type, MethodDefinition method)
    {
        var il = method.Body.Instructions;
        var names = il.Where(i => i.OpCode == OpCodes.Ldstr && Equals(i.Operand, "GetLoadouts")).ToList();
        if (names.Count == 0) return false;
        if (type.FullName != "OspreyDeckOps.Mod" || method.Name != "TriggerEntryPoint" || method.IsStatic || method.HasParameters ||
            method.Body.CodeSize != 516 || names.Count != 1)
            throw new InvalidOperationException("Inspected MV-22 Deck Operations loadout lookup changed");
        int at = il.IndexOf(names[0]);
        bool Is(int index, OpCode code) => index >= 0 && index < il.Count && il[index].OpCode == code;
        bool Token(int index, string name) => Is(index, OpCodes.Ldtoken) && (il[index].Operand as TypeReference)?.FullName == name;
        bool TypeOf(int index) => Is(index, OpCodes.Call) && il[index].Operand is MethodReference m &&
            m.Name == "GetTypeFromHandle" && m.DeclaringType.FullName == "System.Type";
        var local = Is(at + 3, OpCodes.Stloc_S) ? il[at + 3].Operand as VariableDefinition : null;
        bool Local(int index, OpCode code) => Is(index, code) && il[index].Operand == local;
        bool lookup = Is(at + 11, OpCodes.Call) && il[at + 11].Operand is MethodReference accessor &&
            accessor.Name == "Method" && accessor.DeclaringType.FullName == "HarmonyLib.AccessTools" &&
            ParameterTypes(accessor, "System.Type", "System.String", "System.Type[]", "System.Type[]");
        if (!Token(at - 2, "SeaPower.Utils") || !TypeOf(at - 1) ||
            !Is(at + 1, OpCodes.Ldc_I4_1) || !Is(at + 2, OpCodes.Newarr) || (il[at + 2].Operand as TypeReference)?.FullName != "System.Type" ||
            local == null || local.Index != 9 || local.VariableType.FullName != "System.Type[]" ||
            !Local(at + 3, OpCodes.Stloc_S) || !Local(at + 4, OpCodes.Ldloc_S) || !Is(at + 5, OpCodes.Ldc_I4_0) ||
            !Token(at + 6, "SeaPower.IniHandler") || !TypeOf(at + 7) || !Is(at + 8, OpCodes.Stelem_Ref) ||
            !Local(at + 9, OpCodes.Ldloc_S) || !Is(at + 10, OpCodes.Ldnull) || !lookup)
            throw new InvalidOperationException("Inspected MV-22 Deck Operations loadout lookup changed");
        // The postfix that goes on this target must still bind by index and result.
        var hook = type.Module.GetType("OspreyDeckOps.Hooks")?.Methods.SingleOrDefault(m => m.Name == "DeckLoadoutsReadyUp");
        if (hook == null || !hook.IsStatic || hook.ReturnType.FullName != "System.Void" ||
            !ParameterTypes(hook, "SeaPower.IniHandler", "System.Collections.Generic.Dictionary`2<System.String,SeaPower.Loadout>") ||
            hook.Parameters[0].Name != "__0" || hook.Parameters[1].Name != "__result")
            throw new InvalidOperationException("Inspected MV-22 Deck Operations loadout hook changed");
        // new Type[] { typeof(IniHandler) } -> new Type[] { typeof(IniHandler), typeof(bool) }
        il[at + 1].OpCode = OpCodes.Ldc_I4_2;
        var p = method.Body.GetILProcessor();
        var previous = il[at + 8];
        foreach (var added in new[] {
            p.Create(OpCodes.Ldloc_S, local), p.Create(OpCodes.Ldc_I4_1),
            p.Create(OpCodes.Ldtoken, scope.Module.TypeSystem.Boolean),
            p.Create(OpCodes.Call, (MethodReference)il[at + 7].Operand), p.Create(OpCodes.Stelem_Ref) }) {
            p.InsertAfter(previous, added); previous = added;
        }
        scope.Count("loadouts-lookup");
        return false;
    }

    // 261123: exactly one Utils.GetLoadouts, public static,
    // Dictionary<string, Loadout> (IniHandler ini, [opt] bool addDefault = false),
    // and the four entry targets the image finds as written, with the
    // parameter and field names its hooks bind by name.
    private static void OspreyDeckOpsRequireNative(ModuleDefinition native)
    {
        CurrentNativeSnapshot(native);
        const string loadoutMap = "System.Collections.Generic.Dictionary`2<System.String,SeaPower.Loadout>";
        var loadouts = native.GetType("SeaPower.Utils").Methods.Where(m => m.Name == "GetLoadouts").ToList();
        if (loadouts.Count != 1 || !loadouts[0].IsStatic || !loadouts[0].IsPublic || loadouts[0].ReturnType.FullName != loadoutMap ||
            !ParameterTypes(loadouts[0], "SeaPower.IniHandler", "System.Boolean") || loadouts[0].Parameters[0].IsOptional ||
            !loadouts[0].Parameters[1].IsOptional || !loadouts[0].Parameters[1].HasConstant || !Equals(loadouts[0].Parameters[1].Constant, false))
            throw new InvalidOperationException("Inspected 261123 Utils.GetLoadouts(IniHandler, [opt] bool = false) changed");
        // The hook writes the MV-22 ready-up times into what GetLoadouts returns.
        // That is a new dictionary of copied loadouts, never the cached one.
        var body = loadouts[0].Body.Instructions;
        var result = body.Count > 1 ? body[body.Count - 2] : null;
        if (result == null || result.OpCode != OpCodes.Ldloc_3 || loadouts[0].Body.Variables[3].VariableType.FullName != loadoutMap ||
            body.Count(i => i.OpCode == OpCodes.Stloc_3) != 1 ||
            body.Count(i => i.OpCode == OpCodes.Newobj && i.Operand is MethodReference c && c.DeclaringType.FullName == "SeaPower.Loadout" &&
                ParameterTypes(c, "SeaPower.Loadout")) != 1)
            throw new InvalidOperationException("Inspected 261123 Utils.GetLoadouts result copy changed");
        var pending = native.GetType("SeaPower.HandlePendingLaunchTask");
        var created = pending?.Methods.Where(m => m.IsConstructor && !m.IsStatic && ParameterTypes(m, "SeaPower.PendingLaunchTask")).ToList();
        var launch = native.GetType("SeaPower.Elevator")?.Methods.Where(m => m.Name == "getLaunchPoint").ToList();
        var wait = native.GetType("SeaPower.TaxiToLaunchPoint")?.Methods.Where(m => m.Name == "TryGetLaunchPoint").ToList();
        var simple = native.GetType("SeaPower.SimpleObjectParameters")?.Methods.Where(m => m.Name == "LoadLoadouts").ToList();
        if (created == null || created.Count != 1 || created[0].Parameters[0].Name != "launchTask" ||
            pending.Fields.SingleOrDefault(f => f.Name == "vehicleType")?.FieldType.FullName != "SeaPower.VehicleType" ||
            launch == null || launch.Count != 1 || !launch[0].HasThis || launch[0].ReturnType.FullName != "SeaPower.LaunchPoint" ||
            !ParameterTypes(launch[0], "SeaPower.VehicleTypeOnBoard", "System.Boolean", "System.Int32") ||
            !launch[0].Parameters.Select(p => p.Name).SequenceEqual(new[] { "vehicle", "allowWaitingLine", "loadoutIndex" }) ||
            wait == null || wait.Count != 1 || !wait[0].HasThis || wait[0].HasParameters ||
            simple == null || simple.Count != 1 || !simple[0].IsStatic || !ParameterTypes(simple[0], "SeaPower.SimpleObjectParameters"))
            throw new InvalidOperationException("Inspected 261123 MV-22 deck operations patch targets changed");
    }
}
