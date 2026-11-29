using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using AnchorChain;
using HarmonyLib;
using Mono.Cecil;
using SeaPower;
using UnityEngine;

static partial class BetaApiTests
{
    // Osprey Mechanics 1.1.46 (7761f0a9) on 0.9.3-261123: the hover flight's one
    // distance-based fuel burn becomes the native rate-based burn at the
    // author's floored hover speed, and the one reflective lookup that 261123
    // no longer answers, FixedWingFlightPhysics.GetMaxClimbPitch by (float,
    // bool), asks for (float, bool, float, float) instead. The adapted entry
    // point then runs here against the real game assembly and asks Harmony
    // for every patch the author wrote. Osprey Deck Ops beside it has its own
    // adapter (BetaApiTests.OspreyDeckOps.cs).
    static void R6_OspreyMechanics(R6Context context)
    {
        string folder = Path.Combine(context.Workshop, "3806466625");
        string source = Path.Combine(folder, "OspreyMechanics.dll"), deck = Path.Combine(folder, "OspreyDeckOps.dll");
        string prepared = InteropPrepared(context, source, "7761f0a92dba79076da23663fcf546590851e0ee826b1488e00cd77d83bb494e",
            "OspreyMechanics", "OspreyMechanicsAudit");
        if (prepared == null) return;
        Check(typeof(Aircraft).GetMethod("UpdateFuelConsumption", InteropAll, null, new[] { typeof(float) }, null) == null,
            "On 261123 Aircraft has no distance-based UpdateFuelConsumption(float)");
        var climb = typeof(FixedWingFlightPhysics).GetMethods(InteropAll).Where(m => m.Name == "GetMaxClimbPitch").ToList();
        Check(climb.Count == 1 && !climb[0].IsStatic && climb[0].ReturnType == typeof(float) &&
            climb[0].GetParameters().Select(p => p.ParameterType.Name + " " + p.Name).SequenceEqual(new[] {
                "Single speedTradeSecs", "Boolean applyClimbRateCap", "Single throttle", "Single tradeTo" }) &&
            climb[0].GetParameters().Skip(1).Select(p => p.IsOptional ? p.DefaultValue : null).SequenceEqual(new object[] { true, 1f, -1f }),
            "On 261123 the only GetMaxClimbPitch is (float speedTradeSecs, [opt] bool applyClimbRateCap = true, [opt] float throttle = 1, [opt] float tradeTo = -1)");
        Check(AccessTools.Method(typeof(FixedWingFlightPhysics), "GetMaxClimbPitch", new[] { typeof(float), typeof(bool) }) == null,
            "The author's lookup, GetMaxClimbPitch by (float, bool), finds nothing on 261123");
        Check(AccessTools.Method(typeof(FixedWingFlightPhysics), "GetMaxClimbPitch", new[] { typeof(float), typeof(bool), typeof(float), typeof(float) }) == climb[0],
            "The adapted lookup, GetMaxClimbPitch by (float, bool, float, float), finds the 261123 method");
        // The cruise climb the author's 30 s cap is for: GetDesiredPitch asks
        // once with 180 s and the climb-rate cap on, and twice with it off.
        var desired = PatchProcessor.GetOriginalInstructions(typeof(FixedWingFlightPhysics).GetMethod("GetDesiredPitch", InteropAll));
        var asks = Enumerable.Range(0, desired.Count).Where(i => Equals(desired[i].operand, climb[0])).ToList();
        int capOn = desired.FindIndex(i => i.opcode == System.Reflection.Emit.OpCodes.Ldc_R4 && Equals(i.operand, 180f));
        Check(asks.Count == 3 && capOn > 0 && capOn < asks[0] && desired[capOn + 1].opcode == System.Reflection.Emit.OpCodes.Ldc_I4_1 &&
            asks.Skip(1).All(i => desired[i - 3].opcode == System.Reflection.Emit.OpCodes.Ldc_I4_0),
            "GetDesiredPitch on 261123 asks for the cruise climb limit with 180 s and the climb-rate cap on, the request the author's hooks act on");
        using (var author = ModuleDefinition.ReadModule(source, new ReaderParameters { AssemblyResolver = context.Resolver }))
        using (var adapted = ModuleDefinition.ReadModule(prepared, new ReaderParameters { AssemblyResolver = context.Resolver })) {
            var changed = InteropChangedMethods(author, adapted, "Osprey Mechanics");
            Check(changed.SequenceEqual(new[] { "HoverFlight::Install", "HoverFlight::Physics" }),
                "Only HoverFlight.Install and HoverFlight.Physics differ from the author's (actual: " + string.Join(", ", changed) + ")");
            // Install is the author's, with ten instructions added after the
            // second array element and the array two longer.
            string[] Shape(MethodDefinition method) => method.Body.Instructions.Select(i => {
                string op = i.OpCode.Name.EndsWith(".s", StringComparison.Ordinal) ? i.OpCode.Name.Substring(0, i.OpCode.Name.Length - 2) : i.OpCode.Name;
                return i.Operand == null || i.Operand is Mono.Cecil.Cil.Instruction || i.Operand is Mono.Cecil.Cil.Instruction[] ? op : op + " " + i.Operand;
            }).ToArray();
            var written = Shape(author.GetType("OspreyRig.HoverFlight").Methods.Single(m => m.Name == "Install")).ToList();
            var actual = Shape(adapted.GetType("OspreyRig.HoverFlight").Methods.Single(m => m.Name == "Install")).ToList();
            int at = written.IndexOf("ldstr GetMaxClimbPitch");
            Check(at > 0 && written.Count(x => x == "ldstr GetMaxClimbPitch") == 1 && actual.IndexOf("ldstr GetMaxClimbPitch") == at &&
                written[at + 1] == "ldc.i4.2" && actual[at + 1] == "ldc.i4.4" && actual.Count == written.Count + 10,
                "The GetMaxClimbPitch lookup builds a four-element Type[] in place of the author's two");
            const string typeOf = "call System.Type System.Type::GetTypeFromHandle(System.RuntimeTypeHandle)";
            Check(actual.Skip(at + 14).Take(10).SequenceEqual(new[] { "ldloc.2", "ldc.i4.2", "ldtoken System.Single", typeOf, "stelem.ref",
                    "ldloc.2", "ldc.i4.3", "ldtoken System.Single", typeOf, "stelem.ref" }),
                "The third and fourth elements are typeof(float): " + string.Join(" | ", actual.Skip(at + 14).Take(10)));
            actual.RemoveRange(at + 14, 10); actual[at + 1] = "ldc.i4.2";
            Check(actual.SequenceEqual(written), "Every other instruction of HoverFlight.Install is the author's");
            var hooks = adapted.GetType("OspreyRig.HoverFlight").Methods.Where(m => m.Name == "CruiseClimbLimit" || m.Name == "CruiseClimbComputed")
                .Select(m => m.Name + "(" + string.Join(", ", m.Parameters.Select(p => p.ParameterType.FullName + " " + p.Name)) + ")").OrderBy(x => x, StringComparer.Ordinal);
            Check(hooks.SequenceEqual(new[] {
                    "CruiseClimbComputed(SeaPower.FixedWingFlightPhysics __instance, System.Single speedTradeSecs, System.Boolean applyClimbRateCap, System.Single __result)",
                    "CruiseClimbLimit(SeaPower.FixedWingFlightPhysics __instance, System.Single& speedTradeSecs, System.Boolean applyClimbRateCap)" }),
                "The author's climb pitch hooks bind the instance, the first two arguments by name and the result, so the two added floats do not move them");
            var body = adapted.GetType("OspreyRig.HoverFlight").Methods.Single(m => m.Name == "Physics").Body;
            var bridge = body.Instructions.Single(i => i.Operand is MethodReference c && c.Name == "OspreyHoverFuel");
            var reference = (MethodReference)bridge.Operand;
            Check(bridge.OpCode == Mono.Cecil.Cil.OpCodes.Call && reference.DeclaringType.FullName == typeof(BetaCompatibilityCalls).FullName &&
                bridge.Previous.OpCode == Mono.Cecil.Cil.OpCodes.Ldarg_0 &&
                (bridge.Previous.Previous.Operand as Mono.Cecil.Cil.VariableDefinition)?.Index == 9 &&
                bridge.Previous.Previous.Previous.OpCode == Mono.Cecil.Cil.OpCodes.Mul &&
                !body.Instructions.Any(i => i.Operand is MethodReference c && c.Name == "UpdateFuelConsumption"),
                "The hover burn passes distance, its sub-step and the physics to OspreyHoverFuel instead of UpdateFuelConsumption(float)");
            Check(body.Instructions.Count(i => i.Operand is MethodReference c && c.DeclaringType.FullName == typeof(BetaCompatibilityCalls).FullName) == 1,
                "The hover flight calls one SEST bridge");
        }
        // The deck code beside it has its own adapter and checks
        // (R6_OspreyDeckOps), which run first and load this same image.
        Check(BetaAssemblyPolicy.AdapterNames().Contains("OspreyDeckOps") && File.Exists(deck), "Osprey Deck Ops beside it is adapted by its own adapter");
        var assembly = Assembly.LoadFile(prepared);
        Check(BetaAssemblyPolicy.OriginalLocation(assembly) == source, "Osprey Mechanics original asset provenance retained");
        Check(assembly.GetTypes().Length > 20, "Adapted Osprey Mechanics completes CLR type discovery on 261123");
        var physicsStep = assembly.GetType("OspreyRig.HoverFlight", true).GetMethod("Physics", InteropAll);
        RuntimeHelpers.PrepareMethod(physicsStep.MethodHandle);
        Check(true, "Rewritten HoverFlight.Physics compiles on 261123");
        OspreyHoverFuelFixture();
        OspreyMechanicsEntryPoint(assembly);
        Check(AppDomain.CurrentDomain.GetAssemblies().Count(a => a.GetName().Name == "OspreyMechanics") == 1,
            "One Osprey Mechanics assembly is loaded, the adapted image");
        InteropRejects(source, context, "OspreyMechanicsAdapter", "OspreyRig.HoverFlight", "Install",
            method => method.Body.Instructions.Single(i => i.OpCode == Mono.Cecil.Cil.OpCodes.Ldtoken && i.Operand is TypeReference t && t.FullName == "System.Boolean")
                .Operand = method.Module.TypeSystem.Int32,
            "Osprey climb pitch lookup with another parameter list");
        InteropRejects(source, context, "OspreyMechanicsAdapter", "OspreyRig.HoverFlight", "SafeSeaFloor",
            method => method.Body.GetILProcessor().InsertBefore(method.Body.Instructions.Last(),
                Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldstr, "GetMaxClimbPitch")),
            "Osprey climb pitch lookup outside HoverFlight.Install");
        InteropRejects(source, context, "OspreyMechanicsAdapter", "OspreyRig.HoverFlight", "Physics",
            method => method.Body.Instructions.Single(i => i.Operand is MethodReference c && c.Name == "UpdateFuelConsumption").Previous.Previous.Operand =
                method.Body.Variables[8],
            "Osprey hover burn over another distance");
        InteropRejects(source, context, "OspreyMechanicsAdapter", "OspreyRig.HoverFlight", "SafeSeaFloor",
            method => method.Body.GetILProcessor().InsertBefore(method.Body.Instructions.Last(), Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Call,
                method.Module.GetType("OspreyRig.HoverFlight").Methods.Single(m => m.Name == "Physics").Body.Instructions
                    .Select(i => i.Operand).OfType<MethodReference>().Single(c => c.Name == "UpdateFuelConsumption"))),
            "Osprey distance burn outside HoverFlight.Physics");
    }

    sealed class OspreyRigLog : BepInEx.Logging.ILogListener
    {
        public readonly List<string> Lines = new List<string>();
        public void LogEvent(object sender, BepInEx.Logging.LogEventArgs e)
        {
            if (e.Source.SourceName == "OspreyMechanics") Lines.Add(e.Level + ": " + e.Data);
        }
        public void Dispose() { }
    }

    static readonly List<(MethodBase Target, string Kind, MethodInfo Hook)> ospreyRigPatches = new List<(MethodBase, string, MethodInfo)>();
    // A real detour compiles the game method, and that runs static constructors
    // which need the Unity player. The test records what the author's code asks
    // Harmony to patch instead, as R6_OspreyDeckOps does.
    public static bool OspreyRigRecordPatch(Harmony __instance, MethodBase original, HarmonyMethod prefix, HarmonyMethod postfix,
        HarmonyMethod transpiler, HarmonyMethod finalizer, ref MethodInfo __result)
    {
        if (__instance.Id != "local.mv22.source.mechanics") return true;
        if (original == null) throw new ArgumentNullException(nameof(original), "Null method for " + __instance.Id);
        foreach (var (kind, hook) in new[] { ("prefix", prefix), ("postfix", postfix), ("transpiler", transpiler), ("finalizer", finalizer) })
            if (hook != null) ospreyRigPatches.Add((original, kind, hook.method));
        __result = null;
        return false;
    }

    // Why Harmony could not bind one hook parameter to its target, or null.
    // As OspreyDeckBinding, but an argument may also be taken as a base type
    // (this image takes view models and MuseumEntry as object).
    static string OspreyRigBinding(MethodBase target, ParameterInfo parameter)
    {
        Type type = parameter.ParameterType.IsByRef ? parameter.ParameterType.GetElementType() : parameter.ParameterType;
        var arguments = target.GetParameters();
        string name = parameter.Name;
        bool Fits(Type argument) => argument == type || (!parameter.ParameterType.IsByRef && !argument.IsValueType && !argument.IsByRef && type.IsAssignableFrom(argument));
        if (name == "__state") return null;
        if (name == "__instance") return !target.IsStatic && type.IsAssignableFrom(target.DeclaringType) ? null : "no instance of " + type.Name;
        if (name == "__result")
            return target is MethodInfo method && method.ReturnType != typeof(void) && type.IsAssignableFrom(method.ReturnType) ? null : "result is not " + type.Name;
        if (name.StartsWith("__", StringComparison.Ordinal) && int.TryParse(name.Substring(2), out int index))
            return index < arguments.Length && Fits(arguments[index].ParameterType) ? null : "argument " + index + " is not " + type.Name;
        return arguments.Any(a => a.Name == name && Fits(a.ParameterType)) ? null : "no argument " + type.Name + " " + name;
    }

    // Runs the adapted OspreyMechanics.TriggerEntryPoint as the loader does.
    // Every lookup (its own, HoverFlight, SpeedCommands, DippingSonar,
    // RearRampStores and LogisticsLoadouts) goes to the real 261123 game
    // assembly, and every patch the author's code then asks for is recorded
    // and checked against its target. The author's catch logs any failure and
    // calls UnpatchSelf, so the log is read as well as the exception.
    static void OspreyMechanicsEntryPoint(Assembly assembly)
    {
        const string owner = "local.mv22.source.mechanics";
        var quiet = new Harmony("sest.beta-api-tests.osprey-rig");
        var log = new OspreyRigLog();
        BepInEx.Logging.Logger.Listeners.Add(log);
        try {
            var patch = typeof(Harmony).GetMethods().Single(m => m.Name == "Patch" && m.GetParameters().Length == 6);
            quiet.Patch(patch, prefix: new HarmonyMethod(typeof(BetaApiTests).GetMethod(nameof(OspreyRigRecordPatch), InteropAll)));
            var mod = assembly.GetType("OspreyRig.OspreyMechanics", true);
            Check(typeof(IAnchorChainMod).IsAssignableFrom(mod), "OspreyRig.OspreyMechanics is an Anchor Chain plugin");
            Exception failure = null;
            try { mod.GetMethod("TriggerEntryPoint").Invoke(Activator.CreateInstance(mod), null); }
            catch (TargetInvocationException ex) { failure = ex.InnerException; }
            string lines = string.Join(" | ", log.Lines);
            foreach (string entry in log.Lines) Console.WriteLine("Osprey Mechanics log: " + entry);
            Check(failure == null, "The adapted entry point returns: " + failure + " | " + lines);
            Check(!log.Lines.Any(x => x.StartsWith("Error", StringComparison.Ordinal) || x.StartsWith("Warning", StringComparison.Ordinal) || x.Contains("Exception")),
                "The author's catch logs no error, so it never reaches UnpatchSelf on 261123: " + lines);
            Check(log.Lines.Count(x => x == "Info: V-22 rig 1.1.46 ready; Sea Power 0.9.0 speed-request API and order ownership adapted; native limits, continuous sonar tasks and shared climb preserved.") == 1,
                // GameClock binds once per process; R6_OspreyDeckOps ran first and its
                // diagnostics already bound it, so its "Compatible game clock" line is theirs.
                "The author's own ready line is logged once: " + lines);
            string Signature(MethodBase m) => m.DeclaringType.FullName.Replace("SeaPower.", "").Replace("SeapowerUI.ViewModels.", "") + "." + m.Name +
                "(" + string.Join(",", m.GetParameters().Select(p => p.ParameterType.Name)) + ")";
            var installed = ospreyRigPatches.GroupBy(p => p.Target).Select(g => Signature(g.Key) + ":" +
                string.Concat(g.Select(p => " " + p.Kind + "=" + p.Hook.DeclaringType.Name + "." + p.Hook.Name))).OrderBy(x => x, StringComparer.Ordinal).ToList();
            foreach (string entry in installed) Console.WriteLine("Osprey Mechanics patch: " + entry);
            var expected = new[] {
                "Aircraft.OnUpdateEveryFrame(): postfix=Hooks.AircraftUpdated",
                "Aircraft.StartAllEngineAudio(): prefix=Hooks.EngineAudioStarting",
                "Aircraft.setPresetHeight(Int32,Boolean): prefix=DippingSonar.HeightPresetChanging",
                "AlignAtElevator.get_IsFinished(): postfix=Hooks.ElevatorFinished",
                "BaseSystem.isTowedSystemAltitudeWithinDeployConditions(ObjectBase): postfix=DippingSonar.SonarAltitudeChecked",
                "Bomb.Container_Launch(ObjectBase,Vector3,Vector3,WeaponSystem): prefix=RearRampStores.Launching",
                "FixedWingFlightPhysics.GetMaxClimbPitch(Single,Boolean,Single,Single): prefix=HoverFlight.CruiseClimbLimit postfix=HoverFlight.CruiseClimbComputed",
                "FixedWingFlightPhysics.OnFixedUpdate(): prefix=HoverFlight.Physics postfix=HoverFlight.PhysicsFinished",
                "GoToWaypointTask.OnFinished(): prefix=HoverFlight.WaypointFinishing postfix=HoverFlight.WaypointFinished",
                "GoToWaypointTask.OnStop(Boolean): prefix=DippingSonar.WaypointStopping",
                "GoToWaypointTask.OnUpdate(): prefix=HoverFlight.WaypointUpdating prefix=DippingSonar.WaypointUpdating",
                "ObjectAirVehicleAltitudeViewModel.CommitSliderValue(): prefix=DippingSonar.HeightSliderChanging",
                "ObjectAirVehicleVelocity.CommitSliderValue(): prefix=DippingSonar.SpeedSliderChanging",
                "ObjectAircraftVelocity..ctor(Aircraft): postfix=HoverFlight.SpeedMenu",
                "ObjectAltitude+<>c__DisplayClass4_0.<.ctor>b__0(Object): prefix=DippingSonar.MenuCommandChanging",
                "ObjectBase.PlayCodeAnim(String,Boolean): postfix=Hooks.Played",
                "ObjectBase.SetCodeAnim(String,Boolean,Boolean): postfix=Hooks.SetPose",
                "ObjectBase.SetSpeedCommand(SpeedRequest&): prefix=SpeedCommands.Changing postfix=SpeedCommands.Changed",
                "ObjectBase.UpdateCodeAnims(): postfix=Hooks.AnimationsUpdated",
                "ObjectBaseLoader.LoadWeaponSystems(ObjectBase,ObjectBaseParameters,IniHandler): postfix=LogisticsLoadouts.Loaded",
                "ObjectInformationViewModel.UpdateLoadoutsForEntry(MuseumEntry,String): postfix=LogisticsLoadouts.MenuLoaded",
                "ObjectSpeed+<>c__DisplayClass5_0.<.ctor>b__0(Object): prefix=DippingSonar.MenuCommandChanging",
                "ObjectSpeed+<>c__DisplayClass7_0.<.ctor>b__0(Object): prefix=DippingSonar.MenuCommandChanging",
                "Torpedo.Container_Launch(ObjectBase,Vector3,Vector3,WeaponSystem): prefix=RearRampStores.Launching",
                "TowedSystem..ctor(ObjectBase,String,Vector3,Single,Single,Single,Single,Single,GameObject,Single,Single,Single,Single,Single,Single,Boolean,Single,Single,Single,Single,ObjectCodeAnimation,ObjectCodeAnimation,SensorSystem,GameObject,Boolean): postfix=DippingSonar.TowedCreated" };
            Check(installed.SequenceEqual(expected), "The author's code asks for exactly its 30 patches on 25 game methods on 261123: " + string.Join(" ; ", installed));
            Check(ospreyRigPatches.Count == 30 && ospreyRigPatches.All(p => p.Target.DeclaringType.Assembly == typeof(Utils).Assembly && p.Hook.DeclaringType.Assembly == assembly),
                "Every target is the game's own method and every hook is the adapted image's");
            var pitch = ospreyRigPatches.Where(p => p.Hook.Name == "CruiseClimbLimit" || p.Hook.Name == "CruiseClimbComputed").Select(p => p.Target).Distinct().ToList();
            Check(pitch.Count == 1 && pitch[0] == typeof(FixedWingFlightPhysics).GetMethods(InteropAll).Single(m => m.Name == "GetMaxClimbPitch"),
                "The climb pitch prefix and postfix go on the one 261123 GetMaxClimbPitch");
            var unbound = ospreyRigPatches.SelectMany(p => p.Hook.GetParameters().Select(a => (p, a, why: OspreyRigBinding(p.Target, a))))
                .Where(x => x.why != null).Select(x => x.p.Hook.Name + " on " + x.p.Target.DeclaringType.Name + "." + x.p.Target.Name + ": " + x.why).ToList();
            Check(ospreyRigPatches.Sum(p => p.Hook.GetParameters().Length) == 48 && unbound.Count == 0,
                "Every hook parameter binds to its 261123 target (instance, result, state, argument index or name): " + string.Join(" ; ", unbound));
            // What the hooks then read by name at run time, through the image's own
            // MemberAccess (field or property, walking base types; a miss reads as null).
            bool Member(Type type, string name) {
                for (var t = type; t != null; t = t.BaseType)
                    if (t.GetField(name, InteropAll | BindingFlags.DeclaredOnly) != null || t.GetProperty(name, InteropAll | BindingFlags.DeclaredOnly) != null) return true;
                return false;
            }
            Check(Member(typeof(FixedWingFlightPhysics), "_ac") && typeof(MotionController).GetField("_ac", InteropAll).FieldType.IsAssignableFrom(typeof(Aircraft)),
                "The hover flight and climb pitch hooks still find the aircraft through MotionController._ac on 261123");
            Check(!Member(typeof(FixedWingFlightPhysics), "_dragPower"),
                "Known and harmless: 261123 FixedWingFlightPhysics has no _dragPower, so the author's cruise climb trace line prints an empty drag value");
        } finally {
            quiet.UnpatchSelf();
            BepInEx.Logging.Logger.Listeners.Remove(log);
        }
        Check(!Harmony.GetAllPatchedMethods().Any(m => Harmony.GetPatchInfo(m)?.Owners.Any(o => o == owner || o == quiet.Id) == true),
            "No Osprey Mechanics patch and no test patch is left installed after the check");
    }

    static readonly List<(float Rate, float Speed)> ospreyBurns = new List<(float, float)>();
    static int ospreyRefreshes;
    public static void OspreyRecordBurn(float kgPerSec, float speedMps) => ospreyBurns.Add((kgPerSec, speedMps));
    public static void OspreyRecordRefresh() => ospreyRefreshes++;
    // Both native bodies read GameTime, whose static constructor needs the
    // Unity player; the test records their arguments instead of running them.
    static IEnumerable<CodeInstruction> OspreyBurnBody(IEnumerable<CodeInstruction> instructions) => new[] {
        new CodeInstruction(System.Reflection.Emit.OpCodes.Ldarg_1), new CodeInstruction(System.Reflection.Emit.OpCodes.Ldarg_2),
        new CodeInstruction(System.Reflection.Emit.OpCodes.Call, typeof(BetaApiTests).GetMethod(nameof(OspreyRecordBurn), InteropAll)),
        new CodeInstruction(System.Reflection.Emit.OpCodes.Ret) };
    static IEnumerable<CodeInstruction> OspreyRefreshBody(IEnumerable<CodeInstruction> instructions) => new[] {
        new CodeInstruction(System.Reflection.Emit.OpCodes.Call, typeof(BetaApiTests).GetMethod(nameof(OspreyRecordRefresh), InteropAll)),
        new CodeInstruction(System.Reflection.Emit.OpCodes.Ret) };

    // OspreyHoverBurn (what OspreyHoverFuel runs with GameTime.fixedDeltaTime)
    // against game objects built without their Unity constructors.
    static void OspreyHoverFuelFixture()
    {
        InteropWithoutUnityProfiler();
        var wrapper = typeof(BetaCompatibilityCalls).GetMethod(nameof(BetaCompatibilityCalls.OspreyHoverFuel));
        var wrapperBody = PatchProcessor.GetOriginalInstructions(wrapper);
        Check(wrapperBody.Count(i => i.operand is MethodInfo m && m.DeclaringType == typeof(GameTime) && m.Name == "get_fixedDeltaTime") == 1 &&
            wrapperBody.Count(i => i.operand is MethodInfo m && m.Name == nameof(BetaCompatibilityCalls.OspreyHoverBurn)) == 1,
            "OspreyHoverFuel burns with the game's GameTime.fixedDeltaTime");
        var aircraft = (Aircraft)FormatterServices.GetUninitializedObject(typeof(Aircraft));
        var parameters = (AircraftParameters)FormatterServices.GetUninitializedObject(typeof(AircraftParameters));
        typeof(ObjectBase).GetField("_obp", InteropAll).SetValue(aircraft, parameters);
        var physics = (FixedWingFlightPhysics)FormatterServices.GetUninitializedObject(typeof(FixedWingFlightPhysics));
        typeof(MotionController).GetField("_poseCached", InteropAll).SetValue(physics, true);
        typeof(MotionController).GetField("_cachedPosition", InteropAll).SetValue(physics, new Vector3(0f, 9f, 0f));
        var perfField = typeof(FixedWingFlightPhysics).GetField("_perf", InteropAll);
        var perf = (AircraftPerfData)perfField.GetValue(physics);
        perf.FuelFlowCoef = 0.6f; perf.FuelShapeRef = 1f; perf.MaxDryThrust = 60000f; perf.MaxWetThrust = 60000f; perf.IdleThrust = 3000f;
        perf.EngineCount = 2; perf.Turboprop = true; perf.MaxPower = 4500f; perf.BypassRatio = 0f; perf.ReheatSfc = 0f;
        perfField.SetValue(physics, perf);
        typeof(FixedWingFlightPhysics).GetField("_physThrust", InteropAll).SetValue(physics, 20000f);
        var harmony = new Harmony("sest.beta-api-tests.osprey-fuel");
        try {
            harmony.Patch(typeof(Aircraft).GetMethod("BurnFuelAtRate", InteropAll), transpiler: new HarmonyMethod(typeof(BetaApiTests).GetMethod(nameof(OspreyBurnBody), InteropAll)));
            harmony.Patch(typeof(Aircraft).GetMethod("UpdateFuelConsumptionThrottled", InteropAll), transpiler: new HarmonyMethod(typeof(BetaApiTests).GetMethod(nameof(OspreyRefreshBody), InteropAll)));
            parameters._currentFuelMass = 0f;
            BetaCompatibilityCalls.OspreyHoverBurn(aircraft, 48.872334f * 0.05f, 0.05f, physics, 0.08f);
            Check(ospreyBurns.Count == 0 && ospreyRefreshes == 0, "No hover burn without fuel, as the native step");
            parameters._currentFuelMass = 1000f;
            BetaCompatibilityCalls.OspreyHoverBurn(aircraft, 1f, 0.05f, physics, 0f);
            Check(ospreyBurns.Count == 0 && ospreyRefreshes == 0, "No hover burn while the game step is zero (paused)");
            Exception missing = null;
            try { BetaCompatibilityCalls.OspreyHoverBurn(null, 1f, 0.05f, physics, 0.08f); } catch (NullReferenceException ex) { missing = ex; }
            Check(missing != null, "A missing aircraft fails as the author's callvirt did");
            // One 0.08 s game step, split by the author into 0.05 s and 0.03 s sub-steps,
            // at a hover speed below the author's 48.872334 m/s floor.
            float floor = Mathf.Max(20f, 48.8723335f);
            BetaCompatibilityCalls.OspreyHoverBurn(aircraft, floor * 0.05f, 0.05f, physics, 0.08f);
            BetaCompatibilityCalls.OspreyHoverBurn(aircraft, floor * 0.03f, 0.03f, physics, 0.08f);
            float expected = AircraftPerformance.FuelFlow(in perf, floor, 9f * 67.2000656f, 20000f);
            Check(ospreyBurns.Count == 2 && ospreyRefreshes == 2, "Each hover sub-step burns once and refreshes the throttled readout once");
            Check(ospreyBurns.All(b => Math.Abs(b.Speed - floor) < 0.001f), "The burn uses the author's floored hover speed (distance / sub-step)");
            float burned = ospreyBurns.Sum(b => b.Rate * 0.08f);
            Check(expected > 0f && Math.Abs(ospreyBurns[0].Rate - expected * 0.05f / 0.08f) < 1e-4f * expected &&
                Math.Abs(burned - expected * 0.08f) < 1e-4f * expected,
                "The two sub-steps burn the native fuel flow for the whole 0.08 s step, no more (" + burned + " kg against " + (expected * 0.08f) + " kg)");
        } finally {
            harmony.UnpatchSelf();
        }
    }
}
