using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using HarmonyLib;
using SeaPower;

// The MQ-25 Stingray mod's scripts on the Stingray only (StingrayWheels.cs).
// Run once on the author's own MQ25StingrayPlugin.dll, loaded after MNO as in
// the game, and once ("first") on a stand-in for a later version, whose method
// has another name and order of parameters and is in use before MNO starts.
// StingrayWheelsTests.exe <flat references> <SEST.RuntimeFixes.dll> <MQ25StingrayPlugin.dll> [first]
// No Unity: the parts' names come from the test, nothing is drawn.
static class StingrayWheelsTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks, ran, skipped;
    static string[] parts = new string[0];
    static void Check(bool ok, string what) { checks++; if (!ok) throw new Exception("FAILED: " + what); }

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        Run(Assembly.LoadFrom(Path.GetFullPath(args[1])), Path.GetFullPath(args[2]), args.Length > 3 && args[3] == "first");
    }

    // Stands for the game's ObjectBaseLoader.BuildModelHierarchy, whose
    // parameters it has; the plugin's postfix goes on it.
    [MethodImpl(MethodImplOptions.NoInlining)]
    static bool Build(ObjectBaseParameters obp, IniHandler ini, string objectIniFolder, string objectIniName) { return true; }

    // Last prefix on the plugin's step: notes whether MNO let it run. The step
    // itself needs Unity, so it is not run here.
    [HarmonyPriority(Priority.Last)]
    static bool Count(bool __runOriginal) { if (__runOriginal) ran++; else skipped++; return false; }

    static bool Runs(ObjectBaseParameters unit, string id, params string[] names)
    {
        parts = names; ran = skipped = 0;
        Build(unit, null, "aircraft", id);
        Check(ran + skipped == 1, "the plugin's step is reached once for " + id);
        return ran == 1;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static void Run(Assembly rt, string file, bool early)
    {
        var type = rt.GetType("Sest.RuntimeFixes.StingrayWheels", true);
        Func<string, string, bool> rule = (name, text) => (bool)type.GetMethod(name, All).Invoke(null, new object[] { text });
        foreach (string id in new[] { "usn_mq-25a", "usn_mq-25a_squadrons", "usn_mq25a", "USN_MQ_25B", "sest_mq-25" }) Check(rule("IsStingrayId", id), id + " is a Stingray");
        foreach (string id in new[] { "usaf_f-15ex_SEII", "raaf_mq-28a", "usn_mq-250", "raaf_f-35a", "usn_mq-4c", "aircraft", "", null }) Check(!rule("IsStingrayId", id), id + " is not a Stingray");
        foreach (string part in new[] { "Buddy_Pod_L", "buddy_pod_l_lod1", "Buddy_RAT_Prop" }) Check(rule("IsStingrayPart", part), part + " is a Stingray part");
        foreach (string part in new[] { "wheel_l", "Gear_Nose", "RAT_Prop", "pod_l", "", null }) Check(!rule("IsStingrayPart", part), part + " is no sign of a Stingray");

        type.GetField("PartNames", All).SetValue(null, (Func<ObjectBaseParameters, IEnumerable<string>>)(_ => { if (parts == null) throw new InvalidOperationException("test fault"); return parts; }));
        var unit = (ObjectBaseParameters)FormatterServices.GetUninitializedObject(typeof(ObjectBaseParameters));
        var target = typeof(StingrayWheelsTests).GetMethod("Build", All);
        var game = typeof(ObjectBase).Assembly;
        Func<bool> waits = () => (bool)type.GetField("waiting", All).GetValue(null);
        Action start = () => type.GetMethod("Start", All).Invoke(null, new object[] { game, true });
        MethodInfo step;
        if (!early)
        {
            // The plugin loads after MNO, as in the game.
            start();
            Check(waits(), "without the plugin MNO waits and changes nothing");
            step = Step(type, Assembly.LoadFrom(file));
            Check(!waits(), "MNO's hook goes in when the plugin loads");
            Use(target, step);
        }
        else
        {
            // The plugin is there first and has already worked on an aircraft.
            step = Step(type, Assembly.LoadFrom(file));
            Use(target, step);
            Check(Runs(unit, "usaf_f-15ex_SEII", "wheel_l"), "without MNO the plugin acts on an F-15EX (the fault)");
            start();
            Check(!waits(), "MNO's hook goes in at once");
        }
        Drive(unit);

        // A plugin without such a step: left alone.
        type.GetMethod("Bind", All).Invoke(null, new object[] { typeof(StingrayWheelsTests).Assembly.GetReferencedAssemblies().Select(Assembly.Load).First(a => a.GetName().Name == "0Harmony") });

        // A fault: the plugin acts as it does on its own.
        parts = null; ran = skipped = 0;
        Build(unit, null, "aircraft", "usaf_f-15ex_SEII");
        Check(ran == 1 && skipped == 0, "after a fault the plugin runs as its author made it");
        Check(Runs(unit, "raaf_f-35a", "Gear_Nose"), "and keeps running");
        Console.WriteLine("Stingray wheels: " + checks + " checks passed against " + step.DeclaringType.FullName + "." + step.Name + "; no Unity, nothing drawn, no PC gameplay claim.");
    }

    static MethodInfo Step(Type type, Assembly plugin)
    {
        var steps = (List<MethodInfo>)type.GetMethod("Targets", All).Invoke(null, new object[] { plugin });
        Check(steps.Count == 1, "one step of the plugin works on aircraft: " + string.Join(", ", steps.Select(m => m.Name)));
        return steps[0];
    }

    static void Use(MethodInfo target, MethodInfo step)
    {
        var h = new Harmony("test.plugin");
        h.Patch(target, postfix: new HarmonyMethod(step));
        h.Patch(step, prefix: new HarmonyMethod(typeof(StingrayWheelsTests).GetMethod("Count", All)));
    }

    static void Drive(ObjectBaseParameters unit)
    {
        Check(!Runs(unit, "usaf_f-15ex_SEII", "gear_l", "wheel_l", "wheel_r"), "the F-15EX keeps its own wheels");
        Check(!Runs(unit, "raaf_f-35a", "gear_nose"), "the F-35A keeps its own nose gear");
        Check(!Runs(unit, "raaf_mq-28a", "Wheel_L", "Wheel_Nose"), "the MQ-28 keeps its own wheel script alone");
        Check(!Runs(unit, "some_future_jet"), "an aircraft with no parts to name is left alone");
        Check(Runs(unit, "usn_mq-25a", "Wheel_L", "Buddy_Pod_L"), "the Stingray keeps its moving parts");
        Check(Runs(unit, "usn_tanker_copy", "Wheel_L", "Buddy_Pod_L_lod1"), "a copy of its model under another id does too");
        Check(Runs(null, "usaf_f-15ex_SEII"), "no aircraft at all is the plugin's own business");
    }
}
