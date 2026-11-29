using System;
using System.IO;
using System.Linq;
using System.Reflection;
using AnchorChain;
using Mono.Cecil;
using HarmonyLib;
using System.Reflection.Emit;

static class AssemblyPolicyTests
{
    // R14: the native-member check on a synthetic image. A multi-dimensional
    // array of a game type calls runtime-supplied Get/Set/.ctor members, which
    // the game image does not define; they must not hold the plugin. A member
    // the game really lacks must still be reported.
    static void NativeMemberCheckFixture(string nativePath)
    {
        using var game = ModuleDefinition.ReadModule(nativePath);
        var inspect = typeof(BetaAssemblyPolicy).GetMethod("UnresolvedNativeMembers", BindingFlags.Static | BindingFlags.NonPublic);
        ModuleDefinition Probe(bool missing)
        {
            var probe = ModuleDefinition.CreateModule("NativeMemberProbe", ModuleKind.Dll);
            var type = new TypeDefinition("Probe", "P", Mono.Cecil.TypeAttributes.Public | Mono.Cecil.TypeAttributes.Class, probe.TypeSystem.Object);
            probe.Types.Add(type);
            var element = probe.ImportReference(game.GetType("SeaPower.GeoPosition"));
            var grid = new ArrayType(element, 2);
            var get = new MethodReference("Get", element, grid) { HasThis = true };
            get.Parameters.Add(new ParameterDefinition(probe.TypeSystem.Int32));
            get.Parameters.Add(new ParameterDefinition(probe.TypeSystem.Int32));
            var ctor = new MethodReference(".ctor", probe.TypeSystem.Void, grid) { HasThis = true };
            ctor.Parameters.Add(new ParameterDefinition(probe.TypeSystem.Int32));
            ctor.Parameters.Add(new ParameterDefinition(probe.TypeSystem.Int32));
            var read = new MethodDefinition("Read", Mono.Cecil.MethodAttributes.Public | Mono.Cecil.MethodAttributes.Static, element);
            var il = read.Body.GetILProcessor();
            il.Emit(Mono.Cecil.Cil.OpCodes.Ldc_I4_2); il.Emit(Mono.Cecil.Cil.OpCodes.Ldc_I4_2); il.Emit(Mono.Cecil.Cil.OpCodes.Newobj, ctor);
            il.Emit(Mono.Cecil.Cil.OpCodes.Ldc_I4_0); il.Emit(Mono.Cecil.Cil.OpCodes.Ldc_I4_0); il.Emit(Mono.Cecil.Cil.OpCodes.Call, get);
            if (missing) {
                il.Emit(Mono.Cecil.Cil.OpCodes.Pop);
                il.Emit(Mono.Cecil.Cil.OpCodes.Call, new MethodReference("NoSuchGameMethod", element, element) { HasThis = false });
            }
            il.Emit(Mono.Cecil.Cil.OpCodes.Ret);
            type.Methods.Add(read);
            return probe;
        }
        using (var clean = Probe(false)) {
            var found = (System.Collections.Generic.List<string>)inspect.Invoke(null, new object[] { clean, game });
            foreach (var f in found) Console.WriteLine("ARRAY-FALSE-HOLD " + f);
            Check(found.Count == 0, "A multi-dimensional array of a game type does not hold a plugin");
        }
        using (var broken = Probe(true)) {
            var found = (System.Collections.Generic.List<string>)inspect.Invoke(null, new object[] { broken, game });
            Check(found.Count == 1 && found[0].Contains("NoSuchGameMethod"), "A game member the build lacks is still reported (" + string.Join("; ", found) + ")");
        }
    }

    static int checks;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception(why); }
    static void Main(string[] args)
    {
        string workshop = Path.GetFullPath(args[0]), native = Path.GetFullPath(args[1]);
        string references = Path.GetDirectoryName(native);
        AppDomain.CurrentDomain.AssemblyResolve += (s,e) => {
            string path = Path.Combine(references, new AssemblyName(e.Name).Name + ".dll");
            return File.Exists(path) ? Assembly.LoadFrom(path) : null;
        };
        string cache = Path.Combine(Path.GetTempPath(), "SEST-Policy-" + Guid.NewGuid().ToString("N"));
        string identify = Path.Combine(workshop, "3790594162/IdentifyExpanded.dll");
        string extended = Path.Combine(workshop, "3784474738/ExtendedGuidance.dll");
        byte[] original = File.ReadAllBytes(identify);
        try {
            var messages = new System.Collections.Generic.List<string>();
            string blocked = BetaAssemblyPolicy.Prepare(extended, native, cache, messages.Add);
            Check(blocked == null, "ExtendedGuidance remains disabled before CLR load by the SEST profile");
            Check(!AppDomain.CurrentDomain.GetAssemblies().Any(x => x.GetName().Name == "ExtendedGuidance"), "Rejected ExtendedGuidance never entered the CLR assembly set");
            Check(messages.Any(x => x.Contains("SEST profile")), "Block explains the SEST profile decision");
            using (var module = ModuleDefinition.ReadModule(extended)) using (var game = ModuleDefinition.ReadModule(native)) {
                var inspect = typeof(BetaAssemblyPolicy).GetMethod("InvalidNativeFields", BindingFlags.Static | BindingFlags.NonPublic);
                var errors = (System.Collections.Generic.List<string>)inspect.Invoke(null, new object[] { module, game });
                foreach (var error in errors) Console.WriteLine("LAYOUT " + error);
                Check(errors.Count == 0, "Updated author ExtendedGuidance no longer has the old RangeEntry layout defect; profile still disables it");
            }
            string adapted = BetaAssemblyPolicy.Prepare(identify, native, cache, messages.Add);
            Check(adapted == identify && File.Exists(adapted), "Identify 3.420.6967 uses its original Workshop image");
            Check(File.ReadAllBytes(identify).SequenceEqual(original), "Workshop Identify DLL remains byte identical");
            var loaded = Assembly.LoadFile(adapted);
            Check(BetaAssemblyPolicy.OriginalLocation(loaded) == identify, "Author image retains Workshop asset provenance");
            var type = loaded.GetType("IdentifyExpanded.RammingService", true);
            var tick = type.GetMethod("Tick", BindingFlags.Public | BindingFlags.Static);
            var body = PatchProcessor.GetOriginalInstructions(tick, (ILGenerator)null);
            Check(body.Count(x => (x.operand as MethodInfo)?.Name == "HeadingToPosition") == 2, "Both real ramming bearing calls resolve to beta HeadingToPosition");
            Check(body.All(x => (x.operand as MethodInfo)?.Name != "CourseTo"), "The missing CourseTo member is absent from rewritten ramming IL");
            // No jobs exist, so the real adapted method can return before any
            // Unity native call. This reproduced the original eager-JIT failure.
            tick.Invoke(null, null);
            Check(true, "Real adapted RammingService.Tick JITs and runs with no jobs");
            Check(!messages.Any(x => x.Contains("ADAPTED Identify")), "Author implementation supplies its own geometry");
            var origin = new SeaPower.GeoPosition(0, 0, 0);
            Check(Math.Abs(origin.HeadingToPosition(new SeaPower.GeoPosition(0, 1, 0)) - 90) < 0.01, "Beta bearing points east");
            Check(Math.Abs(origin.HeadingToPosition(new SeaPower.GeoPosition(1, 0, 0))) < 0.01, "Beta bearing points north");
            var west = new SeaPower.GeoPosition(0, 179, 0);
            Check(Math.Abs(west.HeadingToPosition(new SeaPower.GeoPosition(0, -179, 0)) - 90) < 0.01, "Beta bearing wraps the date line");
            int inspected=0, allowed=0;
            foreach (string dll in Directory.GetFiles(workshop, "*.dll", SearchOption.AllDirectories)) {
                if (String.Equals(dll, identify, StringComparison.OrdinalIgnoreCase)) continue;
                var prepared=BetaAssemblyPolicy.Prepare(dll, native, cache, messages.Add);
                inspected++; if (prepared != null) allowed++;
            }
            Check(inspected > 60 && allowed > 20, "Complete captured managed Workshop set passes metadata preparation without broad exclusion");
            // R14 held the 0.9 Osprey Mechanics for naming Aircraft.UpdateFuelConsumption(float),
            // and its deck code with it. On 261123 its pinned adapter (hover fuel, climb pitch lookup)
            // admits the library, so the deck code is no longer held for it. The
            // deck code has its own pinned adapter for its Utils.GetLoadouts lookup.
            Check(messages.Any(x => x == "ADAPTED OspreyMechanics in private cache: climb-pitch=1, hover-fuel=1; original Workshop DLL and asset paths preserved.") &&
                messages.Any(x => x == "ADAPTED OspreyDeckOps in private cache: loadouts-lookup=1; original Workshop DLL and asset paths preserved.") &&
                !messages.Any(x => x.StartsWith("SKIPPED before CLR load: OspreyMechanics.dll") || x.StartsWith("SKIPPED before CLR load: OspreyDeckOps.dll")),
                "Osprey Mechanics and its deck code each load through their 261123 adapter and neither is held");
            NativeMemberCheckFixture(native);
            Console.WriteLine("Metadata discovery: " + inspected + " other DLLs inspected, " + allowed + " plugin assemblies admitted; no plugin entrypoints executed.");
            Console.WriteLine("Assembly pre-load/Identify beta geometry checks passed: " + checks + "; no Unity gameplay.");
        } finally { if (Directory.Exists(cache)) Directory.Delete(cache, true); }
    }
}
