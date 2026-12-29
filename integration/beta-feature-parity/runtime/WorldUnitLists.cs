using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Noesis;

namespace Sest.RuntimeFixes;

// The unit lists of Global Command Operations (owner, 27 Dec 2026: "you can't
// sort the units by year or price, and also missing years for a lot").
//
// Years: Dynamic Campaign Mod reads a unit's year from its author's
// ServiceDate, which 376 of GCO's 1,804 units do not have. For those alone the
// answer comes from UnitYearsTable.cs (sources in
// integration/world-sandbox/service-dates.tsv). The day an author adds a date,
// that date counts and the table's is no longer asked.
//
// Start window, the page Ships, Submarine or Aircraft: DCM lists by price and
// its headings are plain text. Here a click on CLASS, YEAR, EMPTY or the price
// sorts by it and a second click turns the order round, as the headings of
// DCM's Shipyard do. Shipyard: a YEAR heading beside CLASS, which DCM lacks.
// Type groups stay as they are, the Shipyard keeps what you may order first,
// and a unit without a year stands last either way.
//
// Lists only: nothing chosen, bought, saved or written. The headings are for
// the GCO campaigns; the years are filled in wherever DCM shows one.
internal static class WorldUnitLists
{
    private const string HarmonyId = "io.github.sest-hobby.world-unit-lists";
    private const string CoverName = "SestSort", YearHeadName = "SestYearHead";
    private static bool on, startOff, yardOff;

    internal static void Start(Assembly native)
    {
        on = true;
        try { DcmAttach.When(native, "the GCO unit lists", Install, ex => Api.LogFailure("GCO unit lists unavailable; Dynamic Campaign Mod's own lists retained", ex), onMainThread: true); }
        catch (Exception ex) { Api.LogFailure("GCO unit lists unavailable; Dynamic Campaign Mod's own lists retained", ex); }
    }

    // Three parts, each on its own: one that does not fit leaves the others running.
    private static void Install(Assembly a)
    {
        if (DcmAttach.Refusal(a, "the GCO unit lists") is string refused) throw new InvalidOperationException(refused);
        var parts = new List<string>();
        void Part(string name, Func<bool> hook)
        {
            try { if (hook()) parts.Add(name); }
            catch (Exception ex) { Api.LogFailure("GCO unit lists: " + name + " unavailable; Dynamic Campaign Mod's own retained", ex); }
        }
        Part(UnitYearsTable.Since.Count + " years filled in", () => { HookYears(a); return true; });
        Part("sorting on the start page", () => HookStart(a));
        Part("sorting by year in the Shipyard", () => { HookYard(a); return true; });
        Api.Log("GCO unit lists installed: " + (parts.Count == 0 ? "nothing" : string.Join(", ", parts)));
    }

    private static MethodInfo Need(MethodInfo m, Type returns, string name) => m?.ReturnType == returns ? m : throw new MissingMemberException("captured " + name);
    private static FieldInfo Need(FieldInfo f, Type type, string name) => f?.FieldType == type ? f : throw new MissingMemberException("captured " + name);
    private static PropertyInfo Need(PropertyInfo p, Type type, string name) => p?.PropertyType == type ? p : throw new MissingMemberException("captured " + name);

    // ------------------------------------------------ years

    private static MethodInfo serviceYear;
    private static readonly Dictionary<string, int> asked = new Dictionary<string, int>(StringComparer.Ordinal);

    internal static void HookYears(Assembly a)
    {
        var catalog = a.GetType("DynamicCampaignMod.Game.Units.UnitCatalog", true);
        var year = Need(catalog.GetMethod("ServiceYear", Api.All, null, new[] { typeof(string) }, null), typeof(int), "UnitCatalog.ServiceYear(string)");
        if (!year.IsStatic) throw new MissingMemberException("captured static UnitCatalog.ServiceYear");
        Api.Postfix(year, typeof(WorldUnitLists), nameof(AfterServiceYear), HarmonyId);
        serviceYear = year;
    }

    internal static void AfterServiceYear(string __0, ref int __result)
    {
        if (__result <= 0 && __0 != null && UnitYearsTable.Since.TryGetValue(__0, out int year)) __result = year;
    }

    // The year a unit entered service, 0 when nobody says or WorldUnitLists=0.
    // DCM's own answer (patched above) first; without that hook the table's.
    internal static int YearOf(string unit)
    {
        if (!on || string.IsNullOrEmpty(unit)) return 0;
        if (asked.TryGetValue(unit, out int known)) return known;
        int year = serviceYear == null ? 0 : (int)serviceYear.Invoke(null, new object[] { unit });
        AfterServiceYear(unit, ref year);
        return asked[unit] = year;
    }

    // ------------------------------------------------ the order

    // key null: nothing to sort by, last in both directions. Equal ones keep the order they came in.
    internal static List<object> Order(IEnumerable<object> rows, Func<object, object> key, bool up)
    {
        var all = rows.Select(r => (Row: r, Key: key(r))).ToList();
        var known = all.Where(r => r.Key != null);
        var comparer = Comparer<object>.Create((x, y) => x is string s ? string.Compare(s, (string)y, StringComparison.OrdinalIgnoreCase) : ((int)x).CompareTo((int)y));
        known = up ? known.OrderBy(r => r.Key, comparer) : known.OrderByDescending(r => r.Key, comparer);
        return known.Concat(all.Where(r => r.Key == null)).Select(r => r.Row).ToList();
    }

    private static object Number(string text) => int.TryParse(text, out int n) ? n : (object)null;

    // ------------------------------------------------ the start window

    internal enum Column { Class, Year, Empty, Price }

    // DCM's own order to begin with; the choice holds until the game is closed.
    internal static Column By = Column.Price;
    internal static bool Up = true;

    private static MethodInfo chooseTab;
    private static bool tabHooked;
    private static FieldInfo modelCampaign, campaignId, pageCampaign, rowPrice;
    private static PropertyInfo typeGroups, items, rowName, rowYear, rowEmpty, emptyHead;
    private static Action showArrows;

    // False: the one-page start screen of DCM 1.0.4 to 1.0.6, which has no such list.
    internal static bool BindStart(Assembly a, out MethodInfo showStep)
    {
        const string Ui = "DynamicCampaignMod.UI.Start.";
        showStep = null;
        Type step = a.GetType(Ui + "StartPage", false);
        if (step == null) return false;
        Type screen = a.GetType(Ui + "StartScreen", true), model = a.GetType(Ui + "StartScreenViewModel", true), page = a.GetType(Ui + "ShipsPage", true),
            row = a.GetType(Ui + "ClassRow", true), group = a.GetType(Ui + "FoldGroup`1", true).MakeGenericType(row), campaign = a.GetType("DynamicCampaignMod.Core.Data.CampaignDefinition", true);
        if (!Enum.IsDefined(step, "Ships")) throw new MissingMemberException("captured StartPage.Ships");
        showStep = Need(screen.GetMethod("ShowStep", Api.All, null, new[] { typeof(FrameworkElement), step, model, typeof(FrameworkElement), typeof(string) }, null), typeof(void), "StartScreen.ShowStep");
        chooseTab = Need(page.GetMethod("ChooseTab", Api.All, null, new[] { typeof(string) }, null), typeof(void), "ShipsPage.ChooseTab");
        modelCampaign = Need(model.GetField("_campaign", Api.All), campaign, "StartScreenViewModel._campaign");
        campaignId = Need(campaign.GetField("id", Api.All), typeof(string), "CampaignDefinition.id");
        pageCampaign = Need(page.GetField("_campaign", Api.All), campaign, "ShipsPage._campaign");
        typeGroups = Need(page.GetProperty("TypeGroups", Api.All), typeof(System.Collections.ObjectModel.ObservableCollection<>).MakeGenericType(group), "ShipsPage.TypeGroups");
        emptyHead = Need(page.GetProperty("EmptyHead", Api.All), typeof(string), "ShipsPage.EmptyHead");
        items = Need(group.GetProperty("Items", Api.All), typeof(List<>).MakeGenericType(row), "FoldGroup.Items");
        rowPrice = Need(row.GetField("Price", Api.All), typeof(int), "ClassRow.Price");
        rowName = Need(row.GetProperty("Name", Api.All), typeof(string), "ClassRow.Name");
        rowYear = Need(row.GetProperty("Year", Api.All), typeof(string), "ClassRow.Year");
        rowEmpty = Need(row.GetProperty("EmptyText", Api.All), typeof(string), "ClassRow.EmptyText");
        return true;
    }

    private static bool HookStart(Assembly a)
    {
        if (!BindStart(a, out var showStep)) return false;
        Api.Postfix(showStep, typeof(WorldUnitLists), nameof(AfterStep), HarmonyId);
        return true;
    }

    // Patching a method of ShipsPage runs its static constructor, which makes
    // Noesis brushes. Done as the game starts that can come before Noesis, and
    // a static constructor that failed once fails for good: DCM would have no
    // start page. So it waits until DCM shows that page, which has run it.
    internal static void HookTab()
    {
        if (tabHooked) return;
        tabHooked = true;
        Api.Postfix(chooseTab, typeof(WorldUnitLists), nameof(AfterTab), HarmonyId);
    }

    private static void StopStart(Exception ex)
    {
        if (startOff) return;
        startOff = true;
        Api.LogFailure("GCO unit lists: sorting on the start page stopped; Dynamic Campaign Mod's own order retained", ex);
    }

    private static bool IsWorld(object definition) => definition != null && GcoCampaigns.Is(campaignId.GetValue(definition) as string);

    // Aircraft have no price without weapons: their EMPTY heading is blank.
    private static Column Shown(object page) => By == Column.Empty && string.IsNullOrEmpty(emptyHead.GetValue(page, null) as string) ? Column.Price : By;

    private static object KeyOf(object row, Column by)
    {
        switch (by)
        {
            case Column.Class: return rowName.GetValue(row, null) as string ?? "";
            case Column.Year: return Number(rowYear.GetValue(row, null) as string);
            case Column.Empty: return Number(rowEmpty.GetValue(row, null) as string) ?? rowPrice.GetValue(row);
            default: return rowPrice.GetValue(row);
        }
    }

    // DCM fills the groups by price; this puts each in the chosen order and shows them again.
    internal static void AfterTab(object __instance)
    {
        if (startOff) return;
        try
        {
            if (!IsWorld(pageCampaign.GetValue(__instance))) return;
            if (By != Column.Price || !Up) Sort(__instance);
            showArrows?.Invoke();
        }
        catch (Exception ex) { StopStart(ex); }
    }

    internal static void Sort(object page)
    {
        Column by = Shown(page);
        var groups = (IList)typeGroups.GetValue(page, null);
        var kept = groups.Cast<object>().ToList();
        foreach (object group in kept)
        {
            var list = (IList)items.GetValue(group, null);
            // DCM's own order first (price, then name), so that it decides between equals.
            var own = list.Cast<object>().OrderBy(r => (int)rowPrice.GetValue(r)).ThenBy(r => rowName.GetValue(r, null) as string, StringComparer.Ordinal);
            var sorted = Order(own, r => KeyOf(r, by), Up);
            for (int i = 0; i < sorted.Count; i++) list[i] = sorted[i];
        }
        // A group's list does not say that it changed; the groups' own list does.
        groups.Clear();
        foreach (object group in kept) groups.Add(group);
    }

    internal static void Choose(object page, Column by)
    {
        Up = Shown(page) != by || !Up;
        By = by;
        Sort(page);
    }

    internal static void AfterStep(object __0, object __1, object __2)
    {
        if (startOff || __1?.ToString() != "Ships") return;
        try
        {
            if (!IsWorld(modelCampaign.GetValue(__2))) return;
            var page = ((__0 as FrameworkElement)?.FindName("ShipsRoom") as Panel)?.Children.OfType<FrameworkElement>().FirstOrDefault();
            if (!((page?.FindName("Offered") as FrameworkElement)?.Parent is Grid offer)) throw new MissingMemberException("captured start page list Offered");
            var line = offer.Children.OfType<Grid>().FirstOrDefault(g => Grid.GetRow(g) == 2) ?? throw new MissingMemberException("captured start page headings");
            if (line.Children.OfType<FrameworkElement>().Any(e => e.Name == CoverName + Column.Year)) return;
            HookTab();
            Attach(line);
            if (page.DataContext is object shown && typeGroups.DeclaringType.IsInstanceOfType(shown)) AfterTab(shown);
        }
        catch (Exception ex) { StopStart(ex); }
    }

    // The four headings are texts in columns 1, 4, 5 and 6 of one line, whose data is the ShipsPage.
    internal static void Attach(Grid line)
    {
        object Page() => typeGroups.DeclaringType.IsInstanceOfType(line.DataContext) ? line.DataContext : null;
        var marks = new List<Action>();
        foreach (var (column, by, what) in new[] { (1, Column.Class, "name"), (4, Column.Year, "the year it entered service"), (5, Column.Empty, "price without weapons"), (6, Column.Price, "price") })
        {
            var text = line.Children.OfType<TextBlock>().FirstOrDefault(t => Grid.GetColumn(t) == column) ?? throw new MissingMemberException("captured start page heading " + by);
            marks.Add(Heading(line, text, column, by, what, Page));
        }
        void Show() { foreach (var mark in marks) mark(); }
        showArrows = Show;
        line.DataContextChanged += (s, e) => { if (startOff) return; try { Show(); } catch (Exception ex) { StopStart(ex); } };
        Show();
    }

    // A clear cover over the text takes the mouse; the arrow stands under the
    // text, where the line has room (YEAR has 40 points of width, its text 30).
    private static Action Heading(Grid line, TextBlock text, int column, Column by, string what, Func<object> page)
    {
        var arrow = new Path { Name = CoverName + "Arrow" + by, Width = 7f, Height = 4f, Stretch = Stretch.Fill, IsHitTestVisible = false, Visibility = Visibility.Collapsed,
            Fill = line.TryFindResource("Brush.Chosen") as Brush ?? new SolidColorBrush(Color.FromArgb(255, 240, 160, 48)),
            HorizontalAlignment = text.HorizontalAlignment == HorizontalAlignment.Right ? HorizontalAlignment.Right : HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(1f, 0f, 1f, -6f) };
        var cover = new Border { Name = CoverName + by, Background = new SolidColorBrush(Color.FromArgb(0, 0, 0, 0)), Margin = new Thickness(0f, -6f, 0f, -9f),
            ToolTip = (text.ToolTip is string own ? own + ". " : "") + "Click to sort by " + what + ", again for the other way." };
        Grid.SetColumn(arrow, column);
        Grid.SetColumn(cover, column);
        line.Children.Add(arrow);
        line.Children.Add(cover);
        Brush active = new SolidColorBrush(Color.FromArgb(255, 255, 255, 255));
        bool over = false;
        bool Blank() => by == Column.Empty && page() is object p && string.IsNullOrEmpty(emptyHead.GetValue(p, null) as string);
        void Mark()
        {
            bool on = (page() is object p ? Shown(p) : By) == by;
            arrow.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            if (on) arrow.Data = Geometry.Parse(Up ? "M 0,5 L 3.5,0 L 7,5 Z" : "M 0,0 L 7,0 L 3.5,5 Z");
            if (over) text.Foreground = line.TryFindResource("Brush.Button.BackgroundOver") as Brush ?? active;
            else if (on) text.Foreground = active;
            else text.ClearValue(TextBlock.ForegroundProperty);
            cover.Visibility = Blank() ? Visibility.Collapsed : Visibility.Visible;
        }
        void Safe(Action act) { if (startOff) return; try { act(); } catch (Exception ex) { StopStart(ex); } }
        cover.MouseEnter += (s, e) => Safe(() => { over = true; Mark(); });
        cover.MouseLeave += (s, e) => Safe(() => { over = false; Mark(); });
        cover.MouseLeftButtonUp += (s, e) => Safe(() =>
        {
            e.Handled = true;
            if (!(page() is object p)) return;
            Choose(p, by);
            showArrows?.Invoke();
        });
        return Mark;
    }

    // ------------------------------------------------ the Shipyard

    // One past DCM's own five (class, cost, build, in service, empty): DCM's
    // sort leaves such a list in name order, and its own headings show no arrow.
    internal const int YearSort = 5;

    private static MethodInfo sortOn, fillGroup, fillAsked;
    private static bool yardHooked;
    private static FieldInfo sortedBy, ascending, entryUnit, askedUnit, askedEntry;
    private static Type procurement, sortType;
    private static Button yearHead;

    internal static void BindYard(Assembly a, out MethodInfo load)
    {
        const string Ui = "DynamicCampaignMod.UI.Strategy.";
        procurement = a.GetType(Ui + "ProcurementViewModel", true);
        sortType = procurement.GetNestedType("SortBy", Api.All);
        Type line = procurement.GetNestedType("CatalogueType", Api.All), askLine = procurement.GetNestedType("AskType", Api.All), group = a.GetType(Ui + "ShipyardGroup", true),
            entry = a.GetType("DynamicCampaignMod.Core.Data.CatalogueEntry", true), request = a.GetType("DynamicCampaignMod.Core.Sim.RequestClass", true),
            tally = a.GetType("DynamicCampaignMod.Core.Sim.ClassLimits", true).GetNestedType("Tally", Api.All), loader = a.GetType("DynamicCampaignMod.UI.Kit.XamlLoader", true);
        if (sortType == null || line == null || askLine == null || tally == null) throw new MissingMemberException("captured ProcurementViewModel.SortBy, CatalogueType, AskType and ClassLimits.Tally");
        if (!Enum.GetNames(sortType).SequenceEqual(new[] { "Class", "Cost", "Build", "Service", "Empty" }) || Enum.IsDefined(sortType, YearSort)) throw new MissingMemberException("captured ProcurementViewModel.SortBy: Class, Cost, Build, Service, Empty");
        load = Need(loader.GetMethod("Load", Api.All, null, new[] { typeof(string) }, null), typeof(FrameworkElement), "XamlLoader.Load");
        sortOn = Need(procurement.GetMethod("SortOn", Api.All, null, new[] { sortType }, null), typeof(void), "ProcurementViewModel.SortOn");
        fillGroup = Need(procurement.GetMethod("FillGroup", Api.All, null, new[] { group, line, tally }, null), typeof(void), "ProcurementViewModel.FillGroup");
        fillAsked = Need(procurement.GetMethod("FillAskGroup", Api.All, null, new[] { group, askLine, tally }, null), typeof(void), "ProcurementViewModel.FillAskGroup");
        sortedBy = Need(procurement.GetField("_sort", Api.All), sortType, "ProcurementViewModel._sort");
        ascending = Need(procurement.GetField("_ascending", Api.All), typeof(bool), "ProcurementViewModel._ascending");
        entryUnit = Need(entry.GetField("unit", Api.All), typeof(string), "CatalogueEntry.unit");
        askedUnit = Need(request.GetField("Unit", Api.All), typeof(string), "RequestClass.Unit");
        askedEntry = Need(request.GetField("Entry", Api.All), entry, "RequestClass.Entry");
        catalogueRows = Need(line.GetField("Rows", Api.All), typeof(List<>).MakeGenericType(entry), "CatalogueType.Rows");
        catalogueFirst = Need(line.GetField("Unlocked", Api.All), typeof(int), "CatalogueType.Unlocked");
        askRows = Need(askLine.GetField("Rows", Api.All), typeof(List<>).MakeGenericType(request), "AskType.Rows");
        askFirst = Need(askLine.GetField("Open", Api.All), typeof(int), "AskType.Open");
    }

    private static FieldInfo catalogueRows, catalogueFirst, askRows, askFirst;

    private static void HookYard(Assembly a)
    {
        BindYard(a, out var load);
        Api.Postfix(load, typeof(WorldUnitLists), nameof(AfterLoad), HarmonyId);
    }

    // With the first Shipyard window, for the reason given at HookTab.
    internal static void HookList()
    {
        if (yardHooked) return;
        yardHooked = true;
        Api.Postfix(sortOn, typeof(WorldUnitLists), nameof(AfterSortOn), HarmonyId);
        Api.Hooks(fillGroup, typeof(WorldUnitLists), nameof(BeforeFillGroup), null, HarmonyId);
        Api.Hooks(fillAsked, typeof(WorldUnitLists), nameof(BeforeFillAsked), null, HarmonyId);
    }

    private static void StopYard(Exception ex)
    {
        if (yardOff) return;
        yardOff = true;
        Api.LogFailure("GCO unit lists: sorting by year in the Shipyard stopped; Dynamic Campaign Mod's own order retained", ex);
        try { if (yearHead != null) yearHead.Visibility = Visibility.Collapsed; } catch (Exception) { }
    }

    private static bool ByYear(object model) => Convert.ToInt32(sortedBy.GetValue(model)) == YearSort;

    // DCM has made the list, what may be ordered first, and is about to show it.
    internal static void BeforeFillGroup(object __instance, object __1) => Fill(__instance, __1, catalogueRows, catalogueFirst, entryUnit, row => row);
    internal static void BeforeFillAsked(object __instance, object __1) => Fill(__instance, __1, askRows, askFirst, askedUnit, row => askedEntry.GetValue(row));

    private static void Fill(object model, object line, FieldInfo rows, FieldInfo first, FieldInfo unit, Func<object, object> entry)
    {
        if (yardOff || line == null) return;
        try
        {
            if (!ByYear(model)) return;
            var list = (IList)rows.GetValue(line);
            bool up = (bool)ascending.GetValue(model);
            object Key(object row) => WorldShipyard.Own(model, entry(row)) && WorldShipyard.FirstYear(unit.GetValue(row) as string) is int year && year > 0 ? year : (object)null;
            int may = Math.Min((int)first.GetValue(line), list.Count);
            var all = list.Cast<object>().ToList();
            var sorted = Order(all.Take(may), Key, up).Concat(Order(all.Skip(may), Key, up)).ToList();
            for (int i = 0; i < sorted.Count; i++) list[i] = sorted[i];
        }
        catch (Exception ex) { StopYard(ex); }
    }

    internal static void AfterLoad(string __0, FrameworkElement __result)
    {
        if (yardOff || __0 != "ShipyardWindow.xaml" || !WorldOpeningBriefing.IsWorldCampaign()) return;
        try
        {
            if (!((__result?.FindName("ShipyardScroll") as FrameworkElement)?.Parent is Grid catalogue)) throw new MissingMemberException("captured Shipyard list ShipyardScroll");
            var line = catalogue.Children.OfType<Grid>().FirstOrDefault(g => Grid.GetRow(g) == 1) ?? throw new MissingMemberException("captured Shipyard headings");
            var name = line.Children.OfType<Button>().FirstOrDefault(b => Grid.GetColumn(b) == 4) ?? throw new MissingMemberException("captured Shipyard heading CLASS");
            HookList();
            yearHead = AttachYear(line, name);
        }
        catch (Exception ex) { StopYard(ex); }
    }

    // Beside CLASS, over the names: the years stand after the names. The look and the arrow are those of DCM's own headings.
    internal static Button AttachYear(Grid line, Button name)
    {
        var head = new Button { Name = YearHeadName, Content = "YEAR", Focusable = false, Style = name.Style, ToolTip = "The year the class entered service", HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(60f, 0f, 0f, 0f) };
        Grid.SetColumn(head, 4);
        line.Children.Add(head);
        head.Click += (s, e) =>
        {
            if (yardOff) return;
            try { if (procurement.IsInstanceOfType(line.DataContext)) sortOn.Invoke(line.DataContext, new[] { Enum.ToObject(sortType, YearSort) }); }
            catch (Exception ex) { StopYard(ex); }
        };
        line.DataContextChanged += (s, e) => Tag(head, line.DataContext);
        Tag(head, line.DataContext);
        return head;
    }

    internal static void AfterSortOn(object __instance) => Tag(yearHead, __instance);

    private static void Tag(Button head, object model)
    {
        if (yardOff || head == null) return;
        try { head.Tag = procurement.IsInstanceOfType(model) && ByYear(model) ? ((bool)ascending.GetValue(model) ? "up" : "down") : ""; }
        catch (Exception ex) { StopYard(ex); }
    }
}
