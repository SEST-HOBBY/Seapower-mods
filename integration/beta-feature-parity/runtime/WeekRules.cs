using System;
using System.Collections.Generic;
using System.Linq;

namespace Sest.RuntimeFixes;

// "Forward a week" in Global Command Operations (owner, 1 Jan 2027, on a card:
// "Add a week with standing orders"). The four standing orders, the groups the
// staff has sent to refuel and the HQ orders it has taken. Without game code;
// WorldWeek.cs carries them out. Saved with the campaign's score, so a group in
// port is not forgotten when the week is cut short.
internal sealed class WeekOrders
{
    internal const string Format = "mno-week/1";
    internal static readonly double[] Levels = { 0, 0.3, 0.4, 0.5, 0.6 };
    internal static readonly string[] LevelWords = { "no: stay out", "to port at 30 %", "to port at 40 %", "to port at 50 %", "to port at 60 %" };
    internal static readonly string[] ContactWords = { "fight when stronger", "only to protect", "avoid" };
    internal static readonly string[] OfferWords = { "wait for me", "staff takes what fits" };
    internal static readonly double[] Drops = { 0, 50, 100, 150 };
    internal static readonly string[] DropWords = { "", "down by 50", "down by 100", "down by 150" };
    internal const double Odds = 1.25;       // "stronger"
    internal const int JobsAtOnce = 3;
    internal const double MostInPort = 48, RearmEveryDays = 5;

    // The rows of the page, in order; a press takes the next choice.
    internal const int Rows = 6;
    internal static readonly string[] Tips =
    {
        "When fuel or missiles fall to this level, or port is getting far, a group goes to refuel and rearm, then back to its task",
        "What your ships do when they meet the enemy. Groups that escort, cover or guard something stand their ground unless you say avoid. An important battle always stops the clock and is yours.",
        "Offers kept for you stay open until twelve hours after the week. Or your staff takes those that an idle group can reach in time, three at once at most.",
        "Stops the week when a base of yours is attacked or threatened. A lost base or a landing always stops it.",
        "Stops the week, within the hour, when a ship under your command is lost",
        "Stops the week when your side's war will has fallen by this much"
    };
    private static string Yes(bool yes) => yes ? "wake me" : "let me sleep";
    internal string Row(int which) => which switch
    {
        0 => "Fuel and missiles: " + LevelWords[Level],
        1 => "Contacts: " + ContactWords[Contacts],
        2 => "Orders from HQ: " + OfferWords[Offers],
        3 => "Base attacked: " + Yes(WakeBase),
        4 => "Ship lost: " + Yes(WakeShip),
        _ => "War will: " + (Drop == 0 ? "let me sleep" : "wake me when " + DropWords[Drop])
    };
    internal void Next(int which)
    {
        switch (which)
        {
            case 0: Level = (Level + 1) % Levels.Length; break;
            case 1: Contacts = (Contacts + 1) % ContactWords.Length; break;
            case 2: Offers = (Offers + 1) % OfferWords.Length; break;
            case 3: WakeBase = !WakeBase; break;
            case 4: WakeShip = !WakeShip; break;
            default: Drop = (Drop + 1) % Drops.Length; break;
        }
    }

    internal int Level = 2, Contacts, Offers, Drop = 2;
    internal bool WakeBase = true, WakeShip = true;
    internal readonly List<Away> Gone = new List<Away>();
    internal readonly List<Job> Jobs = new List<Job>();
    internal readonly Dictionary<int, DateTime> Served = new Dictionary<int, DateTime>(); // when a group last left port after a visit
    internal readonly Dictionary<string, int> Tally = new Dictionary<string, int>(StringComparer.Ordinal);

    // What a group was doing, and where, when it was sent to port.
    internal sealed class Away
    {
        internal int Group; internal bool InPort; internal DateTime Since;
        internal double Lat, Lon;
        internal string Kind, Base, Segment, Cell; internal double TaskLat, TaskLon, Area; internal int Target;
        internal List<double> Shape = new List<double>(); // an area the player drew: lat, lon, lat, lon ...
    }

    // An order of HQ's that the staff gave to a group; Port: where it came from, null = it was at sea.
    internal sealed class Job { internal int Order, Group; internal string Port; internal double Lat, Lon; }

    internal Away Of(int group) => Gone.FirstOrDefault(a => a.Group == group);
    internal bool Busy(int group) => Of(group) != null || Jobs.Any(j => j.Group == group);

    // Early enough to get there: "range" is what the thirstiest ship still has in
    // her, "way" the distance to port. Missiles alone do not send a group home
    // again within five days, for a port may not have them.
    internal bool GoHome(int group, double fuel, double ammo, double range, double way, DateTime now)
    {
        if (Level == 0) return false;
        double level = Levels[Level];
        return fuel < level || range < way * 1.5 || ammo < level && !(Served.TryGetValue(group, out var last) && (now - last).TotalDays < RearmEveryDays);
    }

    internal static bool Ready(double fuel, double ammo, double hours) => fuel >= 0.95 && ammo >= 0.95 || hours >= MostInPort && fuel >= 0.6;

    // Whether our ships try to break away from this contact before anybody asks the player.
    internal bool Avoids(bool protects, double ours, double theirs) => Contacts == 2 || Contacts == 1 && !protects || Contacts == 0 && !protects && theirs > 0 && ours < theirs * Odds;

    internal bool Fell(double from, double to) => Drop > 0 && from - to >= Drops[Drop];

    internal void Count(string what, int n = 1) { Tally.TryGetValue(what, out int had); Tally[what] = had + n; }
    private int N(string what) => Tally.TryGetValue(what, out int n) ? n : 0;

    // The staff's line in "While you were away".
    internal string Summary(int waiting)
    {
        var all = new List<string>();
        if (N("sent") > 0) all.Add(CalmPlay.Number(N("sent"), "group") + " went to refuel and rearm");
        if (N("back") > 0) all.Add(CalmPlay.Number(N("back"), "group") + " sailed again");
        if (Gone.Count > 0) all.Add(Gone.Count == 1 ? "one is still on its way or in port" : Gone.Count + " are still on their way or in port");
        if (N("noport") > 0) all.Add(CalmPlay.Number(N("noport"), "group") + " low on fuel or missiles found no port");
        if (N("avoided") > 0) all.Add("your ships broke away from " + CalmPlay.Number(N("avoided"), "contact"));
        if (N("taken") > 0) all.Add(CalmPlay.Number(N("taken"), "order") + " of HQ's taken");
        if (N("done") > 0) all.Add(CalmPlay.Number(N("done"), "order") + " carried out");
        if (N("failed") > 0) all.Add(CalmPlay.Number(N("failed"), "order") + " not carried out");
        if (N("operations") > 0) all.Add(CalmPlay.Number(N("operations"), "operation") + " given to your commanders");
        if (waiting > 0) all.Add(CalmPlay.Number(waiting, "offer") + (waiting == 1 ? " of HQ's waits for you" : " of HQ's wait for you"));
        return "Your staff: " + (all.Count == 0 ? "nothing to do." : string.Join("; ", all) + ".");
    }

    // ---- The record --------------------------------------------------------------

    internal Dictionary<string, object> Save()
    {
        string T(DateTime t) => t == default ? "" : CampaignScore.Text(t);
        return new Dictionary<string, object>
        {
            ["format"] = Format, ["level"] = (double)Level, ["contacts"] = (double)Contacts, ["offers"] = (double)Offers, ["drop"] = (double)Drop, ["base"] = WakeBase, ["ship"] = WakeShip,
            ["gone"] = Gone.Select(a => (object)new List<object> { (double)a.Group, a.InPort, T(a.Since), a.Lat, a.Lon, a.Kind ?? "", a.Base ?? "", a.Segment ?? "", a.Cell ?? "", a.TaskLat, a.TaskLon, a.Area, (double)a.Target, a.Shape.Cast<object>().ToList() }).ToList(),
            ["jobs"] = Jobs.Select(j => (object)new List<object> { (double)j.Order, (double)j.Group, j.Port ?? "", j.Lat, j.Lon }).ToList(),
            ["served"] = Served.ToDictionary(p => p.Key.ToString(System.Globalization.CultureInfo.InvariantCulture), p => (object)T(p.Value)), ["tally"] = Tally.ToDictionary(p => p.Key, p => (object)(double)p.Value)
        };
    }

    internal static WeekOrders Load(Dictionary<string, object> kept)
    {
        if (!(kept.TryGetValue("format", out object format) && format as string == Format)) return null;
        DateTime T(object t) => (string)t == "" ? default : CampaignScore.Time(t);
        string S(object s) => (string)s == "" ? null : (string)s;
        int I(object n) => (int)(double)n;
        int Within(string key, int count) => Math.Max(0, Math.Min(count - 1, I(kept[key])));
        var w = new WeekOrders { Level = Within("level", Levels.Length), Contacts = Within("contacts", ContactWords.Length), Offers = Within("offers", OfferWords.Length), Drop = Within("drop", Drops.Length), WakeBase = (bool)kept["base"], WakeShip = (bool)kept["ship"] };
        foreach (List<object> a in (List<object>)kept["gone"]) w.Gone.Add(new Away { Group = I(a[0]), InPort = (bool)a[1], Since = T(a[2]), Lat = (double)a[3], Lon = (double)a[4], Kind = S(a[5]), Base = S(a[6]), Segment = S(a[7]), Cell = S(a[8]), TaskLat = (double)a[9], TaskLon = (double)a[10], Area = (double)a[11], Target = I(a[12]), Shape = ((List<object>)a[13]).Cast<double>().ToList() });
        foreach (List<object> j in (List<object>)kept["jobs"]) w.Jobs.Add(new Job { Order = I(j[0]), Group = I(j[1]), Port = S(j[2]), Lat = (double)j[3], Lon = (double)j[4] });
        foreach (var p in (Dictionary<string, object>)kept["served"]) w.Served[int.Parse(p.Key, System.Globalization.CultureInfo.InvariantCulture)] = T(p.Value);
        foreach (var p in (Dictionary<string, object>)kept["tally"]) w.Tally[p.Key] = I(p.Value);
        return w;
    }
}
