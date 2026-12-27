using System;
using System.Collections.Generic;
using System.Linq;

namespace Sest.RuntimeFixes;

// A line-up of the player's (WorldSidesRules.cs) into which neutral countries
// have come since the war began (owner, 27 Dec 2026: "Neutral countries that
// can join the war"). Pure C#, no DCM types.
//
// The campaign of the running war is only ever added to. A save knows bases,
// fleets, sea lanes and commands by id, and deriving everything afresh for the
// new line-up would give sea regions to other fleets, close bases and send
// supplies another way. So the line-up's own campaign is built as at its start,
// and the joined countries' rows are brought over from the campaign in which
// they fought from the first day.
internal static partial class WorldSidesRules
{
    // The countries of now that are not in the war of the line-up itself.
    internal static Dictionary<string, string> Joined(Dictionary<string, string> start, Dictionary<string, string> now) =>
        now.Where(p => p.Value != Neutral && SideOf(p.Key, start) == null).ToDictionary(p => p.Key, p => p.Value);

    // A country does not go to war against forces it has on its own soil.
    internal static bool MayJoin(Dictionary<string, object> root, Dictionary<string, string> lineup, string nation, string side) =>
        SideOf(nation, lineup) == null && Order.Contains(nation) &&
        !Rows(root, "bases").Any(b => Hosts.TryGetValue(S(b, "id"), out var host) &&
            (host == nation && SideOf(S(b, "nation"), lineup) is string guest && guest != side ||
             S(b, "nation") == nation && SideOf(host, lineup) is string theirs && theirs != side));

    // read: GCO's own campaign, afresh each time, as Apply changes it.
    internal static Dictionary<string, object> WithJoined(Func<Dictionary<string, object>> read, Dictionary<string, string> lineup, Dictionary<string, string> joined, string id)
    {
        var root = read();
        Apply(root, lineup, id);
        var all = new Dictionary<string, string>(lineup, StringComparer.Ordinal);
        foreach (var p in joined) all[p.Key] = p.Value;
        var full = read();
        Apply(full, all, id);
        bool In(string nation) => nation != null && joined.ContainsKey(nation);
        void Add(string key, Func<Dictionary<string, object>, bool> which) => ((List<object>)root[key]).AddRange(Rows(full, key).Where(which));

        foreach (var side in Rows(root, "sides"))
            ((List<object>)side["nations"]).AddRange(Order.Where(n => joined.TryGetValue(n, out var s) && s == S(side, "id")));
        Add("bases", b => In(S(b, "nation")));
        var bases = Rows(root, "bases").ToDictionary(b => S(b, "id"));
        foreach (var b in bases.Values.Where(b => In(S(b, "nation"))))
        {
            // Everything it leans on must be in this campaign.
            if (S(b, "supplyFrom") is string from && !bases.ContainsKey(from)) b.Remove("supplyFrom");
            if (b.ContainsKey("topsUp")) b["topsUp"] = Texts(b, "topsUp").Where(bases.ContainsKey).Cast<object>().ToList();
        }

        var forces = new HashSet<string>();
        foreach (var f in Rows(full, "forces").Where(f => bases.TryGetValue(S(f, "base"), out var b) && In(S(b, "nation"))))
        {
            f.Remove("at"); // it comes into the war from its ports
            forces.Add(S(f, "name"));
            ((List<object>)root["forces"]).Add(f);
        }
        Add("patrols", p => forces.Contains(S(p, "force")));
        if (root.ContainsKey("standIns")) root["standIns"] = Texts(root, "standIns").Union(Texts(full, "standIns")).Cast<object>().ToList();
        Add("catalogue", e => In(S(e, "nation")));
        foreach (string key in new[] { "yards", "aircraftYards", "yardChoices" })
            if (Row(root, key) is Dictionary<string, object> mine && Row(full, key) is Dictionary<string, object> theirs)
                foreach (var p in theirs)
                {
                    IEnumerable<string> Listed(object value) => ((value as string) ?? "").Split(',').Select(x => x.Trim()).Where(bases.ContainsKey);
                    var had = mine.TryGetValue(p.Key, out var old) ? Listed(old).ToList() : new List<string>();
                    var more = Listed(p.Value).Where(x => In(S(bases[x], "nation")) && !had.Contains(x) && (had.Count == 0 || S(bases[had[0]], "side") == S(bases[x], "side"))).ToList();
                    if (more.Count > 0) mine[p.Key] = string.Join(", ", had.Concat(more));
                }
        JoinLand(root, full, joined, bases);
        if (root.TryGetValue("labels", out var l) && l is List<object> labels)
        {
            var gone = new HashSet<string>(joined.Keys.Select(NeutralLabel));
            labels.RemoveAll(x => x is Dictionary<string, object> label && gone.Contains(S(label, "text")));
        }
        return root;
    }

    // The joined countries' soil and divisions come into the land war; without
    // the soil, DCM would call a base on it cut off. Corps and reserves stay as
    // the war began with, and so do the fronts: new ones open by contact.
    private static void JoinLand(Dictionary<string, object> root, Dictionary<string, object> full, Dictionary<string, string> joined, Dictionary<string, Dictionary<string, object>> bases)
    {
        Dictionary<string, object> war = Row(root, "landWar"), wide = Row(full, "landWar"), lands = Row(root, "landNations"), theirs = Row(full, "landNations");
        if (war == null || wide == null || lands == null || theirs == null) return;
        foreach (string land in theirs.Keys)
            if (S(lands, land) == Neutral) lands[land] = theirs[land];
        Dictionary<string, object> countries = Row(war, "countries"), more = Row(wide, "countries");
        var armies = new HashSet<string>(joined.Keys);
        foreach (var p in more)
        {
            if (p.Value is Dictionary<string, object> c && S(c, "follows") is string leader && joined.ContainsKey(leader)) armies.Add(S(c, "nation") ?? p.Key);
            if (!countries.ContainsKey(p.Key)) countries[p.Key] = p.Value;
        }
        void Divisions(Dictionary<string, object> into, Dictionary<string, object> from)
        {
            foreach (var d in Rows(from, "divisions").Where(d => armies.Contains(S(d, "nation"))))
            {
                d.Remove("corps");
                ((List<object>)into["divisions"]).Add(d);
            }
        }
        Divisions(war, wide);
        foreach (var region in Rows(war, "regions"))
        {
            var same = Rows(wide, "regions").First(x => S(x, "id") == S(region, "id"));
            Divisions(region, same);
            foreach (string side in Sides.Take(2))
                ((List<object>)Row(region, "ports")[side]).AddRange(Texts(Row(same, "ports"), side).Where(x => bases.TryGetValue(x, out var b) && joined.ContainsKey(S(b, "nation"))));
        }
    }
}
