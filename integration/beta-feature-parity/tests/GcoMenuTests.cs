using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Mono.Cecil;
using Mono.Cecil.Cil;

// GCO's button on the main menu (GcoMenu.cs): the option as shipped, the real
// binding and hooks on the game and on the Dynamic Campaign Mod given, when the
// button counts as ready, GCO's own file as the click reads it, and that the
// click makes the calls of DCM's own menu entry. Args: flat references,
// candidate SEST.RuntimeFixes.dll, sest_runtime.ini, DynamicCampaignMod.dll,
// the pack's dynamic_campaigns folder, [another build's Seapower-Scripts.dll].
// Drawing the button needs the engine's native library and is not run here.
static class GcoMenuTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception("FAILED: " + why); }

    static string[] Calls(MethodDefinition m) => m.Body.Instructions.Select(i => i.Operand as MethodReference).Where(r => r != null).Select(r => r.DeclaringType.Name + "." + r.Name).ToArray();

    static void Entry(string dcm)
    {
        using (var mod = ModuleDefinition.ReadModule(dcm))
        {
            var patch = mod.GetType("DynamicCampaignMod.Game.Patches.CampaignMenuPatch");
            string[] start = Calls(patch.Methods.Single(m => m.Name == "Start"));
            Check(start.Contains("CampaignDefinition.Load") && start.Contains("StartScreen.Show"), "DCM's menu entry loads the campaign and shows its start window");
            Check(Calls(patch.Methods.Single(m => m.Name == "Postfix")).Contains("GameFiles.UseModFolderFallback"), "DCM's list sets its own folder first");
            var show = mod.GetType("DynamicCampaignMod.UI.Start.StartScreen").Methods.Single(m => m.Name == "Show");
            Check(Calls(show).Contains("MenuSystemViewModel.get_CurrentWindow") && Calls(show).Contains("MenuSystemViewModel.set_CurrentWindow"), "the start window keeps the page it was opened from");
            Check(!mod.Types.Where(t => t.Namespace == "DynamicCampaignMod.UI.Start").SelectMany(t => new[] { t }.Concat(t.NestedTypes)).SelectMany(t => t.Methods).Where(m => m.HasBody)
                .SelectMany(m => m.Body.Instructions).Any(i => (i.Operand as MemberReference)?.DeclaringType?.Name.StartsWith("CampaignMenuView") == true), "the start window does not need the campaign list");
        }
    }

    static void Menu(string file)
    {
        using (var game = ModuleDefinition.ReadModule(file))
        {
            Check(game.GetType("SeapowerUI.ViewModels.CampaignMenuViewModel")?.Methods.Count(m => m.Name == "GetCampaigns" && m.IsStatic && !m.HasParameters) == 1, "GetCampaigns in " + file);
            Check(game.GetType("SeapowerUI.CampaignMenuView")?.Methods.Any(m => m.Name == ".ctor" && m.IsPublic && !m.HasParameters) == true, "the campaign list in " + file);
            Check(game.GetType("SeapowerUI.MainMenuView")?.Fields.Any(f => f.Name == "Instance" && f.IsStatic && f.IsPublic) == true, "MainMenuView.Instance in " + file);
            Check(game.GetType("SeaPower.FileManager").Methods.Any(m => m.Name == "GetDirectories" && m.IsPublic && m.Parameters.Count == 2) && game.GetType("SeaPower.FileManager").Methods.Any(m => m.Name == "GetFiles" && m.IsPublic && m.Parameters.Count == 2), "the game's folders in " + file);
        }
    }

    static void Members(string flat, string runtime, string otherGame)
    {
        var resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(flat);
        using (var mod = AssemblyDefinition.ReadAssembly(runtime, new ReaderParameters { AssemblyResolver = resolver }))
        using (var other = otherGame == null ? null : ModuleDefinition.ReadModule(otherGame, new ReaderParameters { AssemblyResolver = resolver }))
        {
            var types = new[] { "GcoMenu", "GcoMenuDriver" }.Select(n => mod.MainModule.GetType("Sest.RuntimeFixes." + n)).ToList();
            var bodies = types.SelectMany(t => new[] { t }.Concat(t.NestedTypes)).SelectMany(t => t.Methods).Where(m => m.HasBody).ToList();
            foreach (var member in bodies.SelectMany(m => m.Body.Instructions).Select(i => i.Operand).OfType<MethodReference>())
            {
                string from = (member.DeclaringType.GetElementType().Scope as AssemblyNameReference)?.Name ?? "";
                if (!from.StartsWith("Noesis") && !from.StartsWith("Unity") && from != "Seapower-Scripts") continue;
                Check(member.Resolve() != null, "there is a " + member.FullName);
                if (from == "Seapower-Scripts" && other != null && !member.DeclaringType.IsGenericInstance)
                    Check(other.GetType(member.DeclaringType.FullName)?.Methods.Any(m => m.Name == member.Name && m.Parameters.Count == member.Parameters.Count) == true, member.FullName + " in the other build");
            }
            // The list opens when GCO's page does not, and only from the main menu.
            var open = types[0].Methods.Single(m => m.Name == "Open").Body.Instructions;
            Check(open.Any(i => i.OpCode == OpCodes.Newobj && ((MethodReference)i.Operand).DeclaringType.Name == "CampaignMenuView") && open.Count(i => i.OpCode == OpCodes.Isinst && ((TypeReference)i.Operand).Name == "MainMenuView") == 2, "a failed click opens the campaign list, a second click nothing");
        }
    }

    static void Hooks(string flat, string runtime, string dcm, string pack)
    {
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
        {
            string file = Path.Combine(flat, new AssemblyName(e.Name).Name + ".dll");
            return File.Exists(file) ? Assembly.LoadFrom(file) : null;
        };
        Assembly.LoadFrom(Path.Combine(Path.GetFullPath(flat), "0Harmony.dll"));
        var rt = Assembly.LoadFrom(Path.GetFullPath(runtime));
        var game = Assembly.LoadFrom(Path.Combine(Path.GetFullPath(flat), "Seapower-Scripts.dll"));
        var mod = Assembly.LoadFrom(Path.GetFullPath(dcm));
        Type gco = rt.GetType("Sest.RuntimeFixes.GcoMenu", true), api = rt.GetType("Sest.RuntimeFixes.Api", true);
        Func<string, object[], object> call = (name, args) => gco.GetMethod(name, All).Invoke(null, args);
        Func<string, object> field = name => gco.GetField(name, All).GetValue(null);

        call("Bind", new object[] { game, mod });
        var maker = (MethodBase)rt.GetType("Sest.RuntimeFixes.GalleryLink", true).GetMethod("Maker", All).Invoke(null, new object[] { game, "SeapowerUI.MainMenuView" });
        api.GetMethod("Postfix", All).Invoke(null, new object[] { maker, gco, "AfterMade", "test.gco-menu" });
        Check(!(bool)call("Listed", new object[0]) && !(bool)call("Settle", new object[0]), "no button before Dynamic Campaign Mod lists its campaigns");
        // The game's list needs the engine's native library to be patched: a method of this test stands in for it.
        var campaigns = typeof(GcoMenuTests).GetMethod(nameof(List), All);
        gco.GetField("campaigns", All).SetValue(null, campaigns);
        api.GetMethod("Postfix", All).Invoke(null, new object[] { campaigns, typeof(GcoMenuTests), nameof(Somebody), "test.somebody" });
        Check(!(bool)call("Listed", new object[0]), "another mod's campaigns do not count");
        api.GetMethod("Postfix", All).Invoke(null, new object[] { campaigns, mod.GetType("DynamicCampaignMod.Game.Session.GameFiles", true), "UseModFolderFallback", "dynamiccampaignmod" });
        Check((bool)call("Listed", new object[0]), "a patch of Dynamic Campaign Mod's does");

        // GCO's folder among others, as the game gives them, and the file the click reads.
        Check((string)call("Own", new object[] { new[] { "dynamic_campaigns/other", "dynamic_campaigns\\sest-world-regions-2028", "x" } }) == "dynamic_campaigns\\sest-world-regions-2028", "GCO's folder is found");
        Check(call("Own", new object[] { new[] { "dynamic_campaigns/other", "dynamic_campaigns/my-sest-world-regions-2028" } }) == null, "and no other is taken for it");
        string own = (string)call("Own", new object[] { Directory.GetDirectories(pack) });
        Check(own != null, "the pack has the folder");
        mod.GetType("DynamicCampaignMod.Core.Data.CommanderBook", true).GetField("Fallback", All).SetValue(null, null);
        object definition = ((MethodInfo)field("load")).Invoke(null, new object[] { Path.Combine(own, "campaign.json") });
        string id = (string)((PropertyInfo)field("definitionId")).GetValue(definition);
        Check(id == (string)rt.GetType("Sest.RuntimeFixes.GcoCampaigns", true).GetField("World", All).GetValue(null), "the file is GCO: " + id);

        // DCM switched off: waiting ends, without a button.
        var disabled = (FieldInfo)field("disabled");
        disabled.SetValue(null, "this version of Sea Power has changed");
        Check((bool)call("Settle", new object[0]) && (bool)field("stopped") && !(bool)field("ready"), "no button while Dynamic Campaign Mod is switched off");
        disabled.SetValue(null, null);
    }

    static int listed;
    public static void List() { listed++; }
    public static void Somebody() { }

    static int Main(string[] args)
    {
        try
        {
            string other = args.Length > 5 ? args[5] : null;
            Check(File.ReadAllLines(args[2]).Count(l => l.Trim() == "GcoMenuButton=1") == 1, "GcoMenuButton=1 once in " + args[2]);
            Entry(args[3]);
            foreach (string file in new[] { Path.Combine(args[0], "Seapower-Scripts.dll"), other }.Where(f => f != null)) Menu(file);
            Members(args[0], args[1], other);
            Hooks(args[0], args[1], args[3], args[4]);
            Console.WriteLine("PASS GCO menu button: " + checks + " checks" + (other == null ? "" : ", both builds"));
            return 0;
        }
        catch (Exception ex) { Console.WriteLine(ex is TargetInvocationException ? ex.InnerException.ToString() : ex.Message); return 1; }
    }
}
