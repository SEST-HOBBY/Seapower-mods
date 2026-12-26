using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Xml;
using HarmonyLib;

// Expanded Ground Forces' windows on Dynamic Campaign Mod 1.0.7
// (runtime/GroundOrderLine.cs, GroundOrderLineRules.cs). The add-on is not in
// the references and may not be passed on: Additions below makes, in our own
// words, the three kinds of change it makes to DCM's windows, and DCM's windows
// are read from DCM itself. Noesis does not run here, so what the button does
// when pressed belongs to the play test.
static class GroundOrderLineTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception(why); }

    const string ManagerButton = "\n<Button x:Name=\"EgbDivisionManager\" Focusable=\"False\" Visibility=\"Collapsed\"><TextBlock Text=\"stand-in\"/></Button>";
    const string IconNote = "<CheckBox x:Name=\"EgbNatoIcons\"/><TextBlock Style=\"{StaticResource Hint}\" Text=\"stand-in\"/>";

    static void Additions(string __0, ref string __result)
    {
        if (__0 == "ShipyardWindow.xaml")
        {
            int at = __result.IndexOf("</Grid>", __result.IndexOf("Command=\"{Binding OrderCommand}\"", StringComparison.Ordinal), StringComparison.Ordinal);
            __result = __result.Insert(at + "</Grid>".Length, ManagerButton);
        }
        if (__0 == "StandingOrders.xaml")
        {
            int at = __result.IndexOf("</StackPanel>", __result.IndexOf("Speed after a pause", StringComparison.Ordinal), StringComparison.Ordinal);
            __result = __result.Insert(at, IconNote);
        }
    }

    static XmlDocument Parse(string xaml) { var d = new XmlDocument(); d.LoadXml(xaml); return d; }
    static XmlElement[] Children(XmlNode n) => n.ChildNodes.OfType<XmlElement>().Where(e => !e.LocalName.Contains(".")).ToArray();
    static XmlElement Named(XmlDocument d, string name) => d.GetElementsByTagName("*").OfType<XmlElement>().Single(e => e.GetAttribute("x:Name") == name);

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        try { Run(refs, Path.GetFullPath(args[1]), Path.GetFullPath(args[2])); }
        catch (Exception ex) { Console.WriteLine("FAIL " + ex); Environment.Exit(1); }
        Console.WriteLine("PASS: " + checks + " checks");
    }

    static void Run(string refs, string runtime, string dcmFile)
    {
        Assembly.LoadFrom(Path.Combine(refs, "Seapower-Scripts.dll"));
        var dcm = Assembly.LoadFrom(dcmFile);
        var mno = Assembly.LoadFrom(runtime);
        var rules = mno.GetType("Sest.RuntimeFixes.GroundOrderLineRules", true).GetMethod("Repair", All);
        var fix = mno.GetType("Sest.RuntimeFixes.GroundOrderLine", true);
        Func<string, string, string> repair = (f, x) => (string)rules.Invoke(null, new object[] { f, x });
        var loader = dcm.GetType("DynamicCampaignMod.UI.Kit.XamlLoader", true).GetMethod("Read", All);
        Func<string, string> read = f => (string)loader.Invoke(null, new object[] { f });
        string shipyard = read("ShipyardWindow.xaml"), orders = read("StandingOrders.xaml"), bar = read("StrategyBar.xaml");

        // Without the add-on nothing changes.
        Check(repair("ShipyardWindow.xaml", shipyard) == null && repair("StandingOrders.xaml", orders) == null, "DCM's own windows were changed");
        Check(repair("FleetPanel.xaml", ManagerButton) == null && repair("ShipyardWindow.xaml", null) == null, "another window or a missing one was changed");

        // Hooked before the add-on, the repair still comes after it.
        fix.GetMethod("Install", All).Invoke(null, new object[] { dcm });
        new Harmony("stand-in").Patch(loader, postfix: new HarmonyMethod(typeof(GroundOrderLineTests).GetMethod("Additions", All)));
        Check(!(bool)fix.GetField("stopped", All).GetValue(null), "the repair did not install");

        var border = Named(Parse(read("ShipyardWindow.xaml")), "ShipyardOrder");
        Check(Children(border).Length == 1 && Children(border)[0].LocalName == "DockPanel", "the order line's border does not hold one panel");
        var panel = Children(Children(border)[0]);
        Check(panel.Length == 2 && panel[0].GetAttribute("x:Name") == "EgbDivisionManager" && panel[0].GetAttribute("DockPanel.Dock") == "Bottom", "the division manager button is not under the order line");
        Check(panel[1].LocalName == "Grid" && panel[1].OuterXml.Contains("{Binding OrderCommand}") && panel[1].OuterXml.Contains("{Binding AcceptOfferCommand}"), "the order line does not fill the panel");
        string mended = read("ShipyardWindow.xaml");
        Check(repair("ShipyardWindow.xaml", mended) == null, "a window in order was changed again");
        Check(mended.Replace("<DockPanel>", "").Replace("</DockPanel>", "").Length > shipyard.Length - 1000, "part of the window was lost");
        string plain = shipyard.Replace("\r\n", "\n");
        foreach (string end in new[] { "\n", "\r\n" })
        {
            string text = plain.Replace("\n", end);
            Additions("ShipyardWindow.xaml", ref text);
            string twice = repair("ShipyardWindow.xaml", text);
            Check(twice != null && Parse(twice).GetElementsByTagName("*").Count == Parse(shipyard).GetElementsByTagName("*").Count + 3, "line ends");
        }

        string note = read("StandingOrders.xaml");
        Check(note.Contains("EgbNatoIcons") && !note.Contains("{StaticResource Hint}") && note.Contains("x:Key=\"About\""), "the note still asks for the style that is gone");
        Check(note == orders.Insert(note.IndexOf("<CheckBox x:Name=\"EgbNatoIcons\"", StringComparison.Ordinal), IconNote.Replace("Hint", "About")), "more than the note's style changed");
        Check(repair("StandingOrders.xaml", orders + IconNote + "<Style x:Key=\"Hint\"/>") == null, "a version with the style was changed");

        // The left bar: only with the add-on there.
        Check(read("StrategyBar.xaml") == bar, "the left bar has a Divisions row without the add-on");
        fix.GetField("looked", All).SetValue(null, false);
        StandIn(refs);
        var rows = Parse(read("StrategyBar.xaml")).GetElementsByTagName("ToggleButton").OfType<XmlElement>().Select(e => e.GetAttribute("Tag")).ToList();
        int at = rows.IndexOf("Divisions");
        Check(at > 0 && rows[at - 1] == "Fronts" && rows.Count(r => r == "Divisions") == 1, "the Divisions row does not follow Fronts");
        Check(rows.Count == Parse(bar).GetElementsByTagName("ToggleButton").Count + 1, "a row of the left bar was lost");
        Check(repair("StrategyBar.xaml", bar.Replace("x:Key=\"BarRow\"", "x:Key=\"StrategyButton\"")) == null, "the bar of an earlier version was changed");
        fix.GetMethod("Clicked", All).Invoke(null, new object[] { true });
        Check((bool)AppDomain.CurrentDomain.GetAssemblies().Single(a => a.GetName().Name == "DCMGroundForces").GetType("DCMGroundForces.DivisionsTab").GetField("Open", All).GetValue(null), "the row does not open the add-on's window");

        // The Shipyard's card and the names of 2028.
        var label = fix.Assembly.GetType("Sest.RuntimeFixes.GroundCard", true).GetMethod("Label", All);
        Check((string)label.Invoke(null, new object[] { "GOES TO" }) == "Goes to" && (string)label.Invoke(null, new object[] { "VS THEM" }) == "Against them", "a label of the card");
        var names = fix.Assembly.GetType("Sest.RuntimeFixes.GroundNames", true);
        Func<bool, string, string, string> name = (gco, nation, word) =>
        {
            names.GetField("today", All).SetValue(null, gco);
            var call = new object[] { nation, word };
            names.GetMethod("After", All).Invoke(null, call);
            return (string)call[1];
        };
        Check(name(true, "Germany", "West German") == "German" && name(true, "Russia", "Russia") == "Russian" && name(true, "Norway", "Norwegian") == "Norwegian", "a name of 2028");
        Check(name(false, "Germany", "West German") == "West German", "another campaign's names were changed");
        Check(!(bool)fix.GetField("stopped", All).GetValue(null), "the repair stopped");
    }

    // DivisionsTab with the two members the repair uses.
    static void StandIn(string refs)
    {
        var a = AppDomain.CurrentDomain.DefineDynamicAssembly(new AssemblyName("DCMGroundForces"), AssemblyBuilderAccess.Run);
        var t = a.DefineDynamicModule("m").DefineType("DCMGroundForces.DivisionsTab", TypeAttributes.Abstract | TypeAttributes.Sealed);
        t.DefineField("_button", typeof(Noesis.ToggleButton), FieldAttributes.Private | FieldAttributes.Static);
        var open = t.DefineField("Open", typeof(bool), FieldAttributes.Static | FieldAttributes.Assembly);
        var il = t.DefineMethod("Toggle", MethodAttributes.Private | MethodAttributes.Static, typeof(void), new[] { typeof(bool) }).GetILGenerator();
        il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Stsfld, open); il.Emit(OpCodes.Ret);
        t.CreateType();
    }
}
