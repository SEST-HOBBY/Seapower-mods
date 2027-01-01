using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

// Work that the J-15, J-16 and carrier mods repeat (ModRepeats.cs): run on the
// authors' own plugins, loaded after MNO as in the game. Their search and line
// need Unity, so a last prefix counts whether MNO let them run.
// ModRepeatsTests.exe <flat references> <SEST.RuntimeFixes.dll> <plugin.dll>...
static class ModRepeatsTests
{
    // Apart from the checks: their fields need the resolver set here.
    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        Go(args);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static void Go(string[] args) { ModRepeatsChecks.Run(Assembly.LoadFrom(Path.GetFullPath(args[1])), args.Skip(2).Select(Path.GetFullPath).ToArray()); }
}

static class ModRepeatsChecks
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks, ran;
    static double now;
    static Transform[] found;
    static void Check(bool ok, string what) { checks++; if (!ok) throw new Exception("FAILED: " + what); }

    // These stand for the mod's own code. They run after MNO's prefix (Last) and
    // skip the body; __runOriginal then says no to MNO's postfix, so the postfix
    // is called here as Harmony would after a real search.
    [HarmonyPriority(Priority.Last)]
    static bool Search(object __0, ref Transform[] __result, bool __runOriginal)
    {
        if (!__runOriginal) return false;
        ran++; __result = found; after(__0, found);
        return false;
    }
    [HarmonyPriority(Priority.Last)]
    static bool Line(bool __runOriginal) { if (__runOriginal) ran++; return false; }
    [HarmonyPriority(Priority.Last)]
    static bool Scan(ref float ____nextScan, bool __runOriginal) { if (__runOriginal) { ran++; ____nextScan = (float)now + 1; } return false; }
    static Action<object, Transform[]> after;

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void Run(Assembly rt, string[] files)
    {
        Type type = rt.GetType("Sest.RuntimeFixes.ModRepeats", true);
        var waiting = (System.Collections.Generic.HashSet<string>)type.GetField("waiting", All).GetValue(null);
        type.GetField("Now", All).SetValue(null, (Func<double>)(() => now));
        after = (prm, result) => type.GetMethod("AfterSearch", All).Invoke(null, new object[] { prm, result, true });
        type.GetMethod("Start", All).Invoke(null, new object[] { typeof(SeaPower.ObjectBase).Assembly, false });
        Check(waiting.Count == 0, "ModRepeats=0 looks for nothing");
        type.GetMethod("Start", All).Invoke(null, new object[] { typeof(SeaPower.ObjectBase).Assembly, true });
        Check(waiting.Count == 6, "MNO waits for the six plugins");

        var harmony = new Harmony("test");
        foreach (string file in files)
        {
            string name = AssemblyName.GetAssemblyName(file).Name;
            Assembly plugin = Assembly.LoadFrom(file);
            Check(!waiting.Contains(name), name + " is met as it loads");
            var target = (MethodInfo)type.GetMethod("Target", All).Invoke(null, new object[] { plugin });
            Check(target != null, name + " has the method MNO knows");
            Patches patches = Harmony.GetPatchInfo(target);
            Check(patches != null && patches.Prefixes.Count == 1 && patches.Prefixes[0].owner == "io.github.sest-hobby.mod-repeats", name + ": MNO's hook is on it");
            if (target.Name == "Lookup") { Partner(type, target); continue; }
            harmony.Patch(target, new HarmonyMethod(typeof(ModRepeatsChecks).GetMethod(target.Name == "FindPetals" ? "Search" : target.Name == "Update" ? "Scan" : "Line", All)));
            if (target.Name == "Update") Rotors(type, target);
            else if (target.Name == "FindPetals") Petals(target); else Lines(target);
        }
        Check(waiting.Count == 6 - files.Length, "only the plugins that are there were taken");
        // An assembly without either method.
        Check(type.GetMethod("Target", All).Invoke(null, new object[] { typeof(Harmony).Assembly }) == null, "another assembly has nothing to hook");
        Console.WriteLine("ModRepeats: " + checks + " checks passed");
    }

    // The author's own code runs here; typeByName counts Harmony's slow search.
    static int asked;
    static void Asked() { asked++; }
    static void Partner(Type type, MethodInfo lookup)
    {
        FieldInfo looked = lookup.DeclaringType.GetField("_looked", All);
        new Harmony("count").Patch(typeof(AccessTools).GetMethod("TypeByName"), new HarmonyMethod(typeof(ModRepeatsChecks).GetMethod("Asked", All)));
        // As the altitude order reaches it: GunshipHost's own question, for no aircraft.
        MethodInfo order = lookup.DeclaringType.GetMethod("IsRcAirCwControl", All);
        Action ask = () => order.Invoke(null, new object[] { null });
        ask();
        Check(asked == 0 && (bool)looked.GetValue(null), "no search without Realistic Combat, and none later");
        ask();
        Check(asked == 0, "the second order does not search either");
        // A stand-in for that mod, loaded after everything else.
        var names = new AssemblyName("RealisticCombatStandIn");
        string file = Path.Combine(Path.GetTempPath(), "mno-rc-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(file);
        try
        {
            var made = AppDomain.CurrentDomain.DefineDynamicAssembly(names, System.Reflection.Emit.AssemblyBuilderAccess.Save, file);
            made.DefineDynamicModule("m", "rc.dll").DefineType("RealisticCombat.RealisticCombatMod", TypeAttributes.Public).CreateType();
            made.Save("rc.dll");
            Assembly.Load(File.ReadAllBytes(Path.Combine(file, "rc.dll")));
        }
        finally { Directory.Delete(file, true); }
        looked.SetValue(null, false);
        ask();
        Check(asked == 2 && (bool)looked.GetValue(null), "with Realistic Combat there the mod looks for itself, not " + asked);
    }

    static int Searches(MethodInfo find, object aircraft, double at)
    {
        now = at; ran = 0;
        object result = find.Invoke(null, new[] { aircraft });
        Check(ran == 1 || result == null, "a search that is not made gives nothing");
        return ran;
    }

    static void Petals(MethodInfo find)
    {
        object none = new object(), other = new object(), has = new object();
        found = null;
        Check(Searches(find, none, 100) == 1, "the first search is made");
        Check(Searches(find, none, 100.5) == 0, "not again half a second later");
        Check(Searches(find, other, 100.5) == 1, "another aircraft has its own search");
        Check(Searches(find, none, 101) == 1 && Searches(find, none, 102.9) == 0 && Searches(find, none, 103) == 1, "after one second, then two");
        int total = 0;
        for (double t = 103; t < 3703; t += 0.1) total += Searches(find, none, t);
        Check(total > 55 && total < 70, "about once a minute in the end, not " + total + " an hour");
        found = new Transform[1];
        Check(Searches(find, none, 3800) == 1, "petals that turn up later are found");
        Check(Searches(find, has, 3800) == 1 && Searches(find, has, 3800) == 1, "a search with petals is never held back");
        Check(Searches(find, null, 3800) == 1, "no aircraft: the mod decides");
    }

    static void Lines(MethodInfo emit)
    {
        Func<string, int> line = what => { ran = 0; emit.Invoke(null, new object[] { what, null, "" }); return ran; };
        Check(line("SetVisible(false)") == 0, "the line for a hidden carrier is left out");
        foreach (string what in new[] { "setDestroyedFlag()", "destroyObject()", "Disable()", "Compartments.Sink()", null }) Check(line(what) == 1, "the line " + what + " stays");
    }

    static void Rotors(Type type, MethodInfo update)
    {
        object add = System.Runtime.Serialization.FormatterServices.GetUninitializedObject(update.DeclaringType);
        System.Collections.Generic.List<SeaPower.ObjectBase> units = null;
        SeaPower.ObjectBase z20 = null;
        int looks = 0;
        type.GetField("Frame", All).SetValue(null, (Func<float>)(() => (float)now));
        type.GetField("Battle", All).SetValue(null, (Func<System.Collections.Generic.List<SeaPower.ObjectBase>>)(() => units));
        type.GetField("HasRotors", All).SetValue(null, (Func<SeaPower.ObjectBase, bool>)(u => { looks++; return ReferenceEquals(u, z20); }));
        Func<double, double, int> scans = (from, to) => { ran = 0; for (now = from; now < to; now += 0.05) update.Invoke(add, null); return ran; };
        Func<Type, SeaPower.ObjectBase> unit = t => (SeaPower.ObjectBase)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(t);
        int n = scans(10, 20);
        Check(n >= 9 && n <= 10, "outside a battle once a second as before, not " + n + " in ten");
        units = new System.Collections.Generic.List<SeaPower.ObjectBase>();
        for (int i = 0; i < 30; i++) units.Add(unit(i % 2 == 0 ? typeof(SeaPower.Helicopter) : typeof(SeaPower.Aircraft)));
        Check(scans(20, 200) == 0 && looks == 45, "a battle without a Z-20: no search, each helicopter looked at three times");
        units.Add(z20 = unit(typeof(SeaPower.Helicopter)));
        Check(scans(200, 202) == 1, "one search when a Z-20 joins");
        Check(scans(202, 300) == 0, "and no more for it");
        SeaPower.ObjectBase late = unit(typeof(SeaPower.Helicopter)); units.Add(late);
        Check(scans(300, 302) == 0, "a model that is not ready yet");
        z20 = late;
        Check(scans(302, 310) == 1, "is found at the next look");
        n = scans(310, 1510);
        Check(n == 3 || n == 4, "otherwise once in five minutes, not " + n + " in twenty");
        units = null;
        n = scans(1511, 1521);
        Check(n >= 9 && n <= 11, "back to once a second after the battle, not " + n + " in ten");
    }
}
