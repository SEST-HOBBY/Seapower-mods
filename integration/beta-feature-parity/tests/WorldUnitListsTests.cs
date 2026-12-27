using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Remoting.Messaging;
using System.Runtime.Remoting.Proxies;

// The unit lists of GCO (WorldUnitLists), hooked on the real
// DynamicCampaignMod.dll with the shipped GCO campaign, no Unity:
// 1. A unit without its author's date gets the table's year, another keeps its own.
// 2. DCM's own start page lists: every heading both ways, the groups kept, a
//    unit without a year last, and DCM's order in other campaigns.
// 3. DCM's own Shipyard sorted by year: what may be ordered stays first, and
//    its own five sorts are DCM's.
// Unit types and prices are a stand-in's. The headings themselves (the mouse,
// the arrow) are only seen in the game.
// Usage: WorldUnitListsTests <flat refs> <SEST.RuntimeFixes.dll> <DynamicCampaignMod.dll> <campaign.json>
static class WorldUnitListsTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static Assembly dcm, rt;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception(why); }
    static Type T(string name) => dcm.GetType("DynamicCampaignMod." + name, true);
    static Type R(string name) => rt.GetType("Sest.RuntimeFixes." + name, true);
    static MemberInfo Member(Type type, string name)
    {
        for (Type t = type; t != null; t = t.BaseType)
            if (((MemberInfo)t.GetField(name, All) ?? t.GetProperty(name, All)) is MemberInfo m) return m;
        throw new MissingMemberException(type.FullName, name);
    }
    static object Get(object value, string name) => Member(value.GetType(), name) is FieldInfo f ? f.GetValue(value) : ((PropertyInfo)Member(value.GetType(), name)).GetValue(value, null);
    static void Set(object value, string name, object to) { if (Member(value.GetType(), name) is FieldInfo f) f.SetValue(value, to); else ((PropertyInfo)Member(value.GetType(), name)).SetValue(value, to, null); }
    static object New(Type t, params object[] args) => args.Length == 0 ? Activator.CreateInstance(t, true) : Activator.CreateInstance(t, All, null, args, null);
    static object Call(object on, string method, params object[] args)
    {
        var type = on as Type ?? on.GetType();
        var m = type.GetMethods(All).Single(x => x.Name == method && x.GetParameters().Length == args.Length &&
            x.GetParameters().Zip(args, (p, a) => a == null ? !p.ParameterType.IsValueType : p.ParameterType.IsInstanceOfType(a) || p.ParameterType.IsByRef).All(ok => ok));
        try { return m.Invoke(on is Type ? null : on, args); }
        catch (TargetInvocationException ex) { throw new Exception(method + ": " + ex.InnerException, ex.InnerException); }
    }
    static List<object> Rows(object list) => ((IEnumerable)list).Cast<object>().ToList();

    // Answers DCM's questions about units: a price of its own for each, no pictures.
    sealed class Units : RealProxy
    {
        readonly Dictionary<string, object> made = new Dictionary<string, object>();
        internal Units(string type) : base(T(type)) { }
        internal static int Price(string unit) => 100 + unit.Sum(c => c) % 97 * 10;
        public override IMessage Invoke(IMessage message)
        {
            var call = (IMethodCallMessage)message;
            var method = (MethodInfo)call.MethodBase;
            string unit = call.InArgs.Length > 0 ? call.InArgs[0] as string ?? "" : "", key = method.Name + "|" + unit;
            if (!made.TryGetValue(key, out object value))
            {
                switch (method.Name)
                {
                    case "Ship":
                        value = New(T("Core.Data.ShipSpec"));
                        Set(value, "IniName", unit); Set(value, "FuelT", 1000.0); Set(value, "EnduranceNm", 6000.0); Set(value, "Value", (double)Price(unit)); Set(value, "IsMobile", true); Set(value, "TypeAbbr", unit.Length % 2 == 0 ? "DDG" : "FFG");
                        ((Dictionary<string, int>)Get(value, "Ammo"))["gun"] = 100;
                        break;
                    case "Aircraft": value = New(T("Core.Data.AircraftSpec")); Set(value, "IniName", unit); Set(value, "DisplayName", unit); Set(value, "CostValue", Price(unit) / 10.0); break;
                    case "Weapon": value = New(T("Core.Data.WeaponSpec")); Set(value, "Key", unit); break;
                    case "DisplayName": case "AmmoName": value = unit; break;
                    case "ShipSpeedKnots": value = 20.0; break;
                    case "IsSubmarine": value = new[] { "_ssn", "_ssk", "_ss_", "ssb", "ssg" }.Any(unit.Contains); break;
                    case "ServiceYear": value = Year(unit); break;
                    case "TypeOf": value = (unit.Length % 2 == 0 ? "DDG" : "FFG", "", unit); break;
                    case "Equals": value = false; break;
                    case "GetHashCode": value = 1; break;
                    default: value = method.ReturnType.IsValueType && method.ReturnType != typeof(void) ? Activator.CreateInstance(method.ReturnType) : null; break;
                }
                made[key] = value;
            }
            return new ReturnMessage(value, null, 0, call.LogicalCallContext, call);
        }
    }

    // DCM's own ServiceYear with the hook on it (outside the game it finds no author's date).
    static int Year(string unit) => (int)Call(T("Game.Units.UnitCatalog"), "ServiceYear", unit);

    static bool Nothing() => false;
    static bool Folder(ref string __result) { __result = Path.GetTempPath(); return false; }
    static bool World(ref bool __result) { __result = true; return false; }

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        Assembly.LoadFrom(Path.Combine(refs, "Seapower-Scripts.dll"));
        rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        dcm = Assembly.LoadFrom(Path.GetFullPath(args[2]));
        Run(Path.GetFullPath(args[3]));
    }

    static void Run(string file)
    {
        var lists = R("WorldUnitLists");
        var table = (Dictionary<string, int>)R("UnitYearsTable").GetField("Since", All).GetValue(null);
        var stand = new HarmonyLib.Harmony("test.stand-ins");
        void Stub(MethodBase m, string with) => stand.Patch(m, new HarmonyLib.HarmonyMethod(typeof(WorldUnitListsTests).GetMethod(with, All)));
        // No Noesis here: DCM's brushes are made without it.
        Stub(typeof(Noesis.SolidColorBrush).GetConstructor(new[] { typeof(Noesis.Color) }), "Nothing");
        foreach (string folder in new[] { "streamingAssetsPath", "persistentDataPath" }) Stub(typeof(UnityEngine.Application).GetProperty(folder).GetGetMethod(), "Folder");
        if (dcm.GetType("DynamicCampaignMod.UI.Kit.ModColours", false)?.GetMethod("Paint", All) is MethodInfo paint) Stub(paint, "Nothing");
        bool Off(string flag) => (bool)lists.GetField(flag, All).GetValue(null);

        // ---- years
        string dated = table.Keys.OrderBy(k => k, StringComparer.Ordinal).First();
        Check(Year(dated) == 0, "outside the game nobody has a date");
        Check((int)Call(lists, "YearOf", dated) == 0, "WorldUnitLists=0: no years of ours");
        lists.GetField("on", All).SetValue(null, true);
        Check((int)Call(lists, "YearOf", dated) == table[dated], "a missing year comes from the table");
        Call(lists, "HookYears", dcm);
        Check(table.All(t => Year(t.Key) == t.Value), "DCM's own question is answered from the table");
        Check(Year("no_such_unit") == 0 && (int)Call(lists, "YearOf", new object[] { null }) == 0, "an unknown unit has no year");
        var own = new object[] { dated, 1901 };
        lists.GetMethod("AfterServiceYear", All).Invoke(null, own);
        Check((int)own[1] == 1901, "an author's own year counts");

        object definition = Call(T("Core.Data.CampaignDefinition"), "Load", file);
        object catalog = new Units("Core.Data.IUnitCatalog").GetTransparentProxy();

        // ---- the order itself
        var order = lists.GetMethod("Order", All);
        string Sorted(bool up, params object[] keys) => string.Join(" ", ((IEnumerable)order.Invoke(null, new object[] { keys.Select((k, i) => (object)(k, i)).ToList(), (Func<object, object>)(r => (((object, int))r).Item1), up })).Cast<object>().Select(r => (((object, int))r).Item2));
        Check(Sorted(true, 1990, null, 1974, 1990) == "2 0 3 1" && Sorted(false, 1990, null, 1974, 1990) == "0 3 2 1", "equal years keep their order and no year is last, either way");
        Check(Sorted(true, "b", "C", "a") == "2 0 1", "names without regard to capitals");

        // ---- the start page
        var start = lists.GetMethod("BindStart", All);
        if (!(bool)start.Invoke(null, new object[] { dcm, null })) Console.WriteLine("  this Dynamic Campaign Mod has the one-page start screen: no list there to sort");
        else StartPage(lists, definition, catalog, Stub, Off);

        // ---- the Shipyard
        Shipyard(lists, definition, catalog, Stub, Off);
        Console.WriteLine("GCO unit lists: " + checks + " checks passed (" + table.Count + " years filled in, the start page's four headings and the Shipyard's year, on Dynamic Campaign Mod's own lists); no Unity, no PC gameplay claim.");
    }

    static void StartPage(Type lists, object definition, object catalog, Action<MethodBase, string> stub, Func<string, bool> off)
    {
        var pageType = T("UI.Start.ShipsPage");
        Call(lists, "HookTab");
        stub(pageType.GetMethod("ShowUnit", All), "Nothing");
        object asking = typeof(WorldUnitListsTests).GetMethod("Asking", All).MakeGenericMethod(T("Core.Data.IUnitCatalog")).Invoke(null, new[] { catalog });
        object game = new Units("UI.Start.IShipsPageGame").GetTransparentProxy();
        object page = pageType.GetConstructors(All).Single(c => !c.IsStatic).Invoke(new[] { asking, definition, game });
        var column = lists.GetNestedType("Column", All);
        List<object> Groups() => Rows(Get(page, "TypeGroups"));
        List<string> Names() => Groups().SelectMany(g => Rows(Get(g, "Items"))).Select(r => (string)Get(r, "Name")).ToList();
        void Choose(string by) => Call(lists, "Choose", page, Enum.Parse(column, by));
        string State() => lists.GetField("By", All).GetValue(null) + " " + lists.GetField("Up", All).GetValue(null);

        var starts = Rows(Get(Get(definition, "careerStarts"), "starts"));
        int seen = 0;
        foreach (string kind in new[] { "Tf", "Air" })
        {
            object chosen = starts.First(s => Get(s, "kind")?.ToString() == kind && ((List<string>)Get(s, "nations")).Contains("US"));
            pageType.GetField("_start", All).SetValue(page, chosen);
            pageType.GetField("_nation", All).SetValue(page, "US");
            Call(page, "FillRows");
            var rows = Rows(Get(page, "_rows"));
            seen += rows.Count;
            Check(rows.Count > 20, kind + ": the page lists the navy's units (" + rows.Count + ")");
            Check(kind != "Air" || rows.Count(r => (string)Get(r, "Year") != "") > 0, "aircraft have years");
            // Two without a year, two with the same one.
            foreach (var (row, i) in rows.Take(4).Select((r, i) => (r, i))) Set(row, "Year", i < 2 ? "" : "1985");
            string tab = (string)Get(Rows(Get(page, "RosterTabs"))[0], "Id");
            Call(page, "ChooseTab", tab);
            Check(State() == "Price True" && !off("startOff"), "DCM's order to begin with");
            var plain = Names(); var groups = Groups().Select(g => (string)Get(g, "Name")).ToList();
            var folded = Groups()[0];
            Set(folded, "Expanded", false);
            Func<object, object> key = null;
            void Right(string what)
            {
                Check(!off("startOff"), what + ": still running");
                Check(Groups().Select(g => (string)Get(g, "Name")).SequenceEqual(groups) && Names().OrderBy(n => n, StringComparer.Ordinal).SequenceEqual(plain.OrderBy(n => n, StringComparer.Ordinal)), what + ": the same groups and units");
                bool up = (bool)lists.GetField("Up", All).GetValue(null);
                foreach (object g in Groups())
                {
                    var keys = Rows(Get(g, "Items")).Select(key).ToList();
                    Check(keys.SkipWhile(k => k != null).All(k => k == null), what + ": no year stands last");
                    var known = keys.Where(k => k != null).ToList();
                    for (int i = 1; i < known.Count; i++)
                    {
                        int c = known[i] is string s ? string.Compare((string)known[i - 1], s, StringComparison.OrdinalIgnoreCase) : ((int)known[i - 1]).CompareTo((int)known[i]);
                        Check(up ? c <= 0 : c >= 0, what + ": " + known[i - 1] + " before " + known[i]);
                    }
                }
            }
            key = r => (string)Get(r, "Year") is string y && y != "" ? int.Parse(y) : (object)null;
            Choose("Year"); Check(State() == "Year True", "a first click: oldest first"); Right(kind + " by year");
            Check(ReferenceEquals(Groups()[0], folded) && !(bool)Get(folded, "Expanded"), "a folded group stays folded");
            Choose("Year"); Check(State() == "Year False", "a second click: newest first"); Right(kind + " by year, newest first");
            Call(page, "ChooseTab", tab); Right(kind + " after the tab is opened again");
            key = r => Get(r, "Name");
            Choose("Class"); Check(State() == "Class True", "another heading starts from its beginning"); Right(kind + " by name");
            Choose("Class"); Right(kind + " by name, backwards");
            key = r => Get(r, "Price");
            Choose("Price"); Right(kind + " by price"); Check(Names().SequenceEqual(plain), "back to DCM's own order");
            Choose("Price"); Right(kind + " by price, dearest first"); Check(!Names().SequenceEqual(plain), kind + ": which is another one, " + string.Join(" ", rows.Select(key).Distinct().Take(9)));
            if (kind == "Tf")
            {
                foreach (var (row, i) in rows.Select((r, i) => (r, i))) Set(row, "EmptyText", i % 3 == 0 ? "" : (1000 - 7 * i).ToString());
                key = r => (string)Get(r, "EmptyText") is string e && e != "" ? int.Parse(e) : Get(r, "Price");
                Choose("Empty"); Check(State() == "Empty True", "EMPTY is a heading for ships"); Right("Ships by empty price");
            }
            else
            {
                lists.GetField("By", All).SetValue(null, Enum.Parse(column, "Empty")); lists.GetField("Up", All).SetValue(null, true);
                Call(page, "ChooseTab", tab); Right("aircraft have no EMPTY heading: by price");
            }
            lists.GetField("By", All).SetValue(null, Enum.Parse(column, "Price")); lists.GetField("Up", All).SetValue(null, true);
        }
        // Another campaign keeps DCM's order.
        string id = (string)Get(definition, "id");
        Set(definition, "id", "north-atlantic-1985");
        string first = (string)Get(Rows(Get(page, "RosterTabs"))[0], "Id");
        Call(page, "ChooseTab", first);
        var theirs = Names();
        lists.GetField("By", All).SetValue(null, Enum.Parse(column, "Class")); lists.GetField("Up", All).SetValue(null, false);
        Call(page, "ChooseTab", first);
        Check(Names().SequenceEqual(theirs), "another campaign keeps its order");
        Set(definition, "id", id);
        Call(page, "ChooseTab", first);
        Check(!Names().SequenceEqual(theirs), "and GCO has the chosen one");
        Console.WriteLine("  start page: " + seen + " rows of the US ships and aircraft sorted by name, year, empty price and price");
    }

    static Func<TUnits> Asking<TUnits>(object value) => () => (TUnits)value;

    static void Shipyard(Type lists, object definition, object catalog, Action<MethodBase, string> stub, Func<string, bool> off)
    {
        lists.GetMethod("BindYard", All).Invoke(null, new object[] { dcm, null });
        Call(lists, "HookList");
        stub(R("WorldOpeningBriefing").GetMethod("IsWorldCampaign", All), "World");
        var yard = R("WorldShipyard");
        Call(yard, "Bind", dcm);
        Call(yard, "Install");
        Check(yard.GetField("fillAsked", All).GetValue(null) != null, "the list of what may be asked for is found");

        object map = Call(T("Core.Geo.Heightmap"), "Made", Get(definition, "bounds"), (Func<double, double, short>)((la, lo) => -2000));
        object nav = T("Core.Geo.NavGrid").GetConstructors(All).First(c => c.GetParameters().Length == 2).Invoke(new[] { map, Get(definition, "bounds") });
        object options = New(T("Core.State.StartOptions"));
        Set(options, "PlayerSideId", "blue"); Set(options, "GroupSeed", 7); Set(options, "NewRules", true); Set(options, "Mode", Enum.Parse(T("Core.State.CampaignMode"), "TheatreCommander"));
        object state = T("Core.Sim.StateFactory").GetMethod("Create", All).Invoke(null, new[] { definition, catalog, options });
        object sim = T("Core.Sim.CampaignSim").GetConstructors(All).First(c => c.GetParameters().Length == 3).Invoke(new[] { state, nav, catalog });
        Check(T("Core.Sim.GameStart").GetMethod("Apply", All).Invoke(null, new[] { sim, options }) == null, "the campaign starts");
        var viewType = T("UI.Strategy.ProcurementViewModel");
        object view = viewType.GetConstructors(All).Single(c => !c.IsStatic).Invoke(new[] { sim, new Units("UI.Strategy.IFleetPictures").GetTransparentProxy(), null });
        // The rest of the window needs the game; the list is what SortOn makes anew.
        var refresh = viewType.GetMethod("Refresh", All, null, Type.EmptyTypes, null);
        stub(refresh, "Nothing");
        var sort = viewType.GetMethod("SortOn", All);
        var by = sort.GetParameters()[0].ParameterType;
        object yards = Get(sim, "Shipyards");
        List<object> Groups() => Rows(Get(view, "Groups"));
        List<object> Units() => Groups().SelectMany(g => Rows(Get(g, "Rows"))).ToList();
        void Sort(int column) { sort.Invoke(view, new[] { Enum.ToObject(by, column) }); Call(view, "BuildCatalogue", state); }
        string UnitOf(object row) => (string)Get(Get(row, "Entry"), "unit");
        int YearOf(object row) => (int)Call(yard, "FirstYear", UnitOf(row));

        object limits = New(T("Core.Sim.ClassLimits").GetNestedType("Tally", All), state, catalog, "blue");
        int rows = 0, years = 0, locked = 0;
        foreach (string tab in new[] { "Ships", "Aircraft", "Ground" })
        {
            viewType.GetField("_tab", All).SetValue(view, Enum.Parse(viewType.GetNestedType("Tab", All), tab));
            Call(view, "BuildCatalogue", state);
            var plain = Units().Select(UnitOf).ToList();
            foreach (bool up in new[] { true, false })
            {
                Sort(5);
                Check(!off("yardOff"), "the Shipyard's part keeps running");
                Check((bool)Get(view, "_ascending") == up, "a second click turns it round");
                Check(new[] { "ClassTag", "CostTag", "BuildTag", "ServiceTag", "EmptyTag" }.All(t => (string)Get(view, t) == ""), "no arrow on DCM's own headings");
                Check(Units().Select(UnitOf).OrderBy(u => u, StringComparer.Ordinal).SequenceEqual(plain.OrderBy(u => u, StringComparer.Ordinal)), tab + ": the same classes");
                foreach (object group in Groups())
                {
                    var list = Rows(Get(group, "Rows"));
                    var open = list.Select(r => (bool)Call(yards, "Unlocked", Get(r, "Entry"))).ToList();
                    Check(open.SkipWhile(o => o).All(o => !o), tab + ": what may be ordered first");
                    locked += open.Count(o => !o);
                    foreach (var part in list.GroupBy(r => (bool)Call(yards, "Unlocked", Get(r, "Entry"))))
                    {
                        var got = part.Select(YearOf).ToList();
                        Check(got.SkipWhile(y => y > 0).All(y => y == 0), tab + ": no year last");
                        got.RemoveAll(y => y == 0);
                        Check(got.SequenceEqual(up ? got.OrderBy(y => y) : got.OrderByDescending(y => y)), tab + ": by year " + string.Join(" ", got));
                    }
                }
            }
            foreach (object row in Units())
            {
                rows++;
                int year = YearOf(row);
                string name = (string)Get(row, "Name");
                if (year > 0) { years++; Check(name.Contains(year.ToString()), name + " names " + year); }
                Call(view, "FillRow", row, limits);
                Check((string)Get(row, "Name") == name, "the year is written once: " + name);
            }
            // DCM's own sorts are DCM's.
            Sort(0);
            Check(Units().Select(UnitOf).SequenceEqual(plain), tab + ": CLASS is DCM's order again");
        }
        Check(rows > 1000 && years > 800 && locked > 0, rows + " classes, " + years + " with a year, " + locked + " not open yet");

        // What a Career commander may ask for: one of DCM's groups of 200 aircraft types, half of them open.
        Sort(0); Sort(5);
        Type askLine = viewType.GetNestedType("AskType", All), request = T("Core.Sim.RequestClass");
        object line = New(askLine), ask = New(T("UI.Strategy.ShipyardGroup"));
        var wanted = (IList)New(typeof(List<>).MakeGenericType(request));
        foreach (object entry in Rows(Get(definition, "catalogue")).Where(e => (bool)Get(e, "aircraft")).GroupBy(e => Get(e, "unit")).Select(g => g.First()).Take(200))
        {
            object c = New(request);
            string unit = (string)Get(entry, "unit");
            Set(c, "Unit", unit); Set(c, "Name", unit); Set(c, "Nation", Get(entry, "nation")); Set(c, "Entry", entry); Set(c, "Aircraft", true); Set(c, "Role", "Fighter"); Set(c, "Open", wanted.Count < 100);
            wanted.Add(c);
        }
        Set(line, "Key", "Aircraft|Fighter"); Set(line, "Title", "Fighter"); Set(line, "Open", 100); Set(line, "Rows", wanted);
        Call(view, "FillAskGroup", ask, line, limits);
        var asked = Rows(Get(ask, "Rows"));
        Check(!off("yardOff") && asked.Count == 200 && asked.Take(100).All(r => (bool)Get(Get(r, "Asked"), "Open")), "what may be asked for stays first");
        foreach (var part in new[] { asked.Take(100), asked.Skip(100) })
        {
            var got = part.Select(r => (int)Call(yard, "FirstYear", (string)Get(Get(r, "Asked"), "Unit"))).ToList();
            Check(got.Count(y => y > 0) > 5 && got.SkipWhile(y => y > 0).All(y => y == 0) && got.Where(y => y > 0).SequenceEqual(got.Where(y => y > 0).OrderBy(y => y)), "and is sorted by year");
            Check(part.Zip(got, (r, y) => y == 0 || ((string)Get(r, "Name")).EndsWith(" \u00b7 " + y) || y > 2028).All(ok => ok), "with the year after the name");
        }

        // An entry another mod adds, as Expanded Ground Forces does with its divisions: it stands on a ship the campaign does not sell as this, and has no year of its own.
        var ships = Rows(Get(definition, "catalogue")).Where(e => !(bool)Get(e, "aircraft") && !(bool)Get(e, "ground") && (int)Call(yard, "FirstYear", (string)Get(e, "unit")) > 0).Take(2).ToList();
        object division = New(T("Core.Data.CatalogueEntry"));
        foreach (string f in new[] { "unit", "side", "nation" }) Set(division, f, Get(ships[0], f));
        string NameOf(object entry) => (string)Get(Call(view, "Row", entry, limits), "Name");
        Check(NameOf(ships[0]).Contains(" \u00b7 ") && !NameOf(division).Contains(" \u00b7 "), "another mod's entry gets no year: " + NameOf(division));
        object AskFor(object entry) { object c = New(request); Set(c, "Unit", Get(entry, "unit")); Set(c, "Name", "division"); Set(c, "Nation", "US"); Set(c, "Entry", entry); return c; }
        Check(!((string)Get(Call(view, "AskRow", AskFor(division), limits), "Name")).Contains(" \u00b7 ") && ((string)Get(Call(view, "AskRow", AskFor(ships[0]), limits), "Name")).Contains(" \u00b7 "), "nor when it is asked for");
        object mixed = New(viewType.GetNestedType("CatalogueType", All));
        var entries = (IList)New(typeof(List<>).MakeGenericType(division.GetType()));
        foreach (object e in new[] { division, ships[0], ships[1] }) entries.Add(e);
        Set(mixed, "Key", "Ships|mixed"); Set(mixed, "Title", "Mixed"); Set(mixed, "Rows", entries); Set(mixed, "Unlocked", 3);
        Call(view, "FillGroup", New(T("UI.Strategy.ShipyardGroup")), mixed, limits);
        Check(!off("yardOff") && ReferenceEquals(entries[2], division), "and stands last by year");
        Console.WriteLine("  Shipyard: " + rows + " classes sorted by year, " + years + " with a year here (authors' own are not read without the game); " + asked.Count + " aircraft types to ask for too");
    }
}
