using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Noesis;
using SeaPower;
using SeapowerUI;
using SeapowerUI.ViewModels;
using UnityEngine;

namespace Sest.RuntimeFixes;

// The player's loadouts from the main menu (owner, 2 Jan 2027: "easy access to
// an editor for the loadouts that will be saved persistently").
//
// LOADOUTS, above ENCYCLOPEDIA, opens a page with every aircraft, ship and
// submarine the game has read. At an aircraft it shows MNO's own-loadout panel
// (OwnAirLoadsView.cs), at a ship the game's own stores editor with MNO's line
// of saved loadouts above it (SavedLoadouts.cs). Both write the same two files
// as in a mission, so what is made here is there in battles, scenarios,
// campaigns, GCO and the mission editor, and the other way round. An aeroplane
// can also be taken to the Encyclopedia's builder (EncyclopediaLoads.cs).
//
// No mission is open here and none is needed: the unit files and the lists are
// read while the game starts. A ship is not changed by the page; only a set the
// player saves is kept.
//
// LoadoutsMenuButton=0 leaves the menu as it is. A part that is switched off
// or cannot be had leaves its tab out.
public sealed class LoadoutsPageDriver : MonoBehaviour
{
    private void Update() { if (!LoadoutsPage.Tick()) Destroy(gameObject); }
}

// A ship in the game's editor with no mission and no points behind it.
public sealed class LoadoutsPageShip : MissionEditorStoresViewModel
{
    public LoadoutsPageShip(SimpleObjectParameters ship, string loadout) : base(ship, loadout) { BuildEntries(); }
}

internal static class LoadoutsPage
{
    private const string HarmonyId = "io.github.sest-hobby.loadouts-page";
    internal const string Text = "LOADOUTS", ButtonName = "SestLoadoutsMenuButton";
    internal const string Tip = "Make and keep your own loadouts for aircraft, ships and submarines, for every mission and campaign";
    private const string StoresXaml = "Assets/Scripts/UI/Game/Views/StoresEditorView.xaml", StoresTemplate = "StoresEditorBodyTemplate";
    private static bool stopped;
    private static Page page;

    internal static void Start(Assembly game, bool wanted)
    {
        if (!wanted) { Api.Log("Loadouts menu button off (LoadoutsMenuButton=0)"); return; }
        if (!LoadoutLists.Aircraft && !LoadoutLists.Ships) { Api.Log("no Loadouts button on the main menu: own aircraft loadouts and saved ship loadouts are both off"); return; }
        try
        {
            Api.Postfix(GalleryLink.Maker(game, "SeapowerUI.MainMenuView"), typeof(LoadoutsPage), nameof(AfterMade), HarmonyId);
            AddToOpenMenu();
            Api.Log("Loadouts menu button installed");
        }
        catch (Exception ex) { Stop(ex); }
    }

    private static void Stop(Exception ex)
    {
        if (stopped) return;
        stopped = true;
        Api.LogFailure("no Loadouts button on the main menu; loadouts are made in missions and campaigns as before", ex);
    }

    // The first main menu is made before Keel starts the plugins (GalleryLink.cs).
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void AddToOpenMenu() { Add(MainMenuView.Instance); }
    internal static void AfterMade(object __instance) { if (!stopped) Add(__instance as UserControl); }

    private static void Add(UserControl view)
    {
        if (NoesisTeardown.InProgress || view?.Content == null) return;
        try { Put(view, Open); }
        catch (Exception ex) { Stop(ex); }
    }

    internal static void Put(UserControl view, Action open)
    {
        var list = (view.FindName("scrollViewer") as ScrollViewer)?.Content as Panel ?? throw new MissingMemberException("the main menu's list");
        if (list.Children.OfType<Button>().Any(b => b.Name == ButtonName)) return;
        Button entry = list.Children.OfType<Button>().FirstOrDefault(b =>
            BindingOperations.GetBinding(b, ContentControl.ContentProperty)?.Path?.Path?.Contains("[mainmenuencyclopedia]") == true)
            ?? throw new MissingMemberException("the main menu's encyclopedia entry");
        var ours = new Button { Name = ButtonName, Content = Text, ToolTip = Tip, Focusable = false, Style = entry.Style, FontSize = entry.FontSize };
        ours.Click += (sender, args) => { open(); args.Handled = true; };
        list.Children.Insert(list.Children.IndexOf(entry), ours);
    }

    private static void Open()
    {
        var menu = Singleton<MenuSystemViewModel>.Instance;
        if (!(menu.CurrentWindow is MainMenuView)) return;      // the second click of a double click
        try
        {
            var units = Units();
            if (units.Count == 0) { Api.Log("Loadouts page not opened: the game has not read its units yet"); return; }
            var next = new Page(units, LoadoutLists.Aircraft, LoadoutLists.Ships ? Template() : null, menu.CurrentWindow);
            menu.CurrentWindow = next.Root;
            page = next;
            new GameObject("SEST Loadouts page") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<LoadoutsPageDriver>();
            Api.Log("Loadouts page opened: " + units.Count(u => u.Aircraft) + " aircraft, " + units.Count(u => !u.Aircraft) + " ships and submarines");
        }
        catch (Exception ex) { Api.LogFailure("the Loadouts page could not be opened", ex); }
    }

    // False once the page is gone.
    internal static bool Tick()
    {
        if (page == null || NoesisTeardown.InProgress || !Singleton<MenuSystemViewModel>.InstanceExists() || !ReferenceEquals(Singleton<MenuSystemViewModel>.Instance.CurrentWindow, page.Root)) { page = null; return false; }
        if (Input.GetKeyDown(KeyCode.Escape)) { page.Back(); return false; }
        page.Line();
        return true;
    }

    // ---- what the game has read

    internal static List<LoadoutsPageRules.Unit> Units()
    {
        var found = new List<LoadoutsPageRules.Unit>();
        var data = Singleton<UnitMetadataProvider>.Instance?.UnitData;
        if (data == null) return found;
        foreach (var value in data.Values)
        {
            SimpleObjectParameters unit = value.Item2;
            if (unit == null || unit.IsLoadoutUnit || Hidden(unit)) continue;
            bool aircraft = unit._objectType == ObjectBase.ObjectType.Aircraft || unit._objectType == ObjectBase.ObjectType.Helicopter;
            if (aircraft ? unit._loadouts == null || unit._loadouts.Count == 0 : !Arms(unit)) continue;
            found.Add(new LoadoutsPageRules.Unit { Ini = unit._objectIniName, Name = NameOf(unit), Nation = unit._defaultNation, Aircraft = aircraft });
        }
        return LoadoutsPageRules.Order(found);
    }

    // "F/A-18F Block III", where the class name is F/A-18F for all of them.
    internal static string NameOf(SimpleObjectParameters unit) => string.IsNullOrWhiteSpace(unit.DefaultName) ? unit.ClassName : unit.DefaultName;

    // As the game leaves them out of both its encyclopedia and its mission editor.
    private static bool Hidden(SimpleObjectParameters unit) =>
        unit._hiddenIn != null && unit._hiddenIn.Contains(ObjectBase.HiddenIn.Encyclopedia) && unit._hiddenIn.Contains(ObjectBase.HiddenIn.MissionEditor);

    // A ship whose missiles or torpedoes a set can hold (SavedLoadouts.cs).
    private static bool Arms(SimpleObjectParameters unit) =>
        (unit._objectType == ObjectBase.ObjectType.Vessel || unit._objectType == ObjectBase.ObjectType.Submarine) && unit.OnboardAmmunition.Any(a =>
            a?.Ammunition != null && (a.Ammunition._type == Ammunition.Type.Missile || a.Ammunition._type == Ammunition.Type.Torpedo || a.Ammunition._type == Ammunition.Type.ASROC));

    // The game's editor, as its own windows use it; its mission editor, which opens from this menu, has it too.
    private static DataTemplate Template()
    {
        try { return ((ResourceDictionary)Noesis.GUI.LoadXaml(StoresXaml))[StoresTemplate] as DataTemplate ?? throw new MissingMemberException(StoresTemplate); }
        catch (Exception ex) { Api.LogFailure("the Loadouts page has no ships: the game's stores editor could not be read", ex); return null; }
    }

    private static string NationName(string nation) => nation == null ? "" :
        Singleton<LanguageResourceHandler>.Instance?.getText("Nations", nation, logError: false, verboseError: false) is string name && name.Length > 0 ? name : nation;

    // ---- the page

    internal const string PageXaml = @"<UserControl xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
<Grid Margin='60,40'><Grid.ColumnDefinitions><ColumnDefinition Width='420'/><ColumnDefinition Width='20'/><ColumnDefinition Width='*' MaxWidth='900'/></Grid.ColumnDefinitions>
<Grid.RowDefinitions><RowDefinition Height='Auto'/><RowDefinition Height='*'/><RowDefinition Height='Auto'/></Grid.RowDefinitions>
<Border Grid.ColumnSpan='3' Background='#F0161B20' Padding='20,12' Margin='0,0,0,12'><DockPanel><TextBlock Text='LOADOUTS' FontSize='26' Foreground='#FFE4E8EC' VerticalAlignment='Center'/>
<TextBlock Margin='24,2,0,0' FontSize='14' Foreground='#FFB4BEC8' TextWrapping='Wrap' VerticalAlignment='Center' Text='What you save here is there in every mission and campaign, in GCO and in the mission editor.'/></DockPanel></Border>
<Border Grid.Row='1' Background='#F0161B20' Padding='14'><DockPanel TextElement.Foreground='#FFE4E8EC' TextElement.FontSize='14'>
<Grid DockPanel.Dock='Top' Margin='0,0,0,10'><Grid.ColumnDefinitions><ColumnDefinition Width='*'/><ColumnDefinition Width='6'/><ColumnDefinition Width='*'/></Grid.ColumnDefinitions>
<ToggleButton x:Name='Air' Height='30' Padding='6,2' Focusable='False' Content='Aircraft'/><ToggleButton x:Name='Sea' Grid.Column='2' Height='30' Padding='6,2' Focusable='False' Content='Ships and submarines'/></Grid>
<DockPanel DockPanel.Dock='Top' Margin='0,0,0,6'><TextBlock Text='Search' Width='70' VerticalAlignment='Center'/><TextBox x:Name='Search' Height='28' Padding='6,2' MaxLength='60' VerticalContentAlignment='Center'/></DockPanel>
<DockPanel DockPanel.Dock='Top' Margin='0,0,0,6'><TextBlock Text='Nation' Width='70' VerticalAlignment='Center'/><ComboBox x:Name='Nation' Height='28' Padding='6,2' VerticalContentAlignment='Center'/></DockPanel>
<CheckBox x:Name='Mine' DockPanel.Dock='Top' Margin='0,2,0,8' Focusable='False' Content='Only those I have saved loadouts for'/>
<TextBlock x:Name='Count' DockPanel.Dock='Bottom' Margin='0,8,0,0' FontSize='12' TextWrapping='Wrap' Opacity='0.85'/>
<ListBox x:Name='Units' Background='Transparent' BorderThickness='0' ScrollViewer.HorizontalScrollBarVisibility='Disabled'/></DockPanel></Border>
<Border x:Name='Editor' Grid.Row='1' Grid.Column='2' Background='#F0161B20' Padding='14'><Grid TextElement.Foreground='#FFE4E8EC' TextElement.FontSize='14'>
<TextBlock x:Name='Hint' Text='Pick an aircraft or a ship on the left.' FontSize='16' Opacity='0.85' HorizontalAlignment='Center' VerticalAlignment='Center'/>
<DockPanel x:Name='AirSide' Visibility='Collapsed'><DockPanel x:Name='ModelRow' DockPanel.Dock='Top' Margin='0,0,0,12'><Button x:Name='Model' DockPanel.Dock='Right' Height='28' Margin='12,0,0,0' Padding='12,2' FontSize='13' Focusable='False' Content='Open on the 3D model'/>
<TextBlock FontSize='12' TextWrapping='Wrap' VerticalAlignment='Center' Opacity='0.85' Text='Pick the weapons from the lists here, or hang them on the aircraft itself in the Encyclopedia. Save first: changes that are not saved stay behind.'/></DockPanel>
<Border x:Name='AirHost'/></DockPanel>
<DockPanel x:Name='SeaHost' Visibility='Collapsed'><TextBlock x:Name='SeaTitle' DockPanel.Dock='Top' FontSize='18' FontWeight='Bold' TextTrimming='CharacterEllipsis'/>
<TextBlock DockPanel.Dock='Top' Margin='0,4,0,8' FontSize='12' TextWrapping='Wrap' Opacity='0.85' Text='Set the missiles and torpedoes, then save them under a name. In a mission or campaign, Load puts them aboard by the rules of that place: its points, years and stocks.'/>
<DockPanel x:Name='VariantRow' DockPanel.Dock='Top' Margin='0,0,0,6'><TextBlock Text='Fitted as' Width='96' FontSize='12' VerticalAlignment='Center'/><ComboBox x:Name='Variant' Height='28' Padding='6,2' FontSize='12' VerticalContentAlignment='Center'/></DockPanel>
<ScrollViewer x:Name='SeaScroll' VerticalScrollBarVisibility='Auto' HorizontalScrollBarVisibility='Disabled'><ContentControl x:Name='Stores' Focusable='False' Margin='0,0,10,0'/></ScrollViewer></DockPanel>
</Grid></Border>
<Button x:Name='Back' Grid.Row='2' Height='36' Margin='0,12,0,0' FontSize='18' Focusable='False' Content='Back'/>
</Grid></UserControl>";

    internal sealed class Page
    {
        internal readonly UserControl Root = ToolUi.Parse<UserControl>(PageXaml);
        private readonly List<LoadoutsPageRules.Unit> units;
        private readonly object before;
        private readonly DataTemplate stores;
        private readonly ToggleButton air, sea;
        private readonly TextBox search;
        private readonly ComboBox nation, variant;
        private readonly CheckBox mine;
        private readonly TextBlock count, hint, seaTitle;
        private readonly ListBox list;
        private readonly Border airHost;
        private readonly DockPanel airSide, modelRow, seaHost, variantRow;
        private readonly ContentControl shown;
        private readonly OwnAirLoadsView.Builder builder;
        private List<LoadoutsPageRules.Unit> offered = new List<LoadoutsPageRules.Unit>();
        private List<string> nations = new List<string>(), variants = new List<string>();
        private LoadoutsPageRules.Unit picked;
        private bool filling, aircraft, waiting;

        internal Page(List<LoadoutsPageRules.Unit> units, bool withAircraft, DataTemplate stores, object before)
        {
            this.units = units; this.stores = stores; this.before = before;
            air = F<ToggleButton>("Air"); sea = F<ToggleButton>("Sea"); search = F<TextBox>("Search"); nation = F<ComboBox>("Nation"); variant = F<ComboBox>("Variant");
            mine = F<CheckBox>("Mine"); count = F<TextBlock>("Count"); hint = F<TextBlock>("Hint"); seaTitle = F<TextBlock>("SeaTitle"); list = F<ListBox>("Units");
            airHost = F<Border>("AirHost"); airSide = F<DockPanel>("AirSide"); modelRow = F<DockPanel>("ModelRow"); seaHost = F<DockPanel>("SeaHost"); variantRow = F<DockPanel>("VariantRow"); shown = F<ContentControl>("Stores");
            if (withAircraft) { builder = new OwnAirLoadsView.Builder(Marks); airHost.Child = builder.Panel; }
            if (stores != null) shown.ContentTemplate = stores;
            ToolUi.Show(air, withAircraft); ToolUi.Show(sea, stores != null);
            air.Click += (s, e) => { e.Handled = true; Act(() => Side(true)); };
            sea.Click += (s, e) => { e.Handled = true; Act(() => Side(false)); };
            ToolUi.Typing(search);
            search.TextChanged += (s, e) => Filter();
            nation.SelectionChanged += (s, e) => Filter();
            mine.Click += (s, e) => Filter();
            list.SelectionChanged += (s, e) => { if (!filling && list.SelectedIndex >= 0 && list.SelectedIndex < offered.Count) { var u = offered[list.SelectedIndex]; Act(() => Pick(u)); } };
            variant.SelectionChanged += (s, e) => { if (!filling && variant.SelectedIndex >= 0) Act(() => Ship(variants[variant.SelectedIndex])); };
            F<Button>("Model").Click += (s, e) => { e.Handled = true; Act(OnModel); };
            F<Button>("Back").Click += (s, e) => { e.Handled = true; Back(); };
            Side(withAircraft);
        }

        private T F<T>(string name) where T : class => ToolUi.Find<T>(Root, name);
        private void Filter() { if (!filling) Act(Fill); }
        private void Act(Action act)
        {
            try { act(); }
            catch (Exception ex) { Api.LogFailure("Loadouts page", ex); ToolUi.Set(count, "That did not work; the log has the reason."); }
        }

        internal void Back() { Singleton<MenuSystemViewModel>.Instance.CurrentWindow = before; }

        private void Side(bool wantAircraft)
        {
            aircraft = wantAircraft;
            air.IsChecked = aircraft; sea.IsChecked = !aircraft;
            filling = true;
            nations = LoadoutsPageRules.Nations(units, aircraft).OrderBy(NationName, StringComparer.OrdinalIgnoreCase).ToList();
            nation.Items.Clear();
            nation.Items.Add("All nations");
            foreach (string n in nations) nation.Items.Add(NationName(n));
            nation.SelectedIndex = 0;
            filling = false;
            Editor(null);
            Fill();
        }

        private static int Saved(LoadoutsPageRules.Unit u) => u.Aircraft ? OwnAirLoads.Of(u.Ini).Count : SavedLoadouts.Count(u.Ini);

        private void Fill()
        {
            string from = nation.SelectedIndex > 0 ? nations[nation.SelectedIndex - 1] : null;
            offered = LoadoutsPageRules.Find(units, aircraft, from, search.Text, mine.IsChecked == true ? u => Saved(u) > 0 : (Func<LoadoutsPageRules.Unit, bool>)null);
            filling = true;
            list.Items.Clear();
            foreach (var u in offered) list.Items.Add(Row(u));
            list.SelectedIndex = picked == null ? -1 : offered.IndexOf(picked);
            filling = false;
            ToolUi.Set(count, LoadoutsPageRules.Count(offered.Count, aircraft));
        }

        private static string Row(LoadoutsPageRules.Unit u) { int n = Saved(u); return n == 0 ? u.Line : u.Line + "   · " + n + " saved"; }

        // After a save or a delete: the numbers in the list.
        private void Marks() { Act(Fill); }

        private void Editor(LoadoutsPageRules.Unit unit)
        {
            picked = unit;
            ToolUi.Show(hint, unit == null);
            ToolUi.Show(airSide, unit != null && unit.Aircraft);
            ToolUi.Show(modelRow, unit != null && unit.Aircraft && EncyclopediaLoads.Takes(unit.Ini));
            ToolUi.Show(seaHost, unit != null && !unit.Aircraft);
            if (unit == null || unit.Aircraft) { shown.Content = null; waiting = false; }
        }

        private void Pick(LoadoutsPageRules.Unit unit)
        {
            if (ReferenceEquals(unit, picked)) return;
            Editor(unit);
            if (unit.Aircraft) { builder.Edit(unit.Ini); return; }
            var ship = Utils.GetSOP("vessels", unit.Ini);
            ToolUi.Set(seaTitle, unit.Line);
            variants = ship._loadouts == null || ship._loadouts.Count == 0 ? new List<string> { "Default" } : ship._loadouts.Keys.ToList();
            filling = true;
            variant.Items.Clear();
            foreach (string v in variants) variant.Items.Add(new Loadout(v).DisplayName);
            variant.SelectedIndex = 0;
            filling = false;
            ToolUi.Show(variantRow, variants.Count > 1);
            Ship(variants[0]);
        }

        // The same saved loadouts on the aircraft itself. Its way back is the main menu.
        private void OnModel()
        {
            if (picked == null || !EncyclopediaLoads.OpenFor(picked.Ini, builder.Chosen)) ToolUi.Set(count, "The Encyclopedia could not be opened at this aircraft.");
        }

        private void Ship(string loadout)
        {
            shown.Content = new LoadoutsPageShip(Utils.GetSOP("vessels", picked.Ini), loadout);
            waiting = true;
        }

        // MNO's line of saved loadouts, as soon as the editor is laid out: the
        // handlers that put it there in a mission start with the first mission.
        internal void Line()
        {
            if (!waiting) return;
            var groups = Groups(shown);
            if (groups == null || groups.DataContext == null) return;
            waiting = false;
            Act(() => SavedLoadouts.Seen(groups, Marks));
        }

        private static ItemsControl Groups(DependencyObject at)
        {
            for (int i = 0, n = VisualTreeHelper.GetChildrenCount(at); i < n; i++)
            {
                var child = VisualTreeHelper.GetChild(at, i) as DependencyObject;
                if (child is ItemsControl c && BindingOperations.GetBinding(c, ItemsControl.ItemsSourceProperty)?.Path?.Path == "Groups") return c;
                if (child != null && Groups(child) is ItemsControl found) return found;
            }
            return null;
        }
    }
}
