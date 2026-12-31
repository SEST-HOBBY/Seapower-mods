using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Noesis;
using SeaPower;
using SeapowerUI;
using SeapowerUI.ViewModels;
using Path = System.IO.Path;

namespace Sest.RuntimeFixes;

// The commander's face where the commander is made (owner, 31 Dec 2026:
// "There doesn't appear to be a way to choose your commander or captain for
// the classic campaigns, the task force campaigns"). The game sets the
// commander on a campaign's start page in the Campaigns menu, in the box
// "Commander Setup" (nation, service, rank, one name box, Random), and opens
// the campaign with the commander confirmed: the Service Record's own setup
// page, where TaskForcePortrait put the choice, is not shown any more.
//   * In that box: "Choose a face", the face and "<  2 / 7  >", left of the
//     game's own fields. It follows the nation chosen above it.
//   * A woman's face gives a woman's first name while the name is one the
//     game drew (its standard name or Random); a typed name is never changed.
//   * Play: the face goes into the new campaign's saved data under the same
//     key the Service Record reads (TaskForcePortraitRules.Key).
// The box is made from a template each time a campaign is picked in the list,
// so it is looked for after the menu has laid itself out, by the name box's
// binding. Anything not built as expected leaves the box as the game makes it.
internal static class TaskForceStartFace
{
    private const string HarmonyId = "io.github.sest-hobby.task-force-portrait-start";
    private const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    private const string Mark = "SestTaskForceStartFace";
    // The game's own fields keep the width its layout gives them at most.
    internal const float FieldsMost = 800f;

    private sealed class Pick
    {
        internal LinearCampaignTaskForceCampaignSetupViewModel Model;
        internal List<TaskForcePortraitRules.Face> Pool = new List<TaskForcePortraitRules.Face>();
        internal string Nation, Navy, Given, Before;
        internal int At = -1;
        internal bool Edited, Heard;
        internal Action Draw;
    }

    private static readonly ConditionalWeakTable<object, Pick> picks = new ConditionalWeakTable<object, Pick>();
    private static int naming;      // the game is setting a name
    private static bool ours;       // this code is setting one
    private static FieldInfo campaignPath;
    private static PropertyInfo menuSetup;
    // What Play staged: the campaign's file and the face for its commander.
    private static string stagedPath, stagedFile;

    internal static void Start(Assembly game)
    {
        try
        {
            Hook(game);
            Api.Log("Task Force commander faces: the choice is on the campaign's start page too");
        }
        catch (Exception ex) { Api.LogFailure("Task Force commander faces: no choice of face on the campaign's start page; a click on the face in the Service Record still changes it", ex); }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Hook(Assembly game)
    {
        MethodInfo[] at = Find(game);
        Api.Postfix(at[0], typeof(TaskForceStartFace), nameof(AfterPicked), HarmonyId);
        Api.Hooks(at[1], typeof(TaskForceStartFace), nameof(BeforeNamed), nameof(AfterNamed), HarmonyId, nameof(NamedEnds));
        Api.Hooks(at[2], typeof(TaskForceStartFace), nameof(BeforeNamed), nameof(AfterNamed), HarmonyId, nameof(NamedEnds));
        Api.Postfix(at[3], typeof(TaskForceStartFace), nameof(AfterStaged), HarmonyId);
        Api.Postfix(at[4], typeof(TaskForceStartFace), nameof(AfterSeeded), HarmonyId);
    }

    // The game's members this stands on, all or none: the menu taking a
    // campaign's setup, the two ways the setup names a commander, Play staging
    // the commander, and the new campaign's saved data being filled.
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static MethodInfo[] Find(Assembly game)
    {
        Type setup = typeof(LinearCampaignTaskForceCampaignSetupViewModel), menu = typeof(CampaignMenuViewModel);
        MethodInfo M(Type t, string name, params Type[] args) => t.GetMethod(name, All, null, args, null) ?? throw new MissingMethodException(t.FullName, name);
        menuSetup = menu.GetProperty("CampaignSetup", All) ?? throw new MissingMemberException(menu.FullName, "CampaignSetup");
        MethodInfo picked = menuSetup.GetSetMethod(true) ?? throw new MissingMethodException(menu.FullName, "set_CampaignSetup");
        if (menuSetup.PropertyType != setup) throw new MissingMemberException(menu.FullName, "CampaignSetup (the Task Force setup)");
        MethodInfo random = M(setup, "RandomizeCommanderName"), nation = M(setup, "SetSelectedNation", typeof(LinearCampaignTaskForceCommanderNation), typeof(bool));
        MethodInfo staged = M(setup, "StageForCampaign", typeof(bool));
        campaignPath = setup.GetField("_campaignPath", All) ?? throw new MissingFieldException(setup.FullName, "_campaignPath");
        if (campaignPath.FieldType != typeof(string)) throw new MissingFieldException(setup.FullName, "_campaignPath (a text)");
        Type rules = Api.Type(game, "SeapowerUI.ViewModels.LinearCampaignTaskForceDifficultyRules");
        MethodInfo seeded = rules.GetMethod("SeedPersistentDataForNewCampaign", All, null, new[] { typeof(IniHandler), typeof(string), typeof(IDictionary<string, string>) }, null)
            ?? throw new MissingMethodException(rules.FullName, "SeedPersistentDataForNewCampaign");
        if (!seeded.IsStatic || seeded.ReturnType != typeof(bool)) throw new MissingMethodException(rules.FullName, "SeedPersistentDataForNewCampaign (static, a yes or no)");
        if (setup.GetProperty("CommanderName", All)?.GetSetMethod(true) == null || setup.GetProperty("SelectedNation", All) == null || setup.GetProperty("CanBegin", All) == null)
            throw new MissingMemberException(setup.FullName, "CommanderName, SelectedNation, CanBegin");
        if (typeof(CampaignMenuView).GetField("Instance", All)?.IsStatic != true) throw new MissingFieldException(typeof(CampaignMenuView).FullName, "Instance");
        return new[] { picked, random, nation, staged, seeded };
    }

    // A campaign was picked in the list: its setup's box is made by the next layout.
    internal static void AfterPicked(object __instance)
    {
        try
        {
            if (NoesisTeardown.InProgress || __instance == null) return;
            var model = menuSetup.GetValue(__instance) as LinearCampaignTaskForceCampaignSetupViewModel;
            CampaignMenuView view = CampaignMenuView.Instance;
            if (model == null || view == null || !model.IsCommanderEnabled) return;
            Await(view, model, __instance);
        }
        catch (Exception ex) { TaskForcePortrait.Once("start picked", "no choice of face on the campaign's start page", ex); }
    }

    private static void Await(CampaignMenuView view, LinearCampaignTaskForceCampaignSetupViewModel model, object menu)
    {
        int tries = 0;
        Noesis.EventHandler laid = null;
        laid = (sender, args) =>
        {
            bool done = true;
            try
            {
                if (NoesisTeardown.InProgress || !ReferenceEquals(menuSetup.GetValue(menu), model)) return;
                done = Add(view, model) || ++tries >= 300;
            }
            catch (Exception ex) { TaskForcePortrait.Once("start add", "the Commander Setup box keeps the game's layout, without the choice of face", ex); }
            finally { if (done) view.LayoutUpdated -= laid; }
        };
        view.LayoutUpdated += laid;
    }

    // The box, once it is there: true when there is nothing more to wait for.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool Add(CampaignMenuView view, LinearCampaignTaskForceCampaignSetupViewModel model)
    {
        TextBox box = Under(view).OfType<TextBox>().FirstOrDefault(t => ReferenceEquals(t.DataContext, model)
            && BindingOperations.GetBinding(t, TextBox.TextProperty)?.Path?.Path == "CommanderName");
        if (box == null) return false;
        // Name box -> its row -> the fields' column -> the game's 800 wide grid -> the box's stack.
        var fields = Up(Up(Up(box))) as Grid;
        var stack = fields == null ? null : Up(fields) as StackPanel;
        if (fields == null || stack == null) return Mark.Equals((Up(fields) as FrameworkElement)?.Tag) ? true : throw new MissingMemberException("the Commander Setup box's fields");
        if (fields.ColumnDefinitions.Count != 3) throw new MissingMemberException("the Commander Setup box's fields (three columns)");

        Pick pick = picks.GetValue(model, m => new Pick { Model = (LinearCampaignTaskForceCampaignSetupViewModel)m });
        Brush line = view.TryFindResource("Brush.Border.Normal") as Brush, back = view.TryFindResource("Brush.Button.Background") as Brush,
            text = view.TryFindResource("Brush.Foreground.Normal") as Brush;

        var image = new Image { Stretch = Stretch.UniformToFill, Width = 80f, Height = 100f };
        var frame = new Border { BorderBrush = line, BorderThickness = new Thickness(1f), Background = back, Child = image, Width = 82f, Height = 102f,
            HorizontalAlignment = HorizontalAlignment.Left, ClipToBounds = true };
        frame.MouseLeftButtonUp += (sender, args) => { Turned(pick, 1); args.Handled = true; };
        frame.MouseRightButtonUp += (sender, args) => { Turned(pick, -1); args.Handled = true; };
        // The panel is 82 wide: two 18 wide arrows leave 46 for "26 / 26" (about
        // 34 at this size). With 26 wide arrows the right one covered the count.
        var count = new TextBlock { FontSize = 11f, Foreground = text, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        Button Turn(string face, int step, HorizontalAlignment side)
        {
            var b = new Button { Content = face, Width = 18f, MinWidth = 18f, Height = 22f, Padding = new Thickness(0f), FontSize = 12f, Focusable = false, HorizontalAlignment = side,
                ToolTip = step > 0 ? "Next face" : "Previous face" };
            b.Click += (sender, args) => { Turned(pick, step); args.Handled = true; };
            return b;
        }
        var turns = new Grid { Margin = new Thickness(0f, 4f, 0f, 0f) };
        turns.Children.Add(Turn("<", -1, HorizontalAlignment.Left));
        turns.Children.Add(count);
        turns.Children.Add(Turn(">", 1, HorizontalAlignment.Right));
        var side = new StackPanel { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0f, 0f, 16f, 0f), Width = 82f };
        side.Children.Add(new TextBlock { Text = "Choose a face", FontSize = 12f, Foreground = text, Margin = new Thickness(0f, 0f, 0f, 4f) });
        side.Children.Add(frame);
        side.Children.Add(turns);

        // The game's grid is 800 wide, or the box's width when that is less:
        // beside the face it takes what is left, and still 800 at most.
        var both = new Grid { Tag = Mark, HorizontalAlignment = HorizontalAlignment.Stretch };
        both.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        both.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1f, GridUnitType.Star), MaxWidth = FieldsMost });
        int place = stack.Children.IndexOf(fields);
        stack.Children.RemoveAt(place);
        fields.ClearValue(FrameworkElement.MaxWidthProperty);
        fields.Width = float.NaN;
        fields.HorizontalAlignment = HorizontalAlignment.Stretch;
        Grid.SetColumn(fields, 1);
        both.Children.Add(side);
        both.Children.Add(fields);
        stack.Children.Insert(place, both);

        pick.Draw = () =>
        {
            bool some = pick.Pool.Count > 0;
            side.Visibility = some ? Visibility.Visible : Visibility.Collapsed;
            turns.Visibility = pick.Pool.Count > 1 ? Visibility.Visible : Visibility.Hidden;
            count.Text = TaskForcePortraitRules.Count(pick.At, pick.Pool.Count);
            image.Source = some && pick.At >= 0 && pick.At < pick.Pool.Count ? TaskForcePortrait.Load(pick.Pool[pick.At].File) : null;
            frame.ToolTip = pick.Pool.Count > 1 ? "Click for the next face, right click for the one before" : null;
        };
        if (!pick.Heard)
        {
            pick.Heard = true;
            model.PropertyChanged += (sender, args) =>
            {
                // A name that neither the game nor this code set was typed.
                if (args.PropertyName == "CommanderName" && !ours && naming == 0) pick.Edited = true;
            };
        }
        Follow(pick);
        Name(pick);
        return true;
    }

    internal static void BeforeNamed() { naming++; }

    internal static Exception NamedEnds(Exception __exception) { if (naming > 0) naming--; return __exception; }

    // The game has drawn a name (Random, or another nation's standard one):
    // it counts as the game's again, and a woman's face takes its own first name.
    internal static void AfterNamed(object __instance)
    {
        try
        {
            if (__instance == null || !picks.TryGetValue(__instance, out Pick pick)) return;
            pick.Edited = false; pick.Given = null; pick.Before = null;
            Follow(pick);
            Name(pick);
        }
        catch (Exception ex) { TaskForcePortrait.Once("start named", "the commander's name is as the game drew it", ex); }
    }

    // Play: the game stages the commander for the campaign it is about to open.
    internal static void AfterStaged(object __instance)
    {
        try
        {
            stagedPath = null; stagedFile = null;
            if (__instance == null || !picks.TryGetValue(__instance, out Pick pick) || !pick.Model.CanBegin || pick.At < 0 || pick.At >= pick.Pool.Count) return;
            stagedPath = campaignPath.GetValue(__instance) as string;
            stagedFile = pick.Pool[pick.At].File;
        }
        catch (Exception ex) { TaskForcePortrait.Once("start staged", "the face chosen on the start page is not carried into the campaign", ex); }
    }

    // The new campaign's saved data is filled: the face goes in with it.
    internal static void AfterSeeded(string __1, IDictionary<string, string> __2, bool __result)
    {
        try
        {
            if (!__result || __2 == null || stagedPath == null || !TaskForcePortraitRules.SamePath(stagedPath, __1)) return;
            __2[TaskForcePortraitRules.Key] = stagedFile;
            stagedPath = null; stagedFile = null;
        }
        catch (Exception ex) { TaskForcePortrait.Once("start seeded", "the face chosen on the start page is not kept in the campaign's save", ex); }
    }

    // The nation and its faces; another nation starts at its name's own face.
    private static void Follow(Pick pick)
    {
        string nation = pick.Model.SelectedNation?.Nation ?? "";
        if (nation != pick.Nation || pick.Pool.Count == 0)
        {
            pick.Nation = nation;
            pick.Navy = TaskForcePortraitRules.NavyOf(nation);
            pick.Pool = TaskForcePortraitRules.Pool(TaskForcePortrait.faces, nation);
            pick.At = TaskForcePortraitRules.First(pick.Pool, pick.Model.CommanderName);
        }
        else if (pick.At < 0 || pick.At >= pick.Pool.Count) pick.At = TaskForcePortraitRules.First(pick.Pool, pick.Model.CommanderName);
        pick.Draw?.Invoke();
    }

    private static void Turned(Pick pick, int step)
    {
        try
        {
            if (NoesisTeardown.InProgress || pick.Pool.Count < 2) return;
            pick.At = TaskForcePortraitRules.Step(pick.At, pick.Pool.Count, step);
            Name(pick);
            pick.Draw?.Invoke();
        }
        catch (Exception ex) { TaskForcePortrait.Once("start turn", "the commander's face stays as it is", ex); }
    }

    // The first name that goes with the face: the name box holds the whole name.
    private static void Name(Pick pick)
    {
        if (pick.At < 0 || pick.At >= pick.Pool.Count) return;
        List<string> names = null;
        if (pick.Navy != null) TaskForcePortrait.women.TryGetValue(pick.Navy, out names);
        string whole = pick.Model.CommanderName ?? "";
        string now = TaskForcePortraitRules.FirstOf(whole);
        string next = TaskForcePortraitRules.FirstName(pick.Pool[pick.At], names, now, pick.Given, pick.Before, pick.Edited);
        if (next == null || next == now) return;
        if (pick.Pool[pick.At].Woman) { if (pick.Given == null || now != pick.Given) pick.Before = now; pick.Given = next; }
        else { pick.Given = null; pick.Before = null; }
        ours = true;
        try { pick.Model.CommanderName = TaskForcePortraitRules.WithFirst(whole, next); }
        finally { ours = false; }
    }

    private static DependencyObject Up(DependencyObject at) => at == null ? null : VisualTreeHelper.GetParent(at);

    private static IEnumerable<DependencyObject> Under(DependencyObject at)
    {
        int count = VisualTreeHelper.GetChildrenCount(at);
        for (int i = 0; i < count; i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(at, i);
            if (child == null) continue;
            yield return child;
            foreach (DependencyObject below in Under(child)) yield return below;
        }
    }
}
