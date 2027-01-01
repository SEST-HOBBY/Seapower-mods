// RAN Ghost Shark XL-AUV (Workshop 3843501029), an MNO Required Item, on Sea
// Power 0.9.3-261116 and 261216 (Keel only).
//
// GhostSharkEditor.dll 0.6.12 (be708ae1, the fork's BepInEx pin) attaches its
// hooks group by group, each inside its own try, and logs a warning for a
// group that does not attach. On 261216 one does not: the transpiler
// KeepLaunchDepth on WeaponSystemLauncher.OnUpdate. It looks for the game's
// submarine launch-depth block as
//
//     isinst SeaPower.Submarine
//     brfalse <past the block>        (the block reads _minDepthUnity and _maxDepthUnity)
//
// and swaps the cast for its own DepthCheckedHost(host, launcher), which
// answers null for a Ghost Shark the player holds in its shallow band with
// one of its tube rounds ordered by hand, so the game does not take the boat
// down to the round's launch depth. The 261216 compiler keeps the cast in a
// local instead:
//
//     isinst SeaPower.Submarine
//     stloc.2
//     ldloc.2
//     brfalse <past the block>
//
// so the transpiler finds nothing, throws "Native submarine launch depth
// check has changed", and the plugin logs "Ghost Shark depth handling could
// not attach to WeaponSystemLauncher.OnUpdate". Its other depth hook
// (KeepAlignmentDepth on ObjectBase.EndAlignment and EndAllAlignment) still
// matches 261216 and is left alone.
//
// The fix is one operand in the transpiler: the instruction it tests for the
// branch is the third after the cast, not the first. Everything else it does
// holds on the new shape: it scans from the cast to the branch target for the
// two depth fields, and its swap (isinst -> ldarg.0, call DepthCheckedHost)
// leaves the same Submarine-or-null in the same local the block reads. The
// local is read only inside that block (checked below), so a null in it is
// never dereferenced.
//
// The default build 0.9.3-261116 keeps the cast in a local the same way
// (IL_0505: isinst; stloc.2; ldloc.2; brfalse), so the fault is there too. It
// does not stay inside the one plugin: Harmony keeps the failed transpiler in
// its list for the method, and every later mod that hooks
// WeaponSystemLauncher.OnUpdate fails on it (JMSDF Fleet's Akizuki launcher,
// and from MNO 1.2.23 SCX systems of French Navy - What If?, whose failure the
// game shows in a message box at every start). So this adapter runs on every
// game build (AnyGameBuild): the shape of the installed game's method decides,
// not the build list. On any other shape the image loads as published.
using System;
using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace AnchorChain;

public static partial class BetaAssemblyPolicy
{
    internal const string GhostSharkEditorHash = "be708ae173363bcb0d78e9bf139faa0a8fe4211ef1ef37ffc7141aa559dd4269";
    internal const string GhostSharkEditorAudit = "launch-depth-guard=1";
    private const string GhostSharkEditorType = "GhostShark.Editor.GhostSharkEditor";

    private static ImageAdapter GhostSharkEditorAdapter() => new ImageAdapter {
        Name = "GhostSharkEditor", Hashes = new[] { GhostSharkEditorHash },
        AnyGameBuild = true,
        RequireNative = GhostSharkLaunchDepthNative,
        RewriteMethod = GhostSharkRewriteMethod,
        ExpectedAudit = GhostSharkEditorAudit,
    };

    private static int? LocalIndex(Instruction i, bool store)
    {
        if (i == null) return null;
        var code = i.OpCode.Code;
        if (store) {
            if (code >= Code.Stloc_0 && code <= Code.Stloc_3) return code - Code.Stloc_0;
            if (code == Code.Stloc_S || code == Code.Stloc) return ((VariableDefinition)i.Operand).Index;
        } else {
            if (code >= Code.Ldloc_0 && code <= Code.Ldloc_3) return code - Code.Ldloc_0;
            if (code == Code.Ldloc_S || code == Code.Ldloc) return ((VariableDefinition)i.Operand).Index;
        }
        return null;
    }

    private static bool IsBrfalse(Instruction i) =>
        i != null && (i.OpCode == OpCodes.Brfalse || i.OpCode == OpCodes.Brfalse_S) && i.Operand is Instruction;

    // The shape the rewrite relies on: one Submarine cast kept in a
    // local and tested, guarding the block that reads both launch depths, and
    // no cast the published transpiler would still take.
    internal static void GhostSharkLaunchDepthNative(ModuleDefinition native)
    {
        var launcher = native.GetType("SeaPower.WeaponSystemLauncher") ?? throw new InvalidOperationException("SeaPower.WeaponSystemLauncher is missing");
        var updates = launcher.Methods.Where(m => m.Name == "OnUpdate" && m.HasBody && m.Parameters.Count == 0).ToList();
        if (updates.Count != 1) throw new InvalidOperationException("WeaponSystemLauncher.OnUpdate() is not one method");
        var code = updates[0].Body.Instructions;

        bool ReadsBothDepths(Instruction from, Instruction target)
        {
            bool min = false, max = false;
            for (var i = from; i != null; i = i.Next) {
                if (i == target) return min && max;
                if (i.OpCode == OpCodes.Ldfld && i.Operand is FieldReference f && f.DeclaringType.FullName == "SeaPower.AmmunitionParameters") {
                    if (f.Name == "_minDepthUnity") min = true;
                    if (f.Name == "_maxDepthUnity") max = true;
                }
            }
            return false;   // the target is behind the cast, not ahead of it
        }

        int kept = 0, direct = 0;
        foreach (var cast in code.Where(i => i.OpCode == OpCodes.Isinst && (i.Operand as TypeReference)?.FullName == "SeaPower.Submarine")) {
            // The fixed transpiler reads the third instruction after every such cast.
            if (cast.Next?.Next?.Next == null)
                throw new InvalidOperationException("Inspected WeaponSystemLauncher.OnUpdate ends within three instructions of a Submarine cast");
            if (IsBrfalse(cast.Next)) {
                if (ReadsBothDepths(cast.Next.Next, (Instruction)cast.Next.Operand)) direct++;
                continue;
            }
            int? stored = LocalIndex(cast.Next, store: true);
            var test = cast.Next.Next.Next;
            if (stored == null || LocalIndex(cast.Next.Next, store: false) != stored || !IsBrfalse(test)) continue;
            var target = (Instruction)test.Operand;
            if (!ReadsBothDepths(test.Next, target)) continue;
            kept++;
            // A null from the plugin's DepthCheckedHost must stay inside the block it skips.
            int first = code.IndexOf(cast), end = code.IndexOf(target);
            for (int n = 0; n < code.Count; n++) {
                if (n > first && n < end) continue;
                if (LocalIndex(code[n], store: false) == stored ||
                    ((code[n].OpCode == OpCodes.Ldloca || code[n].OpCode == OpCodes.Ldloca_S) && ((VariableDefinition)code[n].Operand).Index == stored))
                    throw new InvalidOperationException("Inspected WeaponSystemLauncher.OnUpdate reads the Submarine local outside its launch-depth block");
            }
        }
        if (kept != 1 || direct != 0)
            throw new InvalidOperationException("Inspected WeaponSystemLauncher.OnUpdate launch-depth check changed (" + kept +
                " kept in a local, " + direct + " tested directly)");
    }

    // The transpiler's look-ahead: next = list[i + 1], then next.opcode is
    // compared with OpCodes.Brfalse. Returns false: the shared rules still
    // run over the method (none apply to it).
    private static bool GhostSharkRewriteMethod(AdapterScope scope, TypeDefinition type, MethodDefinition method)
    {
        if (type.FullName != GhostSharkEditorType || method.Name != "KeepLaunchDepth") return false;
        var picks = new List<Instruction>();
        foreach (var one in method.Body.Instructions) {
            // ldloc.0 list; ldloc.s i; ldc.i4.1; add; callvirt get_Item; stloc.s next; ldloc.s next; ldfld opcode; ldsfld OpCodes::Brfalse
            if (one.OpCode != OpCodes.Ldc_I4_1 || one.Previous?.OpCode != OpCodes.Ldloc_S || one.Previous.Previous?.OpCode != OpCodes.Ldloc_0 ||
                one.Next?.OpCode != OpCodes.Add) continue;
            var item = one.Next.Next; var store = item?.Next; var load = store?.Next; var opcode = load?.Next; var brfalse = opcode?.Next;
            if (item?.OpCode == OpCodes.Callvirt && item.Operand is MethodReference get && get.Name == "get_Item" &&
                get.DeclaringType.FullName == "System.Collections.Generic.List`1<HarmonyLib.CodeInstruction>" &&
                store.OpCode == OpCodes.Stloc_S && load?.OpCode == OpCodes.Ldloc_S && load.Operand == store.Operand &&
                opcode?.OpCode == OpCodes.Ldfld && opcode.Operand is FieldReference field && field.Name == "opcode" &&
                field.DeclaringType.FullName == "HarmonyLib.CodeInstruction" &&
                brfalse?.OpCode == OpCodes.Ldsfld && brfalse.Operand is FieldReference wanted && wanted.Name == "Brfalse" &&
                wanted.DeclaringType.FullName == "System.Reflection.Emit.OpCodes")
                picks.Add(one);
        }
        if (picks.Count != 1) throw new InvalidOperationException("Uninspected Ghost Shark launch-depth look-ahead in " + type.FullName + "::" + method.Name);
        picks[0].OpCode = OpCodes.Ldc_I4_3;
        scope.Count("launch-depth-guard");
        return false;
    }
}
