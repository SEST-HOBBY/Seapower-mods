using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using AnchorChain;
using HarmonyLib;
using Mono.Cecil;
using SeaPower;

static partial class BetaApiTests
{
    // MV-22 Deck Operations 1.1.37 (fcbe4762) on 0.9.3-261123: the one
    // reflective lookup that 261123 no longer answers, Utils.GetLoadouts by
    // (IniHandler), asks for (IniHandler, bool) instead. The adapted entry
    // point then runs here against the real game assembly and asks Harmony
    // for every patch the author wrote.
    static void R6_OspreyDeckOps(R6Context context)
    {
        string folder = Path.Combine(context.Workshop, "3806466625");
        string source = Path.Combine(folder, "OspreyDeckOps.dll"), library = Path.Combine(folder, "OspreyMechanics.dll");
        string prepared = InteropPrepared(context, source, "fcbe476223a1cc394911f0bd82451da810949f9791b73b2a3f0902641e3e406e",
            "OspreyDeckOps", "OspreyDeckOpsAudit");
        if (prepared == null) return;
        var loadouts = typeof(Utils).GetMethods(InteropAll).Where(m => m.Name == "GetLoadouts").ToList();
        Check(loadouts.Count == 1 && loadouts[0].IsStatic &&
            loadouts[0].GetParameters().Select(p => p.ParameterType).SequenceEqual(new[] { typeof(IniHandler), typeof(bool) }) &&
            loadouts[0].GetParameters()[1].IsOptional && Equals(loadouts[0].GetParameters()[1].DefaultValue, false) &&
            loadouts[0].ReturnType == typeof(Dictionary<string, Loadout>),
            "On 261123 the only Utils.GetLoadouts is (IniHandler, [opt] bool addDefault = false)");
        Check(AccessTools.Method(typeof(Utils), "GetLoadouts", new[] { typeof(IniHandler) }) == null,
            "The author's lookup, Utils.GetLoadouts by (IniHandler), finds nothing on 261123");
        Check(AccessTools.Method(typeof(Utils), "GetLoadouts", new[] { typeof(IniHandler), typeof(bool) }) == loadouts[0],
            "The adapted lookup, Utils.GetLoadouts by (IniHandler, bool), finds the 261123 method");
        using (var author = ModuleDefinition.ReadModule(source, new ReaderParameters { AssemblyResolver = context.Resolver }))
        using (var adapted = ModuleDefinition.ReadModule(prepared, new ReaderParameters { AssemblyResolver = context.Resolver })) {
            Check(author.AssemblyReferences.Any(r => r.Name == "OspreyMechanics"), "Osprey Deck Ops references Osprey Mechanics by name");
            var changed = InteropChangedMethods(author, adapted, "Osprey Deck Ops");
            Check(changed.SequenceEqual(new[] { "Mod::TriggerEntryPoint" }), "Only Mod.TriggerEntryPoint differs from the author's (actual: " + string.Join(", ", changed) + ")");
            Check(!InteropLocationMethods(adapted).Any(), "Osprey Deck Ops reads no Assembly.Location");
            Check(!Types(adapted.Types).SelectMany(t => t.Methods).Where(m => m.HasBody).SelectMany(m => m.Body.Instructions)
                    .Any(i => i.Operand is MemberReference r && r.DeclaringType?.FullName == typeof(BetaCompatibilityCalls).FullName),
                "Adapted Osprey Deck Ops calls no SEST bridge");
            // The entry point is the author's, with five instructions added after
            // the first array element and the array one longer.
            string[] Shape(MethodDefinition method) => method.Body.Instructions.Select(i => {
                string op = i.OpCode.Name.EndsWith(".s", StringComparison.Ordinal) ? i.OpCode.Name.Substring(0, i.OpCode.Name.Length - 2) : i.OpCode.Name;
                return i.Operand == null || i.Operand is Mono.Cecil.Cil.Instruction || i.Operand is Mono.Cecil.Cil.Instruction[] ? op : op + " " + i.Operand;
            }).ToArray();
            var written = Shape(author.GetType("OspreyDeckOps.Mod").Methods.Single(m => m.Name == "TriggerEntryPoint")).ToList();
            var actual = Shape(adapted.GetType("OspreyDeckOps.Mod").Methods.Single(m => m.Name == "TriggerEntryPoint")).ToList();
            int at = written.IndexOf("ldstr GetLoadouts");
            Check(at > 0 && written.Count(x => x == "ldstr GetLoadouts") == 1 && actual.IndexOf("ldstr GetLoadouts") == at &&
                written[at + 1] == "ldc.i4.1" && actual[at + 1] == "ldc.i4.2" && actual.Count == written.Count + 5,
                "The GetLoadouts lookup builds a two-element Type[] in place of the author's one");
            Check(actual.Skip(at + 9).Take(5).SequenceEqual(new[] { "ldloc V_9", "ldc.i4.1", "ldtoken System.Boolean",
                    "call System.Type System.Type::GetTypeFromHandle(System.RuntimeTypeHandle)", "stelem.ref" }),
                "The second element is typeof(bool): " + string.Join(" | ", actual.Skip(at + 9).Take(5)));
            actual.RemoveRange(at + 9, 5); actual[at + 1] = "ldc.i4.1";
            Check(actual.SequenceEqual(written), "Every other instruction of Mod.TriggerEntryPoint is the author's");
            var readyUp = adapted.GetType("OspreyDeckOps.Hooks").Methods.Single(m => m.Name == "DeckLoadoutsReadyUp");
            Check(readyUp.Parameters.Select(p => p.Name + ":" + p.ParameterType.FullName).SequenceEqual(new[] { "__0:SeaPower.IniHandler",
                    "__result:System.Collections.Generic.Dictionary`2<System.String,SeaPower.Loadout>" }),
                "The author's GetLoadouts postfix binds the first argument and the result, so the added bool does not move it");
        }
        // Each call returns its own copies, for either addDefault value, so the
        // ready-up times the postfix writes never reach the game's cache.
        var nativeBody = PatchProcessor.GetOriginalInstructions(loadouts[0]);
        Check(nativeBody.Count(i => i.opcode == System.Reflection.Emit.OpCodes.Newobj && i.operand is ConstructorInfo c &&
                c.DeclaringType == typeof(Loadout) && c.GetParameters().Select(p => p.ParameterType).SequenceEqual(new[] { typeof(Loadout) })) == 1 &&
            nativeBody[nativeBody.Count - 2].opcode == System.Reflection.Emit.OpCodes.Ldloc_3 && nativeBody.Last().opcode == System.Reflection.Emit.OpCodes.Ret,
            "Utils.GetLoadouts on 261123 returns a new dictionary of copied loadouts");

        // The deck code runs beside the adapted Osprey Mechanics image.
        string mechanics = BetaAssemblyPolicy.Prepare(library, context.Native, context.Cache, _ => { });
        Check(mechanics != null && mechanics != library, "Osprey Mechanics is adapted beside its deck code");
        var rig = Assembly.LoadFile(mechanics);
        var assembly = Assembly.LoadFile(prepared);
        Check(BetaAssemblyPolicy.OriginalLocation(assembly) == source, "Osprey Deck Ops original asset provenance retained");
        Check(assembly.GetTypes().Length >= 6, "Adapted Osprey Deck Ops completes CLR type discovery on 261123");
        Check(assembly.GetReferencedAssemblies().Any(r => r.Name == "OspreyMechanics") &&
            assembly.GetType("OspreyDeckOps.Hooks", true).GetMethod("IsOspreyName", InteropAll).GetMethodBody() != null,
            "Adapted Osprey Deck Ops still names Osprey Mechanics");
        OspreyDeckOpsEntryPoint(assembly, rig);
        InteropRejects(source, context, "OspreyDeckOpsAdapter", "OspreyDeckOps.Mod", "TriggerEntryPoint",
            method => method.Body.Instructions.Single(i => i.OpCode == Mono.Cecil.Cil.OpCodes.Ldtoken && i.Operand is TypeReference t && t.FullName == "SeaPower.IniHandler")
                .Operand = method.Module.ImportReference(typeof(SimpleObjectParameters)),
            "Osprey loadout lookup with another parameter list");
        InteropRejects(source, context, "OspreyDeckOpsAdapter", "OspreyDeckOps.Hooks", "WarnRouteOnce",
            method => method.Body.GetILProcessor().InsertBefore(method.Body.Instructions.Last(),
                Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldstr, "GetLoadouts")),
            "Osprey loadout lookup outside Mod.TriggerEntryPoint");
    }

    static readonly List<string> ospreyDeckLog = new List<string>();
    static readonly List<(MethodBase Target, string Kind, MethodInfo Hook)> ospreyDeckPatches = new List<(MethodBase, string, MethodInfo)>();
    // Debug.Log needs the Unity player; the test keeps the text instead.
    public static bool OspreyDeckLogLine(object message) { ospreyDeckLog.Add(message?.ToString() ?? ""); return false; }
    // A real detour compiles the game method, and that runs static constructors
    // which need the Unity player (Globals reads Application.persistentDataPath).
    // The test records what the author's code asks Harmony to patch instead.
    public static bool OspreyDeckRecordPatch(Harmony __instance, MethodBase original, HarmonyMethod prefix, HarmonyMethod postfix,
        HarmonyMethod transpiler, HarmonyMethod finalizer, ref MethodInfo __result)
    {
        if (__instance.Id != "local.mv22.deckops") return true;
        if (original == null) throw new ArgumentNullException(nameof(original), "Null method for " + __instance.Id);
        foreach (var (kind, hook) in new[] { ("prefix", prefix), ("postfix", postfix), ("transpiler", transpiler), ("finalizer", finalizer) })
            if (hook != null) ospreyDeckPatches.Add((original, kind, hook.method));
        __result = null;
        return false;
    }

    // Why Harmony could not bind one hook parameter to its target, or null.
    // These are Harmony's own injection rules for the names the author uses.
    static string OspreyDeckBinding(MethodBase target, ParameterInfo parameter)
    {
        Type type = parameter.ParameterType.IsByRef ? parameter.ParameterType.GetElementType() : parameter.ParameterType;
        var arguments = target.GetParameters();
        string name = parameter.Name;
        if (name == "__state" || name == "__exception") return null;
        if (name == "__instance") return !target.IsStatic && type.IsAssignableFrom(target.DeclaringType) ? null : "no instance of " + type.Name;
        if (name == "__result")
            return target is MethodInfo method && method.ReturnType != typeof(void) && type.IsAssignableFrom(method.ReturnType) ? null : "result is not " + type.Name;
        if (name.StartsWith("___", StringComparison.Ordinal)) {
            var field = AccessTools.Field(target.DeclaringType, name.Substring(3));
            return field != null && field.FieldType == type ? null : "no field " + name.Substring(3) + " of type " + type.Name;
        }
        if (name.StartsWith("__", StringComparison.Ordinal) && int.TryParse(name.Substring(2), out int index))
            return index < arguments.Length && arguments[index].ParameterType == type ? null : "argument " + index + " is not " + type.Name;
        return arguments.Any(a => a.Name == name && a.ParameterType == type) ? null : "no argument " + type.Name + " " + name;
    }

    // Runs the adapted Mod.TriggerEntryPoint as the loader does. Every lookup
    // goes to the real 261123 game assembly, and every patch the author's code
    // then asks for is recorded and checked against its target.
    static void OspreyDeckOpsEntryPoint(Assembly assembly, Assembly rig)
    {
        const string owner = "local.mv22.deckops";
        var quiet = new Harmony("sest.beta-api-tests.osprey-deck");
        try {
            var line = new HarmonyMethod(typeof(BetaApiTests).GetMethod(nameof(OspreyDeckLogLine), InteropAll));
            foreach (string level in new[] { "Log", "LogWarning", "LogError" })
                quiet.Patch(typeof(UnityEngine.Debug).GetMethod(level, new[] { typeof(object) }), prefix: line);
            var patch = typeof(Harmony).GetMethods().Single(m => m.Name == "Patch" && m.GetParameters().Length == 6);
            quiet.Patch(patch, prefix: new HarmonyMethod(typeof(BetaApiTests).GetMethod(nameof(OspreyDeckRecordPatch), InteropAll)));
            var mod = assembly.GetType("OspreyDeckOps.Mod", true);
            Check(typeof(IAnchorChainMod).IsAssignableFrom(mod), "OspreyDeckOps.Mod is an Anchor Chain plugin");
            Exception failure = null;
            try { mod.GetMethod("TriggerEntryPoint").Invoke(Activator.CreateInstance(mod), null); }
            catch (TargetInvocationException ex) { failure = ex.InnerException; }
            string log = string.Join(" | ", ospreyDeckLog);
            foreach (string entry in ospreyDeckLog) Console.WriteLine("Osprey Deck Ops log: " + entry);
            Check(failure == null, "The adapted entry point finds all five patch targets and returns: " + failure + " | " + log);
            Check(ospreyDeckLog.Count(x => x == "[MV-22 Deck Operations] 1.1.37 loaded; shared cached identity lookup; deck routing and native armed loadouts preserved.") == 1,
                "The author's own loaded line is logged once: " + log);
            Check(!ospreyDeckLog.Any(x => x.Contains("Patches disabled") || x.Contains("Patch cleanup failed") || x.Contains("diagnostics disabled")),
                "No MV-22 deck patch set switches itself off on 261123: " + log);
            var installed = ospreyDeckPatches.GroupBy(p => p.Target).Select(g => g.Key.DeclaringType.Name + "." + g.Key.Name + ":" +
                string.Concat(g.Select(p => " " + p.Kind + "=" + p.Hook.DeclaringType.Name + "." + p.Hook.Name))).OrderBy(x => x, StringComparer.Ordinal).ToList();
            var expected = new[] {
                "AlignAtElevator.get_IsFinished: prefix=CarrierEngineStop.BeforeFinished",
                "AlignAtElevator.onEnter: postfix=DeckDiagnostics.PhaseEntered",
                "ClearRunway.GetTaxiPath: prefix=WaspRecovery.Begin finalizer=WaspRecovery.End",
                "ClearRunway.onEnter: postfix=DeckDiagnostics.PhaseEntered",
                "DeSpawn.onEnter: prefix=DeckDiagnostics.PhaseEntered",
                "Elevator.getLaunchPoint: prefix=Hooks.LaunchPointPrefix",
                "EmbarkElevator.onEnter: postfix=DeckDiagnostics.PhaseEntered",
                "FlightDeck.FindValidRoutes: postfix=WaspRecovery.Repair",
                "FlightDeck.OnUpdate: postfix=DeckDiagnostics.SlowDeckUpdate",
                "FlightDeck.getObjectToLaunch: prefix=DeckDiagnostics.CreateBegin postfix=DeckDiagnostics.CreateEnd",
                "HandlePendingLaunchTask..ctor: postfix=Hooks.PendingCtor",
                "LowerElevator.onEnter: postfix=DeckDiagnostics.PhaseEntered",
                "OpenHangarDoors.onEnter: postfix=DeckDiagnostics.PhaseEntered",
                "PreFlightAnim.onEnter: postfix=DeckDiagnostics.PhaseEntered",
                "RaiseElevator.onEnter: postfix=DeckDiagnostics.PhaseEntered",
                "Rollout.onEnter: postfix=DeckDiagnostics.PhaseEntered",
                "SimpleObjectParameters.LoadLoadouts: postfix=Hooks.SimpleLoadoutsReadyUp",
                "Spawn.onEnter: postfix=DeckDiagnostics.PhaseEntered",
                "Spawn.onUpdate: postfix=DeckDiagnostics.SpawnWaiting",
                "TaxiToLaunchPoint.TryGetLaunchPoint: prefix=Hooks.WaitForHelipad",
                "TaxiToLaunchPoint.onEnter: postfix=DeckDiagnostics.PhaseEntered",
                "Utils.GetLoadouts: postfix=Hooks.DeckLoadoutsReadyUp" };
            Check(installed.SequenceEqual(expected), "The author's code asks for exactly its 22 patched methods on 261123: " + string.Join(" ; ", installed));
            Check(ospreyDeckPatches.All(p => p.Target.DeclaringType.Assembly == typeof(Utils).Assembly && p.Hook.DeclaringType.Assembly == assembly),
                "Every target is the game's own method and every hook is the adapted image's");
            var loadouts = ospreyDeckPatches.Single(p => p.Hook.Name == "DeckLoadoutsReadyUp").Target;
            Check(loadouts.GetParameters().Select(p => p.ParameterType).SequenceEqual(new[] { typeof(IniHandler), typeof(bool) }),
                "The ready-up postfix goes on Utils.GetLoadouts(IniHandler, bool)");
            var unbound = ospreyDeckPatches.SelectMany(p => p.Hook.GetParameters().Select(a => (p, a, why: OspreyDeckBinding(p.Target, a))))
                .Where(x => x.why != null).Select(x => x.p.Hook.Name + " on " + x.p.Target.DeclaringType.Name + "." + x.p.Target.Name + ": " + x.why).ToList();
            Check(ospreyDeckPatches.Sum(p => p.Hook.GetParameters().Length) == 50 && unbound.Count == 0,
                "Every hook parameter binds to its 261123 target (instance, result, argument index or name, private field): " + string.Join(" ; ", unbound));
        } finally {
            quiet.UnpatchSelf();
        }
        Check(!Harmony.GetAllPatchedMethods().Any(m => Harmony.GetPatchInfo(m)?.Owners.Any(o => o == owner || o == quiet.Id) == true),
            "No MV-22 deck patch and no test patch is left installed after the check");
        Check(AppDomain.CurrentDomain.GetAssemblies().Count(a => a.GetName().Name == "OspreyDeckOps") == 1 &&
            AppDomain.CurrentDomain.GetAssemblies().Where(a => a.GetName().Name == "OspreyMechanics").SequenceEqual(new[] { rig }),
            "One Osprey Deck Ops and one Osprey Mechanics assembly are loaded, the adapted images");
    }
}
