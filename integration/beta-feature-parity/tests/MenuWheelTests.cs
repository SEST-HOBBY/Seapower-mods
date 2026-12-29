using System;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Sest.RuntimeFixes;

// The mouse wheel in menus (MenuWheel.cs): the rules (MenuWheelRules: the
// setting, whether an area can still move, how far a turn goes), the options as
// shipped, and every member of the interface engine the feature calls, resolved
// in the engine given. Args: flat references, candidate SEST.RuntimeFixes.dll,
// sest_runtime.ini. The engine itself needs its native library, so how pages
// move is not run here.
static class MenuWheelTests
{
    static int checks;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception("FAILED: " + why); }

    static void Rules()
    {
        foreach (var (text, step) in new[] { ("2", 2f), (" 1.5 ", 1.5f), ("1", 1f), ("0", 0.5f), ("-3", 0.5f), ("40", 6f), ("", 2f), (null, 2f), ("fast", 2f), ("1,5", 2f), ("NaN", 2f) })
            Check(MenuWheelRules.Step(text) == step, "MenuWheelStep=" + text + " is " + step + ", got " + MenuWheelRules.Step(text));

        Check(MenuWheelRules.Moves(0, 500, true) && !MenuWheelRules.Moves(0, 500, false), "at its top a list moves down only");
        Check(MenuWheelRules.Moves(500, 500, false) && !MenuWheelRules.Moves(500, 500, true), "at its end it moves up only");
        Check(!MenuWheelRules.Moves(499.8f, 500, true) && !MenuWheelRules.Moves(0.2f, 500, false), "a fraction of a unit from an end is at the end");
        Check(MenuWheelRules.Moves(250, 500, true) && MenuWheelRules.Moves(250, 500, false), "in the middle it moves both ways");
        Check(!MenuWheelRules.Moves(0, 0, true) && !MenuWheelRules.Moves(0, 0, false) && !MenuWheelRules.Moves(0, 0.4f, true), "a list that fits does not move");

        Check(MenuWheelRules.Delta(-120, 2) == -240 && MenuWheelRules.Delta(120, 1.5f) == 180 && MenuWheelRules.Delta(120, 1) == 120, "a turn is scaled and keeps its direction");
        Check(MenuWheelRules.Delta(1, 0.5f) == 1 && MenuWheelRules.Delta(-1, 0.5f) == -1, "the finest turn is never lost");
    }

    static void Options(string ini)
    {
        string[] lines = File.ReadAllLines(ini).Select(l => l.Trim()).ToArray();
        Check(lines.Count(l => l == "MenuWheel=1") == 1, "MenuWheel=1 once in " + ini);
        Check(lines.Count(l => l == "MenuWheelStep=" + MenuWheelRules.Text(MenuWheelRules.DefaultStep)) == 1, "MenuWheelStep has the built-in default in " + ini);
    }

    static int Engine(string flat, string runtime)
    {
        var resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(flat);
        using (var mod = AssemblyDefinition.ReadAssembly(runtime, new ReaderParameters { AssemblyResolver = resolver }))
        using (var engine = AssemblyDefinition.ReadAssembly(Path.Combine(flat, "Noesis.NoesisGUI.dll")))
        {
            var feature = mod.MainModule.GetType("Sest.RuntimeFixes.MenuWheel");
            var called = feature.Methods.Where(m => m.HasBody).SelectMany(m => m.Body.Instructions).Select(i => i.Operand).OfType<MethodReference>()
                .Where(m => m.DeclaringType.Scope.Name.StartsWith("Noesis.NoesisGUI")).GroupBy(m => m.FullName).Select(g => g.First()).ToList();
            foreach (var member in called) Check(member.Resolve() != null, "the engine has " + member.FullName);
            Check(called.Any(m => m.Name == "RegisterClassHandler") && called.Any(m => m.Name == "RaiseEvent") && called.Any(m => m.Name == "get_TargetVerticalOffset"),
                "the feature works through the engine's own wheel event");
            var init = engine.MainModule.GetType("NoesisUnity")?.Methods.SingleOrDefault(m => m.Name == "Init" && !m.HasParameters);
            Check(init != null && init.IsStatic && init.ReturnType.FullName == "System.Void", "NoesisUnity.Init(), the engine's start");
            Check(engine.MainModule.GetType("Noesis.GUI").Fields.Any(f => f.Name == "_initialized" && f.FieldType.FullName == "System.Boolean"), "Noesis.GUI._initialized");
            // One of the engine's own assumptions the feature rests on: the wheel
            // reaches the menus as a turn of 120 a notch (3 lines of 40).
            var gui = engine.MainModule.GetType("NoesisView").Methods.Single(m => m.Name == "ProcessEvent").Body.Instructions;
            Check(gui.Any(i => i.OpCode == OpCodes.Ldc_R4 && (float)i.Operand == 40f) && gui.Any(i => (i.Operand as MethodReference)?.Name == "MouseWheel"), "NoesisView.ProcessEvent passes the wheel on, 40 to a line");
            return called.Count;
        }
    }

    static int Main(string[] args)
    {
        try
        {
            Rules();
            Options(args[2]);
            int members = Engine(args[0], args[1]);
            Console.WriteLine("PASS menu wheel: " + checks + " checks, " + members + " engine members resolved");
            return 0;
        }
        catch (Exception ex) { Console.WriteLine(ex.Message); return 1; }
    }
}
