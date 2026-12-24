using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace Sest.RuntimeFixes;

// The mission editor for today's world (owner, 19 Dec 2026: "when I come into
// the mission editor, I want to see all of these bases, locations, strategic
// points across the globe, not just nicely shown in Europe. And the default
// time is modern day"). Two settings in [Runtime], both on by default.
//
// EditorModernDate. The game starts every new mission on 26 June 1985, 10:00
// (the first value of SeapowerUI.ViewModels.DateTimeViewModel.DateTimeUsed) and lists the years
// its language file names (1947 to 1991 as it ships). Before the editor sets
// its date boxes up (prefix on MissionEditorViewModel.SetupDateTime), the
// mission's default is changed to the PC's date today at the game's 10:00, or
// to the day the setting names, so the editor builds its year, month and day
// boxes from it exactly as it does from 1985. Only the game's own default is
// replaced: a mission you open is read after this and keeps its own date
// (MissionEditorModel.ReadFromFile), and a start another mod chose stays.
// The year list is run on past today (postfix on DateTimeViewModel.SetupYears;
// EditorDefaultsRules.MoreYears), for the mission's date and for every
// date condition.
//
// EditorWorldPlaces. The editor's map draws the places of its city lists
// (MissionEditorViewModel.LoadCityData), and a new mission lists two: the
// British Isles and "cities" (mostly Europe and the Middle East). The game
// ships eight more that the editor never shows (the Middle East, Oceania, the
// western Soviet Union, three US coasts, Asia's ports, the Soviet Far East).
// The prefix on LoadCityData adds, after the
// mission's own lists: every list of places in the game's campaigns folder
// (found by what the file holds, EditorDefaultsRules.IsPlaceList, so a list
// a game update adds is shown without a change here), and MNO's own lists in
// plugins/editor-places beside this plugin (the naval and air bases of the
// world campaigns, their key cities, the straits and other strategic points;
// any list a player drops there). They are drawn by the game's own loader, with its markers.
// Only the map changes: the lists a mission records (its Background Data)
// stay the game's, so a mission made here opens without MNO.
//
// Every game member is found by name and shape; one missing leaves that
// setting off with one log line and the editor as the game ships it.
internal static class EditorDefaults
{
    internal const string HarmonyId = "io.github.sest-hobby.editor-defaults";
    internal const string PlacesFolder = "editor-places";
    internal const string GameLists = "game";
    private const long MaxListBytes = 2 * 1024 * 1024;

    internal static MethodInfo SetupDateTime, SetupYears, LoadCityData;
    private static PropertyInfo dateTimeMission, years;
    private static FieldInfo dateTimeUsed;

    // The lists the mission itself named in the last load of the editor's
    // places, before more were added to them (by EditorDefaultsRules.Key);
    // null until then. EditorPlaceZoom tells the mission's own places from
    // the added ones by it.
    internal static HashSet<string> MissionLists;

    private static string dateOption, placesFolder;
    private static HashSet<string> wanted;
    private static string[] more;
    private static bool dateLogged, dateFailed, yearsFailed, placesLogged, placesFailed;

    internal static void Start(Assembly gameAssembly, string date, string places, string packFolder)
    {
        StartDate(gameAssembly, date);
        StartPlaces(gameAssembly, places, packFolder);
    }

    private static void StartDate(Assembly gameAssembly, string option)
    {
        DateTime start;
        string note;
        if (!EditorDefaultsRules.StartDate(option, DateTime.Now, out start, out note))
        {
            Api.Log("mission editor date off (" + (note ?? "EditorModernDate=0") + "): new missions start in 1985, as the game ships");
            return;
        }
        try
        {
            BindDate(gameAssembly);
            dateOption = option;
            Api.Hooks(SetupDateTime, typeof(EditorDefaults), "NewMissionDate", null, HarmonyId);
            Api.Hooks(SetupYears, typeof(EditorDefaults), null, "YearsListed", HarmonyId);
            Api.Log("mission editor date installed: a new mission starts on " + start.ToString("d MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture)
                + " at 10:00 (the game: 26 June 1985), years listed through " + EditorDefaultsRules.Through(DateTime.Now.Year, start.Year)
                + "; a mission you open keeps its own date");
        }
        catch (Exception error)
        {
            Api.LogFailure("mission editor date not installed; new missions start in 1985, as the game ships", error);
        }
    }

    private static void StartPlaces(Assembly gameAssembly, string option, string packFolder)
    {
        bool on;
        wanted = EditorDefaultsRules.Wanted(option, out on);
        if (!on)
        {
            Api.Log("mission editor world places off (EditorWorldPlaces=0): the editor's map shows the mission's own city lists, as the game ships");
            return;
        }
        try
        {
            BindPlaces(gameAssembly);
            placesFolder = Path.Combine(Path.Combine(packFolder, "plugins"), PlacesFolder);
            Api.Hooks(LoadCityData, typeof(EditorDefaults), "MorePlaces", null, HarmonyId);
            Api.Log("mission editor world places installed: the editor's map also shows the game's other lists of places and MNO's lists in plugins/"
                + PlacesFolder + " (the lists a mission records stay the game's)");
        }
        catch (Exception error)
        {
            Api.LogFailure("mission editor world places not installed; the editor's map shows the mission's own city lists, as the game ships", error);
        }
    }

    // Every game member of the date setting, by name and shape; throws on
    // the first one missing.
    internal static void BindDate(Assembly gameAssembly)
    {
        Type editor = Api.Type(gameAssembly, "SeapowerUI.ViewModels.MissionEditorViewModel");
        Type date = Api.Type(gameAssembly, "SeapowerUI.ViewModels.DateTimeViewModel");
        SetupDateTime = Api.Method(editor, "SetupDateTime", typeof(void));
        if (SetupDateTime.IsStatic) throw new MissingMethodException(editor.FullName, "SetupDateTime (instance)");
        dateTimeMission = editor.GetProperty("DateTimeMission", Api.All);
        MethodInfo getter = dateTimeMission?.GetGetMethod(true);
        if (getter == null || getter.IsStatic || dateTimeMission.PropertyType != date) throw new MissingMemberException(editor.FullName, "DateTimeMission");
        // Where DateTimeUsed is kept: its own field since Build 261130, the
        // property's compiler-made field before (the 19 Nov 2026 image).
        dateTimeUsed = date.GetField("_dateTimeUsed", Api.All) ?? date.GetField("<DateTimeUsed>k__BackingField", Api.All);
        if (dateTimeUsed == null || dateTimeUsed.IsStatic || dateTimeUsed.FieldType != typeof(DateTime)) throw new MissingFieldException(date.FullName, "_dateTimeUsed");
        SetupYears = Api.Method(date, "SetupYears", typeof(void));
        if (SetupYears.IsStatic) throw new MissingMethodException(date.FullName, "SetupYears (instance)");
        years = date.GetProperty("Years", Api.All);
        getter = years?.GetGetMethod(true);
        if (getter == null || getter.IsStatic || !typeof(IList).IsAssignableFrom(years.PropertyType)) throw new MissingMemberException(date.FullName, "Years");
    }

    internal static void BindPlaces(Assembly gameAssembly)
    {
        Type editor = Api.Type(gameAssembly, "SeapowerUI.ViewModels.MissionEditorViewModel");
        LoadCityData = Api.Method(editor, "LoadCityData", typeof(void), typeof(string[]));
        if (LoadCityData.IsStatic) throw new MissingMethodException(editor.FullName, "LoadCityData (instance)");
    }

    // Prefix on MissionEditorViewModel.SetupDateTime: the editor is about to
    // build its date boxes from the mission's default date.
    public static void NewMissionDate(object __instance)
    {
        try
        {
            DateTime start;
            string note;
            if (!EditorDefaultsRules.StartDate(dateOption, DateTime.Now, out start, out note)) return;
            if (!SetDefault(dateTimeMission.GetValue(__instance, null), start)) return;
            if (dateLogged) return;
            dateLogged = true;
            Api.Log("mission editor: this new mission starts on " + start.ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture));
        }
        catch (Exception error)
        {
            if (dateFailed) return;
            dateFailed = true;
            Api.LogFailure("mission editor date left as the game sets it", error);
        }
    }

    // Replaces the game's own default on a DateTimeViewModel that has not
    // been set up yet. False when it holds anything else.
    internal static bool SetDefault(object dateTime, DateTime start)
    {
        if (dateTime == null || (DateTime)dateTimeUsed.GetValue(dateTime) != EditorDefaultsRules.GameDefault) return false;
        dateTimeUsed.SetValue(dateTime, start);
        return true;
    }

    // Postfix on DateTimeViewModel.SetupYears: the game has just listed its
    // years on this date (the mission's, or a date condition's).
    public static void YearsListed(object __instance)
    {
        try
        {
            AddYears(__instance, DateTime.Now.Year);
        }
        catch (Exception error)
        {
            if (yearsFailed) return;
            yearsFailed = true;
            Api.LogFailure("mission editor year list left as the game sets it", error);
        }
    }

    internal static int AddYears(object dateTime, int thisYear)
    {
        IList list = years.GetValue(dateTime, null) as IList;
        if (list == null) return 0;
        int startYear = ((DateTime)dateTimeUsed.GetValue(dateTime)).Year;
        int[] add = EditorDefaultsRules.MoreYears(list, EditorDefaultsRules.Through(thisYear, startYear));
        foreach (int year in add) list.Add(year);
        return add.Length;
    }

    // Prefix on MissionEditorViewModel.LoadCityData(string[]): the names of
    // the lists the editor is about to draw, under StreamingAssets/original.
    public static void MorePlaces(ref string[] __0)
    {
        try
        {
            var own = new HashSet<string>(StringComparer.Ordinal);
            if (__0 != null)
                foreach (string reference in __0) own.Add(EditorDefaultsRules.Key(reference));
            MissionLists = own;
            if (more == null) more = Find(Path.Combine(Application.streamingAssetsPath, "original"), placesFolder, wanted, Api.Log);
            int before = __0 == null ? 0 : __0.Length;
            __0 = EditorDefaultsRules.Extend(__0, more);
            if (placesLogged) return;
            placesLogged = true;
            Api.Log("mission editor map: " + before + " city lists from the mission, " + (__0.Length - before) + " more shown");
        }
        catch (Exception error)
        {
            if (placesFailed) return;
            placesFailed = true;
            Api.LogFailure("mission editor map left with the mission's own city lists", error);
        }
    }

    // The lists to add, as the editor's loader names them: the game's lists
    // of places under <original>/campaigns, then MNO's under ownFolder.
    // Reads each candidate once; says what it found in one line.
    internal static string[] Find(string original, string ownFolder, HashSet<string> only, Action<string> log)
    {
        var found = new List<string>();
        var game = new List<string>();
        var own = new List<string>();
        var unread = new List<string>();
        var away = new List<string>();
        string campaigns = Path.Combine(original, "campaigns");
        if (EditorDefaultsRules.Wants(only, GameLists) && Directory.Exists(campaigns))
            foreach (string file in Sorted(campaigns))
            {
                if (!IsPlaceList(file, null)) continue;
                found.Add("\\campaigns\\" + Path.GetFileName(file));
                game.Add(Path.GetFileNameWithoutExtension(file));
            }
        if (ownFolder != null && Directory.Exists(ownFolder))
            foreach (string file in Sorted(ownFolder))
            {
                string name = Path.GetFileNameWithoutExtension(file);
                if (string.Equals(name, GameLists, StringComparison.OrdinalIgnoreCase) || !EditorDefaultsRules.Wants(only, name)) continue;
                if (!IsPlaceList(file, unread)) continue;
                string reference = EditorDefaultsRules.Relative(original, file);
                if (reference == null)
                {
                    away.Add(name);
                    continue;
                }
                found.Add(reference);
                own.Add(name);
            }
        log("mission editor map: the game's lists of places: " + Names(game) + "; MNO's: " + Names(own)
            + (unread.Count > 0 ? "; not a list of places (each place needs Location and Nation, and only a city list's keys): " + Names(unread) : string.Empty)
            + (away.Count > 0 ? "; not shown because MNO is on another drive than the game: " + Names(away) : string.Empty));
        return found.ToArray();
    }

    private static string[] Sorted(string folder)
    {
        string[] files = Directory.GetFiles(folder, "*.ini");
        Array.Sort(files, StringComparer.OrdinalIgnoreCase);
        return files;
    }

    private static bool IsPlaceList(string file, List<string> unread)
    {
        try
        {
            if (new FileInfo(file).Length <= MaxListBytes && EditorDefaultsRules.IsPlaceList(File.ReadAllLines(file))) return true;
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        if (unread != null) unread.Add(Path.GetFileNameWithoutExtension(file));
        return false;
    }

    private static string Names(List<string> names)
    {
        return names.Count == 0 ? "none" : names.Count + " (" + string.Join(", ", names.ToArray()) + ")";
    }
}
