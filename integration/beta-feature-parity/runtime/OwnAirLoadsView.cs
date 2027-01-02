using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Noesis;
using SeaPower;
using SeapowerUI.ViewModels;

namespace Sest.RuntimeFixes;

// "Own loadout": a button at every list of an aircraft's loadouts (the flight
// deck, the mission editor, GCO's air operations) that opens a small panel
// where the player mixes one and keeps it. See OwnAirLoads.cs.
internal static class OwnAirLoadsView
{
    private const string Mark = "SestOwnLoadouts";
    private const string CampaignPanel = "DynamicCampaignMod.UI.AirBase.AirOpsViewModel";

    private const string PanelXaml = @"<Grid xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
<Button x:Name='Open' Height='20' Padding='6,0' FontSize='11' Focusable='False' Content='Own…' ToolTip='Make a loadout of your own for this aircraft: any weapon one of its loadouts hangs at a place, kept for every mission and campaign'/>
<Popup x:Name='Pop' Placement='Bottom' StaysOpen='True' AllowsTransparency='True'>
<Border x:Name='Panel' Background='#F0161B20' BorderBrush='#FF4A5560' BorderThickness='1' Padding='10' Width='500'>
<StackPanel TextElement.Foreground='#FFE4E8EC' TextElement.FontSize='12'>
<DockPanel><Button x:Name='Close' DockPanel.Dock='Right' Height='20' Padding='6,0' FontSize='11' Focusable='False' Content='Close'/><TextBlock x:Name='Title' FontSize='14' FontWeight='Bold' VerticalAlignment='Center' TextTrimming='CharacterEllipsis'/></DockPanel>
<DockPanel Margin='0,8,0,6'><TextBlock Text='Start from' Width='90' VerticalAlignment='Center'/><ComboBox x:Name='Base' Height='28' Padding='6,2' FontSize='12' VerticalContentAlignment='Center'/></DockPanel>
<ScrollViewer x:Name='Scroll' MaxHeight='330' VerticalScrollBarVisibility='Auto' HorizontalScrollBarVisibility='Disabled'><StackPanel x:Name='Rows'/></ScrollViewer>
<DockPanel Margin='0,8,0,0'><TextBlock Text='Name' Width='90' VerticalAlignment='Center'/><Button x:Name='Delete' DockPanel.Dock='Right' Height='22' Margin='4,0,0,0' Padding='8,0' FontSize='11' Focusable='False' Content='Delete'/><Button x:Name='Save' DockPanel.Dock='Right' Height='22' Margin='4,0,0,0' Padding='8,0' FontSize='11' Focusable='False' Content='Save'/><TextBox x:Name='Name' Height='28' Padding='6,2' MaxLength='40' FontSize='12' VerticalContentAlignment='Center'/></DockPanel>
<TextBlock x:Name='Status' Margin='0,6,0,0' TextWrapping='Wrap' Opacity='0.85'/>
</StackPanel></Border></Popup></Grid>";
    private const string RowXaml = @"<DockPanel xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' Margin='0,1,6,1'><TextBlock x:Name='Where' Width='180' VerticalAlignment='Center'/><ComboBox x:Name='What' Height='28' Padding='6,2' FontSize='12' VerticalContentAlignment='Center'/></DockPanel>";

    internal static void Seen(ItemsControl list)
    {
        try
        {
            if (!(list is ComboBox) && list.DataContext?.GetType().FullName != CampaignPanel) return;
            string path = BindingOperations.GetBinding(list, ItemsControl.ItemsSourceProperty)?.Path?.Path;
            bool campaign = path == "Loadouts" && !(list is ComboBox);
            if (!campaign && path != "DisplayedLoadouts" && path != "SelectedGroup.SelectedUnitInGroup.LoadoutVariants") return;
            if (!(VisualTreeHelper.GetParent(list) is Panel home) || home.Children.OfType<FrameworkElement>().Any(c => Equals(c.Tag, Mark))) return;
            var view = new Builder(list, campaign);
            Place(home, list, view.Root);
        }
        catch (Exception ex) { Api.LogFailure("own aircraft loadouts: the button could not be put at a list", ex); }
    }

    private static void Place(Panel home, FrameworkElement list, FrameworkElement button)
    {
        button.Tag = Mark;
        if (home is Grid)
        {
            Grid.SetRow(button, Grid.GetRow(list));
            Grid.SetColumn(button, Grid.GetColumn(list));
            Grid.SetColumnSpan(button, Grid.GetColumnSpan(list));
            button.HorizontalAlignment = HorizontalAlignment.Right;
            button.VerticalAlignment = VerticalAlignment.Center;
            var m = list.Margin;
            list.Margin = new Thickness(m.Left, m.Top, m.Right + 46f, m.Bottom);
            home.Children.Add(button);
            return;
        }
        if (home is DockPanel) DockPanel.SetDock(button, Dock.Right);
        else { button.HorizontalAlignment = HorizontalAlignment.Left; button.Margin = new Thickness(0, 0, 0, 6); }
        home.Children.Insert(home.Children.IndexOf(list), button);
    }

    internal sealed class Builder
    {
        internal readonly Grid Root = ToolUi.Parse<Grid>(PanelXaml);
        private readonly ItemsControl list;
        private readonly bool campaign;
        private readonly Popup pop;
        private readonly TextBlock title, status;
        private readonly ComboBox start;
        private readonly StackPanel rows;
        private readonly TextBox name;
        private readonly Button delete;

        private string unit;
        private IniHandler ini;
        private Dictionary<string, Dictionary<string, string>> data;
        private List<OwnAirLoadsRules.Place> places;
        private List<string> starts;
        private OwnAirLoadsRules.Load draft;
        private bool filling, sure;

        // On the Loadouts page (LoadoutsPage.cs): no list and no button, the panel
        // stands in the page and takes the aircraft picked there.
        private readonly Action saved;
        internal readonly Border Panel;
        internal Builder(Action saved) : this(null, false)
        {
            this.saved = saved;
            Panel = ToolUi.Find<Border>(Root, "Panel");
            pop.Child = null;
            Panel.Width = float.NaN;
            Panel.Background = null;
            Panel.BorderThickness = new Thickness(0);
            Panel.Padding = new Thickness(0);
            ToolUi.Find<ScrollViewer>(Root, "Scroll").MaxHeight = 640;
            ToolUi.Show(ToolUi.Find<Button>(Root, "Close"), false);
        }
        // What "Start from" stands at: the player's own, once it is saved.
        internal string Chosen => unit == null || start.SelectedIndex < 0 ? null : starts[start.SelectedIndex];

        // Opens on the player's own, or the author's first that carries something.
        internal void Edit(string aircraft) => Act(() =>
        {
            var file = OwnAirLoads.Ini(aircraft);
            Edit(aircraft, OwnAirLoads.Of(aircraft).FirstOrDefault()?.Key ?? (file == null ? null : OwnAirLoadsRules.FirstArmed(OwnAirLoads.Data(file))));
        });

        internal Builder(ItemsControl list, bool campaign)
        {
            this.list = list; this.campaign = campaign;
            pop = ToolUi.Find<Popup>(Root, "Pop");
            title = ToolUi.Find<TextBlock>(Root, "Title"); status = ToolUi.Find<TextBlock>(Root, "Status");
            start = ToolUi.Find<ComboBox>(Root, "Base"); rows = ToolUi.Find<StackPanel>(Root, "Rows"); name = ToolUi.Find<TextBox>(Root, "Name"); ToolUi.Typing(name);
            delete = ToolUi.Find<Button>(Root, "Delete");
            var open = ToolUi.Find<Button>(Root, "Open");
            pop.PlacementTarget = open;
            Click(open, () => { if (pop.IsOpen) pop.IsOpen = false; else Open(); });
            Click(ToolUi.Find<Button>(Root, "Close"), () => pop.IsOpen = false);
            Click(ToolUi.Find<Button>(Root, "Save"), Save);
            Click(delete, Delete);
            start.SelectionChanged += (s, e) => { if (!filling && start.SelectedIndex >= 0) Act(() => Begin(starts[start.SelectedIndex])); };
            var scroll = ToolUi.Find<ScrollViewer>(Root, "Scroll");
            scroll.PreviewMouseWheel += (s, e) => { if (!e.Handled) ToolUi.Wheel(scroll, e); };
            Root.Unloaded += (s, e) => { if (!NoesisTeardown.InProgress) pop.IsOpen = false; };
        }

        private void Click(Button b, Action act) => b.Click += (s, e) => { e.Handled = true; Act(act); };
        private void Act(Action act)
        {
            try { act(); }
            catch (Exception ex) { Api.LogFailure("own aircraft loadouts", ex); ToolUi.Set(status, "That did not work; the log has the reason."); }
        }

        // The aircraft and the loadout the list shows now.
        private bool Current(out string aircraft, out string loadout)
        {
            aircraft = loadout = null;
            if (campaign)
            {
                object panel = list.DataContext;
                aircraft = panel?.GetType().GetField("_type", Api.All)?.GetValue(panel) as string;
                loadout = panel?.GetType().GetField("_loadout", Api.All)?.GetValue(panel) as string;
                return !string.IsNullOrEmpty(aircraft);
            }
            var now = (list as ComboBox)?.SelectedItem as Loadout ?? (list.ItemsSource as IEnumerable)?.OfType<Loadout>().FirstOrDefault();
            string file = now?.OwnerIni?.getFilePath();
            if (!LoadoutMergeRules.IsAircraftFile(file)) return false;
            aircraft = System.IO.Path.GetFileNameWithoutExtension(file.Replace('\\', '/'));
            loadout = now.Name;
            return true;
        }

        private void Open()
        {
            pop.IsOpen = true;
            Edit(Current(out string aircraft, out string loadout) ? aircraft : null, loadout);
        }

        private void Edit(string aircraft, string loadout)
        {
            unit = aircraft;
            if (unit == null || (ini = OwnAirLoads.Ini(unit)) == null)
            {
                unit = null;
                ToolUi.Set(title, "Own loadout");
                rows.Children.Clear();
                filling = true; start.Items.Clear(); filling = false;
                ToolUi.Set(status, "Pick an aircraft first.");
                return;
            }
            data = OwnAirLoads.Data(ini);
            places = OwnAirLoadsRules.Places(data);
            ToolUi.Set(title, "Own loadout: " + Shown());
            Begin(loadout);
            if (places.All(p => p.Options.Count < 2)) ToolUi.Set(status, "This aircraft's loadouts hang only one thing at each place. You can take weapons off.");
        }

        private string Shown()
        {
            var sop = Utils.GetSOP("aircraft", unit);
            string shown = sop == null ? null : LoadoutsPage.NameOf(sop);
            return string.IsNullOrEmpty(shown) ? unit : shown;
        }

        private void Begin(string loadout)
        {
            sure = false;
            var own = OwnAirLoads.Of(unit);
            var authors = OwnAirLoadsRules.Loadouts(data);
            var mine = own.FirstOrDefault(l => l.Key == loadout);
            if (mine != null) draft = mine.Copy();
            else draft = new OwnAirLoadsRules.Load { Unit = unit, Base = authors.Contains(loadout) ? loadout : authors.FirstOrDefault() };
            filling = true;
            starts = own.Select(l => l.Key).Concat(authors).ToList();
            start.Items.Clear();
            foreach (string s in starts) start.Items.Add(new Loadout(s).DisplayName + (own.Any(l => l.Key == s) ? " (yours)" : ""));
            start.SelectedIndex = starts.IndexOf(mine != null ? mine.Key : draft.Base);
            name.Text = mine != null ? mine.Name : "";
            filling = false;
            delete.Content = "Delete";
            ToolUi.Show(delete, mine != null);
            if (draft.Base == null) { rows.Children.Clear(); ToolUi.Set(status, "This aircraft has nothing to hang."); return; }
            ToolUi.Set(status, "Each place takes what one of this aircraft's loadouts hangs there.");
            Fill();
        }

        private void Fill()
        {
            filling = true;
            rows.Children.Clear();
            shown.Clear();
            // What hangs now first, then the free places.
            foreach (var place in places.OrderBy(p => OwnAirLoadsRules.Now(data, draft, p).Length > 0 ? 0 : 1))
            {
                var row = ToolUi.Parse<DockPanel>(RowXaml);
                ToolUi.Find<TextBlock>(row, "Where").Text = Named(place);
                var what = ToolUi.Find<ComboBox>(row, "What");
                var choices = new List<string> { "" };
                choices.AddRange(place.Options);
                foreach (string c in choices) what.Items.Add(OwnAirLoads.Weapon(ini, data, place.System, c));
                what.SelectedIndex = Math.Max(0, choices.IndexOf(OwnAirLoadsRules.Now(data, draft, place)));
                var at = place;
                what.SelectionChanged += (s, e) =>
                {
                    if (filling || what.SelectedIndex < 0) return;
                    Act(() =>
                    {
                        var cleared = OwnAirLoadsRules.Hang(data, draft, places, at, choices[what.SelectedIndex]);
                        ToolUi.Set(status, cleared.Count == 0 ? "" : "Taken down from the same spot: " + string.Join(", ", cleared.Select(Named)) + ".");
                        if (cleared.Count > 0) Redo();
                    });
                };
                rows.Children.Add(row);
                shown[place] = (what, choices);
            }
            filling = false;
        }
        private readonly Dictionary<OwnAirLoadsRules.Place, (ComboBox Box, List<string> Choices)> shown = new Dictionary<OwnAirLoadsRules.Place, (ComboBox, List<string>)>();

        // The rows stay where they are while the player picks.
        private void Redo()
        {
            filling = true;
            foreach (var place in places)
                if (shown.TryGetValue(place, out var s)) s.Box.SelectedIndex = Math.Max(0, s.Choices.IndexOf(OwnAirLoadsRules.Now(data, draft, place)));
            filling = false;
        }

        // One unit of the game's models is about 67 m.
        private static string Where(OwnAirLoadsRules.Place p)
        {
            double metres = Math.Abs(p.Side) * 67;
            if (metres < 0.15) return "Centre";
            return (p.Stations.Count > 1 ? "Both sides, " : p.Side < 0 ? "Left, " : "Right, ") + metres.ToString("0.0", CultureInfo.InvariantCulture) + " m out";
        }

        // Places that would read the same are told apart by a number.
        private string Named(OwnAirLoadsRules.Place p)
        {
            string where = Where(p);
            var alike = places.Where(x => Where(x) == where).ToList();
            return alike.Count < 2 ? where : where + ", no. " + (alike.IndexOf(p) + 1);
        }

        private void Save()
        {
            if (unit == null || draft?.Base == null) return;
            string wanted = (name.Text ?? "").Trim();
            if (wanted.Length == 0) { int i = 1; var used = OwnAirLoads.Of(unit).Select(l => l.Name).ToList(); while (used.Contains("Own " + i)) i++; wanted = "Own " + i; }
            // Another name is another loadout; the same name takes the old one's place.
            var same = OwnAirLoads.Of(unit).FirstOrDefault(l => string.Equals(l.Name, wanted, StringComparison.OrdinalIgnoreCase));
            var load = draft.Copy();
            load.Name = wanted;
            load.Key = same?.Key;
            load.Deleted = false;
            string why = OwnAirLoads.Save(load);
            if (why != null) { ToolUi.Set(status, why); return; }
            string when = Show(load) ? "" : " It is in the list from the next campaign or mission you load.";
            data = OwnAirLoads.Data(ini);
            Begin(load.Key);
            ToolUi.Set(status, "Saved as " + wanted + "." + when);
        }

        private void Delete()
        {
            if (unit == null || string.IsNullOrEmpty(draft?.Key)) return;
            if (!sure) { sure = true; delete.Content = "Sure?"; return; }
            var load = draft.Copy();
            load.Deleted = true;
            string why = OwnAirLoads.Save(load);
            if (why != null) { ToolUi.Set(status, why); return; }
            Show(load);
            Begin(load.Base);
            ToolUi.Set(status, load.Name + " is deleted. Saves and missions that use it still have it.");
        }

        // The list on the screen has it at once.
        private bool Show(OwnAirLoadsRules.Load load)
        {
            if (list == null) { saved(); return true; }
            if (campaign) return OwnAirLoads.ShowInCampaign(list.DataContext, unit, load);
            if (!(list is ComboBox box)) return false;
            bool deck = OwnAirLoads.ShowOnDeck(list.DataContext, unit, load, out var made);
            if (!(list.ItemsSource is IList source)) return false;
            if (!deck) made = OwnAirLoads.Show(source, unit, load);
            else if (made != null && !source.Contains(made)) made = null;   // the deck does not offer it now
            if (made != null) box.SelectedItem = made;
            else if (box.SelectedItem == null && source.Count > 0) box.SelectedItem = source[0];
            return made != null || load.Deleted;
        }
    }
}
