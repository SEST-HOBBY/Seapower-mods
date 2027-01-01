// Runs one author plugin's own Harmony hooks and start-up checks against the
// captured game build, on Mono, without Unity or a game start.
//
//   mono HookProbe.exe <plugin.dll> <hooks that resolve> <hooks that do not> [check ...]
//
// Hooks: every [HarmonyPatch] target must exist, every injected argument must
// name something the target has, and every transpiler must run on the
// instructions HarmonyX reads from the game method. The two counts are what
// the image is expected to show, so a published image that fails and the
// adapted one that does not are both checked.
//
// Checks (each names one thing the adapters in KeelReview.Unrep.cs and
// KeelReview.Alpine.cs repair; a leading ! expects it to fail):
//   contract  the author's own build contract accepts this game build
//   cameras   Exterior Cameras' own game check accepts it
//   escape    MV-75 crew escape's list has it
//   drone     Drone Control's start names it
//   lapse     no other helicopter's speed-lapse factor changes
//   settings  Controls & Settings can register a settings page
//   inventory UNREP's supply inventory type starts
//   decoys    UNREP's bridges count and refill both halves of a split decoy
//   own-targets  not a check, a way to count: a patch class that looks its
//             one target up itself (TargetMethod) is counted by what that
//             lookup returns, and "does not attach" when it returns nothing
//   members   the runtime finds every member the image names in the game
//             and in the other assemblies it references
//   finds:<type>::<method>:<name>  the lookup of <name> that this method of
//             the plugin makes (AccessTools.Method with a type and a list of
//             parameter types, as its image has them) finds a game method
//   jit:<type>::<method>  Mono can compile that method of the plugin against
//             this game build (a method that names a member the build does
//             not have cannot be compiled, and throws where it is called)
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using System.Security.Cryptography;
using HarmonyLib;
using SeaPower;

static class HookProbe
{
    const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int failures, checks;

    static void Check(bool ok, string what)
    {
        checks++;
        if (!ok) { failures++; Console.WriteLine("FAIL " + what); }
    }

    static int Main(string[] args)
    {
        var plugin = Assembly.LoadFrom(Path.GetFullPath(args[0]));
        var bad = new List<string>();
        ownTargets = args.Skip(3).Any(a => a.TrimStart('!') == "own-targets");
        int good = Hooks(plugin, bad);
        Check(good == Int32.Parse(args[1]) && bad.Count == Int32.Parse(args[2]),
            good + " hooks attach and " + bad.Count + " do not, expected " + args[1] + " and " + args[2] + ": " + String.Join("; ", bad));
        foreach (string arg in args.Skip(3)) {
            if (arg.TrimStart('!') == "own-targets") continue;
            bool fails = arg[0] == '!';
            string error = null;
            try { Run(arg.TrimStart('!'), plugin); }
            catch (Exception e) { error = Inner(e); }
            Check((error != null) == fails, arg + ": " + (error ?? "passed"));
            Console.WriteLine("  " + arg + ": " + (error ?? "passed"));
        }
        Console.WriteLine("HookProbe: " + (checks - failures) + "/" + checks + " checks passed (" + Path.GetFileName(args[0]) + ", " + good + " hooks)");
        return failures == 0 ? 0 : 1;
    }

    static string Inner(Exception e) { while (e.InnerException != null) e = e.InnerException; return e.GetType().Name + " " + e.Message; }

    static void Require(bool ok, string what) { if (!ok) throw new InvalidOperationException(what); }

    static string GameHash()
    {
        using var stream = File.OpenRead(typeof(ObjectBase).Assembly.Location);
        using var sha = SHA256.Create();
        return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "");
    }

    static void Run(string check, Assembly plugin)
    {
        switch (check) {
            case "contract": {
                var accept = plugin.GetType("AlpineRuntimeInternal.BuildContract", true).GetMethods(Any).Single(m => m.GetParameters().Length == 4);
                var values = new object[] { plugin, typeof(ObjectBase).Assembly.Location, "", null };
                string verdict = accept.Invoke(null, values).ToString();
                Require(verdict == "ExactBuild", verdict + " " + values[3]);
                break;
            }
            case "cameras":
                Require((bool)plugin.GetType("A.C", true).GetMethods(Any).Single(m => m.Name == "A" && m.ReturnType == typeof(bool)).Invoke(null, null), "the game check refuses this build");
                break;
            case "escape":
                Require(((string[])plugin.GetType("MV75CrewEscape.EntryPoint", true).GetFields(Any).Single(f => f.FieldType == typeof(string[])).GetValue(null))
                    .Contains(GameHash().ToLowerInvariant()), "the list does not have this build");
                break;
            case "drone": {
                var start = PatchProcessor.GetOriginalInstructions(plugin.GetType("XQ58Shadow.EntryPoint", true).GetMethod("TriggerEntryPoint"));
                int named = Enumerable.Range(0, start.Count - 1).Count(n => start[n].opcode == OpCodes.Ldstr && Equals(start[n].operand, GameHash()) &&
                    (start[n + 1].operand as MethodInfo)?.Name == "op_Inequality");
                Require(named == 1, "the start names this build " + named + " times");
                break;
            }
            case "lapse": {
                // For a helicopter that is not the author's, the value put back
                // must be the constant the game itself has at that place.
                // Read from its IL: calling it needs Unity.
                float back = PatchProcessor.GetOriginalInstructions(plugin.GetType("A.d", true).GetMethod("ForwardSpeedLapse", Any))
                    .Where(i => i.opcode == OpCodes.Ldc_R4).Select(i => (float)i.operand).Single(f => f != 0f);
                foreach (string name in new[] { "applyDirectionalForces", "OnFixedUpdate" }) {
                    var game = PatchProcessor.GetOriginalInstructions(AccessTools.DeclaredMethod(typeof(Helicopter), name));
                    var at = Enumerable.Range(1, game.Count - 2).Where(n => game[n - 1].opcode == OpCodes.Div && game[n].opcode == OpCodes.Ldc_R4 &&
                        game[n + 1].opcode == OpCodes.Mul && Equals(game[n].operand, back)).ToList();
                    Require(at.Count == 1, name + " has " + at.Count + " speed-lapse factors of " + back);
                }
                break;
            }
            case "settings": {
                var type = plugin.GetType("Settings.GameplaySettings", true);
                var register = type.GetMethods(Any).Single(m => m.Name == "Register" && m.GetParameters().Length == 4);
                // Run the published lookups themselves: the two bindings or the
                // two calls that replaced them, in the order the method has them.
                var found = new List<MethodBase>();
                var code = PatchProcessor.GetOriginalInstructions(register);
                for (int n = 0; n < code.Count; n++) {
                    if (code[n].opcode == OpCodes.Ldsfld && code[n].operand is FieldInfo binding && binding.DeclaringType.FullName.StartsWith("SP.Internals.Generated.", StringComparison.Ordinal))
                        found.Add((MethodBase)((MethodInfo)code[n + 1].operand).Invoke(binding.GetValue(null), null));
                    else if (code[n].opcode == OpCodes.Call && code[n].operand is MethodInfo call && call.Name.StartsWith("OptionsScreen", StringComparison.Ordinal))
                        found.Add((MethodBase)call.Invoke(null, null));
                }
                Require(found.Count == 2 && found.All(m => m.DeclaringType == typeof(SeapowerUI.OptionsMenuView)) && found[0].IsConstructor && found[1].Name == "ButtonAccept_Click",
                    "looked up " + String.Join(", ", found.Select(m => m?.ToString())));
                foreach (var hook in new[] { ("Attach", found[0]), ("Accept", found[1]) }) {
                    string wrong = WrongArgument(type.GetMethod(hook.Item1, Any), hook.Item2);
                    Require(wrong == null, hook.Item1 + ": " + wrong);
                }
                break;
            }
            case "inventory":
                RuntimeHelpers.RunClassConstructor(plugin.GetType("UNREP.SupplyInventory", true).TypeHandle);
                break;
            case "decoys": Decoys(); break;
            case "members": {
                // Each row of the image's member reference table, resolved by
                // Mono itself, as its compiler resolves them when it meets them.
                var missing = new List<string>();
                using (var image = Mono.Cecil.ModuleDefinition.ReadModule(plugin.Location))
                    foreach (var named in image.GetMemberReferences()) {
                        try { plugin.ManifestModule.ResolveMember(named.MetadataToken.ToInt32()); }
                        catch (Exception e) when (e is MissingMemberException || e is TypeLoadException) { missing.Add(named.FullName); }
                        // A reference written inside a generic type or method
                        // needs that type's arguments; none of these plugins has one into the game.
                        catch (ArgumentException) { Require(!named.FullName.Contains("SeaPower"), "not resolved without its generic context: " + named.FullName); }
                    }
                Require(missing.Count == 0, missing.Count + " not found: " + String.Join("; ", missing.Take(3)));
                break;
            }
            default:
                if (check.StartsWith("finds:", StringComparison.Ordinal)) { Finds(plugin, check.Substring(6)); break; }
                if (!check.StartsWith("jit:", StringComparison.Ordinal)) throw new ArgumentException("unknown check " + check);
                Compile(plugin, check.Substring(4));
                break;
        }
    }

    // A launcher with "x~chaff" (2 of 6 loaded) and "x~flare" (5 of 6), and a
    // flare round of its own, "y" (1 of 6), built without Unity.
    static void Decoys()
    {
        // The launcher's static fields are Unity profiler markers, which need
        // Unity's own runtime; without it they stay empty.
        foreach (var marker in typeof(Unity.Profiling.ProfilerMarker).GetConstructors())
            new Harmony("probe.markers").Patch(marker, prefix: new HarmonyMethod(typeof(HookProbe), nameof(Skip)));
        var bridges = Assembly.Load("MNO.Compat").GetType("AnchorChain.BetaCompatibilityCalls", true);
        object New(Type t) => FormatterServices.GetUninitializedObject(t);
        void Set(object target, string field, object value) => (AccessTools.Field(target.GetType(), field) ?? throw new MissingFieldException(target.GetType().Name, field)).SetValue(target, value);
        var launcher = (WeaponSystemChaff)New(typeof(WeaponSystemChaff));
        var rounds = AccessTools.Field(typeof(WeaponSystemChaff), "_rounds");
        var list = (IList)Activator.CreateInstance(rounds.FieldType);
        rounds.SetValue(launcher, list);
        var loadedField = AccessTools.Field(typeof(WeaponSystemChaff), "_loadedAmmunitionCount");
        var loaded = (IDictionary)Activator.CreateInstance(loadedField.FieldType);
        loadedField.SetValue(launcher, loaded);
        var vwp = AccessTools.Field(typeof(WeaponSystemChaff), "_vwp");
        vwp.SetValue(launcher, New(vwp.FieldType));
        Set(vwp.GetValue(launcher), "_internalAmmoCount", 6);
        var ship = New(typeof(Vessel));
        var total = AccessTools.Field(typeof(ObjectBase), "<AmmunitionAmountDictionary>k__BackingField");
        var totals = (IDictionary<string, int>)Activator.CreateInstance(total.FieldType);
        total.SetValue(ship, totals);
        AccessTools.Field(typeof(WeaponSystemChaff), "_baseObject").SetValue(launcher, ship);
        var attachers = new List<ChaffAttacher>();
        foreach (var r in new[] { ("x~chaff", DecoyBand.Chaff, 2), ("x~flare", DecoyBand.Flare, 5), ("y", DecoyBand.Flare, 1) }) {
            var ap = New(typeof(AmmunitionParameters)); Set(ap, "_ammunitionFileName", r.Item1);
            var ammo = New(typeof(Ammunition)); Set(ammo, "_ap", ap);
            var attacher = (ChaffAttacher)New(typeof(ChaffAttacher)); attachers.Add(attacher);
            var round = New(rounds.FieldType.GetGenericArguments()[0]);
            Set(round, "Ammo", ammo); Set(round, "Attacher", attacher); Set(round, "Band", r.Item2);
            list.Add(round); loaded[r.Item1] = r.Item3;
        }
        object Bridge(string name, params object[] values) => bridges.GetMethod(name).Invoke(null, values);
        int Pending(int n) => (int)AccessTools.Field(typeof(ChaffAttacher), "_pendingRounds").GetValue(attachers[n]);
        Require(((Ammunition)Bridge("UnrepDecoyAmmo", launcher))._ap._ammunitionFileName == "x~chaff" && Bridge("UnrepDecoyAttacher", launcher) == attachers[0],
            "the chaff round is not the one picked");
        Require((int)Bridge("UnrepDecoysLoaded", launcher, "x~chaff") == 2, "2 loaded, the emptier half");
        for (int n = 0; n < 4; n++) Bridge("UnrepLoadDecoy", launcher, "x~chaff");
        Require((int)loaded["x~chaff"] == 6 && (int)loaded["x~flare"] == 6 && (int)loaded["y"] == 1,
            "after four units: " + loaded["x~chaff"] + ", " + loaded["x~flare"] + ", " + loaded["y"]);
        Require(Pending(0) == 4 && Pending(1) == 1 && Pending(2) == 0, "attachers told " + Pending(0) + ", " + Pending(1) + ", " + Pending(2));
        Require(totals["x~chaff"] == 4 && totals["x~flare"] == 1 && totals.Count == 2, "the ship's own ammunition totals follow");
        Require((int)Bridge("UnrepDecoysLoaded", launcher, "x~chaff") == 6, "full");
    }

    static MethodInfo Named(Assembly plugin, string name)
    {
        int at = name.IndexOf("::", StringComparison.Ordinal);
        var found = plugin.GetType(name.Substring(0, at), true).GetMethods(Any | BindingFlags.DeclaredOnly).Where(m => m.Name == name.Substring(at + 2)).ToList();
        Require(found.Count == 1, found.Count + " methods named " + name);
        return found[0];
    }

    // typeof(T), "name", new Type[] { typeof(A), ... }, null, AccessTools.Method:
    // the image's own arguments, given to Harmony's own lookup.
    static void Finds(Assembly plugin, string where)
    {
        int at = where.LastIndexOf(':');
        string name = where.Substring(at + 1);
        var code = PatchProcessor.GetOriginalInstructions(Named(plugin, where.Substring(0, at)));
        var sites = Enumerable.Range(2, code.Count - 2).Where(n => code[n].opcode == OpCodes.Ldstr && Equals(code[n].operand, name)).ToList();
        Require(sites.Count == 1 && code[sites[0] - 2].opcode == OpCodes.Ldtoken && code[sites[0] + 2].opcode == OpCodes.Newarr, sites.Count + " lookups of " + name);
        var types = new List<Type>();
        int next = sites[0] + 3;
        for (; code[next].opcode == OpCodes.Dup; next += 5) {
            Require(code[next + 2].opcode == OpCodes.Ldtoken && code[next + 4].opcode == OpCodes.Stelem_Ref, "another kind of list");
            types.Add((Type)code[next + 2].operand);
        }
        Require(code[next].opcode == OpCodes.Ldnull && (code[next + 1].operand as MethodInfo)?.DeclaringType == typeof(AccessTools), "another kind of lookup");
        var found = AccessTools.Method((Type)code[sites[0] - 2].operand, name, types.ToArray());
        Require(found != null, "no " + name + "(" + String.Join(", ", types.Select(t => t.Name)) + ") in this game build");
    }

    // Asking for the method's entry point makes Mono compile it now, as the
    // first call in the game would.
    static void Compile(Assembly plugin, string name) => Named(plugin, name).MethodHandle.GetFunctionPointer();

    static bool Skip() => false;

    static bool ownTargets;

    static int Hooks(Assembly plugin, List<string> bad)
    {
        int good = 0;
        foreach (var type in plugin.GetTypes()) {
            var onType = HarmonyMethodExtensions.GetFromType(type);
            if (onType.Count == 0) continue;
            var shared = HarmonyMethod.Merge(onType);
            var several = new List<MethodBase>();
            var targets = type.GetMethods(Any).FirstOrDefault(m => m.Name == "TargetMethods" || m.GetCustomAttributes(typeof(HarmonyTargetMethods), false).Any());
            if (targets != null) several.AddRange((IEnumerable<MethodBase>)targets.Invoke(null, new object[targets.GetParameters().Length]));
            // A class that looks its one target up itself (TargetMethod): the
            // lookup is the plugin's own code, and null is "no such game method".
            var single = type.GetMethods(Any).FirstOrDefault(m => m.Name == "TargetMethod" || m.GetCustomAttributes(typeof(HarmonyTargetMethod), false).Any());
            bool looksUp = ownTargets && single != null && several.Count == 0;
            MethodBase lookedUp = null;
            string lookupError = null;
            if (looksUp) try { lookedUp = (MethodBase)single.Invoke(null, new object[single.GetParameters().Length]); } catch (Exception e) { lookupError = Inner(e); }
            foreach (var patch in type.GetMethods(Any | BindingFlags.DeclaredOnly)) {
                bool Is(string kind) => patch.Name == kind || patch.GetCustomAttributes(false).Any(a => a.GetType().Name == "Harmony" + kind);
                bool transpiler = Is("Transpiler");
                if (!transpiler && !Is("Prefix") && !Is("Postfix") && !Is("Finalizer")) continue;
                var info = HarmonyMethod.Merge(new[] { shared }.Concat(HarmonyMethodExtensions.GetFromMethod(patch)).ToList());
                foreach (var target in several.Count > 0 && info.methodName == null ? several :
                    new List<MethodBase> { looksUp && info.methodName == null ? lookedUp : Target(info) }) {
                    string name = type.Name + "." + patch.Name + " on " + info.declaringType?.Name + "." + info.methodName;
                    try {
                        string wrong = target == null ? lookupError ?? "no such game method" : transpiler ? Transpile(patch, target) : WrongArgument(patch, target);
                        if (wrong == null) good++; else bad.Add(name + ": " + wrong);
                    }
                    catch (Exception e) { bad.Add(name + ": " + Inner(e)); }
                }
            }
        }
        return good;
    }

    static string Transpile(MethodInfo patch, MethodBase target)
    {
        var code = PatchProcessor.GetOriginalInstructions(target, out ILGenerator generator);
        var values = patch.GetParameters().Select(p => p.ParameterType == typeof(ILGenerator) ? generator
            : typeof(MethodBase).IsAssignableFrom(p.ParameterType) ? target : (object)code).ToArray();
        return ((IEnumerable<CodeInstruction>)patch.Invoke(null, values)).Any() ? null : "an empty method";
    }

    static MethodBase Target(HarmonyMethod info)
    {
        if (info.declaringType == null) return null;
        switch (info.methodType ?? MethodType.Normal) {
            case MethodType.Getter: return AccessTools.DeclaredProperty(info.declaringType, info.methodName)?.GetGetMethod(true);
            case MethodType.Setter: return AccessTools.DeclaredProperty(info.declaringType, info.methodName)?.GetSetMethod(true);
            case MethodType.Constructor: return AccessTools.DeclaredConstructor(info.declaringType, info.argumentTypes);
            default: return info.methodName == null ? null : AccessTools.DeclaredMethod(info.declaringType, info.methodName, info.argumentTypes);
        }
    }

    static string WrongArgument(MethodInfo patch, MethodBase target)
    {
        foreach (var p in patch.GetParameters()) {
            if (p.Name == "__result") {
                var wanted = p.ParameterType.IsByRef ? p.ParameterType.GetElementType() : p.ParameterType;
                var returned = (target as MethodInfo)?.ReturnType;
                if (returned == null || !wanted.IsAssignableFrom(returned)) return "__result is " + returned;
            }
            else if (p.Name == "__instance") { if (!p.ParameterType.IsAssignableFrom(target.DeclaringType)) return "__instance is " + target.DeclaringType; }
            else if (p.Name.StartsWith("___", StringComparison.Ordinal)) { if (AccessTools.Field(target.DeclaringType, p.Name.Substring(3)) == null) return "no field " + p.Name.Substring(3); }
            else if (!p.Name.StartsWith("__", StringComparison.Ordinal) && target.GetParameters().All(q => q.Name != p.Name)) return "no parameter " + p.Name;
        }
        return null;
    }
}
