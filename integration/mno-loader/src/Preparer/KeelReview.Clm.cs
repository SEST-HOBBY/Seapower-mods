// Custom Loadout Editor (Workshop 3606134711), an MNO Required Item, on Sea
// Power 0.9.3-261216 / 261216b (Seapower-Scripts.dll adc9a567). Keel only:
// the R16 fork never adapted it. Read 19 Dec 2026 from the Workshop files on
// the PC and the Keel log of that day.
//
// LoadoutSelector.dll (e2ea6a7f, the Anchor Chain entry SelectCLMVersion 0.1)
// picks one of three LoadoutManager builds and loads it by path with
// Assembly.LoadFile. On 0.9.3 with SeaPower.DogfightTelemetry present it takes
// LoadoutManagerBeta.dll (694e86cf), whose TriggerVersionSelection runs
// Harmony.PatchAll. Two things in that image break on 261216:
//
//  - The LoadStateFromFile transpiler (SaveLoadPendingTasks) takes the first
//    instruction that prints as "ldloc.s 10" as the save key and copies the
//    instruction three after the PendingLaunchTask constructor as the task.
//    In 261216 local 10 is an int; the key the editor's own SaveTask postfix
//    writes ("PendingLaunchTask" + index) is the string local the game passes
//    to IniHandler.doesKeyExist (16 on 261216), and the constructor is
//    followed by stloc.s <task> and then a read of parts[16], so list[i + 3]
//    is an ldfld on the wrong object. Mono rejects the patched method
//    (InvalidProgramException ... IL_08fb: ldfld) and the editor calls
//    UnpatchSelf: none of its patches apply.
//    Rewrite (pending-task-key, pending-task-load): the key prefix becomes
//    "ldloc.s <K> (", with K read from this game build's own IL (the same
//    format HarmonyLib.CodeInstruction.ToString gives a LocalBuilder:
//    "<index> (<type>)"), and the task becomes
//    new CodeInstruction(OpCodes.Ldloc_S, list[i + 1].operand), a load of
//    the local the game stores the new task in. Nothing else in the
//    transpiler changes: it still inserts the same call to the editor's own
//    CheckForSaveToLoad(ini, sectionName, key, task) after that store, and
//    still returns the method unpatched with its own error line if it finds
//    no match.
//  - LoadoutUI.LaunchAircraft calls the seven-argument createLaunchTask;
//    261216 adds bool missionPreparation = false. The call gets the game's
//    default (launch-task-arity, the rule DCM 1.0.5 already uses).
//
// LoadoutSelector gets one rewrite (companion-load): its Assembly.LoadFile
// call goes to MNO.Compat.Paths.LoadPreparedOrFile, which returns MNO's
// checked LoadoutManagerBeta when Keel has loaded it first (LoadFirst) from
// MNO's cache folder for exactly that file's SHA-256, and otherwise loads the
// path as before. Its two Assembly.Location reads go through the shared
// locations rule, so it still finds its own Workshop folder and mod id.
//
// Self-maintaining: both hashes must match. If the author uploads a new
// LoadoutSelector or LoadoutManagerBeta, or the game is a build this check
// does not recognise, Custom Loadout Editor loads exactly as published.
using System;
using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace AnchorChain;

public static partial class BetaAssemblyPolicy
{
    internal const string ClmSelectorHash = "e2ea6a7f81d218f0da82139070e9d0ea402093b9185eca2e5ea6b7dafa751b76";
    internal const string ClmBetaHash = "694e86cfd3818f9b3496a9215aa2afa2d2ae387d41625031195dc8a3042e8bc5";
    internal const string ClmSelectorAudit = "companion-load=1, locations=2";
    internal const string ClmBetaAudit = "launch-task-arity=1, locations=1, pending-task-key=1, pending-task-load=1";
    private const string ClmTranspilerType = "LoadoutManager.SaveLoadPendingTasks";

    // MNO's own nested loaders (Keel only), beside the fork's
    // NestedLoaderCompanions. Unlike the fork's, an entry here is adapted only
    // when every companion is the pinned image; otherwise the entry and its
    // companions load as published (the author may have fixed them).
    internal static readonly Dictionary<string, (string Name, string Hash)[]> KeelNestedLoaderCompanions = new(StringComparer.Ordinal) {
        [ClmSelectorHash] = new[] { ("LoadoutManagerBeta", ClmBetaHash) },
    };

    internal static IEnumerable<KeyValuePair<string, (string Name, string Hash)[]>> AllNestedLoaders() =>
        NestedLoaderCompanions.Concat(KeelNestedLoaderCompanions);

    // True for a companion of MNO's own nested loaders: MNO adapts it only as
    // that entry's load-first image, never on its own (nothing else loads it).
    internal static bool KeelCompanionOnly(string hash) =>
        hash != null && KeelNestedLoaderCompanions.Values.Any(companions => companions.Any(c => c.Hash == hash));

    private static ImageAdapter ClmSelectorAdapter() => new ImageAdapter {
        Name = "ClmSelector", Hashes = new[] { ClmSelectorHash },
        RequireNative = native => ClmNative(native),
        RewriteCall = ClmSelectorRewriteCall,
        ExpectedAudit = ClmSelectorAudit,
    };

    private static ImageAdapter ClmBetaAdapter() => new ImageAdapter {
        Name = "ClmBeta", Hashes = new[] { ClmBetaHash },
        RequireNative = native => ClmNative(native),
        RewriteMethod = ClmBetaRewriteMethod,
        RewriteCall = ClmBetaRewriteCall,
        ExpectedAudit = ClmBetaAudit,
    };

    // The 261216 shapes both rewrites rely on. Returns the key local's index.
    internal static int ClmNative(ModuleDefinition native)
    {
        CurrentNativeSnapshot(native);
        if (native.GetType("SeaPower.DogfightTelemetry") == null)
            throw new InvalidOperationException("SeaPower.DogfightTelemetry is missing, so LoadoutSelector would not take LoadoutManagerBeta");
        if (!LaunchTaskTakesPreparation(native))
            throw new InvalidOperationException("Inspected 261216 FlightDeck.createLaunchTask(..., bool missionPreparation = false) contract changed");
        var deck = native.GetType("SeaPower.FlightDeck") ?? throw new InvalidOperationException("SeaPower.FlightDeck is missing");
        var loads = deck.Methods.Where(m => m.Name == "LoadStateFromFile" && m.HasBody && ParameterTypes(m, "SeaPower.IniHandler", "System.String")).ToList();
        if (loads.Count != 1) throw new InvalidOperationException("FlightDeck.LoadStateFromFile(IniHandler, string) is not one method");
        var body = loads[0].Body;
        var code = body.Instructions;
        var targets = new HashSet<Instruction>();
        foreach (var i in code) {
            if (i.Operand is Instruction t) targets.Add(t);
            else if (i.Operand is Instruction[] many) foreach (var m in many) targets.Add(m);
        }
        foreach (var h in body.ExceptionHandlers) {
            targets.Add(h.TryStart); targets.Add(h.HandlerStart);
            if (h.FilterStart != null) targets.Add(h.FilterStart);
        }
        var news = code.Where(i => i.OpCode == OpCodes.Newobj && i.Operand is MethodReference c && c.DeclaringType.FullName == "SeaPower.PendingLaunchTask" &&
            ParameterTypes(c, "SeaPower.FlightDeck", "SeaPower.VehicleTypeOnBoard", "SeaPower.Loadout", "SeaPower.Squadron", "System.String",
                "SeaPower.LaunchTaskParameters", "System.Single", "System.Boolean")).ToList();
        if (news.Count != 1) throw new InvalidOperationException("Inspected 261216 LoadStateFromFile has " + news.Count + " PendingLaunchTask constructions, not 1");
        var store = news[0].Next;
        if (store?.OpCode != OpCodes.Stloc_S || store.Operand is not VariableDefinition task || task.VariableType.FullName != "SeaPower.PendingLaunchTask" ||
            store.Next == null || targets.Contains(store) || targets.Contains(store.Next))
            throw new InvalidOperationException("Inspected 261216 LoadStateFromFile no longer stores the new PendingLaunchTask with stloc.s before a plain instruction");
        // The key: stloc.s K after String.Concat(<type>, index.ToString()),
        // then doesKeyExist(sectionName, K), as the game's SaveTask writes it.
        var keys = new List<VariableDefinition>();
        foreach (var i in code.TakeWhile(i => i != news[0])) {
            if (i.OpCode != OpCodes.Callvirt || i.Operand is not MethodReference exists || exists.DeclaringType.FullName != "SeaPower.IniHandler" ||
                exists.Name != "doesKeyExist" || !ParameterTypes(exists, "System.String", "System.String")) continue;
            if (i.Previous?.OpCode != OpCodes.Ldloc_S || i.Previous.Operand is not VariableDefinition key || key.VariableType.FullName != "System.String") continue;
            var stored = code.FirstOrDefault(s => s.OpCode == OpCodes.Stloc_S && s.Operand == key);
            if (stored?.Previous?.Operand is MethodReference concat && concat.DeclaringType.FullName == "System.String" && concat.Name == "Concat" &&
                ParameterTypes(concat, "System.String", "System.String") && stored.Previous.Previous?.Operand is MethodReference text &&
                text.DeclaringType.FullName == "System.Int32" && text.Name == "ToString" && text.Parameters.Count == 0)
                keys.Add(key);
        }
        if (keys.Distinct().Count() != 1) throw new InvalidOperationException("Inspected 261216 LoadStateFromFile has " + keys.Distinct().Count() + " task keys, not 1");
        var keyLocal = keys[0];
        // The transpiler takes the FIRST load that prints as "ldloc.s K (": it
        // must be that key, in short form, and no branch may land on it (its
        // labels are copied with it).
        var first = code.FirstOrDefault(i => (i.OpCode == OpCodes.Ldloc_S || i.OpCode == OpCodes.Ldloc) && i.Operand == keyLocal);
        if (first == null || first.OpCode != OpCodes.Ldloc_S || targets.Contains(first) || keyLocal.Index > 255 || task.Index > 255)
            throw new InvalidOperationException("Inspected 261216 LoadStateFromFile key load is not a plain first ldloc.s");
        ClmSpawnPathAnchors(native);
        return keyLocal.Index;
    }

    // A1 (compatibility review, 20 Dec 2026). The ClmBeta adapter makes every
    // patch of Loadout Manager Beta live, not only the LoadStateFromFile one it
    // fixes, so the editor's other transpilers on this build's spawn path must
    // still find what they were written against. Each matches by position or
    // by the first hit, the way LoadStateFromFile broke. Read 20 Dec 2026 from
    // LoadoutManagerBeta 694e86cf against Seapower-Scripts adc9a567; every
    // anchor below held. If one does not, ClmNative throws, the adapter is not
    // applied and the editor loads exactly as published (on 261216 its
    // LoadStateFromFile transpiler then fails and it unpatches itself).
    //  - SaveAndLoad.AircraftLoad / HelicoptersLoad on the MoveNext of the one
    //    SceneCreator state machine named <initAircraft> / <initHelicopters>
    //    (d__144 / d__146): it copies the four instructions 7 to 4 before the
    //    call to ReadAndParseSharedUnitData (ldarg.0; ldfld ini; ldarg.0;
    //    ldfld <pvKey>) and inserts them with a call to
    //    LoadoutLoader.GenerateSavefile(IniHandler, string) after the first
    //    callvirt Stopwatch.Stop. That call must come before that Stop.
    //  - SaveObjectReference on loadAircraftFromInternalResources and
    //    loadHelicopterFromInternalResources: after the first stfld
    //    ObjectBaseParameters._baseObject it inserts a copy of the instruction
    //    before it (a local load, the new unit), the last "ldloc.0; ldfld
    //    <parameters>" pair before it and a call to
    //    LoadoutAssignments.CheckSaves(ObjectBase, ObjectBaseParameters).
    //  - PatchFuckinTypeOfSensorSystemRadar on WeaponBase.ActivateNonLaserGuidanceSystem
    //    (its first existing name on 261216), WeaponSystem.EndEngageTask,
    //    Submarine.toggleRadarMast, RadiationSeeker.getTargetSensorSystemPosition
    //    and DM_Sensors.RadarSetupWindow: it rewrites each
    //    "callvirt GetType; ldtoken SensorSystemRadar; call GetTypeFromHandle;
    //    call op_Equality" into an isinst test (10 sites).
    //  - INIPatcher.PatchUnitMetadataProvider: the first "<>c" type with a
    //    <GetIniNames> method (UnitMetadataProvider's own); it copies the
    //    lambda's first four instructions (ldarg.1; ldstr; callvirt EndsWith;
    //    brtrue) for "_loadouts.ini" and branches to the instruction two or more
    //    branches already reach. Its TargetMethod calls
    //    AccessTools.Method(type, null) on every earlier "<>c" type: the 374
    //    "AccessTools.Method: name is null" warnings in the 19 Dec Keel log are
    //    the 374 "<>c" types before UnitMetadataProvider's in this build; noise,
    //    no fault.
    internal static void ClmSpawnPathAnchors(ModuleDefinition native)
    {
        var scene = native.GetType("SeaPower.SceneCreator") ?? throw new InvalidOperationException("SeaPower.SceneCreator is missing");
        foreach (string prefix in new[] { "<initAircraft>", "<initHelicopters>" }) {
            var machines = Types(native.Types).Where(t => t.Name.Contains(prefix)).ToList();
            var move = machines.Count == 1 ? machines[0].Methods.Where(m => m.Name == "MoveNext" && m.HasBody).ToList() : new List<MethodDefinition>();
            if (machines.Count != 1 || machines[0].DeclaringType != scene || move.Count != 1)
                throw new InvalidOperationException("Inspected 261216 has " + machines.Count + " " + prefix + " state machines, not SceneCreator's one");
            var code = move[0].Body.Instructions;
            bool IsRead(Instruction i) => i.OpCode == OpCodes.Call && i.Operand is MethodReference m && m.DeclaringType.FullName == "SeaPower.SceneCreator" && m.Name == "ReadAndParseSharedUnitData";
            int read = ClmIndex(code, IsRead);
            int stop = ClmIndex(code, i => i.OpCode == OpCodes.Callvirt && i.Operand is MethodReference m && m.DeclaringType.FullName == "System.Diagnostics.Stopwatch" && m.Name == "Stop");
            if (read < 7 || stop <= read || code.Count(IsRead) != 1)
                throw new InvalidOperationException("Inspected 261216 " + prefix + " MoveNext no longer calls ReadAndParseSharedUnitData once before its first Stopwatch.Stop");
            if (code[read - 7].OpCode != OpCodes.Ldarg_0 || code[read - 6].OpCode != OpCodes.Ldfld || (code[read - 6].Operand as FieldReference)?.FieldType.FullName != "SeaPower.IniHandler" ||
                code[read - 5].OpCode != OpCodes.Ldarg_0 || code[read - 4].OpCode != OpCodes.Ldfld || (code[read - 4].Operand as FieldReference)?.FieldType.FullName != "System.String")
                throw new InvalidOperationException("Inspected 261216 " + prefix + " MoveNext: the four instructions the editor copies are not ldarg.0; ldfld IniHandler; ldarg.0; ldfld string");
            // The editor inserts the same four instruction objects a second
            // time (List.GetRange): none may carry a label or an exception
            // block, and no branch may land where they go.
            var landed = new HashSet<Instruction>(code.Select(i => i.Operand).OfType<Instruction>().Concat(code.Select(i => i.Operand).OfType<Instruction[]>().SelectMany(x => x)));
            foreach (var h in move[0].Body.ExceptionHandlers) { landed.Add(h.TryStart); landed.Add(h.TryEnd); landed.Add(h.HandlerStart); landed.Add(h.HandlerEnd); if (h.FilterStart != null) landed.Add(h.FilterStart); }
            if (Enumerable.Range(read - 7, 4).Any(k => landed.Contains(code[k])) || stop + 1 >= code.Count || landed.Contains(code[stop + 1]))
                throw new InvalidOperationException("Inspected 261216 " + prefix + " MoveNext: a branch or exception block lands on the instructions the editor copies or where it inserts them");
        }
        foreach (var (typeName, methodName) in new[] { ("SeaPower.AircraftLoader", "loadAircraftFromInternalResources"), ("SeaPower.HelicopterLoader", "loadHelicopterFromInternalResources") }) {
            var loads = native.GetType(typeName)?.Methods.Where(m => m.Name == methodName && m.HasBody).ToList() ?? new List<MethodDefinition>();
            if (loads.Count != 1) throw new InvalidOperationException("Inspected 261216 " + typeName + "." + methodName + " is not one method");
            var code = loads[0].Body.Instructions;
            int pair = -1, store = -1;
            for (int k = 0; k < code.Count; k++) {
                if (code[k].OpCode == OpCodes.Ldloc_0 && k + 1 < code.Count && code[k + 1].OpCode == OpCodes.Ldfld) pair = k;
                else if (code[k].OpCode == OpCodes.Stfld && code[k].Operand is FieldReference f && f.DeclaringType.FullName == "SeaPower.ObjectBaseParameters" && f.Name == "_baseObject" && pair >= 0) { store = k; break; }
            }
            var copied = store > 0 ? code[store - 1] : null;
            bool localLoad = copied != null && (copied.OpCode == OpCodes.Ldloc_0 || copied.OpCode == OpCodes.Ldloc_1 || copied.OpCode == OpCodes.Ldloc_2 || copied.OpCode == OpCodes.Ldloc_3 ||
                copied.OpCode == OpCodes.Ldloc_S || copied.OpCode == OpCodes.Ldloc);
            string parameters = store > 0 ? (code[pair + 1].Operand as FieldReference)?.FieldType.FullName : null;
            if (!localLoad || (parameters != "SeaPower.AircraftParameters" && parameters != "SeaPower.HelicopterParameters"))
                throw new InvalidOperationException("Inspected 261216 " + methodName + ": the unit stored in _baseObject or the parameters the editor loads changed");
        }
        var radarTargets = new[] {
            ("SeaPower.WeaponBase", new[] { "activateGuidingSystem", "ActivateRadarGuidanceSystem", "ActivateNonLaserGuidanceSystem" }),
            ("SeaPower.WeaponSystem", new[] { "EndEngageTask" }), ("SeaPower.Submarine", new[] { "toggleRadarMast" }),
            ("SeaPower.RadiationSeeker", new[] { "getTargetSensorSystemPosition" }), ("SeaPower.DM_Sensors", new[] { "RadarSetupWindow" }) };
        int radarSites = 0;
        foreach (var (typeName, names) in radarTargets) {
            var type = native.GetType(typeName) ?? throw new InvalidOperationException(typeName + " is missing");
            var target = names.Select(n => type.Methods.Where(m => m.Name == n && m.HasBody).ToList()).FirstOrDefault(found => found.Count > 0);
            if (target == null || target.Count != 1) throw new InvalidOperationException("Inspected 261216 " + typeName + " radar-type target is not one method");
            var code = target[0].Body.Instructions;
            for (int k = 0; k < code.Count - 2; k++) {
                if (code[k].OpCode != OpCodes.Ldtoken || (code[k].Operand as TypeReference)?.FullName != "SeaPower.SensorSystemRadar") continue;
                radarSites++;
                if (k == 0 || !(code[k - 1].Operand is MethodReference g && g.Name == "GetType" && g.DeclaringType.FullName == "System.Object") ||
                    !(code[k + 1].Operand is MethodReference h && h.Name == "GetTypeFromHandle") || !(code[k + 2].Operand is MethodReference e && e.Name == "op_Equality" && e.DeclaringType.FullName == "System.Type"))
                    throw new InvalidOperationException("Inspected 261216 " + typeName + ": a SensorSystemRadar type test is not GetType() == typeof(SensorSystemRadar)");
            }
        }
        if (radarSites != 10) throw new InvalidOperationException("Inspected 261216 has " + radarSites + " SensorSystemRadar type tests on the editor's targets, not 10");
        var closures = Types(native.Types).Where(t => t.Name == "<>c" && t.Methods.Any(m => m.Name.Contains("<GetIniNames>"))).ToList();
        var lambda = closures.Count == 1 ? closures[0].Methods.Where(m => m.Name.Contains("<GetIniNames>") && m.HasBody).ToList() : new List<MethodDefinition>();
        if (closures.Count != 1 || closures[0].DeclaringType?.FullName != "SeaPower.UnitMetadataProvider" || lambda.Count != 1)
            throw new InvalidOperationException("Inspected 261216 <GetIniNames> lambda is not UnitMetadataProvider's one");
        var body = lambda[0].Body.Instructions;
        var reached = body.Select(i => i.Operand).OfType<Instruction>().GroupBy(i => i).Count(g => g.Count() > 1);
        if (body.Count < 5 || body[0].OpCode != OpCodes.Ldarg_1 || body[1].OpCode != OpCodes.Ldstr || !(body[2].Operand is MethodReference ends && ends.Name == "EndsWith") ||
            body[3].OpCode != OpCodes.Brtrue_S || reached < 1)
            throw new InvalidOperationException("Inspected 261216 <GetIniNames> lambda no longer starts with the file-name test the editor copies");
    }

    private static int ClmIndex(Mono.Collections.Generic.Collection<Instruction> code, Func<Instruction, bool> match)
    {
        for (int k = 0; k < code.Count; k++) if (match(code[k])) return k;
        return -1;
    }

    private static bool ClmSelectorRewriteCall(AdapterScope scope, TypeDefinition type, MethodDefinition method, Instruction instruction, MethodReference call)
    {
        if (call.DeclaringType.FullName != "System.Reflection.Assembly" || call.Name != "LoadFile") return false;
        if (type.FullName != "LoadoutSelector.Main" || method.Name != "TriggerModLoad" || call.HasThis || instruction.OpCode != OpCodes.Call ||
            call.ReturnType.FullName != "System.Reflection.Assembly" || !ParameterTypes(call, "System.String"))
            throw new InvalidOperationException("Uninspected Assembly.LoadFile in " + type.FullName + "::" + method.Name);
        instruction.Operand = scope.Module.ImportReference(typeof(global::MNO.Compat.Paths).GetMethod(nameof(global::MNO.Compat.Paths.LoadPreparedOrFile)));
        scope.Count("companion-load");
        return true;
    }

    private static bool ClmBetaRewriteCall(AdapterScope scope, TypeDefinition type, MethodDefinition method, Instruction instruction, MethodReference call)
    {
        if (call.DeclaringType.FullName != "SeaPower.FlightDeck" || call.Name != "createLaunchTask") return false;
        if (type.FullName != "LoadoutManager.LoadoutUI" || method.Name != "LaunchAircraft" || !call.HasThis || instruction.OpCode != OpCodes.Callvirt ||
            call.ReturnType.FullName != "SeaPower.PendingLaunchTask" ||
            !ParameterTypes(call, "SeaPower.VehicleTypeOnBoard", "SeaPower.Loadout", "SeaPower.Squadron", "System.String",
                "SeaPower.LaunchTaskParameters", "System.Boolean", "System.Single"))
            throw new InvalidOperationException("Uninspected Custom Loadout Editor launch task call in " + type.FullName + "::" + method.Name);
        AppendDefaults(scope.Module, scope.Native, method, instruction, call, "launch-task-arity");
        scope.Count("launch-task-arity");
        return true;
    }

    // The transpiler's two picks. Returns false: the shared rules still run
    // over the method (none apply to it).
    private static bool ClmBetaRewriteMethod(AdapterScope scope, TypeDefinition type, MethodDefinition method)
    {
        if (type.FullName != ClmTranspilerType || method.Name != "LoadStateFromFile") return false;
        int key = ClmNative(scope.Native);
        var code = method.Body.Instructions;
        var marks = code.Where(i => i.OpCode == OpCodes.Ldstr && Equals(i.Operand, "ldloc.s 10")).ToList();
        if (marks.Count != 1 || marks[0].Next?.OpCode != OpCodes.Callvirt || (marks[0].Next.Operand as MethodReference)?.Name != "StartsWith")
            throw new InvalidOperationException("Uninspected Custom Loadout Editor key pick in " + type.FullName + "::" + method.Name);
        marks[0].Operand = "ldloc.s " + key.ToString(System.Globalization.CultureInfo.InvariantCulture) + " (";
        scope.Count("pending-task-key");

        // ldloc.0 list; ldloc.s i; ldc.i4.3; add; callvirt get_Item; newobj CodeInstruction(CodeInstruction)
        var picks = new List<Instruction>();
        foreach (var i in code) {
            if (i.OpCode == OpCodes.Ldc_I4_3 && i.Previous?.OpCode == OpCodes.Ldloc_S && i.Previous.Previous?.OpCode == OpCodes.Ldloc_0 &&
                i.Next?.OpCode == OpCodes.Add && i.Next.Next?.OpCode == OpCodes.Callvirt && (i.Next.Next.Operand as MethodReference)?.Name == "get_Item" &&
                i.Next.Next.Next?.OpCode == OpCodes.Newobj && i.Next.Next.Next.Operand is MethodReference copy &&
                copy.DeclaringType.FullName == "HarmonyLib.CodeInstruction" && ParameterTypes(copy, "HarmonyLib.CodeInstruction"))
                picks.Add(i);
        }
        var withOperand = code.Select(i => i.Operand).OfType<MethodReference>().FirstOrDefault(m => m.DeclaringType.FullName == "HarmonyLib.CodeInstruction" &&
            m.Name == ".ctor" && ParameterTypes(m, "System.Reflection.Emit.OpCode", "System.Object"));
        var ldlocS = code.Select(i => i.Operand).OfType<FieldReference>().FirstOrDefault(f => f.DeclaringType.FullName == "System.Reflection.Emit.OpCodes" && f.Name == "Ldloc_S");
        if (picks.Count != 1 || withOperand == null || ldlocS == null)
            throw new InvalidOperationException("Uninspected Custom Loadout Editor task pick in " + type.FullName + "::" + method.Name);
        var three = picks[0];
        var listLoad = three.Previous.Previous;
        if (code.Any(i => i.Operand == listLoad || (i.Operand is Instruction[] many && many.Contains(listLoad))) ||
            method.Body.ExceptionHandlers.Any(h => h.TryStart == listLoad || h.HandlerStart == listLoad || h.FilterStart == listLoad))
            throw new InvalidOperationException("Custom Loadout Editor task pick is a branch target");
        var codeInstruction = ((MethodReference)three.Next.Next.Next.Operand).DeclaringType;
        var operand = new FieldReference("operand", scope.Module.TypeSystem.Object, codeInstruction);
        var il = method.Body.GetILProcessor();
        il.InsertBefore(listLoad, il.Create(OpCodes.Ldsfld, ldlocS));
        three.OpCode = OpCodes.Ldc_I4_1;
        il.InsertAfter(three.Next.Next, il.Create(OpCodes.Ldfld, operand));
        three.Next.Next.Next.Next.Operand = withOperand;
        scope.Count("pending-task-load");
        return false;
    }
}
