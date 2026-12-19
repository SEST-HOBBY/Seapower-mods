// Runs Custom Loadout Editor's own LoadStateFromFile transpiler on the
// instructions HarmonyX itself reads from the captured game build's
// FlightDeck.LoadStateFromFile, on Mono, the way PatchAll hands them over in
// the game (HarmonyLib.PatchProcessor.GetOriginalInstructions: the same
// reader, the same CodeInstruction operands and ToString). No Unity, no game
// start. The last step in the game, Mono compiling the patched method, needs
// Unity's runtime (the game's static initialisers call into it), so the
// result is checked by its shape instead.
//
//   mono ClmTranspilerProbe.exe <LoadoutManagerBeta.dll> published|fixed
//
// published: the author's image must make the patch the PC rejected on 19 Dec
//   2026 (Keel-log: InvalidProgramException ... IL_08fb: ldfld): its key is
//   local 10, an int, and its "task" is a copied ldfld.
// fixed: MNO's adapted image must insert, right after the game's
//   "stloc.s <task>" of the new PendingLaunchTask, a call to the editor's
//   CheckForSaveToLoad(ini, sectionName, <the save key>, <the task>), with
//   the key being the string local the game passes to doesKeyExist, and
//   change nothing else.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

static class ClmTranspilerProbe
{
    static int checks, failures;

    static void Check(bool ok, string what)
    {
        checks++;
        if (!ok) { failures++; Console.WriteLine("FAIL " + what); }
    }

    static int Main(string[] args)
    {
        string image = args[0], mode = args[1];
        var original = AccessTools.Method(typeof(SeaPower.FlightDeck), "LoadStateFromFile", new[] { typeof(SeaPower.IniHandler), typeof(string) });
        Check(original != null, "the game build has FlightDeck.LoadStateFromFile(IniHandler, string)");
        var beta = Assembly.LoadFrom(image);
        var patches = beta.GetType("LoadoutManager.SaveLoadPendingTasks", true);
        var transpiler = patches.GetMethod("LoadStateFromFile", BindingFlags.NonPublic | BindingFlags.Static);
        var check = patches.GetMethod("CheckForSaveToLoad", BindingFlags.Public | BindingFlags.Static);
        Check(transpiler != null && check != null, "the image has the editor's transpiler and CheckForSaveToLoad");
        if (failures != 0) return Done();

        var unpatched = PatchProcessor.GetOriginalInstructions(original, out ILGenerator generator);
        var input = PatchProcessor.GetOriginalInstructions(original, out generator);
        var code = ((IEnumerable<CodeInstruction>)transpiler.Invoke(null, new object[] { input, generator })).ToList();
        var ctor = AccessTools.Constructor(typeof(SeaPower.PendingLaunchTask), new[] { typeof(SeaPower.FlightDeck), typeof(SeaPower.VehicleTypeOnBoard),
            typeof(SeaPower.Loadout), typeof(SeaPower.Squadron), typeof(string), typeof(SeaPower.LaunchTaskParameters), typeof(float), typeof(bool) });
        int at = code.FindIndex(i => i.opcode == OpCodes.Newobj && Equals(i.operand, ctor));
        Check(code.Count == unpatched.Count + 5, "the transpiler found its match and added 5 instructions (" + unpatched.Count + " -> " + code.Count + ")");
        Check(at >= 0 && at + 7 < code.Count, "the method still builds the PendingLaunchTask");
        if (failures != 0) return Done();
        var store = code[at + 1];
        var task = store.operand as LocalBuilder;
        Check(store.opcode == OpCodes.Stloc_S && task != null && task.LocalType == typeof(SeaPower.PendingLaunchTask),
            "the game stores it with stloc.s into a PendingLaunchTask local: " + store);
        var inserted = code.Skip(at + 2).Take(5).ToList();
        Console.WriteLine(mode + " image inserts after " + store + ": " + String.Join(" | ", inserted));
        Check(inserted[0].opcode == OpCodes.Ldarg_1 && inserted[1].opcode == OpCodes.Ldarg_2 && inserted[4].opcode == OpCodes.Call && Equals(inserted[4].operand, check),
            "the insert is ldarg.1, ldarg.2, <key>, <task>, call CheckForSaveToLoad");
        Check(code.Take(at + 2).Concat(code.Skip(at + 7)).Select(i => i.opcode.Name + " " + i.operand)
            .SequenceEqual(unpatched.Select(i => i.opcode.Name + " " + i.operand)), "nothing else in the game method changed");

        if (mode == "published") {
            // What the PC rejected: the "key" is an int and the "task" a copied
            // field load, which reads a field off the wrong value (IL_08fb: ldfld).
            Check(inserted[2].opcode == OpCodes.Ldloc_S && inserted[2].operand is LocalBuilder k && k.LocalIndex == 10 && k.LocalType == typeof(int),
                "the published key is local 10, an int, not the string key: " + inserted[2]);
            Check(inserted[3].opcode == OpCodes.Ldfld, "the published task is a copied ldfld, the instruction the PC's InvalidProgramException names: " + inserted[3]);
            return Done();
        }

        // The save key: the string local passed to doesKeyExist(sectionName, key).
        var exists = AccessTools.Method(typeof(SeaPower.IniHandler), "doesKeyExist", new[] { typeof(string), typeof(string) });
        var keys = code.Take(at).Select((i, n) => (i, n)).Where(p => (p.i.opcode == OpCodes.Callvirt || p.i.opcode == OpCodes.Call) && Equals(p.i.operand, exists) &&
            p.n > 0 && code[p.n - 1].operand is LocalBuilder l && l.LocalType == typeof(string)).Select(p => (LocalBuilder)code[p.n - 1].operand).Distinct().ToList();
        Check(keys.Count == 1, "one string key local is checked with doesKeyExist before the task is built (" + keys.Count + ")");
        Check(inserted[2].opcode == OpCodes.Ldloc_S && keys.Count == 1 && ReferenceEquals(inserted[2].operand, keys[0]) && keys[0].LocalIndex == 16,
            "the key is local 16 (System.String), the one doesKeyExist checks: " + inserted[2]);
        Check(inserted[3].opcode == OpCodes.Ldloc_S && ReferenceEquals(inserted[3].operand, task), "the task is the local just stored: " + inserted[3]);
        // Types line up with CheckForSaveToLoad(IniHandler, string, string, PendingLaunchTask).
        var parameters = check.GetParameters().Select(p => p.ParameterType).ToArray();
        var loaded = new[] { original.GetParameters()[0].ParameterType, original.GetParameters()[1].ParameterType, keys.Count == 1 ? keys[0].LocalType : null, task?.LocalType };
        Check(check.ReturnType == typeof(void) && parameters.SequenceEqual(loaded),
            "what it loads matches CheckForSaveToLoad's parameters, and the call leaves nothing on the stack (" + String.Join(", ", parameters.Select(p => p.Name)) + ")");
        // No label lands on the insert, so no branch can skip into the middle of it.
        Check(inserted.All(i => i.labels.Count == 0 && i.blocks.Count == 0), "no label or exception block is on the insert");
        return Done();
    }

    static int Done()
    {
        Console.WriteLine("Custom Loadout Editor transpiler checks: " + (checks - failures) + "/" + checks + (failures == 0 ? " checks passed" : ""));
        return failures == 0 ? 0 : 1;
    }
}
