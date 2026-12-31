using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading;
using AnchorChain;
using Noesis;

namespace Sest.RuntimeFixes;

// GCO and its Northern Flank only (GcoCampaigns): a Blue/Red choice on Dynamic
// Campaign Mod's start page (owner, 28 Nov 2026: "cant seem to change sides").
// DCM 1.0.4 shows no side choice:
// StartScreenViewModel's constructor takes CampaignDefinition.PlayerSide(null),
// the first playable side, and writes its id to StartOptions.PlayerSideId,
// which is what Theatre Commander starts with. While the start page of this
// world is being built, and only then, a null request is answered with the
// side chosen here, through PlayerSide's own argument, so DCM's own lookup
// still picks and checks the side. A click rebuilds the page with DCM's own
// StartScreen.Show after putting the campaign menu back as the current window,
// so the page's Back still returns to the campaign menu. Career is unchanged:
// it starts from the navy chosen on DCM's next page. No file, save or DCM
// state is written; another campaign's page is never touched.
//
// DCM 1.0.7 rebuilt the start pages and still shows no side choice. Its steps
// (Campaign, Officer, Start, Ships, Recap) are one page after a first page
// with New game and Load, and a Career now offers only the navies of the side
// the page was built for, so without a choice here Red could not be played in
// either mode. The row stands on the Campaign step, under the two modes. A
// click leaves the page through the model's own Back action, which also frees
// its film and pictures and puts the campaign menu back, builds it again with
// StartScreen.Show, and returns to the Campaign step with the mode and the
// difficulty that were chosen.
//
// There, under the same row, "Choose nations" opens a list of GCO's nations
// (owner, 26 Dec 2026: "fill out red vs blue as you wish"): each is Blue, Red
// or Neutral. "Use these sides" makes the campaign of that line-up in memory
// (WorldSidesRules.cs), hands it to DCM's own reader and checks
// (CampaignDefinition.FromText), and builds the page for it. Its id carries
// the line-up, so DCM keeps its saves apart; line-ups with saves are offered
// again by name, and the first page has the saves of all of them
// (WorldSavedGames.cs). DCM 1.0.7 and later only; a fault here leaves the Blue or
// Red choice as it is.
internal static class WorldSideChoice
{
    private const string HarmonyId = "io.github.sest-hobby.world-side-choice";
    private const string Retained = "Dynamic Campaign Mod's own start page retained";
    internal static readonly string[] SideIds = { "blue", "red" };
    internal const string RowName = "SestWorldSideChoice";
    private static Assembly game;
    private static MethodInfo show, playerSide;
    private static FieldInfo definitionId, sides, sideId, sideName, sideColour;
    private static PropertyInfo menuInstance, currentWindow;
    private static object campaignMenu, campaign;
    // 1.0.7's steps; null on the one-page start screen of 1.0.4 to 1.0.6.
    private static Type steps;
    private static FieldInfo back, options, optionMode, optionDifficulty;
    private static MethodInfo go, chooseMode, chooseDifficulty;
    private static object[] resume;
    // The nation line-up; fromText is null when this DCM's reader is not as captured.
    internal static bool Nations = true;
    private static MethodInfo fromText, folderOf;
    private static FieldInfo filePath, sideNations;
    private static string worldText, worldFile;
    private static Dictionary<string, string> own, picks;
    private static bool open;
    private static string note;
    private static string chosen = SideIds[0];
    private static bool building, waiting, stopped, installed;
    private static double nextBind;
    // Hooking Show compiles it, and from DCM 1.0.7 that runs StartPainter's
    // static constructor, which asks Unity for the game's folder: only on the
    // thread Start ran on, or the start window would stay broken for the run.
    private static int mainThread;
    private static double Now => (double)Stopwatch.GetTimestamp() / Stopwatch.Frequency;

    internal static string Chosen => chosen;

    // As WorldStorms.Start: now if DCM is loaded, else when its assembly
    // loads, with GameMain.Update every 2 s as the fallback.
    internal static void Start(Assembly native)
    {
        game = native;
        mainThread = Thread.CurrentThread.ManagedThreadId;
        try
        {
            if (TryBind()) return;
            waiting = true;
            AppDomain.CurrentDomain.AssemblyLoad += Loaded;
            Api.Postfix(Api.Method(Api.Type(native, "SeaPower.GameMain"), "Update", typeof(void)), typeof(WorldSideChoice), nameof(Poll), HarmonyId + ".bootstrap");
        }
        catch (Exception ex) { Stop(ex); }
    }

    private static void Loaded(object sender, AssemblyLoadEventArgs args)
    {
        try
        {
            if (waiting && Thread.CurrentThread.ManagedThreadId == mainThread && args.LoadedAssembly.GetType("DynamicCampaignMod.UI.Start.StartScreen", false) != null) { nextBind = 0; Poll(); }
        }
        catch (Exception ex) { Stop(ex); }
    }

    internal static void Poll()
    {
        if (!waiting || stopped || Now < nextBind) return;
        nextBind = Now + 2;
        try { TryBind(); }
        catch (Exception ex) { Stop(ex); }
    }

    private static bool TryBind()
    {
        var a = DcmAttach.Find("DynamicCampaignMod.UI.Start.StartScreen");
        if (a == null) return false;
        waiting = false;
        AppDomain.CurrentDomain.AssemblyLoad -= Loaded;
        Bind(a);
        Install();
        return true;
    }

    // Reviewed or fitting image only (DcmAttach.Refusal); every member is checked before anything is patched.
    internal static void Bind(Assembly a)
    {
        if (DcmAttach.Refusal(a, "the GCO side choice") is string refused)
            throw new InvalidOperationException(refused);
        var definition = a.GetType("DynamicCampaignMod.Core.Data.CampaignDefinition", true);
        var side = a.GetType("DynamicCampaignMod.Core.Data.SideDefinition", true);
        show = a.GetType("DynamicCampaignMod.UI.Start.StartScreen", true).GetMethod("Show", Api.All, null, new[] { definition }, null);
        if (show == null || !show.IsStatic || show.ReturnType != typeof(void)) throw new MissingMemberException("captured StartScreen.Show(CampaignDefinition)");
        playerSide = definition.GetMethod("PlayerSide", Api.All, null, new[] { typeof(string) }, null);
        if (playerSide == null || playerSide.IsStatic || playerSide.ReturnType != side || playerSide.GetParameters()[0].Name != "requestedId")
            throw new MissingMemberException("captured CampaignDefinition.PlayerSide(string requestedId)");
        definitionId = definition.GetField("id", Api.All);
        sides = definition.GetField("sides", Api.All);
        sideId = side.GetField("id", Api.All);
        sideName = side.GetField("name", Api.All);
        sideColour = side.GetField("color", Api.All);
        if (definitionId?.FieldType != typeof(string) || sides == null || !typeof(IEnumerable).IsAssignableFrom(sides.FieldType) ||
            sideId?.FieldType != typeof(string) || sideName?.FieldType != typeof(string) || sideColour?.FieldType != typeof(string))
            throw new MissingMemberException("captured CampaignDefinition.id/sides and SideDefinition.id/name/color");
        BindSteps(a);
        BindLineup(a, definition, side);
        var menu = (game ?? a).GetType("SeapowerUI.ViewModels.MenuSystemViewModel", false) ?? Api.FindType("SeapowerUI.ViewModels.MenuSystemViewModel");
        var singleton = (game ?? a).GetType("SeaPower.Singleton`1", false) ?? Api.FindType("SeaPower.Singleton`1");
        menuInstance = singleton.MakeGenericType(menu).GetProperty("Instance", Api.All);
        currentWindow = menu.GetProperty("CurrentWindow", Api.All);
        if (menuInstance?.GetGetMethod(true)?.IsStatic != true || currentWindow?.PropertyType != typeof(object) || currentWindow.GetSetMethod(true) == null)
            throw new MissingMemberException("captured MenuSystemViewModel.Instance and CurrentWindow");
    }

    private static void BindSteps(Assembly a)
    {
        steps = a.GetType("DynamicCampaignMod.UI.Start.StartPage", false);
        if (steps == null) return;
        var model = a.GetType("DynamicCampaignMod.UI.Start.StartScreenViewModel", true);
        var start = a.GetType("DynamicCampaignMod.Core.State.StartOptions", true);
        var mode = a.GetType("DynamicCampaignMod.Core.State.CampaignMode", true);
        var difficulty = a.GetType("DynamicCampaignMod.Core.State.Difficulty", true);
        back = model.GetField("_back", Api.All);
        options = model.GetField("_options", Api.All);
        optionMode = start.GetField("Mode", Api.All);
        optionDifficulty = start.GetField("Difficulty", Api.All);
        go = model.GetMethod("Go", Api.All, null, new[] { steps }, null);
        chooseMode = model.GetMethod("ChooseMode", Api.All, null, new[] { mode }, null);
        chooseDifficulty = model.GetMethod("ChooseDifficulty", Api.All, null, new[] { difficulty }, null);
        if (!steps.IsEnum || !Enum.IsDefined(steps, "Campaign") || back?.FieldType != typeof(Action) || options?.FieldType != start ||
            optionMode?.FieldType != mode || optionDifficulty?.FieldType != difficulty || go?.ReturnType != typeof(void) ||
            chooseMode?.ReturnType != typeof(void) || chooseDifficulty?.ReturnType != typeof(void))
            throw new MissingMemberException("captured StartScreenViewModel steps, _back, _options, Go, ChooseMode and ChooseDifficulty");
    }

    private static void BindLineup(Assembly a, Type definition, Type side)
    {
        fromText = null;
        if (steps == null || !Nations) return;
        var read = definition.GetMethod("FromText", Api.All);
        filePath = definition.GetField("FilePath", Api.All);
        sideNations = side.GetField("nations", Api.All);
        folderOf = a.GetType("DynamicCampaignMod.Game.Session.Saves", false)?.GetMethod("FolderOf", Api.All, null, new[] { definition }, null);
        if (read == null || !read.IsStatic || read.ReturnType != definition || read.GetParameters().Length < 2 || read.GetParameters().Skip(2).Any(p => !p.HasDefaultValue) ||
            read.GetParameters().Take(2).Any(p => p.ParameterType != typeof(string)) || filePath?.FieldType != typeof(string) || sideNations?.FieldType != typeof(List<string>))
            Api.Log("GCO nation choice not offered: CampaignDefinition.FromText, FilePath or SideDefinition.nations is not as captured; the Blue or Red choice is not affected");
        else fromText = read;
    }

    private static void Install()
    {
        if (installed || stopped || show == null) return;
        installed = true;
        Api.Hooks(show, typeof(WorldSideChoice), nameof(BeforeShow), nameof(AfterShow), HarmonyId, nameof(FinishShow));
        Api.Hooks(playerSide, typeof(WorldSideChoice), nameof(BeforePlayerSide), null, HarmonyId);
        if (fromText != null) WorldSavedGames.Install(show.DeclaringType.Assembly);
        Api.Log("GCO side choice installed: Blue or Red on the start pages of " + GcoCampaigns.WorldTitle + ", " + GcoCampaigns.NorthernFlankTitle + " and " + GcoCampaigns.NorthernSeaRouteTitle + "; other campaigns' start pages unchanged");
    }

    private static void Stop(Exception ex)
    {
        bool first = !stopped;
        stopped = true; waiting = false; building = false;
        if (first) Api.LogFailure("GCO side choice unavailable; " + Retained, ex);
    }

    // The tutorial's lessons are written for Blue: no choice there.
    internal static bool IsWorld(object definition) =>
        definition != null && definitionId != null && definitionId.GetValue(definition) is string id && GcoCampaigns.Is(id) && id != GcoCampaigns.Tutorial;

    // Prefix on StartScreen.Show. DCM keeps the current window (the campaign
    // menu) for the page's Back; a rebuild puts it back first, so it is the
    // same window every time.
    internal static void BeforeShow(object __0)
    {
        building = false;
        if (stopped || !IsWorld(__0)) return;
        try
        {
            campaign = __0;
            campaignMenu = currentWindow.GetValue(menuInstance.GetValue(null, null), null);
            building = true;
        }
        catch (Exception ex) { Stop(ex); }
    }

    // Prefix on CampaignDefinition.PlayerSide: only the start page's own
    // null request, only while this world's page is being built.
    internal static void BeforePlayerSide(object __instance, ref string __0)
    {
        if (building && __0 == null && !stopped && ReferenceEquals(__instance, campaign)) __0 = chosen;
    }

    internal static void FinishShow(Exception __exception)
    {
        building = false;
    }

    internal static void AfterShow(object __0)
    {
        if (stopped || !IsWorld(__0)) return;
        try
        {
            var page = currentWindow.GetValue(menuInstance.GetValue(null, null), null) as ContentControl;
            var column = ((page?.Content as FrameworkElement)?.FindName(steps == null ? "CampaignScroll" : "Choices") as ScrollViewer)?.Content as StackPanel;
            if (column == null) throw new MissingMemberException("captured start page column " + (steps == null ? "CampaignScroll" : "Choices"));
            if (column.Children.OfType<FrameworkElement>().Any(e => e.Name == RowName)) return;
            var above = steps == null ? column.Children.OfType<WrapPanel>().FirstOrDefault() : column.Children.OfType<FrameworkElement>().FirstOrDefault(e => e.Name == "ModeRows");
            int at = above == null ? Math.Min(1, column.Children.Count) : column.Children.IndexOf(above) + 1;
            column.Children.Insert(at, Row(__0, column));
            int next = at + 1;
            if (WorldFixedFleet.Installed) column.Children.Insert(next++, FleetRow());
            AddLineup(__0, column, next);
            if (resume != null) Resume(page.DataContext, resume[0], resume[1]);
        }
        catch (Exception ex) { Stop(ex); }
    }

    // The mode and difficulty chosen on a start window with steps.
    internal static object[] Choices(object model)
    {
        object now = options.GetValue(model);
        return new[] { optionMode.GetValue(now), optionDifficulty.GetValue(now) };
    }

    // A rebuilt window opens on its first page: go on to the Campaign step.
    internal static void Resume(object model, object mode, object difficulty)
    {
        chooseMode.Invoke(model, new[] { mode });
        chooseDifficulty.Invoke(model, new[] { difficulty });
        go.Invoke(model, new[] { Enum.Parse(steps, "Campaign") });
    }

    private static FrameworkElement Row(object definition, FrameworkElement scope)
    {
        var row = new WrapPanel { Name = RowName, Orientation = Orientation.Horizontal, Margin = new Thickness(0f, 10f, 0f, 2f) };
        var label = new TextBlock { Text = "COMMAND", FontSize = 12f, FontWeight = FontWeight.DemiBold, VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0f, 0f, 10f, 4f), Foreground = Ink("#FFB8C2C8") };
        row.Children.Add(label);
        foreach (var s in ((IEnumerable)sides.GetValue(definition)).Cast<object>())
        {
            string id = sideId.GetValue(s) as string;
            if (Array.IndexOf(SideIds, id) < 0) continue;
            bool on = id == chosen;
            string colour = sideColour.GetValue(s) as string;
            var button = new Button {
                Focusable = false, Tag = id, Margin = new Thickness(0f, 0f, 8f, 4f), Padding = new Thickness(12f, 5f, 12f, 5f),
                Background = on ? Ink(Opaque(colour, "#FF4A90E2")) : Ink("#FF1C2328"),
                BorderBrush = Ink(Opaque(colour, "#FF8A949A")), BorderThickness = new Thickness(on ? 2f : 1f),
                ToolTip = on ? "You command " + sideName.GetValue(s) + (steps == null ? " as Theatre Commander." : ".") :
                    "Command " + sideName.GetValue(s) + " instead. " + (steps == null ? "Theatre Commander starts with this coalition; a Career starts from the navy you choose on the next page."
                        : "Theatre Commander starts with this coalition; a Career offers its navies."),
                Content = new TextBlock { Text = Label(id, sideName.GetValue(s) as string), FontSize = 13f,
                    FontWeight = on ? FontWeight.DemiBold : FontWeight.Normal, Foreground = Ink("#FFFFFFFF") }
            };
            button.Click += Pick;
            row.Children.Add(button);
        }
        return row;
    }

    // The fleet both sides fight with (WorldFixedFleet.cs): as Dynamic Campaign Mod plays it, or only the ships there are
    // on the first day. Chosen for the next new game; a saved game keeps what it began with.
    internal const string FleetRowName = "SestWorldFleetChoice";
    private static FrameworkElement FleetRow()
    {
        var row = new WrapPanel { Name = FleetRowName, Orientation = Orientation.Horizontal, Margin = new Thickness(0f, 6f, 0f, 2f) };
        row.Children.Add(new TextBlock { Text = "FLEET", FontSize = 12f, FontWeight = FontWeight.DemiBold, VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0f, 0f, 10f, 4f), Foreground = Ink("#FFB8C2C8") });
        var buttons = new List<Button>();
        void Paint()
        {
            foreach (var b in buttons)
            {
                bool on = (bool)b.Tag == WorldFixedFleet.Chosen;
                b.Background = on ? Ink("#FF3C6E8C") : Ink("#FF1C2328");
                b.BorderThickness = new Thickness(on ? 2f : 1f);
                if (b.Content is TextBlock words) words.FontWeight = on ? FontWeight.DemiBold : FontWeight.Normal;
            }
        }
        foreach (bool fixedFleet in new[] { false, true })
        {
            var button = new Button {
                Focusable = false, Tag = fixedFleet, Margin = new Thickness(0f, 0f, 8f, 4f), Padding = new Thickness(12f, 5f, 12f, 5f),
                BorderBrush = Ink("#FF8A949A"),
                ToolTip = fixedFleet
                    ? "Both sides fight with the ships they have on the first day. Your yards deliver aircraft, troops and craft under " + WorldFixedFleet.SmallCraftTonnes.ToString("N0", System.Globalization.CultureInfo.InvariantCulture)
                        + " t, no warship. Every ship the enemy sends out is one he began with, and a ship sunk stays sunk. Repairs, refits, weapons and fuel are as before. For this new game only; a saved game keeps its own."
                    : "Ships can be ordered in the Shipyard during the war, and the enemy's groups are made up as the war goes.",
                Content = new TextBlock { Text = fixedFleet ? "FIXED FLEET" : "NEW SHIPS ARE BUILT", FontSize = 13f, Foreground = Ink("#FFFFFFFF") }
            };
            bool choice = fixedFleet;
            button.Click += (sender, args) =>
            {
                args.Handled = true;
                try { WorldFixedFleet.Chosen = choice; Paint(); Api.Log("GCO fixed fleet: " + (choice ? "chosen" : "not chosen") + " for the next new game"); }
                catch (Exception ex) { Api.LogFailure("GCO fixed fleet choice on the start page failed; the campaign on this page is not affected", ex); }
            };
            buttons.Add(button);
            row.Children.Add(button);
        }
        Paint();
        return row;
    }

    internal static string Label(string id, string name) => (id == "red" ? "RED" : "BLUE") + "  " + (name ?? "");

    // "#RRGGBB" from campaign.json; Noesis wants alpha first.
    internal static string Opaque(string colour, string fallback) =>
        colour != null && colour.Length == 7 && colour[0] == '#' && colour.Skip(1).All(Uri.IsHexDigit) ? "#FF" + colour.Substring(1) : fallback;

    private static Brush Ink(string argb) => new SolidColorBrush(Color.FromArgb(
        Convert.ToByte(argb.Substring(1, 2), 16), Convert.ToByte(argb.Substring(3, 2), 16), Convert.ToByte(argb.Substring(5, 2), 16), Convert.ToByte(argb.Substring(7, 2), 16)));

    private static void Pick(object sender, RoutedEventArgs args)
    {
        args.Handled = true;
        string id = (sender as FrameworkElement)?.Tag as string;
        if (stopped || id == null || id == chosen || campaign == null) return;
        try
        {
            string side = id;
            Rebuild(campaign, () => chosen = side);
            Api.Log("GCO side choice: start page rebuilt for " + id);
        }
        catch (Exception ex) { Stop(ex); }
    }

    private static void Rebuild(object definition, Action change)
    {
        object menu = menuInstance.GetValue(null, null);
        if (steps == null) currentWindow.SetValue(menu, campaignMenu, null);
        else
        {
            object model = (currentWindow.GetValue(menu, null) as FrameworkElement)?.DataContext;
            resume = Choices(model);
            ((Action)back.GetValue(model))();
        }
        change?.Invoke();
        try { show.Invoke(null, new[] { definition }); }
        finally { resume = null; }
    }

    // ---- The nation line-up ----------------------------------------------

    // Which side of this campaign a nation is on; null for a neutral.
    internal static Func<string, string> SideOf(object definition)
    {
        var now = Lineup(definition);
        return nation => now.TryGetValue(nation, out var s) ? s : null;
    }

    internal static Dictionary<string, string> Lineup(object definition)
    {
        var now = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (object s in (IEnumerable)sides.GetValue(definition))
            foreach (string nation in (List<string>)sideNations.GetValue(s)) now[nation] = sideId.GetValue(s) as string;
        return now;
    }

    // GCO's own file, read afresh: Apply changes what it is given.
    private static Dictionary<string, object> World() =>
        StormSidecar.ParseJson(worldText) as Dictionary<string, object> ?? throw new FormatException("campaign.json is not a JSON object");

    // DCM's campaign for a line-up; GCO itself when it is GCO's own.
    internal static object Make(string file, Dictionary<string, string> lineup) => Make(file, lineup, null);

    // joined: neutral countries that came into the war later (WorldNeutrals.cs);
    // the id stays that of the line-up, and so do the saves. id: a save's own,
    // which can be shorter than the line-up's code today (MakeFor).
    internal static object Make(string file, Dictionary<string, string> lineup, Dictionary<string, string> joined) => Make(file, lineup, joined, null);

    internal static object Make(string file, Dictionary<string, string> lineup, Dictionary<string, string> joined, string id)
    {
        LoadWorld(file);
        return MakeAs(lineup, id ?? (WorldSidesRules.Same(lineup, own) ? GcoCampaigns.World : GcoCampaigns.LineupPrefix + WorldSidesRules.Code(lineup)), joined);
    }

    private static object MakeAs(Dictionary<string, string> lineup, string id, Dictionary<string, string> joined = null)
    {
        string text = worldText;
        if (joined?.Count > 0)
            text = WorldSidesRules.Json(WorldSidesRules.WithJoined(World, lineup, joined, id));
        else if (id != GcoCampaigns.World)
        {
            var root = World();
            WorldSidesRules.Apply(root, lineup, id);
            text = WorldSidesRules.Json(root);
        }
        var args = fromText.GetParameters().Select(p => p.HasDefaultValue ? p.DefaultValue : null).ToArray();
        args[0] = text; args[1] = worldFile;
        try { return fromText.Invoke(null, args); }
        catch (TargetInvocationException ex) { throw ex.InnerException ?? ex; }
    }

    // The line-up a campaign id stands for, as it was at the start of the war.
    internal static Dictionary<string, string> StartOf(string file, string id)
    {
        if (fromText == null || !GcoCampaigns.IsLineup(id)) return null;
        LoadWorld(file);
        return WorldSidesRules.Decode(id.Substring(GcoCampaigns.LineupPrefix.Length), own);
    }

    internal static bool MayJoin(string file, Dictionary<string, string> lineup, string nation, string side)
    {
        LoadWorld(file);
        if (hosted == null || hostedFile != file) { hosted = World(); hostedFile = file; }
        return WorldSidesRules.MayJoin(hosted, lineup, nation, side);
    }
    private static Dictionary<string, object> hosted; // read only
    private static string hostedFile;

    private static void LoadWorld(string file)
    {
        if (worldText != null && worldFile == file) return;
        string text = File.ReadAllText(file).TrimStart('\uFEFF');
        var root = StormSidecar.ParseJson(text) as Dictionary<string, object> ?? throw new FormatException("campaign.json is not a JSON object");
        own = WorldSidesRules.Own(root);
        worldText = text; worldFile = file;
    }

    // ---- For the saved games of the first page (WorldSavedGames.cs) -------

    internal static bool MakingPage(object definition) =>
        building && fromText != null && ReferenceEquals(definition, campaign) && GcoCampaigns.IsWorld(definitionId.GetValue(definition) as string);

    internal static void Read(object definition) => LoadWorld(filePath.GetValue(definition) as string);

    // The nations of a campaign id of GCO's; null for any other id. After Read.
    private static Dictionary<string, string> Nation(string id) =>
        id == GcoCampaigns.World ? own : GcoCampaigns.IsLineup(id) ? WorldSidesRules.Decode(id.Substring(GcoCampaigns.LineupPrefix.Length), own) : null;

    internal static bool CanMake(string id) => Nation(id) != null;

    // A save of GCO's, but not of the campaign in hand.
    internal static bool Another(object definition, string id) =>
        definition != null && GcoCampaigns.IsWorld(id) && definitionId.GetValue(definition) is string now && now != id && GcoCampaigns.IsWorld(now);

    // The campaign of a save. It keeps the save's own id, also when a nation
    // has joined GCO since and the line-up's code would now be longer.
    internal static object MakeFor(object definition, string id)
    {
        Read(definition);
        return MakeAs(Nation(id) ?? throw new FormatException("no choice of nations in " + id), id);
    }

    internal static string TitleOf(object definition, string id)
    {
        if (!Another(definition, id)) return null;
        Read(definition);
        return Nation(id) is Dictionary<string, string> lineup ? Title(lineup) : null;
    }

    private static void AddLineup(object definition, StackPanel column, int at)
    {
        if (fromText == null || !GcoCampaigns.IsWorld(definitionId.GetValue(definition) as string)) return;
        try
        {
            LoadWorld(filePath.GetValue(definition) as string);
            var now = Lineup(definition);
            picks = own.Keys.ToDictionary(n => n, n => now.TryGetValue(n, out var s) ? s : WorldSidesRules.Neutral);
            open = false; note = null;
            var panel = new StackPanel { Name = "SestWorldNations", Margin = new Thickness(0f, 0f, 0f, 6f) };
            Fill(panel);
            column.Children.Insert(at, panel);
        }
        catch (Exception ex) { fromText = null; Api.LogFailure("GCO nation choice unavailable; the Blue or Red choice is not affected", ex); }
    }

    private static TextBlock Words(string text, float size = 12f, string colour = "#FFB8C2C8") => new TextBlock { Text = text, FontSize = size,
        TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0f, 2f, 28f, 6f), Foreground = Ink(colour) };

    // The game's own button style paints every button red under the mouse, which
    // here reads as "on Red". These keep their fill and light up their edge.
    private const string KeyXaml = "<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>" +
        "<ControlTemplate x:Key='SestNationKey' TargetType='{x:Type Button}'><Border x:Name='Face' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' Padding='{TemplateBinding Padding}'>" +
        "<ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Face' Property='BorderBrush' Value='#FFFFFFFF'/></Trigger>" +
        "<Trigger Property='IsPressed' Value='True'><Setter TargetName='Face' Property='Opacity' Value='0.75'/></Trigger></ControlTemplate.Triggers></ControlTemplate></ResourceDictionary>";
    private static ControlTemplate keyLook;
    private static bool keyLookTried;

    private static ControlTemplate KeyLook()
    {
        if (!keyLookTried)
        {
            keyLookTried = true;
            try { keyLook = (GUI.ParseXaml(KeyXaml) as ResourceDictionary)?["SestNationKey"] as ControlTemplate; }
            catch (Exception ex) { Api.LogFailure("GCO nation buttons keep the game's own button look", ex); }
        }
        return keyLook;
    }

    private static Button Key(string text, string fill, string edge, string tip, Action click)
    {
        var button = new Button { Focusable = false, Margin = new Thickness(0f, 0f, 6f, 5f), Padding = new Thickness(9f, 4f, 9f, 4f), Background = Ink(fill),
            BorderBrush = Ink(edge), BorderThickness = new Thickness(1f), ToolTip = tip, Content = new TextBlock { Text = text, FontSize = 12.5f, Foreground = Ink("#FFFFFFFF") } };
        if (KeyLook() is ControlTemplate look) button.Template = look;
        button.Click += (sender, args) =>
        {
            args.Handled = true;
            if (stopped) return;
            try { click(); }
            catch (Exception ex) { fromText = null; Api.LogFailure("GCO nation choice stopped; the campaign on this page is not affected", ex); }
        };
        return button;
    }

    private static void Fill(StackPanel panel)
    {
        panel.Children.Clear();
        var now = Lineup(campaign);
        bool ours = own.All(p => now.TryGetValue(p.Key, out var s) && s == p.Value);
        var bar = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0f, 0f, 28f, 0f) };
        bar.Children.Add(Key(open ? "Close the nation list" : "Choose nations", "#FF1C2328", "#FF8A949A",
            open ? null : "Put each nation on Blue, on Red, or leave it neutral.", () => { open = !open; note = null; Fill(panel); }));
        if (!ours) bar.Children.Add(Key("GCO's own sides", "#FF1C2328", "#FF8A949A", "Back to the sides Global Command Operations comes with.", () => Use(own, panel)));
        foreach (var kept in Kept())
            bar.Children.Add(Key("Your saves: " + kept.Key, "#FF1C2328", "#FF8A949A", WorldSavedGames.On ? "Builds this page for these sides." : "Opens this line-up, with its own saved games.", () => Use(kept.Value, panel)));
        panel.Children.Add(bar);
        if (note != null) panel.Children.Add(Words(note, 12.5f, "#FFFFC46B"));
        if (!open) return;

        panel.Children.Add(Words("Click a nation to change it: Blue, Red, Neutral. A neutral nation stays out of the war unless one side wins it over. " +
            (WorldSavedGames.On ? "Continue and Load on the first page have the saved games of every line-up." : "Saved games are kept apart for each line-up.")));
        var list = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0f, 0f, 28f, 0f) };
        foreach (string nation in own.Keys.OrderBy(WorldSidesRules.Name, StringComparer.Ordinal))
        {
            string side = picks[nation], id = nation;
            list.Children.Add(Key(WorldSidesRules.Name(nation) + (side == "blue" ? "  BLUE" : side == "red" ? "  RED" : "  neutral"),
                side == "blue" ? "#FF1F4F86" : side == "red" ? "#FF8A2A2A" : "#FF3A4147", side == "blue" ? "#FF4A90E2" : side == "red" ? "#FFE24A4A" : "#FF8A949A",
                null, () => { picks[id] = Next(picks[id]); note = null; Fill(panel); }));
        }
        panel.Children.Add(list);

        var root = World();
        foreach (string side in new[] { "blue", "red" })
        {
            var n = WorldSidesRules.Strength(root, picks, side);
            panel.Children.Add(Words((side == "blue" ? "Blue: " : "Red: ") + n[0] + (n[0] == 1 ? " nation, " : " nations, ") + n[1] + " ships, " + n[2] + " aircraft", 12.5f, "#FFFFFFFF"));
        }
        string refused = WorldSidesRules.Refusal(root, picks);
        var foot = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0f, 0f, 28f, 0f) };
        if (refused == null) foot.Children.Add(Key("Use these sides", "#FF2E6B3E", "#FF6FCF8A", "Builds this page again for your line-up.", () => Use(picks, panel)));
        foot.Children.Add(Key("Swap Blue and Red", "#FF1C2328", "#FF8A949A", null, () =>
        {
            foreach (string n in picks.Keys.ToList()) picks[n] = picks[n] == "blue" ? "red" : picks[n] == "red" ? "blue" : picks[n];
            Fill(panel);
        }));
        foot.Children.Add(Key("All neutral", "#FF1C2328", "#FF8A949A", "Start from an empty list.", () => { foreach (string n in picks.Keys.ToList()) picks[n] = WorldSidesRules.Neutral; Fill(panel); }));
        if (refused != null) panel.Children.Add(Words(refused, 12.5f, "#FFFFC46B"));
        panel.Children.Add(foot);
    }

    internal static string Next(string side) => side == "blue" ? "red" : side == "red" ? WorldSidesRules.Neutral : "blue";

    // Line-ups with saved games, newest first: the folders DCM keeps them in.
    private static List<KeyValuePair<string, Dictionary<string, string>>> Kept()
    {
        var kept = new List<KeyValuePair<string, Dictionary<string, string>>>();
        try
        {
            string here = folderOf?.Invoke(null, new[] { campaign }) as string, root = here == null ? null : System.IO.Path.GetDirectoryName(here);
            if (root == null || !Directory.Exists(root)) return kept;
            foreach (string folder in Directory.GetDirectories(root, GcoCampaigns.LineupPrefix + "*").OrderByDescending(Directory.GetLastWriteTimeUtc))
            {
                if (kept.Count == 6) break;
                string id = System.IO.Path.GetFileName(folder);
                if (id == definitionId.GetValue(campaign) as string || !Directory.EnumerateFiles(folder, "*.json").Any()) continue;
                var lineup = WorldSidesRules.Decode(id.Substring(GcoCampaigns.LineupPrefix.Length), own);
                if (lineup != null) kept.Add(new KeyValuePair<string, Dictionary<string, string>>(Title(lineup), lineup));
            }
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is TargetInvocationException) { Api.Log("GCO nation choice: saved line-ups not listed: " + ex.Message); }
        return kept;
    }

    // What sets a line-up apart, in few words: "China blue, Japan red +3", or
    // with most nations neutral the two sides: "China, United States against India, Iran".
    internal static string Title(Dictionary<string, string> lineup)
    {
        string Side(string side)
        {
            var on = own.Keys.Where(n => lineup.TryGetValue(n, out var s) && s == side).Select(WorldSidesRules.Name).OrderBy(n => n, StringComparer.Ordinal).ToList();
            return string.Join(", ", on.Take(3)) + (on.Count > 3 ? " +" + (on.Count - 3) : "");
        }
        if (own.Keys.Count(n => !lineup.TryGetValue(n, out var s) || s == WorldSidesRules.Neutral) * 2 > own.Count) return Side("blue") + " against " + Side("red");
        var moved = own.Keys.Where(n => lineup.TryGetValue(n, out var s) && s != own[n]).ToList();
        return moved.Count == 0 ? "GCO's own sides" : string.Join(", ", moved.Take(2).Select(n => WorldSidesRules.Name(n) + " " + lineup[n])) + (moved.Count > 2 ? " +" + (moved.Count - 2) : "");
    }

    private static void Use(Dictionary<string, string> lineup, StackPanel panel)
    {
        object made;
        try { made = Make(worldFile, new Dictionary<string, string>(lineup)); }
        catch (Exception ex)
        {
            // DCM's own checks refused it: the page stays as it is.
            Api.LogFailure("GCO nation choice: this line-up was refused", ex);
            note = "This line-up could not be built. The reason is in the log.";
            Fill(panel);
            return;
        }
        Rebuild(made, null);
        Api.Log("GCO nation choice: start page rebuilt as " + definitionId.GetValue(made) + " (" + Title(lineup) + ")");
    }
}
