using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

// Moving zoned weather's game binding (runtime/MissionWeather.cs,
// runtime/ZoneSensors.cs and runtime/MissionWeatherMap.cs) against the
// captured Seapower-Scripts, under Mono, no Unity. All three install from a
// plan (HookPlan[]); this test reads the same plans:
//  - every target resolves on the game and still reads the weather the
//    transpilers swap;
//  - every callback's parameters match its target (names, types, ref), so
//    Harmony binds them in the game;
//  - every hook whose class can load outside Unity is applied with the real
//    Harmony (visual range, crew blinding, crew vision, radar echoes, fire
//    control ranges); the seven that need Unity's or Noesis's runtime to
//    compile (ObjectBase, GameMain twice, SaveLoadManager, Trigger, the map's
//    RenderedLayer) are checked by signature only;
//  - the transpiled bodies hold no Environment.IsRaining, IsSnowing or IsFog
//    read (each became ZoneSensors' own, one for one).
// Nothing here runs a game method (that needs Unity).
//   mono ZoneSensorTests.exe <flat references folder> <SEST.RuntimeFixes.dll>
static class ZoneSensorTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception("FAILED: " + why); }

    // Hooks whose declaring class or body needs Unity's or Noesis's native
    // runtime before the JIT can compile the patched method (static
    // constructors, internal calls, the Noesis library).
    static readonly string[] NeedsUnity =
    {
        "SeaPower.ObjectBase.CrewVisionBlocksAmmo", "SeaPower.GameMain.Update", "SeaPower.SaveLoadManager.WriteMissionToFile",
        "SeaPower.SaveLoadManager.WriteTriggers", "SeaPower.Trigger.TryActionTrigger", "MapControl.RenderedLayer.OnRender",
    };

    static string Name(MethodBase m) => m.DeclaringType.FullName + "." + m.Name;
    static Type Plain(Type t) => t.IsByRef ? t.GetElementType() : t;

    // Harmony binds a callback's parameters by name: the target's own, or
    // __instance, __result, __state, __exception.
    static void Callback(MethodBase target, Type owner, string name, string kind, Type stateType)
    {
        if (name == null) return;
        string where = Name(target) + " " + kind + " " + owner.Name + "." + name;
        var m = owner.GetMethod(name, All);
        Check(m != null && m.IsStatic, where + " exists and is static");
        Type returns = (target as MethodInfo)?.ReturnType ?? typeof(void);
        var codes = typeof(IEnumerable<CodeInstruction>);
        if (kind == "transpiler")
        {
            Check(m.ReturnType == codes && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType == codes, where + " takes and returns IEnumerable<CodeInstruction>");
            return;
        }
        if (kind == "finalizer") Check(m.ReturnType == typeof(Exception) || m.ReturnType == typeof(void), where + " returns Exception");
        else Check(m.ReturnType == typeof(void), where + " returns void (a prefix never skips the game's method)");
        var tps = target.GetParameters();
        foreach (var p in m.GetParameters())
        {
            var pt = Plain(p.ParameterType);
            switch (p.Name)
            {
                case "__result":
                    Check(kind != "prefix" && pt == returns, where + ": __result is the target's " + returns.Name);
                    break;
                case "__instance":
                    Check(!target.IsStatic && pt.IsAssignableFrom(target.DeclaringType), where + ": __instance is a " + target.DeclaringType.Name);
                    break;
                case "__exception":
                    Check(kind == "finalizer" && pt == typeof(Exception) && !p.ParameterType.IsByRef, where + ": __exception");
                    break;
                case "__state":
                    Check(stateType != null && pt == stateType && p.ParameterType.IsByRef == (kind == "prefix"), where + ": __state " + pt.Name + (kind == "prefix" ? " by ref" : ""));
                    break;
                default:
                    var tp = tps.FirstOrDefault(x => x.Name == p.Name);
                    Check(tp != null, where + ": the target still has a parameter " + p.Name);
                    Check(pt.IsAssignableFrom(Plain(tp.ParameterType)), where + ": " + p.Name + " is a " + Plain(tp.ParameterType).Name);
                    Check(!p.ParameterType.IsByRef || kind == "prefix", where + ": only a prefix changes " + p.Name);
                    break;
            }
        }
    }

    static Type StateOf(MethodBase target, Type owner, string prefix)
    {
        var p = prefix == null ? null : owner.GetMethod(prefix, All).GetParameters().FirstOrDefault(x => x.Name == "__state");
        return p == null ? null : Plain(p.ParameterType);
    }

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        var rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        var game = Assembly.LoadFrom(Path.Combine(refs, "Seapower-Scripts.dll"));
        var console = Console.Out;
        var log = new StringWriter();
        Console.SetOut(log);
        int applied = 0, signatureOnly = 0;
        var patched = new List<MethodBase>();
        try
        {
            var mw = rt.GetType("Sest.RuntimeFixes.MissionWeather", true);
            var zs = rt.GetType("Sest.RuntimeFixes.ZoneSensors", true);
            var planType = rt.GetType("Sest.RuntimeFixes.HookPlan", true);
            object F(object o, string n) => planType.GetField(n, All).GetValue(o);

            var weatherPlan = ((Array)mw.GetMethod("Plan", All).Invoke(null, new object[] { game })).Cast<object>().ToList();
            var sensorPlan = ((Array)zs.GetMethod("Plan", All).Invoke(null, null)).Cast<object>().ToList();
            var mapPlan = ((Array)rt.GetType("Sest.RuntimeFixes.MissionWeatherMap", true).GetMethod("Plan", All).Invoke(null, new object[] { game })).Cast<object>().ToList();
            Check(weatherPlan.Count == 4 && sensorPlan.Count == 6 && mapPlan.Count == 2, "mission weather hooks 4 game methods, zoned sensors 6, the map layer 2 (" + weatherPlan.Count + ", " + sensorPlan.Count + ", " + mapPlan.Count + ")");
            var setVisible = rt.GetType("Sest.RuntimeFixes.TacticalMapHost", true).GetField("layerSetVisible", All).GetValue(null) as MethodInfo;
            Check(setVisible != null && setVisible.DeclaringType.FullName == "SeapowerUI.MapLayer" && setVisible.ReturnType == typeof(void),
                  "the map host finds MapLayer.set_Visible: the layer can start shown when a weather data set plays");
            var all = weatherPlan.Concat(sensorPlan).Concat(mapPlan).ToList();
            var names = all.Select(h => Name((MethodBase)F(h, "Target"))).ToList();
            Check(names.SequenceEqual(new[]
            {
                "SeaPower.GameMain.Update", "SeaPower.SaveLoadManager.WriteMissionToFile", "SeaPower.SaveLoadManager.WriteTriggers", "SeaPower.Trigger.TryActionTrigger",
                "SeaPower.SensorUtils.ModifyVisualIdentificationRangeByEnvironmentalConditions", "SeaPower.SensorUtils.IsBlindingConditions", "SeaPower.SensorUtils.CrewCanSeeTargets",
                "SeaPower.ObjectBase.CrewVisionBlocksAmmo", "SeaPower.RadarCalculator.createRadarEcho", "SeaPower.RadarCalculator.GetFCRDetectionRange",
                "MapControl.RenderedLayer.OnRender", "SeaPower.GameMain.Update",
            }), "the hooked methods: " + string.Join(", ", names));

            var harmony = new Harmony("sest.review.zoned-weather");
            foreach (var h in all)
            {
                var target = (MethodBase)F(h, "Target");
                var owner = (Type)F(h, "Owner");
                string before = (string)F(h, "Before"), after = (string)F(h, "After"), fin = (string)F(h, "Finalizer"), tr = (string)F(h, "Transpiler");
                var state = StateOf(target, owner, before);
                Callback(target, owner, before, "prefix", state);
                Callback(target, owner, after, "postfix", state);
                Callback(target, owner, fin, "finalizer", state);
                Callback(target, owner, tr, "transpiler", null);
                try
                {
                    planType.GetMethod("Apply", All).Invoke(h, new object[] { "sest.review.zoned-weather" });
                    applied++;
                    patched.Add(target);
                    var info = Harmony.GetPatchInfo(target);
                    bool Has(IEnumerable<Patch> ps, string n) => n == null || ps.Any(p => p.PatchMethod.Name == n && p.PatchMethod.DeclaringType == owner);
                    Check(Has(info.Prefixes, before) && Has(info.Postfixes, after) && Has(info.Finalizers, fin) && Has(info.Transpilers, tr), Name(target) + " carries every callback of its plan");
                }
                catch (TargetInvocationException ex)
                {
                    string chain = "";
                    for (var e = ex.InnerException; e != null; e = e.InnerException) chain += " | " + e.GetType().Name + ": " + e.Message.Split('\n')[0];
                    Check(NeedsUnity.Contains(Name(target)), Name(target) + " should patch outside Unity:" + chain);
                    signatureOnly++;
                }
            }
            Check(applied == 5 && signatureOnly == 7, "5 hooks applied with real Harmony, 7 by signature only (" + applied + ", " + signatureOnly + ")");

            // The arguments the radar callbacks read are still where the game keeps them.
            var echo = (MethodBase)F(sensorPlan[4], "Target");
            var ep = echo.GetParameters();
            Check(ep.Length == 17 && ep[16].Name == "lowAltitudeRangeFactor" && ep[16].ParameterType == typeof(float), "createRadarEcho's last argument is the range factor the game multiplies in");
            var fcr = (MethodBase)F(sensorPlan[5], "Target");
            Check(fcr.GetParameters().Length == 5, "GetFCRDetectionRange(sourcePosition, rcs, radarSystem, targetObject, options)");

            // The transpiled bodies: the weather reads are ZoneSensors' now.
            var env = game.GetType("SeaPower.Environment", true);
            MethodInfo Getter(string p) => env.GetProperty(p, All).GetGetMethod(true);
            var raining = Getter("IsRaining"); var snowing = Getter("IsSnowing"); var fog = Getter("IsFog");
            MethodInfo Own(string n) => zs.GetMethod(n, All);
            int Calls(List<CodeInstruction> body, MethodInfo m) => body.Count(i => (i.opcode == OpCodes.Call || i.opcode == OpCodes.Callvirt) && Equals(i.operand, m));
            var visual = (MethodBase)F(sensorPlan[0], "Target");
            var original = PatchProcessor.GetOriginalInstructions(visual);
            var now = PatchProcessor.GetCurrentInstructions(visual);
            int r0 = Calls(original, raining), s0 = Calls(original, snowing), f0 = Calls(original, fog);
            Check(r0 >= 1 && s0 >= 1 && f0 >= 1, "the game's visual range reads rain " + r0 + ", snow " + s0 + ", fog " + f0 + " times");
            Check(Calls(now, raining) == 0 && Calls(now, snowing) == 0 && Calls(now, fog) == 0, "none of them left in the patched visual range");
            Check(Calls(now, Own("Raining")) == r0 && Calls(now, Own("Snowing")) == s0 && Calls(now, Own("Foggy")) == f0, "each became ZoneSensors' own, one for one");
            Check(now.Count == original.Count, "nothing else in the body changed (" + original.Count + " instructions)");
            var blinding = (MethodBase)F(sensorPlan[1], "Target");
            var blindBefore = PatchProcessor.GetOriginalInstructions(blinding);
            var blindNow = PatchProcessor.GetCurrentInstructions(blinding);
            Check(Calls(blindBefore, fog) >= 1 && Calls(blindBefore, snowing) >= 1, "the game's crew blinding reads fog and snow");
            Check(Calls(blindNow, fog) == 0 && Calls(blindNow, snowing) == 0 && Calls(blindNow, Own("Foggy")) == Calls(blindBefore, fog) && Calls(blindNow, Own("Snowing")) == Calls(blindBefore, snowing),
                  "crew blinding reads fog and snow through ZoneSensors");
            Check(Calls(blindNow, raining) == Calls(blindBefore, raining), "crew blinding's rain reads (if any) are left alone: rain does not blind");

            // The swapped getters take the Environment the game had on the stack.
            foreach (var n in new[] { "Raining", "Snowing", "Foggy" })
            {
                var m = Own(n);
                Check(m.IsStatic && m.ReturnType == typeof(bool) && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType == env, "ZoneSensors." + n + "(Environment) : bool");
            }

            // With no zoned weather running the provider is empty: every hook is a no-op.
            Check(zs.GetField("Provider", All).GetValue(null) == null, "no provider until a mission's zoned weather runs");
            Check(((string)zs.GetMethod("Report", All).Invoke(null, null)).StartsWith("0 lines of sight", StringComparison.Ordinal), "the report counts nothing yet");
            // (Unpatch only what applied: a hook Mono could not compile stays registered.)
            foreach (var m in patched) harmony.Unpatch(m, HarmonyPatchType.All, "sest.review.zoned-weather");
            Check(PatchProcessor.GetCurrentInstructions(visual).Count(i => Equals(i.operand, raining)) == r0, "unpatched again: the game's own visual range is back");
        }
        catch
        {
            Console.SetOut(console);
            Console.WriteLine(log.ToString());
            throw;
        }
        finally { Console.SetOut(console); }
        Console.WriteLine("Zoned weather binding: " + checks + " checks passed (12 hooks resolve on Seapower-Scripts and every callback matches its target; " + applied +
                          " applied with real Harmony; the visual and blinding transpilers replace every rain, snow and fog read one for one); no Unity, no PC gameplay claim.");
    }
}
