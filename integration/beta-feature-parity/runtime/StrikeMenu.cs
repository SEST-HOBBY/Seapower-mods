using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using SeaPower;
using SeapowerUI;
using SeapowerUI.ViewModels;

namespace Sest.RuntimeFixes;

// The strike planner from the right-click menu (owner, 30 Dec 2026: "I didn't
// see a clear way to add my ship or aircraft"): "Add to strike" on the player's
// own armed units, "Plan a strike" on contacts. Both only ask the planner, which
// answers in its next Tick. On any fault the entries stay away.
internal static class StrikeMenu
{
    private const string HarmonyId = "io.github.sest-hobby.strike-menu";
    internal const string Own = "Add to strike", Contact = "Plan a strike", Shared = "Pallets: share over targets", OneTarget = "Pallets: all at one target";
    private static bool stopped;

    internal static HookPlan[] Plan(Assembly game)
    {
        var menu = typeof(TrulyObservableCollection<ContextMenuItem>);
        return new[]
        {
            new HookPlan(Api.Method(Api.Type(game, "SeapowerUI.ViewModels.ObjectBaseViewModel"), "GetContextMenuItems", menu), typeof(StrikeMenu), null, nameof(AfterOwnMenu), null, null),
            new HookPlan(Api.Method(Api.Type(game, "SeapowerUI.MapUnitViewModel"), "GetContextMenuItems", menu), typeof(StrikeMenu), null, nameof(AfterMapMenu), null, null)
        };
    }

    internal static void Install(Assembly game) { foreach (var h in Plan(game)) h.Apply(HarmonyId); }

    internal static void AfterOwnMenu(ObjectBaseViewModel __instance, TrulyObservableCollection<ContextMenuItem> __result) => Add(__instance?._objectBase, __result);
    internal static void AfterMapMenu(MapUnitViewModel __instance, TrulyObservableCollection<ContextMenuItem> __result) => Add(__instance?.Unit?.BaseObject, __result);

    private static void Add(ObjectBase unit, TrulyObservableCollection<ContextMenuItem> menu)
    {
        if (stopped || menu == null || unit == null || !MnoTools.StrikeOn) return;
        try
        {
            if (!TacticalPicture.Playing) return;
            if (TacticalPicture.Armed(unit))
            {
                Pallets(unit, menu);
                if (Has(menu, Own)) return;
                var flight = unit.Formation == null ? new List<ObjectBase>() : unit.Formation.Stations.Select(s => s?.UnitObject).Where(TacticalPicture.Armed).ToList();
                if (flight.Count < 2) { menu.Add(Item(Own, () => StrikePlanner.Join(new[] { unit }))); return; }
                var items = new TrulyObservableCollection<ContextMenuItem> { Item("This unit", () => StrikePlanner.Join(new[] { unit })), Item("Its whole formation (" + flight.Count + ")", () => StrikePlanner.Join(flight)) };
                menu.Add(new ContextMenuItem(Own, items));
            }
            else if (TacticalPicture.Contact(unit) is Vehicle v && TacticalPicture.Kind(v, out var kind) && kind != ContactKind.Missile && kind != ContactKind.Torpedo && kind != ContactKind.Buoy && !Has(menu, Contact)) menu.Add(Item(Contact, () => StrikePlanner.Plan(unit)));
        }
        catch (Exception ex) { Stop(ex); }
    }

    // An aircraft with missile pallets: one target for each box, or shared out.
    private static void Pallets(ObjectBase unit, TrulyObservableCollection<ContextMenuItem> menu)
    {
        if (!PalletRelease.On || Has(menu, Shared) || Has(menu, OneTarget) || !unit.GetAllAvailableAmmoSorted().Any(a => a.Value > 0 && PalletRelease.Kind(a.Key) != null)) return;
        menu.Add(Item(PalletRelease.Share ? OneTarget : Shared, () =>
        {
            PalletRelease.Share = !PalletRelease.Share;
            TacticalPicture.Tell(unit, PalletRelease.Share ? "Missile pallets now share their missiles over several targets: the strike plan's, or hostile ships or land targets like the one you attack within " + PalletRelease.Near + " nm of it." : "All missiles of a pallet now go for the one target you attack.");
        }));
    }

    private static bool Has(TrulyObservableCollection<ContextMenuItem> menu, string title) => menu.Any(i => i?.Label is string label && label == title);
    private static ContextMenuItem Item(string text, Action act) => new ContextMenuItem(text, null, new DelegateCommand((Action<object>)(_ => { if (!stopped) try { act(); } catch (Exception ex) { Stop(ex); } })));

    private static void Stop(Exception ex)
    {
        stopped = true;
        Api.LogFailure("right-click entries of the strike planner stopped; its window works as before", ex);
    }
}
