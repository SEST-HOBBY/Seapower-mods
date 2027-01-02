using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Sest.RuntimeFixes;

// The land war of Global Command Operations as MNO adds to it: when a named
// reinforcement arrives, which nation and front the player wants the next free
// division from and for, the port a nation ships its divisions from, and the
// words of the Land war page (F11). No game, no reflection: WorldLandWar.cs
// reads and drives Dynamic Campaign Mod (DCM) with it.

// The player's wish for the divisions a side raises by itself. Kept with the
// saved game in CampaignScore. No nation: DCM takes them in its own turn.
internal sealed class LandWish
{
    internal string Nation, Type, Front; // Front null: wherever the line needs one most
    internal string Unsent;              // why the last one went DCM's own way

    internal bool Set => Nation != null && Type != null;

    // The kinds a player can ask for, and how long each takes against a plain
    // infantry division. DCM raises every kind in the same time, in a fixed mix;
    // choosing only the heavy ones has its price here.
    internal static readonly KeyValuePair<string, double>[] Kinds =
    {
        new KeyValuePair<string, double>("infantry", 1), new KeyValuePair<string, double>("mechanised", 1.25), new KeyValuePair<string, double>("marines", 1.25),
        new KeyValuePair<string, double>("airborne", 1.25), new KeyValuePair<string, double>("armour", 1.5)
    };
    internal static double Cost(string type) => Kinds.Where(k => k.Key == type).Select(k => k.Value).DefaultIfEmpty(1).First();

    internal Dictionary<string, object> Save()
    {
        var kept = new Dictionary<string, object>();
        if (Set) { kept["nation"] = Nation; kept["type"] = Type; }
        if (Front != null) kept["front"] = Front;
        return kept;
    }

    internal static LandWish Load(Dictionary<string, object> kept)
    {
        string At(string key) => kept.TryGetValue(key, out object value) ? value as string : null;
        var wish = new LandWish { Nation = At("nation"), Type = At("type"), Front = At("front") };
        if (!wish.Set) wish.Nation = wish.Type = null;
        return wish;
    }

    // One step through a list whose first entry is "no wish" (null).
    internal static string Next(IList<string> all, string now, int step)
    {
        int n = all.Count + 1, i = now == null ? 0 : all.IndexOf(now) + 1;
        i = ((i + step) % n + n) % n;
        return i == 0 ? null : all[i - 1];
    }

    // kinds: what a nation can raise, in the order of Kinds.
    internal void StepNation(IList<string> nations, Func<string, IList<string>> kinds, int step)
    {
        Nation = Next(nations, Nation, step);
        if (Nation == null) Type = null;
        else if (!kinds(Nation).Contains(Type)) Type = kinds(Nation).First();
        Unsent = null;
    }

    internal void StepType(IList<string> kinds, int step)
    {
        if (!Set) return;
        int n = kinds.Count;
        Type = kinds[((Math.Max(0, kinds.IndexOf(Type)) + step) % n + n) % n];
        Unsent = null;
    }

    internal void StepFront(IList<string> fronts, int step)
    {
        Front = Next(fronts, Front, step);
        Unsent = null;
    }
}

internal static class LandWarRules
{
    // ---- Named reinforcements ---------------------------------------------
    //
    // "count" divisions in "days" days: evenly spread, the last on the last day,
    // so 3 in 9 days come on days 3, 6 and 9 and a single one on day "days".
    // DCM counts from a start of its own and sends the first one at that moment;
    // this start puts them right.

    internal static DateTime CountFrom(DateTime opening, double days, int count) => opening.AddDays(days / Math.Max(1, count));

    // Arrival of the nth (from 1) by DCM's own count from its start.
    internal static DateTime Arrives(DateTime countFrom, double days, int count, int nth) => countFrom.AddDays(days * (nth - 1) / Math.Max(1, count));

    // ---- Ports of embarkation ---------------------------------------------
    //
    // DCM ships a nation's new division from its first main base by name. For
    // the United States that is Bahrain. Troops leave from home: the Pacific
    // from Puget Sound, the Atlantic and the Gulf from Norfolk. By the
    // longitude of the front; the other coast if the first is lost.
    internal static string[] Embark(string nation, double frontLon)
    {
        if (nation != "US") return null;
        double lon = ((frontLon + 180) % 360 + 360) % 360 - 180;
        const string norfolk = "usa_norfolk_naval_station_norfolk", kitsap = "usp_kitsap_bremerton_psns";
        return lon > -100 && lon < 70 ? new[] { norfolk, kitsap } : new[] { kitsap, norfolk };
    }

    // ---- Armies that stay at home --------------------------------------------
    //
    // DCM raises a side's divisions in turn from all its nations and sends each
    // where the line is weakest, so a South Korean infantry division sailed alone
    // from Jinhae to Gdynia. An army with a front of its own is raised for that
    // front only; the US, UK, France, Germany, Australia and Russia go anywhere.
    private static readonly string[] Europe = { "high_north", "karelia", "baltic" };
    private static readonly Dictionary<string, string[]> OwnFronts = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["South_Korea"] = new[] { "front01" }, ["North_Korea"] = new[] { "front01" }, ["RoC"] = new[] { "taiwan" }, ["Japan"] = new[] { "hokkaido", "nansei" },
        ["China"] = new[] { "taiwan", "nansei" }, ["Norway"] = Europe, ["Sweden"] = Europe, ["Finland"] = Europe, ["Denmark"] = Europe, ["Estonia"] = Europe,
        ["Latvia"] = Europe, ["Lithuania"] = Europe, ["Poland"] = Europe, ["Belarus"] = Europe,
    };

    internal static bool Serves(string nation, string front) => nation == null || front == null || !OwnFronts.TryGetValue(nation, out var own) || own.Contains(front)
        || !OwnFronts.Values.Any(f => f.Contains(front)); // a front of a later campaign: no opinion

    // ---- The page ----------------------------------------------------------

    internal sealed class Port { internal string Name; internal double Brings; internal string From; }

    internal sealed class Front
    {
        internal string Id, Name;
        internal bool OursToAttack;             // the side the front's attack belongs to
        internal string Posture;                // DCM's: Push, Counter, Hold
        internal double Ground, Supply, Overland; // shares of 1
        internal int Taken, Lost;               // areas in the last 24 hours
        internal string Ours, Theirs, TheirStanding;
        internal List<string> Threats = new List<string>();
        internal List<Port> Ports = new List<Port>();
        internal List<string> TheirPorts = new List<string>();
        internal bool AirOrder, AirReach;
        internal int Aircraft, AirCounts = AirFull; // on it; how many count, 0 where another mod sets that
        internal DateTime AirUntil;             // default: support that stands, with no end
    }

    internal sealed class Group { internal string Name, Front; internal int Arrived, Count; internal DateTime Next; internal double After; internal bool Open, Waiting; }
    internal sealed class Voyage { internal string Division, From, To, Convoy; internal double Nm = -1; internal bool Loading; }

    internal sealed class Picture
    {
        internal DateTime Now;
        internal List<Front> Fronts = new List<Front>();
        internal List<string> Quiet = new List<string>();
        internal List<Group> Groups = new List<Group>();
        internal List<Voyage> AtSea = new List<Voyage>();
        internal int Divisions;
        internal double Every;                  // days between two free divisions
        internal double HoursToNext = -1;       // below 0: none is being raised
        internal string InTurn;                 // DCM's own next one, "Japan, infantry"
        internal LandWish Wish;
        internal string WishClosed;             // why the player cannot choose, null when he can
        internal List<string> Nations = new List<string>(), OpenFronts = new List<string>(); // to choose from; fronts by id
        internal Func<string, IList<string>> Kinds = n => new string[0];
        internal Dictionary<string, string> Names = new Dictionary<string, string>(); // every front's, by id
        internal Func<string, string> Called = n => n; // a nation's name in full
    }

    internal const int AirFull = 8;             // aircraft over a front that count, DCM's own limit
    internal const double GoodPort = 0.95;

    // An order's end for the page. Expanded Ground Forces keeps an order for air
    // support open on every front for years: that one has no end to tell.
    internal static DateTime AirEnd(DateTime now, DateTime deadline) => (deadline - now).TotalDays > 365 ? default : deadline;

    internal static string Percent(double share) => Math.Round(100 * Math.Max(0, Math.Min(1, share))).ToString("0", CultureInfo.InvariantCulture) + "%";
    internal static string Day(DateTime at) => at.ToString("d MMM", CultureInfo.InvariantCulture);
    internal static string Hour(DateTime at) => at.ToString("d MMM HH:mm", CultureInfo.InvariantCulture);
    internal static string Joined(IEnumerable<string> names)
    {
        var all = names.ToList();
        return all.Count < 2 ? string.Concat(all) : string.Join(", ", all.Take(all.Count - 1)) + " and " + all[all.Count - 1];
    }

    internal static string Areas(int n) => n == 1 ? "1 area" : n + " areas";

    internal static string In(double hours) => hours < 1.5 ? "within the hour" : hours < 48 ? "in " + Math.Round(hours).ToString("0", CultureInfo.InvariantCulture) + " hours"
        : "in " + Math.Round(hours / 24).ToString("0", CultureInfo.InvariantCulture) + " days";

    internal static string Attack(Front f) => f.OursToAttack ? "the attack is ours" : "the enemy has the attack";

    // What our own troops do there, in one sentence.
    internal static string Stand(Front f)
    {
        string now = f.Posture == "Push" ? "Our troops are attacking" : f.Posture == "Counter" ? "Our troops hold and counter-attack where they can" : "Our troops hold";
        string ground = f.Taken == 0 && f.Lost == 0 ? "no ground changed hands in 24 hours"
            : "in 24 hours we took " + Areas(f.Taken) + " and lost " + f.Lost.ToString(CultureInfo.InvariantCulture);
        return now + "; " + ground + ". We hold " + Percent(f.Ground) + " of it.";
    }

    internal static string Fed(Front f)
    {
        var from = new List<string>();
        if (f.Overland > 0) from.Add("overland " + Percent(f.Overland));
        foreach (var p in f.Ports.Take(3)) from.Add(p.Name + " " + Percent(p.Brings) + (p.From == null ? "" : ", from " + p.From));
        return "Supply " + Percent(f.Supply) + (from.Count == 0 ? ": nothing reaches them." : ": " + string.Join("; ", from) + ".");
    }

    // What ships and aircraft can do for this front now, the pressing first.
    internal static List<string> Fleet(Front f)
    {
        var can = new List<string>();
        can.AddRange(f.Threats);
        // DCM counts what comes overland and the best port, not the sum of the ports.
        var best = f.Ports.OrderByDescending(p => p.Brings).FirstOrDefault();
        var thin = f.Ports.Where(p => p.From != null && p.Brings < GoodPort).OrderByDescending(p => p.Brings).FirstOrDefault();
        double without = Math.Min(1, f.Overland + f.Ports.Where(p => p != best).Select(p => p.Brings).DefaultIfEmpty(0).Max());
        if (best == null) can.Add("No port of ours feeds these troops: they have only what comes overland.");
        else if (f.Supply < GoodPort && thin != null) can.Add("Clear the sea lane into " + thin.Name + ": it brings " + Percent(thin.Brings) + " of what it should.");
        else if (best.From != null && without < f.Supply - 0.05) can.Add("Keep the sea lane into " + best.Name + " open: without it supply falls to " + Percent(without) + ".");
        if (f.AirOrder)
            can.Add((f.AirUntil == default ? "Standing air support" : "Air support order until " + Hour(f.AirUntil)) + ": " +
                (f.AirCounts == 0 ? f.Aircraft + " of our aircraft are on it" : Math.Min(f.Aircraft, f.AirCounts) + " of " + f.AirCounts + " aircraft that count are on it") +
                (f.AirCounts > 0 && f.Aircraft >= f.AirCounts ? "." : f.AirReach ? ". More are in reach (AIR OPS)." : ". No other aircraft of ours reach it: bring a carrier closer."));
        else if (!f.AirReach) can.Add("No aircraft of ours reach this front. A carrier closer in could, once the Admiralty orders air support.");
        if (f.TheirPorts.Count > 0) can.Add("The enemy is supplied through " + Joined(f.TheirPorts.Count > 3 ? f.TheirPorts.Take(3).Concat(new[] { (f.TheirPorts.Count - 3) + " more" }) : f.TheirPorts) + ": raid the convoys there.");
        return can;
    }

    internal static string Due(Group g, DateTime now)
    {
        string who = g.Name + " | " + g.Front + " | ";
        if (g.Arrived >= g.Count) return who + (g.Count == 1 ? "there" : "all " + g.Count + " there");
        string left = g.Count == 1 ? "" : g.Arrived + " of " + g.Count + " there, next ";
        if (!g.Open) return who + left + g.After.ToString("0.#", CultureInfo.InvariantCulture) + " days after the fighting starts there";
        if (g.Waiting) return who + left + "waits: no supplied ground of ours to arrive on";
        return who + left + Day(g.Next) + " (" + In((g.Next - now).TotalHours) + ")";
    }

    internal static string Sailing(Voyage v) => v.Division + " | " + v.From + " to " + v.To + " | " +
        (v.Loading ? "loading" : v.Nm >= 0 ? v.Nm.ToString("#,0", CultureInfo.InvariantCulture) + " nm to go" : "at sea") + (string.IsNullOrEmpty(v.Convoy) ? "" : " | " + v.Convoy);

    // DCM's own turn, or the player's wish.
    internal static string NextDivision(Picture p)
    {
        string every = "One free division every " + p.Every.ToString("0.#", CultureInfo.InvariantCulture) + " days. ";
        if (p.HoursToNext < 0) return every + "None is being raised now.";
        return every + "The next comes " + In(p.HoursToNext) + ": " + (Wished(p) ? p.Called(p.Wish.Nation) + ", " + p.Wish.Type : p.InTurn ?? "not settled") +
            ", for " + (Wished(p) && p.Wish.Front != null ? FrontName(p, p.Wish.Front) : "the front that needs it most") + ".";
    }

    private static bool Wished(Picture p) => p.WishClosed == null && p.Wish != null && p.Wish.Set;
    private static string FrontName(Picture p, string id) => p.Names.TryGetValue(id, out string name) ? name : id;

    // The page, line by line. choose: a row with two arrows, its label, its
    // value and what an arrow does (-1 or 1). change: alters the saved wish.
    internal static void Page(Picture p, Action<CostLineKind, string> summary, Action<CostLineKind, string> detail,
        Action<string, string, Action<int>> choose, Action<Action<LandWish>> change)
    {
        summary(CostLineKind.PlayerTotal, p.Divisions + " divisions on land, " + p.AtSea.Count + " at sea");
        foreach (var f in p.Fronts)
        {
            detail(CostLineKind.Mission, f.Name + " | " + Attack(f));
            detail(CostLineKind.Item, Stand(f));
            detail(CostLineKind.Item, "Ours: " + f.Ours + ". Enemy: " + f.Theirs + ".");
            detail(CostLineKind.Item, Fed(f));
            foreach (string line in Fleet(f)) detail(CostLineKind.Amount, line);
        }
        if (p.Fronts.Count == 0) detail(CostLineKind.Body, "No fighting on land now.");
        if (p.Quiet.Count > 0) detail(CostLineKind.Time, "No fighting | " + string.Join(" | ", p.Quiet));

        detail(CostLineKind.Section, "NEXT FREE DIVISION");
        detail(CostLineKind.Body, NextDivision(p));
        if (p.WishClosed != null) detail(CostLineKind.Time, p.WishClosed);
        else if (p.Wish != null)
        {
            choose("Nation", p.Wish.Set ? p.Called(p.Wish.Nation) : "In turn", step => change(w => w.StepNation(p.Nations, p.Kinds, step)));
            if (p.Wish.Set)
            {
                choose("Kind", p.Wish.Type + Price(p.Wish.Type), step => change(w => w.StepType(p.Kinds(w.Nation), step)));
                choose("Front", p.Wish.Front == null ? "Where it is needed most" : FrontName(p, p.Wish.Front), step => change(w => w.StepFront(p.OpenFronts, step)));
            }
            if (p.Wish.Unsent != null) detail(CostLineKind.Time, p.Wish.Unsent);
        }

        detail(CostLineKind.Section, "REINFORCEMENTS UNDER ORDERS");
        foreach (var g in p.Groups.OrderBy(g => g.Arrived >= g.Count).ThenBy(g => g.Next).ThenBy(g => g.Name, StringComparer.Ordinal)) detail(CostLineKind.Item, Due(g, p.Now));
        if (p.Groups.Count == 0) detail(CostLineKind.Item, "None.");
        detail(CostLineKind.Section, "DIVISIONS AT SEA");
        foreach (var v in p.AtSea) detail(CostLineKind.Item, Sailing(v));
        if (p.AtSea.Count == 0) detail(CostLineKind.Item, "None.");
        else detail(CostLineKind.Time, "A division is lost with its ships. Escort them.");
    }

    internal static string Price(string type)
    {
        double cost = LandWish.Cost(type);
        return cost == 1 ? "" : " (takes " + cost.ToString("0.##", CultureInfo.InvariantCulture) + " times as long)";
    }
}
