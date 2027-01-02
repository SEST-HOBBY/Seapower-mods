using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Noesis;
using SeaPower;
using SeapowerUI;
using SeapowerUI.ViewModels;
using Air = Sest.RuntimeFixes.OwnAirLoadsRules;
using Rules = Sest.RuntimeFixes.EncyclopediaLoadsRules;
using Data = System.Collections.Generic.Dictionary<string, System.Collections.Generic.Dictionary<string, string>>;
using Aircraft = SeaPower.Aircraft;
using Camera = UnityEngine.Camera;
using Point = Noesis.Point;
using Rect = Noesis.Rect;
using GameObject = UnityEngine.GameObject;
using Time = UnityEngine.Time;
using Vector3 = UnityEngine.Vector3;

namespace Sest.RuntimeFixes;

public sealed class EncyclopediaLoadsDriver : UnityEngine.MonoBehaviour
{
    private void LateUpdate() => EncyclopediaLoads.Tick();
    private void OnDestroy() => EncyclopediaLoads.Shutdown();
}

// A loadout picked on the aircraft itself, in the main menu's Encyclopedia
// (owner, 2 Jan 2027: "mix and match a loadout"). That Encyclopedia is a small
// mission with the unit in it, so the aircraft is there already; the game's own
// StoreGhosts hangs the draft on it without making the aircraft again. Saving
// goes through OwnAirLoads.cs, so a loadout made here is in every other list.
// The Encyclopedia opened in a battle or a campaign has no aircraft of its own
// and is left alone. Helicopters are another class, which StoreGhosts does not
// take. What a pylon can carry: EncyclopediaLoadsRules.cs.
//
// EncyclopediaLoadouts=0 in [Runtime] leaves it out. Fails closed.
internal static class EncyclopediaLoads
{
    private const string Id = "io.github.sest-hobby.encyclopedia-loadouts";
    private static readonly List<ScreenView> views = new();
    private static ScreenView active;
    private static GameObject host;
    private static UnityEngine.Component ghosts;
    private static bool enabled, failed, dirty, swapping;
    private static string wantedUnit, wantedKey;    // asked for by OpenFor

    private static MethodInfo parse, rebuild, clear, swap;

    internal static void Start(Assembly game)
    {
        if (enabled || failed) return;
        try
        {
            if (!LoadoutLists.Aircraft) throw new InvalidOperationException("OwnAircraftLoadouts is unavailable");
            var maker = GalleryLink.Maker(game, "SeapowerUI.ObjectInformationView");
            Bind(game);
            host = new GameObject("SEST Encyclopedia Loadouts") { hideFlags = UnityEngine.HideFlags.HideAndDontSave };
            UnityEngine.Object.DontDestroyOnLoad(host);
            ghosts = host.AddComponent(rebuild.DeclaringType);
            if (ghosts == null) throw new InvalidOperationException("StoreGhosts could not be created");
            host.AddComponent<EncyclopediaLoadsDriver>();
            Api.Hooks(swap, typeof(EncyclopediaLoads), nameof(BeforeSwap), null, Id);
            Api.Postfix(maker, typeof(EncyclopediaLoads), nameof(AfterMade), Id);
            enabled = true;
            Api.Log("Encyclopedia loadouts installed");
        }
        catch (Exception ex) { Fail(ex); }
    }

    // For a button elsewhere, such as the main menu's LOADOUTS page: opens the
    // Encyclopedia as its own button does, at this aircraft, with the builder
    // open. key: the loadout to start from, or null. False: not possible here.
    internal static bool OpenFor(string unit, string key)
    {
        if (!enabled || MainMenuView.Instance == null || Utils.GetSOP("aircraft", unit)?._objectType != ObjectBase.ObjectType.Aircraft) return false;
        wantedUnit = unit;
        wantedKey = key;
        try { Api.Method(typeof(MainMenuView), "ButtonEncyclopedia_Click", typeof(void), typeof(object), typeof(RoutedEventArgs)).Invoke(MainMenuView.Instance, new object[] { null, null }); }
        catch (Exception ex) { wantedUnit = wantedKey = null; Api.LogFailure("the Encyclopedia could not be opened at " + unit, ex); return false; }
        return true;
    }

    // The main menu's own ENCYCLOPEDIA entry reads LOADOUT EDITOR (owner, 2 Jan 2027).
    // It opens the same Encyclopedia. Started last of the menu's parts: the others
    // find this entry by the binding that the new words replace.
    internal const string MenuText = "LOADOUT EDITOR", MenuTip = "The Encyclopedia: every unit, and \"Build a loadout\" on an aircraft's page";

    internal static void Label(Assembly game, bool wanted)
    {
        if (!enabled || !wanted) { Api.Log("the main menu keeps the word ENCYCLOPEDIA"); return; }
        try
        {
            Api.Postfix(GalleryLink.Maker(game, "SeapowerUI.MainMenuView"), typeof(EncyclopediaLoads), nameof(AfterMenu), Id + ".menu");
            LabelOpenMenu();
            Api.Log("main menu: ENCYCLOPEDIA reads " + MenuText);
        }
        catch (Exception ex) { Api.LogFailure("the main menu keeps the word ENCYCLOPEDIA", ex); }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void LabelOpenMenu() { AfterMenu(MainMenuView.Instance); }

    internal static void AfterMenu(object __instance)
    {
        if (NoesisTeardown.InProgress || !(__instance is UserControl menu) || menu.Content == null) return;
        try
        {
            var entry = ((menu.FindName("scrollViewer") as ScrollViewer)?.Content as Panel)?.Children.OfType<Button>().FirstOrDefault(b =>
                BindingOperations.GetBinding(b, ContentControl.ContentProperty)?.Path?.Path?.Contains("[mainmenuencyclopedia]") == true);
            if (entry == null) return;      // has the words already
            BindingOperations.ClearBinding(entry, ContentControl.ContentProperty);
            entry.Content = MenuText;
            entry.ToolTip = MenuTip;
        }
        catch (Exception ex) { Api.LogFailure("the main menu keeps the word ENCYCLOPEDIA", ex); }
    }

    private static void Bind(Assembly game)
    {
        Type document = Api.Type(game, "SeaPower.AircraftEditor.RawIniDocument");
        Type component = Api.Type(game, "SeaPower.AircraftEditor.StoreGhosts");
        parse = Api.Method(document, "Parse", document, typeof(string));
        rebuild = Api.Method(component, "Rebuild", typeof(void), typeof(Aircraft), document, typeof(string));
        clear = Api.Method(component, "Clear", typeof(void));
        if (!parse.IsStatic || rebuild.IsStatic || clear.IsStatic || !typeof(UnityEngine.Component).IsAssignableFrom(component))
            throw new MissingMemberException("StoreGhosts or RawIniDocument signature");

        swap = Api.Method(typeof(ObjectBase), "swapObject", typeof(ObjectBase), typeof(ObjectBase.ObjectType), typeof(string), typeof(bool), typeof(bool), typeof(bool));
    }

    private static void Clear()
    {
        if (!dirty) return;
        clear.Invoke(ghosts, null);
        dirty = false;
    }

    // Also covers a swap made by the game's Test button while a preview is up.
    internal static void BeforeSwap()
    {
        if (!enabled || swapping || active?.Unit == null) return;
        Guard(() => active.Close());
    }

    private static Aircraft Current() => Singleton<RenderPosition>.InstanceExists()
        ? Singleton<RenderPosition>.Instance.getSelectedObject() as Aircraft : null;

    private static bool Same(Aircraft unit, string id) => unit != null &&
        string.Equals(unit.getObjectIniName(), id, StringComparison.OrdinalIgnoreCase);

    private static void Guard(Action action)
    {
        if (!enabled) return;
        try { action(); }
        catch (Exception ex) { Fail(ex); }
    }

    private static void Fail(Exception ex)
    {
        if (failed) return;
        failed = true;
        Shutdown();
        if (host != null) UnityEngine.Object.Destroy(host);
        Api.LogFailure("Encyclopedia loadouts disabled", ex);
    }

    internal static void Shutdown()
    {
        enabled = false;
        try { Clear(); } catch { }
        if (!NoesisTeardown.InProgress)
        {
            try { active?.Close(); } catch { }
            foreach (var screen in views)
                try { screen.Hide(); } catch { }
        }
        active = null;
        views.Clear();
    }

    internal static void AfterMade(object __instance)
    {
        if (NoesisTeardown.InProgress) return;
        Guard(() =>
        {
            var view = (UserControl)__instance;
            var screen = new ScreenView(view);
            void Loaded()
            {
                if (enabled && !NoesisTeardown.InProgress && !views.Contains(screen)) views.Add(screen);
            }
            view.Loaded += (s, e) => Loaded();
            view.Unloaded += (s, e) => Guard(() =>
            {
                views.Remove(screen);
                if (active == screen) screen.Close();
                if (!NoesisTeardown.InProgress) screen.Hide();
            });
            if (view.IsLoaded) Loaded();
        });
    }

    internal static void Tick()
    {
        if (!enabled) return;
        if (NoesisTeardown.InProgress) { Shutdown(); return; }
        Guard(() =>
        {
            for (int i = views.Count - 1; i >= 0; --i) views[i].Update();
        });
    }

    private const string PanelXaml = @"<Border xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
 xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' Background='#F0161B20' BorderBrush='#FF536272'
 BorderThickness='1' Width='440' Padding='10' Margin='14,0' HorizontalAlignment='Left' VerticalAlignment='Center'>
 <StackPanel TextElement.Foreground='#FFE4E8EC' TextElement.FontSize='12'>
  <DockPanel><Button x:Name='Close' DockPanel.Dock='Right' Height='22' Padding='8,0' FontSize='11' Focusable='False' Content='Close'/>
   <TextBlock x:Name='Title' VerticalAlignment='Center' FontSize='14' FontWeight='Bold' TextTrimming='CharacterEllipsis'/></DockPanel>
  <ScrollViewer x:Name='Scroll' Margin='0,8' MaxHeight='300' VerticalScrollBarVisibility='Auto' HorizontalScrollBarVisibility='Disabled'>
   <StackPanel x:Name='Rows'/></ScrollViewer>
  <DockPanel><TextBlock Text='Name' Width='50' VerticalAlignment='Center'/>
   <Button x:Name='Save' DockPanel.Dock='Right' Height='28' Padding='10,0' Margin='6,0,0,0' FontSize='12' Focusable='False' Content='Save'/>
   <TextBox x:Name='Name' Height='28' Padding='6,2' FontSize='12' MaxLength='40' VerticalContentAlignment='Center'/></DockPanel>
  <TextBlock x:Name='Dates' Foreground='#FFFFD78A' TextWrapping='Wrap' Margin='0,6,0,0'/>
  <TextBlock x:Name='Status' TextWrapping='Wrap' Margin='0,4,0,0'/>
 </StackPanel></Border>";
    private const string RowXaml = @"<DockPanel xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
 xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' Margin='0,2,4,2'>
 <TextBlock x:Name='Where' Width='94' VerticalAlignment='Center'/>
 <ComboBox x:Name='What' Height='28' Padding='6,2' FontSize='12' VerticalContentAlignment='Center'/></DockPanel>";

    private static void Cover(Grid home, FrameworkElement child)
    {
        Grid.SetRowSpan(child, Math.Max(1, home.RowDefinitions.Count));
        Grid.SetColumnSpan(child, Math.Max(1, home.ColumnDefinitions.Count));
        home.Children.Add(child);
    }

    private sealed class ScreenView
    {
        private readonly UserControl view;
        private Button open, save;
        private Grid home, layer;
        private StackPanel rows;
        private TextBox name;
        private TextBlock status, dates;
        private ObjectInformationViewModel model;
        private MuseumEntry currentEntry;
        private string id, startingKey;
        private IniHandler ini;
        private Data data;
        private List<Air.Place> places;
        private Air.Load draft;
        private float deadline;
        private readonly List<(Button Button, Vector3 Point)> markers = new();
        private FrameworkElement over;      // the builder's own panel
        private static bool told;
        internal Aircraft Unit;

        internal ScreenView(UserControl view)
        {
            this.view = view;
            var grid = view.Content as Grid ?? throw new MissingMemberException("the Encyclopedia's page");
            // The end of the row with the search box, over the navigator and the page.
            open = ToolUi.Button("Build a loadout", "Pick stores on the aircraft", () => Guard(Open));
            open.HorizontalAlignment = HorizontalAlignment.Right;
            open.VerticalAlignment = VerticalAlignment.Center;
            open.Height = 26f;
            open.FontSize = 12f;
            open.Padding = new Thickness(12f, 2f, 12f, 2f);
            open.Margin = new Thickness(0f, 0f, 8f, 0f);
            ToolUi.Show(open, false);
            Grid.SetColumnSpan(open, Math.Max(1, grid.ColumnDefinitions.Count));
            grid.Children.Add(open);
        }

        internal void Hide()
        {
            if (open != null) ToolUi.Show(open, false);
            currentEntry = null;
            model = null;
            id = null;
        }

        // Only the window with the navigator: one opened from a link on a page has
        // no row for the button. The game's entry for an aircraft covers helicopters.
        private bool Eligible(out MuseumEntry picked)
        {
            picked = null;
            if (!view.IsVisible || !(view.DataContext is ObjectInformationViewModel vm) || !vm.IsTestMode || !vm.ToggleTreeCommandVisible) return false;
            picked = vm.SelectedMuseumEntry;
            return picked is MuseumAircraftEntry && !string.IsNullOrEmpty(picked.IniRef);
        }

        private Loadout Selection() => model.SelectedLoadout;

        // Once, when the Encyclopedia was opened for an aircraft (OpenFor).
        private void Wanted()
        {
            if (wantedUnit == null || !view.IsVisible || !(view.DataContext is ObjectInformationViewModel vm) || !vm.IsTestMode || !vm.ToggleTreeCommandVisible) return;
            string unit = wantedUnit, key = wantedKey;
            wantedUnit = wantedKey = null;
            var at = ObjectInformationViewModel.ResolveUnitEntry(unit, 0, null);
            if (at == null) { Api.Log("the Encyclopedia has no page for " + unit); return; }
            vm.SelectedMuseumEntry = at;
            vm.Browser.RevealEntry(x => ReferenceEquals(x, at));
            if (key != null && vm.AvailableLoadouts.FirstOrDefault(l => l.Name == key) is Loadout load) vm.SelectedLoadout = load;
            Update();
            if (id != null) Open();
        }

        internal void Update()
        {
            Wanted();
            bool eligible = Eligible(out var picked);
            if (!eligible || !ReferenceEquals(currentEntry, picked) || !ReferenceEquals(model, view.DataContext))
            {
                if (active == this) Close();
                Hide();
                if (!eligible) return;
                model = (ObjectInformationViewModel)view.DataContext;
                currentEntry = picked;
            }
            if (id == null)
            {
                if (Utils.GetSOP("aircraft", picked.IniRef)?._objectType != ObjectBase.ObjectType.Aircraft) return;
                id = picked.IniRef;
                ToolUi.Show(open, true);
            }
            if (active != this) return;
            if (Unit == null && draft == null)
            {
                var now = Current();
                if (Same(now, id)) Begin(now);
                else if (Time.unscaledTime >= deadline)
                {
                    Close();
                    open.ToolTip = "The requested aircraft did not appear. Select it and try again.";
                }
                return;
            }
            if (!Live()) { Close(); return; }
            Position();
        }

        private bool StillHere() => active == this && !NoesisTeardown.InProgress && Eligible(out var picked)
            && ReferenceEquals(currentEntry, picked) && ReferenceEquals(model, view.DataContext);

        private bool Live() => StillHere() && Same(Unit, id) && ReferenceEquals(Current(), Unit)
            && Selection()?.Name == startingKey;

        private void Open()
        {
            if (active == this) { Close(); return; }
            if (!Eligible(out var picked) || !ReferenceEquals(picked, currentEntry) ||
                !ReferenceEquals(model, view.DataContext) || id == null) return;
            active?.Close();
            active = this;
            open.ToolTip = "Waiting for the selected aircraft";
            ToolUi.Set(open, "Cancel");
            var now = Current();
            if (Same(now, id)) { Begin(now); return; }
            Clear();
            deadline = Time.unscaledTime + 10f;
            model.TestCommand.Execute(null);
            // Even synchronous replacement is observed on the next tick.
        }

        private void Begin(Aircraft unit)
        {
            if (!StillHere() || !Same(unit, id)) { Close(); return; }
            Unit = unit;
            startingKey = Selection()?.Name;
            ini = OwnAirLoads.Ini(id) ?? throw new InvalidOperationException("Missing aircraft file " + id);
            data = OwnAirLoads.Data(ini);
            places = Air.Places(data);
            var authors = Air.Loadouts(data);
            // The list starts at "None": then from what the aircraft on show carries.
            string from = string.IsNullOrEmpty(startingKey) || startingKey == "None" ? unit._obp._loadoutVariant : startingKey;
            var own = OwnAirLoads.Of(id).FirstOrDefault(l => l.Key == from);
            draft = own?.Copy() ?? new Air.Load { Unit = id, Base = authors.Contains(from) ? from : authors.FirstOrDefault() };

            // On the game's own screen, also when the Encyclopedia stands in a window of its
            // own. No background on the layer, so empty space still turns the model.
            home = MainGameView.Instance?.Content as Grid ?? throw new MissingMemberException("the game's screen");
            layer = new Grid();
            Cover(home, layer);
            var panel = ToolUi.Parse<Border>(PanelXaml);
            T Find<T>(string key) where T : class => ToolUi.Find<T>(panel, key);
            rows = Find<StackPanel>("Rows");
            name = Find<TextBox>("Name");
            name.Text = draft.Name ?? "";
            var box = name;
            ToolUi.Typing(box);        // or its letters are the game's keys too
            status = Find<TextBlock>("Status");
            dates = Find<TextBlock>("Dates");
            save = Find<Button>("Save");
            ToolUi.Set(Find<TextBlock>("Title"), string.IsNullOrEmpty(currentEntry.DisplayName) ? id : currentEntry.DisplayName);
            var scroll = Find<ScrollViewer>("Scroll");
            scroll.PreviewMouseWheel += (s, e) => Guard(() => { if (!e.Handled) ToolUi.Wheel(scroll, e); });
            var owner = layer;
            Find<Button>("Close").Click += (s, e) => { e.Handled = true; if (layer == owner) Guard(Close); };
            save.Click += (s, e) => { e.Handled = true; if (layer == owner) Guard(Save); };
            open.ToolTip = "Discard unsaved choices";
            ToolUi.Set(open, "Close builder");
            if (places.Count == 0 || !authors.Contains(draft.Base))
            {
                ToolUi.Show(save, false);
                ToolUi.Set(status, "No editable hardpoints or the original loadout is missing.");
            }
            else
            {
                int number = 0;
                foreach (var pylon in Rules.Pylons(data)) Row(++number, pylon);
                ToolUi.Set(status, "Select a marker or a row. Reusing a name replaces your saved loadout.");
                Preview();
            }
            layer.Children.Add(panel);
            over = panel;
            Position();
        }

        private string Weapon(string system, string store) => OwnAirLoads.Weapon(ini, data, system, Rules.Drawn(data, store));

        private void Row(int number, Rules.Pylon pylon)
        {
            var owner = layer;
            var row = ToolUi.Parse<DockPanel>(RowXaml);
            var box = ToolUi.Find<ComboBox>(row, "What");
            var fits = Rules.Fits(data, pylon);
            var labels = fits.Select(f => Rules.Label(f, Weapon)).ToList();
            for (int i = 0; i < fits.Count; i++)
            {
                string label = labels[i];
                if (labels.Count(n => n == label) > 1) label += " (" + fits[i].Author + ")";
                box.Items.Add(label);
            }
            // A saved 2D mix can be outside the author's fits. Preserve it
            // until this row is explicitly changed, without offering it as a fit.
            int current = fits.FindIndex(f => f.Matches(data, draft));
            if (current < 0)
            {
                box.Items.Add("Existing mix (unchanged)");
                current = fits.Count;
            }
            box.SelectedIndex = current;
            double metres = Math.Abs(pylon.Markers[0].Side) * 67;
            string where = number + "   " + (metres < 0.15 ? "Centre" : metres.ToString("0.0", CultureInfo.InvariantCulture) + " m out");
            ToolUi.Set(ToolUi.Find<TextBlock>(row, "Where"), where);
            rows.Children.Add(row);
            bool editing = false;
            box.SelectionChanged += (s, e) =>
            {
                if (editing || owner != layer || box.SelectedIndex < 0 || box.SelectedIndex >= fits.Count || box.SelectedIndex == current) return;
                Guard(() =>
                {
                    if (!Live()) { Close(); return; }
                    int index = box.SelectedIndex;
                    Rules.Choose(data, draft, places, pylon, fits[index]);
                    if (current == fits.Count)
                    {
                        editing = true;
                        box.Items.RemoveAt(current);
                        editing = false;
                    }
                    current = index;
                    Preview();
                    ToolUi.Set(status, where + "  ·  " + labels[index]);
                });
            };
            foreach (var point in pylon.Markers)
            {
                var button = ToolUi.Button(number.ToString(), where, () => Guard(() =>
                {
                    if (owner == layer && Live()) box.IsDropDownOpen = true;
                }));
                button.Width = button.Height = 24f;
                button.Padding = new Thickness(0f);
                button.HorizontalAlignment = HorizontalAlignment.Left;
                button.VerticalAlignment = VerticalAlignment.Top;
                ToolUi.Show(button, false);
                layer.Children.Add(button);
                markers.Add((button, new Vector3((float)point.Side, (float)point.Height, (float)point.Along)));
            }
        }

        private void Position()
        {
            // With the 3D view on another monitor there is no place for the numbers:
            // this layer lies over the map. The rows do the same work.
            Camera camera = Globals._mainGameViewModel?.WorldViewDetached == true ? null : CameraManager.Main;
            var covered = Covered();
            foreach (var marker in markers)
            {
                Vector3 screen = camera == null ? default : camera.WorldToScreenPoint(Unit.transform.TransformPoint(marker.Point));
                bool visible = Rules.Project(screen.x, screen.y, screen.z, UnityEngine.Screen.width, UnityEngine.Screen.height,
                    layer.ActualWidth, layer.ActualHeight, out float x, out float y) && !covered.Any(c => c.Contains(new Point(x, y)));
                ToolUi.Show(marker.Button, visible);
                if (!visible) continue;
                var old = marker.Button.Margin;
                if (Math.Abs(old.Left - (x - 12)) > 0.25f || Math.Abs(old.Top - (y - 12)) > 0.25f)
                    marker.Button.Margin = new Thickness(x - 12, y - 12, 0f, 0f);
            }
        }

        // No marker on top of the builder's panel or the Encyclopedia's window, unless
        // that window stands on the desktop (Pop-Out Windows): its places are not ours.
        private List<Rect> Covered()
        {
            var found = new List<Rect>();
            FrameworkElement window = view;
            for (DependencyObject p = view; p != null; p = (p as FrameworkElement)?.Parent ?? VisualTreeHelper.GetParent(p)) if (p is SeapowerUI.Window w) window = w;
            bool away = PopOutBridge.Contains(view.DataContext);
            // The game moves a window inside its own frame, so the window itself always
            // answers 0,0. The page in it has the true place; its title bar lies above.
            Add(over, 0f);
            if (!away) Add(view, Math.Min(60f, Math.Max(0f, window.ActualHeight - view.ActualHeight)));
            void Add(FrameworkElement e, float above)
            {
                if (e == null || e.ActualWidth <= 0f) return;
                const float half = 12f;        // of a number
                Point a = layer.PointFromScreen(e.PointToScreen(new Point(0f, 0f))), b = layer.PointFromScreen(e.PointToScreen(new Point(e.ActualWidth, e.ActualHeight)));
                found.Add(new Rect(new Point(a.X - half, a.Y - above - half), new Point(b.X + half, b.Y + half)));
            }
            if (!told && layer.ActualWidth > 0f && found.Count > 0)
            {
                told = true;
                Api.Log("Encyclopedia loadouts: numbers on a screen of " + layer.ActualWidth.ToString("0") + " x " + layer.ActualHeight.ToString("0") + ", kept off " + string.Join(" and ", found.Select(r => r.X.ToString("0") + "," + r.Y.ToString("0") + " " + r.Width.ToString("0") + " x " + r.Height.ToString("0")))
                    + (away ? ", the Encyclopedia is on the desktop" : ""));
            }
            return found;
        }

        private void Preview()
        {
            var preview = Rules.PreviewText(data, draft);
            object document = parse.Invoke(null, new object[] { preview.Text })
                ?? throw new InvalidOperationException("Preview INI rejected");
            dirty = true; // allow cleanup even after a partially failed Rebuild
            rebuild.Invoke(ghosts, new object[] { Unit, document, preview.Key });
            var differences = new List<string>();
            foreach (var p in places)
            {
                string raw = Air.Now(data, draft, p);
                if (!raw.StartsWith("DateBased_", StringComparison.Ordinal)) continue;
                string newest = Weapon(p.System, raw);
                string mission = OwnAirLoads.Weapon(ini, data, p.System, raw);
                if (newest != mission) differences.Add(newest + " → " + mission);
                else
                {
                    // Different variants can share a localized display name.
                    string drawn = Rules.Drawn(data, raw).Split('|')[0];
                    string dated = Utils.ResolveDateBasedAmmo(ini, raw.Split('|')[0]) as string;
                    if (!string.IsNullOrEmpty(dated) && dated != drawn) differences.Add(drawn + " → " + dated);
                }
            }
            ToolUi.Set(dates, differences.Count == 0 ? "" : "Preview → 1985 model: " + string.Join(", ", differences.Distinct()));
        }

        private void Save()
        {
            if (!Live()) { Close(); return; }
            string wanted = (name.Text ?? "").Trim();
            if (wanted.Length == 0) { ToolUi.Set(status, "Enter a name first."); return; }
            var load = draft.Copy();
            load.Name = wanted;
            load.Key = OwnAirLoads.Of(id).FirstOrDefault(l => string.Equals(l.Name, wanted, StringComparison.OrdinalIgnoreCase))?.Key;
            load.Deleted = false;
            string why;
            try { why = OwnAirLoads.Save(load); }
            catch (Exception ex) { Api.LogFailure("own aircraft loadouts: not saved", ex); why = "Not saved: the log has the reason."; }
            if (why != null) { ToolUi.Set(status, why); return; }

            // The game's Test button makes the aircraft again with the loadout that is
            // selected, unless the one on show has it by name. After a change under the
            // same name it does, so that name is taken away first.
            Clear();
            swapping = true;
            try
            {
                var made = OwnAirLoads.Show(model.AvailableLoadouts, id, load) ?? throw new InvalidOperationException("Saved loadout unavailable");
                model.SelectedLoadout = made;
                startingKey = load.Key;
                Unit._obp._loadoutVariant = "";
                model.TestCommand.Execute(null);
                Unit = Current();
                if (!Same(Unit, id)) throw new InvalidOperationException("Saved, but the aircraft could not be shown with it");
                draft = load.Copy();
                ini = OwnAirLoads.Ini(id);
                data = OwnAirLoads.Data(ini);
                ToolUi.Set(status, "Saved as " + wanted + ". It is in the lists of every mission and campaign.");
                Position();
            }
            finally { swapping = false; }
        }

        internal void Close()
        {
            if (active != this) return;
            active = null;
            try { Clear(); }
            finally
            {
                if (!NoesisTeardown.InProgress)
                {
                    if (name != null) ToolUi.Typing(name, false);
                    if (home != null && layer != null) home.Children.Remove(layer);
                    ToolUi.Set(open, "Build a loadout");
                    open.ToolTip = "Pick stores on the aircraft";
                }
                markers.Clear();
                home = layer = null;
                over = null;
                rows = null;
                dates = status = null;
                save = null;
                name = null;
                Unit = null;
                startingKey = null;
                draft = null;
                places = null;
                ini = null;
                data = null;
            }
        }
    }
}
