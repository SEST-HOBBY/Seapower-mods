using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Sest.RuntimeFixes;

// The mission editor's date and world places (EditorDefaults.cs): the rules
// (EditorDefaultsRules: the start date from the setting, the year list, which
// of the game's lists are lists of places, the name the editor's loader needs
// for a list outside the game folder), then the game. Premises read from its
// code: a new mission's date is DateTimeViewModel's own default, 26 June 1985
// 10:00 (in its own field since Build 261130, the property's field before),
// and the editor builds its year, month and day boxes from it; only an
// opened mission is given its file's date; the city loader
// joins StreamingAssets/original with each name and reads it from disk. Then
// the bindings on the assembly given, the default replaced on a real
// DateTimeViewModel, its year list extended, and the lists found in a game
// folder laid out as the game's. Args: flat references, candidate
// SEST.RuntimeFixes.dll, the game's campaigns folder as captured, MNO's
// editor-places folder. No Unity: what the editor shows is the PC test's.
static class EditorDefaultsTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception("FAILED: " + why); }

    // The game's lists of places in 0.9.3-261216, by what each file holds.
    static readonly string[] GamePlaceLists =
    {
        "asia_ports", "britishisles_cities", "cities", "middleeast_cities", "oceania_cities", "soviet_cities_west",
        "soviet_ports_east", "us_cities_atlantic", "us_cities_gulf", "us_cities_pacific",
    };

    static void Rules(string campaigns, string own)
    {
        var now = new DateTime(2026, 12, 22, 23, 41, 7);
        DateTime start; string note;
        Check(EditorDefaultsRules.StartDate("1", now, out start, out note) && start == new DateTime(2026, 12, 22, 10, 0, 0) && note == null, "1: today at the game's 10:00");
        Check(EditorDefaultsRules.StartDate("", now, out start, out note) && start == new DateTime(2026, 12, 22, 10, 0, 0), "no value: today");
        Check(EditorDefaultsRules.StartDate(null, now, out start, out note) && start.Year == 2026, "no setting: today");
        Check(!EditorDefaultsRules.StartDate("0", now, out start, out note) && note == null && start == EditorDefaultsRules.GameDefault, "0: the game's 1985, nothing to report");
        Check(EditorDefaultsRules.StartDate(" 2028-06-01 ", now, out start, out note) && start == new DateTime(2028, 6, 1, 10, 0, 0), "a date: that day at 10:00");
        Check(EditorDefaultsRules.StartDate("2028-02-29", now, out start, out note) && start.Day == 29, "a leap day");
        foreach (string bad in new[] { "2028-13-01", "2027-02-29", "today", "01/06/2028", "2", "2028-6-1" })
            Check(!EditorDefaultsRules.StartDate(bad, now, out start, out note) && note != null && note.Contains(bad) && start == EditorDefaultsRules.GameDefault, "not understood, off with the reason: " + bad);
        Check(EditorDefaultsRules.GameDefault == new DateTime(1985, 6, 26, 10, 0, 0), "the game's default");

        Check(EditorDefaultsRules.Through(2026, 2026) == 2040 && EditorDefaultsRules.Through(2026, 1985) == 2040 && EditorDefaultsRules.Through(2026, 2040) == 2050
            && EditorDefaultsRules.Through(2031, 2031) == 2041 && EditorDefaultsRules.Through(2026, 2029) == 2040,
            "the year list runs to 2040, or ten years past the later of today and the start once that is later");
        var shipped = new ArrayList(Enumerable.Range(1947, 45).ToArray());
        int[] more = EditorDefaultsRules.MoreYears(shipped, 2036);
        Check(more.Length == 45 && more[0] == 1992 && more[44] == 2036, "the game's 1947..1991 runs on to 2036");
        var raised = new ArrayList(Enumerable.Range(1947, 85).ToArray());
        more = EditorDefaultsRules.MoreYears(raised, 2036);
        Check(more.SequenceEqual(new[] { 2032, 2033, 2034, 2035, 2036 }), "a list a mod raised to 2031 runs on from there");
        Check(EditorDefaultsRules.MoreYears(raised, 2031).Length == 0 && EditorDefaultsRules.MoreYears(raised, 2000).Length == 0, "a list that reaches is left alone");
        Check(EditorDefaultsRules.MoreYears(new ArrayList { 1947, 1948, 1950 }, 2036).Length == 0, "a list with a gap is another mod's: left alone");
        Check(EditorDefaultsRules.MoreYears(new ArrayList { 1947, "1948" }, 2036).Length == 0 && EditorDefaultsRules.MoreYears(new ArrayList(), 2036).Length == 0
            && EditorDefaultsRules.MoreYears(null, 2036).Length == 0, "no plain run of years: left alone");
        var twice = new ArrayList(Enumerable.Range(1947, 45).ToArray()); twice.AddRange(Enumerable.Range(1947, 45).ToArray());
        Check(EditorDefaultsRules.MoreYears(twice, 2036).Length == 0, "a list the game filled twice is left alone");

        // Which of the game's own lists are lists of places.
        var found = new List<string>();
        foreach (string file in Directory.GetFiles(campaigns, "*.ini").OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
            if (EditorDefaultsRules.IsPlaceList(File.ReadAllLines(file))) found.Add(Path.GetFileNameWithoutExtension(file));
        Check(found.SequenceEqual(GamePlaceLists), "the game's lists of places: " + string.Join(", ", found));
        foreach (string not in new[] { "ports", "airports", "britishisles_ports", "persian_gulf_ports", "sea_points", "sea_links", "map_labels", "patrol_areas", "britishisles_scenery", "air_points" })
            Check(File.Exists(Path.Combine(campaigns, not + ".ini")) && !found.Contains(not), "not a list of places: " + not);
        Check(EditorDefaultsRules.IsPlaceList(new[] { "; Australia", "[Sydney]", "Location=-33.87, 151.2", "Nation=Australia", "", "[Darwin] // north", "location = -12.46, 130.84", "nation=Australia", "ShowAs=Port,Airport" }), "a city list; keys ignore case");
        Check(EditorDefaultsRules.IsPlaceList(new[] { "[-----Europe-----]", "[Hamburg]", "Location=53.55, 9.99", "Nation=Germany", "Ports=Port Hamburg" }), "a heading with no keys is let through, as in the game's cities.ini");
        Check(!EditorDefaultsRules.IsPlaceList(new[] { "[sp_1]", "Location=1,2", "[sp_2]", "Location=3,4" }), "route points have no Nation");
        Check(!EditorDefaultsRules.IsPlaceList(new[] { "[Port Norfolk]", "Location=36.9,-76.3", "Nation=US", "Type=Port", "LandUnit=civ_port" }), "a port definition");
        Check(!EditorDefaultsRules.IsPlaceList(new[] { "[Sydney]", "Nation=Australia" }), "a place with no Location");
        Check(!EditorDefaultsRules.IsPlaceList(new[] { "Location=1,2", "Nation=US" }) && !EditorDefaultsRules.IsPlaceList(new string[0]) && !EditorDefaultsRules.IsPlaceList(new[] { "[Only a heading]" }), "no places");
        Check(EditorDefaultsRules.IsPlaceList(new[] { "[A]", "Location=1,2", "Nation=US", "#Type=Port", "; LandUnit=x", "// Role=Civil" }), "commented keys do not count");

        // MNO's own lists.
        string[] ownFiles = Directory.GetFiles(own, "*.ini");
        Check(ownFiles.Length >= 3, "MNO ships its lists: " + ownFiles.Length);
        foreach (string file in ownFiles)
            Check(EditorDefaultsRules.IsPlaceList(File.ReadAllLines(file)), "MNO's list is a list of places: " + Path.GetFileName(file));
        Check(!ownFiles.Any(f => string.Equals(Path.GetFileNameWithoutExtension(f), "game", StringComparison.OrdinalIgnoreCase)), "no MNO list is called game (the setting's name for the game's lists)");

        Check(EditorDefaultsRules.Key("\\campaigns\\Cities.ini") == "campaigns/cities.ini" && EditorDefaultsRules.Key("/campaigns//cities.ini") == "campaigns/cities.ini"
            && EditorDefaultsRules.Key("campaigns/./x/../cities.ini") == "campaigns/cities.ini", "one spelling per list");
        Check(EditorDefaultsRules.Key("../../a/Bases.ini") == "../../a/bases.ini" && EditorDefaultsRules.Key("../../a/bases.ini") != EditorDefaultsRules.Key("../../a/points.ini")
            && EditorDefaultsRules.Key(null) == "", "a name that starts above the folder keeps its way up");

        bool on;
        Check(EditorDefaultsRules.Wanted("1", out on) == null && on, "1: every list");
        Check(EditorDefaultsRules.Wanted("", out on) == null && on && EditorDefaultsRules.Wanted(null, out on) == null && on, "no value: every list");
        Check(EditorDefaultsRules.Wanted("0", out on) == null && !on, "0: off");
        var some = EditorDefaultsRules.Wanted(" game, Naval-Bases ,,points ", out on);
        Check(on && some.Count == 3 && EditorDefaultsRules.Wants(some, "GAME") && EditorDefaultsRules.Wants(some, "naval-bases") && !EditorDefaultsRules.Wants(some, "air-bases"), "lists by name, case ignored");
        Check(EditorDefaultsRules.Wanted(" , ", out on).Count == 0 && !on, "only commas: off");
        Check(EditorDefaultsRules.Wants(null, "anything"), "every list wanted");

        string[] listed = { "\\campaigns\\britishisles_cities.ini", "\\campaigns\\cities.ini" };
        string[] all = EditorDefaultsRules.Extend(listed, new[] { "\\campaigns\\asia_ports.ini", "/campaigns/Cities.ini", "\\campaigns\\asia_ports.ini", null, "", "../../x/bases.ini" });
        Check(all.SequenceEqual(new[] { "\\campaigns\\britishisles_cities.ini", "\\campaigns\\cities.ini", "\\campaigns\\asia_ports.ini", "../../x/bases.ini" }), "the mission's lists first, each list once: " + string.Join(" | ", all));
        Check(EditorDefaultsRules.Extend(null, new[] { "a.ini" }).SequenceEqual(new[] { "a.ini" }) && EditorDefaultsRules.Extend(listed, new string[0]).SequenceEqual(listed), "no lists, or nothing to add");

        // The name of a list outside the game folder.
        string original = "D:\\SteamLibrary\\steamapps\\common\\Sea Power\\Sea Power_Data\\StreamingAssets\\original";
        string workshop = "D:\\SteamLibrary\\steamapps\\workshop\\content\\1286220\\3849057685\\plugins\\editor-places\\naval-bases.ini";
        string rel = EditorDefaultsRules.Relative(original, workshop);
        Check(rel == "../../../../../workshop/content/1286220/3849057685/plugins/editor-places/naval-bases.ini", "a Workshop mod in the game's Steam library: " + rel);
        Check(EditorDefaultsRules.Relative(original + "\\", workshop.Replace('\\', '/')) == rel && EditorDefaultsRules.Relative("d:/steamlibrary/STEAMAPPS/common/Sea Power/Sea Power_Data/StreamingAssets/original", workshop) == rel,
            "either slash, any case of drive and folders");
        Check(EditorDefaultsRules.Relative(original, "D:\\SteamLibrary\\steamapps\\common\\Sea Power\\Sea Power_Data\\StreamingAssets\\mods\\MNO\\plugins\\editor-places\\points.ini") == "../mods/MNO/plugins/editor-places/points.ini", "a mod folder beside original");
        Check(EditorDefaultsRules.Relative(original, original + "\\campaigns\\cities.ini") == "campaigns/cities.ini", "a file under the folder");
        Check(EditorDefaultsRules.Relative(original, "C:\\Mods\\MNO\\plugins\\editor-places\\points.ini") == null, "another drive: no way there");
        Check(EditorDefaultsRules.Relative("\\\\nas\\games\\Sea Power\\original", "\\\\nas\\games\\mods\\a.ini") == "../../mods/a.ini" && EditorDefaultsRules.Relative("\\\\nas\\games\\x", "\\\\nas\\other\\a.ini") == null, "network shares: the same share only");
        Check(EditorDefaultsRules.Relative("/home/u/game/StreamingAssets/original", "/home/u/workshop/1/plugins/editor-places/a.ini") == "../../../workshop/1/plugins/editor-places/a.ini", "Unix paths");
        Check(EditorDefaultsRules.Relative("original", workshop) == null && EditorDefaultsRules.Relative(original, "plugins/a.ini") == null && EditorDefaultsRules.Relative(null, workshop) == null
            && EditorDefaultsRules.Relative(original, "") == null && EditorDefaultsRules.Relative("C:\\a\\..\\..\\b", "C:\\x.ini") == null, "not absolute: no name");
        // Joined as the loader joins it, the name leads back to the file.
        Check(EditorDefaultsRules.Key(original.Substring(3) + "/" + rel) == EditorDefaultsRules.Key(workshop.Substring(3)), "original + name = the file");
    }

    static MethodDefinition Method(TypeDefinition type, string name, int parameters = -1)
    {
        var found = type.Methods.Where(m => m.Name == name && (parameters < 0 || m.Parameters.Count == parameters)).ToList();
        Check(found.Count == 1, type.Name + "." + name + ": one method, found " + found.Count);
        return found[0];
    }

    static bool Calls(MethodDefinition m, string declaring, string name)
    {
        return m.Body.Instructions.Any(i => (i.OpCode == OpCodes.Call || i.OpCode == OpCodes.Callvirt) && i.Operand is MethodReference r && r.Name == name && r.DeclaringType.Name == declaring);
    }

    static bool Loads(MethodDefinition m, string text) => m.Body.Instructions.Any(i => i.OpCode == OpCodes.Ldstr && (string)i.Operand == text);

    static int? Int(Instruction i)
    {
        if (i.OpCode == OpCodes.Ldc_I4 || i.OpCode == OpCodes.Ldc_I4_S) return Convert.ToInt32(i.Operand);
        string op = i.OpCode.Name;
        if (op.StartsWith("ldc.i4.") && op.Length == 8 && char.IsDigit(op[7])) return op[7] - '0';
        return null;
    }

    // True when the method makes DateTime(1985, 6, 26, 10, 0, 0) and hands it
    // to "then" (a field store or a call) next.
    static bool Makes1985(MethodDefinition m, Func<Instruction, bool> then)
    {
        var il = m.Body.Instructions;
        for (int i = 6; i < il.Count - 1; i++)
        {
            if (il[i].OpCode != OpCodes.Newobj || !(il[i].Operand is MethodReference ctor) || ctor.DeclaringType.FullName != "System.DateTime" || ctor.Parameters.Count != 6) continue;
            var numbers = Enumerable.Range(i - 6, 6).Select(k => Int(il[k])).ToArray();
            if (numbers.SequenceEqual(new int?[] { 1985, 6, 26, 10, 0, 0 }) && then(il[i + 1])) return true;
        }
        return false;
    }

    static void GamePremises(string image)
    {
        var module = ModuleDefinition.ReadModule(image);
        var date = module.GetType("SeapowerUI.ViewModels.DateTimeViewModel");
        var editor = module.GetType("SeapowerUI.ViewModels.MissionEditorViewModel");
        var model = module.GetType("SeaPower.MissionEditorModel");
        var utils = module.GetType("SeaPower.Utils");
        Check(date != null && editor != null && model != null && utils != null, "the editor's types");

        // A new mission's date is the date view model's own default.
        // DateTimeUsed is kept in its own field since Build 261130 and in the
        // property's compiler-made field before; the hook takes either.
        string store = date.Fields.Any(f => f.Name == "_dateTimeUsed") ? "_dateTimeUsed" : "<DateTimeUsed>k__BackingField";
        Check(date.Fields.Single(f => f.Name == store).FieldType.FullName == "System.DateTime" && !date.Fields.Single(f => f.Name == store).IsStatic, "DateTimeUsed is kept in " + store);
        var ctor = date.Methods.Single(m => m.IsConstructor && !m.IsStatic);
        Check(Makes1985(ctor, n => n.OpCode == OpCodes.Stfld && ((FieldReference)n.Operand).Name == store), "DateTimeViewModel starts on 26 June 1985 10:00");
        var used = Method(date, "get_DateTimeUsed");
        Check(used.Body.Instructions.Any(i => i.OpCode == OpCodes.Ldfld && ((FieldReference)i.Operand).Name == store), "DateTimeUsed reads it");
        var setup = Method(date, "Setup", 0);
        Check(new[] { "SetupYears", "SetupMonths", "SetupDays" }.All(n => Calls(setup, "DateTimeViewModel", n)), "Setup builds the year, month and day boxes");
        foreach (string n in new[] { "SetupYears", "SetupMonths", "SetupDays" })
            Check(Calls(Method(date, n, 0), "DateTimeViewModel", "get_DateTimeUsed"), n + " starts from DateTimeUsed");
        var setupYears = Method(date, "SetupYears", 0);
        Check(Loads(setupYears, "FirstYear") && Loads(setupYears, "YearsFromStart") && Calls(setupYears, "ArrayList", "AddRange"), "the year list comes from the language file and is added to Years");
        Check(date.Properties.Single(p => p.Name == "Years").PropertyType.FullName == "System.Collections.ArrayList", "Years is an ArrayList");

        var setupDateTime = Method(editor, "SetupDateTime", 0);
        Check(Calls(setupDateTime, "MissionEditorViewModel", "get_DateTimeMission") && Calls(setupDateTime, "DateTimeViewModel", "Setup"), "SetupDateTime sets the mission's date boxes up");
        var editorCtor = editor.Methods.Single(m => m.IsConstructor && !m.IsStatic && m.Parameters.Count == 0);
        Check(Calls(editorCtor, "MissionEditorViewModel", "SetupDateTime"), "a new editor sets its date up");
        Check(!Calls(editorCtor, "MissionEditorViewModel", "LoadMission") && !Calls(editorCtor, "MissionEditorModel", "ReadFromFile"), "a new editor reads no mission: its date stays the default");
        Check(editor.Methods.Count(m => m.HasBody && Calls(m, "MissionEditorViewModel", "SetupDateTime")) == 1, "nothing else sets the date boxes up");

        // An opened mission takes its file's date after anything done here:
        // through ApplyEnvironmentDateTime since Build 261216, by setting the
        // year, month and day itself before. Where the editor clears the old
        // mission first (Cleanup), it goes back to 1985 there.
        var read = Method(model, "ReadFromFile", 1);
        var readCalls = read.Body.Instructions.Where(i => i.Operand is MethodReference).Select(i => ((MethodReference)i.Operand).Name).ToList();
        int dated = Math.Max(readCalls.IndexOf("ApplyEnvironmentDateTime"), readCalls.IndexOf("set_SelectedYear"));
        Check(dated >= 0 && Loads(read, "Date") && Loads(read, "Time"), "an opened mission takes the date and time of its [Environment]");
        var cleanup = model.Methods.SingleOrDefault(m => m.Name == "Cleanup" && m.Parameters.Count == 0);
        if (cleanup != null && cleanup.Body.Instructions.Any(i => i.Operand is MethodReference r && r.Name == "UpdateDateTimeUsed"))
        {
            Check(Makes1985(cleanup, n => n.Operand is MethodReference r && r.Name == "UpdateDateTimeUsed"), "clearing the old mission resets the date to 1985");
            Check(readCalls.IndexOf("Cleanup") >= 0 && readCalls.IndexOf("Cleanup") < dated, "and the file's date is applied after that");
        }
        Check(Calls(Method(editor, "LoadMission", 2), "MissionEditorModel", "ReadFromFile"), "LoadMission reads the file");

        // The city loader.
        var load = Method(editor, "LoadCityData", 1);
        Check(load.Parameters[0].ParameterType.FullName == "System.String[]" && !load.IsStatic, "LoadCityData(string[]), instance");
        Check(Loads(load, "original") && Calls(load, "Application", "get_streamingAssetsPath"), "under StreamingAssets/original");
        Check(load.Body.Instructions.Any(i => i.Operand is MethodReference r && r.DeclaringType.FullName == "System.IO.Path" && r.Name == "Join" && r.Parameters.Count == 3), "joined with Path.Join, so a name may lead out of the folder");
        var open = load.Body.Instructions.Select(i => i.Operand as MethodReference).Single(r => r != null && r.DeclaringType.Name == "Utils" && r.Name == "openIniFile");
        Check(open.Parameters.Count == 4 && open.Parameters[0].ParameterType.FullName == "System.String", "read by full path: Utils.openIniFile(fullPath, ...)");
        foreach (string key in new[] { "Location", "Nation", "ShowAs" }) Check(Loads(load, key), "a place's " + key);
        Check(Calls(load, "MissionEditorViewModel", "get_Cities"), "into the map's Cities");
        var byPath = utils.Methods.Single(m => m.Name == "openIniFile" && m.Parameters.Count == 4 && m.Parameters[0].Name == "fullPath");
        Check(Calls(byPath, "Utils", "FileExists") && Calls(byPath, "IniHandler", "open"), "openIniFile(fullPath) reads a file that exists on disk");
        Check(editor.Methods.Count(m => m.HasBody && Calls(m, "MissionEditorViewModel", "LoadCityData")) == 2, "called when the editor opens and when the mission's city lists change");
        // The lists a mission records come from BackgroundCityItems, which the hook never touches.
        Check(!Calls(load, "MissionEditorViewModel", "get_BackgroundCityItems"), "the loader only draws: it does not change the mission's lists");

        // Mono inlines methods of up to 20 IL bytes; a hook on one may never run.
        foreach (var m in new[] { setupDateTime, setupYears, load })
            Check(m.Body.CodeSize > 20, m.Name + " is too long to be inlined (" + m.Body.CodeSize + " IL bytes)");
    }

    static void Native(Assembly rt, Assembly game, string campaigns, string own)
    {
        var feature = rt.GetType("Sest.RuntimeFixes.EditorDefaults", true);
        feature.GetMethod("BindDate", All).Invoke(null, new object[] { game });
        feature.GetMethod("BindPlaces", All).Invoke(null, new object[] { game });
        foreach (string name in new[] { "SetupDateTime", "SetupYears", "LoadCityData", "dateTimeMission", "years", "dateTimeUsed" })
            Check(feature.GetField(name, All).GetValue(null) != null, "bound: " + name);
        var editorType = game.GetType("SeapowerUI.ViewModels.MissionEditorViewModel", true);
        var dateType = game.GetType("SeapowerUI.ViewModels.DateTimeViewModel", true);
        Check(((MethodInfo)feature.GetField("SetupDateTime", All).GetValue(null)).DeclaringType == editorType && ((MethodInfo)feature.GetField("LoadCityData", All).GetValue(null)).DeclaringType == editorType
            && ((MethodInfo)feature.GetField("SetupYears", All).GetValue(null)).DeclaringType == dateType, "on the editor and its date");

        // Harmony can fill the hooks' parameters.
        Check(feature.GetMethod("NewMissionDate", All).GetParameters().Select(p => p.Name + ":" + p.ParameterType.Name).SequenceEqual(new[] { "__instance:Object" }), "prefix NewMissionDate(object __instance)");
        Check(feature.GetMethod("YearsListed", All).GetParameters().Select(p => p.Name + ":" + p.ParameterType.Name).SequenceEqual(new[] { "__instance:Object" }), "postfix YearsListed(object __instance)");
        var more = feature.GetMethod("MorePlaces", All).GetParameters();
        Check(more.Length == 1 && more[0].Name == "__0" && more[0].ParameterType == typeof(string[]).MakeByRefType(), "prefix MorePlaces(ref string[] __0): the loader's first argument, whatever its name");
        foreach (string hook in new[] { "NewMissionDate", "YearsListed", "MorePlaces" })
            Check(feature.GetMethod(hook, All).ReturnType == typeof(void) && feature.GetMethod(hook, All).IsStatic, hook + " never stops the game's own method");

        // A real DateTimeViewModel, as the editor makes one.
        object date = Activator.CreateInstance(dateType);
        var field = dateType.GetField("_dateTimeUsed", All) ?? dateType.GetField("<DateTimeUsed>k__BackingField", All);
        Check((DateTime)field.GetValue(date) == EditorDefaultsRules.GameDefault, "a new DateTimeViewModel holds the game's default");
        var setDefault = feature.GetMethod("SetDefault", All);
        var today = new DateTime(2026, 12, 22, 10, 0, 0);
        Check((bool)setDefault.Invoke(null, new object[] { date, today }) && (DateTime)field.GetValue(date) == today, "the default is replaced before the editor sets its boxes up");
        Check((DateTime)dateType.GetProperty("DateTimeUsed").GetValue(date, null) == today, "DateTimeUsed answers with it");
        Check(!(bool)setDefault.Invoke(null, new object[] { date, new DateTime(2030, 1, 1, 10, 0, 0) }) && (DateTime)field.GetValue(date) == today, "a date that is not the game's default stays");
        Check(!(bool)setDefault.Invoke(null, new object[] { null, today }), "no date object: nothing to do");

        var years = (IList)dateType.GetProperty("Years").GetValue(date, null);
        Check(years != null && years.Count == 0, "Years starts empty");
        foreach (int year in Enumerable.Range(1947, 45)) years.Add(year);
        var addYears = feature.GetMethod("AddYears", All);
        Check((int)addYears.Invoke(null, new object[] { date, 2026 }) == 49 && (int)years[years.Count - 1] == 2040 && years.Count == 94, "1947..1991 runs on to 2040");
        Check((int)addYears.Invoke(null, new object[] { date, 2026 }) == 0 && years.Count == 94, "adding again changes nothing");
        object later = Activator.CreateInstance(dateType);
        field.SetValue(later, new DateTime(2040, 3, 1, 10, 0, 0));
        var laterYears = (IList)dateType.GetProperty("Years").GetValue(later, null);
        foreach (int year in Enumerable.Range(1947, 85)) laterYears.Add(year);
        Check((int)addYears.Invoke(null, new object[] { later, 2026 }) == 19 && (int)laterYears[laterYears.Count - 1] == 2050, "a start set in 2040 lists years through 2050");

        // The lists found in a game folder laid out as the game's, with MNO beside it.
        string root = Path.Combine(Path.GetTempPath(), "sest-editor-places-" + Guid.NewGuid().ToString("N"));
        try
        {
            string original = Path.Combine(root, "common", "Sea Power", "Sea Power_Data", "StreamingAssets", "original");
            string mine = Path.Combine(root, "workshop", "content", "1286220", "3849057685", "plugins", "editor-places");
            Directory.CreateDirectory(Path.Combine(original, "campaigns"));
            Directory.CreateDirectory(mine);
            foreach (string file in Directory.GetFiles(campaigns, "*.ini")) File.Copy(file, Path.Combine(original, "campaigns", Path.GetFileName(file)));
            foreach (string file in Directory.GetFiles(own, "*.ini")) File.Copy(file, Path.Combine(mine, Path.GetFileName(file)));
            File.WriteAllLines(Path.Combine(mine, "broken.ini"), new[] { "[Somewhere]", "Location=1,2" });
            File.WriteAllLines(Path.Combine(mine, "game.ini"), new[] { "[Nowhere]", "Location=1,2", "Nation=US" });
            File.WriteAllLines(Path.Combine(mine, "my-places.ini"), new[] { "[Home Port]", "Location=-33.86, 151.23", "Nation=Australia", "ShowAs=Port" });
            var find = feature.GetMethod("Find", All);
            var said = new List<string>();
            Action<string> log = said.Add;
            var all = (string[])find.Invoke(null, new object[] { original, mine, null, log });
            var ownNames = Directory.GetFiles(own, "*.ini").Select(Path.GetFileNameWithoutExtension).Concat(new[] { "my-places" }).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToArray();
            Check(all.Take(GamePlaceLists.Length).SequenceEqual(GamePlaceLists.Select(n => "\\campaigns\\" + n + ".ini")), "the game's lists first, named as its config names them");
            Check(all.Skip(GamePlaceLists.Length).SequenceEqual(ownNames.Select(n => "../../../../../workshop/content/1286220/3849057685/plugins/editor-places/" + n + ".ini")),
                "then MNO's and the player's, by the way there from original: " + string.Join(" | ", all.Skip(GamePlaceLists.Length)));
            foreach (string reference in all)
                Check(File.Exists(Path.Combine(original, reference.TrimStart('\\').Replace('\\', Path.DirectorySeparatorChar))), "the loader's path exists: " + reference);
            Check(said.Count == 1 && said[0].Contains("not a list of places") && said[0].Contains("broken") && !said[0].Contains("another drive"), "one line, naming the file it could not use: " + said[0]);
            string[] shown = EditorDefaultsRules.Extend(new[] { "\\campaigns\\britishisles_cities.ini", "\\campaigns\\cities.ini" }, all);
            Check(shown.Length == all.Length && shown[0] == "\\campaigns\\britishisles_cities.ini" && shown[1] == "\\campaigns\\cities.ini", "a new mission: its two lists stay first, the rest follow, none twice");

            bool on;
            said.Clear();
            var some = (string[])find.Invoke(null, new object[] { original, mine, EditorDefaultsRules.Wanted("points,my-places", out on), log });
            Check(some.Length == 2 && some.All(r => r.StartsWith("../")) && some[0].EndsWith("/my-places.ini") && some[1].EndsWith("/points.ini"), "lists by name: " + string.Join(" | ", some));
            var gameOnly = (string[])find.Invoke(null, new object[] { original, mine, EditorDefaultsRules.Wanted("game", out on), log });
            Check(gameOnly.Length == GamePlaceLists.Length, "game: the game's lists only (a file called game.ini is never read as one)");
            var none = (string[])find.Invoke(null, new object[] { Path.Combine(root, "missing"), Path.Combine(root, "missing too"), null, log });
            Check(none.Length == 0, "no folders: nothing added, nothing thrown");
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        var rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        var game = Assembly.LoadFrom(Path.Combine(refs, "Seapower-Scripts.dll"));
        string campaigns = Path.GetFullPath(args[2]), own = Path.GetFullPath(args[3]);
        Rules(campaigns, own);
        GamePremises(Path.Combine(refs, "Seapower-Scripts.dll"));
        Native(rt, game, campaigns, own);
        string sha;
        using (var h = System.Security.Cryptography.SHA256.Create()) sha = BitConverter.ToString(h.ComputeHash(File.ReadAllBytes(game.Location))).Replace("-", "").ToLowerInvariant();
        Console.WriteLine("Mission editor defaults: " + checks + " checks passed (start date and year list; the game's " + GamePlaceLists.Length + " lists of places told from its other lists; "
            + "names for lists outside the game folder; the 1985 default, the opened-mission reset and the city loader on Seapower-Scripts " + sha.Substring(0, 8)
            + "; a real DateTimeViewModel; lists found in a laid-out game folder); no Unity, no PC gameplay claim.");
    }
}
