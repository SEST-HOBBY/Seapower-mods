using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml;
using Sest.UiFixes;

// The see-through setting of every window: its rules, what it remembers, the
// text of its button against the game's Noesis assembly, and what it binds in
// the game. Nothing here draws a window.
static class WindowFadeTests
{
    const BindingFlags All = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception(why); }
    static void Same(object got, object want, string why) { Check(Equals(got, want), why + ": expected " + want + ", got " + got); }

    static void Rules()
    {
        int at = 100;
        foreach (int step in new[] { 75, 50, 25, 100 }) { at = WindowFadeRules.Next(at, false); Same(at, step, "a click: more see-through, then solid again"); }
        foreach (int step in new[] { 25, 50, 75, 100 }) { at = WindowFadeRules.Next(at, true); Same(at, step, "right click goes the other way"); }
        Same(WindowFadeRules.Next(60, false), 75, "an unknown step counts as solid");
        Same(WindowFadeRules.Label(100), "Solid", "the button says so"); Same(WindowFadeRules.Label(25), "25 %", "and the percentage");

        foreach (int back in new[] { 0x2B2D31, 0x242629, 0x1E1F22, 0x151D24, 0x1B1D21 })
            Check(WindowFadeRules.IsChrome(255, back >> 16, back >> 8 & 255, back & 255), "a window's background: " + back.ToString("X6"));
        Check(WindowFadeRules.IsChrome(0xED, 0x15, 0x1D, 0x24), "the F11 window's");
        foreach (int other in new[] { 0x393D40, 0x3F4147, 0xC04A3C, 0x5B1F1F, 0x277DCD, 0x0F1A33, 0xD8D0BE, 0x949AA1, 0x000000 })
            Check(!WindowFadeRules.IsChrome(255, other >> 16, other >> 8 & 255, other & 255), "not a background: " + other.ToString("X6"));
        Check(!WindowFadeRules.IsChrome(0x33, 0x2B, 0x2D, 0x31), "a tint over something else is not one");

        Same(WindowFadeRules.Alpha(255, 100, 3), 255, "solid is solid at any depth");
        Same(WindowFadeRules.Alpha(255, 50, 0), 127, "half of the window's own");
        Same(WindowFadeRules.Alpha(0xED, 50, 1), 118, "and of the one on it");
        Same(WindowFadeRules.Alpha(255, 50, 2), 0, "further ones would make it solid again");
        Check(!WindowFadeRules.BrightText(75) && WindowFadeRules.BrightText(50) && WindowFadeRules.BrightText(25), "bright text from half on");
    }

    static void Memory()
    {
        var levels = new WindowFadeLevels();
        Same(levels.Of("ContactsModel"), 100, "a new window is solid");
        levels.Set("ContactsModel", 50); levels.Set("B#Two", 25); levels.Set("C", 75); levels.Set("C", 100); levels.Set("D", 60); levels.Set("", 50);
        Same(levels.Encode(), "B#Two=25\nContactsModel=50", "only see-through windows are written down");
        var again = new WindowFadeLevels(); again.Restore(levels.Encode().Replace("\n", "\r\n") + "\r\n");
        Same(again.Encode(), levels.Encode(), "the file reads back");
        again.Restore("junk\n=50\nA=\nA=x\nA=-25\nA=60\nE = 25\nF=100"); Same(again.Encode(), "E=25", "lines that cannot be read are left out");
        again.Restore(null); Same(again.Encode(), "", "no file, no settings");
        Same(WindowFadeRules.Key("Model", ""), "Model", "a window without a name");
        Same(WindowFadeRules.Key("Model", "a=b\r\n"), "Model#ab", "a name never breaks the file");
        Check(WindowFadeRules.SwitchedOn(null) && WindowFadeRules.SwitchedOn(new[] { "[Runtime]", "MenuWheel=1" }), "on unless switched off");
        Check(!WindowFadeRules.SwitchedOn(new[] { "[Runtime]", "; note", " windowseethrough = 0 " }) && WindowFadeRules.SwitchedOn(new[] { "[Runtime]", "WindowSeeThrough=1" }), "the switch in sest_runtime.ini");
        Check(WindowFadeRules.SwitchedOn(new[] { "[Other]", "WindowSeeThrough=0" }), "only under [Runtime]");
        Check(!WindowFadeRules.Takes("MessageBoxViewModel", "") && !WindowFadeRules.Takes("X", "PopupRebindWindow") && WindowFadeRules.Takes("ContactsModel", "SestContactsWindow"), "questions stay solid");
    }

    static Type Property(Type type, string name)
    {
        for (; type != null; type = type.BaseType)
            if (type.GetProperty(name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly) is PropertyInfo found) return found.PropertyType;
        return null;
    }

    static void Button(Assembly ui, Assembly noesis)
    {
        var fade = ui.GetType("Sest.UiFixes.WindowFade", true);
        var document = new XmlDocument(); document.LoadXml((string)fade.GetField("ButtonXaml", All).GetRawConstantValue());
        var root = document.DocumentElement; var type = noesis.GetType("Noesis." + root.LocalName, true);
        foreach (XmlAttribute a in root.Attributes)
        {
            if (a.Name == "xmlns") continue;
            var kind = Property(type, a.Name);
            Check(kind != null, "the button has no " + a.Name);
            if (kind.IsEnum) Check(Enum.IsDefined(kind, a.Value), a.Name + "='" + a.Value + "'");
        }
        Same(root.GetAttribute("Name"), fade.GetField("ButtonName", All).GetRawConstantValue(), "found again by its name");
        Same(root.GetAttribute("Width"), fade.GetField("ButtonWidth", All).GetRawConstantValue().ToString(), "the width the Formation Manager's bar counts with");
    }

    // Whatever the code names in the game or in Noesis must be in this build.
    static void References(string uiFile, string folder)
    {
        var resolver = new Mono.Cecil.DefaultAssemblyResolver(); resolver.AddSearchDirectory(folder);
        var module = Mono.Cecil.ModuleDefinition.ReadModule(uiFile, new Mono.Cecil.ReaderParameters { AssemblyResolver = resolver });
        var types = new List<Mono.Cecil.TypeDefinition>();
        void Add(Mono.Cecil.TypeDefinition type) { types.Add(type); foreach (var inner in type.NestedTypes) Add(inner); }
        foreach (var type in module.Types.Where(t => t.Name.StartsWith("WindowFade"))) Add(type);
        var seen = new HashSet<string>();
        foreach (var method in types.SelectMany(t => t.Methods).Where(m => m.HasBody))
            foreach (var line in method.Body.Instructions)
            {
                if (!(line.Operand is Mono.Cecil.MemberReference member) || member is Mono.Cecil.TypeReference) continue;
                string scope = member.DeclaringType?.GetElementType().Scope?.Name;
                if (scope != "Seapower-Scripts" && scope != "Noesis.NoesisGUI" || !seen.Add(member.FullName)) continue;
                bool found = member is Mono.Cecil.MethodReference call ? call.Resolve() != null : ((Mono.Cecil.FieldReference)member).Resolve() != null;
                Check(found, "this game build has no " + member.FullName);
            }
        Check(seen.Count > 40, "its members were looked at (" + seen.Count + ")");
    }

    static void Game(Assembly ui, Assembly game, Assembly noesis)
    {
        var window = game.GetType("SeapowerUI.Window", true); var fade = ui.GetType("Sest.UiFixes.WindowFade", true);
        foreach (var hook in new[] { (window, "OnInitialized", "Arrived"), (window, "OnUnload", "Left"), (game.GetType("NoesisView") ?? noesis.GetType("NoesisView", true), "LateUpdate", "BeforeDraw") })
        {
            var target = hook.Item1.GetMethod(hook.Item2, All, null, Type.EmptyTypes, null);
            Check(target != null && !target.IsStatic && target.ReturnType == typeof(void) && target.DeclaringType == hook.Item1, "the game's own " + hook.Item2);
            var mine = fade.GetMethod(hook.Item3, All);
            Check(mine != null && mine.IsStatic && mine.ReturnType == typeof(void), "the hook " + hook.Item3);
            Check(mine.GetParameters().All(p => p.Name == "__instance" && p.ParameterType == hook.Item1), hook.Item3 + " takes the window");
        }
        var kinds = game.GetTypes().Where(t => t.Name.EndsWith("ViewModel")).Select(t => t.Name).ToList();
        foreach (string asks in new[] { "MessageBoxViewModel", "PrivacyMessageViewModel", "ProgressBoxViewModel", "InputBoxViewModel" })
            Check(kinds.Contains(asks) && !WindowFadeRules.Takes(asks, ""), "a question the game asks: " + asks);
        Check(kinds.Contains("FormationManagerViewModel"), "the Formation Manager, whose setting is shared");
    }

    static int Main(string[] args)
    {
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
        {
            string file = Path.Combine(args[0], new AssemblyName(e.Name).Name + ".dll");
            return File.Exists(file) ? Assembly.LoadFrom(file) : null;
        };
        try
        {
            Rules(); Memory();
            var ui = Assembly.LoadFrom(args[1]); var noesis = Assembly.LoadFrom(Path.Combine(args[0], "Noesis.NoesisGUI.dll"));
            Button(ui, noesis);
            References(args[1], args[0]);
            Game(ui, Assembly.LoadFrom(Path.Combine(args[0], "Seapower-Scripts.dll")), noesis);
            Console.WriteLine("See-through setting of every window: " + checks + " checks passed (rules, settings, button and game bindings; no window is drawn).");
            return 0;
        }
        catch (Exception error)
        {
            while (error is TargetInvocationException && error.InnerException != null) error = error.InnerException;
            Console.WriteLine("FAILED after " + checks + " checks: " + error); return 1;
        }
    }
}
