// MNO Loader's adapter for the Dynamic Campaign Construction Extension 0.9.2 on
// Dynamic Campaign Mod 1.0.7 (src/Preparer/KeelReview.Construction.cs) and the
// bridges its image calls (src/Compat/CampaignAddOns.cs).
//
//   ConstructionTests.exe <MNO build> <references> <scratch>
//
// The add-on's image is read from the references of a PC capture
// (workshop/library-1/3849094699) and copied into the scratch folder only.
// Without it the bridges are still tested.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Windows.Input;
using System.Xml;
using Mono.Cecil;

static class ConstructionTests
{
    const string AddOnHash = "368b3ffbd97e6d440283027e65663a7b68b606475e157988b65e550f11b8e7d5";
    const string Audit = "base-tabs=7, locations=1, old-hooks=2, options-page=1, options-tab=3, strip-rows=1, strip-window=9";
    static int checks, failures;
    static void Check(bool ok, string what) { checks++; if (!ok) { failures++; Console.WriteLine("FAIL " + what); } }
    static string Sha(string p) { using (var s = File.OpenRead(p)) using (var h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(s)).Replace("-", "").ToLowerInvariant(); }

    static string build, managed, core, scratch;

    static IReadOnlyDictionary<string, object> Prepare(string dll, string cache, bool reviewed)
    {
        var type = Assembly.LoadFrom(Path.Combine(build, "MNO.Preparer.dll")).GetType("MNO.Loader.Preparer", true);
        object preparer = Activator.CreateInstance(type);
        string native = Sha(Path.Combine(managed, "Seapower-Scripts.dll"));
        type.GetMethod("BeginPass").Invoke(preparer, new object[] { new Dictionary<string, object> {
            ["GameManagedPath"] = managed, ["NativeModuleSha256"] = reviewed ? native : new string('0', 64), ["CacheRoot"] = Path.Combine(scratch, cache),
            ["ContractVersion"] = 1, ["LoadedAssemblyNames"] = new string[0] } });
        Check((bool)type.GetProperty("BuildMatches").GetValue(preparer) == reviewed, "the pass is on a " + (reviewed ? "reviewed" : "newer") + " game build");
        return (IReadOnlyDictionary<string, object>)type.GetMethod("Prepare").Invoke(preparer, new object[] { new Dictionary<string, object> {
            ["OriginalPath"] = dll, ["Sha256OfOriginal"] = Sha(dll), ["Claimed"] = true } });
    }

    static string Folder(string mods, string item, string from)
    {
        string to = Path.Combine(scratch, mods, item, Path.GetFileName(from));
        Directory.CreateDirectory(Path.GetDirectoryName(to));
        File.Copy(from, to, true);
        return to;
    }

    static void Image(string workshop)
    {
        string published = Path.Combine(workshop, "3849094699", "DCMBuildings.dll"), campaign = Path.Combine(workshop, "3813157776", "DynamicCampaignMod.dll");
        if (!File.Exists(published) || Sha(published) != AddOnHash) { Console.WriteLine("NOT RUN construction image: no workshop/library-1/3849094699 0.9.2 in the references folder"); return; }

        string beside = Folder("both", "3849094699", published);
        string dcm = Folder("both", "3813157776", campaign);
        var now = Prepare(beside, "cache-reviewed", true);
        var other = Prepare(beside, "cache-newer", false);
        foreach (var r in new[] { now, other })
        {
            Check((string)r["Decision"] == "Use", "with Dynamic Campaign Mod 1.0.7 the adapted image is used: " + r["Decision"] + " " + r["Reason"] + " " + string.Join("; ", (string[])r["Warn"]));
            Check((string)r["Audit"] == Audit, "audit: " + r["Audit"]);
        }
        if (failures != 0) return;
        string adapted = (string)now["Path"];
        Check(Sha(adapted) == Sha((string)other["Path"]), "the adapted image is the same on every game build");
        Check(Sha(beside) == AddOnHash, "the author's file is untouched");
        Check((string)Prepare(beside, "cache-reviewed", true)["Path"] == adapted, "the second start uses the cached image");
        Check(Missing(published, dcm).Count != 0, "the published image names nothing that is gone, so this test proves nothing");
        var left = Missing(adapted, dcm);
        Check(left.Count == 0, "the adapted image still names: " + string.Join(", ", left));

        // Never without the campaign mod it was made for, cached or not.
        var alone = Prepare(Folder("alone", "3849094699", published), "cache-reviewed", true);
        Check((string)alone["Decision"] == "Unchanged" && ((string[])alone["Warn"]).Any(w => w.Contains("loads as published")), "without a campaign mod it loads as published, with a note");
        string older = Folder("older", "3849094699", published), olderCampaign = Folder("older", "3813157776", campaign);
        var resolver = new DefaultAssemblyResolver();
        foreach (string folder in new[] { managed, core }) resolver.AddSearchDirectory(folder);
        using (var m = ModuleDefinition.ReadModule(campaign, new ReaderParameters { AssemblyResolver = resolver, InMemory = true }))
        {
            m.GetType("DynamicCampaignMod.UI.Base.BaseScreenViewModel").Methods.Single(x => x.Name == "get_ShipsTab").Name = "get_FleetTab";
            m.Write(olderCampaign);
        }
        var old = Prepare(older, "cache-reviewed", true);
        Check((string)old["Decision"] == "Unchanged" && ((string[])old["Warn"]).Any(w => w.Contains("get_ShipsTab")), "with another campaign mod it loads as published, and the note says what is missing");
    }

    // Members of the campaign mod an image names that the campaign mod lacks.
    static List<string> Missing(string image, string campaign)
    {
        var resolver = new DefaultAssemblyResolver();
        foreach (string folder in new[] { managed, core, build, Path.GetDirectoryName(campaign) }) resolver.AddSearchDirectory(folder);
        using (var m = ModuleDefinition.ReadModule(image, new ReaderParameters { AssemblyResolver = resolver, InMemory = true }))
        {
            Func<TypeReference, bool> theirs = t => t != null && t.GetElementType().Scope.Name == "DynamicCampaignMod";
            var types = m.GetTypeReferences().Where(t => theirs(t) && t.Resolve() == null).Select(t => t.FullName);
            var members = m.GetMemberReferences().Where(r => theirs(r.DeclaringType) && (r is MethodReference a ? (object)a.Resolve() : ((FieldReference)r).Resolve()) == null).Select(r => r.FullName);
            return types.Concat(members).ToList();
        }
    }

    // The options window of 1.0.7 in outline: names as Dynamic Campaign Mod has
    // them, which the adapter checks in the real one before it is used.
    sealed class PanelTab { public string Name { get; set; } public ICommand Command { get; set; } public bool Chosen { get; set; } }
    sealed class TabStrip
    {
        public List<PanelTab> Items { get; } = new List<PanelTab>();
        internal Action Chosen;
        internal void Choose(PanelTab tab) { foreach (var t in Items) t.Chosen = t == tab; Chosen?.Invoke(); }
    }
    sealed class PanelHeader { public TabStrip Tabs { get; } = new TabStrip(); }
    sealed class Options { public PanelHeader Header { get; } = new PanelHeader(); }
    sealed class Relay : ICommand
    {
        readonly Action action;
        internal Relay(Action a) { action = a; }
        public event EventHandler CanExecuteChanged { add { } remove { } }
        public bool CanExecute(object p) => true;
        public void Execute(object p) => action();
    }

    static void Bridges()
    {
        var bridge = Assembly.LoadFrom(Path.Combine(build, "MNO.Compat.dll")).GetType("MNO.Compat.CampaignAddOns", true);
        Func<string, object[], object> call = (name, args) => bridge.GetMethod(name).Invoke(null, args);

        var options = new Options();
        var strip = options.Header.Tabs;
        var log = new List<string>();
        strip.Items.Add(new PanelTab { Name = "Interface", Chosen = true });
        strip.Items.Add(new PanelTab { Name = "Battles" });
        strip.Chosen = () => log.Add("page");
        Action<Options, int> chosen = (o, i) => log.Add((o == options) + ":" + i);
        int at = (int)call("AddOptionsTab", new object[] { options, "Builder", chosen, typeof(Relay) });
        Check(at == 2 && strip.Items.Count == 3 && strip.Items[2].Name == "Builder", "the Builder tab stands last");
        Check((int)call("OptionsTab", new object[] { options }) == 0, "the open tab is still the first");
        strip.Items[2].Command.Execute(null);
        Check((int)call("OptionsTab", new object[] { options }) == 2 && log.SequenceEqual(new[] { "page", "True:2" }), "pressing Builder opens it, the window first: " + string.Join(",", log));
        strip.Choose(strip.Items[1]);
        Check(log.Last() == "True:1", "the add-on hears of every other page too, to hide its own");
        Check((int)call("AddOptionsTab", new object[] { new object(), "Builder", chosen, typeof(Relay) }) == -1 && (int)call("OptionsTab", new object[] { null }) == -1, "no tab strip, no tab");

        string row = "<ToggleButton Focusable=\"False\" Style=\"{StaticResource StrategyButton}\" IsChecked=\"{Binding X}\">\n<ToggleButton.ToolTip><StackPanel><TextBlock Text=\"Works\"/></StackPanel></ToggleButton.ToolTip></ToggleButton>";
        string rows = (string)call("StripRows", new object[] { row + "\n" + row.Replace("Works", "Grid") });
        Check(!rows.Contains("StrategyButton") && rows.Contains("BarRow}\" Tag=\"Works\"") && rows.Contains("BarRow}\" Tag=\"Grid\""), "each row of the left bar gets the new style and its name");
        string page = (string)call("OptionsPage", new object[] { "<Grid xmlns:x=\"x\"><StackPanel x:Name=\"Page\" Visibility=\"Collapsed\"><StackPanel/><Border Style=\"{StaticResource SectionRule}\"/></StackPanel></Grid>" });
        var read = new XmlDocument();
        read.LoadXml(page);
        var outer = (XmlElement)read.DocumentElement.FirstChild;
        Check(outer.LocalName == "ScrollViewer" && outer.GetAttribute("x:Name") == "Page" && outer.ChildNodes.Count == 1 && !page.Contains("SectionRule"), "the page keeps its name and gets a scroll of its own");
        Check(call("StripRows", new object[] { null }) == null && call("OptionsPage", new object[] { null }) == null, "nothing read, nothing made");
    }

    static int Main(string[] args)
    {
        build = Path.GetFullPath(args[0]);
        string refs = Path.GetFullPath(args[1]);
        scratch = Path.GetFullPath(args[2]);
        managed = Path.Combine(refs, "managed"); core = Path.Combine(refs, "bepinex", "core");
        if (Directory.Exists(scratch)) Directory.Delete(scratch, true);
        Directory.CreateDirectory(scratch);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => new[] { build, core }.Select(f => Path.Combine(f, new AssemblyName(e.Name).Name + ".dll")).Where(File.Exists).Select(Assembly.LoadFrom).FirstOrDefault();
        try { Bridges(); Image(Path.Combine(refs, "workshop", "library-1")); }
        catch (Exception ex) { failures++; Console.WriteLine("FAIL " + ex); }
        if (failures == 0) Console.WriteLine("Construction Extension: " + checks + " checks passed");
        return failures == 0 ? 0 : 1;
    }
}
