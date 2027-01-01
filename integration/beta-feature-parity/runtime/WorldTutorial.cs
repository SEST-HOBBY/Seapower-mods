using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Noesis;
using DelegateCommand = SeaPower.DelegateCommand;

namespace Sest.RuntimeFixes;

// GCO's tutorial (owner, 27 Dec 2026, point 7 of the 1.2.15 list: "A GCO
// tutorial"). Dynamic Campaign Mod 1.0.7 teaches its own campaign with
// "lessons": a card, one step at a time, that opens only the orders the step
// needs while the enemy is held. The engine reads them from campaign.json, so
// GCO's lessons are data too: sest-tutorial.json beside GCO's campaign.json has
// every text, the steps and the few forces they use.
//
// GCO itself stays as it is. A row "Tutorial" on GCO's first start page makes
// a campaign in memory, GCO's own file with that data laid over it, as "Choose
// nations" does (WorldSideChoice.cs), and opens DCM's start window for it. Its
// id is its own, so DCM keeps its saved games apart from every GCO career, and
// Back returns to GCO. After the last lesson DCM wakes the enemy ("Free play")
// and it is a GCO war like any other.
//
// DCM ticks a task when its own windows are opened. Three things of MNO's or
// of the map have no such mark, and get one here, in DCM's own list of marks:
//   window:weather            the WEATHER window is open
//   arctic                    the middle of the map is north of 60 N
//   f11:<tab>                 World Operations shows that tab
// Where one cannot be read, the tasks that wait for it are left out when the
// campaign is made, so no lesson can hang.
//
// Two of DCM's own marks are widened for this campaign:
//   struck       DCM ends a strike lesson when the aircraft are home. Missiles
//                launched from hundreds of miles out are still on their way
//                then, and the card would say that nothing was struck: it waits.
//   coverLane    DCM looks for one lane by name. GCO's lanes run together, and
//                which name a stretch bears changes with every base added: any
//                lane counts.
// Without them the lessons run on DCM's own.
//
// Dynamic Campaign Mod 1.0.7 and later. No file is written; a fault leaves the
// row out and GCO's page as DCM draws it.
internal static class WorldTutorial
{
    private const string HarmonyId = "io.github.sest-hobby.world-tutorial";
    internal const string FileName = "sest-tutorial.json";
    internal const int Format = 1;
    private const double ArcticLatitude = 60;

    private static bool stopped, marks, tipDone;
    private static FieldInfo salvos, salvoBase, taskForces, flights, forceId, forceMission, flightSquadron, missionLane;
    private static MethodInfo strikeDone, coverLaneDone;
    private static FieldInfo campaignId, filePath, pageCampaign, pageSay, modelBack, campaignOf, stateLesson, lessonStep;
    private static ConstructorInfo firstPage;
    private static PropertyInfo plates, plateName, plateLine, plateEnabled, plateCommand, newGame, rowHeight, headMargin, menuInstance, currentWindow;
    private static FieldInfo headMarginValue;
    private static MethodInfo free, setLook, show, fromText, note, noteLessons, isOpen, viewOf, count;
    private static Type plateType;

    internal static void Start(Assembly native)
    {
        try { DcmAttach.When(native, "the GCO tutorial", Install, Stop, onMainThread: true); }
        catch (Exception ex) { Stop(ex); }
    }

    private static void Stop(Exception ex)
    {
        bool first = !stopped;
        stopped = true;
        if (first) Api.LogFailure("GCO tutorial unavailable; Global Command Operations itself is not affected", ex);
    }

    private static void Install(Assembly a)
    {
        if (DcmAttach.Refusal(a, "the GCO tutorial") is string refused) throw new InvalidOperationException(refused);
        if (!Bind(a))
        {
            stopped = true;
            Api.Log("GCO tutorial: needs Dynamic Campaign Mod 1.0.7 or later, not offered on " + DcmAttach.Version(a));
            return;
        }
        Hook();
        Api.Log("GCO tutorial installed: a row on the first page of " + GcoCampaigns.WorldTitle + (marks ? "" : "; the lessons on the weather window, the ice and F11 are left out"));
    }

    internal static void Hook()
    {
        Api.Postfix(firstPage, typeof(WorldTutorial), nameof(AfterFirstPage), HarmonyId);
        Lift();
        Widen(strikeDone, nameof(AfterStrikeDone), "the strike lesson ends when the aircraft are home");
        Widen(coverLaneDone, nameof(AfterCoverLaneDone), "the supply lesson counts one lane only");
        if (!marks) return;
        try { Api.Postfix(noteLessons, typeof(WorldTutorial), nameof(AfterNotes), HarmonyId); }
        catch (Exception ex) { marks = false; Api.LogFailure("GCO tutorial: the lessons on the weather window, the ice and F11 are left out", ex); }
    }

    // ------------------------------------------------ rows of MNO's other features

    private static bool lifted;
    private static readonly List<Action<Page>> rows = new List<Action<Page>>();

    private static void Lift()
    {
        if (lifted) return;
        Api.Hooks(setLook, typeof(WorldTutorial), nameof(BeforeLook), null, HarmonyId);
        lifted = true;
    }

    // GCO's first page, handed to a feature that has a row of its own there.
    internal sealed class Page
    {
        internal object Of;

        internal object Add(int at, string name, string line, Action press)
        {
            var list = (IList)plates.GetValue(Of, null);
            object plate = Activator.CreateInstance(plateType, true);
            plateName.SetValue(plate, name, null);
            plateLine.SetValue(plate, line, null);
            plateEnabled.SetValue(plate, true, null);
            plateCommand.SetValue(plate, new DelegateCommand(_ =>
            {
                try { if ((bool)free.Invoke(Of, null)) press(); }
                catch (Exception ex) { Api.LogFailure("GCO's first page: the row " + name, ex); }
            }), null);
            list.Insert(Math.Min(at, list.Count), plate);
            return plate;
        }

        internal void Say(object plate, string line) => plateLine.SetValue(plate, line, null);
    }

    // With or without the tutorial itself. False: a DCM without that page.
    internal static bool Rows(Assembly a, Action<Page> row)
    {
        if (firstPage == null && !Bind(a)) return false;
        Api.Postfix(firstPage, typeof(WorldTutorial), nameof(AfterFirstPageRows), HarmonyId + ".rows");
        Lift();
        rows.Add(row);
        return true;
    }

    internal static void AfterFirstPageRows(object __instance)
    {
        try
        {
            if (!GcoCampaigns.IsWorld(IdOf(pageCampaign.GetValue(__instance)))) return;
            var page = new Page { Of = __instance };
            foreach (var row in rows) row(page);
        }
        catch (Exception ex) { Api.LogFailure("GCO's first page: a row was left out", ex); }
    }

    private static void Widen(MethodInfo check, string postfix, string without)
    {
        try
        {
            if (check == null) Api.Log("GCO tutorial: a check of Dynamic Campaign Mod's has changed, so " + without);
            else Api.Postfix(check, typeof(WorldTutorial), postfix, HarmonyId);
        }
        catch (Exception ex) { Api.LogFailure("GCO tutorial: " + without, ex); }
    }

    // Every member is checked before anything is patched. False: a DCM without
    // the first page or without lessons (1.0.4 to 1.0.6).
    internal static bool Bind(Assembly a)
    {
        const BindingFlags all = Api.All;
        const string Ui = "DynamicCampaignMod.UI.Start.";
        Type page = a.GetType(Ui + "StartFirstPage", false), lessons = a.GetType("DynamicCampaignMod.Core.Sim.Lessons", false);
        if (page == null || lessons == null || a.GetType("DynamicCampaignMod.Core.Data.LessonsDefinition", false) == null) return false;
        Type look = a.GetType(Ui + "StartFirstLook", true), campaign = a.GetType("DynamicCampaignMod.Core.Data.CampaignDefinition", true),
            state = a.GetType("DynamicCampaignMod.Core.State.CampaignState", true), lesson = a.GetType("DynamicCampaignMod.Core.State.LessonState", true);
        plateType = a.GetType(Ui + "StartPlate", true);
        campaignId = Need(campaign.GetField("id", all), typeof(string), "CampaignDefinition.id");
        filePath = Need(campaign.GetField("FilePath", all), typeof(string), "CampaignDefinition.FilePath");
        campaignOf = Need(state.GetField("Definition", all), campaign, "CampaignState.Definition");
        fromText = campaign.GetMethod("FromText", all);
        if (fromText?.IsStatic != true || fromText.ReturnType != campaign || fromText.GetParameters().Length < 2 || fromText.GetParameters().Skip(2).Any(p => !p.HasDefaultValue) ||
            fromText.GetParameters().Take(2).Any(p => p.ParameterType != typeof(string)))
            throw new MissingMemberException("captured CampaignDefinition.FromText(string json, string path, ...)");
        var made = page.GetConstructors(all).Where(c => !c.IsStatic).ToArray();
        firstPage = made.Length == 1 && made[0].GetParameters().Length > 0 && made[0].GetParameters()[0].ParameterType == campaign ? made[0]
            : throw new MissingMemberException("captured StartFirstPage(CampaignDefinition, ...)");
        pageCampaign = Need(page.GetField("_campaign", all), campaign, "StartFirstPage._campaign");
        pageSay = Need(page.GetField("_say", all), typeof(Action<string>), "StartFirstPage._say");
        plates = Need(page.GetProperty("Plates", all), typeof(List<>).MakeGenericType(plateType), "StartFirstPage.Plates");
        newGame = Need(page.GetProperty("NewGame", all), plateType, "StartFirstPage.NewGame");
        free = Need(page.GetMethod("Free", all, null, Type.EmptyTypes, null), typeof(bool), "StartFirstPage.Free");
        setLook = Need(page.GetProperty("Look", all)?.GetSetMethod(true), typeof(void), "StartFirstPage.set_Look");
        rowHeight = Need(look.GetProperty("RowHeight", all), typeof(float), "StartFirstLook.RowHeight");
        headMargin = Need(look.GetProperty("HeadMargin", all), typeof(Thickness), "StartFirstLook.HeadMargin");
        headMarginValue = Need(look.GetField("<HeadMargin>k__BackingField", all), typeof(Thickness), "StartFirstLook.HeadMargin's value");
        plateName = Need(plateType.GetProperty("Name", all), typeof(string), "StartPlate.Name");
        plateLine = Need(plateType.GetProperty("Line", all), typeof(string), "StartPlate.Line");
        plateEnabled = Need(plateType.GetProperty("Enabled", all), typeof(bool), "StartPlate.Enabled");
        plateCommand = Need(plateType.GetProperty("Command", all), typeof(System.Windows.Input.ICommand), "StartPlate.Command");
        if (new[] { plateName, plateLine, plateEnabled, plateCommand }.Any(p => p.GetSetMethod(true) == null)) throw new MissingMemberException("captured StartPlate's setters");
        show = Need(a.GetType(Ui + "StartScreen", true).GetMethod("Show", all, null, new[] { campaign }, null), typeof(void), "StartScreen.Show");
        modelBack = Need(a.GetType(Ui + "StartScreenViewModel", true).GetField("_back", all), typeof(Action), "StartScreenViewModel._back");

        var menu = Api.FindType("SeapowerUI.ViewModels.MenuSystemViewModel");
        menuInstance = Api.FindType("SeaPower.Singleton`1").MakeGenericType(menu).GetProperty("Instance", all);
        currentWindow = menu.GetProperty("CurrentWindow", all);
        if (menuInstance == null || currentWindow == null) throw new MissingMemberException("captured MenuSystemViewModel.Instance and CurrentWindow");

        // The two marks that are widened: a member missing leaves DCM's own.
        Type step = a.GetType("DynamicCampaignMod.Core.Data.LessonDefinition", true), salvo = a.GetType("DynamicCampaignMod.Core.State.Salvo", false),
            mover = a.GetType("DynamicCampaignMod.Core.State.Mover", false), force = a.GetType("DynamicCampaignMod.Core.State.TaskForce", false),
            flight = a.GetType("DynamicCampaignMod.Core.State.Flight", false), mission = a.GetType("DynamicCampaignMod.Core.State.GroupMission", false);
        salvos = state.GetField("Salvos", all);
        salvoBase = salvo?.GetField("BaseId", all);
        strikeDone = lessons.GetMethod("StrikeDone", all, null, new[] { state, step, typeof(string), typeof(string) }, null);
        if (salvo == null || salvos?.FieldType != typeof(List<>).MakeGenericType(salvo) || salvoBase?.FieldType != typeof(string) || strikeDone?.ReturnType != typeof(bool)) strikeDone = null;
        taskForces = state.GetField("TaskForces", all);
        flights = state.GetField("Flights", all);
        forceId = mover?.GetField("Id", all);
        forceMission = mover?.GetField("Mission", all);
        flightSquadron = flight?.GetField("SquadronId", all);
        missionLane = mission?.GetField("SegmentId", all);
        coverLaneDone = lessons.GetMethod("CoverLaneDone", all, null, new[] { state, step, typeof(string) }, null);
        if (force == null || taskForces?.FieldType != typeof(List<>).MakeGenericType(force) || flight == null || flights?.FieldType != typeof(List<>).MakeGenericType(flight) || forceId?.FieldType != typeof(int) ||
            mission == null || forceMission?.FieldType != mission || flightSquadron?.FieldType != typeof(int) || missionLane?.FieldType != typeof(string) || coverLaneDone?.ReturnType != typeof(bool)) coverLaneDone = null;

        // The marks of our own: without them only the tasks that need them go.
        try
        {
            stateLesson = Need(state.GetField("Lesson", all), lesson, "CampaignState.Lesson");
            lessonStep = Need(lesson.GetField("Step", all), typeof(int), "LessonState.Step");
            note = Need(lessons.GetMethod("Note", all, null, new[] { state, typeof(string) }, null), typeof(bool), "Lessons.Note");
            count = Need(lessons.GetMethod("Count", all, null, new[] { state }, null), typeof(int), "Lessons.Count");
            noteLessons = Need(a.GetType("DynamicCampaignMod.UI.CampaignUI", true).GetMethod("NoteLessons", all, null, new[] { state }, null), typeof(void), "CampaignUI.NoteLessons");
            var windows = a.GetType("DynamicCampaignMod.UI.Kit.WindowService", true);
            isOpen = Need(windows.GetMethod("IsOpen", all, null, new[] { typeof(string) }, null), typeof(bool), "WindowService.IsOpen");
            viewOf = windows.GetMethod("ViewOf", all, null, new[] { typeof(string) }, null);
            marks = true;
        }
        catch (Exception ex) when (ex is MissingMemberException || ex is TypeLoadException)
        {
            marks = false;
            Api.LogFailure("GCO tutorial: the lessons on the weather window, the ice and F11 are left out", ex);
        }
        return true;
    }

    private static MethodInfo Need(MethodInfo m, Type returns, string name) => m?.ReturnType == returns ? m : throw new MissingMemberException("captured " + name);
    private static FieldInfo Need(FieldInfo f, Type type, string name) => f?.FieldType == type ? f : throw new MissingMemberException("captured " + name);
    private static PropertyInfo Need(PropertyInfo p, Type type, string name) => p?.PropertyType == type ? p : throw new MissingMemberException("captured " + name);

    private static string IdOf(object definition) => definition == null ? null : campaignId.GetValue(definition) as string;

    // ------------------------------------------------ the campaign

    internal static string DataFile(string campaignFile) => System.IO.Path.Combine(System.IO.Path.GetDirectoryName(campaignFile) ?? "", FileName);

    private static Dictionary<string, object> Read(string file, string what) =>
        StormSidecar.ParseJson(File.ReadAllText(file)) as Dictionary<string, object> ?? throw new FormatException(what + " is not a JSON object");

    // DCM's campaign: GCO's own file with the tutorial's data laid over it.
    internal static object Make(string campaignFile, bool ownMarks, bool operations)
    {
        var root = Read(campaignFile, "campaign.json");
        Apply(root, Read(DataFile(campaignFile), FileName), ownMarks, operations);
        var args = fromText.GetParameters().Select(p => p.HasDefaultValue ? p.DefaultValue : null).ToArray();
        args[0] = WorldSidesRules.Json(root);
        args[1] = campaignFile;
        try { return fromText.Invoke(null, args); }
        catch (TargetInvocationException ex) { throw ex.InnerException ?? ex; }
    }

    // The data's own keys: "format", "row" (the line on GCO's page),
    // "removeForces" (by name; one GCO no longer has is no fault), "forces"
    // (added). Every other key takes the place of campaign.json's.
    internal static void Apply(Dictionary<string, object> root, Dictionary<string, object> data, bool ownMarks, bool operations)
    {
        if (!(data.TryGetValue("format", out var format) && format is double f && f == Format)) throw new FormatException(FileName + ": \"format\" is not " + Format);
        var forces = (List<object>)root["forces"];
        var gone = new HashSet<string>(List(data, "removeForces").OfType<string>(), StringComparer.Ordinal);
        var added = List(data, "forces");
        gone.UnionWith(added.OfType<Dictionary<string, object>>().Select(x => x["name"] as string));
        forces.RemoveAll(x => x is Dictionary<string, object> row && row.TryGetValue("name", out var n) && n is string s && gone.Contains(s));
        forces.AddRange(added);
        // A patrol route whose force left with it.
        if (root.TryGetValue("patrols", out var p) && p is List<object> patrols)
            patrols.RemoveAll(x => x is Dictionary<string, object> row && row.TryGetValue("force", out var n) && n is string s && gone.Contains(s));
        foreach (var pair in data)
            if (pair.Key != "format" && pair.Key != "row" && pair.Key != "removeForces" && pair.Key != "forces") root[pair.Key] = pair.Value;
        root["id"] = GcoCampaigns.Tutorial;
        // The enemy waits until the last page (DCM's Hold).
        var ai = root.TryGetValue("ai", out var now) && now is Dictionary<string, object> own ? own : new Dictionary<string, object>();
        ai["hold"] = true;
        root["ai"] = ai;
        Trim((Dictionary<string, object>)root["lessons"], ownMarks, operations);
    }

    // The tasks no mark will ever tick, and a step left without tasks.
    private static void Trim(Dictionary<string, object> lessons, bool ownMarks, bool operations)
    {
        bool Never(object task)
        {
            string done = (task as Dictionary<string, object>)?["done"] as string ?? "";
            return !ownMarks && (done.StartsWith("note:window:", StringComparison.Ordinal) || done == "note:arctic") || !(ownMarks && operations) && done.StartsWith("note:f11:", StringComparison.Ordinal);
        }
        var steps = (List<object>)lessons["steps"];
        foreach (var step in steps.Cast<Dictionary<string, object>>().ToList())
        {
            var tasks = (List<object>)step["tasks"];
            if (tasks.RemoveAll(Never) > 0 && tasks.Count == 0) steps.Remove(step);
        }
    }

    private static List<object> List(Dictionary<string, object> row, string key) => row.TryGetValue(key, out var v) && v is List<object> l ? l : new List<object>();

    // ------------------------------------------------ the start pages

    // Postfix on StartFirstPage's constructor, before the window is measured.
    internal static void AfterFirstPage(object __instance)
    {
        if (stopped) return;
        try
        {
            object campaign = pageCampaign.GetValue(__instance);
            string id = IdOf(campaign);
            if (id == GcoCampaigns.Tutorial)
            {
                string line = (((Read(DataFile(filePath.GetValue(campaign) as string), FileName)["lessons"] as Dictionary<string, object>)?["start"] as Dictionary<string, object>)?["sub"]) as string;
                if (!string.IsNullOrEmpty(line)) plateLine.SetValue(newGame.GetValue(__instance, null), line + ".", null);
                return;
            }
            if (!GcoCampaigns.IsWorld(id)) return;
            string file = filePath.GetValue(campaign) as string, data = DataFile(file);
            if (!File.Exists(data)) return;
            var row = Read(data, FileName)["row"] as Dictionary<string, object> ?? throw new FormatException(FileName + ": no \"row\"");
            var list = (IList)plates.GetValue(__instance, null);
            object plate = Activator.CreateInstance(plateType, true);
            plateName.SetValue(plate, row["name"], null);
            plateLine.SetValue(plate, row["line"], null);
            plateEnabled.SetValue(plate, true, null);
            plateCommand.SetValue(plate, new DelegateCommand(_ => Open(__instance, campaign, file)), null);
            // New game, Continue, Load, Tutorial, Briefing.
            list.Insert(Math.Max(0, list.Count - 1), plate);
        }
        catch (Exception ex) { Stop(ex); }
    }

    // Prefix on StartFirstPage.set_Look: the campaign's name stands above four
    // rows; each further one moves it up by one.
    internal static void BeforeLook(object __instance, object __0)
    {
        if (stopped && rows.Count == 0 || __0 == null) return;
        try
        {
            int more = ((IList)plates.GetValue(__instance, null))?.Count - 4 ?? 0;
            if (more <= 0 || !GcoCampaigns.IsWorld(IdOf(pageCampaign.GetValue(__instance)))) return;
            var margin = (Thickness)headMargin.GetValue(__0, null);
            headMarginValue.SetValue(__0, new Thickness(margin.Left, margin.Top, margin.Right, margin.Bottom + more * (float)rowHeight.GetValue(__0, null)));
        }
        catch (Exception ex) { Stop(ex); }
    }

    private static object Window => currentWindow.GetValue(menuInstance.GetValue(null, null), null);

    private static void Open(object page, object gco, string file)
    {
        if (stopped || !(bool)free.Invoke(page, null)) return;
        object made;
        try { made = Make(file, marks, WorldOperations.Installed); }
        catch (Exception ex)
        {
            // DCM's own checks refused it: GCO's page stays as it is.
            Api.LogFailure("GCO tutorial: the campaign was refused", ex);
            ((Action<string>)pageSay.GetValue(page))?.Invoke("The tutorial could not be opened. The reason is in Player.log.");
            return;
        }
        try
        {
            // DCM's own way out frees the window's film and maps and puts the
            // campaign menu back; the tutorial's window is then built on it.
            Leave();
            show.Invoke(null, new[] { made });
            object model = (Window as FrameworkElement)?.DataContext;
            if (model == null || !modelBack.DeclaringType.IsInstanceOfType(model)) return;
            var back = (Action)modelBack.GetValue(model);
            modelBack.SetValue(model, (Action)(() => { back(); Return(gco); }));
            Api.Log("GCO tutorial: start window opened as " + GcoCampaigns.Tutorial);
        }
        catch (Exception ex) { Stop(ex); }
    }

    private static void Leave() => ((Action)modelBack.GetValue(((FrameworkElement)Window).DataContext))();

    private static void Return(object gco)
    {
        try { show.Invoke(null, new[] { gco }); }
        catch (Exception ex) { Stop(ex); }
    }

    // ------------------------------------------------ the marks

    private static readonly HashSet<string> noted = new HashSet<string>(StringComparer.Ordinal);
    private static object notedState;
    private static int notedStep;
    private static readonly string[] Tabs = { "overview", "forces", "costs", "service", "land", "nuclear" };

    // Postfix on CampaignUI.NoteLessons, which runs while lessons do.
    internal static void AfterNotes(object __0)
    {
        if (stopped || !marks || __0 == null) return;
        try
        {
            if (IdOf(campaignOf.GetValue(__0)) != GcoCampaigns.Tutorial) return;
            object lesson = stateLesson.GetValue(__0);
            if (lesson == null) return;
            int step = (int)lessonStep.GetValue(lesson);
            if (!ReferenceEquals(notedState, __0) || notedStep != step) { notedState = __0; notedStep = step; noted.Clear(); }
            if (step > (int)count.Invoke(null, new[] { __0 })) { LastPage(); return; }
            Mark(__0, "window:weather", () => (bool)isOpen.Invoke(null, new object[] { "weather" }));
            Mark(__0, "arctic", () => MapLatitude() >= ArcticLatitude);
            int tab = WorldOperations.OpenTab;
            if (tab >= 0 && tab < Tabs.Length) Mark(__0, "f11:" + Tabs[tab], () => true);
        }
        catch (Exception ex)
        {
            // Let nothing wait for a mark that no longer comes: tick them all.
            marks = false;
            Api.LogFailure("GCO tutorial: the weather window, the ice and F11 can't be read; their tasks are ticked", ex);
            TickAll(__0);
        }
    }

    // Postfix on Lessons.StrikeDone(state, lesson, kind, done): "struck:<squadron>:<base>".
    internal static void AfterStrikeDone(object __0, string __2, string __3, ref bool __result)
    {
        if (stopped || !__result || __2 != "struck" || __3 == null) return;
        try
        {
            if (IdOf(campaignOf.GetValue(__0)) != GcoCampaigns.Tutorial) return;
            string target = __3.Substring(__3.LastIndexOf(':') + 1);
            foreach (object flying in (IList)salvos.GetValue(__0))
                if ((string)salvoBase.GetValue(flying) == target) { __result = false; return; }
        }
        catch (Exception ex) { Stop(ex); }
    }

    // Postfix on Lessons.CoverLaneDone(state, lesson, done): "coverLane:<group>:<squadron>:<from>:<to>".
    // Only a Cover a lane order has a lane.
    internal static void AfterCoverLaneDone(object __0, string __2, ref bool __result)
    {
        if (stopped || __result || __2 == null) return;
        try
        {
            if (IdOf(campaignOf.GetValue(__0)) != GcoCampaigns.Tutorial) return;
            string[] parts = __2.Split(':');
            if (parts.Length < 3 || !int.TryParse(parts[1], out int group) || !int.TryParse(parts[2], out int squadron)) return;
            bool Covers(object mover) => forceMission.GetValue(mover) is object ordered && missionLane.GetValue(ordered) is string;
            __result = ((IList)taskForces.GetValue(__0)).Cast<object>().Any(t => (int)forceId.GetValue(t) == group && Covers(t)) ||
                ((IList)flights.GetValue(__0)).Cast<object>().Any(f => (int)flightSquadron.GetValue(f) == squadron && Covers(f));
        }
        catch (Exception ex) { Stop(ex); }
    }

    private static void Mark(object state, string what, Func<bool> now)
    {
        if (noted.Contains(what) || !now()) return;
        noted.Add(what);
        note.Invoke(null, new[] { state, what });
    }

    private static void TickAll(object state)
    {
        try { foreach (string what in new[] { "window:weather", "arctic" }.Concat(Tabs.Select(t => "f11:" + t))) note.Invoke(null, new[] { state, what }); }
        catch (Exception ex) { Stop(ex); }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static double MapLatitude() => SeaPower.Singleton<SeapowerUI.ViewModels.CampaignViewModel>.Instance?.Map?.Map?.Center.Latitude ?? 0;

    // DCM's button says "the Soviet side wakes" under the mouse.
    private static void LastPage()
    {
        if (tipDone || viewOf == null) return;
        if (!(viewOf.Invoke(null, new object[] { "lesson" }) is DependencyObject view)) return;
        tipDone = true;
        foreach (var button in Under(view).OfType<Button>())
            if (button.ToolTip is string tip && tip.Contains("Soviet")) button.ToolTip = "End the lessons: the enemy wakes, and everything is yours to command";
    }

    private static IEnumerable<DependencyObject> Under(DependencyObject from)
    {
        yield return from;
        if (!(from is Visual top)) yield break;
        for (int i = 0, n = VisualTreeHelper.GetChildrenCount(top); i < n; i++)
            foreach (var below in Under(VisualTreeHelper.GetChild(top, i))) yield return below;
    }
}
