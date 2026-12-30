using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml;
using Sest.UiFixes;

// MNO's own Formation Manager layout: its rules, the text of its controls
// against the game's Noesis assembly, and what it binds in the game.
// Nothing here draws the window or gives an order in a battle.
static class FormationBoardTests
{
    const BindingFlags All = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception(why); }
    static void Same(object got, object want, string why) { Check(Equals(got, want), why + ": expected " + want + ", got " + got); }

    static void Settings()
    {
        var s = new BoardSettings();
        Same(s.Encode(), "shown=63;tiles=detail;back=100", "a new player sees everything in detail");
        s.Toggle(BoardKind.Bases); s.ToggleSize();
        Check(!s.Shows(BoardKind.Bases) && s.Shows(BoardKind.Ships) && s.Compact, "one kind hidden, small tiles");
        var again = new BoardSettings(); again.Restore(s.Encode() + "\r\n");
        Same(again.Encode(), s.Encode(), "the saved line reads back");
        foreach (int step in new[] { 75, 50, 25, 100 }) { s.Fade(); Same(s.Background, step, "more see-through, then solid again"); }
        s.Fade(back: true); Same(s.Background, 25, "right click goes the other way");
        again.Restore(s.Encode()); Same(again.Background, 25, "the background is saved");
        var sized = new BoardSettings();
        sized.ToggleSize(); Same(sized.Lines, 1, "compact"); sized.ToggleSize(); Same(sized.Lines, 3, "full"); Same(sized.Encode(), "shown=63;tiles=full;back=100", "saved");
        sized.ToggleSize(); Same(sized.Lines, 2, "and detail again");
        sized.SetCardWidth(412.4f); sized.SetTileWidth(20); sized.SetLines(7);
        Same(sized.Encode(), "shown=63;tiles=full;back=100;card=412;tile=80", "dragged widths are kept within what is usable");
        again.Restore(sized.Encode()); Same(again.Encode(), sized.Encode(), "and read back");
        sized.SetCardWidth(5000); Same(sized.CardWidth, 900f, "never wider than any screen needs");
        sized.SetCardWidth(0); sized.SetTileWidth(float.NaN); Same(sized.Encode(), "shown=63;tiles=full;back=100", "a double click gives the usual columns back");
        again.Restore("card=abc;tile=-5;tiles=full"); Same(again.Encode(), "shown=63;tiles=full;back=100", "unreadable widths are left out");
        s.Only(BoardKind.Aircraft); Same(s.Shown, BoardKind.Aircraft, "right click shows only that kind");
        s.Only(BoardKind.Aircraft); Same(s.Shown, BoardKind.All, "the same again shows all");
        foreach (string bad in new[] { null, "", "junk", "shown=64", "shown=-1", "shown=x;tiles=huge", "back=0", "back=60", "back=-25" })
        { again.Restore(bad); Same(again.Encode(), "shown=63;tiles=detail;back=100", "unreadable settings fall back to the defaults (" + bad + ")"); }
    }

    static void Width()
    {
        Same(FormationBoardRules.Widest(400, 400, 400, 2560), 2560f, "a window with a width may be stretched over the whole picture");
        Same(FormationBoardRules.Widest(900, 2560, 400, 1920), 1920f, "and follows a smaller picture");
        Same(FormationBoardRules.Widest(float.NaN, 400, 400, 2560), 400f, "a window sized by its contents keeps the game's limit");
        Same(FormationBoardRules.Widest(400, float.PositiveInfinity, float.PositiveInfinity, 2560), float.PositiveInfinity, "no limit stays no limit");
        foreach (float none in new[] { 0, 300, float.NaN, float.PositiveInfinity })
            Same(FormationBoardRules.Widest(400, 400, 400, none), 400f, "a picture without a usable size never narrows it (" + none + ")");
    }

    static void Follows()
    {
        var f = new BoardFollow<string>();
        Check(!f.Seen(null, false), "nothing selected on the map");
        Check(f.Seen("Ship", true) && f.Current == "Ship", "a unit selected on the map is picked in the list");
        Check(!f.Seen("Ship", true), "once, so that picks made after it stay");
        Check(!f.Seen("Enemy", false) && f.Current == "Enemy", "a contact that is not in the list leaves the picks");
        Check(f.Seen("Ship", true), "back to the unit");
        f.Asked("Leader");
        Check(!f.Seen("Leader", true) && f.Current == "Leader", "a click in the list keeps what it picked, a whole formation too");
        Check(f.Seen("Wingman", true), "the next map selection is followed again");
        f.Asked("Wingman");
        Check(f.Seen("Ship", true) && f.Seen("Wingman", true), "a click on the unit already selected waits for nothing");
        f.Clear(); Check(f.Current == null && f.Seen("Ship", true), "a new mission starts clean");
    }

    static BoardDrag Drag(int units, Action<Box> change = null)
    {
        var box = new Box { D = new BoardDrag { Units = units, Name = "Alpha", Target = "Bravo" } };
        change?.Invoke(box);
        return box.D;
    }
    sealed class Box { internal BoardDrag D; }

    static void Is(BoardPlan plan, BoardAction action, bool confirm, string text)
    {
        Same(plan.Action, action, text); Same(plan.Confirm, confirm, text + " (asks first)"); Same(plan.Text, text, "line shown");
    }

    static void Drops()
    {
        Same(FormationBoardRules.Zone(3, 100, true), BoardZone.Before, "near edge");
        Same(FormationBoardRules.Zone(50, 100, true), BoardZone.Middle, "middle");
        Same(FormationBoardRules.Zone(95, 100, true), BoardZone.After, "far edge");
        Same(FormationBoardRules.Zone(13, 1000, true), BoardZone.Middle, "an edge is at most 12 px");
        Same(FormationBoardRules.Zone(7, 20, true), BoardZone.Middle, "half of a small tile still joins");
        Same(FormationBoardRules.Zone(1, 100, false), BoardZone.Middle, "no edges inside a card");

        var whole = Drag(3, b => { b.D.InFormations = 3; b.D.WholeFormations = 1; b.D.OneFormation = b.D.OneRow = true; });
        var onFormation = whole; onFormation.TargetFormation = true;
        Is(FormationBoardRules.OnTarget(onFormation, BoardZone.Middle), BoardAction.Join, true, "Merge Alpha into Bravo");
        Is(FormationBoardRules.OnTarget(onFormation, BoardZone.Before), BoardAction.Reorder, false, "Move Alpha before Bravo");
        Is(FormationBoardRules.OnTarget(onFormation, BoardZone.After), BoardAction.Reorder, false, "Move Alpha after Bravo");
        Is(FormationBoardRules.OnTarget(whole, BoardZone.Middle), BoardAction.TargetJoins, false, "Bravo joins Alpha");
        Is(FormationBoardRules.OnEmpty(whole), BoardAction.None, false, "Drop on another formation or unit to join it");

        var self = onFormation; self.OntoSelf = true; self.AlreadyThere = 3; self.WholeFormations = 0;
        foreach (BoardZone zone in Enum.GetValues(typeof(BoardZone)))
            Same(FormationBoardRules.OnTarget(self, zone).Action, BoardAction.None, "a formation dropped on itself does nothing");

        var blocked = onFormation; blocked.Blocked = "Alpha cannot join Bravo in a formation";
        Is(FormationBoardRules.OnTarget(blocked, BoardZone.Middle), BoardAction.None, false, blocked.Blocked);
        Same(FormationBoardRules.OnTarget(blocked, BoardZone.After).Action, BoardAction.Reorder, "a ship group may still be moved past an air group in the list");

        var single = Drag(1, b => b.D.OneRow = true);
        Is(FormationBoardRules.OnTarget(single, BoardZone.Middle), BoardAction.FormUp, false, "Form up Alpha on Bravo");
        Is(FormationBoardRules.OnEmpty(single), BoardAction.None, false, "Drop on another formation or unit to join it");
        var member = Drag(1, b => b.D.InFormations = 1);
        Is(FormationBoardRules.OnEmpty(member), BoardAction.Detach, false, "Detach Alpha");
        var back = member; back.TargetFormation = true; back.AlreadyThere = 1;
        Is(FormationBoardRules.OnTarget(back, BoardZone.Middle), BoardAction.None, false, "Already in Bravo");
        var other = member; other.TargetFormation = true;
        Is(FormationBoardRules.OnTarget(other, BoardZone.Before), BoardAction.Join, false, "Add Alpha to Bravo");

        Is(FormationBoardRules.OnEmpty(Drag(2, b => b.D.InFormations = 2)), BoardAction.FormUp, false, "New formation of Alpha");
        Is(FormationBoardRules.OnEmpty(Drag(2, b => { b.D.InFormations = 2; b.D.Blocked = "no"; })), BoardAction.Detach, false, "Detach Alpha");
        Is(FormationBoardRules.OnEmpty(Drag(5, b => { b.D.InFormations = 5; b.D.WholeFormations = 2; })), BoardAction.FormUp, true, "New formation of Alpha");
        Same(FormationBoardRules.OnTarget(Drag(0), BoardZone.Middle).Action, BoardAction.None, "nothing held");
        Same(FormationBoardRules.OnEmpty(Drag(0)).Action, BoardAction.None, "nothing held over empty space");
    }

    static void Text()
    {
        Same(FormationBoardRules.Speed(23.6f), "24 kt", "speed"); Same(FormationBoardRules.Speed(float.NaN), "", "no speed");
        Same(FormationBoardRules.Course(-0.6f), "359°", "course"); Same(FormationBoardRules.Course(359.7f), "000°", "north"); Same(FormationBoardRules.Course(45), "045°", "three figures");
        Same(FormationBoardRules.Height(31049, BoardKind.Aircraft), "31,000 ft", "height"); Same(FormationBoardRules.Height(-4, BoardKind.Helicopters), "0 ft", "never below the sea");
        Same(FormationBoardRules.Height(-404, BoardKind.Submarines), "400 ft deep", "depth"); Same(FormationBoardRules.Height(-20, BoardKind.Submarines), "", "surfaced");
        Same(FormationBoardRules.Height(60, BoardKind.Ships), "", "a ship has no height");
        Same(FormationBoardRules.Share(5, 0), -1f, "no tank, no bar"); Same(FormationBoardRules.Share(12, 10), 1f, "never over full"); Same(FormationBoardRules.Percent(0.456f), "46 %", "percent");
        Same(FormationBoardRules.Level(0.9f), 0, "good"); Same(FormationBoardRules.Level(0.5f), 1, "watch"); Same(FormationBoardRules.Level(0.2f), 2, "bad");
        Same(FormationBoardRules.Shared(new[] { "Tight", "Tight" }), "Tight", "one state"); Same(FormationBoardRules.Shared(new[] { "Tight", "Free" }), "Mixed", "two states"); Same(FormationBoardRules.Shared(new string[0]), "", "none");
        Same(FormationBoardRules.Summary(new[] { "DDG", "FFG", "DDG", null }), "2 x DDG, 1 x FFG", "types in their order");
        Same(FormationBoardRules.Column(1000, 330), 333f, "three columns fill the width"); Same(FormationBoardRules.Column(200, 330), 200f, "a narrow window");
        Same(FormationBoardRules.Column(float.PositiveInfinity, 330), 330f, "not laid out yet");
        Same(FormationBoardRules.Sized(1000, 330, 0), 333f, "no dragged width: columns fill"); Same(FormationBoardRules.Sized(1000, 330, 420), 420f, "a dragged width is kept as it is");
        Same(FormationBoardRules.Sized(300, 330, 420), 300f, "but never wider than the room"); Same(FormationBoardRules.Sized(0, 330, 420), 420f, "not laid out yet");
        Same(FormationBoardRules.Lines(2, 5), 2, "a small move changes nothing"); Same(FormationBoardRules.Lines(2, 13), 3, "down: one more line");
        Same(FormationBoardRules.Lines(2, -30), 1, "up: fewer, never none"); Same(FormationBoardRules.Lines(1, 200), 3, "never more than three"); Same(FormationBoardRules.Lines(2, float.NaN), 2, "no reading");
    }

    static void Tools()
    {
        var s = new BoardSettings();
        s.NextSort(); Same(s.Sort, BoardSort.Name, "by name"); Same(s.Encode(), "shown=63;tiles=detail;back=100;sort=name", "saved");
        var again = new BoardSettings(); again.Restore(s.Encode()); Same(again.Sort, BoardSort.Name, "read back");
        s.NextSort(); s.NextSort(); Same(s.Sort, BoardSort.Fuel, "type, then fuel"); s.NextSort(); Same(s.Encode(), "shown=63;tiles=detail;back=100;sort=threat", "then those under attack"); s.NextSort(); Same(s.Encode(), "shown=63;tiles=detail;back=100", "and the list's own order again");
        again.Restore("sort=sideways"); Same(again.Sort, BoardSort.List, "an unknown order is the list's own");
        BoardRow alpha = new BoardRow { Name = "Alpha", Kind = 4, Type = "F-35C", Fuel = 0.8f }, bravo = new BoardRow { Name = "bravo", Kind = 1, Type = "DDG", Fuel = -1 },
            charlie = new BoardRow { Name = "Charlie", Kind = 4, Type = "E-2D", Fuel = 0.3f };
        Same(FormationBoardRules.Compare(alpha, bravo, BoardSort.List), 0, "the list's own order is left alone");
        Check(FormationBoardRules.Compare(alpha, bravo, BoardSort.Name) < 0 && FormationBoardRules.Compare(charlie, bravo, BoardSort.Name) > 0, "names, whatever their case");
        Check(FormationBoardRules.Compare(bravo, alpha, BoardSort.Type) < 0 && FormationBoardRules.Compare(charlie, alpha, BoardSort.Type) < 0, "ships before aircraft, then by class");
        Check(FormationBoardRules.Compare(charlie, alpha, BoardSort.Fuel) < 0 && FormationBoardRules.Compare(alpha, bravo, BoardSort.Fuel) < 0, "the emptiest first, units without a tank last");
        Same(FormationBoardRules.Compare(alpha, alpha, BoardSort.Fuel), 0, "equal rows keep their order");
        bravo.Threat = true; Check(FormationBoardRules.Compare(bravo, alpha, BoardSort.Threat) < 0 && FormationBoardRules.Compare(alpha, charlie, BoardSort.Threat) < 0, "under attack first, the rest by name");

        Check(FormationBoardRules.Matches("", "Nimitz") && FormationBoardRules.Matches(null, "Nimitz") && FormationBoardRules.Matches("  ", null), "nothing typed shows all");
        Check(FormationBoardRules.Matches("nim", "USS Nimitz", "CVN") && FormationBoardRules.Matches("cvn uss", "USS Nimitz", "CVN"), "every word, in name or class, any case");
        Check(!FormationBoardRules.Matches("nim ddg", "USS Nimitz", "CVN") && !FormationBoardRules.Matches("x", null, ""), "one word not found hides it");

        Same(FormationBoardRules.Store("Missile", "AAW"), "AA", "air-to-air and surface-to-air"); Same(FormationBoardRules.Store("Missile", "ASuW"), "AS", "against ships");
        Same(FormationBoardRules.Store("Missile", "UNKNOWN"), "AS", "and against land"); Same(FormationBoardRules.Store("ASROC", "ASW"), "ASW", "against submarines");
        Same(FormationBoardRules.Store("Torpedo", "ASW"), "Torp", "torpedoes"); Same(FormationBoardRules.Store("Cluster", ""), "Bomb", "bombs");
        foreach (string none in new[] { "Projectile", "Chaff", "Noisemaker", "Sonobuoy", "Fueltank", "Paratrooper", "MOSS", "None", "Unknown", null })
            Same(FormationBoardRules.Store(none, "AAW"), null, "not counted: " + none);
        Same(FormationBoardRules.Stores(new Dictionary<string, int> { { "Torp", 4 }, { "AA", 12 }, { "AS", 0 } }), "AA 12  Torp 4", "what is left, always in the same order");
        Same(FormationBoardRules.Stores(new Dictionary<string, int> { { "AA", 0 } }), "", "all spent"); Same(FormationBoardRules.Stores(new Dictionary<string, int>()), "", "unarmed");

        Check(Math.Abs(FormationBoardRules.Bearing(0, 0, 1, 0)) < 0.01f && Math.Abs(FormationBoardRules.Bearing(0, 0, 0, 1) - 90) < 0.01f, "north and east");
        Check(Math.Abs(FormationBoardRules.Bearing(10, 179.5, 10, -179.5) - 90) < 0.2f && Math.Abs(FormationBoardRules.Bearing(0, 0, -1, -1) - 225) < 0.01f, "across the date line, and south-west");
        Check(Math.Abs(FormationBoardRules.Miles(0, 0, 1, 0) - 60.04f) < 0.05f && Math.Abs(FormationBoardRules.Miles(60, 0, 60, 2) - 60.03f) < 0.1f, "sixty miles to a degree, half of that along 60 north");
        Same(FormationBoardRules.Away(44.6f, 12.4f), "045°  12 nm", "bearing and distance"); Same(FormationBoardRules.Away(359.8f, 4.46f), "000°  4.5 nm", "tenths when close");
        Same(FormationBoardRules.Away(float.NaN, 5), "", "no reading");
    }

    static void Layouts()
    {
        var m = new FormationModeState();
        Check(m.Layout == FormationLayout.Enhanced && !m.Stock && !m.Mno, "Group Manager's layout stays the first choice");
        m.Toggle(); Check(!m.Mno && m.Commit() && m.Mno && m.Stock, "MNO stands in the game's own window, set on the next update");
        Same(m.Encode(), "mno", "saved"); m.Toggle(); m.Commit(); Same(m.Encode(), "stock", "then stock"); m.Toggle(); m.Commit(); Same(m.Encode(), "enhanced", "and round");
        m.Restore("stock\r\n"); Same(m.Layout, FormationLayout.Stock, "the older file's words still count"); m.Restore("mno"); Check(m.Mno, "restored");
        var alone = new FormationModeState(author: false);
        Check(alone.Mno, "without Group Manager MNO's is the first choice"); alone.Restore("enhanced"); Check(alone.Mno, "its layout is not there to restore");
        alone.Toggle(); alone.Commit(); Same(alone.Layout, FormationLayout.Stock, "stock"); alone.Toggle(); alone.Commit(); Check(alone.Mno, "and back");
    }

    // Every element, property and part name in the controls' text must exist:
    // the game would only say so when the window opens.
    static void Controls(Assembly ui, Assembly noesis)
    {
        var view = ui.GetType("Sest.UiFixes.FormationBoardView", true);
        var texts = view.GetFields(All).Where(f => f.IsLiteral && f.Name.EndsWith("Xaml")).ToDictionary(f => f.Name, f => (string)f.GetRawConstantValue());
        Same(texts.Count, 6, "control texts found");
        foreach (var pair in texts)
        {
            var document = new XmlDocument(); document.LoadXml(pair.Value);
            var names = new List<string>();
            foreach (XmlElement e in document.SelectNodes("//*"))
            {
                if (e.LocalName.Contains("."))
                { var p = e.LocalName.Split('.'); Check(Property(noesis, p[0], p[1]) != null, pair.Key + ": " + e.LocalName); continue; }
                Check(noesis.GetType("Noesis." + e.LocalName, false) != null, pair.Key + ": element " + e.LocalName);
                foreach (XmlAttribute a in e.Attributes)
                {
                    if (a.Name == "xmlns") continue;
                    if (a.Name == "Name") names.Add(a.Value);
                    var p = a.Name.Contains(".") ? a.Name.Split('.') : new[] { e.LocalName, a.Name };
                    var type = Property(noesis, p[0], p[1]);
                    Check(type != null, pair.Key + ": " + e.LocalName + " has no " + a.Name);
                    if (type.IsEnum) Check(Enum.IsDefined(type, a.Value), pair.Key + ": " + a.Name + "='" + a.Value + "'");
                }
            }
            Check(names.Distinct().Count() == names.Count, pair.Key + ": names are unique");
        }
        // The parts the code looks for, by the text they are looked for in.
        string source = string.Join("", texts.Values);
        foreach (string name in new[] { "Tools", "Top", "Foot", "List", "Scroll", "Status", "Question", "Yes", "No", "Glyph", "Head", "Open", "Arrow", "Title", "Summary", "Motion", "State", "Control", "Tiles", "Line", "Flag", "Leader", "More", "Class", "Fuel", "Hull", "Extra", "Order", "Now", "Stores", "Away", "Box", "Hint", "Wide", "WideLine", "Tall", "TallLine" })
            Check(source.Contains("Name='" + name + "'"), "part " + name);
    }

    static Type Property(Assembly noesis, string owner, string name)
    {
        for (var type = noesis.GetType("Noesis." + owner, false); type != null; type = type.BaseType)
        {
            var property = type.GetProperty(name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
            if (property != null) return property.PropertyType;
            var setter = type.GetMethod("Set" + name, BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly);
            if (setter != null) return setter.GetParameters()[1].ParameterType;
        }
        return null;
    }

    // Whatever the layout's code names in the game must be in this build of it:
    // a missing one would only show when that line first runs in a battle.
    static void References(string uiFile, string folder)
    {
        var resolver = new Mono.Cecil.DefaultAssemblyResolver(); resolver.AddSearchDirectory(folder);
        var module = Mono.Cecil.ModuleDefinition.ReadModule(uiFile, new Mono.Cecil.ReaderParameters { AssemblyResolver = resolver });
        var types = new List<Mono.Cecil.TypeDefinition>();
        void Add(Mono.Cecil.TypeDefinition type) { types.Add(type); foreach (var inner in type.NestedTypes) Add(inner); }
        foreach (var type in module.Types.Where(t => t.Name.StartsWith("FormationBoard") || t.Name == "BoardUnit")) Add(type);
        var seen = new HashSet<string>();
        foreach (var method in types.SelectMany(t => t.Methods).Where(m => m.HasBody))
            foreach (var line in method.Body.Instructions)
            {
                if (!(line.Operand is Mono.Cecil.MemberReference member) || member is Mono.Cecil.TypeReference || member.DeclaringType?.GetElementType().Scope?.Name != "Seapower-Scripts") continue;
                if (!seen.Add(member.FullName)) continue;
                bool found = member is Mono.Cecil.MethodReference call ? call.Resolve() != null : ((Mono.Cecil.FieldReference)member).Resolve() != null;
                Check(found, "this game build has no " + member.FullName);
            }
        Check(seen.Count > 40, "the layout's game members were looked at (" + seen.Count + ")");
    }

    static void Game(Assembly ui, Assembly game)
    {
        ui.GetType("Sest.UiFixes.BoardUnit", true).GetMethod("Bind", All).Invoke(null, null);
        checks++; // Bind throws where a reactive value is missing or of another type.
        var formation = game.GetType("SeaPower.UnitFormation", true);
        Check(Enum.GetNames(formation.GetNestedType("ControlMode")).SequenceEqual(new[] { "Local", "FollowLeader", "Synchronized" }), "the three control modes, in the order the button takes them");
        Check(Enum.GetNames(game.GetType("SeaPower.ObjectBase", true).GetNestedType("WeaponStatus")).SequenceEqual(new[] { "Tight", "Free", "Hold" }), "the three weapon states, by their numbers");
        Same(Convert.ToInt32(Enum.Parse(game.GetType("SeaPower.Order", true).GetNestedType("Type"), "ReturnToBase")), 4, "the order to return to base, by its number");
        var main = game.GetType("SeapowerUI.ViewModels.MainGameViewModel", true);
        var update = main.GetMethod("OnUpdate", All, null, Type.EmptyTypes, null);
        Check(update != null && !update.IsStatic && update.ReturnType == typeof(void), "the update MNO follows");
        var hook = ui.GetType("Sest.UiFixes.FormationBoard", true).GetMethod("AfterUpdate", All);
        Check(hook.IsStatic && hook.GetParameters().Single().Name == "__instance" && hook.GetParameters()[0].ParameterType == main, "and the hook on it");
        // The limit is lifted on MaxWidth; the edge drag gives the window its Width.
        var window = game.GetType("SeapowerUI.Window", true);
        Check(window.GetProperty("MaxWidth").CanWrite && window.GetProperty("Width").PropertyType == typeof(float), "the width and its limit");
        Same(game.GetType("SeaPower.UI_Parameters", true).GetProperty("FM_WindowMaxSizeX", All)?.PropertyType, typeof(float), "the game's own limit for this window");
        Check(game.GetType("SeapowerUI.FormationManagerView", true).BaseType.FullName == "Noesis.UserControl", "the game's contents are held by a user control");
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
            Settings(); Width(); Follows(); Drops(); Text(); Tools(); Layouts();
            var ui = Assembly.LoadFrom(args[1]);
            Controls(ui, Assembly.LoadFrom(Path.Combine(args[0], "Noesis.NoesisGUI.dll")));
            References(args[1], args[0]);
            Game(ui, Assembly.LoadFrom(Path.Combine(args[0], "Seapower-Scripts.dll")));
            Console.WriteLine("MNO Formation Manager layout: " + checks + " checks passed (rules, control texts and game bindings; the window itself is not drawn).");
            return 0;
        }
        catch (Exception error)
        {
            while (error is TargetInvocationException && error.InnerException != null) error = error.InnerException;
            Console.WriteLine("FAILED after " + checks + " checks: " + error); return 1;
        }
    }
}
