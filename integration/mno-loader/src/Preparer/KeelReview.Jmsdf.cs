// JMSDF Fleet v1.4.3 (Workshop 3814016483) on Sea Power 0.9.3-261216 (Keel
// only). Written for the 0.8.7 game, four of its plugins look game methods up
// by a name or parameter list the game has since changed. The lookup returns
// null and the plugin throws "contract changed" (or holds its own launchers)
// before it installs anything:
//
//  - js_soryu_sonar_variant (d60ceb59):
//      EncyclopedicDataManager.GetIndividualVesselFromMetadata(
//      SimpleObjectParameters, MuseumObjectEntry) has a third parameter,
//      Action<MuseumObjectEntry>;
//  - js_soryu_tcm (fe16f359), js_taigei_bow (88355f3c) and
//    js_taigei_fittings (ceeef709):
//      WeaponContainer.launch(ObjectBase, Vector3, Vector3, float, string) has
//      a sixth parameter, bool failedLaunch; and the two torpedo launch-state
//      conditions, found by their compiler-made names <initStates>b__72_0 and
//      b__72_2, carry another method number on every build that adds a method
//      to Torpedo (81 on 261216).
//
// The fix completes each lookup and changes nothing the plugins do. Their own
// prefixes and postfixes name only __instance, __state, __0.. __3 and
// __result, whose places and types are the same; the added parameters come
// last. A failed launch (the new bool) takes the round out of the container as
// a launch does, which is what the Taigei and Soryu outlet counters follow;
// their exit guides start from Container_Launch, which a failed launch does
// not reach.
//
// The condition names are read from the installed game: initStates hands each
// condition to At(from, to, condition), so the one given with
// state_underwaterLaunch is the old b__72_0 and the one with
// state_aboveWaterLaunch the old b__72_2. Their bodies are checked too.
//
// The fifth plugin the Keel report lists, jmsdf_akizuki_faj (0625e871), needs
// no change: it fails only because the Ghost Shark editor's broken transpiler
// sits on the same WeaponSystemLauncher.OnUpdate (KeelReview.GhostShark.cs).
// js_soryu_tcm patches that method too, so it needs both fixes.
//
// Each hash is pinned. A new upload, or a game build or shape these checks do
// not know, loads as its author published it.
using System;
using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace AnchorChain;

public static partial class BetaAssemblyPolicy
{
    internal const string JmsdfSonarHash = "d60ceb59ae4fb7449ff83acf5028e9e59ecc170a5bef8ff32be1babc0466ca61";
    internal const string JmsdfSoryuTcmHash = "fe16f359eac25f0032064036ce6cfe9b39abd32cbf9589912604e09288aa3de4";
    internal const string JmsdfTaigeiBowHash = "88355f3c8e3c3f1ec047de59a37bf2249e347d01186d10b582b3bff788e9a09c";
    internal const string JmsdfTaigeiFittingsHash = "ceeef70982b6467475361b097dc7a78b430950edb72add8558a122a91945918d";
    internal const string JmsdfSonarAudit = "museum-lookup=1";
    internal const string JmsdfLaunchAudit = "launch-lookup=1, launch-state-names=2";

    private const string MuseumEntryList = "System.Collections.ObjectModel.ObservableCollection`1<SeaPower.MuseumEntry>";
    private const string MuseumAction = "System.Action`1<SeaPower.MuseumObjectEntry>";
    private static readonly string[] MuseumLookup = { "SeaPower.SimpleObjectParameters", "SeaPower.MuseumObjectEntry" };
    private static readonly string[] LaunchLookup = { "SeaPower.ObjectBase", "UnityEngine.Vector3", "UnityEngine.Vector3", "System.Single", "System.String" };

    private static ImageAdapter JmsdfSonarAdapter() => new ImageAdapter {
        Name = "JmsdfSonar", Hashes = new[] { JmsdfSonarHash },
        RequireNative = native => JmsdfMuseumNative(native),
        RewriteMethod = JmsdfSonarRewrite,
        ExpectedAudit = JmsdfSonarAudit,
    };

    private static ImageAdapter JmsdfLaunchAdapter() => new ImageAdapter {
        Name = "JmsdfLaunch", Hashes = new[] { JmsdfSoryuTcmHash, JmsdfTaigeiBowHash, JmsdfTaigeiFittingsHash },
        RequireNative = native => { JmsdfLaunchNative(native); JmsdfLaunchStates(native); },
        RewriteMethod = JmsdfLaunchRewrite,
        ExpectedAudit = JmsdfLaunchAudit,
    };

    internal static MethodDefinition JmsdfMuseumNative(ModuleDefinition native)
    {
        CurrentNativeSnapshot(native);
        var found = native.GetType("SeaPower.EncyclopedicDataManager")?.Methods.Where(m => m.Name == "GetIndividualVesselFromMetadata").ToList();
        if (found?.Count != 1 || found[0].IsStatic || found[0].ReturnType.FullName != MuseumEntryList ||
            !ParameterTypes(found[0], MuseumLookup.Concat(new[] { MuseumAction }).ToArray()))
            throw new InvalidOperationException("Inspected 261216 EncyclopedicDataManager.GetIndividualVesselFromMetadata contract changed");
        return found[0];
    }

    internal static void JmsdfLaunchNative(ModuleDefinition native)
    {
        CurrentNativeSnapshot(native);
        var found = native.GetType("SeaPower.WeaponContainer")?.Methods.Where(m => m.Name == "launch").ToList();
        if (found?.Count != 1 || found[0].IsStatic || found[0].ReturnType.FullName != "System.Boolean" ||
            !ParameterTypes(found[0], LaunchLookup.Concat(new[] { "System.Boolean" }).ToArray()) || found[0].Parameters[5].Name != "failedLaunch")
            throw new InvalidOperationException("Inspected 261216 WeaponContainer.launch(..., bool failedLaunch) contract changed");
    }

    // The names this game build gives the two conditions, as (old b__72_0, old b__72_2).
    internal static (string Underwater, string Above) JmsdfLaunchStates(ModuleDefinition native)
    {
        CurrentNativeSnapshot(native);
        var torpedo = native.GetType("SeaPower.Torpedo") ?? throw new InvalidOperationException("SeaPower.Torpedo is missing");
        var inits = torpedo.Methods.Where(m => m.Name == "initStates" && m.HasBody && m.Parameters.Count == 0).ToList();
        if (inits.Count != 1) throw new InvalidOperationException("Torpedo.initStates() is not one method");

        MethodDefinition Condition(string state)
        {
            // ldfld state; ldloc <to>; ldarg.0; ldftn condition; newobj Func<bool>; call At
            var found = new List<MethodDefinition>();
            foreach (var i in inits[0].Body.Instructions) {
                if (i.OpCode != OpCodes.Ldfld || (i.Operand as FieldReference)?.Name != state) continue;
                var pointer = i.Next?.Next?.Next;
                if (pointer?.OpCode != OpCodes.Ldftn || pointer.Operand is not MethodReference named || named.DeclaringType.FullName != "SeaPower.Torpedo" ||
                    pointer.Next?.OpCode != OpCodes.Newobj || (pointer.Next.Next?.Operand as MethodReference)?.Name != "At")
                    throw new InvalidOperationException("Inspected 261216 Torpedo.initStates uses " + state + " in another way");
                found.Add(torpedo.Methods.Single(m => m.FullName == named.FullName));
            }
            if (found.Count != 1 || found[0].IsStatic || found[0].Parameters.Count != 0 || found[0].ReturnType.FullName != "System.Boolean" || !found[0].HasBody ||
                torpedo.Methods.Count(m => m.Name == found[0].Name) != 1)
                throw new InvalidOperationException("Inspected 261216 Torpedo.initStates has " + found.Count + " condition(s) for " + state);
            return found[0];
        }

        bool Reads(MethodDefinition m, string field) => m.Body.Instructions.Any(i => i.OpCode == OpCodes.Ldfld && (i.Operand as FieldReference)?.Name == field);
        var under = Condition("state_underwaterLaunch");
        var above = Condition("state_aboveWaterLaunch");
        if (!Reads(under, "_dt") || !Reads(under, "_initialFlightPhaseDuration") || !Reads(above, "y"))
            throw new InvalidOperationException("Inspected 261216 torpedo launch-state conditions changed");
        return (under.Name, above.Name);
    }

    private static bool JmsdfSonarRewrite(AdapterScope scope, TypeDefinition type, MethodDefinition method)
    {
        if (type.FullName != "JMSDFSubmarineSonar.Entry" || method.Name != "TriggerEntryPoint") return false;
        var added = JmsdfMuseumNative(scope.Native).Parameters[2].ParameterType;
        ExtendTypeLookup(scope, method, "GetIndividualVesselFromMetadata", MuseumLookup, scope.Module.ImportReference(added));
        scope.Count("museum-lookup");
        return false;
    }

    private static bool JmsdfLaunchRewrite(AdapterScope scope, TypeDefinition type, MethodDefinition method)
    {
        if (type.Name != "Entry" || method.Name != "TriggerEntryPoint") return false;
        ExtendTypeLookup(scope, method, "launch", LaunchLookup, scope.Module.TypeSystem.Boolean);
        scope.Count("launch-lookup");
        var (under, above) = JmsdfLaunchStates(scope.Native);
        foreach (var i in method.Body.Instructions) {
            if (i.OpCode != OpCodes.Ldstr || i.Operand is not string text || !text.StartsWith("<initStates>", StringComparison.Ordinal)) continue;
            i.Operand = text == "<initStates>b__72_0" ? under : text == "<initStates>b__72_2" ? above :
                throw new InvalidOperationException("Uninspected torpedo launch-state name " + text);
            scope.Count("launch-state-names");
        }
        return false;
    }

    // name, then new Type[] { typeof(known)... } kept in a local: the array
    // gets one more element, typeof(added), after the known ones.
    private static void ExtendTypeLookup(AdapterScope scope, MethodDefinition method, string name, string[] known, TypeReference added)
    {
        Exception Changed() => new InvalidOperationException("Uninspected lookup of " + name + " in " + method.FullName);
        var names = method.Body.Instructions.Where(i => i.OpCode == OpCodes.Ldstr && Equals(i.Operand, name)).ToList();
        if (names.Count != 1) throw Changed();
        var size = names[0].Next;
        var array = size?.Next;
        var store = array?.Next;
        if (SmallInt(size) != known.Length || array?.OpCode != OpCodes.Newarr || ((TypeReference)array.Operand).FullName != "System.Type" ||
            LocalIndex(store, store: true) is not int local) throw Changed();
        Instruction at = store, load = null, of = null;
        for (int n = 0; n < known.Length; n++) {
            var element = at.Next; var index = element?.Next; var token = index?.Next; var handle = token?.Next; var put = handle?.Next;
            if (LocalIndex(element, store: false) != local || SmallInt(index) != n || token?.OpCode != OpCodes.Ldtoken ||
                (token.Operand as TypeReference)?.FullName != known[n] || (handle?.Operand as MethodReference)?.Name != "GetTypeFromHandle" ||
                put?.OpCode != OpCodes.Stelem_Ref) throw Changed();
            load = element; of = handle; at = put;
        }
        // The finished array is loaded next, for the lookup itself.
        if (LocalIndex(at.Next, store: false) != local) throw Changed();
        var il = method.Body.GetILProcessor();
        size.OpCode = OpCodes.Ldc_I4; size.Operand = known.Length + 1;
        foreach (var extra in new[] { load.Operand == null ? il.Create(load.OpCode) : il.Create(load.OpCode, (VariableDefinition)load.Operand),
            il.Create(OpCodes.Ldc_I4, known.Length), il.Create(OpCodes.Ldtoken, added), il.Create(OpCodes.Call, (MethodReference)of.Operand),
            il.Create(OpCodes.Stelem_Ref) }) { il.InsertAfter(at, extra); at = extra; }
    }

    private static int? SmallInt(Instruction i) =>
        i == null ? null : i.OpCode.Code >= Code.Ldc_I4_0 && i.OpCode.Code <= Code.Ldc_I4_8 ? i.OpCode.Code - Code.Ldc_I4_0 : (int?)null;
}
