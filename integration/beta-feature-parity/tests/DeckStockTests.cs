using System;
using System.Collections.Generic;
using System.Linq;
using Sest.RuntimeFixes;

// Runtime 1.10.1 DeckStockRules: a lost ship's flight deck stock (a points
// pool and SupplyCategory counts, FlightDeck on 0.9.3-261216) as rounds of its
// own air group. Pure rules, compiled from the runtime source; no game.
static class DeckStockTests
{
    static int checks;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception(why); }
    static Dictionary<string, int> L(params object[] pairs)
    {
        var d = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i + 1 < pairs.Length; i += 2) d[(string)pairs[i]] = (int)pairs[i + 1];
        return d;
    }
    static DeckStockRules.VehicleType T(int aboard, params Dictionary<string, int>[] loadouts)
    {
        var t = new DeckStockRules.VehicleType { Aboard = aboard };
        t.Loadouts.AddRange(loadouts);
        return t;
    }
    static long R(DeckStockRules.Result r, string key) => r.Rounds.TryGetValue(key, out var v) ? v : 0;
    static string Show(DeckStockRules.Result r) => string.Join(", ", r.Rounds.OrderBy(p => p.Key).Select(p => p.Key + "=" + p.Value)) + (r.Unresolved ? " (unresolved)" : "");

    static void Main()
    {
        // Game data: AmmoPoints and SupplyCategory as Utils.GetAmmoLoadInfo reads them.
        var rounds = new Dictionary<string, DeckStockRules.RoundInfo>(StringComparer.OrdinalIgnoreCase) {
            ["wp_umgt-1"] = new DeckStockRules.RoundInfo { Category = "AirTorpedo", Points = 0 },
            ["wp_at-1"] = new DeckStockRules.RoundInfo { Category = "AirTorpedo", Points = 0 },
            ["wp_rgb-nm1"] = new DeckStockRules.RoundInfo { Category = "", Points = 5 },
            ["wp_fab-250"] = new DeckStockRules.RoundInfo { Category = "", Points = 50 },
            ["all_air_chaff_standard"] = new DeckStockRules.RoundInfo { Category = "", Points = 0 },
            ["usn_agm-84d"] = new DeckStockRules.RoundInfo { Category = "Harpoon", Points = 45 },
            ["x"] = new DeckStockRules.RoundInfo { Category = "", Points = 10 },
            ["y"] = new DeckStockRules.RoundInfo { Category = "", Points = 10 },
        };
        int lookups = 0;
        Func<string, DeckStockRules.RoundInfo> info = name => { lookups++; return rounds.TryGetValue(name, out var v) ? v : null; };

        // A Ka-27 deck (launched, none aboard): ASW, torpedo-only and bomb fits.
        var ka27 = T(0, L("wp_umgt-1", 1, "wp_rgb-nm1", 12, "all_air_chaff_standard", 15), L("wp_umgt-1", 2), L("wp_fab-250", 2, "missing_round", 4));
        var a = DeckStockRules.Convert(400, L("AirTorpedo", 10), new[] { ka27 }, info);
        Check(!a.Unresolved, "A Ka-27 deck resolves: " + Show(a));
        Check(R(a, "deck/wp_umgt-1") == 10, "Ten AirTorpedo become ten of the torpedo the air group loads: " + Show(a));
        Check(R(a, "deck/wp_rgb-nm1") == 40 && R(a, "deck/wp_fab-250") == 4, "The 400-point pool splits evenly over the two fits that draw on it, 200 points each: " + Show(a));
        Check(R(a, "deck/all_air_chaff_standard") == 0 && R(a, "deck/missing_round") == 0, "Rounds with no points or no file are not in the pool: " + Show(a));
        Check(a.Rounds.Keys.All(k => k.StartsWith(DeckStockRules.Prefix)), "Every deck round is marked as deck stock");
        int before = lookups;
        DeckStockRules.Convert(400, L("AirTorpedo", 10), new[] { ka27 }, info);
        Check(lookups - before <= 6, "Each round's file is read once per conversion: " + (lookups - before));

        // A category with two torpedoes splits by how often the fits carry
        // them, and always adds up to the whole count (largest remainder).
        var two = T(1, L("wp_umgt-1", 2), L("wp_at-1", 1));
        var b = DeckStockRules.Convert(0, L("AirTorpedo", 7), new[] { two }, info);
        Check(R(b, "deck/wp_umgt-1") == 5 && R(b, "deck/wp_at-1") == 2 && !b.Unresolved, "7 torpedoes split 2:1 as 5 and 2: " + Show(b));
        foreach (int n in new[] { 1, 2, 3, 10, 11, 101 })
        {
            var c = DeckStockRules.Convert(0, L("AirTorpedo", n), new[] { two }, info);
            Check(c.Rounds.Values.Sum() == n, "The parts add up to the category count " + n + ": " + Show(c));
        }

        // Nothing in the air group can stand for a category or the pool: "+ ?".
        var d = DeckStockRules.Convert(0, L("Harpoon", 4), new[] { ka27 }, info);
        Check(d.Unresolved && d.Rounds.Count == 0, "A Harpoon count with no Harpoon in the air group stays unknown: " + Show(d));
        var e = DeckStockRules.Convert(100, null, new[] { T(2, L("wp_umgt-1", 2)) }, info);
        Check(e.Unresolved, "A points pool whose air group loads only category rounds stays unknown: " + Show(e));
        var f = DeckStockRules.Convert(100, null, new DeckStockRules.VehicleType[0], info);
        Check(f.Unresolved, "A pool on a deck with no aircraft type stays unknown");
        var g = DeckStockRules.Convert(0, L("AirTorpedo", 0), new[] { ka27 }, info);
        Check(!g.Unresolved && g.Rounds.Count == 0, "An empty deck adds nothing and is complete");
        Check(DeckStockRules.Empty(0, null) && !DeckStockRules.Empty(0.5, null) && !DeckStockRules.Empty(0, L("Harpoon", 1)), "Empty() reads the pool and the counts");

        // Aircraft types weigh by the number aboard (at least one).
        var h = DeckStockRules.Convert(100, null, new[] { T(3, L("x", 1)), T(0, L("y", 1)) }, info);
        Check(R(h, "deck/x") == 8 && R(h, "deck/y") == 3, "3 aboard against none: shares 0.75 and 0.25 of 10 rounds, rounded: " + Show(h));
        var small = DeckStockRules.Convert(4, null, new[] { T(1, L("x", 1)) }, info);
        Check(!small.Unresolved && small.Rounds.Count == 0, "Less than half a round left is no round, and not unknown: " + Show(small));

        // Weapons on an aircraft being readied: its loadout, exactly.
        var loaded = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        DeckStockRules.AddLoadout(loaded, L("wp_umgt-1", 1, "wp_rgb-nm1", 12, "none", 0), 2);
        DeckStockRules.AddLoadout(loaded, L("wp_umgt-1", 1), 0);
        DeckStockRules.AddLoadout(loaded, null, 3);
        Check(loaded.Count == 2 && loaded["wp_umgt-1"] == 2 && loaded["wp_rgb-nm1"] == 24, "Two readied Ka-27s carry two torpedoes and 24 buoys, under their own names");

        Check(DeckStockRules.Display("deck/wp_umgt-1") == "wp_umgt-1 (deck stock, est.)", "A deck row says so");
        Check(DeckStockRules.Display("wp_umgt-1") == "wp_umgt-1" && DeckStockRules.Display(null) == null, "Other rows are unchanged");

        // Points from a supply-system fit carry no rounds and are left out.
        var supply = DeckStockRules.Convert(50, null, new[] { T(1, L(), L("x", 2)) }, info);
        Check(R(supply, "deck/x") == 5 && !supply.Unresolved, "A fit with no rounds does not dilute the mix: " + Show(supply));

        Console.WriteLine("Deck stock checks passed: " + checks + " assertions; pure rules, no game execution.");
    }
}
