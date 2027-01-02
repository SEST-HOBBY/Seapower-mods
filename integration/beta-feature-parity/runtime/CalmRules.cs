using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Sest.RuntimeFixes;

// The calm way to play Global Command Operations (owner, 1 Jan 2027: "I don't
// like how frequently everything is happening ... I would like maybe an
// in-between style gameplay and also less overwhelming"). The rules and the
// record, without game code; WorldCalm.cs and WorldBattleSize.cs fit them to
// Dynamic Campaign Mod, SituationPage.cs shows them.
//
// Two choices, kept apart and saved with the campaign's score:
//   Calm     which contacts stop the clock, how often the enemy attacks, how
//            often HQ and the news ask for something, and one summary a day.
//   Compact  how many join a battle, and a battle with an aim.
// A campaign begun before this, or with "As now", has neither.
internal sealed class CalmPlay
{
    internal const string Format = "mno-calm/1";
    internal const double GapHours = 6;        // after a contact that was put to the player
    internal const double KeepHours = 48;      // how long a decision on the board holds
    internal const double DigestHour = 6;
    private const int Kept = 5;

    internal bool Calm, Compact, Changed;
    internal DateTime Asked, Day;              // the last contact put to the player; the last day summed up
    internal DateTime Opening;                 // when the quiet opening began; default = there is none
    internal List<string> Regions = new List<string>(); // in the order in which the war reaches them
    internal readonly List<Pick> Picks = new List<Pick>();
    internal readonly Dictionary<string, int> Tally = new Dictionary<string, int>(StringComparer.Ordinal);
    internal readonly List<string> Places = new List<string>(), Days = new List<string>();

    // ---- Which contacts stop the clock ------------------------------------

    internal sealed class Meeting
    {
        internal bool Landing, Taken, Left, His;   // His: under the player's command
        internal bool OurCapital, EnemyCapital;    // carriers and ships of 20,000 t and more
        internal int OurShips, OurAircraft, EnemyShips, EnemyAircraft;
    }

    // Why this contact is the player's to decide; null = its commanders settle it.
    internal string Stops(Meeting m, DateTime now)
    {
        if (m.Landing) return "a landing";
        if (m.Taken) return "you took it on the situation board";
        if (m.Left || !m.His) return null;
        bool quiet = Quiet(now), ships = m.OurShips > 0 && m.EnemyShips > 0;
        if (ships && m.OurCapital) return "one of our carriers or capital ships";
        if (ships && m.EnemyCapital) return "an enemy carrier or capital ship";
        if (quiet) return null;
        if (ships) return "ships on both sides";
        if (m.OurShips > 0 && m.EnemyAircraft >= 6) return m.EnemyAircraft + " aircraft against our ships";
        if (m.EnemyShips > 0 && m.OurAircraft >= 6) return m.OurAircraft + " of our aircraft against ships";
        if (m.OurAircraft >= 8 && m.EnemyAircraft >= 8) return "a large air battle";
        return null;
    }

    internal bool Quiet(DateTime now) => Asked != default && now >= Asked && now < Asked.AddHours(GapHours);

    // What the quick count foresees for a fight that is about to be left to its commanders.
    internal const double Hurt = 0.5;
    internal static bool TooDear(int shipsSunk, double worstDamage) => shipsSunk > 0 || worstDamage >= Hurt;

    // ---- The enemy's pace --------------------------------------------------

    // Of DCM's own numbers for the difficulty: Low, High, PeakFactor,
    // PeakEveryDays, Warned, BackHours, Counter, HiddenSub, Cap. Hard stays harder than Easy.
    private static readonly double[] Times = { 0.75, 0.75, 1, 1.6, 1, 1.5, 0.6, 0.75, 0.85 };
    internal static double[] Slower(double[] pace) => pace.Select((v, i) => i == 4 ? Math.Min(1, v + 0.1) : v * Times[i]).ToArray();

    internal const int MemosADay = 1;
    internal const double MemosApart = 20;

    // ---- The quiet opening -------------------------------------------------

    // The player's own sea and the two beside it after half a day, then two more every three days.
    internal DateTime OpensAt(string region)
    {
        int i = Regions.IndexOf(region ?? "");
        return Opening.AddHours(12 + (i < 0 ? 72 : i < 3 ? 0 : 72 * ((i - 3) / 2 + 1)));
    }

    internal bool Shut(string region, DateTime now) => Opening != default && Calm && now >= Opening && now < OpensAt(region);

    // ---- The board ---------------------------------------------------------

    // A decision is about one fight: these groups of ours against those of his. It
    // holds for no other fight of the same group, is used up when the two have met,
    // and is forgotten after two days.
    internal sealed class Pick
    {
        internal List<int> Ours = new List<int>(), Theirs = new List<int>(); // Ours empty: whoever of ours meets him
        internal bool Left, Met;
        internal DateTime At;
        internal bool Is(ICollection<int> ours, ICollection<int> theirs) => (Ours.Count == 0 || Ours.Any(ours.Contains)) && Theirs.Any(theirs.Contains);
    }

    internal Pick Find(ICollection<int> ours, ICollection<int> theirs, bool left) => Picks.FirstOrDefault(k => k.Left == left && k.Is(ours, theirs));

    // To be settled without him every group that meets must be one he was shown; a
    // stranger on either side makes it another fight.
    internal Pick Leaves(ICollection<int> ours, ICollection<int> theirs) => ours.Count == 0 || theirs.Count == 0 ? null : Picks.FirstOrDefault(k => k.Left && ours.All(k.Ours.Contains) && theirs.All(k.Theirs.Contains));

    internal string Choice(ICollection<int> ours, ICollection<int> theirs) => Find(ours, theirs, false) != null ? "yours" : Find(ours, theirs, true) != null ? "left to the commanders" : "decided when it comes";

    internal void Choose(ICollection<int> ours, ICollection<int> theirs, int step, DateTime now)
    {
        int at = Find(ours, theirs, false) != null ? 1 : Find(ours, theirs, true) != null ? 2 : 0;
        at = ((at + step) % 3 + 3) % 3;
        Picks.RemoveAll(k => k.Is(ours, theirs));
        if (at > 0) Picks.Add(new Pick { Ours = ours.ToList(), Theirs = theirs.ToList(), Left = at == 2, At = now });
        Changed = true;
    }

    // Every fight against this group is his, whoever of ours meets it (an action zone he took), but for one he has left since.
    internal void Hold(int theirs, DateTime now)
    {
        if (Picks.FirstOrDefault(k => k.Theirs.Contains(theirs) && (k.Left || k.Ours.Count == 0)) is Pick had) { if (!had.Left) had.At = now; return; }
        Picks.Add(new Pick { Theirs = { theirs }, At = now });
        Changed = true;
    }

    internal void Forget(DateTime now, bool met)
    {
        if (Picks.RemoveAll(k => met && k.Met || now >= k.At.AddHours(KeepHours)) > 0) Changed = true;
    }

    // Leaving the calm pace: what the day's summary would have said is told now, and nothing is left over for a later one.
    internal string Pace(bool calm, DateTime now)
    {
        if (Calm == calm) return null;
        Calm = calm; Changed = true;
        string said = calm ? null : Summary();
        Tally.Clear(); Places.Clear(); Day = now.AddHours(-DigestHour).Date;
        if (said != null) Tell(said, now);
        return said == null ? null : "Summary so far. " + said;
    }

    private void Tell(string said, DateTime now)
    {
        Days.Insert(0, now.ToString("d MMM", CultureInfo.InvariantCulture) + ": " + said);
        if (Days.Count > Kept) Days.RemoveRange(Kept, Days.Count - Kept);
    }

    // ---- One summary a day --------------------------------------------------

    internal void Count(string what, int n = 1) { if (n != 0) { Tally.TryGetValue(what, out int had); Tally[what] = had + n; Changed = true; } }

    internal void Settled(string where, int ourShips, int ourAircraft, int theirShips, int theirAircraft)
    {
        Count("fights"); Count("our ships", ourShips); Count("our aircraft", ourAircraft); Count("their ships", theirShips); Count("their aircraft", theirAircraft);
        if (Places.Count < 3 && !string.IsNullOrEmpty(where) && !Places.Contains(where)) Places.Add(where);
    }

    // The day's summary when it is due, else null. Nothing happened: no message.
    internal string Digest(DateTime now)
    {
        DateTime day = now.AddHours(-DigestHour).Date;
        if (Day == default) { Day = day; return null; }
        if (day <= Day) return null;
        Day = day; Changed = true;
        string said = Summary();
        Tally.Clear(); Places.Clear();
        if (said == null) return null;
        Tell(said, now);
        return "Daily summary. " + said;
    }

    internal string Summary()
    {
        int N(string what) => Tally.TryGetValue(what, out int n) ? n : 0;
        string Lost(int ships, int aircraft) => ships + aircraft == 0 ? "nothing" : string.Join(" and ", new[] { ships == 0 ? null : Number(ships, "ship"), aircraft == 0 ? null : aircraft == 1 ? "one aircraft" : aircraft + " aircraft" }.Where(x => x != null));
        var parts = new List<string>();
        if (N("fights") > 0)
            parts.Add((N("fights") == 1 ? "Your commanders settled one small fight" : "Your commanders settled " + N("fights") + " small fights") + (Places.Count == 0 ? "" : ", " + string.Join("; ", Places) + (N("fights") > Places.Count ? " and elsewhere" : "")) +
                (N("our ships") + N("our aircraft") + N("their ships") + N("their aircraft") == 0 ? ". Neither side lost anything." : ". We lost " + Lost(N("our ships"), N("our aircraft")) + ", the enemy " + Lost(N("their ships"), N("their aircraft")) + "."));
        // With MNO's satellites (WorldSpace.cs), whose own messages a calm campaign does not get.
        if (N("located") > 0) parts.Add("Satellites located " + Number(N("located"), "group") + " that we had lost or not seen before.");
        if (N("looked at") > 0) parts.Add("Enemy satellites looked at our forces at sea " + (N("looked at") == 1 ? "once." : N("looked at") + " times."));
        var quiet = Tally.Keys.Where(k => k.StartsWith("note:", StringComparison.Ordinal)).OrderByDescending(N).Select(k => N(k) + " on " + k.Substring(5)).ToList();
        if (quiet.Count > 0) parts.Add("Reports in the log: " + string.Join(", ", quiet) + ".");
        return parts.Count == 0 ? null : string.Join(" ", parts);
    }

    internal static string Number(int n, string thing) => n == 1 ? "one " + thing : n + " " + thing + "s";

    // ---- Kept with the saved game -------------------------------------------

    internal Dictionary<string, object> Save()
    {
        string T(DateTime t) => t == default ? "" : CampaignScore.Text(t);
        List<object> Numbers(List<int> all) => all.Select(n => (object)(double)n).ToList();
        List<object> Words(List<string> all) => all.Cast<object>().ToList();
        return new Dictionary<string, object>
        {
            ["format"] = Format, ["calm"] = Calm, ["compact"] = Compact, ["asked"] = T(Asked), ["day"] = T(Day), ["opening"] = T(Opening),
            ["regions"] = Words(Regions), ["picks"] = Picks.Select(k => (object)new List<object> { Numbers(k.Ours), Numbers(k.Theirs), k.Left, T(k.At), k.Met }).ToList(), ["tally"] = Tally.ToDictionary(p => p.Key, p => (object)(double)p.Value), ["places"] = Words(Places), ["days"] = Words(Days)
        };
    }

    internal static CalmPlay Load(Dictionary<string, object> kept)
    {
        if (!(kept.TryGetValue("format", out object format) && format as string == Format)) return null;
        DateTime T(object t) => (string)t == "" ? default : CampaignScore.Time(t);
        List<string> Words(string key) => ((List<object>)kept[key]).Cast<string>().ToList();
        var p = new CalmPlay { Calm = (bool)kept["calm"], Compact = (bool)kept["compact"], Asked = T(kept["asked"]), Day = T(kept["day"]), Opening = T(kept["opening"]), Regions = Words("regions") };
        // A record from before has "taken" and "left" by our group alone: they said nothing of whom it was against, so they are not taken over.
        List<int> Numbers(object all) => ((List<object>)all).Select(n => (int)(double)n).ToList();
        if (kept.TryGetValue("picks", out object picks))
            foreach (List<object> k in (List<object>)picks) p.Picks.Add(new Pick { Ours = Numbers(k[0]), Theirs = Numbers(k[1]), Left = (bool)k[2], At = T(k[3]), Met = (bool)k[4] });
        foreach (var x in (Dictionary<string, object>)kept["tally"]) p.Tally[x.Key] = (int)(double)x.Value;
        p.Places.AddRange(Words("places")); p.Days.AddRange(Words("days"));
        return p;
    }
}

// A battle with an aim and a limit. A shape is a designed situation with empty
// places; the campaign fills them with what is really there. Nobody is made up,
// and nobody starts where he could not have been within the hour.
internal static class BattleShape
{
    internal const int MostASide = 15;     // ships and aircraft that join, those already in contact included
    internal const double LeadHours = 1;   // how long before the battle the enemy has been moving to his place

    internal enum Kind { None, Escort, Surface, BaseRaid, Barrier }

    internal static Kind Of(bool landing, bool ourConvoy, int ourShips, int enemyShips, int enemySubs, bool enemyStrikesBase)
    {
        if (landing) return Kind.None;
        if (ourConvoy && enemyShips + enemySubs > 0) return Kind.Escort;
        if (enemyStrikesBase && enemyShips + enemySubs == 0) return Kind.BaseRaid;
        if (ourShips > 0 && enemyShips > 0) return Kind.Surface;
        if (ourShips > 0 && enemySubs > 0) return Kind.Barrier;
        return Kind.None;
    }

    internal static string Aim(Kind kind, string place, bool known)
    {
        switch (kind)
        {
            case Kind.Escort: return known ? "Bring the convoy through: destroy its attackers" : "Bring the convoy through";
            case Kind.Surface: return "Win the surface action: destroy the enemy's ships in contact";
            case Kind.BaseRaid: return "Defend " + (place ?? "the base") + ": shoot the raid down";
            case Kind.Barrier: return known ? "Break the barrier: destroy the submarine" : "Break the barrier ahead";
            default: return null;
        }
    }

    internal static string Brief(Kind kind)
    {
        switch (kind)
        {
            case Kind.Escort: return "The merchants matter more than the score: you may leave once the way is clear.";
            case Kind.Surface: return "Forces farther off are not in this battle and carry on with their own work.";
            case Kind.BaseRaid: return "One airfield a side flies in this battle. What is hit on the ground stays hit.";
            case Kind.Barrier: return "The enemy waits across your course. You may also go round him.";
            default: return null;
        }
    }

    // ---- Who joins ----------------------------------------------------------

    internal sealed class Joiner
    {
        internal int Id, Count, Home;       // Home: the group a carrier's flight belongs to, 0 = none
        internal bool Carrier, Must;        // Must: in contact, called in by the player, or needed by one that is
    }

    // In the order they are given, the nearest first. Those who must be there
    // are, however many; then as many more as fit, with one carrier group a side.
    internal static HashSet<int> Joins(IList<Joiner> all, int most = MostASide)
    {
        var by = all.GroupBy(j => j.Id).ToDictionary(g => g.Key, g => g.First());
        var kept = new HashSet<int>();
        int count = 0; bool carrier = false;
        void Keep(Joiner j)
        {
            if (!kept.Add(j.Id)) return;
            count += j.Count; carrier |= j.Carrier;
            if (j.Home != 0 && by.TryGetValue(j.Home, out var home)) Keep(home);
        }
        foreach (var j in all.Where(j => j.Must)) Keep(j);
        foreach (var j in all)
        {
            if (kept.Contains(j.Id)) continue;
            var home = j.Home != 0 && by.TryGetValue(j.Home, out var h) && !kept.Contains(h.Id) ? h : null;
            if (count + j.Count + (home?.Count ?? 0) > most || carrier && (j.Carrier || home?.Carrier == true)) continue;
            Keep(j);
        }
        return kept;
    }

    // ---- Where the enemy waits -----------------------------------------------

    private const double Ahead = 20, Nearest = 45;

    // His place for the shape, no farther from where he is than he makes in the
    // hour. (x, y) in nautical miles east and north of our leading ship, course
    // in degrees. "near": the least distance DCM lets the sides start at.
    internal static double[] Station(Kind kind, bool submarine, double x, double y, double course, double knots, double near)
    {
        double range = Math.Sqrt(x * x + y * y), step = knots * LeadHours;
        double tx, ty;
        if (submarine && (kind == Kind.Escort || kind == Kind.Barrier))
        {
            double c = course * Math.PI / 180, off = Math.Max(Ahead, near);
            tx = Math.Sin(c) * off; ty = Math.Cos(c) * off;
        }
        else if (!submarine && (kind == Kind.Surface || kind == Kind.Escort))
        {
            double to = Math.Max(Nearest, near);
            if (range <= to) return new[] { x, y };
            tx = x / range * to; ty = y / range * to;
        }
        else return new[] { x, y };
        double dx = tx - x, dy = ty - y, way = Math.Sqrt(dx * dx + dy * dy);
        if (way > step) { dx *= step / way; dy *= step / way; }
        x += dx; y += dy;
        range = Math.Sqrt(x * x + y * y);
        if (range < near) { double f = range < 0.1 ? 0 : near / range; x = f == 0 ? near : x * f; y *= f; }
        return new[] { x, y };
    }

    // ---- Words for the board ---------------------------------------------------

    internal static string Size(int units) => units <= 8 ? "small" : units <= 20 ? "medium" : "large";

    internal static double HoursTo(double nm, double knots) => Math.Max(0, (nm - 100) / Math.Max(10, knots));
    internal static string When(double hours) => hours < 1 ? "any time now" : hours < 36 ? "in about " + CalmPlay.Number((int)Math.Round(hours), "hour") : "in about " + CalmPlay.Number((int)Math.Round(hours / 24), "day");

    internal static double Weight(bool his, bool capital, bool convoy, int enemies, double nm) =>
        (his ? 3 : 0) + (capital ? 2 : 0) + (convoy ? 2 : 0) + Math.Min(3, enemies * 0.5) + Math.Max(0, (300 - nm) / 75);
}
