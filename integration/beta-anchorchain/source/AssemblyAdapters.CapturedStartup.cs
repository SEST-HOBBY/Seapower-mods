// R9: fixes for the exact author images which failed in the 8 November
// 22:23 Brisbane capture. Original Workshop images and assets are retained.
// R14: the Test Range and Optimal Target images are unchanged in the 14
// November 0.9.2 capture; Missile Control is a new 0.1.18 image (0.1.18.1,
// de8ba98e) with the same steering validator. 0.9.2 keeps the native shapes
// each fix asserts below.
// R15: the same three images in the 17 November capture. 0.9.3-261116
// changed the bodies of setCourseTowardsPosition and
// WeaponSystemLauncher.OnUpdate; every count asserted below still holds
// on it, and the authors' own validators pass (BetaApiTests).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace AnchorChain;

public static partial class BetaAssemblyPolicy
{
    internal const string CurrentMissileHash = "de8ba98e4694a922e8e370e3d11a4c29544ca4ddce7004a5e5a5ec8347adbef9";
    internal const string CurrentTestRangeHash = "f1639294f24ffb7c89723ea8a42a1ab6d35147bee503395f87dad3759a5a981c";
    internal const string CurrentOptimalHash = "61068dd0863501dacf1217250b3f4702f3778d6c6bcad38ab4be46eaa0c7375a";
    // AC pack 15 Dec 2026 (Workshop 3784474738).
    internal const string Missile1215Hash = "3b1183208a9b6276e44b09b571393595f5521b2b4d1aadaa21fd203baddd3a52";
    internal const string TestRange1215Hash = "4bf019e53538f4a5a0fb0e24add81ce6ea9555c6201a3fdff5bc4a9876c277ab";
    // AC pack 26 Dec 2026: rebuilt; every rewritten site and count is as before.
    internal const string Missile1226Hash = "f35324b9e3858893cde1e08aff833468bb54f212d75a88125058fb728ae65ece";
    internal const string TestRange1226Hash = "c1a992511d557811c8907a1e4fbfe7638373014b485951cdc20664df9df75052";
    // AC pack 27 Dec 2026, 21:40 UTC: the pack's shared start guard also looks for CombatCosts.dll
    // beside the image, one more Assembly.Location read; every other rewritten site is as before.
    internal const string Missile1227Hash = "81f90ce73190a9cdaa1c02176de446861a60a2c393f83db1ebb9b657875b7219";
    internal const string TestRange1227Hash = "ba525bd0d7fdd38ff598ff8acdd8c6c4fc56ae9a95d9cd62c13885407b3c1c18";

    private static ImageAdapter MissileControlCurrentAdapter() => new ImageAdapter {
        Name = "MissileControlCurrent", Hashes = new[] { CurrentMissileHash, Missile1215Hash, Missile1226Hash, Missile1227Hash },
        RequireNative = CurrentSteeringNative,
        RewriteMethod = CurrentSteeringRewrite,
        ExpectedAudit = "locations=2, steering-g-load=1",
        AuditByHash = new() { [Missile1227Hash] = "locations=3, steering-g-load=1" },
    };

    private static ImageAdapter TestRangeCurrentAdapter() => new ImageAdapter {
        Name = "TestRangeCurrent", Hashes = new[] { CurrentTestRangeHash, TestRange1215Hash, TestRange1226Hash, TestRange1227Hash },
        RequireNative = CurrentSensorNative,
        RewriteMethod = CurrentSensorRewrite,
        ExpectedAudit = "locations=2, sensor-range-argument=1",
        AuditByHash = new() { [TestRange1227Hash] = "locations=3, sensor-range-argument=1" },
    };

    private static ImageAdapter OptimalTargetCurrentAdapter() => new ImageAdapter {
        Name = "OptimalTargetCurrent", Hashes = new[] { CurrentOptimalHash },
        RequireNative = CurrentLaunchNative,
        RewriteMethod = CurrentLaunchRewrite,
        ExpectedAudit = "aaw-native-fallback=1, launch-layout=1, locations=2",
    };

    private static void CurrentNativeSnapshot(ModuleDefinition native)
    {
        // The builds in data/game-builds.json (AssemblyPolicy.GameBuilds.cs).
        // Each adapter's own structural checks below still decide.
        if (!IsReviewedGameBuild(Hash(native.FileName)))
            throw new InvalidOperationException("MNO's adapters require a reviewed game build (data/game-builds.json)");
    }

    private static void CurrentSteeringNative(ModuleDefinition native)
    {
        CurrentNativeSnapshot(native);
        var weapon = native.GetType("SeaPower.WeaponBase");
        var course = weapon.Methods.Single(m => m.Name == "setCourseTowardsPosition");
        int Loads(string field) => course.Body.Instructions.Count(i => i.OpCode == OpCodes.Ldfld &&
            i.Operand is FieldReference f && f.DeclaringType.FullName == "SeaPower.AmmunitionParameters" && f.Name == field);
        // The new native far-field path loads max G once. The author's 0.1.18
        // already replaces GLimitedTurnRate; no synthetic steering body is used.
        if (Loads("_maxTurnG") != 1 || Loads("_maxTurnRateDegrees") != 0 || Loads("_terminalVerticalTurnRate") != 2 ||
            course.Body.Instructions.Count(i => i.Operand is MethodReference m && m.Name == "GLimitedTurnRate") != 1 ||
            course.Body.Instructions.Count(i => i.Operand is MethodReference m && m.Name == "FarFieldTurnRate") != 1 ||
            !MissileControlModBody(weapon.Methods.Single(m => m.Name == "GLimitedTurnRate")).SequenceEqual(MissileControlModNativeGLimit))
            throw new InvalidOperationException("Inspected current steering contract changed");
    }

    private static bool CurrentSteeringRewrite(AdapterScope scope, TypeDefinition type, MethodDefinition method)
    {
        if (type.FullName != "MissileControlMod.Hooks" || method.Name != "SteeringLimits") return false;
        var il = method.Body.Instructions;
        var count = il.Single(i => i.Offset == 0x0028);
        if (method.Body.CodeSize != 268 || count.OpCode != OpCodes.Ldc_I4_0 || count.Previous.OpCode != OpCodes.Ldarg_0 ||
            count.Next.OpCode != OpCodes.Ldc_I4_0 || count.Next.Next.OpCode != OpCodes.Ldc_I4_2 ||
            count.Next.Next.Next.Operand is not MethodReference call || call.Name != "PatchSteeringLimits")
            throw new InvalidOperationException("Inspected current MissileControl steering validator changed");
        count.OpCode = OpCodes.Ldc_I4_1;
        scope.Count("steering-g-load");
        return false;
    }

    // The native GLimitedTurnRate body Missile Control 0.1.18 replaces, as
    // 0.8.7 and 0.9.2 both have it.
    private static readonly string[] MissileControlModNativeGLimit = {
        "ldarg.0", "ldfld SeaPower.AmmunitionParameters::_maxTurnG:System.Single", "stloc.0",
        "ldarg.0", "ldfld SeaPower.AmmunitionParameters::_maxTurnRateDegrees:System.Single", "stloc.1",
        "ldc.r4 0x3F03B29A", "ldarg.1", "mul", "dup", "ldc.r4 0x43B40000", "ldloc.1", "div", "mul",
        "ldc.r4 0x40C90FDB", "div", "stloc.2", "ldc.r4 0x40000000",
        "call static System.MathF::Pow(System.Single,System.Single):System.Single",
        "ldloc.2", "ldc.r4 0x411CCCCD", "mul", "div", "stloc.3", "ldloc.3", "ldloc.0", "ble.un.s ->33",
        "ldloc.1", "ldloc.0", "ldloc.3", "div", "mul", "stloc.1", "ldloc.1", "ret" };

    private static string[] MissileControlModBody(MethodDefinition method)
        => method.Body.Instructions.Select(i => MissileControlModDescribe(i, method.Body.Instructions)).ToArray();

    private static string MissileControlModDescribe(Instruction instruction, IList<Instruction> body)
    {
        string name = instruction.OpCode.Name;
        switch (instruction.Operand) {
            case FieldReference field:
                return name + " " + field.DeclaringType.FullName + "::" + field.Name + ":" + field.FieldType.FullName;
            case MethodReference method:
                return name + (method.HasThis ? " instance " : " static ") + method.DeclaringType.FullName + "::" + method.Name + "(" +
                    String.Join(",", method.Parameters.Select(p => p.ParameterType.FullName)) + "):" + method.ReturnType.FullName;
            case float value:
                return name + " 0x" + BitConverter.ToInt32(BitConverter.GetBytes(value), 0).ToString("X8", CultureInfo.InvariantCulture);
            case Instruction target:
                return name + " ->" + body.IndexOf(target);
            case null:
                return name;
            default:
                return name + " " + Convert.ToString(instruction.Operand, CultureInfo.InvariantCulture);
        }
    }

    private static void CurrentSensorNative(ModuleDefinition native)
    {
        CurrentNativeSnapshot(native);
        var sensor = native.GetType("SeaPower.ObjectBase").Methods.Single(m => m.Name == "GetSensorRange");
        var last = sensor.Parameters.Last();
        if (!sensor.HasThis || sensor.ReturnType.FullName != "SeaPower.ObjectBase/EstimatedSensorRangeData" ||
            !ParameterTypes(sensor, "SeaPower.ObjectBase", "SeaPower.Ammunition", "SeaPower.ObjectBase/SensorRangeOptions", "System.Boolean") ||
            last.Name != "rangeOnly" || !last.IsOptional || !last.HasConstant || !Equals(last.Constant, false))
            throw new InvalidOperationException("Inspected current sensor-range contract changed");
    }

    private static bool CurrentSensorRewrite(AdapterScope scope, TypeDefinition type, MethodDefinition method)
    {
        if (type.FullName != "TestRange.ResultApi" || method.Name != "Validate") return false;
        // Extend the reflection signature, not a game call. The existing
        // postfix uses only __instance, __0, __1 and __result, all unchanged.
        var il = method.Body.Instructions;
        var length = il.Single(i => i.Offset == 0x0329);
        var bind = il.Single(i => i.Offset == 0x0356);
        if (length.OpCode != OpCodes.Ldc_I4_3 || length.Next.OpCode != OpCodes.Newarr ||
            bind.OpCode != OpCodes.Call || bind.Operand is not MethodReference call ||
            call.FullName != "System.Void TestRange.ResultApi::Bind(System.Type,System.String,System.String,System.String,System.Type,System.Type[])" ||
            il.Single(i => i.Offset == 0x0310).Operand as string != "GetSensorRange" ||
            bind.Previous.OpCode != OpCodes.Stelem_Ref)
            throw new InvalidOperationException("Inspected current TestRange sensor registration changed");
        length.OpCode = OpCodes.Ldc_I4_4;
        var getType = (MethodReference)il.Single(i => i.Offset == 0x0350).Operand;
        var writer = method.Body.GetILProcessor();
        foreach (var extra in new[] { Instruction.Create(OpCodes.Dup), Instruction.Create(OpCodes.Ldc_I4_3),
            Instruction.Create(OpCodes.Ldtoken, scope.Module.TypeSystem.Boolean), Instruction.Create(OpCodes.Call, getType),
            Instruction.Create(OpCodes.Stelem_Ref) }) writer.InsertBefore(bind, extra);
        scope.Count("sensor-range-argument");
        return false;
    }

    private static void CurrentLaunchNative(ModuleDefinition native)
    {
        CurrentNativeSnapshot(native);
        var launcher = native.GetType("SeaPower.WeaponSystemLauncher");
        var update = launcher.Methods.Single(m => m.Name == "OnUpdate" && !m.HasParameters);
        var il = update.Body.Instructions;
        int Writes(string field) => il.Count(i => i.Operand is FieldReference f && f.Name == field &&
            f.DeclaringType.FullName == "SeaPower.ObjectBase");
        // The author checks and rewrites each individual dictionary access.
        // This native layout adds a fourth timer write on failed launch.
        if (Writes("_sharedLaunchTimers") != 5 || Writes("_sharedLaunchIntervals") != 2)
            throw new InvalidOperationException("Inspected current shared-launch accesses changed");
    }

    private static bool CurrentLaunchRewrite(AdapterScope scope, TypeDefinition type, MethodDefinition method)
    {
        if (type.FullName == "OptimalTargetDistAnchorChain.SharedLaunchGroups" && method.Name == "Transpiler") {
            var count = method.Body.Instructions.Single(i => i.Offset == 0x03bc);
            if (method.Body.CodeSize != 1062 || count.OpCode != OpCodes.Ldc_I4_3 ||
                count.Previous.OpCode != OpCodes.Ldloc_S || count.Previous.Operand is not VariableDefinition v || v.Index != 7 ||
                count.Next.OpCode != OpCodes.Beq_S)
                throw new InvalidOperationException("Inspected current OptimalTarget shared-launch validator changed");
            count.OpCode = OpCodes.Ldc_I4_4;
            scope.Count("launch-layout");
        }
        if (type.FullName == "OptimalTargetDistAnchorChain.AawInterception" && method.Name == "Install") {
            if (!method.IsStatic || method.HasParameters || method.ReturnType.FullName != "System.Void" || method.Body.CodeSize != 150)
                throw new InvalidOperationException("Inspected current AAW feature initializer changed");
            // This optional subfeature rejects the native target-validation
            // control flow. Leave it uninstalled; Ready stays false. Other
            // OptimalTarget features, including launch sharing, remain active.
            method.Body.Instructions.Clear();
            method.Body.ExceptionHandlers.Clear();
            method.Body.Variables.Clear();
            method.Body.Instructions.Add(Instruction.Create(OpCodes.Ret));
            scope.Count("aaw-native-fallback");
            return true;
        }
        return false;
    }
}
