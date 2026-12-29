// Runs a JMSDF Fleet plugin's own TriggerEntryPoint against the captured game
// build on Mono, with Harmony.Patch replaced by a recorder: every lookup and
// contract check of the plugin is its own code on the real game assembly, and
// no game method is compiled or changed (that needs Unity's runtime).
//
//   mono JmsdfLookupProbe.exe <plugin.dll> published|fixed <number of hooks>
//
// published: the author's image must stop the way the game log shows, or, for
//   the Soryu launchers, hold itself after its first hook.
// fixed: MNO's image must reach every hook, and each hook's own parameters
//   must fit the game method it lands on, as HarmonyX binds them.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;

static class JmsdfLookupProbe
{
    static int checks, failures;
    static readonly List<(MethodBase Original, HarmonyMethod[] Hooks)> patches = new();

    static void Check(bool ok, string what)
    {
        checks++;
        if (!ok) { failures++; Console.WriteLine("FAIL " + what); }
    }

    static bool Record(MethodBase original, HarmonyMethod prefix, HarmonyMethod postfix, HarmonyMethod transpiler, HarmonyMethod finalizer, HarmonyMethod ilmanipulator, ref MethodInfo __result)
    {
        if (original == null) throw new NullReferenceException("Null method");
        patches.Add((original, new[] { prefix, postfix, transpiler, finalizer, ilmanipulator }));
        __result = null;
        return false;
    }
    static bool Nothing() => false;
    static bool NoTurn(ref UnityEngine.Quaternion __result) { __result = default; return false; }

    // HarmonyX's rules for the parameter kinds these plugins use.
    static string Misfit(MethodBase original, MethodInfo hook)
    {
        var game = original.GetParameters();
        var returns = (original as MethodInfo)?.ReturnType ?? typeof(void);
        foreach (var p in hook.GetParameters()) {
            var type = p.ParameterType.IsByRef ? p.ParameterType.GetElementType() : p.ParameterType;
            if (p.Name == "__state" || p.Name == "__exception" || p.Name == "__originalMethod") continue;
            if (p.Name == "__instance") { if (original.IsStatic || !type.IsAssignableFrom(original.DeclaringType)) return p.Name + " " + type; continue; }
            if (p.Name == "__result") { if (returns == typeof(void) || !type.IsAssignableFrom(returns)) return p.Name + " " + type; continue; }
            if (p.Name.StartsWith("___", StringComparison.Ordinal)) {
                var field = AccessTools.Field(original.DeclaringType, p.Name.Substring(3));
                if (field == null || !type.IsAssignableFrom(field.FieldType)) return p.Name + " " + type;
                continue;
            }
            int at = p.Name.StartsWith("__", StringComparison.Ordinal) && Int32.TryParse(p.Name.Substring(2), out int n) ? n : Array.FindIndex(game, g => g.Name == p.Name);
            if (at < 0 || at >= game.Length || !type.IsAssignableFrom(game[at].ParameterType)) return p.Name + " " + type;
        }
        return null;
    }

    static int Main(string[] args)
    {
        string image = args[0], mode = args[1];
        int wanted = Int32.Parse(args[2]);
        var recorder = new Harmony("mno.tests.jmsdf-lookup-probe");
        var patch = typeof(Harmony).GetMethods().Single(m => m.Name == "Patch" && m.GetParameters().Length == 6);
        recorder.CreateProcessor(patch).AddPrefix(new HarmonyMethod(typeof(JmsdfLookupProbe), nameof(Record))).Patch();
        recorder.CreateProcessor(AccessTools.Method(typeof(Harmony), "UnpatchSelf")).AddPrefix(new HarmonyMethod(typeof(JmsdfLookupProbe), nameof(Nothing))).Patch();
        // The plugins' warnings go to Unity's log, which is not there.
        recorder.CreateProcessor(AccessTools.Method(typeof(UnityEngine.Debug), "LogWarning", new[] { typeof(object) })).AddPrefix(new HarmonyMethod(typeof(JmsdfLookupProbe), nameof(Nothing))).Patch();

        // Their static tables turn vectors with it; its native half is Unity's.
        recorder.CreateProcessor(AccessTools.Method(typeof(UnityEngine.Quaternion), "Euler", new[] { typeof(UnityEngine.Vector3) })).AddPrefix(new HarmonyMethod(typeof(JmsdfLookupProbe), nameof(NoTurn))).Patch();

        var plugin = Assembly.LoadFrom(image);
        var entry = plugin.GetTypes().Single(t => t.Name == "Entry");
        Exception error = null;
        try { entry.GetMethod("TriggerEntryPoint").Invoke(Activator.CreateInstance(entry), null); }
        catch (TargetInvocationException e) { error = e.InnerException; }
        var ready = plugin.GetTypes().Select(t => t.GetField("Ready", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)).SingleOrDefault(f => f != null);

        if (mode == "published") {
            Check(ready == null ? error is MissingMethodException : error == null && !(bool)ready.GetValue(null) && patches.Count == 1,
                "the published image stops on this build: " + error?.GetType().Name + " " + error?.Message);
            Check(patches.Count == wanted, "after " + wanted + " hook(s): " + patches.Count);
        } else {
            Check(error == null, "the fixed image starts: " + error);
            Check(ready == null || (bool)ready.GetValue(null), "it does not hold its own launchers");
            Check(patches.Count == wanted, "it reaches all " + wanted + " hooks (" + patches.Count + ")");
            foreach (var (original, hooks) in patches)
                foreach (var hook in hooks.Where(h => h != null)) {
                    string misfit = Misfit(original, hook.method);
                    Check(misfit == null, hook.method.DeclaringType.Name + "." + hook.method.Name + " fits " + original.DeclaringType.Name + "." + original.Name + ": " + misfit);
                }
        }
        Console.WriteLine(mode + ": " + patches.Count + " hooks; JMSDF lookup checks: " + (checks - failures) + "/" + checks + (failures == 0 ? " checks passed" : ""));
        return failures == 0 ? 0 : 1;
    }
}
