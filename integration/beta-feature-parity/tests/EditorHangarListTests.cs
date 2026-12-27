using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using HarmonyLib;
using Mono.Cecil;
using Mono.Cecil.Cil;
using SeaPower;
using SeapowerUI.ViewModels;

// The mission editor's hangar lists without the aircraft hidden from the
// editor (EditorHangarList.cs), against the game's own classes.
// EditorHangarListTests.exe <flat references> <SEST.RuntimeFixes.dll>
// The hangar's editor, its lists, menu entries, aircraft and unit data are the
// game's classes; the lists are filled here as its constructor fills them,
// which needs a mission editor and Unity. First the premises read from
// the game's code. No Unity and no XAML: how the menu looks is the owner's test.
static class EditorHangarListTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    const string Id = "io.github.sest-hobby.editor-hangar-list";
    static int checks;
    static void Check(bool ok, string what) { checks++; if (!ok) throw new Exception("FAILED: " + what); }

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        Run(refs, Assembly.LoadFrom(Path.GetFullPath(args[1])));
    }

    // What the fix rests on, read from the game's code: the constructor adds an
    // entry named after each aircraft of VehiclesOnBoard, in one pass; a
    // mission's air group is written from VehiclesOnBoard, not from the menu.
    static bool Premises(string refs)
    {
        using (var game = AssemblyDefinition.ReadAssembly(Path.Combine(refs, "Seapower-Scripts.dll")))
        {
            TypeDefinition editor = game.MainModule.GetType("SeapowerUI.ViewModels.FlightDeckEditorViewModel");
            MethodDefinition[] made = editor.Methods.Where(m => m.IsConstructor && !m.IsStatic).ToArray();
            Check(made.Length == 1, "a hangar's editor has one constructor");
            List<string> calls = made[0].Body.Instructions.Where(i => i.Operand is MethodReference).Select(i => ((MethodReference)i.Operand).Name).ToList();
            int entry = calls.LastIndexOf("get_AddableVehicles");
            Check(calls.Count(c => c == "get_AddableVehicles") == 1 && entry > 0, "it fills the menu in one place");
            Check(calls.Skip(entry).Take(12).Contains("get_DisplayName") && calls.Take(entry).Reverse().Take(4).Contains("get_Current") && calls.Take(entry).Reverse().Take(8).Contains("get_VehiclesOnBoard"),
                "one entry for each aircraft of VehiclesOnBoard, under its name: " + string.Join(" ", calls.Skip(entry - 6).Take(18)));
            Check(!editor.Methods.Where(m => m.HasBody && !m.IsConstructor && m.Name != "get_AddableVehicles").SelectMany(m => m.Body.Instructions).Any(i => (i.Operand as MethodReference)?.Name == "get_AddableVehicles"),
                "nothing else of the hangar's editor reads or fills the menu");
            TypeDefinition model = game.MainModule.GetType("SeaPower.MissionEditorModel");
            var users = Nested(model).SelectMany(t => t.Methods).Where(m => m.HasBody).SelectMany(m => m.Body.Instructions).Select(i => (i.Operand as MethodReference)).Where(m => m?.DeclaringType.Name == "FlightDeckEditorViewModel").Select(m => m.Name).ToList();
            Check(users.Contains("get_VehiclesOnBoard") && !users.Contains("get_AddableVehicles"), "a mission is saved from VehiclesOnBoard, not from the menu");
            return editor.Properties.Any(p => p.Name == "AircraftBrowser");
        }
    }
    static IEnumerable<TypeDefinition> Nested(TypeDefinition type) => new[] { type }.Concat(type.NestedTypes.SelectMany(Nested));

    static FlightDeckEditorViewModel hangar;
    static MethodInfo made;

    [MethodImpl(MethodImplOptions.NoInlining)]
    static void Run(string refs, Assembly rt)
    {
        bool picker = Premises(refs);
        Type type = rt.GetType("Sest.RuntimeFixes.EditorHangarList", true);
        Assembly game = typeof(ObjectBase).Assembly;
        ConstructorInfo target = typeof(FlightDeckEditorViewModel).GetConstructors(All).Single(c => !c.IsStatic);
        Action<bool> start = on => type.GetMethod("Start", All).Invoke(null, new object[] { game, on });
        Func<int> hooks = () => Harmony.GetPatchInfo(target)?.Postfixes.Count(p => p.owner == Id) ?? 0;
        start(false);
        Check(hooks() == 0, "EditorHangarList=0: nothing is hooked");
        start(true);
        Check(hooks() == 1, "on: the hangar's editor is hooked once");
        made = Harmony.GetPatchInfo(target).Postfixes.Single(p => p.owner == Id).PatchMethod;

        // The game's library needs Unity, so a stand-in answers here; the real
        // look-up is compiled against this game, which fails on a missing member.
        FieldInfo look = type.GetField("Unit", All);
        var real = (Func<string, SimpleObjectParameters>)look.GetValue(null);
        RuntimeHelpers.PrepareMethod(real.Method.MethodHandle);
        Check(typeof(UnitMetadataProvider).GetProperty("UnitData", All).PropertyType == typeof(Dictionary<(string, string), (int, SimpleObjectParameters)>), "the game's library has the shape the look-up reads");
        bool fault = false;
        look.SetValue(null, (Func<string, SimpleObjectParameters>)(file => { if (fault) throw new InvalidOperationException("test fault"); units.TryGetValue(file, out var unit); return unit; }));

        Library(("usaf_f_15c", null), ("usaf_f_47", new[] { ObjectBase.HiddenIn.Encyclopedia, ObjectBase.HiddenIn.MissionEditor }), ("usaf_f_47_aurora", new ObjectBase.HiddenIn[0]),
            ("usn_fa_xx", new[] { ObjectBase.HiddenIn.Encyclopedia, ObjectBase.HiddenIn.MissionEditor }), ("usn_museum", new[] { ObjectBase.HiddenIn.Encyclopedia }), ("usn_fa_47", null));
        var names = new[] { ("usaf_f_15c", "F-15C Eagle"), ("usaf_f_47", "F-47A Talon"), ("usaf_f_47_aurora", "F-47 Aurora"), ("usn_fa_xx", "F/A-38A Specter"), ("usn_museum", "Museum piece"), ("usn_fa_47", "F/A-47 Aurora"), ("not_in_the_library", "Unknown") };

        // A new air base: the two hidden aircraft are not offered.
        Hangar(names);
        Made();
        Check(Menu() == "F-15C Eagle|F-47 Aurora|Museum piece|F/A-47 Aurora|Unknown", "a new air base offers neither the Talon nor the Specter: " + Menu());
        Check(hangar.VehiclesOnBoard.Count == names.Length, "the base still knows every aircraft it can take");
        Made();
        Check(Menu() == "F-15C Eagle|F-47 Aurora|Museum piece|F/A-47 Aurora|Unknown", "a second pass takes nothing more");

        // A mission saved with a Talon aboard: it stays, and so does its entry.
        Hangar(names);
        VehicleTypeOnBoard talon = hangar.VehiclesOnBoard[1];
        talon.Numbers = 12;
        hangar.CustomVehiclesOnBoard.Add(talon);
        Made();
        Check(Menu() == "F-15C Eagle|F-47A Talon|F-47 Aurora|Museum piece|F/A-47 Aurora|Unknown", "a mission with a Talon aboard keeps its entry, the Specter goes: " + Menu());
        Check(talon.Numbers == 12 && hangar.CustomVehiclesOnBoard.Single() == talon && hangar.VehiclesOnBoard.Contains(talon), "and its aircraft are untouched");
        // All twelve readied on the ground: none left in the hangar, the type still in its list.
        Hangar(names);
        hangar.CustomVehiclesOnBoard.Add(hangar.VehiclesOnBoard[1]);
        Made();
        Check(Menu().Contains("F-47A Talon"), "a type in the hangar's own list stays with none left inside");
        // The default air group, where the hangar's own list is empty.
        Hangar(names);
        hangar.VehiclesOnBoard[3].Numbers = 4;
        Made();
        Check(Menu().Contains("F/A-38A Specter") && !Menu().Contains("F-47A Talon"), "a hidden aircraft of the base's default air group stays");

        // Two aircraft of one name: the hidden one's entry goes, by its place.
        Library(("old_su30", new[] { ObjectBase.HiddenIn.MissionEditor }), ("new_su30", null));
        Hangar(("new_su30", "Su-30MKK"), ("old_su30", "Su-30MKK"));
        ContextMenuItem kept = hangar.AddableVehicles[0];
        Made();
        Check(hangar.AddableVehicles.Single() == kept, "two aircraft under one name: the hidden one's entry goes");

        // Another mod's entry in the menu: left alone.
        Hangar(("new_su30", "Su-30MKK"), ("old_su30", "Su-30MKK"));
        hangar.AddableVehicles.Add(new ContextMenuItem("Another mod's entry"));
        Made();
        Check(hangar.AddableVehicles.Count == 3, "a menu another mod changed is left alone");
        Hangar(("new_su30", "Su-30MKK"), ("old_su30", "Su-30MKK"));
        hangar.AddableVehicles[1].Label = "Renamed";
        Made();
        Check(hangar.AddableVehicles.Count == 2, "so is one with other names");

        Hangar();
        Made();
        Check(hangar.AddableVehicles.Count == 0, "a base with no aircraft");
        fault = true;
        Hangar(("old_su30", "Su-30MKK"));
        Made();
        fault = false;
        Made();
        Check(hangar.AddableVehicles.Count == 1, "after a fault the menu stays as the game makes it");

        Console.WriteLine("Mission editor hangar list: " + checks + " checks passed on " + (picker ? "a game with the aircraft picker (beta)" : "a game with the hangar menu only (default version)") + "; no Unity, nothing drawn, no PC gameplay claim.");
    }

    static void Made() => made.Invoke(null, new object[] { hangar });
    static string Menu() => string.Join("|", hangar.AddableVehicles.Select(e => (string)e.Label));

    static void Hangar(params (string file, string name)[] aircraft)
    {
        hangar = (FlightDeckEditorViewModel)FormatterServices.GetUninitializedObject(typeof(FlightDeckEditorViewModel));
        foreach (string list in new[] { "_vehiclesOnBoard", "_customVehiclesOnBoard", "<AddableVehicles>k__BackingField" }) Set(hangar, list, null);
        foreach (var one in aircraft)
        {
            var type = new VehicleTypeOnBoard { _fileName = one.file, DisplayName = one.name };
            hangar.VehiclesOnBoard.Add(type);
            hangar.AddableVehicles.Add(new ContextMenuItem(one.name, null, null, null, null, ""));
        }
    }

    static readonly Dictionary<string, SimpleObjectParameters> units = new Dictionary<string, SimpleObjectParameters>();
    static void Library(params (string file, ObjectBase.HiddenIn[] hidden)[] aircraft)
    {
        units.Clear();
        foreach (var one in aircraft)
        {
            var unit = (SimpleObjectParameters)FormatterServices.GetUninitializedObject(typeof(SimpleObjectParameters));
            unit._hiddenIn = one.hidden == null ? null : new HashSet<ObjectBase.HiddenIn>(one.hidden);
            units[one.file] = unit;
        }
    }

    // value null: a new one of the field's own type.
    static void Set(object owner, string name, object value)
    {
        Type type = owner as Type ?? owner.GetType();
        FieldInfo field = type.GetField(name, All) ?? throw new MissingFieldException(type.FullName, name);
        field.SetValue(owner is Type ? null : owner, value ?? Activator.CreateInstance(field.FieldType));
    }
}
