using System;
using System.Collections.Generic;
using System.Linq;

namespace Sest.RuntimeFixes;

// When nuclear weapons may be used in Global Command Operations (owner, 26 Dec
// 2026: "Locked until the war escalates": both sides start conventional;
// release opens if a side is losing badly or is hit first; use costs score and
// neutral support; the enemy answers). Pure C#; WorldNuclear.cs feeds it and
// CampaignScoreRules.cs keeps it with the score.
internal sealed class NuclearRules
{
    internal const double LosingShare = 0.3;        // of the war will a side began with, and less than the enemy's
    internal const double AnswerHours = 3;          // from a hit to the answer
    internal const int AnswerMost = 4;              // missiles in one answer
    internal const double FirstUseHours = 12, AgainHours = 72; // a losing AI side: after its release, and between its strikes
    internal const double PatienceHours = 48;       // an answer nobody can fire by then lapses

    // War will.
    internal const double StruckWill = -40, StruckWillMost = -160, FirstWill = -60;

    // One base under a nuclear hit.
    internal const double Weight = 8000, ParkedLost = 0.9, ShipsSunk = 0.6, ShipsHurt = 0.9, OutHours = 720;

    internal const string Hit = "hit", Loses = "losing", Ordered = "ordered"; // why a side was released

    // The rank from which a Career commander may order the first use, by its
    // place in DCM's ladder: 4 is the admiral who commands the whole theatre.
    internal static int FirstUseRank = 4; // NuclearFirstUseRank in sest_runtime.ini

    internal sealed class Answer { internal string Side; internal int Missiles; internal DateTime At; }

    internal readonly Dictionary<string, DateTime> Released = new Dictionary<string, DateTime>();
    internal readonly Dictionary<string, string> Why = new Dictionary<string, string>();
    internal readonly Dictionary<string, DateTime> Next = new Dictionary<string, DateTime>(); // a losing AI side's next strike
    internal readonly List<Answer> Due = new List<Answer>();

    internal readonly Dictionary<string, int> Fired = new Dictionary<string, int>(); // missiles gone from a site ashore (LandMissilesRules.cs)

    internal int FiredFrom(string site) => Fired.TryGetValue(site, out int n) ? n : 0;
    internal void Fire(string site, int missiles) => Fired[site] = FiredFrom(site) + missiles;

    internal readonly Dictionary<string, int> Lost = new Dictionary<string, int>();  // missiles destroyed at a site
    internal readonly Dictionary<string, int> Turns = new Dictionary<string, int>(); // strikes from ashore an AI side has ordered
    internal bool Authority; // the player was told that his rank may order the first use

    internal readonly Dictionary<string, DateTime> Shut = new Dictionary<string, DateTime>(); // a struck site fires nothing until then

    internal DateTime? ShutUntil(string site, DateTime now) => Shut.TryGetValue(site, out DateTime until) && until > now ? until : (DateTime?)null;
    internal void Close(string site, DateTime until) { if (!Shut.TryGetValue(site, out DateTime had) || had < until) Shut[site] = until; }
    internal int LostAt(string site) => Lost.TryGetValue(site, out int n) ? n : 0;
    internal int TurnsOf(string side) => Turns.TryGetValue(side, out int n) ? n : 0;

    internal static bool Never; // NuclearRelease=0 in sest_runtime.ini: locked for good, on both sides

    internal bool Open(string side) => !Never && side != null && Released.ContainsKey(side);

    internal static bool Losing(double will, double start, double enemy) => LosingAt(LosingShare, will, start, enemy);
    // share: more than LosingShare for a side that no longer sees missiles coming (SpaceRules.cs).
    internal static bool LosingAt(double share, double will, double start, double enemy) => start > 0 && will <= share * start && will < enemy;

    // True the first time.
    internal bool Release(string side, string why, DateTime at)
    {
        if (Never || side == null || Open(side)) return false;
        Released[side] = at; Why[side] = why; Next[side] = at.AddHours(FirstUseHours);
        return true;
    }

    // A side was fired on: it may use its own, and if the AI leads it, it will,
    // missile for missile up to AnswerMost. Hits before the answer add to it.
    internal void Struck(string side, int missiles, bool answers, DateTime at)
    {
        if (!answers || missiles <= 0) return;
        var due = Due.FirstOrDefault(d => d.Side == side);
        if (due == null) Due.Add(due = new Answer { Side = side, At = at.AddHours(AnswerHours) });
        due.Missiles = Math.Min(AnswerMost, due.Missiles + missiles);
    }

    internal Dictionary<string, object> Save() => new Dictionary<string, object>
    {
        ["released"] = Released.ToDictionary(p => p.Key, p => (object)CampaignScore.Text(p.Value)),
        ["why"] = Why.ToDictionary(p => p.Key, p => (object)p.Value),
        ["next"] = Next.ToDictionary(p => p.Key, p => (object)CampaignScore.Text(p.Value)),
        ["due"] = Due.Select(d => (object)new List<object> { d.Side, (double)d.Missiles, CampaignScore.Text(d.At) }).ToList(),
        ["fired"] = Numbers(Fired), ["lost"] = Numbers(Lost), ["turns"] = Numbers(Turns), ["authority"] = Authority,
        ["shut"] = Shut.ToDictionary(p => p.Key, p => (object)CampaignScore.Text(p.Value))
    };

    internal static NuclearRules Load(Dictionary<string, object> kept)
    {
        var rules = new NuclearRules();
        foreach (var p in (Dictionary<string, object>)kept["released"]) rules.Released[p.Key] = CampaignScore.Time(p.Value);
        foreach (var p in (Dictionary<string, object>)kept["why"]) rules.Why[p.Key] = (string)p.Value;
        foreach (var p in (Dictionary<string, object>)kept["next"]) rules.Next[p.Key] = CampaignScore.Time(p.Value);
        foreach (List<object> d in (List<object>)kept["due"]) rules.Due.Add(new Answer { Side = (string)d[0], Missiles = (int)(double)d[1], At = CampaignScore.Time(d[2]) });
        // Not in older saves: the first from before 1.2.15, the others from before 1.2.16.
        Numbers(kept, "fired", rules.Fired); Numbers(kept, "lost", rules.Lost); Numbers(kept, "turns", rules.Turns);
        if (kept.TryGetValue("shut", out object shut)) foreach (var p in (Dictionary<string, object>)shut) rules.Shut[p.Key] = CampaignScore.Time(p.Value);
        rules.Authority = kept.TryGetValue("authority", out object told) && told is bool yes && yes;
        return rules;
    }

    private static object Numbers(Dictionary<string, int> all) => all.ToDictionary(p => p.Key, p => (object)(double)p.Value);

    private static void Numbers(Dictionary<string, object> kept, string key, Dictionary<string, int> into)
    {
        if (kept.TryGetValue(key, out object all)) foreach (var p in (Dictionary<string, object>)all) into[p.Key] = (int)(double)p.Value;
    }
}
