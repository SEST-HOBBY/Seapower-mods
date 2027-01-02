using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Noesis;
using Path = System.IO.Path;
using SeaPower;
using SeapowerUI.ViewModels;

namespace Sest.RuntimeFixes;

// Saved ship loadouts (owner, 1 Jan 2027: "set saved loadouts ... not only for
// GCO, but for also campaigns, the task force oriented and scenarios and
// mission editor stuff"). What is in a ship's cells is set in three places: the
// mission editor's stores window, the same window of the game's Task Force
// campaigns, and Dynamic Campaign Mod's (DCM's) editor in GCO. Only the second
// could keep a set, and only inside that one campaign and for that one class.
//
// One line above the launchers of each: a list of what was saved, Load, Save
// and Delete. A set made in one of them is there in the others, and for sister
// classes with the same launchers. It goes aboard by each editor's own rules:
// its cells, its points, its years, its stocks; what it does not allow stays
// ashore and the line says what. Nothing is kept in a save or a mission beyond
// what the editor itself writes, so no mission needs MNO for it.
//
// The sets are in saved-ship-loadouts.txt beside MNO's window places. The rules
// are in SavedLoadoutsRules.cs. SavedLoadouts=0 in [Runtime] leaves it out.
internal static class SavedLoadouts
{
    private const string Mark = "SestSavedLoadouts";
    private const string CampaignEditor = "DynamicCampaignMod.UI.Kit.StoresEditor";
    private static List<SavedLoadoutsRules.Saved> all = new List<SavedLoadoutsRules.Saved>();
    private static bool broken;     // the file could not be read: it is not written over

    internal static string FilePath => Path.Combine(MnoWindow.Folder, "saved-ship-loadouts.txt");

    private const string BarXaml = @"<StackPanel xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' Margin='0,2,0,6'>
<DockPanel><TextBlock Text='Saved loadouts' FontSize='12' Width='96' VerticalAlignment='Center'/>
<Button x:Name='Delete' DockPanel.Dock='Right' Height='22' Margin='4,0,0,0' Padding='8,0' FontSize='11' Focusable='False' Content='Delete'/>
<Button x:Name='Load' DockPanel.Dock='Right' Height='22' Margin='4,0,0,0' Padding='8,0' FontSize='11' Focusable='False' Content='Load' ToolTip='Put the chosen loadout aboard'/>
<ComboBox x:Name='Sets' Height='28' Padding='6,2' FontSize='12' VerticalContentAlignment='Center'/></DockPanel>
<DockPanel Margin='0,3,0,0'><TextBlock Text='Save this as' FontSize='12' Width='96' VerticalAlignment='Center'/>
<Button x:Name='Save' DockPanel.Dock='Right' Height='22' Margin='4,0,0,0' Padding='8,0' FontSize='11' Focusable='False' Content='Save' ToolTip='Keep what is aboard now, for this ship and ships with the same launchers, in every mode'/>
<TextBox x:Name='Name' Height='28' Padding='6,2' MaxLength='40' FontSize='12' VerticalContentAlignment='Center'/></DockPanel>
<TextBlock x:Name='Status' Margin='0,3,0,0' FontSize='11' TextWrapping='Wrap' Opacity='0.85' Visibility='Collapsed'/></StackPanel>";

    internal static void Start()
    {
        try
        {
            try { if (File.Exists(FilePath)) all = SavedLoadoutsRules.Parse(File.ReadAllText(FilePath)); }
            catch (Exception ex) { broken = true; Api.LogFailure("saved ship loadouts: the file could not be read and is left as it is", ex); }
            LoadoutLists.Ships = true;
            Api.Log("saved ship loadouts installed: " + all.Count + " saved");
        }
        catch (Exception ex) { Api.LogFailure("saved ship loadouts unavailable", ex); }
    }

    internal static int Count(string unit) => all.Count(s => s.Unit == unit);

    internal static void Seen(ItemsControl groups, Action changed = null)
    {
        if (groups.GetType() != typeof(ItemsControl)) return;
        try
        {
            object model = groups.DataContext;
            if (!(model is MissionEditorStoresViewModel) && model?.GetType().FullName != CampaignEditor) return;
            if (BindingOperations.GetBinding(groups, ItemsControl.ItemsSourceProperty)?.Path?.Path != "Groups") return;
            if (!(VisualTreeHelper.GetParent(groups) is StackPanel home) || home.Children.OfType<FrameworkElement>().Any(c => Equals(c.Tag, Mark))) return;
            var bar = new Bar(groups, changed);
            bar.Root.Tag = Mark;
            home.Children.Insert(home.Children.IndexOf(groups), bar.Root);
        }
        catch (Exception ex) { Api.LogFailure("saved ship loadouts: the line could not be put in an editor", ex); }
    }

    private static string Write(List<SavedLoadoutsRules.Saved> next)
    {
        if (broken) return "The file of your loadouts could not be read, so nothing is written over it.";
        Directory.CreateDirectory(MnoWindow.Folder);
        string temp = FilePath + ".new";
        File.WriteAllText(temp, SavedLoadoutsRules.Encode(next));
        if (File.Exists(FilePath)) File.Replace(temp, FilePath, null); else File.Move(temp, FilePath);
        all = next;
        return null;
    }

    // ---- the editors

    // A ship in one of the editors, as the rules see it.
    internal abstract class Ship
    {
        internal string Unit, Loadout;
        internal abstract List<SavedLoadoutsRules.Pool> Pools();
        // Puts a set aboard; the editor's own refusal, or null.
        internal abstract string Load(SavedLoadoutsRules.Saved saved);
    }

    internal static Ship Of(object model) =>
        model is MissionEditorStoresViewModel editor ? EditorShip.Of(editor) : model?.GetType().FullName == CampaignEditor ? CampaignShip.Of(model) : null;

    private sealed class EditorShip : Ship
    {
        private static readonly FieldInfo sop = typeof(MissionEditorStoresViewModel).GetField("_sop", Api.All);
        private static readonly PropertyInfo loadoutName = typeof(MissionEditorStoresViewModel).GetProperty("SelectedLoadoutName", Api.All);
        private MissionEditorStoresViewModel model;

        internal static Ship Of(MissionEditorStoresViewModel model)
        {
            var parameters = sop?.GetValue(model) as SimpleObjectParameters;
            if (parameters == null || (parameters._objectType != ObjectBase.ObjectType.Vessel && parameters._objectType != ObjectBase.ObjectType.Submarine)) return null;
            return new EditorShip { model = model, Unit = parameters._objectIniName, Loadout = loadoutName?.GetValue(model, null) as string };
        }

        // Magazines first, then launchers, as DCM lists them; the pools on show.
        private List<(string Key, List<MissionEditorStoresViewModel.AmmunitionEntry> Entries)> Shown()
        {
            var found = new List<(string System, bool Cells, List<MissionEditorStoresViewModel.AmmunitionEntry> Entries)>();
            foreach (var group in model.Groups)
            {
                var entries = group.Entries.Concat(group.AddableEntries).ToList();
                if (!group.IsPool || !entries.Any(e => e.AmmoType == Ammunition.Type.Missile || e.AmmoType == Ammunition.Type.Torpedo || e.AmmoType == Ammunition.Type.ASROC)) continue;
                found.Add((entries[0].WeaponSystemId, entries[0].IsLauncherPooled, entries));
            }
            found = found.OrderBy(f => f.Cells ? 1 : 0).ToList();
            var keys = SavedLoadoutsRules.Keys(found.Select(f => f.System));
            return found.Select((f, i) => (keys[i], f.Entries)).ToList();
        }

        internal override List<SavedLoadoutsRules.Pool> Pools() => Shown().Select(s =>
        {
            var pool = new SavedLoadoutsRules.Pool { Key = s.Key };
            foreach (var e in s.Entries) if (e.CurrentPoolAmount > 0) pool.Rounds[e.AmmoIni] = e.CurrentPoolAmount;
            return pool;
        }).ToList();

        internal override string Load(SavedLoadoutsRules.Saved saved)
        {
            var match = (from s in Shown() join p in saved.Pools on s.Key equals p.Key select (s.Entries, p.Rounds)).ToList();
            foreach (var m in match) foreach (var e in m.Entries) Set(e, 0);
            foreach (var m in match)
                foreach (var round in m.Rounds)
                    if (m.Entries.FirstOrDefault(e => e.AmmoIni == round.Key) is MissionEditorStoresViewModel.AmmunitionEntry entry) Set(entry, round.Value);
            model.RefreshGroupsFromAmounts();
            return null;
        }

        // The box the player types in: it keeps to the cells, the points and the limits.
        private static void Set(MissionEditorStoresViewModel.AmmunitionEntry e, int rounds)
        {
            if (e.IsLauncherPooled) e.CurrentOnWeaponAmmoAmountDisplay = rounds.ToString();
            else e.CurrentInMagazineAmmoAmountDisplay = rounds.ToString();
        }
    }

    // DCM's types are its own: by name, and whole or not at all.
    private sealed class CampaignShip : Ship
    {
        private object model, spec, fit, catalog;
        private List<object> pools;
        private MethodInfo apply, contents, empty, room, set, priced;

        private static object Get(object o, string name) => o.GetType().GetProperty(name, Api.All)?.GetValue(o, null) ?? o.GetType().GetField(name, Api.All)?.GetValue(o);

        internal static Ship Of(object model)
        {
            object spec = Get(model, "Spec"), fit = Get(model, "Fit");
            if (spec == null || fit == null) return null;
            var a = model.GetType().Assembly;
            Type fits = Api.Type(a, "DynamicCampaignMod.Core.Sim.Fits"), one = Api.Type(a, "DynamicCampaignMod.Core.Data.ShipFit");
            MethodInfo M(string name) => fits.GetMethods(Api.All).Single(m => m.Name == name);
            var ship = new CampaignShip
            {
                model = model, spec = spec, fit = fit, catalog = Get(model, "_catalog"),
                Unit = (string)Get(spec, "IniName"), Loadout = (string)Get(model, "Loadout"),
                apply = Api.Method(model.GetType(), "Apply", typeof(bool), typeof(string), one),
                contents = M("Contents"), empty = M("EmptyPool"), room = M("Room"), set = M("Set"), priced = M("Priced"),
            };
            ship.pools = ((IEnumerable)spec.GetType().GetMethod("PoolsFor", Api.All).Invoke(spec, new object[] { ship.Loadout })).Cast<object>().ToList();
            return ship;
        }

        private List<(string Key, object Pool)> Keyed()
        {
            var keys = SavedLoadoutsRules.Keys(pools.Select(p => (string)Get(p, "System")));
            return pools.Select((p, i) => (keys[i], p)).ToList();
        }

        private Dictionary<string, int> In(object pool, object of) => (Dictionary<string, int>)contents.Invoke(null, new[] { pool, of });

        internal override List<SavedLoadoutsRules.Pool> Pools() => Keyed().Select(k =>
        {
            var pool = new SavedLoadoutsRules.Pool { Key = k.Key };
            foreach (var r in In(k.Pool, fit)) if (r.Value > 0) pool.Rounds[r.Key] = r.Value;
            return pool;
        }).ToList();

        internal override string Load(SavedLoadoutsRules.Saved saved)
        {
            object next = fit;
            var match = (from k in Keyed() join p in saved.Pools on k.Key equals p.Key select (k.Pool, Id: (string)Get(k.Pool, "Id"), p.Rounds)).ToList();
            foreach (var m in match) next = empty.Invoke(null, new[] { spec, Loadout, next, m.Id });
            foreach (var m in match)
                foreach (var round in m.Rounds)
                {
                    if (!(bool)priced.Invoke(null, new[] { spec, Loadout, m.Pool, round.Key })) continue;
                    int most = Math.Min(round.Value, (int)room.Invoke(null, new object[] { m.Pool, In(m.Pool, next), round.Key }));
                    if (most <= 0) continue;
                    var args = new[] { spec, Loadout, next, m.Id, round.Key, most, null, catalog };
                    if (set.Invoke(null, args) == null) next = args[6];
                }
            // DCM's own last word: the points to spend, and its own line about them.
            if (!(bool)apply.Invoke(model, new[] { null, next })) return "Dynamic Campaign Mod did not take it: " + Get(model, "Status");
            fit = Get(model, "Fit");
            return null;
        }
    }

    // ---- the line

    private sealed class Bar
    {
        internal readonly StackPanel Root = ToolUi.Parse<StackPanel>(BarXaml);
        private readonly ItemsControl groups;
        private readonly Action changed;     // the Loadouts page's list counts the sets
        private readonly ComboBox sets;
        private readonly TextBox name;
        private readonly TextBlock status;
        private readonly Button delete;
        private List<SavedLoadoutsRules.Saved> offered = new List<SavedLoadoutsRules.Saved>();
        private string shown;
        private bool sure;

        internal Bar(ItemsControl groups, Action changed)
        {
            this.groups = groups; this.changed = changed;
            sets = ToolUi.Find<ComboBox>(Root, "Sets"); name = ToolUi.Find<TextBox>(Root, "Name"); status = ToolUi.Find<TextBlock>(Root, "Status"); delete = ToolUi.Find<Button>(Root, "Delete");
            ToolUi.Typing(name);
            Click(ToolUi.Find<Button>(Root, "Load"), Load);
            Click(ToolUi.Find<Button>(Root, "Save"), Save);
            Click(delete, Delete);
            sets.SelectionChanged += (s, e) => { sure = false; delete.Content = "Delete"; };
            Root.MouseEnter += (s, e) => Act(() => Fill(null));
            Root.DataContextChanged += (s, e) => { if (!NoesisTeardown.InProgress) Act(() => { Say(null); Fill(null); }); };
            Act(() => Fill(null));
        }

        private void Click(Button b, Action act) => b.Click += (s, e) => { e.Handled = true; Act(act); };
        private void Act(Action act)
        {
            try { act(); }
            catch (Exception ex) { Api.LogFailure("saved ship loadouts", ex); Say("That did not work; the log has the reason."); }
        }
        private void Say(string text) { ToolUi.Set(status, text); ToolUi.Show(status, !string.IsNullOrEmpty(text)); }

        // The sets for the ship on show; written only when they changed.
        private void Fill(SavedLoadoutsRules.Saved pick)
        {
            var ship = Of(groups.DataContext);
            var pools = ship?.Pools();
            ToolUi.Show(Root, pools != null && pools.Count > 0);
            if (pools == null || pools.Count == 0) return;
            var now = SavedLoadoutsRules.For(all, ship.Unit, ship.Loadout, pools.Select(p => p.Key).ToList());
            string line = ship.Unit + "|" + string.Join("|", now.Select(s => s.Unit + "/" + s.Name));
            if (line == shown && pick == null) return;
            var was = pick ?? (sets.SelectedIndex >= 0 && sets.SelectedIndex < offered.Count ? offered[sets.SelectedIndex] : null);
            shown = line;
            offered = now;
            sets.Items.Clear();
            foreach (var s in now) sets.Items.Add(s.Unit == ship.Unit ? s.Name : s.Name + " (" + ClassOf(s.Unit) + ")");
            sets.SelectedIndex = now.Count == 0 ? -1 : Math.Max(0, was == null ? 0 : now.IndexOf(was));
        }

        private static string ClassOf(string unit) => Utils.GetSOP("vessels", unit)?.ClassName is string c && c.Length > 0 ? c : unit;

        private SavedLoadoutsRules.Saved Picked()
        {
            Fill(null);
            return sets.SelectedIndex >= 0 && sets.SelectedIndex < offered.Count ? offered[sets.SelectedIndex] : null;
        }

        private void Load()
        {
            var saved = Picked();
            if (saved == null) { Say("Nothing is saved for this ship yet."); return; }
            string refused = Of(groups.DataContext).Load(saved);
            if (refused != null) { Say(refused); return; }
            var aboard = Of(groups.DataContext).Pools().ToDictionary(p => p.Key, p => (IDictionary<string, int>)p.Rounds);
            Say(SavedLoadoutsRules.Short(saved, aboard, OwnAirLoads.AmmoName) ?? saved.Name + " is aboard.");
        }

        private void Save()
        {
            var ship = Of(groups.DataContext);
            var pools = ship?.Pools();
            if (pools == null || pools.Count == 0) return;
            Fill(null);
            string wanted = (name.Text ?? "").Trim();
            if (wanted.Length == 0) wanted = SavedLoadoutsRules.FreeName(offered);
            var saved = new SavedLoadoutsRules.Saved { Unit = ship.Unit, Loadout = ship.Loadout, Name = wanted };
            saved.Pools.AddRange(pools);
            var next = new List<SavedLoadoutsRules.Saved>(all);
            SavedLoadoutsRules.Put(next, saved);
            string why = Write(next);
            if (why != null) { Say(why); return; }
            name.Text = "";
            Fill(saved);
            Say("Saved as " + wanted + ".");
            changed?.Invoke();
        }

        private void Delete()
        {
            var saved = Picked();
            if (saved == null) return;
            if (!sure) { sure = true; delete.Content = "Sure?"; return; }
            string why = Write(all.Where(s => s != saved).ToList());
            sure = false;
            delete.Content = "Delete";
            if (why != null) { Say(why); return; }
            shown = null;
            Fill(null);
            Say(saved.Name + " is deleted.");
            changed?.Invoke();
        }
    }
}
