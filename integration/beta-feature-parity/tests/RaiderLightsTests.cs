using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using HarmonyLib;
using SeaPower;
using UnityEngine;

// The B-21 lights option (RaiderLights.cs), against the game's own loader and
// unit data. RaiderLightsTests.exe <flat references> <SEST.RuntimeFixes.dll>
// No Unity: the parts are stand-ins and "switched off" is a list kept here.
static class RaiderLightsTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static readonly List<GameObject> off = new List<GameObject>();
    static bool fault;
    static void Check(bool ok, string what) { checks++; if (!ok) throw new Exception("FAILED: " + what); }

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        Run(Assembly.LoadFrom(Path.GetFullPath(args[1])));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static void Run(Assembly rt)
    {
        var type = rt.GetType("Sest.RuntimeFixes.RaiderLights", true);
        var game = typeof(ObjectBase).Assembly;
        var load = typeof(ObjectBaseLoader).GetMethod("AcquireModelHierarchy", All);
        Action<bool> start = on => type.GetMethod("Start", All).Invoke(null, new object[] { game, on });
        Func<int> hooks = () => Harmony.GetPatchInfo(load)?.Postfixes.Count(p => p.owner == "io.github.sest-hobby.raider-lights") ?? 0;
        start(false);
        Check(hooks() == 0, "switched off, nothing is hooked");
        start(true);
        Check(hooks() == 1, "switched on, the game's unit loader is hooked once");

        type.GetField("SwitchOff", All).SetValue(null, (Action<GameObject>)(part => { if (fault) throw new InvalidOperationException("test fault"); off.Add(part); }));
        string[] lights = (string[])type.GetField("Parts", All).GetValue(null);
        Check(lights.Length == 7 && lights.Distinct().Count() == 7, "seven light parts");
        string[] others = { "B21_Nose_Gear_Landing_Lamp_L", "B21_Nose_Gear_Landing_Lamp_R", "Gear_Nose", "B21_Crew_L_FlightSuit" };

        var raider = Unit(lights.Concat(others));
        Loaded(type, raider);
        Check(Same(off, lights.Select(n => raider._objectsDictionary[n])), "the seven parts go dark, nothing else");
        Check(Same(raider._subModelsToHide, off), "the game keeps them hidden after damage");
        Loaded(type, raider);
        Check(raider._subModelsToHide.Count() == 7, "a second load lists no part twice");

        off.Clear();
        var other = Unit(new[] { "Port_position_light_upper", "Gear_Nose" });
        Loaded(type, other);
        Loaded(type, null);
        Loaded(type, (ObjectBaseParameters)FormatterServices.GetUninitializedObject(typeof(ObjectBaseParameters)));
        Check(off.Count == 0 && !other._subModelsToHide.Any(), "another aircraft, no unit and an unfinished one are left alone");

        fault = true;
        Loaded(type, Unit(lights));
        fault = false;
        Loaded(type, Unit(lights));
        Check(off.Count == 0, "after a fault the lights stay as the author made them");
        Console.WriteLine("B-21 lights option: " + checks + " checks passed on " + load.DeclaringType.FullName + "." + load.Name + "; no Unity, nothing drawn, no PC gameplay claim.");
    }

    // By reference: a stand-in part has no native half to compare.
    static bool Same(IEnumerable<GameObject> a, IEnumerable<GameObject> b) => a.Count() == b.Count() && a.Zip(b, (x, y) => ReferenceEquals(x, y)).All(same => same);

    static void Loaded(Type type, ObjectBaseParameters unit) => type.GetMethod("Loaded", All).Invoke(null, new object[] { unit });

    static ObjectBaseParameters Unit(IEnumerable<string> names)
    {
        var unit = (ObjectBaseParameters)FormatterServices.GetUninitializedObject(typeof(ObjectBaseParameters));
        foreach (string field in new[] { "_objectsDictionary", "_subModelsToHide" })
        {
            FieldInfo f = typeof(ObjectBaseParameters).GetField(field, All);
            f.SetValue(unit, Activator.CreateInstance(f.FieldType));
        }
        foreach (string name in names) unit._objectsDictionary.Add(name, (GameObject)FormatterServices.GetUninitializedObject(typeof(GameObject)));
        return unit;
    }
}
