using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Sest.RuntimeFixes;

// Base access: the bases of a commander's allies, closed to him until he has
// done something for the country that owns them.
//
// An alliance does not hand a foreign captain every harbour it has. He works
// from his own nation's bases, a host nation asks for help, he gives it, and
// the host opens a base, which brings the next host into reach. These are the
// rules of that and its record:
//
//   Is this base closed to him?          Closed
//   Which host asks next?                Pick    (near what he holds, then
//                                                 near the enemy)
//   What does it ask for?                Jobs    (by what he commands, another
//                                                 job after each failure)
//   How long does he get?                Days
//   The asking itself, in words          Title, Briefing
//
// Nothing here knows Sea Power, Unity or Dynamic Campaign Mod; the host's
// adapter is WorldBaseAccess.cs. Ordinal order everywhere: the same record
// gives the same choice and the same saved text on every machine.
internal sealed class BaseAccess
{
    internal const string Format = "mno-base-access/1";

    // What the commander has: a field with squadrons, submarines, or ships working from a port.
    internal const string Air = "air", Sub = "sub", Port = "port";
    internal const string Hold = "hold", Hunt = "hunt", Intercept = "intercept", CoverLane = "coverLane", Defend = "defend";

    // At most this many bases come under his own command; the ones after that open to him and keep their own commander.
    internal const int MostCommanded = 3;
    internal const int MostDays = 8;
    // Hours from one host's job to the next, and after an asking that could not be made.
    internal const double RestHours = 24, RetryHours = 6;

    internal string Nation = "", Mode = Air;
    internal readonly SortedSet<string> Opened = new SortedSet<string>(StringComparer.Ordinal);
    internal readonly List<string> Commanded = new List<string>();
    internal readonly SortedDictionary<string, int> Fails = new SortedDictionary<string, int>(StringComparer.Ordinal);
    internal string Home;        // the port a naval base command begins with, under him from the start
    internal string Goal;        // the base the running job is for
    internal int Order;          // the host's order number of that job, 0 when none runs
    internal string Opening;     // the start whose own first order still waits
    internal DateTime Next;      // the next asking, not before
    internal bool FreeTold, NoneTold;

    internal sealed class Candidate
    {
        internal string Id, Nation;
        internal double Nm;      // from the nearest base or group of his
        internal double EnemyNm; // from the nearest enemy base
    }

    // How far off a host may be, in nautical miles on the great circle.
    internal static double Reach(string mode) => mode == Air ? 800 : mode == Sub ? 1700 : 1000;

    // ours: the nations of his side in this war. A base taken from the enemy is nobody's to close.
    internal bool Closed(string id, string nation, ICollection<string> ours) =>
        id != null && nation != null && nation != Nation && ours.Contains(nation) && !Opened.Contains(id);

    internal Candidate Pick(IEnumerable<Candidate> hosts) =>
        hosts.OrderBy(Score).ThenBy(c => c.Id, StringComparer.Ordinal).FirstOrDefault();

    // Near first, and of two alike the one nearer the enemy. A host that was failed twice lets others go first.
    internal double Score(Candidate c) => c.Nm + c.EnemyNm / 2 + 200 * Math.Max(0, FailsOf(c.Id) - 1);

    internal int FailsOf(string id) => Fails.TryGetValue(id, out int n) ? n : 0;

    // The jobs a host may ask for, the first choice first. Each failure puts another one first.
    internal List<string> Jobs(string mode, string id)
    {
        string[] all = mode == Air ? new[] { CoverLane, Hunt, Intercept } : mode == Sub ? new[] { Hold, Hunt } : new[] { CoverLane, Defend, Hunt };
        int first = FailsOf(id) % all.Length;
        return Enumerable.Range(0, all.Length).Select(i => all[(i + first) % all.Length]).ToList();
    }

    // Days for a job: the way there with a quarter to spare, the hours on station, and a day over.
    internal static int Days(string mode, double nm, double knots, double hours)
    {
        if (mode == Air) return 3;
        if (knots <= 0) return MostDays + 1;
        return Math.Max(3, (int)Math.Ceiling((nm * 1.25 / knots + hours) / 24) + 1);
    }

    internal void Done(DateTime now)
    {
        if (Goal != null) Opened.Add(Goal);
        End(now, RestHours);
    }
    internal void Failed(DateTime now)
    {
        if (Goal != null) Fails[Goal] = FailsOf(Goal) + 1;
        End(now, RestHours);
    }
    internal void Withdrawn(DateTime now) => End(now, RetryHours);
    private void End(DateTime now, double hours) { Goal = null; Order = 0; Next = now.AddHours(hours); }

    internal bool Command(string id)
    {
        if (Commanded.Contains(id) || Commanded.Count >= MostCommanded) return false;
        Commanded.Add(id);
        return true;
    }

    // ---- Words -----------------------------------------------------------------------

    // A base's name without what stands in brackets behind it.
    internal static string Short(string name)
    {
        int cut = (name ?? "").IndexOf(" (", StringComparison.Ordinal);
        return cut > 0 ? name.Substring(0, cut) : name ?? "";
    }

    // A country's name as it stands in a sentence.
    internal static string Country(string name) =>
        new[] { "United", "Netherlands", "Philippines", "US", "UK" }.Any(w => name.StartsWith(w, StringComparison.Ordinal)) ? "the " + name : name;
    internal static string Capital(string text) => string.IsNullOrEmpty(text) ? text : char.ToUpperInvariant(text[0]) + text.Substring(1);

    internal static string Title(string job, string place)
    {
        switch (job)
        {
            case Hold: return "Watch the approaches to " + place;
            case Hunt: return "Hunt the submarine off " + place;
            case Intercept: return "Stop the enemy group off " + place;
            case Defend: return "Guard " + place;
            default: return "Cover the sea lane near " + place;
        }
    }

    // own: the base is his own nation's, under another command. command: it comes under his, else it opens to him.
    internal static string Briefing(string job, string mode, string place, string country, bool own, bool command, double radiusNm, double hours, int days)
    {
        string h = hours.ToString("0", CultureInfo.InvariantCulture), r = radiusNm.ToString("0", CultureInfo.InvariantCulture);
        string who = own ? place + " is one of our own, under another command, and it is short of forces." : Capital(country) + " asks for your help at " + place + ".";
        string what;
        switch (job)
        {
            case Hold: what = " Submarines and raiders can lie off the base unseen. Keep " + (mode == Sub ? "the boat" : "a ship") + " within " + r + " nm of the marked point for " + h + " hours in all within " + days + " days."; break;
            case Hunt: what = " An enemy submarine is reported in the waters off the base. Find it and sink it within " + days + " days."; break;
            case Intercept: what = " An enemy surface group is reported within reach of the base. Find it and sink at least one of its ships within " + days + " days."; break;
            case Defend: what = " An attack on the harbour is feared. Keep a ship within " + r + " nm of it for " + h + " hours in all within " + days + " days."; break;
            default:
                what = " The ships that supply it are in danger. Give " + (mode == Air ? "patrol aircraft" : "your group") + " the mission Cover a lane (Escort and cover) on the marked stretch and keep " +
                       (mode == Air ? "them" : "it") + " there for " + h + " hours in all within " + days + " days."; break;
        }
        string reward = command ? " In return " + (own ? "it comes" : country + " puts it") + " under your command, with its squadrons and stocks."
            : " In return " + country + " opens it to you: " + (mode == Air ? "your aircraft may be based there." : "you may rearm, refuel and repair there.");
        return who + what + reward;
    }

    // ---- The record ------------------------------------------------------------------

    internal Dictionary<string, object> Save()
    {
        var saved = new Dictionary<string, object> {
            ["format"] = Format, ["nation"] = Nation, ["mode"] = Mode,
            ["opened"] = Opened.Cast<object>().ToList(), ["commanded"] = Commanded.Cast<object>().ToList(),
            ["fails"] = Fails.ToDictionary(p => p.Key, p => (object)(double)p.Value),
            ["order"] = (double)Order, ["next"] = Next.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture), ["freeTold"] = FreeTold, ["noneTold"] = NoneTold
        };
        if (Home != null) saved["home"] = Home;
        if (Goal != null) saved["goal"] = Goal;
        if (Opening != null) saved["opening"] = Opening;
        return saved;
    }

    internal static BaseAccess Load(IDictionary<string, object> saved)
    {
        string S(string name) => saved.TryGetValue(name, out object v) ? v as string : null;
        IEnumerable<string> L(string name) => saved.TryGetValue(name, out object v) && v is List<object> l ? l.OfType<string>() : Enumerable.Empty<string>();
        bool B(string name) => saved.TryGetValue(name, out object v) && v is bool b && b;
        if (S("format") != Format) throw new FormatException("base access record " + (S("format") ?? "without a format") + ", this version reads " + Format);
        var a = new BaseAccess { Nation = S("nation") ?? "", Mode = S("mode") ?? Air, Home = S("home"), Goal = S("goal"), Opening = S("opening"), FreeTold = B("freeTold"), NoneTold = B("noneTold") };
        foreach (string id in L("opened")) a.Opened.Add(id);
        foreach (string id in L("commanded")) if (!a.Commanded.Contains(id)) a.Commanded.Add(id);
        if (saved.TryGetValue("fails", out object f) && f is IDictionary<string, object> fails)
            foreach (var p in fails) if (p.Value is double n && n > 0) a.Fails[p.Key] = (int)n;
        if (saved.TryGetValue("order", out object o) && o is double id2) a.Order = (int)id2;
        a.Next = DateTime.ParseExact(S("next"), "yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture);
        return a;
    }
}
