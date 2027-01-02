using System;
using System.Collections.Generic;
using System.Linq;

namespace Sest.RuntimeFixes;

// The land war in the GCO map's F11 window: its part of the Forces page, and
// the order "Choose the next free division". What they say is worked out in
// LandWarRules.cs, which needs no window.
internal static partial class LandWarRules
{
    // The land war on the Forces page: the fronts, and under a heading of its
    // own what is on its way to them.
    internal static void Page(Picture p, CampaignCosts.CostView v)
    {
        void Item(string text) => v.AddDetail(CostLineKind.Item, text);
        v.AddHeading("THE LAND WAR", p.Fronts.Count == 0 ? "no fighting now" : p.Fronts.Count + (p.Fronts.Count == 1 ? " front" : " fronts") + " with fighting, " + p.Divisions + " divisions on land");
        foreach (var f in p.Fronts)
        {
            v.AddHeading(f.Name, Attack(f), true, CostLineKind.Mission);
            Item(Stand(f));
            Item("Ours: " + f.Ours + ". Enemy: " + f.Theirs + ".");
            Item(Fed(f));
            foreach (string line in Fleet(f)) v.AddDetail(CostLineKind.Amount, line);
        }
        if (p.Quiet.Count > 0) v.AddDetail(CostLineKind.Time, "No fighting | " + string.Join(" | ", p.Quiet));
        int due = p.Groups.Sum(g => Math.Max(0, g.Count - g.Arrived));
        v.AddHeading("REINFORCEMENTS AND DIVISIONS AT SEA", due + " due, " + (p.AtSea.Count == 0 ? "none" : p.AtSea.Count.ToString()) + " at sea", true);
        v.AddDetail(CostLineKind.Body, NextDivision(p));
        foreach (var g in p.Groups.OrderBy(g => g.Arrived >= g.Count).ThenBy(g => g.Next).ThenBy(g => g.Name, StringComparer.Ordinal)) Item(Due(g, p.Now));
        foreach (var s in p.AtSea) Item(Sailing(s));
        if (p.AtSea.Count > 0) v.AddDetail(CostLineKind.Time, "A division is lost with its ships. Escort them.");
    }

    // The order "Choose the next free division". change: alters the saved wish.
    internal static PageOrder Order(Picture p, Action<Action<LandWish>> change)
    {
        if (p.Wish == null && p.WishClosed == null) return null;
        return new PageOrder { Key = "land:next", Title = "Choose the next free division", Lock = p.WishClosed == null ? null : p.WishClosed.Contains("Career") ? "not in a Career" : "another mod does", Note = p.WishClosed ?? NextDivision(p),
            Draw = p.WishClosed != null ? (Action<CampaignCosts.CostView>)null : v => Next(p, v, how => { change(how); v.Changed(); }) };
    }

    private static void Next(Picture p, CampaignCosts.CostView v, Action<Action<LandWish>> change)
    {
        v.AddDetail(CostLineKind.Body, NextDivision(p));
        // The first name is "no wish": DCM's own turn, or wherever it is needed most.
        void Pick(string label, IList<string> names, int now, Action<int> set, IList<string> more = null) => v.AddChoice(new PageChoice { Label = label, Value = names[now] + (more?[now] ?? ""), Names = names, More = more, Now = now, Form = true, Long = names.Count > 3, Set = i => { if (i != now) set(i); } });
        Pick("Nation", p.Nations.Select(p.Called).Prepend("In turn").ToList(), p.Wish.Set ? p.Nations.IndexOf(p.Wish.Nation) + 1 : 0, i => change(w => w.PickNation(i == 0 ? null : p.Nations[i - 1], p.Kinds)));
        if (p.Wish.Set)
        {
            var kinds = p.Kinds(p.Wish.Nation);
            Pick("Kind", kinds, Math.Max(0, kinds.IndexOf(p.Wish.Type)), i => change(w => w.PickType(kinds[i])), kinds.Select(Price).ToList());
            Pick("Front", p.OpenFronts.Select(f => FrontName(p, f)).Prepend("Where it is needed most").ToList(), p.Wish.Front == null ? 0 : p.OpenFronts.IndexOf(p.Wish.Front) + 1, i => change(w => w.PickFront(i == 0 ? null : p.OpenFronts[i - 1])));
        }
        if (p.Wish.Unsent != null) v.AddDetail(CostLineKind.Time, p.Wish.Unsent);
    }
}
