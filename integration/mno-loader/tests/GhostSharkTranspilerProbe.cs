// Runs the Ghost Shark editor's own KeepLaunchDepth transpiler on the
// instructions HarmonyX itself reads from the captured game build's
// WeaponSystemLauncher.OnUpdate, on Mono, the way the plugin's Harmony.Patch
// hands them over in the game (HarmonyLib.PatchProcessor.GetOriginalInstructions).
// No Unity, no game start. Mono compiling the patched method needs Unity's
// runtime, so the result is checked by its shape instead.
//
//   mono GhostSharkTranspilerProbe.exe <GhostSharkEditor.dll> published|fixed
//
// published: on 0.9.3-261216 the author's image must fail the way the game
//   log shows ("Native submarine launch depth check has changed."): the game
//   keeps its Submarine cast in a local before testing it.
// fixed: MNO's adapted image must swap that one cast for
//   ldarg.0, call DepthCheckedHost(host, launcher), leave the result in the
//   same local the launch-depth block reads, and change nothing else.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

static class GhostSharkTranspilerProbe
{
    static int checks, failures;

    static void Check(bool ok, string what)
    {
        checks++;
        if (!ok) { failures++; Console.WriteLine("FAIL " + what); }
    }

    static int? Local(CodeInstruction i, bool store)
    {
        var o = i.opcode;
        if (store) {
            if (o == OpCodes.Stloc_0) return 0; if (o == OpCodes.Stloc_1) return 1; if (o == OpCodes.Stloc_2) return 2; if (o == OpCodes.Stloc_3) return 3;
            if (o == OpCodes.Stloc_S || o == OpCodes.Stloc) return (i.operand as LocalBuilder)?.LocalIndex;
        } else {
            if (o == OpCodes.Ldloc_0) return 0; if (o == OpCodes.Ldloc_1) return 1; if (o == OpCodes.Ldloc_2) return 2; if (o == OpCodes.Ldloc_3) return 3;
            if (o == OpCodes.Ldloc_S || o == OpCodes.Ldloc) return (i.operand as LocalBuilder)?.LocalIndex;
        }
        return null;
    }

    static string Text(CodeInstruction i) => i.opcode.Name + " " + i.operand + " L" + i.labels.Count + " B" + i.blocks.Count;

    static int Main(string[] args)
    {
        string image = args[0], mode = args[1];
        var original = AccessTools.DeclaredMethod(typeof(SeaPower.WeaponSystemLauncher), "OnUpdate", Type.EmptyTypes);
        Check(original != null, "the game build has WeaponSystemLauncher.OnUpdate()");
        var plugin = Assembly.LoadFrom(image);
        var editor = plugin.GetType("GhostShark.Editor.GhostSharkEditor", true);
        const BindingFlags any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
        var transpiler = editor.GetMethod("KeepLaunchDepth", any);
        var host = editor.GetMethod("DepthCheckedHost", any);
        Check(transpiler != null && host != null, "the image has the editor's KeepLaunchDepth transpiler and DepthCheckedHost");
        if (failures != 0) return Done();

        var unpatched = PatchProcessor.GetOriginalInstructions(original, out ILGenerator generator);
        var input = PatchProcessor.GetOriginalInstructions(original, out generator);
        List<CodeInstruction> code = null;
        Exception error = null;
        try { code = ((IEnumerable<CodeInstruction>)transpiler.Invoke(null, new object[] { input })).ToList(); }
        catch (TargetInvocationException e) { error = e.InnerException; }

        if (mode == "published") {
            Check(error is MissingMethodException && error.Message.Contains("Native submarine launch depth check has changed"),
                "the published transpiler does not find the launch-depth check on this build: " + (error?.GetType().Name + ": " + error?.Message));
            return Done();
        }

        Check(error == null && code != null, "the fixed transpiler runs: " + error);
        if (failures != 0) return Done();
        Check(code.Count == unpatched.Count + 1, "it adds one instruction (" + unpatched.Count + " -> " + code.Count + ")");
        var calls = code.Select((i, n) => (i, n)).Where(p => p.i.opcode == OpCodes.Call && Equals(p.i.operand, host)).Select(p => p.n).ToList();
        Check(calls.Count == 1 && calls[0] >= 2 && calls[0] + 3 < code.Count, "with one call to DepthCheckedHost (" + calls.Count + ")");
        if (failures != 0) return Done();
        int at = calls[0];
        Console.WriteLine("fixed image: " + String.Join(" | ", code.Skip(at - 2).Take(6).Select(i => i.opcode.Name + " " + i.operand)));

        var was = unpatched[at - 1];
        Check(was.opcode == OpCodes.Isinst && Equals(was.operand, typeof(SeaPower.Submarine)), "the swapped instruction was the game's isinst Submarine: " + was);
        Check(code[at - 1].opcode == OpCodes.Ldarg_0 && code[at - 1].operand == null, "it is now ldarg.0, the launcher: " + code[at - 1]);
        var baseObject = AccessTools.Field(typeof(SeaPower.BaseSystem), "_baseObject");
        Check(code[at - 2].opcode == OpCodes.Ldfld && Equals(code[at - 2].operand, baseObject), "the value under it is the launcher's host, _baseObject: " + code[at - 2]);
        var parameters = host.GetParameters().Select(p => p.ParameterType).ToArray();
        Check(host.ReturnType == typeof(SeaPower.Submarine) && parameters.SequenceEqual(new[] { typeof(SeaPower.ObjectBase), typeof(SeaPower.WeaponSystemLauncher) }),
            "DepthCheckedHost(ObjectBase, WeaponSystemLauncher) returns a Submarine, as the cast did");
        int? stored = Local(code[at + 1], store: true);
        Check(stored != null && Local(code[at + 2], store: false) == stored, "the result goes into a local and is loaded back: " + code[at + 1] + " | " + code[at + 2]);
        var locals = original.GetMethodBody().LocalVariables;
        Check(stored != null && stored < locals.Count && locals[stored.Value].LocalType == typeof(SeaPower.Submarine), "that local is a Submarine");
        var test = code[at + 3];
        Check((test.opcode == OpCodes.Brfalse || test.opcode == OpCodes.Brfalse_S) && test.operand is Label, "and is tested with brfalse: " + test);
        if (failures != 0) return Done();

        // The block the null skips: up to the branch target, with both launch depths.
        var target = (Label)test.operand;
        int end = code.FindIndex(at + 4, i => i.labels.Contains(target));
        var min = AccessTools.Field(typeof(SeaPower.AmmunitionParameters), "_minDepthUnity");
        var max = AccessTools.Field(typeof(SeaPower.AmmunitionParameters), "_maxDepthUnity");
        var block = end > at ? code.Skip(at + 4).Take(end - at - 4).ToList() : new List<CodeInstruction>();
        Check(end > at && block.Any(i => i.opcode == OpCodes.Ldfld && Equals(i.operand, min)) && block.Any(i => i.opcode == OpCodes.Ldfld && Equals(i.operand, max)),
            "the branch skips the block that reads _minDepthUnity and _maxDepthUnity (" + block.Count + " instructions)");
        // The local can hold null now: nothing outside the block may read it.
        var readers = code.Select((i, n) => (i, n)).Where(p => Local(p.i, store: false) == stored ||
            ((p.i.opcode == OpCodes.Ldloca || p.i.opcode == OpCodes.Ldloca_S) && (p.i.operand as LocalBuilder)?.LocalIndex == stored)).Select(p => p.n).ToList();
        Check(readers.Count > 0 && readers.All(n => n > at && n < end), "every read of that local is inside the block (" + readers.Count + " reads)");

        Check(code[at - 1].labels.SequenceEqual(was.labels) && code[at - 1].blocks.Count == was.blocks.Count,
            "the swapped instruction keeps the cast's labels and blocks");
        Check(code[at].labels.Count == 0 && code[at].blocks.Count == 0, "no label or exception block is on the inserted call");
        Check(code.Take(at - 1).Concat(code.Skip(at + 1)).Select(Text).SequenceEqual(unpatched.Take(at - 1).Concat(unpatched.Skip(at)).Select(Text)),
            "nothing else in the game method changed");
        return Done();
    }

    static int Done()
    {
        Console.WriteLine("Ghost Shark transpiler checks: " + (checks - failures) + "/" + checks + (failures == 0 ? " checks passed" : ""));
        return failures == 0 ? 0 : 1;
    }
}
