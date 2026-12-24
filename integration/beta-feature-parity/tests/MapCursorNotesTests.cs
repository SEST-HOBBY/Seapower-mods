using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Sest.RuntimeFixes;

// The boxes beside the map cursor (MapCursorRules.cs, MapCursorNotes.cs,
// MapReadouts.cs; owner, 23 Dec 2026: "ui overlapping"). The rules first: the
// fault as it was (three fixed spots that meet), then MNO's box and Dynamic
// Campaign Mod's weather readout against R.A.T.S. Topographic Map's cursor
// height box, placed by Topographic Map's own rule, at every cursor height
// of several views: never on each other, inside the view where there is
// room, and unmoved by Topographic Map's box where that leaves them be.
// Then the premises read from the mods' code (where Topographic Map puts its
// box and on which element it follows the mouse, where it keeps its
// decorations; where Dynamic Campaign Mod puts its readout and by what
// means), the bindings on the images given, and MNO's own plugin: no layer
// follows the mouse or keeps a cursor text of its own any more.
// Args: flat references, candidate SEST.RuntimeFixes.dll, Topographic Map's
// Workshop folder (SeaPowerTopo.dll + SeaPowerRigging.dll), DynamicCampaignMod.dll.
// No Unity and no Noesis runtime: how the boxes look is the PC test's.
static class MapCursorNotesTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks, placements;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception("FAILED: " + why); }
    // One placement of the sweeps: counted apart, so the number of checks stays the number of things checked.
    static void Hold(bool ok, string why) { if (!ok) throw new Exception("FAILED: " + why); }

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        string topoFolder = Path.GetFullPath(args[2]);
        string dcmPath = Path.GetFullPath(args[3]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
        {
            string name = new AssemblyName(e.Name).Name + ".dll";
            foreach (string dir in new[] { refs, topoFolder, Path.GetDirectoryName(dcmPath) })
            {
                string p = Path.Combine(dir, name);
                if (File.Exists(p)) return Assembly.LoadFrom(p);
            }
            return null;
        };
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        var rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        var game = Assembly.LoadFrom(Path.Combine(refs, "Seapower-Scripts.dll"));
        Rules();
        Fault();
        NotesAndTopo();
        CampaignAndTopo();
        TopoPremises(Path.Combine(topoFolder, "SeaPowerTopo.dll"));
        TopoBinding(rt, game, Path.Combine(topoFolder, "SeaPowerTopo.dll"));
        CampaignPremises(dcmPath);
        CampaignBinding(rt, game, dcmPath);
        OwnPlugin(Path.GetFullPath(args[1]), rt, game);
        EachBattlesMap(Path.GetFullPath(args[1]), rt);
        Console.WriteLine("Map cursor boxes: " + checks + " checks passed (rules; MNO's box and DCM's readout against Topographic Map's box at every cursor height, " + placements + " placements; Topographic Map "
            + Sha(Path.Combine(topoFolder, "SeaPowerTopo.dll")).Substring(0, 8) + " and DCM " + Sha(dcmPath).Substring(0, 8) + " premises and bindings; no layer of MNO's follows the mouse itself; the mission weather layer goes to each mission's own map); no Unity, no PC gameplay claim.");
    }

    static string Sha(string path)
    {
        using var sha = System.Security.Cryptography.SHA256.Create();
        using var stream = File.OpenRead(path);
        return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
    }

    const double Eps = 1e-9;
    static bool Meet(double top, double bottom, double otherTop, double otherBottom) => top < otherBottom - Eps && otherTop < bottom - Eps;

    // Topographic Map's own rule (MapDecoration.OnMouseMove): 20 below the
    // cursor, 12 above it when it would leave the view's last 4 px.
    static void TopoBox(double y, double height, double view, out double top, out double bottom)
    {
        top = y + 20;
        if (top + height > view - 4) top = y - 12 - height;
        bottom = top + height;
    }

    // Dynamic Campaign Mod's own rule (WeatherMapLayer.ShowHover): 16 below
    // the cursor, 12 above it within 170 px of the lower edge.
    static void CampaignBox(double y, double height, double view, out double top, out double bottom)
    {
        top = y > view - 170 ? y - 12 - height : y + 16;
        bottom = top + height;
    }

    static void Rules()
    {
        Check(MapCursorRules.Ice == 0 && MapCursorRules.Weather == 1 && MapCursorRules.Storm == 2 && MapCursorRules.Slots == 3, "the sections: ice, weather, storm, top to bottom");
        Check(MapCursorRules.Beside == 18 && MapCursorRules.BesideLeft == 12 && MapCursorRules.Below == 20 && MapCursorRules.Above == 12, "beside, below and above the cursor as Topographic Map's own box");
        Check(MapCursorRules.Clear == 4 && MapCursorRules.Edge > 0, "between boxes as DCM keeps its own apart, and room at the edge");

        MapCursorRules.Split("Ice 3 % (drift ice)\nships unhindered; submarines may surface", out string head, out string body);
        Check(head == "Ice 3 % (drift ice)" && body == "ships unhindered; submarines may surface", "a heading and its detail");
        MapCursorRules.Split("Storm 50 kn\n7 nm from the centre, inside the gale ring\ngale 160 nm, core 24 nm\nmoving NW 14 kn", out head, out body);
        Check(head == "Storm 50 kn" && body.Split('\n').Length == 3, "the detail keeps its lines");
        MapCursorRules.Split("Ice 2 % (drift ice)", out head, out body);
        Check(head == "Ice 2 % (drift ice)" && body == null, "a heading alone");
        MapCursorRules.Split("Front 3 nm away\r\n", out head, out body);
        Check(head == "Front 3 nm away" && body == null, "no empty detail");
        MapCursorRules.Split(null, out head, out body);
        Check(head == "" && body == null, "nothing");

        // Alone: above the cursor, below it at the top of the view, and whichever sticks out less in a view too small.
        Check(MapCursorRules.Vertical(500, 60, 1000, 10, 20, true, false, 0, 0) == 430, "MNO's notes alone: above the cursor");
        Check(MapCursorRules.Vertical(40, 60, 1000, 10, 20, true, false, 0, 0) == 60, "at the top of the view: below the cursor");
        Check(MapCursorRules.Vertical(500, 60, 1000, 10, 20, false, false, 0, 0) == 520, "a box that prefers it: below the cursor");
        Check(MapCursorRules.Vertical(980, 60, 1000, 10, 20, false, false, 0, 0) == 910, "at the bottom of the view: above the cursor");
        double tight = MapCursorRules.Vertical(50, 80, 100, 10, 20, true, false, 0, 0);
        Check(tight == -40, "a view too small for the box: the place that sticks out least (44 px above against 54 below)");
        Check(MapCursorRules.Vertical(30, 80, 100, 10, 20, true, false, 0, 0) == 50, "and below when that is less (34 px against 64 above)");

        // Beside another box.
        Check(MapCursorRules.Vertical(500, 60, 1000, 10, 20, true, true, 520, 582) == 430, "the other box below the cursor: above it, where it stood alone");
        Check(MapCursorRules.Vertical(30, 60, 1000, 10, 20, true, true, 50, 112) == 116, "no room above: under the other box");
        Check(MapCursorRules.Vertical(960, 60, 1000, 10, 20, true, true, 886, 948) == 822, "the other box above the cursor and no room below: over the other box");
        Check(MapCursorRules.Vertical(500, 60, 1000, 10, 20, true, true, 426, 488) == 520, "the other box above the cursor: below it");
        Check(MapCursorRules.Vertical(500, 60, 1000, 10, 20, true, true, 485, 547) == 421, "a box that reaches up past the cursor is still stood clear of");

        Check(MapCursorRules.Left(100, 200, 1920) == 118, "right of the cursor");
        Check(MapCursorRules.Left(1800, 200, 1920) == 1588, "left of it at the right edge");
        Check(MapCursorRules.Left(150, 400, 500) == 168, "no room on either side: right of it");

        // Until a box has been drawn: MNO's by its lines, counted short; Topographic Map's as its tallest.
        Check(MapCursorRules.Lines("a\nb\nc") == 3 && MapCursorRules.Lines("a") == 1 && MapCursorRules.Lines("") == 0 && MapCursorRules.Lines(null) == 0, "lines of a text");
        Check(MapCursorRules.EstimateHeight(6, 2) == 6 * 16 + 3 + 6 && MapCursorRules.EstimateHeight(2, 1) == 38 && MapCursorRules.EstimateHeight(0, 0) == 0, "a box's height by its lines and sections");
        Check(MapCursorRules.LineHeight <= 17 && MapCursorRules.UnknownHeight == 62, "a line counted no higher than the game draws it; Topographic Map's box as its three lines");

        Check(MapCursorRules.AboveCursor(500, 430, 60, out double distance) && distance == 10, "above the cursor by 10");
        Check(!MapCursorRules.AboveCursor(500, 520, 60, out distance) && distance == 20, "below the cursor by 20");
    }

    // The fault of 23 Dec 2026, in the layers' and the mods' own figures: a
    // 12 px text line is 16 high.
    static void Fault()
    {
        const double y = 400, line = 16;
        double stormTop = y + 12, stormBottom = stormTop + 4 * line;       // WorldStormsMap: c.Y + 12, four lines
        double iceTop = y - 40, iceBottom = iceTop + 2 * line;              // SeaIceMap: c.Y - 40, two lines
        double wxTop = y - 40, wxBottom = wxTop + 3 * line;                 // MissionWeatherMap: c.Y - 40
        TopoBox(y, 62, 1080, out double topoTop, out double topoBottom);     // three lines of 13 px and its padding
        Check(Meet(stormTop, stormBottom, topoTop, topoBottom), "as it was: the storm text and Topographic Map's box met");
        Check(Meet(iceTop, iceBottom, wxTop, wxBottom), "as it was: the ice and the mission weather texts met");
        CampaignBox(y, 120, 1080, out double dcmTop, out double dcmBottom);
        Check(Meet(dcmTop, dcmBottom, topoTop, topoBottom), "as it is on the campaign map: DCM's readout and Topographic Map's box meet");

        // Now: ice and storm in one box (six lines, a gap, the padding) above the cursor, Topographic Map's below.
        double box = 6 * line + 3 + 6;
        double top = MapCursorRules.Vertical(y, box, 1080, MapCursorRules.Above, MapCursorRules.Below, true, true, topoTop, topoBottom);
        Check(top + box == y - MapCursorRules.Above && !Meet(top, top + box, topoTop, topoBottom), "now: MNO's box ends above the cursor, Topographic Map's starts below it");
    }

    static void NotesAndTopo()
    {
        int placed = 0, beyond = 0;
        foreach (double view in new double[] { 240, 480, 720, 1080, 1440 })
            foreach (double height in new double[] { 22, 38, 70, 105, 150, 230 })
                foreach (double topo in new double[] { 24, 43, 62 })
                    for (double y = 0; y <= view; y += 1)
                    {
                        TopoBox(y, topo, view, out double otherTop, out double otherBottom);
                        double top = MapCursorRules.Vertical(y, height, view, MapCursorRules.Above, MapCursorRules.Below, true, true, otherTop, otherBottom);
                        double bottom = top + height;
                        placed++; placements++;
                        Hold(!Meet(top, bottom, otherTop, otherBottom), "never on Topographic Map's box (view " + view + ", cursor " + y + ", heights " + height + " and " + topo + ")");
                        Hold(bottom <= otherTop - MapCursorRules.Clear + Eps || top >= otherBottom + MapCursorRules.Clear - Eps, "and " + MapCursorRules.Clear + " px clear of it (" + view + ", " + y + ")");
                        Hold(bottom <= y + Eps || top >= y - Eps, "never across the cursor (" + view + ", " + y + ")");
                        bool upFits = MapCursorRules.Fits(Math.Min(y - MapCursorRules.Above, otherTop - MapCursorRules.Clear) - height, height, view);
                        bool topoBelow = otherTop >= y;
                        if (topoBelow && upFits)
                            Hold(bottom == y - MapCursorRules.Above, "Topographic Map's box below the cursor: MNO's ends " + MapCursorRules.Above + " px above it (" + view + ", " + y + ")");
                        if (topoBelow && upFits)
                            Hold(top == MapCursorRules.Vertical(y, height, view, MapCursorRules.Above, MapCursorRules.Below, true, false, 0, 0), "where it stands without Topographic Map's box: no jump when that is switched (" + view + ", " + y + ")");
                        // inside the view whenever one of its two places is
                        double beside = topoBelow ? Math.Min(y - MapCursorRules.Above, otherTop - MapCursorRules.Clear) - height : Math.Max(y + MapCursorRules.Below, otherBottom + MapCursorRules.Clear);
                        double past = topoBelow ? otherBottom + MapCursorRules.Clear : otherTop - MapCursorRules.Clear - height;
                        if (MapCursorRules.Fits(beside, height, view)) Hold(top == beside, "beside the cursor when that fits (" + view + ", " + y + ")");
                        else if (MapCursorRules.Fits(past, height, view)) { Hold(top == past, "else beyond Topographic Map's box (" + view + ", " + y + ")"); beyond++; }
                        else Hold(top == beside || top == past, "else one of the two (" + view + ", " + y + ")");
                    }
        Check(placed > 60000 && beyond > 1000, "every cursor height of five views, six box heights, three of Topographic Map's (" + placed + " places, " + beyond + " beyond its box)");
    }

    static void CampaignAndTopo()
    {
        int placed = 0, moved = 0;
        foreach (double view in new double[] { 480, 720, 1080, 1440 })
            foreach (double height in new double[] { 44, 76, 108, 156 })
                foreach (double topo in new double[] { 24, 43, 62 })
                    for (double y = 0; y <= view; y += 1)
                    {
                        TopoBox(y, topo, view, out double otherTop, out double otherBottom);
                        CampaignBox(y, height, view, out double ownTop, out double ownBottom);
                        double top = MapCursorRules.Vertical(y, height, view, 12, 16, false, true, otherTop, otherBottom);
                        placed++; placements++;
                        if (Meet(ownTop, ownBottom, otherTop, otherBottom)) moved++;
                        Hold(!Meet(top, top + height, otherTop, otherBottom), "DCM's readout never on Topographic Map's box (view " + view + ", cursor " + y + ")");
                        bool above = MapCursorRules.AboveCursor(y, top, height, out double distance);
                        Hold(distance >= 0 && Math.Abs((above ? y - distance - height : y + distance) - top) < 1e-6, "placed by an alignment and a margin about the cursor (" + view + ", " + y + ")");
                        if (otherTop >= y && MapCursorRules.Fits(y - 12 - height, height, view))
                            Hold(above && distance == 12, "Topographic Map's box below the cursor: DCM's readout above it at DCM's own 12 px (" + view + ", " + y + ")");
                        if (otherBottom <= y && MapCursorRules.Fits(y + 16, height, view))
                            Hold(!above && distance == 16, "Topographic Map's box above the cursor: DCM's readout below it at DCM's own 16 px (" + view + ", " + y + ")");
                    }
        Check(placed > 40000 && moved > placed / 2, "every cursor height of four views; as DCM places it alone, it meets Topographic Map's box at " + moved + " of " + placed);
    }

    static TypeDefinition T(ModuleDefinition module, string name)
    {
        TypeDefinition type = module.GetType(name);
        Check(type != null, "type " + name);
        return type;
    }

    static MethodDefinition M(TypeDefinition type, string name)
    {
        MethodDefinition method = type.Methods.FirstOrDefault(m => m.Name == name && m.HasBody);
        Check(method != null, type.Name + "." + name);
        return method;
    }

    static bool Calls(MethodDefinition method, string type, string name) =>
        method.Body.Instructions.Any(i => (i.OpCode == OpCodes.Call || i.OpCode == OpCodes.Callvirt) && i.Operand is MethodReference m && m.Name == name && m.DeclaringType.Name == type);

    static bool Loads(MethodDefinition method, string field) =>
        method.Body.Instructions.Any(i => (i.OpCode == OpCodes.Ldfld || i.OpCode == OpCodes.Ldflda) && i.Operand is FieldReference f && f.Name == field);

    static bool HasNumber(MethodDefinition method, float value) =>
        method.Body.Instructions.Any(i => i.OpCode == OpCodes.Ldc_R4 && (float)i.Operand == value);

    static bool HasInt(MethodDefinition method, int value) =>
        method.Body.Instructions.Any(i => (i.OpCode == OpCodes.Ldc_I4_S && (sbyte)i.Operand == value) || (i.OpCode == OpCodes.Ldc_I4 && (int)i.Operand == value)
            || (i.OpCode == OpCodes.Ldc_R4 && (float)i.Operand == value));

    static void TopoPremises(string path)
    {
        using var assembly = AssemblyDefinition.ReadAssembly(path);
        ModuleDefinition module = assembly.MainModule;
        TypeDefinition host = T(module, "SeaPowerTopo.TopoHost");
        TypeDefinition decoration = T(module, "SeaPowerTopo.Ui.MapDecoration");
        PropertyDefinition instance = host.Properties.FirstOrDefault(p => p.Name == "Instance");
        Check(instance != null && instance.GetMethod.IsStatic && instance.PropertyType.FullName == host.FullName, "TopoHost.Instance, static");
        FieldDefinition maps = host.Fields.FirstOrDefault(f => f.Name == "maps");
        Check(maps != null && maps.FieldType is GenericInstanceType list && list.ElementType.Name == "List`1" && list.GenericArguments[0].FullName == decoration.FullName, "TopoHost keeps its decorations in a List<MapDecoration>");
        Check(host.Fields.Any(f => f.Name == "editorDecoration" && f.FieldType.FullName == decoration.FullName), "and the mission editor's on its own");
        FieldDefinition readout = decoration.Fields.FirstOrDefault(f => f.Name == "readout");
        Check(readout != null && readout.FieldType.FullName == "Noesis.Border", "MapDecoration.readout is a Noesis.Border");
        Check(decoration.Fields.Any(f => f.Name == "Map" && f.FieldType.FullName == "MapControl.MapBase"), "MapDecoration.Map is the map it is on");

        // The box goes on a Canvas, 18 right of and 20 below the cursor, 12 from it on the other side near an edge (4 px).
        MethodDefinition move = M(decoration, "OnMouseMove");
        Check(Calls(move, "Canvas", "SetLeft") && Calls(move, "Canvas", "SetTop") && Loads(move, "readout"), "OnMouseMove puts the readout by Canvas.SetLeft/SetTop");
        foreach (float n in new[] { 18f, 20f, 12f, 4f }) Check(HasNumber(move, n), "OnMouseMove uses " + n + " px");
        Check(Calls(move, "FrameworkElement", "get_ActualHeight"), "and the box's last drawn height to turn it above the cursor");
        MethodDefinition hide = M(decoration, "Hide");
        Check(Loads(hide, "readout") && Calls(hide, "UIElement", "set_Visibility"), "Hide collapses it");

        // It follows the mouse from the map's parent Panel: a tunnelling event reaches that before the map.
        MethodDefinition ctor = decoration.Methods.Single(m => m.IsConstructor && !m.IsStatic);
        Check(ctor.Parameters.Count == 3 && ctor.Parameters[0].ParameterType.FullName == "MapControl.MapBase" && ctor.Parameters[1].ParameterType.FullName == "Noesis.Panel", "MapDecoration(map, host Panel, describe)");
        var body = ctor.Body.Instructions;
        int add = -1;
        for (int i = 0; i < body.Count; i++)
            if (body[i].OpCode == OpCodes.Callvirt && body[i].Operand is MethodReference m && m.Name == "add_PreviewMouseMove") add = i;
        Check(add >= 3 && body[add - 3].OpCode == OpCodes.Ldarg_2 && body[add - 1].Operand is FieldReference handler && handler.Name == "moveHandler", "its mouse handler is on the host Panel (the map's parent)");
        MethodDefinition attach = M(decoration, "TryAttach");
        Check(Calls(attach, "VisualTreeHelper", "GetParent"), "and the host is the map's parent");
        MethodDefinition rendered = M(host, "MapRendered");
        Check(Calls(rendered, "MapDecoration", "TryAttach") && Loads(rendered, "maps"), "every rendered map gets a decoration, kept in maps");
    }

    // Stand-ins for the shapes BindTopo tells apart.
    sealed class Map { }
    sealed class Decoration { public readonly Map Map; internal Noesis.Border readout; }
    sealed class Host
    {
        public static Host Instance => null;
        private readonly List<Decoration> maps = new List<Decoration>();
        private readonly HashSet<Map> undecoratable = new HashSet<Map>();
        private Decoration editorDecoration;
        private string name;
    }
    sealed class HostWithoutInstance { private readonly List<Decoration> maps = new List<Decoration>(); }
    sealed class Plain { public readonly Map Map; internal string readout; }
    sealed class HostWithPlain { public static HostWithPlain Instance => null; private readonly List<Plain> maps = new List<Plain>(); }
    // For ReadoutOf: any reference will do as a box.
    sealed class Held { public object Map; public object readout; }
    sealed class Holder { public List<Held> maps = new List<Held>(); public Held one; public Held[] more; }

    static void TopoBinding(Assembly rt, Assembly game, string topoPath)
    {
        Type readouts = rt.GetType("Sest.RuntimeFixes.MapReadouts", true);
        MethodInfo bind = readouts.GetMethod("BindTopo", All);
        Check((string)readouts.GetField("TopoHostType", All).GetValue(null) == "SeaPowerTopo.TopoHost" && (string)readouts.GetField("TopoReadoutField", All).GetValue(null) == "readout", "what is looked for");

        // The real image.
        Assembly topo = Assembly.LoadFrom(topoPath);
        Type host = topo.GetType("SeaPowerTopo.TopoHost", true);
        Type mapBase = game.GetType("MapControl.MapBase", true);
        var a = new object[] { host, mapBase, null, null, null, null, null };
        Check((bool)bind.Invoke(null, a), "binds Topographic Map as captured: " + a[6]);
        Check(((PropertyInfo)a[2]).Name == "Instance" && ((PropertyInfo)a[2]).GetGetMethod(true).IsStatic, "its host through the static Instance");
        var holders = ((FieldInfo[])a[3]).Select(f => f.Name).OrderBy(n => n, StringComparer.Ordinal).ToArray();
        Check(holders.SequenceEqual(new[] { "editorDecoration", "maps" }), "the decorations: maps and editorDecoration (" + string.Join(", ", holders) + ")");
        Check(((FieldInfo)a[4]).Name == "Map" && ((FieldInfo)a[4]).FieldType == mapBase, "a decoration's map");
        Check(((FieldInfo)a[5]).Name == "readout" && typeof(Noesis.FrameworkElement).IsAssignableFrom(((FieldInfo)a[5]).FieldType), "a decoration's box");

        // By shape.
        a = new object[] { typeof(Host), typeof(Map), null, null, null, null, null };
        Check((bool)bind.Invoke(null, a) && ((FieldInfo[])a[3]).Length == 2 && ((FieldInfo)a[4]).DeclaringType == typeof(Decoration), "a host of that shape, whatever its names but `readout`");
        a = new object[] { typeof(HostWithoutInstance), typeof(Map), null, null, null, null, null };
        Check(!(bool)bind.Invoke(null, a) && ((string)a[6]).Contains("Instance"), "no static Instance: not bound, with the reason");
        a = new object[] { typeof(HostWithPlain), typeof(Map), null, null, null, null, null };
        Check(!(bool)bind.Invoke(null, a) && ((string)a[6]).Contains("readout"), "a `readout` that is no element: not bound, with the reason");
        a = new object[] { typeof(Host), typeof(string), null, null, null, null, null };
        Check(!(bool)bind.Invoke(null, a), "a decoration that knows no map of that kind: not bound");

        // The box of a map.
        MethodInfo of = readouts.GetMethod("ReadoutOf", All);
        FieldInfo[] fields = { typeof(Holder).GetField("maps"), typeof(Holder).GetField("one"), typeof(Holder).GetField("more") };
        FieldInfo map = typeof(Held).GetField("Map"), box = typeof(Held).GetField("readout");
        object m1 = new object(), m2 = new object(), m3 = new object(), m4 = new object(), b1 = "one", b2 = "two", b3 = "three", b4 = "four";
        var holder = new Holder();
        holder.maps.Add(new Held { Map = m1, readout = b1 });
        holder.maps.Add(null);
        holder.maps.Add(new Held { Map = m2, readout = b2 });
        holder.one = new Held { Map = m3, readout = b3 };
        Func<object, object, object> find = (h, m) => of.Invoke(null, new object[] { h, fields, map, box, m });
        Check(ReferenceEquals(find(holder, m1), b1) && ReferenceEquals(find(holder, m2), b2), "the box of the map asked for, from the list");
        Check(ReferenceEquals(find(holder, m3), b3), "or from the single one");
        Check(find(holder, m4) == null && find(holder, null) == null, "a map with no decoration: none");
        holder.more = new[] { new Held { Map = m4, readout = b4 } };
        Check(ReferenceEquals(find(holder, m4), b4), "any list will do");
        Check(find(null, m1) == null, "Topographic Map not running: none");
        holder.maps.Clear();
        Check(find(holder, m1) == null, "after a mission its decorations are gone: none");

        // Off: nothing read, nothing hooked.
        readouts.GetMethod("Start", All).Invoke(null, new object[] { game, false });
        var topoArgs = new object[] { null, 0.0, 0.0 };
        Check(!(bool)readouts.GetMethod("Topo", All).Invoke(null, topoArgs), "MapReadoutsApart=0: no box is asked for");
        Check(readouts.GetField("layerHover", All).GetValue(null) == null && readouts.GetField("topoInstance", All).GetValue(null) == null, "and nothing is bound");
    }

    static void CampaignPremises(string path)
    {
        using var assembly = AssemblyDefinition.ReadAssembly(path);
        TypeDefinition layer = T(assembly.MainModule, "DynamicCampaignMod.UI.Map.WeatherMapLayer");
        Check(layer.Fields.Any(f => f.Name == "_hover" && f.FieldType.FullName == "Noesis.Border"), "WeatherMapLayer._hover is a Noesis.Border");
        Check(layer.Fields.Any(f => f.Name == "_hoverAt" && f.FieldType.FullName.StartsWith("System.Nullable`1<Noesis.Point>")), "WeatherMapLayer._hoverAt is the cursor's place, or none");
        MethodDefinition show = layer.Methods.FirstOrDefault(m => m.Name == "ShowHover" && m.HasBody && m.Parameters.Count == 1 && m.Parameters[0].ParameterType.FullName == "MapControl.MapBase");
        Check(show != null && !show.IsStatic, "WeatherMapLayer.ShowHover(MapBase)");
        Check(Loads(show, "_hoverAt") && Calls(show, "FrameworkElement", "set_VerticalAlignment") && Calls(show, "FrameworkElement", "set_Margin") && Calls(show, "FrameworkElement", "set_HorizontalAlignment"),
            "ShowHover places the readout by its alignment and margin, each time");
        Check(Calls(show, "MapPanel", "SetLocation"), "about the cursor's place on the map");
        foreach (int n in new[] { 18, 16, 14, 12 }) Check(HasInt(show, n), "ShowHover's margins: " + n + " px");
        Check(HasNumber(show, 170f) || HasInt(show, 170), "above the cursor within 170 px of the lower edge");
        Check(Calls(show, "UIElement", "set_Visibility"), "and hides it where there is nothing to say");
        MethodDefinition refresh = M(layer, "RefreshHover");
        Check(Calls(refresh, "WeatherMapLayer", "ShowHover"), "RefreshHover places it again between mouse moves");
        Check(layer.Methods.Any(m => m.HasBody && Calls(m, "UIElement", "add_PreviewMouseMove") && Loads(m, "_view") && Loads(m, "_onMove")),
            "DCM follows the mouse by PreviewMouseMove on its campaign view");
    }

    static void CampaignBinding(Assembly rt, Assembly game, string dcmPath)
    {
        Type readouts = rt.GetType("Sest.RuntimeFixes.MapReadouts", true);
        Assembly dcm = Assembly.LoadFrom(dcmPath);
        var a = new object[] { dcm, null, null, null };
        readouts.GetMethod("BindCampaignMembers", All).Invoke(null, a);
        var hover = (FieldInfo)a[1]; var at = (FieldInfo)a[2]; var show = (MethodInfo)a[3];
        Check(hover.Name == "_hover" && typeof(Noesis.FrameworkElement).IsAssignableFrom(hover.FieldType) && !hover.IsStatic, "bound: the readout");
        Check(at.Name == "_hoverAt" && at.FieldType == typeof(Noesis.Point?) && !at.IsStatic, "bound: the cursor's place");
        Check(show.DeclaringType.FullName == "DynamicCampaignMod.UI.Map.WeatherMapLayer" && show.GetParameters().Single().ParameterType == game.GetType("MapControl.MapBase", true), "the postfix goes on WeatherMapLayer.ShowHover(MapBase)");
        MethodInfo after = readouts.GetMethod("AfterCampaignHover", All);
        var parameters = after.GetParameters();
        Check(after.IsStatic && after.ReturnType == typeof(void) && parameters.Length == 2 && parameters[0].Name == "__instance" && parameters[1].Name == "__0", "the postfix reads the layer and the map, and changes no result");
        Check((double)readouts.GetField("CampaignAbove", All).GetValue(null) == 12 && (double)readouts.GetField("CampaignBelow", All).GetValue(null) == 16, "DCM's own distances from the cursor");
        Check((double)readouts.GetField("CampaignUnknownHeight", All).GetValue(null) == 120, "and the height DCM assumes for a readout not drawn yet");
        // A plain assembly has no such layer: the feature fails closed.
        try
        {
            readouts.GetMethod("BindCampaignMembers", All).Invoke(null, new object[] { typeof(MapCursorNotesTests).Assembly, null, null, null });
            Check(false, "an assembly without the layer must not bind");
        }
        catch (TargetInvocationException error) { Check(error.InnerException is MissingMemberException, "an assembly without the layer: a missing member, nothing hooked"); }
    }

    static TypeDefinition Outer(TypeDefinition type)
    {
        while (type.DeclaringType != null && (type.Name.StartsWith("<") || type.DeclaringType.Name.StartsWith("<"))) type = type.DeclaringType;
        return type;
    }

    static IEnumerable<TypeDefinition> Every(IEnumerable<TypeDefinition> types)
    {
        foreach (TypeDefinition type in types)
        {
            yield return type;
            foreach (TypeDefinition nested in Every(type.NestedTypes)) yield return nested;
        }
    }

    // The mission weather layer draws on each mission's own map. PC test of 24 Dec 2026 (Northern Watch 02
    // played after a tropical mission in one game session): the sea ice layer was still on the first mission's
    // map, so the Arctic mission had no ice on its map and no ice text for MNO's box. That map lives on while a
    // layer holds it and still reports itself visible, and the rule took a new map only when the held one was
    // gone or hidden. The sea ice layer's own fix is the sea ice thread's (the held map must still be
    // rendering); the mission weather layer had the same rule and is fixed here: its held map counts as shown
    // only while it is still the tactical map.
    static void EachBattlesMap(string path, Assembly rt)
    {
        Type style = rt.GetType("Sest.RuntimeFixes.IceMapStyle", true);
        MethodInfo adopt = style.GetMethod("Adopt", BindingFlags.NonPublic | BindingFlags.Static);
        Check(adopt != null && adopt.GetParameters().Length == 3, "the rule both layers use: is the candidate tactical, is a map held, is it shown");
        Func<bool, bool, bool, bool> rule = (candidate, held, shown) => (bool)adopt.Invoke(null, new object[] { candidate, held, shown });

        // A game session as on the PC. A map: { visible, tactical }. "Shown" as 1.2.3 had it, and as it is now.
        bool[] first = { true, true }, second = { true, true }, poppedOut = { true, true };
        bool[] heldNow = null, heldBy123 = null;
        Action<bool[]> renders = map =>
        {
            if (!ReferenceEquals(map, heldNow) && rule(map[1], heldNow != null, heldNow != null && heldNow[0] && (!map[1] || heldNow[1]))) heldNow = map;
            if (!ReferenceEquals(map, heldBy123) && rule(map[1], heldBy123 != null, heldBy123 != null && heldBy123[0])) heldBy123 = map;
        };
        renders(first);
        Check(ReferenceEquals(heldNow, first) && ReferenceEquals(heldBy123, first), "the first mission's map is taken");
        first[1] = false;                       // its mission is over: no longer the tactical map, still "visible"
        for (int frame = 0; frame < 600; frame++) renders(second);
        Check(ReferenceEquals(heldBy123, first), "the fault: by visibility alone the layer stays on the first mission's map for the rest of the session");
        Check(ReferenceEquals(heldNow, second), "now the next mission's map takes the layer");
        for (int frame = 0; frame < 600; frame++) { renders(poppedOut); renders(second); }
        Check(ReferenceEquals(heldNow, second), "a popped-out copy of the same mission's map does not take it while the main map shows");
        second[0] = false;
        renders(poppedOut);
        Check(ReferenceEquals(heldNow, poppedOut), "it does when the main map is hidden");
        bool[] other = { true, false };
        renders(other);
        Check(ReferenceEquals(heldNow, poppedOut), "a map that is not tactical never takes it");

        using var assembly = AssemblyDefinition.ReadAssembly(path);
        TypeDefinition layer = T(assembly.MainModule, "Sest.RuntimeFixes.MissionWeatherMap");
        MethodDefinition render = M(layer, "AfterMapRender");
        int asked = render.Body.Instructions.Count(i => (i.OpCode == OpCodes.Call || i.OpCode == OpCodes.Callvirt) && i.Operand is MethodReference m && m.Name == "IsTactical");
        Check(Calls(render, "IceMapStyle", "Adopt") && Calls(render, "UIElement", "get_IsVisible") && asked >= 2,
            "the mission weather layer asks whether its held map is still the tactical one (" + asked + " questions)");
        MethodDefinition tick = M(layer, "MapTick");
        Check(Calls(tick, "MissionWeatherMap", "HeldIsTactical"), "and works nothing out on a map that is no longer the mission's");
        Check(tick.Body.Instructions.Any(i => i.OpCode == OpCodes.Ldstr && ((string)i.Operand).Contains("on this mission's tactical map (")), "and says in the log, once a mission, that it is on that mission's map");
        // The storms layer takes every tactical map as it renders (no "held and shown" rule), so it never had the fault.
        MethodDefinition storms = M(T(assembly.MainModule, "Sest.RuntimeFixes.WorldStorms"), "AfterMapRender");
        Check(!Calls(storms, "IceMapStyle", "Adopt") && !Calls(storms, "UIElement", "get_IsVisible"), "the storms layer takes each battle's tactical map as it renders");
    }

    static void OwnPlugin(string path, Assembly rt, Assembly game)
    {
        using var assembly = AssemblyDefinition.ReadAssembly(path);
        var types = Every(assembly.MainModule.Types).ToList();
        // Who follows the mouse over a map: the one box, and the campaign map's placing. No layer does.
        var followers = new HashSet<string>(StringComparer.Ordinal);
        foreach (TypeDefinition type in types)
            foreach (MethodDefinition method in type.Methods.Where(m => m.HasBody))
                if (Calls(method, "UIElement", "add_PreviewMouseMove")) followers.Add(Outer(type).FullName);
        Check(followers.SetEquals(new[] { "Sest.RuntimeFixes.MapCursorNotes", "Sest.RuntimeFixes.MapReadouts" }),
            "only the one box and the campaign map's placing follow the mouse: " + string.Join(", ", followers.OrderBy(n => n, StringComparer.Ordinal)));

        // The three layers: a section each, no text of their own.
        var users = types.Where(t => t.Fields.Any(f => f.FieldType.Name == "MapCursorNotes") && t.Name != "MapCursorNotes").ToList();
        var names = users.Select(t => t.DeclaringType == null ? t.FullName : t.DeclaringType.Name + "." + t.Name).OrderBy(n => n, StringComparer.Ordinal).ToArray();
        Check(names.SequenceEqual(new[] { "MissionWeatherMap.Overlay", "SeaIceMap.Overlay", "WorldStorms.Overlay" }), "the layers with a section: " + string.Join(", ", names));
        var slots = new Dictionary<string, int> { { "SeaIceMap.Overlay", MapCursorRules.Ice }, { "MissionWeatherMap.Overlay", MapCursorRules.Weather }, { "WorldStorms.Overlay", MapCursorRules.Storm } };
        foreach (TypeDefinition layer in users)
        {
            string name = layer.DeclaringType.Name + "." + layer.Name;
            Check(!layer.Fields.Any(f => f.Name == "hover" || f.FieldType.Name == "MouseEventHandler"), name + " keeps no cursor text or mouse handler of its own");
            MethodDefinition attach = M(layer, "Attach");
            var body = attach.Body.Instructions;
            int offer = -1;
            for (int i = 0; i < body.Count; i++)
                if (body[i].OpCode == OpCodes.Call && body[i].Operand is MethodReference m && m.Name == "Offer" && m.DeclaringType.Name == "MapCursorNotes") offer = i;
            Check(offer > 0, name + ".Attach offers its section");
            int slot = -1;
            for (int i = offer - 1; i >= 0 && slot < 0; i--)
            {
                if (body[i].OpCode == OpCodes.Ldc_I4_0) slot = 0;
                else if (body[i].OpCode == OpCodes.Ldc_I4_1) slot = 1;
                else if (body[i].OpCode == OpCodes.Ldc_I4_2) slot = 2;
            }
            Check(slot == slots[name], name + " offers section " + slots[name] + " (found " + slot + ")");
            MethodDefinition detach = M(layer, "Detach");
            Check(Calls(detach, "MapCursorNotes", "Withdraw"), name + ".Detach withdraws it");
            Check(Calls(M(layer, "Show"), "MapCursorNotes", "Refresh"), name + ".Show(false) takes its section away at once");
            MethodDefinition note = M(layer, "Note");
            Check(note.ReturnType.FullName == "System.String" && note.Parameters.Count == 2 && note.Parameters.All(p => p.ParameterType.FullName == "System.Double"), name + ".Note(x, y) is its text at a point");
            Check(Calls(note, "UIElement", "get_Visibility"), name + ".Note says nothing while the layer is off");
        }

        // The box asks where Topographic Map's is, each time it is placed; so does the campaign map's placing.
        TypeDefinition notes = T(assembly.MainModule, "Sest.RuntimeFixes.MapCursorNotes");
        MethodDefinition place = M(notes, "Place");
        Check(Calls(place, "MapReadouts", "Topo") && Calls(place, "MapCursorRules", "Vertical") && Calls(place, "MapCursorRules", "Left"), "the box is placed by the rules, about Topographic Map's box");
        Check(Calls(place, "UIElement", "Measure") && Calls(place, "UIElement", "get_DesiredSize") && Calls(place, "MapCursorRules", "EstimateHeight"), "by the size it will be drawn at, else by its lines");
        MethodDefinition made = notes.Methods.Single(m => m.IsConstructor && !m.IsStatic);
        Check(Calls(made, "FrameworkElement", "add_SizeChanged"), "and placed again when it is drawn at another size");
        Check(Calls(M(notes, "Update"), "MapCursorRules", "Split"), "a section is a heading and its detail");
        TypeDefinition readouts = T(assembly.MainModule, "Sest.RuntimeFixes.MapReadouts");
        MethodDefinition campaign = M(readouts, "PlaceCampaign");
        Check(Calls(campaign, "MapReadouts", "Topo") && Calls(campaign, "MapCursorRules", "Vertical") && Calls(campaign, "MapCursorRules", "AboveCursor"), "DCM's readout is placed by the same rules");
        Check(Calls(campaign, "FrameworkElement", "set_VerticalAlignment") && Calls(campaign, "FrameworkElement", "set_Margin") && !Calls(campaign, "FrameworkElement", "set_HorizontalAlignment"),
            "by DCM's own means, up or down only");
        Check(!Every(new[] { readouts }).SelectMany(t => t.Methods).Where(m => m.HasBody).Any(m => Calls(m, "UIElement", "Measure") || Calls(m, "UIElement", "UpdateLayout") || Calls(m, "Canvas", "SetTop") || Calls(m, "Canvas", "SetLeft")),
            "another mod's box is never measured, laid out or moved on its Canvas");
        MethodDefinition topo = M(readouts, "Topo");
        Check(Calls(topo, "Canvas", "GetTop") && Calls(topo, "UIElement", "get_Visibility"), "Topographic Map's box is read where it is, and only while it shows");
        Check(typeof(MulticastDelegate).IsAssignableFrom(rt.GetType("Sest.RuntimeFixes.MapCursorNotes+Source", true)), "a layer's section is a function of the point");
    }
}
