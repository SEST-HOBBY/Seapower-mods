using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Sest.RuntimeFixes;

// Action zones in Global Command Operations (owner, 1 Jan 2027: "sandbox and
// customization ... dynamic geospatial based scenarios ... escalation and enemy
// capability and randomized power factor ... pick and choose which ones you want
// to engage in and how"). The rules and the record, without game code;
// WorldZones.cs fits them to Dynamic Campaign Mod, SituationPage.cs shows them.
//
// A zone is a real place within reach of the player's forces where something is
// at stake: a lane, open sea, a base of ours, a port of the enemy's. It has an
// enemy of a kind and a strength drawn by chance, measured against the player's
// own strongest group. He takes it and says how, leaves it to other commanders,
// or lets it go. What is drawn depends on the campaign and the zone's number
// alone, so loading a save again gives the same zones.
internal sealed class ActionZones
{
    internal const string Format = "mno-zones/1";
    internal const double OpenHours = 72, LookHours = 36, CommandersHours = 120;
    internal const int MostZones = 4, TopStage = 3, TopPower = 3;
    private const int Kept = 6;

    // ---- The player's settings ---------------------------------------------

    internal static readonly string[] Counts = { "off", "one at a time", "two at a time", "three at a time", "four at a time" };
    internal static readonly string[] Strengths = { "by chance", "light", "about even", "strong", "more than a match" };
    internal static readonly string[] Senders = { "anything he has", "no carriers", "ships only", "submarines only" };
    internal static readonly string[] Growths = { "rises with the war", "stays moderate", "everything from the start" };
    internal static readonly int[] Everies = { 1, 2, 4 };
    internal int Count, Strength, Sender, Growth, Every = 1;

    internal static int Turn(int at, int step, int of) => ((at + step) % of + of) % of;

    // ---- The record ----------------------------------------------------------

    internal enum Phase { Open, Taken, Left }
    internal const string Sink = "sink", Hold = "hold", Cover = "cover", Defend = "defend", Raid = "raid";
    internal const string Lane = "lane", Sea = "sea", Base = "base", Port = "port";
    internal const string Submarine = "submarine", Surface = "surfaceAction", Hunters = "asw", Patrol = "patrol", Capital = "capital"; // DCM's kinds of group

    internal sealed class Spot { internal string Place, Ref, Name, Region; internal double Lat, Lon, Nm; }

    internal sealed class Zone
    {
        internal int Id, Power, Report, Stage, Group, Order;
        internal string Name, Place, Ref, Where, Region, Foe, Way;
        internal double Lat, Lon, Nm;
        internal List<string> Ways = new List<string>();
        internal DateTime Opened, Until, Look, Since;  // Since: when it was decided
        internal Phase Phase;
        internal bool Known, There;                    // his strength is confirmed; his group has reached the place
    }

    internal readonly List<Zone> Zones = new List<Zone>();
    internal readonly Dictionary<string, int> Pressure = new Dictionary<string, int>(StringComparer.Ordinal); // by sea region: what he was let have there
    internal readonly List<string> Ended = new List<string>();
    internal int Made, Won, Lost, Passed;
    internal DateTime First, Next;

    internal void Begin() { Count = 3; }

    private static readonly string[] Names = { "Anvil", "Beacon", "Cutlass", "Drum", "Ember", "Falcon", "Granite", "Harbor", "Iron", "Juniper", "Keystone", "Lantern", "Mast", "Northstar", "Osprey", "Pike", "Quarry", "Raven", "Saber", "Tempest", "Umber", "Vantage", "Willow", "Yardarm" };

    // ---- Chance -------------------------------------------------------------

    // FNV-1a and a last mix: the same number for the same words, on every machine.
    internal static double Roll(string seed, int number, string what)
    {
        uint h = 2166136261;
        foreach (char c in seed + ":" + number.ToString(CultureInfo.InvariantCulture) + ":" + what) h = unchecked((h ^ c) * 16777619);
        h ^= h >> 16; h = unchecked(h * 2246822507); h ^= h >> 13; h = unchecked(h * 3266489909); h ^= h >> 16;
        return h / 4294967296.0;
    }

    internal static T Pick<T>(IList<T> all, Func<T, double> weight, double roll)
    {
        double left = roll * all.Sum(weight);
        foreach (T x in all) { left -= weight(x); if (left < 0) return x; }
        return all[all.Count - 1];
    }

    // ---- Escalation -----------------------------------------------------------

    // 0 patrols, submarines and small groups, 1 stronger groups, 2 carrier groups, 3 everything, in company.
    // The days since the first zone, what he was let have, and the limits that have fallen since.
    internal int StageAt(DateTime now, bool satellites, bool nuclear)
    {
        if (Growth == 1) return 1;
        if (Growth == 2) return TopStage;
        int days = First == default ? 0 : (int)((now - First).TotalDays / 6);
        return Math.Max(0, Math.Min(TopStage, days + Pressure.Values.Sum() / 3 + (satellites ? 1 : 0) + (nuclear ? 1 : 0)));
    }

    internal static readonly string[] Stages = { "submarines and small groups", "stronger groups too", "carrier groups too", "everything he has" };

    // ---- The draw ---------------------------------------------------------------

    private static (string Foe, double Weight)[] Foes(string place)
    {
        switch (place)
        {
            case Lane: return new[] { (Submarine, 5.0), (Surface, 3.0) };
            case Base: return new[] { (Submarine, 3.0), (Surface, 3.0), (Capital, 1.0) };
            case Port: return new[] { (Patrol, 4.0), (Hunters, 3.0), (Surface, 3.0) };
            default: return new[] { (Submarine, 3.0), (Hunters, 2.0), (Surface, 4.0), (Capital, 2.0) };
        }
    }

    internal string FoeAt(string place, int stage, double roll)
    {
        var may = Foes(place).Where(f => (f.Foe != Capital || stage >= 2 && Sender != 1) && (Sender != 2 || f.Foe != Submarine) && (Sender != 3 || f.Foe == Submarine)).ToList();
        return may.Count > 0 ? Pick(may, f => f.Weight, roll).Foe : Sender == 3 ? Submarine : Hunters;
    }

    internal const int MostAtFirst = 1; // in the first days nobody stronger than the player, unless he asks for it
    private static readonly double[] Chances = { 30, 35, 25, 10 };
    internal int PowerAt(string region, int stage, double roll, double more)
    {
        int power = Strength > 0 ? Strength - 1 : Pick(new[] { 0, 1, 2, 3 }, i => Chances[i], roll);
        Pressure.TryGetValue(region ?? "", out int had);
        // Where he was let have his way he comes back stronger, and more so late in the war.
        if (Growth != 1 && more < Math.Min(0.8, 0.35 * had + (Growth == 0 && stage >= 2 ? 0.2 : 0))) power++;
        return Math.Min(TopPower, power);
    }

    // What is known at first: right six times in ten, else one step off.
    internal static int ReportOf(int power, double roll) => roll < 0.6 ? power : Math.Max(0, Math.Min(TopPower, power + (roll < 0.8 ? 1 : -1)));

    // His strength against the player's strongest group.
    internal static readonly double[] Times = { 0.55, 1, 1.5, 2.2 };
    internal static int Grade(double times) => times < 0.77 ? 0 : times < 1.25 ? 1 : times < 1.85 ? 2 : 3;
    // Submarines are counted: one, two, three, four and more together.
    internal static int Boats(int power) => power + 1;
    internal static int PowerOfBoats(int n) => Math.Max(0, Math.Min(TopPower, n - 1));
    internal static readonly string[] Powers = { "light", "about even with us", "strong", "more than a match" };
    internal static readonly int[] Points = { 20, 40, 70, 100 };

    internal static string[] WaysAt(string place) => place == Lane ? new[] { Sink, Cover } : place == Base ? new[] { Sink, Defend } : place == Port ? new[] { Sink, Raid } : new[] { Sink, Hold };

    // The next place: not where a zone already is, rather at a good distance than close by.
    internal Spot Choose(IList<Spot> spots, string seed, int attempt)
    {
        var free = spots.Where(s => Zones.All(z => WorldMiles(z.Lat, z.Lon, s.Lat, s.Lon) > 150 && (s.Ref == null || z.Ref != s.Ref))).ToList();
        if (free.Count == 0) return null;
        // The kind of place first, so that many bases do not crowd out the sea.
        var kinds = free.Select(s => s.Place).Distinct().OrderBy(k => k, StringComparer.Ordinal).ToList();
        string kind = Pick(kinds, k => Zones.Any(z => z.Place == k) ? 1 : 3, Roll(seed, Made, "kind" + attempt));
        return Pick(free.Where(s => s.Place == kind).ToList(), s => 1 / (1 + Math.Abs(s.Nm - 250) / 100) / (Zones.Any(z => z.Region == s.Region) ? 3 : 1), Roll(seed, Made, "spot" + attempt));
    }

    private static double WorldMiles(double a, double o, double b, double p)
    {
        double r = Math.PI / 180, x = Math.Sin((b - a) * r / 2), y = Math.Sin((p - o) * r / 2);
        return 2 * 3440.065 * Math.Asin(Math.Min(1, Math.Sqrt(x * x + Math.Cos(a * r) * Math.Cos(b * r) * y * y)));
    }

    internal Zone Draw(Spot at, string seed, int stage, DateTime now, int attempt = 0)
    {
        int n = Made;
        int power = PowerAt(at.Region, stage, Roll(seed, n, "power"), Roll(seed, n, "more"));
        string foe = FoeAt(at.Place, stage, Roll(seed, n, "foe" + attempt));
        if (foe == Capital) power = Math.Max(1, power);
        if (stage == 0 && Strength == 0) power = Math.Min(MostAtFirst, power);
        return new Zone
        {
            Id = n + 1, Name = Names[(n + (int)(Roll(seed, 0, "names") * Names.Length)) % Names.Length], Place = at.Place, Ref = at.Ref, Where = at.Name, Region = at.Region ?? "", Lat = at.Lat, Lon = at.Lon, Nm = at.Nm,
            Foe = foe, Power = power, Report = ReportOf(power, Roll(seed, n, "report")), Stage = stage, Ways = WaysAt(at.Place).ToList(), Way = Sink, Opened = now, Until = now.AddHours(OpenHours)
        };
    }

    internal void Add(Zone z, DateTime now)
    {
        if (First == default) First = now;
        Zones.Add(z); Made++;
        Next = Zones.Count < Count && Made < Count ? now : now.AddDays(Every); // the first ones all at once
    }

    internal bool Wants(DateTime now) => Count > 0 && Zones.Count < Count && now >= Next;

    // ---- What becomes of them ------------------------------------------------------

    internal enum Outcome { Won, Lost, Passed, Handled, Nothing }

    internal string End(Zone z, Outcome how, DateTime now)
    {
        Zones.Remove(z);
        DateTime soon = now.AddHours(12);
        if (Next < soon) Next = soon;
        int change = how == Outcome.Won ? -1 : how == Outcome.Lost || how == Outcome.Passed ? 1 : 0;
        Pressure.TryGetValue(z.Region, out int had);
        if (had + change <= 0) Pressure.Remove(z.Region); else Pressure[z.Region] = had + change;
        if (how == Outcome.Won) Won++; if (how == Outcome.Lost) Lost++; if (how == Outcome.Passed) Passed++;
        string said = "Action zone " + z.Name + ", " + z.Where + ": " +
            (how == Outcome.Won ? "won. He will think twice there." : how == Outcome.Lost ? "lost. He will come back stronger there." : how == Outcome.Passed ? (z.Phase == Phase.Left ? "the other commanders did not stop him" : "nobody met him") + ". He will come back stronger there." :
             how == Outcome.Handled ? "the other commanders dealt with him." : "it came to nothing: he did not show up.");
        Ended.Insert(0, now.ToString("d MMM", CultureInfo.InvariantCulture) + ": " + said);
        if (Ended.Count > Kept) Ended.RemoveRange(Kept, Ended.Count - Kept);
        return said;
    }

    // ---- Words ------------------------------------------------------------------------

    internal static string Who(string foe) => foe == Submarine ? "submarines" : foe == Surface ? "a surface group" : foe == Hunters ? "a submarine hunting group" : foe == Patrol ? "a coastal patrol" : "a carrier or capital ship group";
    private static string Target(string foe) => foe == Submarine ? "the submarines" : foe == Patrol ? "the patrol" : foe == Capital ? "the carrier group" : "the group";

    internal static string Story(Zone z)
    {
        string who = Who(z.Foe), s = z.Foe == Submarine ? "" : "s";
        switch (z.Place)
        {
            case Lane: return "Enemy " + Bare(who) + " threaten" + s + " one of our supply lanes";
            case Base: return "Enemy " + Bare(who) + " close" + s + " on " + z.Where;
            case Port: return "Enemy " + Bare(who) + " work" + s + " out of " + z.Where;
            default: return "Enemy " + Bare(who) + " move" + s + " through open sea";
        }
    }
    private static string Bare(string who) => who.StartsWith("a ", StringComparison.Ordinal) ? who.Substring(2) : who;

    private static readonly string[] BoatWords = { "one boat", "two boats", "three boats", "four boats or more" };
    internal static string Estimate(Zone z) => (z.Foe == Submarine ? BoatWords : Powers)[z.Known ? z.Power : z.Report] + (z.Known ? ", confirmed" : ", not confirmed");

    internal static string WayWords(string way, string foe) => way == Sink ? "find and sink " + Target(foe) : way == Hold ? "hold the area" : way == Cover ? "cover the lane" : way == Defend ? "guard the base" : "raid his lanes into it";

    internal static string Terms(Zone z, string way)
    {
        switch (way)
        {
            case Hold: return "Keep a warship or submarine of yours in the circle for 24 hours in all. You need not seek the battle.";
            case Cover: return "Give a warship group or patrol aircraft the mission Cover a lane there, for 18 hours in all.";
            case Defend: return "Keep a warship of yours within 60 nm of the base for 36 hours in all.";
            case Raid: return "Sink the merchant shipping that supplies the port. His warships there are not the aim.";
            default: return "Sink at least half of what he sends, with ships, submarines or aircraft.";
        }
    }

    internal static int Reward(Zone z, string way) => Points[z.Power] * (way == Sink ? 4 : 3) / 4;

    internal static string Title(Zone z) => "Action zone " + z.Name + ": " + WayWords(z.Way, z.Foe);
    internal static string Briefing(Zone z) => Story(z) + " (" + z.Where + "). His strength there: " + Estimate(z) + ". " + Terms(z, z.Way);

    // ---- Kept with the saved game ----------------------------------------------------------

    internal Dictionary<string, object> Save()
    {
        string T(DateTime t) => t == default ? "" : CampaignScore.Text(t);
        List<object> Numbers(params double[] all) => all.Select(v => (object)v).ToList();
        return new Dictionary<string, object>
        {
            ["format"] = Format, ["set"] = Numbers(Count, Strength, Sender, Growth, Every), ["tally"] = Numbers(Made, Won, Lost, Passed), ["first"] = T(First), ["next"] = T(Next),
            ["pressure"] = Pressure.ToDictionary(p => p.Key, p => (object)(double)p.Value), ["ended"] = Ended.Cast<object>().ToList(),
            ["zones"] = Zones.Select(z => (object)new Dictionary<string, object>
            {
                ["n"] = Numbers(z.Id, z.Power, z.Report, z.Stage, z.Group, z.Order, (int)z.Phase, z.Known ? 1 : 0, z.There ? 1 : 0), ["at"] = Numbers(z.Lat, z.Lon, z.Nm),
                ["words"] = new List<object> { z.Name, z.Place, z.Ref ?? "", z.Where ?? "", z.Region, z.Foe, z.Way }, ["ways"] = z.Ways.Cast<object>().ToList(), ["when"] = new List<object> { T(z.Opened), T(z.Until), T(z.Look), T(z.Since) }
            }).ToList()
        };
    }

    internal static ActionZones Load(Dictionary<string, object> kept)
    {
        if (!(kept.TryGetValue("format", out object format) && format as string == Format)) return null;
        DateTime T(object t) => (string)t == "" ? default : CampaignScore.Time(t);
        int[] Whole(Dictionary<string, object> from, string key) => ((List<object>)from[key]).Select(v => (int)Convert.ToDouble(v, CultureInfo.InvariantCulture)).ToArray();
        int[] set = Whole(kept, "set"), tally = Whole(kept, "tally");
        var all = new ActionZones { Count = set[0], Strength = set[1], Sender = set[2], Growth = set[3], Every = set[4], Made = tally[0], Won = tally[1], Lost = tally[2], Passed = tally[3], First = T(kept["first"]), Next = T(kept["next"]) };
        foreach (var p in (Dictionary<string, object>)kept["pressure"]) all.Pressure[p.Key] = (int)Convert.ToDouble(p.Value, CultureInfo.InvariantCulture);
        all.Ended.AddRange(((List<object>)kept["ended"]).Cast<string>());
        foreach (Dictionary<string, object> k in (List<object>)kept["zones"])
        {
            int[] n = Whole(k, "n"); var at = ((List<object>)k["at"]).Select(v => Convert.ToDouble(v, CultureInfo.InvariantCulture)).ToArray();
            var w = ((List<object>)k["words"]).Cast<string>().ToArray(); var t = ((List<object>)k["when"]).Select(T).ToArray();
            all.Zones.Add(new Zone
            {
                Id = n[0], Power = n[1], Report = n[2], Stage = n[3], Group = n[4], Order = n[5], Phase = (Phase)n[6], Known = n[7] == 1, There = n[8] == 1, Lat = at[0], Lon = at[1], Nm = at[2],
                Name = w[0], Place = w[1], Ref = w[2] == "" ? null : w[2], Where = w[3], Region = w[4], Foe = w[5], Way = w[6], Ways = ((List<object>)k["ways"]).Cast<string>().ToList(), Opened = t[0], Until = t[1], Look = t[2], Since = t[3]
            });
        }
        return all;
    }
}
