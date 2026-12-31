using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Noesis;
using SeaPower;
using SeapowerUI.ViewModels;
using GameWindow = SeapowerUI.Window;
using Path = System.IO.Path;

namespace Sest.RuntimeFixes;

// A face for the commander of the game's Task Force campaigns (owner, 30 Dec
// 2026: "Maybe add the custom portraits to the task force campaigns"). The
// game's Service Record window names the commander, the navy and the rank and
// has no picture ("profile art will be added later when final art exists", its
// own layout says). MNO has 308 painted faces for 44 navies, made for Global
// Command Operations (gco_commanders/manifest.json): this shows the ones of
// the commander's nation in that window, in any Task Force campaign whose
// nation has some, the game's own and other mods' included.
//   * Before the commander is confirmed: the face beside the name boxes, with
//     two small buttons (and a click on the picture) to go through the
//     nation's faces. A woman's face gives a woman's first name from the
//     navy's list while the name is still one the game drew; a typed name is
//     never changed.
//   * After: the face beside the name on the record. A click still changes it.
//   * Since the game moved the commander's setup to the campaign's start page
//     in the Campaigns menu, the first choice is made there: TaskForceStartFace.
// The choice is one more value in the campaign's own saved data
// (TaskForcePortraitRules.Key), written with the game's own save call. A save
// from before this, or a nation without faces, shows as it always did.
// The window is the game's, made from a template: it is reached when it has
// loaded, through its contents (not what is drawn). Anything not built as
// expected leaves that part of the window as the game makes it, with one line.
internal static class TaskForcePortrait
{
    private const string HarmonyId = "io.github.sest-hobby.task-force-portrait";
    private const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    private const string Mark = "SestTaskForcePortrait";
    // The room the faces take, added to the window's own height.
    internal const float SetupExtra = 34f, RecordExtra = 76f;

    private sealed class State
    {
        internal LinearCampaignTaskForceServiceRecordViewModel Model;
        internal List<TaskForcePortraitRules.Face> Pool = new List<TaskForcePortraitRules.Face>();
        internal string Nation, Navy, Given, Before;
        internal int At = -1;
        internal bool Edited, Watched;
        internal readonly List<Action> Draw = new List<Action>();
    }

    private static readonly ConditionalWeakTable<object, State> states = new ConditionalWeakTable<object, State>();
    private static readonly HashSet<string> said = new HashSet<string>(StringComparer.Ordinal);
    internal static List<Tuple<string, string, bool>> faces;
    internal static Dictionary<string, List<string>> women;
    private static string folder;
    private static int naming;   // the game is giving a name (default or random)
    private static bool ours;    // this code is giving one
    private static MethodInfo save;
    private static FieldInfo campaignNow;
    private static PropertyInfo campaignData;

    internal static void Start(Assembly game, bool enabled, string pack)
    {
        if (!enabled) { Api.Log("Task Force commander faces are off ([Runtime] TaskForcePortraits=0)"); return; }
        try
        {
            folder = Path.Combine(Path.GetFullPath(pack), WorldCommanders.Folder);
            var manifest = WorldCommanders.Parse(File.ReadAllText(Path.Combine(folder, "manifest.json")));
            faces = manifest.Portraits.Where(p => File.Exists(Path.Combine(folder, p.File))).Select(p => Tuple.Create(p.Navy, p.File, p.Woman)).ToList();
            women = manifest.Women.ToDictionary(kv => kv.Key, kv => kv.Value.First.OrderBy(n => n, StringComparer.Ordinal).ToList(), StringComparer.Ordinal);
            if (faces.Count == 0) throw new FileNotFoundException("no portrait of the manifest is in " + folder);
            Hook(game);
            TaskForceStartFace.Start(game);
            Api.Log("Task Force commander faces installed: " + faces.Count + " portraits for " + faces.Select(f => f.Item1).Distinct().Count() + " navies in the Service Record window");
        }
        catch (Exception ex) { Api.LogFailure("Task Force commander faces not installed; the Service Record window is as the game makes it", ex); }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Hook(Assembly game)
    {
        MethodInfo[] at = Find(game);
        Api.Postfix(at[0], typeof(TaskForcePortrait), nameof(AfterWindow), HarmonyId);
        Api.Hooks(at[1], typeof(TaskForcePortrait), nameof(BeforeNamed), nameof(AfterNamed), HarmonyId, nameof(NamedEnds));
        Api.Hooks(at[2], typeof(TaskForcePortrait), nameof(BeforeNamed), nameof(AfterNamed), HarmonyId, nameof(NamedEnds));
        Api.Postfix(at[3], typeof(TaskForcePortrait), nameof(AfterCommitted), HarmonyId);
        Api.Postfix(at[4], typeof(TaskForcePortrait), nameof(AfterHeight), HarmonyId);
        Api.Postfix(at[5], typeof(TaskForcePortrait), nameof(AfterHeight), HarmonyId);
    }

    // The game's members this stands on, all or none: the window's start, the
    // two ways the game names a commander, where it writes a confirmed one,
    // and the window's two heights. The open campaign is read from its field,
    // not Instance: the game's getter makes a campaign when there is none.
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static MethodInfo[] Find(Assembly game)
    {
        Type model = typeof(LinearCampaignTaskForceServiceRecordViewModel);
        MethodInfo M(Type t, string name, params Type[] args) => t.GetMethod(name, All, null, args, null) ?? throw new MissingMethodException(t.FullName, name);
        MethodInfo arrives = M(typeof(GameWindow), "OnInitialized");
        MethodInfo random = M(model, "RandomizeCommanderName"), standard = M(model, "ApplyDefaultCommanderName", typeof(string));
        MethodInfo written = model.GetMethods(All).FirstOrDefault(m => m.Name == "WriteCommittedNationDisplayData" && m.IsStatic && m.GetParameters().Length == 2
            && m.GetParameters()[0].ParameterType == typeof(IDictionary<string, string>)) ?? throw new MissingMethodException(model.FullName, "WriteCommittedNationDisplayData");
        MethodInfo height = (model.GetProperty("ServiceRecordWindowHeight", All)?.GetGetMethod(true)) ?? throw new MissingMemberException(model.FullName, "ServiceRecordWindowHeight");
        MethodInfo least = (model.GetProperty("ServiceRecordWindowMinHeight", All)?.GetGetMethod(true)) ?? throw new MissingMemberException(model.FullName, "ServiceRecordWindowMinHeight");
        if (height.ReturnType != typeof(float) || least.ReturnType != typeof(float)) throw new MissingMemberException(model.FullName, "ServiceRecordWindowHeight (a float)");
        Type campaign = Api.Type(game, "SeaPower.LinearCampaign"), one = typeof(Singleton<>).MakeGenericType(campaign);
        campaignNow = one.GetField("_instance", All) ?? throw new MissingFieldException(one.FullName, "_instance");
        campaignData = campaign.GetProperty("PersistentData", All) ?? throw new MissingMemberException(campaign.FullName, "PersistentData");
        save = campaign.GetMethod("SaveCampaignPersistentData", All, null, Type.EmptyTypes, null) ?? throw new MissingMethodException(campaign.FullName, "SaveCampaignPersistentData");
        if (!campaignNow.IsStatic || !typeof(IDictionary<string, string>).IsAssignableFrom(campaignData.PropertyType)) throw new MissingMemberException(campaign.FullName, "PersistentData (a dictionary of texts)");
        return new[] { arrives, random, standard, written, height, least };
    }

    // Every window of the game is made by this class, and this is what it
    // does each time it has loaded: its view model and contents are there.
    // The Service Record's window is known by what it shows.
    internal static void AfterWindow(GameWindow __instance)
    {
        if (__instance != null) Loaded(__instance);
    }

    private static void Loaded(GameWindow window)
    {
        try
        {
            if (NoesisTeardown.InProgress || !(window.DataContext is LinearCampaignTaskForceServiceRecordViewModel model)) return;
            Add(window, model);
        }
        catch (Exception ex) { Once("add", "the Service Record window keeps the game's layout, without the commander's face", ex); }
    }

    internal static void BeforeNamed() { naming++; }

    internal static Exception NamedEnds(Exception __exception) { if (naming > 0) naming--; return __exception; }

    // The game has drawn a name: it counts as the game's again, and a woman's
    // face takes its own first name.
    internal static void AfterNamed(object __instance)
    {
        try
        {
            if (__instance == null || !states.TryGetValue(__instance, out State state)) return;
            state.Edited = false; state.Given = null; state.Before = null;
            Follow(state);
            Name(state);
        }
        catch (Exception ex) { Once("named", "the commander's name is as the game drew it", ex); }
    }

    // The game writes the confirmed commander's nation into the campaign's
    // saved data and then saves: the face goes in with it.
    internal static void AfterCommitted(IDictionary<string, string> __0, object __1)
    {
        try
        {
            if (__0 == null || confirming == null || confirming.At < 0 || confirming.At >= confirming.Pool.Count) return;
            __0[TaskForcePortraitRules.Key] = confirming.Pool[confirming.At].File;
        }
        catch (Exception ex) { Once("commit", "the commander's face is not kept in this campaign's save", ex); }
    }

    internal static void AfterHeight(object __instance, ref float __result)
    {
        try
        {
            if (__instance != null && states.TryGetValue(__instance, out State state) && state.Draw.Count > 0 && state.Pool.Count > 0)
                __result += state.Model.IsCommitted ? RecordExtra : SetupExtra;
        }
        catch { }
    }

    // The setup whose commander the player is confirming: the one shown last.
    private static State confirming;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Add(GameWindow window, LinearCampaignTaskForceServiceRecordViewModel model)
    {
        var root = window.Content as Grid ?? throw new MissingMemberException("the Service Record's contents");
        State state;
        // Loaded again (the same window shown once more): only watch again.
        if (Inside(root).OfType<FrameworkElement>().Any(e => Mark.Equals(e.Tag)))
        {
            if (states.TryGetValue(model, out state) && state.Draw.Count > 0 && !state.Watched) Watch(window, state);
            return;
        }
        state = states.GetValue(model, m => new State { Model = (LinearCampaignTaskForceServiceRecordViewModel)m });
        if (state.Watched) return; // one model in two windows at once: the first keeps the face
        state.Draw.Clear();
        Brush line = window.TryFindResource("Brush.Border.Normal") as Brush, back = window.TryFindResource("Brush.Button.Background") as Brush,
            text = window.TryFindResource("Brush.Foreground.Normal") as Brush;
        try { Setup(root, state, line, back, text); }
        catch (Exception ex) { Once("setup", "no face beside the commander's name boxes", ex); }
        try { Record(root, state, line, back); }
        catch (Exception ex) { Once("record", "no face on the commander's record", ex); }
        if (state.Draw.Count > 0) Watch(window, state);
    }

    // While the window is shown: the face follows the nation and the name's state.
    private static void Watch(GameWindow window, State state)
    {
        var model = state.Model;
        confirming = state;
        state.Watched = true;
        Follow(state);
        PropertyChangedEventHandler changed = (sender, args) =>
        {
            try
            {
                if (NoesisTeardown.InProgress) return;
                if (args.PropertyName == "SelectedNation" || args.PropertyName == "IsCommitted") Follow(state);
                else if (args.PropertyName == "FirstName" && !ours && naming == 0) state.Edited = true;
            }
            catch (Exception ex) { Once("changed", "the commander's face does not follow the nation chosen", ex); }
        };
        model.PropertyChanged += changed;
        RoutedEventHandler gone = null;
        gone = (sender, args) =>
        {
            window.Unloaded -= gone; model.PropertyChanged -= changed; state.Watched = false;
            if (ReferenceEquals(confirming, state)) confirming = null;
        };
        window.Unloaded += gone;
        // The window's height is read before the faces are in: ask again.
        Raise(model, "ServiceRecordWindowHeight"); Raise(model, "ServiceRecordWindowMinHeight");
    }

    // What says the face is a choice: a line over it and "<  2 / 7  >" under it,
    // on the setup and on the record alike. A click on the face does the same.
    private const string CaptionText = "Choose a face";

    private static TextBlock Caption(Brush text) =>
        new TextBlock { Text = CaptionText, FontSize = 12f, Foreground = text, Margin = new Thickness(0f, 0f, 0f, 4f) };

    private static Grid Turns(State state, Brush text, out TextBlock count)
    {
        count = new TextBlock { FontSize = 12f, Foreground = text, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        Button Turn(string face, int step, HorizontalAlignment side)
        {
            var b = new Button { Content = face, Width = 24f, MinWidth = 24f, Height = 22f, Padding = new Thickness(0f), FontSize = 12f, Focusable = false, HorizontalAlignment = side,
                ToolTip = step > 0 ? "Next face" : "Previous face" };
            b.Click += (sender, args) => { Turned(state, step); args.Handled = true; };
            return b;
        }
        var turns = new Grid { Margin = new Thickness(0f, 4f, 0f, 0f), HorizontalAlignment = HorizontalAlignment.Stretch };
        turns.Children.Add(Turn("<", -1, HorizontalAlignment.Left));
        turns.Children.Add(count);
        turns.Children.Add(Turn(">", 1, HorizontalAlignment.Right));
        return turns;
    }

    // Beside the two name boxes: the picture over "<  2 / 7  >".
    private static void Setup(Grid root, State state, Brush line, Brush back, Brush text)
    {
        Border box = Section(root, "ShowCommanderNameSetup");
        var inner = box.Child as Grid ?? throw new MissingMemberException("the name boxes");
        var picture = Picture(state, 112f, 140f, line, back);
        Grid turns = Turns(state, text, out TextBlock count);
        var side = new StackPanel { Tag = Mark, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0f, 0f, 16f, 0f) };
        side.Children.Add(Caption(text));
        side.Children.Add(picture);
        side.Children.Add(turns);
        var both = new Grid();
        both.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        both.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1f, GridUnitType.Star) });
        box.Child = null;
        Grid.SetColumn(inner, 1);
        both.Children.Add(side);
        both.Children.Add(inner);
        box.Child = both;
        state.Draw.Add(() =>
        {
            bool some = state.Pool.Count > 0 && !state.Model.IsCommitted;
            side.Visibility = some ? Visibility.Visible : Visibility.Collapsed;
            turns.Visibility = state.Pool.Count > 1 ? Visibility.Visible : Visibility.Hidden;
            count.Text = TaskForcePortraitRules.Count(state.At, state.Pool.Count);
        });
    }

    // On the record: left of the commander's name. The game's row gives the
    // name what its 260 wide rank column leaves, about 166 of 450: with a
    // face in the same row that was 52, and a name broke letter by letter.
    // So the row goes beside the face whole, and inside it the rank moves
    // under the name: each has the full width that is left (about 336).
    private static void Record(Grid root, State state, Brush line, Brush back)
    {
        Border box = Section(root, "ShowServiceRecord");
        var columns = box.Child as Grid ?? throw new MissingMemberException("the record's columns");
        var right = columns.Children.OfType<Grid>().FirstOrDefault(g => Grid.GetColumn(g) == 2) ?? throw new MissingMemberException("the record's right side");
        var head = right.Children.OfType<Grid>().FirstOrDefault(g => Grid.GetRow(g) == 0) ?? throw new MissingMemberException("the record's name row");
        var parts = head.Children.OfType<StackPanel>().ToList();
        var name = parts.FirstOrDefault(p => Grid.GetColumn(p) == 0);
        var rank = parts.FirstOrDefault(p => Grid.GetColumn(p) == 2);
        if (head.ColumnDefinitions.Count != 3 || head.RowDefinitions.Count != 0 || parts.Count != 2 || name == null || rank == null)
            throw new MissingMemberException("the record's name row (a name and a rank, side by side)");
        var picture = Picture(state, 96f, 120f, line, back);
        Brush text = name.Children.OfType<TextBlock>().FirstOrDefault()?.Foreground;
        Grid turns = Turns(state, text, out TextBlock count);
        var side = new StackPanel { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0f, 0f, 16f, 0f) };
        side.Children.Add(Caption(text));
        side.Children.Add(picture);
        side.Children.Add(turns);

        var both = new Grid { Tag = Mark };
        both.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        both.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1f, GridUnitType.Star) });
        int place = right.Children.IndexOf(head);
        right.Children.RemoveAt(place);
        Grid.SetRow(head, 0);
        Grid.SetColumn(head, 1);
        both.Children.Add(side);
        both.Children.Add(head);
        right.Children.Insert(place, both);

        head.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        head.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetColumnSpan(name, 3);
        Grid.SetColumn(rank, 0);
        Grid.SetRow(rank, 1);
        Grid.SetColumnSpan(rank, 3);
        rank.Margin = new Thickness(0f, 6f, 0f, 0f);
        OneLine(name);
        state.Draw.Add(() =>
        {
            // Without a face the row is the game's own again but for the rank's place.
            side.Visibility = state.Pool.Count > 0 && state.Model.IsCommitted ? Visibility.Visible : Visibility.Collapsed;
            turns.Visibility = state.Pool.Count > 1 ? Visibility.Visible : Visibility.Hidden;
            count.Text = TaskForcePortraitRules.Count(state.At, state.Pool.Count);
        });
    }

    // A long name stays on one line and is drawn smaller to fit, so the
    // row's height, and with it the window's, does not depend on the name.
    private static void OneLine(StackPanel name)
    {
        try
        {
            var text = name.Children.OfType<TextBlock>().FirstOrDefault(t => BindingOperations.GetBinding(t, TextBlock.TextProperty)?.Path?.Path == "CommanderFullName");
            if (text == null) return;
            int place = name.Children.IndexOf(text);
            name.Children.RemoveAt(place);
            text.TextWrapping = TextWrapping.NoWrap;
            name.Children.Insert(place, new Viewbox { Child = text, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, HorizontalAlignment = HorizontalAlignment.Left });
        }
        catch (Exception ex) { Once("line", "a long commander's name may take two lines", ex); }
    }

    // A section of the window, known by the value that shows and hides it.
    private static Border Section(Grid root, string shownBy) =>
        root.Children.OfType<Border>().FirstOrDefault(b => BindingOperations.GetBinding(b, UIElement.VisibilityProperty)?.Path?.Path == shownBy)
            ?? throw new MissingMemberException("the Service Record's part shown by " + shownBy);

    private static Border Picture(State state, float width, float height, Brush line, Brush back)
    {
        var image = new Image { Stretch = Stretch.UniformToFill, Width = width, Height = height };
        var frame = new Border { BorderBrush = line, BorderThickness = new Thickness(1f), Background = back, Child = image, Width = width + 2f, Height = height + 2f,
            HorizontalAlignment = HorizontalAlignment.Left, ClipToBounds = true };
        frame.MouseLeftButtonUp += (sender, args) => { Turned(state, 1); args.Handled = true; };
        frame.MouseRightButtonUp += (sender, args) => { Turned(state, -1); args.Handled = true; };
        state.Draw.Add(() =>
        {
            image.Source = state.At >= 0 && state.At < state.Pool.Count ? Load(state.Pool[state.At].File) : null;
            frame.ToolTip = state.Pool.Count > 1 ? "Click for the next face, right click for the one before" : null;
        });
        return frame;
    }

    internal static ImageSource Load(string file)
    {
        try { return Singleton<ResourceLoader>.Instance.getNoesisTextureSourceResource(Path.Combine(folder, file), suppressError: true); }
        catch (Exception ex) { Once("load", "a commander's face could not be read", ex); return null; }
    }

    // The nation, the faces it has and the one shown, from the campaign's data.
    private static void Follow(State state)
    {
        var model = state.Model;
        string nation = model.SelectedNationName ?? "";
        IDictionary<string, string> kept = Kept();
        string saved = null;
        if (model.IsCommitted) kept?.TryGetValue(TaskForcePortraitRules.Key, out saved);
        bool moved = nation != state.Nation;
        if (moved || state.Pool.Count == 0)
        {
            state.Nation = nation;
            state.Navy = TaskForcePortraitRules.NavyOf(nation);
            state.Pool = TaskForcePortraitRules.Pool(faces, nation);
        }
        // Confirmed: the saved face (the game has just written the one chosen
        // here); a save from before this has none and gets its name's own.
        if (model.IsCommitted) state.At = TaskForcePortraitRules.Saved(state.Pool, saved, model.CommanderFullName);
        else if (moved || state.At < 0 || state.At >= state.Pool.Count) state.At = TaskForcePortraitRules.First(state.Pool, model.CommanderFullName);
        foreach (Action draw in state.Draw.ToArray()) draw();
    }

    private static void Turned(State state, int step)
    {
        try
        {
            if (NoesisTeardown.InProgress || state.Pool.Count < 2) return;
            state.At = TaskForcePortraitRules.Step(state.At, state.Pool.Count, step);
            if (state.Model.IsCommitted)
            {
                IDictionary<string, string> kept = Kept();
                if (kept != null)
                {
                    kept[TaskForcePortraitRules.Key] = state.Pool[state.At].File;
                    save.Invoke(Campaign(), null);
                }
            }
            else Name(state);
            foreach (Action draw in state.Draw.ToArray()) draw();
        }
        catch (Exception ex) { Once("turn", "the commander's face stays as it is", ex); }
    }

    // The first name that goes with the face, in the setup only.
    private static void Name(State state)
    {
        var model = state.Model;
        if (model.IsCommitted || !model.CanEditCommander || state.At < 0 || state.At >= state.Pool.Count) return;
        List<string> names = null;
        if (state.Navy != null) women.TryGetValue(state.Navy, out names);
        var face = state.Pool[state.At];
        string now = model.FirstName, next = TaskForcePortraitRules.FirstName(face, names, now, state.Given, state.Before, state.Edited);
        if (next == null || next == now) return;
        if (face.Woman) { if (state.Given == null || now != state.Given) state.Before = now; state.Given = next; }
        else { state.Given = null; state.Before = null; }
        ours = true;
        try { model.FirstName = next; }
        finally { ours = false; }
    }

    // The campaign that is open, or null: its class is not public.
    private static IDictionary<string, string> Kept()
    {
        object campaign = Campaign();
        return campaign == null ? null : campaignData.GetValue(campaign) as IDictionary<string, string>;
    }

    private static object Campaign()
    {
        object campaign = campaignNow.GetValue(null);
        return campaign == null || (campaign is UnityEngine.Object held && held == null) ? null : campaign;
    }

    private static void Raise(object model, string property)
    {
        var raise = model.GetType().GetMethod("NotifyPropertyChanged", All, null, new[] { typeof(string) }, null);
        raise?.Invoke(model, new object[] { property });
    }

    private static IEnumerable<object> Inside(object at)
    {
        yield return at;
        if (at is Panel panel) { foreach (object child in panel.Children) foreach (object o in Inside(child)) yield return o; }
        else if (at is Decorator box) { if (box.Child != null) foreach (object o in Inside(box.Child)) yield return o; }
    }

    internal static void Once(string what, string label, Exception ex)
    {
        if (said.Add(what)) Api.LogFailure("Task Force commander faces: " + label, ex);
    }
}
