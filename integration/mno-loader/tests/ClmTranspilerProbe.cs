// Runs Custom Loadout Editor's own LoadStateFromFile transpiler on the
// instructions HarmonyX itself reads from the captured game build's
// FlightDeck.LoadStateFromFile, on Mono, the way PatchAll hands them over in
// the game (HarmonyLib.PatchProcessor.GetOriginalInstructions: the same
// reader, the same CodeInstruction operands and ToString). No Unity, no game
// start. The last step in the game, Mono compiling the patched method, needs
// Unity's runtime (the game's static initialisers call into it), so the
// result is checked by its shape instead.
//
//   mono ClmTranspilerProbe.exe <LoadoutManagerBeta.dll> published|fixed|spawn
//
// published: the author's image must make the patch the PC rejected on 19 Dec
//   2026 (Keel-log: InvalidProgramException ... IL_08fb: ldfld): its key is
//   local 10, an int, and its "task" is a copied ldfld.
// fixed: MNO's adapted image must insert, right after the game's
//   "stloc.s <task>" of the new PendingLaunchTask, a call to the editor's
//   CheckForSaveToLoad(ini, sectionName, <the save key>, <the task>), with
//   the key being the string local the game passes to doesKeyExist, and
//   change nothing else.
// spawn (A1, 20 Dec 2026): the editor's other transpilers that the ClmBeta
//   adapter makes live on the spawn path, run the same way on this build:
//   SaveAndLoad on SceneCreator's <initAircraft> and <initHelicopters>
//   MoveNext (found as the editor's TargetMethod finds them), SaveObjectReference
//   on loadAircraftFromInternalResources and loadHelicopterFromInternalResources,
//   and the SensorSystemRadar type rewrite on its five targets. Each must
//   find its anchor, insert exactly its instructions with matching types and
//   leave the rest of the method as it was (KeelReview.Clm.cs
//   ClmSpawnPathAnchors is the same check on the native image with Cecil).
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
        if (mode == "spawn") return Spawn(Assembly.LoadFrom(image));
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

    const BindingFlags Statics = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;

    static List<CodeInstruction> Run(MethodInfo transpiler, MethodBase target) =>
        ((IEnumerable<CodeInstruction>)transpiler.Invoke(null, new object[] { PatchProcessor.GetOriginalInstructions(target, out ILGenerator _) })).ToList();

    static IEnumerable<Type> LoadableTypes(Assembly assembly)
    {
        try { return assembly.GetTypes(); }
        catch (ReflectionTypeLoadException e) { return e.Types.Where(t => t != null); }
    }

    static IEnumerable<string> Shape(IEnumerable<CodeInstruction> code) => code.Select(i => i.opcode.Name + " " + i.operand);

    static int Spawn(Assembly beta)
    {
        var saveAndLoad = beta.GetType("LoadoutManager.SaveAndLoad", true).GetMethod("TranspilerMethod", Statics);
        var objectReference = beta.GetType("LoadoutManager.SaveObjectReference", true).GetMethod("TranspilerMethod", Statics);
        var radar = beta.GetType("LoadoutManager.PatchFuckinTypeOfSensorSystemRadar", true).GetMethod("TranspilerMethod", Statics);
        var generate = AccessTools.Method(beta.GetType("LoadoutManager.LoadoutLoader", true), "GenerateSavefile");
        var checkSaves = AccessTools.Method(beta.GetType("LoadoutManager.LoadoutAssignments", true), "CheckSaves");
        Check(saveAndLoad != null && objectReference != null && radar != null && generate != null && checkSaves != null, "the image has the three transpilers, GenerateSavefile and CheckSaves");
        if (failures != 0) return Done();
        Check(generate.IsStatic && generate.ReturnType == typeof(void) && generate.GetParameters().Select(p => p.ParameterType).SequenceEqual(new[] { typeof(SeaPower.IniHandler), typeof(string) }),
            "GenerateSavefile(IniHandler, string) leaves nothing on the stack");
        var game = typeof(SeaPower.SceneCreator).Assembly;

        foreach (string prefix in new[] { "<initAircraft>", "<initHelicopters>" })
        {
            var machine = LoadableTypes(game).FirstOrDefault(t => t.Name.Contains(prefix));   // as the editor's TargetMethod
            var move = machine == null ? null : AccessTools.Method(machine, "MoveNext");
            Check(move != null && machine.DeclaringType == typeof(SeaPower.SceneCreator), prefix + ": the editor's target is SceneCreator's state machine (" + machine + ")");
            if (move == null) continue;
            var original = PatchProcessor.GetOriginalInstructions(move, out ILGenerator _);
            var code = Run(saveAndLoad, move);
            int stop = original.FindIndex(i => i.opcode == OpCodes.Callvirt && i.operand is MethodInfo m && m.Name == "Stop" && m.DeclaringType == typeof(System.Diagnostics.Stopwatch));
            Check(stop > 0 && code.Count == original.Count + 5, prefix + ": SaveAndLoad found its match and added 5 instructions (" + original.Count + " -> " + code.Count + ")");
            if (stop <= 0 || code.Count != original.Count + 5) continue;
            var inserted = code.Skip(stop + 1).Take(5).ToList();
            Console.WriteLine(machine.Name + " inserts after " + original[stop] + ": " + String.Join(" | ", inserted));
            Check(inserted[0].opcode == OpCodes.Ldarg_0 && inserted[1].opcode == OpCodes.Ldfld && (inserted[1].operand as FieldInfo)?.FieldType == typeof(SeaPower.IniHandler) &&
                inserted[2].opcode == OpCodes.Ldarg_0 && inserted[3].opcode == OpCodes.Ldfld && (inserted[3].operand as FieldInfo)?.FieldType == typeof(string) &&
                inserted[4].opcode == OpCodes.Call && Equals(inserted[4].operand, generate), prefix + ": ldarg.0; ldfld IniHandler; ldarg.0; ldfld string; call GenerateSavefile");
            Check(inserted.All(i => i.labels.Count == 0 && i.blocks.Count == 0), prefix + ": no label or exception block on the insert (the editor inserts the same objects twice)");
            Check(Shape(code.Take(stop + 1).Concat(code.Skip(stop + 6))).SequenceEqual(Shape(original)), prefix + ": nothing else in the game method changed");
        }

        Check(checkSaves.IsStatic && checkSaves.ReturnType == typeof(void) && checkSaves.GetParameters().Length == 2, "CheckSaves(unit, parameters) leaves nothing on the stack");
        foreach (var target in new[] { AccessTools.Method(typeof(SeaPower.AircraftLoader), "loadAircraftFromInternalResources"),
                                       AccessTools.Method(typeof(SeaPower.HelicopterLoader), "loadHelicopterFromInternalResources") })
        {
            Check(target != null, "the loader exists");
            if (target == null) continue;
            var original = PatchProcessor.GetOriginalInstructions(target, out ILGenerator _);
            var code = Run(objectReference, target);
            var baseObject = AccessTools.Field(typeof(SeaPower.ObjectBaseParameters), "_baseObject");
            int store = original.FindIndex(i => i.opcode == OpCodes.Stfld && Equals(i.operand, baseObject));
            Check(store > 0 && code.Count == original.Count + 4, target.Name + ": SaveObjectReference found its match and added 4 instructions (" + original.Count + " -> " + code.Count + ")");
            if (store <= 0 || code.Count != original.Count + 4) continue;
            var inserted = code.Skip(store + 1).Take(4).ToList();
            Console.WriteLine(target.Name + " inserts after " + original[store] + ": " + String.Join(" | ", inserted));
            var unit = original[store - 1].operand as LocalBuilder;
            var parameters = checkSaves.GetParameters().Select(p => p.ParameterType).ToArray();
            // A copy of the load before the store (ldloc.2 / ldloc.3 carry no
            // operand in HarmonyX's reading, ldloc.s a LocalBuilder).
            Check(inserted[0].opcode == original[store - 1].opcode && Equals(inserted[0].operand, original[store - 1].operand) && original[store - 1].opcode.Name.StartsWith("ldloc", StringComparison.Ordinal) &&
                (unit == null || parameters[0].IsAssignableFrom(unit.LocalType)),
                target.Name + ": the unit stored in _baseObject is loaded again (" + inserted[0] + " for " + parameters[0].Name + ")");
            Check(inserted[1].opcode == OpCodes.Ldloc_0 && inserted[2].opcode == OpCodes.Ldfld && inserted[2].operand is FieldInfo ap && parameters[1].IsAssignableFrom(ap.FieldType) &&
                inserted[3].opcode == OpCodes.Call && Equals(inserted[3].operand, checkSaves), target.Name + ": then its parameters and the call to CheckSaves");
            Check(Shape(code.Take(store + 1).Concat(code.Skip(store + 5))).SequenceEqual(Shape(original)), target.Name + ": nothing else in the game method changed");
        }

        int sites = 0;
        var radarType = typeof(SeaPower.SensorSystemRadar);
        foreach (var target in new[] {
            AccessTools.Method(typeof(SeaPower.WeaponBase), "ActivateNonLaserGuidanceSystem"), AccessTools.Method(typeof(SeaPower.WeaponSystem), "EndEngageTask"),
            AccessTools.Method(typeof(SeaPower.Submarine), "toggleRadarMast"), AccessTools.Method(typeof(SeaPower.RadiationSeeker), "getTargetSensorSystemPosition"),
            AccessTools.Method(typeof(SeaPower.DM_Sensors), "RadarSetupWindow") })
        {
            Check(target != null, "a radar-type target exists");
            if (target == null) continue;
            var original = PatchProcessor.GetOriginalInstructions(target, out ILGenerator _);
            var code = Run(radar, target);
            Check(code.Count == original.Count, target.Name + ": the radar-type rewrite keeps the length");
            for (int k = 1; k + 2 < original.Count && code.Count == original.Count; k++)
            {
                if (original[k].opcode != OpCodes.Ldtoken || !Equals(original[k].operand, radarType)) continue;
                sites++;
                Check(code[k - 1].opcode == OpCodes.Nop && code[k].opcode == OpCodes.Isinst && Equals(code[k].operand, radarType) && code[k + 1].opcode == OpCodes.Ldnull && code[k + 2].opcode == OpCodes.Cgt_Un &&
                    original[k - 1].operand is MethodInfo g && g.Name == "GetType" && original[k + 2].operand is MethodInfo e && e.Name == "op_Equality",
                    target.Name + ": GetType() == typeof(SensorSystemRadar) became an isinst test at " + k);
            }
        }
        Check(sites == 10, "10 SensorSystemRadar type tests rewritten (" + sites + ")");
        return Done();
    }

    static int Done()
    {
        Console.WriteLine("Custom Loadout Editor transpiler checks: " + (checks - failures) + "/" + checks + (failures == 0 ? " checks passed" : ""));
        return failures == 0 ? 0 : 1;
    }
}
