using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Sest.RuntimeFixes;

// The running score of a Global Command Operations campaign and what the
// neutral countries think of each side (owner, 26 Dec 2026: "Score first, then
// attitudes"). Pure C#, no DCM types; WorldScore.cs feeds it.
//
// Only what happened is kept (shares, values, counts), never points, so the
// values below can be changed without spoiling a saved game. Shipping is
// counted as a share of what the owner's sea lanes need, because that is how
// Dynamic Campaign Mod sizes a merchant (2 % of the need): a small war and a
// world war then score alike.
//
// An opinion runs from -100 (Red's friend) to +100 (Blue's friend). DCM knows
// two sides, so a friendly country gives credits and reports. One that stays a
// partner for some days joins the war on that side (Muster, WorldNeutrals.cs).
internal sealed class CampaignScore
{
    internal const string Blue = "blue", Red = "red";

    // Points.
    internal const double PerNeed = 1000;        // enemy shipping sunk: 20 for a merchant; the owner loses as much
    internal const double TakenBonus = 40, AbandonedBonus = 20; // on top of that, for one not sunk but taken over or left by its crew
    internal const double PerNeedArrived = 5;    // supplies delivered: 5 for all the lanes need
    internal const double PerValue = 0.2;        // enemy ships and aircraft destroyed, by their campaign price
    internal const double NeutralShip = -40, NeutralBoat = -20;
    internal const double CoastBattle = -5, CoastWon = 10;
    internal const double FriendDay = 2;
    internal const double Ally = 50;             // a neutral country that joins the war on the side
    internal const double SpaceFirst = -100, SpaceShot = -10;     // the side that shoots satellites down, first of all and for each
    internal const double Invasion = -60;        // a country that was in nobody's camp, and that the side's troops went into
    internal const double NuclearFirst = -300, NuclearMissile = -50; // the side that uses them, first of all and for each

    // Opinions.
    internal const double ShipAll = 5, ShipNear = 30, BoatAll = 2, BoatNear = 10, CoastWinner = 5;
    internal const double TakenAll = 3, AbandonedAll = 1; // lives spared, with every neutral country
    internal const double NuclearFirstAll = 40, NuclearAll = 5; // the first to use them; each strike after that
    internal const double InvasionAll = 10;      // every neutral country looks on; the one it happens to goes over to the enemy
    internal const double SpaceFirstAll = 12, SpaceAll = 2; // the same for shooting satellites down: the fragments are everyone's
    internal const double StartLean = 20, Drift = 0.5, LeadPull = 50, FlagDay = 2, FlagLimit = 60;
    internal const double Friend = 40, Partner = 75;
    internal const int FriendPay = 10, PartnerPay = 20, PayLimit = 100;
    internal const double CoastNm = 100, OutcryNm = 300, FlagNm = 60, ReportNm = 150;
    // Joining the war: a country at JoinAt (WorldNeutralsJoinAt) says so and comes in JoinDays later unless it
    // falls below; no more than JoinMost at a time, JoinGap days apart.
    internal static double JoinAt = Partner;
    internal const int JoinDays = 3, JoinGap = 3, JoinMost = 2;
    private const int Lines = 12;

    internal sealed class Tally
    {
        // Lost and Arrived are shares of the side's own need, with the tonnes beside them.
        internal double Lost, LostT, Arrived, ArrivedT, Destroyed, Ships, Boats, Coast, CoastWins, FriendDays, Taken, Abandoned, Nuclear, First, Allies, Shots, ShotFirst, Invaded;
        internal double[] All
        {
            get => new[] { Lost, LostT, Arrived, ArrivedT, Destroyed, Ships, Boats, Coast, CoastWins, FriendDays, Taken, Abandoned, Nuclear, First, Allies, Shots, ShotFirst, Invaded };
            set
            {
                double V(int i) => i < value.Length ? value[i] : 0;
                Lost = V(0); LostT = V(1); Arrived = V(2); ArrivedT = V(3); Destroyed = V(4);
                Ships = V(5); Boats = V(6); Coast = V(7); CoastWins = V(8); FriendDays = V(9);
                Taken = V(10); Abandoned = V(11); Nuclear = V(12); First = V(13); Allies = V(14);
                Shots = V(15); ShotFirst = V(16); Invaded = V(17);
            }
        }
    }

    internal readonly Dictionary<string, Tally> Sides = new Dictionary<string, Tally> { [Blue] = new Tally(), [Red] = new Tally() };
    internal readonly SortedDictionary<string, double> Opinions = new SortedDictionary<string, double>(StringComparer.Ordinal);
    internal readonly List<string> Recent = new List<string>();
    // Countries about to join: the side, and the day they do.
    internal readonly SortedDictionary<string, KeyValuePair<string, DateTime>> Ready = new SortedDictionary<string, KeyValuePair<string, DateTime>>(StringComparer.Ordinal);
    internal DateTime LastJoin;
    internal DateTime Since, Day, Watch;
    internal DateTime RulesUntil;                // until when the war's rules can be set (WorldRules.cs); default = not begun
    internal bool RulesTold;                     // the reminder before that
    internal NuclearRules Nuclear = new NuclearRules(); // GCO's nuclear rules, kept with the score they cost
    internal SpaceWar Space = new SpaceWar(); // satellites (SpaceRules.cs), kept with it
    internal CalmPlay Calm = new CalmPlay();  // the calm way to play (CalmRules.cs), kept with it
    internal ActionZones Zones = new ActionZones(); // the action zones (ZoneRules.cs), kept with it
    internal WeekOrders Week = new WeekOrders();    // the standing orders for a week (WeekRules.cs), kept with it
    internal LandWish Land = new LandWish(); // the player's wish for free divisions (LandWarRules.cs), kept with it

    internal CampaignScore(DateTime now) { Since = now; Day = now.Date; Watch = now; }

    internal static string Other(string side) => side == Blue ? Red : Blue;
    private static double Sign(string side) => side == Blue ? 1 : -1;
    internal double Opinion(string nation, string side) => Opinions.TryGetValue(nation, out var o) ? o * Sign(side) : 0;

    // ---- Points ----------------------------------------------------------

    internal int Points(string side) => (int)Math.Round(Parts(side).Sum(p => p.Value));

    internal List<KeyValuePair<string, double>> Parts(string side)
    {
        Tally t = Sides[side], e = Sides[Other(side)];
        var parts = new List<KeyValuePair<string, double>>();
        void Add(string label, double points) => parts.Add(new KeyValuePair<string, double>(label, points));
        Add("Enemy shipping sunk: " + Tonnes(e.LostT), PerNeed * e.Lost);
        Add("Enemy supply ships taken over: " + t.Taken, TakenBonus * t.Taken);
        Add("Enemy supply ships abandoned by their crews: " + t.Abandoned, AbandonedBonus * t.Abandoned);
        Add("Our shipping lost: " + Tonnes(t.LostT), -PerNeed * t.Lost);
        Add("Supplies delivered: " + Tonnes(t.ArrivedT), PerNeedArrived * t.Arrived);
        Add("Enemy ships and aircraft destroyed: " + t.Destroyed.ToString("N0", CultureInfo.InvariantCulture) + " credits' worth", PerValue * t.Destroyed);
        Add("Neutral merchants sunk by us: " + t.Ships, NeutralShip * t.Ships);
        Add("Fishing boats sunk by us: " + t.Boats, NeutralBoat * t.Boats);
        Add("Battles off neutral coasts: " + t.Coast + ", won " + t.CoastWins, CoastBattle * t.Coast + CoastWon * t.CoastWins);
        if (t.Invaded > 0) Add("Neutral countries our troops went into: " + t.Invaded, Invasion * t.Invaded);
        Add("Nuclear missiles used by us: " + t.Nuclear + (t.First > 0 ? ", and used first" : ""), NuclearMissile * t.Nuclear + NuclearFirst * t.First);
        if (t.Shots > 0) Add("Satellites shot down by us: " + t.Shots + (t.ShotFirst > 0 ? ", and the first of the war" : ""), SpaceShot * t.Shots + SpaceFirst * t.ShotFirst);
        Add("Neutral countries on our side: " + t.FriendDays.ToString("0", CultureInfo.InvariantCulture) + " country-days", FriendDay * t.FriendDays);
        Add("Neutral countries that joined the war with us: " + t.Allies, Ally * t.Allies);
        return parts;
    }

    internal static string Tonnes(double t) => (t >= 100 ? Math.Round(t / 100) * 100 : Math.Round(t)).ToString("N0", CultureInfo.InvariantCulture) + " t";
    internal static string Signed(double points) => Math.Round(points).ToString("+#,0;-#,0;0", CultureInfo.InvariantCulture);

    // ---- What happens ----------------------------------------------------

    internal void Sunk(string owner, double share, double tonnes, int merchants, DateTime at)
    {
        if (!Sides.TryGetValue(owner ?? "", out var t) || !(share > 0)) return;
        t.Lost += share; t.LostT += tonnes;
        // Raids on a lane come every few hours and are each worth a point or less.
        if (merchants > 0)
            Note(at, Label(owner) + " lost " + merchants + (merchants == 1 ? " merchant" : " merchants") + " (" + Tonnes(tonnes) + ")", Other(owner), PerNeed * share);
    }

    internal void Delivered(string owner, double share, double tonnes)
    {
        if (!Sides.TryGetValue(owner ?? "", out var t) || !(share > 0)) return;
        t.Arrived += share; t.ArrivedT += tonnes;
    }

    // Supply ships that came out of a battle afloat but lost to their side. The
    // loss itself is counted as any other (Sunk, Battle); this is what sparing
    // them is worth.
    internal void Prizes(string by, int taken, int abandoned, DateTime at)
    {
        if (!Sides.TryGetValue(by ?? "", out var t) || taken + abandoned <= 0) return;
        t.Taken += taken; t.Abandoned += abandoned;
        foreach (string n in Opinions.Keys.ToList()) Move(n, by, TakenAll * taken + AbandonedAll * abandoned);
        string Ships(int n) => n + (n == 1 ? " supply ship" : " supply ships");
        if (taken > 0) Note(at, Label(by) + " took over " + Ships(taken), by, TakenBonus * taken);
        if (abandoned > 0) Note(at, Label(Other(by)) + "'s crews abandoned " + Ships(abandoned), by, AbandonedBonus * abandoned);
    }

    // Nuclear missiles that reached their target or its defences. The first
    // side to use them pays most, with every neutral country.
    internal void NuclearUse(string by, int missiles, string where, DateTime at)
    {
        if (!Sides.TryGetValue(by ?? "", out var t) || missiles <= 0) return;
        bool first = Sides.Values.All(s => s.Nuclear == 0);
        t.Nuclear += missiles;
        if (first) t.First = 1;
        foreach (string n in Opinions.Keys.ToList()) Move(n, by, -(first ? NuclearFirstAll : NuclearAll));
        Note(at, Label(by) + " used " + missiles + (missiles == 1 ? " nuclear missile" : " nuclear missiles") + " on " + where, by, NuclearMissile * missiles + (first ? NuclearFirst : 0));
    }

    // Troops of a side go into a country that was in nobody's camp (integration/ground-war).
    internal void Invade(string by, string nation, string name, DateTime at)
    {
        if (!Sides.TryGetValue(by ?? "", out var t)) return;
        t.Invaded++;
        foreach (string n in Opinions.Keys.ToList()) Move(n, by, -(n == nation ? 200 : InvasionAll));
        Note(at, Label(by) + " sent troops into " + name + ", which was not in the war", by, Invasion);
    }

    // A satellite shot down. True for the first of the war.
    internal bool SpaceUse(string by, string what, DateTime at)
    {
        if (!Sides.TryGetValue(by ?? "", out var t)) return false;
        bool first = Sides.Values.All(s => s.Shots == 0);
        t.Shots++;
        if (first) t.ShotFirst = 1;
        foreach (string n in Opinions.Keys.ToList()) Move(n, by, -(first ? SpaceFirstAll : SpaceAll));
        Note(at, Label(by) + " shot down " + what, by, SpaceShot + (first ? SpaceFirst : 0));
        return first;
    }

    // near: the neutral countries with a port close to the battle.
    internal void Battle(IEnumerable<KeyValuePair<string, double>> destroyed, string winner, ICollection<string> near, string where, DateTime at)
    {
        foreach (var d in destroyed)
            if (Sides.TryGetValue(d.Key ?? "", out var t) && d.Value > 0)
            {
                t.Destroyed += d.Value;
                Note(at, "Battle " + where + ": " + Label(d.Key) + " destroyed " + d.Value.ToString("N0", CultureInfo.InvariantCulture) + " credits' worth", d.Key, PerValue * d.Value);
            }
        if (near.Count == 0) return;
        foreach (var t in Sides.Values) t.Coast++;
        if (winner == null || !Sides.TryGetValue(winner, out var w)) return;
        w.CoastWins++;
        foreach (string n in near) Move(n, winner, CoastWinner);
        Note(at, Label(winner) + " won a battle off neutral " + Listed(near), winner, CoastBattle + CoastWon);
    }

    // near: the neutral countries closest to it, which take it hardest.
    internal void NeutralsSunk(string by, int ships, int boats, ICollection<string> near, DateTime at)
    {
        if (!Sides.TryGetValue(by ?? "", out var t) || ships + boats <= 0) return;
        t.Ships += ships; t.Boats += boats;
        foreach (string n in Opinions.Keys.ToList())
            Move(n, by, -(near.Contains(n) ? ShipNear * ships + BoatNear * boats : ShipAll * ships + BoatAll * boats));
        var what = new List<string>();
        if (ships > 0) what.Add(ships + (ships == 1 ? " neutral merchant" : " neutral merchants"));
        if (boats > 0) what.Add(boats + (boats == 1 ? " fishing boat" : " fishing boats"));
        Note(at, Label(by) + " sank " + string.Join(" and ", what), by, NeutralShip * ships + NeutralBoat * boats);
    }

    // ---- Opinions --------------------------------------------------------

    // A country starts towards the side that holds more of its GCO partners.
    internal static double Start(string nation, Dictionary<string, string> gco, Dictionary<string, string> lineup)
    {
        if (!gco.TryGetValue(nation, out var own)) return 0;
        var mates = gco.Where(p => p.Value == own && p.Key != nation).Select(p => lineup.TryGetValue(p.Key, out var s) ? s : null).Where(s => s == Blue || s == Red).ToList();
        return mates.Count == 0 ? 0 : Math.Round(StartLean * mates.Sum(Sign) / mates.Count);
    }

    private void Move(string nation, string side, double by)
    {
        if (Opinions.TryGetValue(nation, out var o)) Opinions[nation] = Math.Max(-100, Math.Min(100, o + by * Sign(side)));
    }

    // One day: opinions follow the war's course a little, and a side that alone
    // keeps warships off a country's ports wins it over, up to FlagLimit.
    // flags: country to the one side showing its flag there.
    internal void NextDay(IDictionary<string, string> flags)
    {
        double blue = Points(Blue), red = Points(Red);
        double target = LeadPull * (blue - red) / (Math.Abs(blue) + Math.Abs(red) + 200);
        foreach (string n in Opinions.Keys.ToList())
        {
            double o = Opinions[n];
            o += Math.Max(-Drift, Math.Min(Drift, target - o));
            if (flags.TryGetValue(n, out var side) && Sides.ContainsKey(side))
            {
                double mine = o * Sign(side);
                if (mine < FlagLimit) o = Math.Min(FlagLimit, mine + FlagDay) * Sign(side);
            }
            Opinions[n] = Math.Max(-100, Math.Min(100, o));
        }
        foreach (string side in Sides.Keys) Sides[side].FriendDays += Friends(side).Count;
    }

    // ---- Joining the war ---------------------------------------------------

    // One day: who has become ready to join, who no longer is, and who comes in
    // today. may: whether a country can go to war on a side at all.
    internal List<string> Muster(DateTime day, Func<string, string, bool> may, out List<string> ready, out List<string> cooled)
    {
        cooled = new List<string>(); ready = new List<string>();
        foreach (string n in Ready.Keys.ToList())
            if (Opinion(n, Ready[n].Key) < JoinAt || !may(n, Ready[n].Key)) { cooled.Add(n); Ready.Remove(n); }
        foreach (string n in Opinions.Keys)
        {
            string side = Opinions[n] >= JoinAt ? Blue : Opinions[n] <= -JoinAt ? Red : null;
            if (side == null || Ready.ContainsKey(n) || !may(n, side)) continue;
            ready.Add(n);
        }
        foreach (string n in ready) Ready[n] = new KeyValuePair<string, DateTime>(Opinions[n] > 0 ? Blue : Red, day.AddDays(JoinDays));
        cooled = cooled.Where(n => !Ready.ContainsKey(n)).ToList();
        if (day < LastJoin.AddDays(JoinGap)) return new List<string>();
        return Ready.Where(p => p.Value.Value <= day).OrderBy(p => p.Value.Value).ThenByDescending(p => Math.Abs(Opinions[p.Key])).ThenBy(p => p.Key, StringComparer.Ordinal)
            .Take(JoinMost).Select(p => p.Key).ToList();
    }

    // It is in the war: no opinion any more, and a gain for its side.
    internal void Join(string nation, string side, DateTime at)
    {
        Ready.Remove(nation); Opinions.Remove(nation);
        LastJoin = at.Date;
        if (!Sides.TryGetValue(side, out var t)) return;
        t.Allies++;
        Note(at, WorldSidesRules.Name(nation) + " joined the war", side, Ally);
    }

    internal List<string> Friends(string side) => Opinions.Keys.Where(n => Opinion(n, side) >= Friend).ToList();
    internal int Pay(string side) => Math.Min(PayLimit, Friends(side).Sum(n => Opinion(n, side) >= Partner ? PartnerPay : FriendPay));

    internal static string Standing(double opinion) =>
        opinion >= Partner ? "partner" : opinion >= Friend ? "friendly" : opinion > -Friend ? "neutral" : opinion > -Partner ? "friendly to the enemy" : "the enemy's partner";

    // ---- Words -----------------------------------------------------------

    internal static string Label(string side) => side == Blue ? "Blue" : "Red";

    internal static string Listed(IEnumerable<string> nations)
    {
        var names = nations.Select(WorldSidesRules.Name).ToList();
        return names.Count < 2 ? string.Concat(names) : string.Join(", ", names.Take(names.Count - 1)) + " and " + names[names.Count - 1];
    }

    private void Note(DateTime at, string text, string side, double points)
    {
        Recent.Insert(0, at.ToString("d MMM HH:mm", CultureInfo.InvariantCulture) + "  " + text + ": " + Signed(points) + " for " + Label(side));
        if (Recent.Count > Lines) Recent.RemoveRange(Lines, Recent.Count - Lines);
    }

    // ---- Kept with a saved game -------------------------------------------

    // Records of MNO's projects beside the Runtime (integration/ground-war), by name. One that nobody
    // asks for, because its project is not there, stays as it was read and is saved again.
    internal interface IPart { Dictionary<string, object> Save(); }
    private readonly Dictionary<string, object> parts = new Dictionary<string, object>(StringComparer.Ordinal);

    internal T Part<T>(string name, Func<Dictionary<string, object>, T> load) where T : class, IPart, new()
    {
        if (parts.TryGetValue(name, out object kept) && kept is T mine) return mine;
        mine = null;
        if (kept is Dictionary<string, object> text) { try { mine = load(text); } catch (Exception ex) { Api.LogFailure("GCO record \"" + name + "\" could not be read and starts anew", ex); } }
        parts[name] = mine ??= new T();
        return mine;
    }

    internal Dictionary<string, object> Save() => new Dictionary<string, object>
    {
        ["v"] = 1.0, ["since"] = Text(Since), ["day"] = Text(Day), ["watch"] = Text(Watch), ["rulesUntil"] = Text(RulesUntil), ["rulesTold"] = RulesTold,
        ["sides"] = Sides.ToDictionary(p => p.Key, p => (object)p.Value.All.Cast<object>().ToList()),
        ["opinions"] = Opinions.ToDictionary(p => p.Key, p => (object)p.Value),
        ["recent"] = Recent.Cast<object>().ToList(), ["nuclear"] = Nuclear.Save(), ["space"] = Space.Save(), ["calm"] = Calm.Save(), ["zones"] = Zones.Save(), ["week"] = Week.Save(), ["land"] = Land.Save(),
        ["parts"] = parts.ToDictionary(p => p.Key, p => p.Value is IPart mine ? mine.Save() : p.Value),
        ["ready"] = Ready.ToDictionary(p => p.Key, p => (object)new List<object> { p.Value.Key, Text(p.Value.Value) }), ["lastJoin"] = Text(LastJoin)
    };

    internal static CampaignScore Load(Dictionary<string, object> kept)
    {
        var score = new CampaignScore(Time(kept["since"])) { Day = Time(kept["day"]), Watch = Time(kept["watch"]) };
        foreach (var p in (Dictionary<string, object>)kept["sides"])
            if (score.Sides.TryGetValue(p.Key, out var t)) t.All = ((List<object>)p.Value).Cast<double>().ToArray();
        foreach (var p in (Dictionary<string, object>)kept["opinions"]) score.Opinions[p.Key] = (double)p.Value;
        score.Recent.AddRange(((List<object>)kept["recent"]).Cast<string>().Take(Lines));
        if (kept.TryGetValue("nuclear", out object nuclear)) score.Nuclear = NuclearRules.Load((Dictionary<string, object>)nuclear);
        if (kept.TryGetValue("space", out object space)) score.Space = SpaceWar.Load((Dictionary<string, object>)space) ?? score.Space;
        if (kept.TryGetValue("calm", out object calm)) score.Calm = CalmPlay.Load((Dictionary<string, object>)calm) ?? score.Calm;
        if (kept.TryGetValue("zones", out object zones)) score.Zones = ActionZones.Load((Dictionary<string, object>)zones) ?? score.Zones;
        if (kept.TryGetValue("week", out object week)) score.Week = WeekOrders.Load((Dictionary<string, object>)week) ?? score.Week;
        if (kept.TryGetValue("land", out object land)) score.Land = LandWish.Load((Dictionary<string, object>)land);
        if (kept.TryGetValue("ready", out object ready))
            foreach (var p in (Dictionary<string, object>)ready)
                if (p.Value is List<object> call && call.Count == 2) score.Ready[p.Key] = new KeyValuePair<string, DateTime>((string)call[0], Time(call[1]));
        if (kept.TryGetValue("rulesUntil", out object rules)) score.RulesUntil = Time(rules);
        score.RulesTold = kept.TryGetValue("rulesTold", out object told) && told is bool yes && yes;
        if (kept.TryGetValue("lastJoin", out object last)) score.LastJoin = Time(last);
        if (kept.TryGetValue("parts", out object others)) foreach (var p in (Dictionary<string, object>)others) score.parts[p.Key] = p.Value;
        return score;
    }

    internal static string Text(DateTime at) => at.ToString("s", CultureInfo.InvariantCulture);
    internal static DateTime Time(object at) => DateTime.ParseExact((string)at, "s", CultureInfo.InvariantCulture);
}
