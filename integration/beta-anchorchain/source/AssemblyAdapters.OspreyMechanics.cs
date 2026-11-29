// Osprey Mechanics 1.1.46 (OspreyMechanics.dll, 7761f0a9, Workshop
// 3806466625) on 0.9.3-261123 (ea653e49). Two changes. Its hover flight replaces
// FixedWingFlightPhysics' step while the rotors are vertical and burns fuel
// once per sub-step with Aircraft.UpdateFuelConsumption(distance), where
// distance = Mathf.Max(speed, 48.872334) * step. 261123 has no
// distance-based burn: UpdateFuelConsumption() only refreshes the readout,
// and the native fixed-wing step burns through
// AircraftPerformance.FuelFlow, BurnFuelAtRate and
// UpdateFuelConsumptionThrottled. The one call site, in
// OspreyRig.HoverFlight::Physics, now also passes the sub-step length and the
// physics component to BetaCompatibilityCalls.OspreyHoverFuel, which burns the
// way FixedWingFlightPhysics.FixedUpdateBody does at the author's floored
// hover speed.
// The second change is one lookup. HoverFlight.Install asks for
// AccessTools.Method(typeof(FixedWingFlightPhysics), "GetMaxClimbPitch",
// new[] { typeof(float), typeof(bool) }) and throws MissingMethodException
// when it gets null; TriggerEntryPoint's catch then calls UnpatchSelf, so the
// whole plugin was off in game. 261123 has only GetMaxClimbPitch(float
// speedTradeSecs, [opt] bool applyClimbRateCap = true, [opt] float throttle =
// 1, [opt] float tradeTo = -1). This adapter widens that one Type[] to
// (float, bool, float, float). The author's prefix CruiseClimbLimit(__instance,
// ref float speedTradeSecs, bool applyClimbRateCap) and postfix
// CruiseClimbComputed(__instance, float speedTradeSecs, bool applyClimbRateCap,
// float __result) bind by those two names, which 261123 keeps, so they fit
// unchanged: for an eligible MV-22 the prefix still caps the speed-trade time
// at 30 s whenever the game asks with the climb-rate cap on, which on 261123
// is GetDesiredPitch's out-of-combat cruise climb (180 s, cap on). Every other
// lookup Install and the three installers after it make (DippingSonar,
// RearRampStores, LogisticsLoadouts) resolves on 261123 as written.
// Osprey Deck Ops (fcbe4762, same item) has its own adapter,
// AssemblyAdapters.OspreyDeckOps.cs; once this adapter pins its library,
// HeldDependency no longer holds it.
using System;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace AnchorChain;

public static partial class BetaAssemblyPolicy
{
    internal const string OspreyMechanicsHash = "7761f0a92dba79076da23663fcf546590851e0ee826b1488e00cd77d83bb494e";
    internal const string OspreyMechanicsAudit = "climb-pitch=1, hover-fuel=1";

    private static ImageAdapter OspreyMechanicsAdapter() => new ImageAdapter {
        Name = "OspreyMechanics", Hashes = new[] { OspreyMechanicsHash },
        RequireNative = OspreyMechanicsRequireNative,
        RewriteMethod = OspreyMechanicsRewrite,
        RewriteCall = OspreyMechanicsCall,
        ExpectedAudit = OspreyMechanicsAudit,
    };

    private static void OspreyMechanicsRequireNative(ModuleDefinition native)
    {
        CurrentNativeSnapshot(native);
        var aircraft = native.GetType("SeaPower.Aircraft");
        var physics = native.GetType("SeaPower.FixedWingFlightPhysics");
        var motion = native.GetType("SeaPower.MotionController");
        var burn = aircraft?.Methods.Where(m => m.Name == "BurnFuelAtRate").ToList();
        var throttled = aircraft?.Methods.Where(m => m.Name == "UpdateFuelConsumptionThrottled").ToList();
        var flow = native.GetType("SeaPower.AircraftPerformance")?.Methods.Where(m => m.Name == "FuelFlow").ToList();
        var position = motion?.Methods.Where(m => m.Name == "get_Position").ToList();
        var body = physics?.Methods.SingleOrDefault(m => m.Name == "FixedUpdateBody" && m.HasThis && !m.HasParameters);
        bool Calls(Instruction i, string owner, string name) => i.Operand is MethodReference c && c.DeclaringType.FullName == owner && c.Name == name;
        if (aircraft == null || physics == null || motion == null || physics.BaseType?.FullName != motion.FullName ||
            burn.Count != 1 || !burn[0].IsPublic || !burn[0].HasThis || burn[0].ReturnType.FullName != "System.Void" ||
            !ParameterTypes(burn[0], "System.Single", "System.Single") ||
            // The bridge scales the rate by step/fixedDeltaTime because the native burn is rate * fixedDeltaTime.
            burn[0].Body.Instructions.Count(i => Calls(i, "SeaPower.GameTime", "get_fixedDeltaTime")) != 1 ||
            burn[0].Body.Instructions.Count(i => Calls(i, "SeaPower.ObjectBase", "BurnFuel")) != 1 ||
            throttled.Count != 1 || !throttled[0].IsPublic || !throttled[0].HasThis || throttled[0].HasParameters ||
            aircraft.Methods.Any(m => m.Name == "UpdateFuelConsumption" && m.HasParameters) ||
            flow.Count != 1 || !flow[0].IsPublic || !flow[0].IsStatic || flow[0].ReturnType.FullName != "System.Single" ||
            !ParameterTypes(flow[0], "SeaPower.AircraftPerfData&", "System.Single", "System.Single", "System.Single") ||
            physics.Fields.SingleOrDefault(f => f.Name == "_perf")?.FieldType.FullName != "SeaPower.AircraftPerfData" ||
            physics.Fields.SingleOrDefault(f => f.Name == "_physThrust")?.FieldType.FullName != "System.Single" ||
            position.Count != 1 || !position[0].IsFamily || !position[0].HasThis || position[0].ReturnType.FullName != "UnityEngine.Vector3" ||
            body == null)
            throw new InvalidOperationException("Inspected 261123 aircraft fuel burn contract changed");
        // The native fixed-wing step: altitude = Position.y * 67.2000656, then
        // FuelFlow(ref _perf, Velocity, altitude, _physThrust), BurnFuelAtRate(rate,
        // Velocity), UpdateFuelConsumptionThrottled(), only while fuel is above 0.
        var il = body.Body.Instructions;
        int Index(Func<Instruction, bool> match) { var found = il.FirstOrDefault(match); return found == null ? -1 : il.IndexOf(found); }
        int scale = Index(i => i.OpCode == OpCodes.Ldc_R4 && Equals(i.Operand, 67.2000656f));
        int mass = Index(i => i.OpCode == OpCodes.Ldfld && i.Operand is FieldReference f && f.Name == "_currentFuelMass");
        int fuel = Index(i => Calls(i, "SeaPower.AircraftPerformance", "FuelFlow"));
        int rate = Index(i => Calls(i, "SeaPower.Aircraft", "BurnFuelAtRate"));
        int refresh = Index(i => Calls(i, "SeaPower.Aircraft", "UpdateFuelConsumptionThrottled"));
        if (body.Body.CodeSize != 845 || scale < 0 || !(scale < mass && mass < fuel && fuel < rate && rate < refresh) ||
            il[fuel - 1].OpCode != OpCodes.Ldfld || (il[fuel - 1].Operand as FieldReference)?.Name != "_physThrust" ||
            il.Count(i => Calls(i, "SeaPower.AircraftPerformance", "FuelFlow")) != 1)
            throw new InvalidOperationException("Inspected 261123 fixed-wing fuel step changed");
        // 261123: exactly one GetMaxClimbPitch, public instance, float (float
        // speedTradeSecs, [opt] bool applyClimbRateCap = true, [opt] float
        // throttle = 1, [opt] float tradeTo = -1). The author's hooks bind the
        // first two by name.
        var climb = physics.Methods.Where(m => m.Name == "GetMaxClimbPitch").ToList();
        if (climb.Count != 1 || !climb[0].IsPublic || !climb[0].HasThis || climb[0].ReturnType.FullName != "System.Single" ||
            !ParameterTypes(climb[0], "System.Single", "System.Boolean", "System.Single", "System.Single") ||
            !climb[0].Parameters.Select(p => p.Name).SequenceEqual(new[] { "speedTradeSecs", "applyClimbRateCap", "throttle", "tradeTo" }) ||
            climb[0].Parameters[0].IsOptional || !climb[0].Parameters.Skip(1).All(p => p.IsOptional && p.HasConstant) ||
            !Equals(climb[0].Parameters[1].Constant, true) || !Equals(climb[0].Parameters[2].Constant, 1f) || !Equals(climb[0].Parameters[3].Constant, -1f))
            throw new InvalidOperationException("Inspected 261123 FixedWingFlightPhysics.GetMaxClimbPitch(float, [opt] bool, [opt] float, [opt] float) changed");
        // The cruise climb the author's 30 s cap is for: GetDesiredPitch asks
        // once with 180 s and the climb-rate cap on; its other two calls, and
        // the game's other callers, pass the cap off and the hooks leave them.
        var desired = physics.Methods.SingleOrDefault(m => m.Name == "GetDesiredPitch" && m.HasThis && !m.HasParameters);
        var asks = desired?.Body.Instructions.Where(i => Calls(i, "SeaPower.FixedWingFlightPhysics", "GetMaxClimbPitch")).ToList();
        var capped = desired?.Body.Instructions.Where(i => i.OpCode == OpCodes.Ldc_R4 && Equals(i.Operand, 180f) && i.Next?.OpCode == OpCodes.Ldc_I4_1).ToList();
        if (desired == null || asks.Count != 3 || capped.Count != 1 || capped[0].Offset > asks[0].Offset ||
            asks.Skip(1).Any(i => i.Previous?.Previous?.Previous?.OpCode != OpCodes.Ldc_I4_0))
            throw new InvalidOperationException("Inspected 261123 cruise climb pitch request changed");
    }

    private static bool OspreyMechanicsRewrite(AdapterScope scope, TypeDefinition type, MethodDefinition method)
    {
        var il = method.Body.Instructions;
        var names = il.Where(i => i.OpCode == OpCodes.Ldstr && Equals(i.Operand, "GetMaxClimbPitch")).ToList();
        if (names.Count == 0) return false;
        if (type.FullName != "OspreyRig.HoverFlight" || method.Name != "Install" || !method.IsStatic ||
            !ParameterTypes(method, "HarmonyLib.Harmony") || method.Body.CodeSize != 431 || names.Count != 1)
            throw new InvalidOperationException("Inspected Osprey Mechanics climb pitch lookup changed");
        int at = il.IndexOf(names[0]);
        bool Is(int index, OpCode code) => index >= 0 && index < il.Count && il[index].OpCode == code;
        bool Token(int index, string name) => Is(index, OpCodes.Ldtoken) && (il[index].Operand as TypeReference)?.FullName == name;
        bool TypeOf(int index) => Is(index, OpCodes.Call) && il[index].Operand is MethodReference m &&
            m.Name == "GetTypeFromHandle" && m.DeclaringType.FullName == "System.Type";
        bool lookup = Is(at + 16, OpCodes.Call) && il[at + 16].Operand is MethodReference accessor &&
            accessor.Name == "Method" && accessor.DeclaringType.FullName == "HarmonyLib.AccessTools" &&
            ParameterTypes(accessor, "System.Type", "System.String", "System.Type[]", "System.Type[]");
        if (!Token(at - 2, "SeaPower.FixedWingFlightPhysics") || !TypeOf(at - 1) ||
            !Is(at + 1, OpCodes.Ldc_I4_2) || !Is(at + 2, OpCodes.Newarr) || (il[at + 2].Operand as TypeReference)?.FullName != "System.Type" ||
            method.Body.Variables.Count != 3 || method.Body.Variables[2].VariableType.FullName != "System.Type[]" ||
            !Is(at + 3, OpCodes.Stloc_2) || !Is(at + 4, OpCodes.Ldloc_2) || !Is(at + 5, OpCodes.Ldc_I4_0) ||
            !Token(at + 6, "System.Single") || !TypeOf(at + 7) || !Is(at + 8, OpCodes.Stelem_Ref) ||
            !Is(at + 9, OpCodes.Ldloc_2) || !Is(at + 10, OpCodes.Ldc_I4_1) ||
            !Token(at + 11, "System.Boolean") || !TypeOf(at + 12) || !Is(at + 13, OpCodes.Stelem_Ref) ||
            !Is(at + 14, OpCodes.Ldloc_2) || !Is(at + 15, OpCodes.Ldnull) || !lookup)
            throw new InvalidOperationException("Inspected Osprey Mechanics climb pitch lookup changed");
        // The prefix and postfix that go on this target must still bind by name and result.
        var limit = type.Methods.SingleOrDefault(m => m.Name == "CruiseClimbLimit");
        var computed = type.Methods.SingleOrDefault(m => m.Name == "CruiseClimbComputed");
        bool Hook(MethodDefinition hook, string[] types, string[] parameters) => hook != null && hook.IsStatic &&
            hook.ReturnType.FullName == "System.Void" && ParameterTypes(hook, types) && hook.Parameters.Select(p => p.Name).SequenceEqual(parameters);
        if (!Hook(limit, new[] { "SeaPower.FixedWingFlightPhysics", "System.Single&", "System.Boolean" },
                new[] { "__instance", "speedTradeSecs", "applyClimbRateCap" }) ||
            !Hook(computed, new[] { "SeaPower.FixedWingFlightPhysics", "System.Single", "System.Boolean", "System.Single" },
                new[] { "__instance", "speedTradeSecs", "applyClimbRateCap", "__result" }))
            throw new InvalidOperationException("Inspected Osprey Mechanics climb pitch hooks changed");
        // new Type[] { typeof(float), typeof(bool) } -> new Type[] { typeof(float), typeof(bool), typeof(float), typeof(float) }
        il[at + 1].OpCode = OpCodes.Ldc_I4_4;
        var p = method.Body.GetILProcessor();
        var previous = il[at + 13];
        foreach (var added in new[] {
            p.Create(OpCodes.Ldloc_2), p.Create(OpCodes.Ldc_I4_2), p.Create(OpCodes.Ldtoken, scope.Module.TypeSystem.Single),
            p.Create(OpCodes.Call, (MethodReference)il[at + 7].Operand), p.Create(OpCodes.Stelem_Ref),
            p.Create(OpCodes.Ldloc_2), p.Create(OpCodes.Ldc_I4_3), p.Create(OpCodes.Ldtoken, scope.Module.TypeSystem.Single),
            p.Create(OpCodes.Call, (MethodReference)il[at + 7].Operand), p.Create(OpCodes.Stelem_Ref) }) {
            p.InsertAfter(previous, added); previous = added;
        }
        scope.Count("climb-pitch");
        return false;
    }

    private static bool OspreyMechanicsCall(AdapterScope scope, TypeDefinition type, MethodDefinition method, Instruction instruction, MethodReference call)
    {
        if (call.DeclaringType.FullName != "SeaPower.Aircraft" || call.Name != "UpdateFuelConsumption") return false;
        var step = method.Body.Variables.Count > 9 ? method.Body.Variables[9] : null;
        var multiply = instruction.Previous; var load = multiply?.Previous;
        if (type.FullName != "OspreyRig.HoverFlight" || method.Name != "Physics" || method.Body.CodeSize != 1194 ||
            !method.IsStatic || !ParameterTypes(method, "SeaPower.FixedWingFlightPhysics") ||
            instruction.OpCode != OpCodes.Callvirt || !call.HasThis || call.ReturnType.FullName != "System.Void" ||
            !ParameterTypes(call, "System.Single") || step == null || step.VariableType.FullName != "System.Single" ||
            multiply.OpCode != OpCodes.Mul || !(load.OpCode == OpCodes.Ldloc_S || load.OpCode == OpCodes.Ldloc) || load.Operand != step ||
            !(load.Previous.OpCode == OpCodes.Call && load.Previous.Operand is MethodReference max && max.Name == "Max" &&
              max.DeclaringType.FullName == "UnityEngine.Mathf") ||
            load.Previous.Previous.OpCode != OpCodes.Ldc_R4 || !Equals(load.Previous.Previous.Operand, 48.8723335f))
            throw new InvalidOperationException("Uninspected Osprey fuel consumption call in " + type.FullName + "::" + method.Name);
        scope.Replace(method, instruction, Instruction.Create(OpCodes.Ldloc, step), Instruction.Create(OpCodes.Ldarg_0),
            Instruction.Create(OpCodes.Call, scope.Bridge(nameof(BetaCompatibilityCalls.OspreyHoverFuel))));
        scope.Count("hover-fuel");
        return true;
    }
}
