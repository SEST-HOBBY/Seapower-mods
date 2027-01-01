using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Sest.RuntimeFixes;

// The MNO Gallery from the screens before a battle (GalleryLink.cs): the rules
// (GalleryLinkRules: the page's address and title, the key, the campaign bar's
// line, where a window goes on another screen), the options as shipped, the bar
// of the Dynamic Campaign Mod given, and every member of the game, of Dynamic
// Campaign Mod, of the interface engine and of Unity the feature uses. Args:
// flat references, candidate SEST.RuntimeFixes.dll, sest_runtime.ini, the
// gallery page, DynamicCampaignMod.dll, [another build's Seapower-Scripts.dll].
// Drawing the buttons needs the engine's native library, moving a window needs
// Windows: neither is run here.
static class GalleryLinkTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception("FAILED: " + why); }

    static void Rules(string page)
    {
        string title = System.Net.WebUtility.HtmlDecode(Between(File.ReadAllText(page), "<title>", "</title>"));
        Check(GalleryLinkRules.IsPage(title + " - Google Chrome") && GalleryLinkRules.IsPage(title + " \u2014 Mozilla Firefox"), "a browser window with the page is known by its title: " + title);
        Check(!GalleryLinkRules.IsPage("Sea Power") && !GalleryLinkRules.IsPage("") && !GalleryLinkRules.IsPage(null), "other windows are left alone");

        string address = GalleryLinkRules.Address("/games/Program Files (x86)/workshop/3849057685/Gallery/gallery.html");
        Check(address == "file:///games/Program%20Files%20(x86)/workshop/3849057685/Gallery/gallery.html", "the address is escaped: " + address);
        Check(GalleryLinkRules.Page("pack") == Path.Combine("pack", "Gallery", "gallery.html"), "the page is in the pack's Gallery folder");

        Func<string, string> plain = name => null, proton = name => name == "STEAM_COMPAT_DATA_PATH" ? "/home/deck/compatdata/1286220" : null, wine = name => name == "WINEPREFIX" ? "/home/me/.wine" : "";
        Check(GalleryLinkRules.OutsideGame("1", true, plain), "on Windows the browser is started outside the game");
        Check(!GalleryLinkRules.OutsideGame("0", true, plain) && !GalleryLinkRules.OutsideGame("", true, plain), "GalleryOutside=0 leaves it to the game");
        Check(!GalleryLinkRules.OutsideGame("1", false, plain) && !GalleryLinkRules.OutsideGame("1", true, proton) && !GalleryLinkRules.OutsideGame("1", true, wine), "off Windows and under Proton or Wine the game opens the page");
        Check(GalleryLinkRules.Shell("C:\\Windows").EndsWith("explorer.exe") && GalleryLinkRules.Shell("C:\\Windows").StartsWith("C:\\Windows"), "the shell is Windows' own, by its full path");
        Check(GalleryLinkRules.ShellArguments("C:\\Program Files (x86)\\Steam\\Gallery\\gallery.html") == "\"C:\\Program Files (x86)\\Steam\\Gallery\\gallery.html\"", "the page's path is one argument");
        Check(new[] { GalleryLinkRules.Opened(true, false), GalleryLinkRules.Opened(false, true), GalleryLinkRules.Opened(false, false) }.Distinct().Count() == 3
            && GalleryLinkRules.Opened(false, false).Contains("Steam") && GalleryLinkRules.Opened(false, true).StartsWith("gallery opened: "), "each way of opening has its own log line");

        foreach (var (text, fine) in new[] { ("Ctrl+F1", true), ("Alt+G", true), ("F4", true), ("G", false), ("Shift+G", false), ("Shift+F2", true), ("F", false), ("Fish", false) })
            Check(GalleryLinkRules.Usable(MnoToolsRules.Parse(text, k => true)) == fine, "GalleryKey=" + text + (fine ? " is taken" : " would be typed"));
        Check(GalleryLinkRules.Tip("Ctrl+F1").EndsWith("(Ctrl+F1)") && !GalleryLinkRules.Tip(null).Contains("("), "the tooltip names the key only when there is one");

        const string entry = "<ToggleButton IsChecked=\"{Binding EncyclopediaOpen, Mode=TwoWay}\"><ToggleButton.ToolTip><TextBlock Text=\"Encyclopedia\"/>", line = "<TextBlock Text=\"Old.\" Style=\"{StaticResource TipLine}\"/>", end = "</ToggleButton.ToolTip>";
        Check(GalleryLinkRules.BarText(line + entry + line + end + line, null) == line + entry + line.Replace("Old.", "Opens the MNO Gallery in your browser. Shift+click: the game's own encyclopedia.") + end + line, "only the entry's own line is changed");
        foreach (string other in new[] { null, "<a/>", line, entry + end + line, entry + line, entry + line.Replace("Text=", "Name=") + end })
            Check(GalleryLinkRules.BarText(other, null) == null, "a bar built otherwise is left as it is: " + other);

        GalleryLinkRules.Box left = new GalleryLinkRules.Box(0, 0, 2560, 1400), right = new GalleryLinkRules.Box(2560, 0, 4480, 1040), above = new GalleryLinkRules.Box(200, -1080, 2120, 0);
        Is(GalleryLinkRules.Moved(new GalleryLinkRules.Box(100, 80, 1300, 880), left, right), 2660, 80, 1200, 800, "a window that fits keeps its size and its distance from the corner");
        Is(GalleryLinkRules.Moved(new GalleryLinkRules.Box(1500, 600, 2500, 1390), left, right), 3480, 250, 1000, 790, "one that would reach over the edge is pushed in");
        Is(GalleryLinkRules.Moved(new GalleryLinkRules.Box(-8, -8, 2568, 1408), left, right), 2560, 0, 1920, 1040, "one that is larger than the screen is made to fit");
        Is(GalleryLinkRules.Moved(new GalleryLinkRules.Box(2700, 100, 3700, 900), right, above), 340, -980, 1000, 800, "a screen above the first has negative places");
    }

    static void Is(GalleryLinkRules.Box b, int left, int top, int width, int height, string why) =>
        Check(b.Left == left && b.Top == top && b.Width == width && b.Height == height, why + ": " + b.Left + "," + b.Top + " " + b.Width + "x" + b.Height);

    static string Between(string text, string from, string to)
    {
        int at = text.IndexOf(from, StringComparison.Ordinal) + from.Length;
        return text.Substring(at, text.IndexOf(to, at, StringComparison.Ordinal) - at);
    }

    static void Options(string ini)
    {
        string[] lines = File.ReadAllLines(ini).Select(l => l.Trim()).ToArray();
        foreach (string line in new[] { "GalleryLink=1", "GalleryKey=Ctrl+F1", "GalleryScreen=1" }) Check(lines.Count(l => l == line) == 1, line + " once in " + ini);
    }

    static void Campaign(string dcm)
    {
        using (var mod = ModuleDefinition.ReadModule(dcm))
        {
            var bar = mod.Resources.OfType<EmbeddedResource>().Single(r => r.Name == GalleryLinkRules.Bar);
            string before = new StreamReader(new MemoryStream(bar.GetResourceData())).ReadToEnd(), after = GalleryLinkRules.BarText(before, "Ctrl+F1");
            Check(after != null && after.Contains("(Ctrl+F1). Shift+click: the game's own encyclopedia.\"") && Lines(after) == Lines(before), "the bar's Encyclopedia entry says what a click does");
            System.Xml.Linq.XDocument.Parse(after);
            checks++;
            Method(mod, "DynamicCampaignMod.UI.Kit.UnitReference", "OpenEncyclopedia", "System.Boolean", true);
            Method(mod, "DynamicCampaignMod.UI.Kit.XamlLoader", "Read", "System.String", true, "System.String");
            // What the entry does with the answer: true means it is open.
            var press = mod.GetType("DynamicCampaignMod.UI.Strategy.StrategyViewModel").Methods.Single(m => m.Name == "set_EncyclopediaOpen").Body.Instructions;
            Check(press.Any(i => (i.Operand as MethodReference)?.Name == "OpenEncyclopedia"), "the bar's Encyclopedia entry asks UnitReference.OpenEncyclopedia");
        }
    }

    static int Lines(string text) => text.Split('\n').Length;

    // The real hooks on the real code: each screen's constructor and the two methods of the campaign bar.
    static void Hooks(string flat, string runtime, string dcm)
    {
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
        {
            string file = Path.Combine(flat, new AssemblyName(e.Name).Name + ".dll");
            return File.Exists(file) ? Assembly.LoadFrom(file) : null;
        };
        var rt = Assembly.LoadFrom(Path.GetFullPath(runtime));
        var game = Assembly.LoadFrom(Path.Combine(Path.GetFullPath(flat), "Seapower-Scripts.dll"));
        Type link = rt.GetType("Sest.RuntimeFixes.GalleryLink", true), api = rt.GetType("Sest.RuntimeFixes.Api", true);
        var harmony = Assembly.LoadFrom(Path.Combine(Path.GetFullPath(flat), "0Harmony.dll")).GetType("HarmonyLib.Harmony", true);
        Func<MethodBase, bool> hooked = m => harmony.GetMethod("GetPatchInfo").Invoke(null, new object[] { m }) != null;
        var places = (Array)link.GetField("Places", All).GetValue(null);
        foreach (object place in places)
        {
            string view = (string)place.GetType().GetField("View", All).GetValue(place);
            var maker = (MethodBase)link.GetMethod("Maker", All).Invoke(null, new object[] { game, view });
            api.GetMethod("Postfix", All).Invoke(null, new object[] { maker, link, "AfterMade", "test.gallery-link" });
            Check(hooked(maker), view + " is hooked");
        }
        var campaign = Assembly.LoadFrom(Path.GetFullPath(dcm));
        link.GetMethod("BindCampaign", All).Invoke(null, new object[] { campaign });
        var read = campaign.GetType("DynamicCampaignMod.UI.Kit.XamlLoader", true).GetMethod("Read", All);
        Check(hooked(read) && hooked(campaign.GetType("DynamicCampaignMod.UI.Kit.UnitReference", true).GetMethod("OpenEncyclopedia", All)), "the campaign bar is hooked");
        string plain = (string)read.Invoke(null, new object[] { GalleryLinkRules.Bar });
        link.GetField("page", All).SetValue(null, "gallery.html");
        string ours = (string)read.Invoke(null, new object[] { GalleryLinkRules.Bar });
        Check(ours != plain && ours == GalleryLinkRules.BarText(plain, null), "the bar is read with our line once the page is there, and as it is without");

    }

    static void Method(ModuleDefinition mod, string type, string name, string returns, bool isStatic, params string[] takes) =>
        Check(mod.GetType(type)?.Methods.Count(m => m.Name == name && m.IsStatic == isStatic && m.ReturnType.FullName == returns
            && m.Parameters.Select(p => p.ParameterType.FullName).SequenceEqual(takes)) == 1, type + "." + name);

    static int Members(string flat, string runtime, string otherGame)
    {
        var resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(flat);
        using (var mod = AssemblyDefinition.ReadAssembly(runtime, new ReaderParameters { AssemblyResolver = resolver }))
        {
            var types = new[] { "GalleryLink", "GalleryButtons", "GalleryWindow", "GalleryLinkDriver" }.Select(n => mod.MainModule.GetType("Sest.RuntimeFixes." + n)).ToList();
            var bodies = types.SelectMany(t => new[] { t }.Concat(t.NestedTypes)).SelectMany(t => t.Methods).Where(m => m.HasBody).ToList();
            var used = bodies.SelectMany(m => m.Body.Instructions).Select(i => i.Operand).OfType<MethodReference>()
                .Where(m => m.DeclaringType.Scope is AssemblyNameReference a && (a.Name.StartsWith("Noesis") || a.Name.StartsWith("Unity") || a.Name == "Seapower-Scripts"))
                .GroupBy(m => m.FullName).Select(g => g.First()).ToList();
            foreach (var member in used) Check(member.Resolve() != null, "there is a " + member.FullName);
            Check(used.Any(m => m.Name == "OpenURL"), "the page is opened through Unity, as the game's manual is");
            foreach (var field in bodies.SelectMany(m => m.Body.Instructions).Select(i => i.Operand).OfType<FieldReference>().Where(f => f.DeclaringType.Scope.Name.StartsWith("Seapower-Scripts")))
                Check(field.Resolve() != null, "there is a " + field.FullName);

            // Keel starts the plugins after the first main menu is made, so its constructor is never seen by the hook.
            var start = types[0].Methods.Single(m => m.Name == "Start").Body.Instructions.Select(i => (i.Operand as MethodReference)?.Name).ToList();
            Check(start.IndexOf("AddToOpenScreens") > start.LastIndexOf("Postfix") && start.Contains("Postfix"), "the menu that is open already is looked at once the hooks are on");
            var now = types[0].Methods.Single(m => m.Name == "AddToOpenScreens").Body.Instructions.Select(i => i.Operand as MemberReference).Where(m => m != null).Select(m => m.Name).ToList();
            Check(now.Contains("Instance") && now.Contains("get_CurrentWindow"), "the first main menu and the page shown get their button");

            var views = types[0].Methods.Single(m => m.Name == ".cctor").Body.Instructions.Where(i => i.OpCode == OpCodes.Ldstr).Select(i => (string)i.Operand).Where(s => s.StartsWith("SeapowerUI.")).ToList();
            Check(views.Count == 7, "seven screens, " + views.Count + " found");
            foreach (string file in new[] { Path.Combine(flat, "Seapower-Scripts.dll"), otherGame }.Where(f => f != null))
                using (var game = ModuleDefinition.ReadModule(file, new ReaderParameters { AssemblyResolver = resolver }))
                {
                    foreach (string view in views)
                    {
                        var type = game.GetType(view);
                        Check(type != null && type.Methods.Count(m => m.Name == ".ctor" && m.IsPublic && !m.HasParameters) == 1, view + " in " + file);
                        var at = type.BaseType;
                        while (at.FullName != "Noesis.UserControl" && at.Resolve()?.BaseType != null) at = at.Resolve().BaseType;
                        Check(at.FullName == "Noesis.UserControl", view + " is a screen of the interface engine");
                        // The hook reads the contents, so they must be loaded before the constructor ends.
                        Check(type.Methods.Single(m => m.Name == ".ctor" && !m.HasParameters).Body.Instructions.Any(i => (i.Operand as MethodReference)?.Name == "InitializeComponent"), view + " loads its contents in its constructor");
                    }
                    Check(game.GetType("SeapowerUI.MainMenuView").Fields.Any(f => f.Name == "Instance" && f.IsPublic && f.IsStatic && f.FieldType.FullName == "SeapowerUI.MainMenuView"), "MainMenuView.Instance in " + file);
                    Check(game.GetType("SeapowerUI.ViewModels.MenuSystemViewModel")?.Properties.Any(p => p.Name == "CurrentWindow" && p.GetMethod.IsPublic && p.PropertyType.FullName == "System.Object") == true, "MenuSystemViewModel.CurrentWindow in " + file);
                    Check(game.GetType("SeapowerUI.MenuPage")?.Properties.Any(p => p.Name == "Header" && p.GetMethod.IsPublic && p.SetMethod.IsPublic) == true, "MenuPage.Header in " + file);
                }
            return used.Count;
        }
    }

    static int Main(string[] args)
    {
        try
        {
            Rules(args[3]);
            Options(args[2]);
            Campaign(args[4]);
            int members = Members(args[0], args[1], args.Length > 5 ? args[5] : null);
            Hooks(args[0], args[1], args[4]);
            Console.WriteLine("PASS gallery link: " + checks + " checks, " + members + " members of the game, the engine and Unity resolved" + (args.Length > 5 ? ", both builds" : ""));
            return 0;
        }
        catch (Exception ex) { Console.WriteLine(ex is TargetInvocationException ? ex.InnerException.ToString() : ex.Message); return 1; }
    }
}
