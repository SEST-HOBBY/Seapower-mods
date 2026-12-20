// AARMod 0.8.6 (Workshop 3852242240, captured 20 Dec). On 261216 the
// native warning dialog takes an optional string; the old call cannot bind.
// Preserve the native fallback text and the original Workshop config roots.
// This adapter fixes that call only; it does not endorse the AAR controller
// or change MNO's aircraft data, the standard profile or the author DLL.
using System;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace AnchorChain;

public static partial class BetaAssemblyPolicy
{
    internal const string Aar086Hash = "8fc8bde20aff162b090968872e27aca3028bb0df0d3f3614ee41f2584d82e9ea";
    private const string AarWarningOwner = "SeapowerUI.ViewModels.MissionEditorViewModel";
    private const string AarWarning = "ShowAirOperationIncompatibleTankerWarning";

    private static MethodDefinition AarWarningMethod(ModuleDefinition native)
    {
        var methods = native.GetType(AarWarningOwner)?.Methods.Where(m => m.Name == AarWarning &&
            m.IsPublic && m.HasThis && m.ReturnType.FullName == "System.Void").ToArray();
        if (methods == null || methods.Length != 1)
            throw new InvalidOperationException("Uninspected AAR warning dialog overloads");
        var m = methods[0];
        if (m.Parameters.Count == 0) return m;
        if (!ParameterTypes(m, "System.String") || !m.Parameters[0].IsOptional ||
            !m.Parameters[0].HasConstant ||
            !(m.Parameters[0].Constant == null || Equals(m.Parameters[0].Constant, "")))
            throw new InvalidOperationException("Uninspected AAR warning dialog default");
        return m;
    }

    private static ImageAdapter Aar086Adapter() => new ImageAdapter {
        Name = "Aar086", Hashes = new[] { Aar086Hash },
        RequireNative = native => { CurrentNativeSnapshot(native); AarWarningMethod(native); },
        RewriteCall = AarWarningCall,
        ExpectedAudit = "locations=3",
        AuditForNative = (native, audit) => AarWarningMethod(native).Parameters.Count == 1
            ? WithAuditRule(audit, "aar-warning", 1) : audit,
    };

    private static bool AarWarningCall(AdapterScope scope, TypeDefinition type, MethodDefinition method,
        Instruction instruction, MethodReference call)
    {
        if (call.DeclaringType.FullName != AarWarningOwner || call.Name != AarWarning) return false;
        if (type.FullName != "AARMod.Patches.Patch_ContextMenu_GroupWaypoint/<>c__DisplayClass2_1" ||
            method.Name != "<AppendConfigTankers>b__0" || !call.HasThis || call.Parameters.Count != 0 ||
            call.ReturnType.FullName != "System.Void" || instruction.OpCode != OpCodes.Callvirt)
            throw new InvalidOperationException("Uninspected AAR tanker warning call");
        var actual = AarWarningMethod(scope.Native);
        if (actual.Parameters.Count == 0) return true;
        // Both null and empty trigger the game's own localized warning.
        var value = actual.Parameters[0].Constant;
        scope.Replace(method, instruction, value == null ? Instruction.Create(OpCodes.Ldnull)
            : Instruction.Create(OpCodes.Ldstr, (string)value),
            Instruction.Create(OpCodes.Callvirt, scope.Module.ImportReference(actual)));
        scope.Count("aar-warning");
        return true;
    }
}
