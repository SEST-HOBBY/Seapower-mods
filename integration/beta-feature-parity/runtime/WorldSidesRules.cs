using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Sest.RuntimeFixes;

// Global Command Operations with the player's own Red and Blue (owner, 26 Dec
// 2026: "a gco side option were you can fill out red vs blue as you wish").
// Pure C#, no DCM types: takes GCO's own campaign.json as read by
// StormSidecar.ParseJson and a side for every nation, and turns it into the
// campaign.json of that line-up, which Dynamic Campaign Mod then loads and
// checks itself (CampaignDefinition.FromText). Nothing is written to disk.
//
// The campaign id carries the line-up (Code), so DCM keeps the saves of each
// line-up in a folder of their own and a save always opens with the sides it
// was played with. Order may only ever be added to at its end.
//
// A neutral nation takes no part until it joins (WorldSidesJoin.cs): its bases, forces and shipyard list are not
// in the campaign, only its name on the map. Dynamic Campaign Mod knows two
// sides and treats every side but the player's as the enemy, so neutrals
// cannot be a third side in it.
internal static partial class WorldSidesRules
{
    internal const string Blue = "blue", Red = "red", Neutral = "neutral";
    internal static readonly string[] Sides = { Blue, Red, Neutral };

    // Append only: a nation's place here is its place in every saved id.
    internal static readonly string[] Order =
    {
        "US", "Australia", "Japan", "France", "Italy", "UK", "Norway", "Spain", "Germany", "Netherlands", "Greece",
        "Poland", "Turkey", "Sweden", "Belgium", "Denmark", "Canada", "South_Korea", "Philippines", "Thailand",
        "NewZealand", "RoC", "Israel", "UAE", "Qatar", "Kuwait", "Saudi", "Brazil", "India", "Egypt", "Chile",
        "Morocco", "Nigeria", "Kenya", "China", "Russia", "Iran", "North_Korea", "Vietnam", "Indonesia", "Pakistan",
        "Algeria", "South_Africa", "Singapore"
    };

    // Bases one nation keeps on the soil of another nation of the campaign.
    // A host that fights its guest has closed the base.
    private static readonly Dictionary<string, string> Hosts = new Dictionary<string, string>
    {
        ["wpac_yokosuka_naval_base"] = "Japan", ["ops_usa_kadena"] = "Japan", ["ops_usa_misawa"] = "Japan",
        ["ops_usa_osan"] = "South_Korea", ["ops_usa_kunsan"] = "South_Korea", ["med_rota_naval_station"] = "Spain",
        ["med_sigonella_nas_sigonella"] = "Italy", ["med_souda_bay_nsa"] = "Greece", ["med_souda_bay_nsa_air"] = "Greece",
        ["ops_usa_lakenheath"] = "UK", ["ops_usa_mildenhall"] = "UK", ["io_diego_garcia_nsf"] = "UK", ["afr_us_manda_bay"] = "Kenya"
    };

    private static readonly Dictionary<string, string> Names = new Dictionary<string, string>
    {
        ["US"] = "United States", ["UK"] = "United Kingdom", ["RoC"] = "Taiwan", ["NewZealand"] = "New Zealand", ["Saudi"] = "Saudi Arabia"
    };

    // The nations GCO's own first orders are written about; with one of them on
    // another side the order keeps its place and time but not its story.
    private static readonly string[] Majors = { "US", "UK", "Japan", "Australia", "France", "India", "South_Korea", "China", "Russia", "Iran", "Pakistan", "North_Korea" };

    internal static string Name(string nation) => Names.TryGetValue(nation, out var n) ? n : nation.Replace('_', ' ');

    private static string NeutralLabel(string nation) => Name(nation) + " (neutral)";

    // ---- The line-up and its code -------------------------------------

    // GCO's own sides, as its campaign.json gives them.
    internal static Dictionary<string, string> Own(Dictionary<string, object> root)
    {
        var own = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var side in Rows(root, "sides"))
            foreach (string nation in Texts(side, "nations")) own[nation] = S(side, "id");
        return own;
    }

    // Three nations to a letter: a to z, then 0.
    internal static string Code(Dictionary<string, string> lineup)
    {
        var b = new StringBuilder();
        for (int i = 0; i < Order.Length; i += 3)
        {
            int v = 0;
            for (int j = 0, unit = 1; j < 3; j++, unit *= 3)
                if (i + j < Order.Length) v += unit * Math.Max(0, Array.IndexOf(Sides, lineup.TryGetValue(Order[i + j], out var s) ? s : Neutral));
            b.Append(v == 26 ? '0' : (char)('a' + v));
        }
        return b.ToString();
    }

    // Null for text that is no code. A nation added to Order after the code
    // was made keeps GCO's own side.
    internal static Dictionary<string, string> Decode(string code, Dictionary<string, string> own)
    {
        if (string.IsNullOrEmpty(code) || code.Length > (Order.Length + 2) / 3 || code.Any(c => c != '0' && !(c >= 'a' && c <= 'z'))) return null;
        var lineup = new Dictionary<string, string>(own, StringComparer.Ordinal);
        for (int k = 0; k < code.Length; k++)
            for (int j = 0, v = code[k] == '0' ? 26 : code[k] - 'a'; j < 3; j++, v /= 3)
                if (3 * k + j < Order.Length && own.ContainsKey(Order[3 * k + j])) lineup[Order[3 * k + j]] = Sides[v % 3];
        return lineup;
    }

    internal static bool Same(Dictionary<string, string> a, Dictionary<string, string> b) =>
        a.Count == b.Count && a.All(p => b.TryGetValue(p.Key, out var s) && s == p.Value);

    // ---- What the page says -------------------------------------------

    // Why this line-up cannot be played, in the player's words; null when it can.
    internal static string Refusal(Dictionary<string, object> root, Dictionary<string, string> lineup)
    {
        foreach (string side in new[] { Blue, Red })
        {
            string label = side == Blue ? "Blue" : "Red";
            if (!lineup.ContainsValue(side)) return label + " has no nations.";
            if (!Rows(root, "bases").Any(b => Harbour(b) && Holder(b, lineup) == side))
                return label + " needs a nation with a main naval base, such as " + (side == Blue ? "Australia or Japan" : "Iran or Vietnam") + ".";
            if (!Rows(Row(root, "careerStarts"), "starts").Any(s => Texts(s, "nations").Any(n => SideOf(n, lineup) == side)))
                return label + " needs a nation with a Career start, such as " + (side == Blue ? "Australia or Japan" : "Iran or Pakistan") + ".";
        }
        return null;
    }

    // Nations, ships and aircraft a side starts with.
    internal static int[] Strength(Dictionary<string, object> root, Dictionary<string, string> lineup, string side)
    {
        var at = Rows(root, "bases").ToDictionary(b => S(b, "id"), b => SideOf(S(b, "nation"), lineup));
        int ships = 0, aircraft = 0;
        foreach (var f in Rows(root, "forces").Where(f => at.TryGetValue(S(f, "base") ?? "", out var s) && s == side))
        {
            int n = Texts(f, "units").Sum(Count);
            if (S(f, "type") == "Air") aircraft += n; else if (S(f, "type") == "Surface") ships += n;
        }
        return new[] { lineup.Values.Count(s => s == side), ships, aircraft };
    }

    // ---- The campaign of a line-up -------------------------------------

    // Changes root in place. Call Refusal first.
    internal static void Apply(Dictionary<string, object> root, Dictionary<string, string> lineup, string id)
    {
        var own = Own(root);
        var worth = Worth(root, lineup);
        root["id"] = id;
        root["description"] = "October 2028. A war at sea between the sides you chose, from the Arctic ice to the Antarctic coast. Nations left neutral stay out of it unless one side wins them over.\n\nA hypothetical scenario: alignments, access and forces are the player's and the design's assumptions. Requires the MNO collection.";

        foreach (var side in Rows(root, "sides"))
        {
            string s = S(side, "id");
            var nations = own.Keys.Where(n => SideOf(n, lineup) == s).OrderByDescending(n => worth.TryGetValue(n, out var w) ? w : 0).ToList();
            side["nations"] = nations.Cast<object>().ToList();
            side["name"] = SideName(nations, worth);
        }

        // Bases, and where the forces of a closed base go.
        var all = Rows(root, "bases").ToList();
        var kept = new List<Dictionary<string, object>>();
        foreach (var b in all)
        {
            string holder = Holder(b, lineup);
            if (holder == null) continue;
            b["side"] = holder;
            kept.Add(b);
        }
        var bases = kept.ToDictionary(b => S(b, "id"));
        foreach (var b in kept)
        {
            string side = S(b, "side");
            if (S(b, "port") is string port && !(bases.TryGetValue(port, out var p) && S(p, "side") == side)) { b.Remove("port"); b.Remove("colocated"); }
            if (S(b, "supplyFrom") is string from && !(bases.TryGetValue(from, out var d) && S(d, "side") == side))
            {
                var depot = Nearest(b, kept.Where(x => x != b && Flag(x, "depot") && S(x, "side") == side));
                if (depot == null) b.Remove("supplyFrom"); else b["supplyFrom"] = S(depot, "id");
            }
            if (b.ContainsKey("topsUp"))
                b["topsUp"] = Texts(b, "topsUp").Where(t => bases.TryGetValue(t, out var x) && S(x, "side") == side).Cast<object>().ToList();
            b.Remove("notObjectiveFor");
        }
        root["bases"] = kept.Cast<object>().ToList();

        var forces = new List<object>();
        var moved = new HashSet<string>();
        foreach (var f in Rows(root, "forces"))
        {
            string at = S(f, "base");
            if (!bases.TryGetValue(at, out var b))
            {
                var closed = all.First(x => S(x, "id") == at);
                string nation = S(closed, "nation");
                if (SideOf(nation, lineup) == null) continue;
                bool air = S(f, "type") == "Air";
                b = Nearest(closed, kept.Where(x => S(x, "nation") == nation && (S(x, "kind") == "AirBase") == air));
                if (b == null) continue;
                f["base"] = S(b, "id");
                f.Remove("at");
                moved.Add(S(f, "name"));
            }
            f["side"] = S(b, "side");
            forces.Add(f);
        }
        root["forces"] = forces;
        var names = new HashSet<string>(Rows(root, "forces").Select(f => S(f, "name")));
        names.ExceptWith(moved);
        root["patrols"] = Rows(root, "patrols").Where(p => names.Contains(S(p, "force"))).Cast<object>().ToList();

        // Ships of a hull the game does not have: only those still in a force.
        var hulls = new HashSet<string>(Rows(root, "forces").Where(f => S(f, "type") == "Surface").SelectMany(f => Texts(f, "units")).SelectMany(Hulls), StringComparer.OrdinalIgnoreCase);
        if (root.ContainsKey("standIns")) root["standIns"] = Texts(root, "standIns").Where(hulls.Contains).Cast<object>().ToList();

        var catalogue = new List<object>();
        var buyer = new Dictionary<string, string>();
        foreach (var e in Rows(root, "catalogue"))
        {
            string side = SideOf(S(e, "nation"), lineup);
            if (side == null) continue;
            e["side"] = side;
            buyer[S(e, "unit")] = side;
            catalogue.Add(e);
        }
        root["catalogue"] = catalogue;
        Yards(root, "yards", bases, n => SideOf(n, lineup));
        Yards(root, "aircraftYards", bases, n => SideOf(n, lineup));
        Yards(root, "yardChoices", bases, u => buyer.TryGetValue(u, out var s) ? s : null);

        Fleets(root, lineup, kept, bases, worth);
        Starts(root, lineup, own, bases);
        Land(root, lineup);

        if (Row(root, "spyShips") is Dictionary<string, object> spies)
        {
            string side = SideOf(S(spies, "nation"), lineup);
            if (side == null) root.Remove("spyShips"); else spies["side"] = side;
        }

        // A feint is made by the nation whose ports it sails from, a
        // demonstration by the nation of its side with the nearest port; both
        // need an enemy there to be fooled.
        var feints = new List<object>();
        foreach (var e in Rows(root, "enemyDistractions"))
        {
            string was = S(e, "side"), side;
            if (e.TryGetValue("point", out var at) && at is List<object> p)
            {
                var point = p.Cast<double>().ToArray();
                var port = all.Where(b => Harbour(b) && own.TryGetValue(S(b, "nation"), out var s) && s == was).OrderBy(b => Miles(b, point)).FirstOrDefault();
                side = port == null ? null : SideOf(S(port, "nation"), lineup);
                if (side == null || !kept.Any(b => S(b, "side") != side && Miles(b, point) < 600)) continue;
            }
            else
            {
                var from = Texts(e, "from").Where(bases.ContainsKey).ToList();
                if (from.Count == 0) continue;
                side = S(bases[from[0]], "side");
                if (S(e, "target") is string target && !(bases.TryGetValue(target, out var t) && S(t, "side") != side)) continue;
                e["from"] = from.Where(x => S(bases[x], "side") == side).Cast<object>().ToList();
            }
            e["side"] = side;
            feints.Add(e);
        }
        root["enemyDistractions"] = feints;

        // The neutrals keep their names on the map.
        if (root.TryGetValue("labels", out var l) && l is List<object> labels)
            foreach (string nation in own.Keys.Where(n => SideOf(n, lineup) == null))
            {
                var home = all.Where(b => S(b, "nation") == nation).OrderByDescending(b => (Flag(b, "homeland") ? 2 : 0) + (Flag(b, "depot") ? 1 : 0)).FirstOrDefault();
                if (home != null) labels.Add(new Dictionary<string, object> { ["text"] = NeutralLabel(nation), ["lat"] = home["lat"], ["lon"] = home["lon"], ["fontSize"] = 16.0 });
            }
    }

    // The cable of GCO's sest-cable-taps.json this side may tap here: each lies
    // between bases of one nation, which must be the enemy.
    internal static string CableSide(string playerSide, Func<string, string> sideOf)
    {
        string enemy = playerSide == Blue ? Red : Blue;
        return sideOf("China") == enemy ? Blue : sideOf("US") == enemy && sideOf("Japan") == enemy ? Red : null;
    }

    private static string SideName(List<string> nations, Dictionary<string, double> worth)
    {
        double W(int i) => worth.TryGetValue(nations[i], out var w) ? w : 0;
        if (nations.Count == 0) return "Nobody";
        if (nations.Count == 1) return Name(nations[0]);
        if (nations.Count == 2) return Name(nations[0]) + " and " + Name(nations[1]);
        return W(1) >= W(0) / 2 ? Name(nations[0]) + ", " + Name(nations[1]) + " and their partners" : Name(nations[0]) + " and partners";
    }

    private static Dictionary<string, double> Worth(Dictionary<string, object> root, Dictionary<string, string> lineup)
    {
        var values = Row(root, "values");
        var nation = Rows(root, "bases").ToDictionary(b => S(b, "id"), b => S(b, "nation"));
        var worth = new Dictionary<string, double>();
        foreach (var f in Rows(root, "forces"))
            foreach (string u in Texts(f, "units"))
            {
                string unit = Unit(u), n = nation[S(f, "base")];
                worth.TryGetValue(n, out var w);
                worth[n] = w + Count(u) * (values != null && values.TryGetValue(unit, out var v) && v is double d ? d : 0);
            }
        return worth;
    }

    // DCM wants every sea region in exactly one fleet of each side that has
    // fleets. A region stays with the fleet GCO gives it to when that fleet is
    // still of the side, then goes to the nearest fleet; a fleet left with no
    // region is dropped; a side with no fleet gets one at its best port.
    private static void Fleets(Dictionary<string, object> root, Dictionary<string, string> lineup, List<Dictionary<string, object>> kept,
        Dictionary<string, Dictionary<string, object>> bases, Dictionary<string, double> worth)
    {
        var fleets = Rows(root, "fleets").ToList();
        if (fleets.Count == 0) return;
        var regions = fleets.SelectMany(f => Texts(f, "regions")).Distinct().ToList();
        var made = new List<object>();
        foreach (string side in new[] { Blue, Red })
        {
            var mine = new List<Dictionary<string, object>>();
            foreach (var f in fleets)
            {
                string home = S(f, "base"), nation = kept.Where(b => S(b, "id") == home).Select(b => S(b, "nation")).FirstOrDefault() ?? HostedNation(home);
                if (nation == null || SideOf(nation, lineup) != side) continue;
                var copy = new Dictionary<string, object>(f) { ["side"] = side };
                foreach (string key in new[] { "base", "depot" })
                    if (!bases.ContainsKey(S(copy, key) ?? ""))
                    {
                        var other = kept.Where(b => S(b, "nation") == nation && Harbour(b)).OrderBy(b => Miles(b, Seas[Texts(f, "regions")[0]])).FirstOrDefault();
                        if (other == null) { copy = null; break; }
                        copy[key] = S(other, "id");
                    }
                if (copy != null) mine.Add(copy);
            }
            if (mine.Count == 0)
            {
                var port = kept.Where(b => S(b, "side") == side && Harbour(b))
                    .OrderByDescending(b => worth.TryGetValue(S(b, "nation"), out var w) ? w : 0).First();
                mine.Add(new Dictionary<string, object> { ["id"] = side + "_fleet", ["name"] = Name(S(port, "nation")) + " Fleet", ["side"] = side,
                    ["base"] = S(port, "id"), ["depot"] = S(port, "id"), ["regions"] = new List<object>() });
            }
            var share = mine.ToDictionary(f => S(f, "id"), f => new List<object>());
            foreach (string region in regions)
            {
                var given = mine.Where(f => Texts(f, "regions").Contains(region)).ToList();
                var one = (given.Count > 0 ? given : mine).OrderBy(f => Miles(bases[S(f, "base")], Seas[region])).First();
                share[S(one, "id")].Add(region);
            }
            foreach (var f in mine)
            {
                f["regions"] = share[S(f, "id")];
                if (share[S(f, "id")].Count > 0) made.Add(f);
            }
        }
        root["fleets"] = made;
    }

    // Every hosted base is the United States'.
    private static string HostedNation(string home) => Hosts.ContainsKey(home ?? "") ? "US" : null;

    private static void Starts(Dictionary<string, object> root, Dictionary<string, string> lineup, Dictionary<string, string> own,
        Dictionary<string, Dictionary<string, object>> bases)
    {
        var careers = Row(root, "careerStarts");
        if (careers == null) return;
        // GCO's own quarrel among the majors, whichever colour each wears.
        bool told = Majors.All(n => SideOf(n, lineup) == (own.TryGetValue(n, out var s) ? s : null)) ||
                    Majors.All(n => SideOf(n, lineup) == (own.TryGetValue(n, out var s) ? s == Blue ? Red : Blue : null));
        var starts = new List<object>();
        foreach (var start in Rows(careers, "starts"))
        {
            string side = Texts(start, "nations").Select(n => SideOf(n, lineup)).FirstOrDefault(s => s != null);
            if (side == null) continue;
            start["nations"] = Texts(start, "nations").Where(n => SideOf(n, lineup) == side).Cast<object>().ToList();
            if (S(start, "base") is string at && !(bases.TryGetValue(at, out var b) && S(b, "side") == side)) continue;
            var order = Row(start, "firstOrder");
            if (order != null)
            {
                string post = S(order, "base");
                if (post != null && !(bases.TryGetValue(post, out var p) && S(p, "side") == side)) start.Remove("firstOrder");
                else if (!told) Retell(start, order, post == null ? null : S(bases[post], "name"));
            }
            starts.Add(start);
        }
        careers["starts"] = starts;
    }

    private static void Retell(Dictionary<string, object> start, Dictionary<string, object> order, string post)
    {
        string radius = Number(order, "radiusNm", 60), hours = Number(order, "hours", 12), days = Number(order, "days", 2);
        string time = " for " + hours + " hours in all within " + days + " days.";
        switch (S(order, "kind"))
        {
            case "defend":
                order["title"] = "Guard " + post;
                order["briefing"] = "The enemy may try " + post + " in the first days of the war. Keep a ship within " + radius + " nm of it" + time;
                return;
            case "coverLane":
                order["title"] = "Cover the shipping lane";
                order["briefing"] = "Merchant ships are still sailing through your waters. Stay with the lane and keep it open" + time;
                return;
            default:
                order["kind"] = "hold";
                if (!order.ContainsKey("hours")) order["hours"] = 12.0;
                order["title"] = "Hold your station";
                order["briefing"] = "Enemy movements in this area are not yet known. Take station, keep a ship within " + radius + " nm of it" + time;
                return;
        }
    }

    private static string Number(Dictionary<string, object> row, string key, double otherwise) =>
        (row.TryGetValue(key, out var v) && v is double d ? d : otherwise).ToString("0.#", CultureInfo.InvariantCulture);

    // The land war follows the nations too (integration/land-warfare). A land
    // takes the side of the nation that holds it, or of the one it "follows"
    // when it has no forces of its own in GCO (Finland with Norway). Formations,
    // corps and reserves go with their army; those of a neutral, or guests on
    // soil that is not their side's, are not there. A front is fought from the
    // first day where both sides hold land in it. The grid's cells were baked
    // with GCO's own sides: WorldLand.cs gives them the line-up's.
    private static void Land(Dictionary<string, object> root, Dictionary<string, string> lineup)
    {
        var war = Row(root, "landWar");
        if (war == null || Row(root, "landNations") == null) return;
        var countries = Row(war, "countries") ?? new Dictionary<string, object>();
        var leader = new Dictionary<string, string>();
        foreach (string land in countries.Keys)
            if (countries[land] is Dictionary<string, object> c && S(c, "follows") is string follows) leader[S(c, "nation") ?? land] = follows;
        string Army(string nation) => SideOf(nation != null && leader.TryGetValue(nation, out var l) ? l : nation, lineup);
        string Holds(string land) => countries.TryGetValue(land, out var c) ? Army(S(c as Dictionary<string, object>, "nation") ?? land) : null;

        var before = Row(root, "landNations");
        root["landNations"] = before.Keys.ToDictionary(land => land, land => (object)(Holds(land) ?? Neutral));
        war["countries"] = countries.Where(p => Holds(p.Key) != null).ToDictionary(p => p.Key, p => p.Value);

        var corps = Rows(war, "corps").Where(c => Army(S(c, "nation")) != null).ToList();
        foreach (var c in corps) c["side"] = Army(S(c, "nation"));
        war["corps"] = corps.Cast<object>().ToList();
        var corpsSide = corps.ToDictionary(c => S(c, "id"), c => S(c, "side"));
        List<object> Formations(Dictionary<string, object> of)
        {
            var kept = new List<object>();
            foreach (var d in Rows(of, "divisions"))
            {
                string side = Army(S(d, "nation"));
                if (side == null || S(d, "host") is string host && Holds(host) != side) continue;
                d["side"] = side;
                if (S(d, "corps") is string mine && !(corpsSide.TryGetValue(mine, out var theirs) && theirs == side)) d.Remove("corps");
                kept.Add(d);
            }
            return kept;
        }
        war["divisions"] = Formations(war);

        var bases = Rows(root, "bases").ToDictionary(b => S(b, "id"));
        foreach (var region in Rows(war, "regions"))
        {
            region["divisions"] = Formations(region);
            var here = new HashSet<string>((region.ContainsKey("lands") ? Texts(region, "lands") : countries.Keys.ToList()).Select(Holds).Where(x => x != null));
            // GCO up to 1.2.8 names only the attacker's side: then it is that side's land that attacks.
            string attacker = region.ContainsKey("attackerNation") ? Army(S(region, "attackerNation")) : before.Keys.Where(k => S(before, k) == S(region, "attacker")).Select(Holds).FirstOrDefault(x => x != null);
            region["startFront"] = Flag(region, "startFront") && here.Count == 2 && attacker != null;
            if (attacker == null) region.Remove("attacker"); else region["attacker"] = attacker;
            var reserves = Rows(region, "reinforcements").Where(r => Army(S(r, "nation")) is string s && here.Contains(s)).ToList();
            foreach (var r in reserves) r["side"] = Army(S(r, "nation"));
            region["reinforcements"] = reserves.Cast<object>().ToList();
            var ports = Row(region, "ports") ?? new Dictionary<string, object>();
            var all = ports.Keys.SelectMany(k => Texts(ports, k)).Distinct().Where(bases.ContainsKey).ToList();
            region["ports"] = Sides.Take(2).ToDictionary(s => s, s => (object)all.Where(p => S(bases[p], "side") == s).Cast<object>().ToList());
        }
    }

    private static void Yards(Dictionary<string, object> root, string key, Dictionary<string, Dictionary<string, object>> bases, Func<string, string> sideOf)
    {
        var rows = Row(root, key);
        if (rows == null) return;
        foreach (string k in rows.Keys.ToList())
        {
            string side = sideOf(k);
            var left = ((rows[k] as string) ?? "").Split(',').Select(x => x.Trim()).Where(x => side != null && bases.TryGetValue(x, out var b) && S(b, "side") == side).ToArray();
            if (left.Length == 0) rows.Remove(k); else rows[k] = string.Join(", ", left);
        }
    }

    // ---- Small things ---------------------------------------------------

    private static string SideOf(string nation, Dictionary<string, string> lineup) =>
        nation != null && lineup.TryGetValue(nation, out var s) && s != Neutral ? s : null;

    // The side that holds a base: its nation's, or nobody's when the nation is
    // neutral or its host fights it.
    private static string Holder(Dictionary<string, object> b, Dictionary<string, string> lineup)
    {
        string side = SideOf(S(b, "nation"), lineup);
        if (side != null && Hosts.TryGetValue(S(b, "id"), out var host) && SideOf(host, lineup) is string theirs && theirs != side) return null;
        return side;
    }

    private static bool Harbour(Dictionary<string, object> b) => Flag(b, "depot") && S(b, "kind") != "AirBase";
    private static string Unit(string spec) { int i = spec.IndexOf(' '); return i < 0 ? spec : spec.Substring(0, i); }

    // "unit", "unit x3", "unit x2 named A; B" (DCM's ForceDefinition.ParseNamed).
    internal static int Count(string spec)
    {
        int named = spec.IndexOf(" named ", StringComparison.Ordinal);
        var parts = (named < 0 ? spec : spec.Substring(0, named)).Split(new[] { " x" }, StringSplitOptions.RemoveEmptyEntries);
        return parts.Length > 1 && int.TryParse(parts[1].Trim(), out int n) && n > 0 ? n : 1;
    }

    // "unit named A" for every ship a unit line names.
    private static IEnumerable<string> Hulls(string spec)
    {
        int named = spec.IndexOf(" named ", StringComparison.Ordinal);
        return named < 0 ? Enumerable.Empty<string>() : spec.Substring(named + 7).Split(';').Select(x => Unit(spec) + " named " + x.Trim());
    }

    private static Dictionary<string, object> Nearest(Dictionary<string, object> from, IEnumerable<Dictionary<string, object>> among) =>
        among.OrderBy(b => Miles(b, new[] { (double)from["lat"], (double)from["lon"] })).FirstOrDefault();

    private static double Miles(Dictionary<string, object> b, double[] at)
    {
        const double rad = Math.PI / 180;
        double la = (double)b["lat"] * rad, lb = at[0] * rad, d = ((double)b["lon"] - at[1]) * rad;
        return Math.Acos(Math.Max(-1, Math.Min(1, Math.Sin(la) * Math.Sin(lb) + Math.Cos(la) * Math.Cos(lb) * Math.Cos(d)))) * 3440.065;
    }

    // The middle of each sea region of sea_regions_world.json (its largest
    // area); tools/tests/test_gco_sides.py holds the two together.
    private static readonly Dictionary<string, double[]> Seas = new Dictionary<string, double[]>
    {
        ["canadian_arctic"] = new[] { 78.0, -68.0 }, ["north_atlantic_west"] = new[] { 56.0, -68.0 }, ["western_atlantic"] = new[] { 38.0, -68.0 },
        ["caribbean_gulf"] = new[] { 18.0, -78.0 }, ["central_atlantic"] = new[] { 18.0, -45.0 }, ["south_atlantic_west"] = new[] { -37.0, -68.0 },
        ["greenland_sea"] = new[] { 74.0, -20.0 }, ["northeast_atlantic"] = new[] { 48.0, -20.0 }, ["eastern_central_atlantic"] = new[] { 20.0, -20.0 },
        ["south_atlantic"] = new[] { -37.0, -8.0 }, ["norwegian_barents"] = new[] { 78.0, 27.0 }, ["north_sea_baltic"] = new[] { 58.0, 13.0 },
        ["channel_biscay"] = new[] { 47.0, -2.0 }, ["mediterranean_west"] = new[] { 37.0, 4.0 }, ["mediterranean_east"] = new[] { 36.0, 26.0 },
        ["black_sea"] = new[] { 44.0, 34.0 }, ["red_sea"] = new[] { 21.0, 38.0 }, ["persian_gulf"] = new[] { 27.0, 52.0 },
        ["arabian_sea"] = new[] { 14.0, 61.0 }, ["bay_of_bengal"] = new[] { 16.0, 88.0 }, ["western_indian_ocean"] = new[] { -20.0, 49.0 },
        ["eastern_indian_ocean"] = new[] { -22.0, 92.0 }, ["indonesian_seas"] = new[] { -6.0, 123.0 }, ["timor_west_australia"] = new[] { -28.0, 123.0 },
        ["south_china_sea"] = new[] { 12.0, 110.0 }, ["east_china_sea"] = new[] { 28.0, 124.0 }, ["yellow_sea"] = new[] { 37.0, 123.0 },
        ["sea_of_japan"] = new[] { 42.0, 136.0 }, ["philippine_sea"] = new[] { 12.0, 133.0 }, ["japan_pacific"] = new[] { 39.0, 151.0 },
        ["okhotsk"] = new[] { 59.0, 152.0 }, ["siberian_arctic"] = new[] { 78.0, 115.0 }, ["bering"] = new[] { 78.0, 229.0 },
        ["gulf_of_alaska"] = new[] { 59.0, 218.0 }, ["north_pacific"] = new[] { 42.0, 202.0 }, ["central_pacific"] = new[] { 16.0, 190.0 },
        ["eastern_pacific"] = new[] { 30.0, 246.0 }, ["coral_tasman"] = new[] { -28.0, 160.0 }, ["south_pacific"] = new[] { -22.0, 219.0 },
        ["southern_ocean"] = new[] { -62.0, 139.0 },
    };

    private static string S(Dictionary<string, object> row, string key) => row != null && row.TryGetValue(key, out var v) ? v as string : null;
    private static bool Flag(Dictionary<string, object> row, string key) => row.TryGetValue(key, out var v) && v is bool b && b;
    private static Dictionary<string, object> Row(Dictionary<string, object> row, string key) => row != null && row.TryGetValue(key, out var v) ? v as Dictionary<string, object> : null;
    private static List<Dictionary<string, object>> Rows(Dictionary<string, object> row, string key) =>
        row != null && row.TryGetValue(key, out var v) && v is List<object> l ? l.OfType<Dictionary<string, object>>().ToList() : new List<Dictionary<string, object>>();
    private static List<string> Texts(Dictionary<string, object> row, string key) =>
        row != null && row.TryGetValue(key, out var v) && v is List<object> l ? l.OfType<string>().ToList() : new List<string>();

    // ---- JSON out ---------------------------------------------------------

    internal static string Json(object value)
    {
        var b = new StringBuilder(1 << 20);
        Write(b, value);
        return b.ToString();
    }

    private static void Write(StringBuilder b, object value)
    {
        switch (value)
        {
            case null: b.Append("null"); break;
            case bool f: b.Append(f ? "true" : "false"); break;
            case double d: b.Append(d.ToString("R", CultureInfo.InvariantCulture)); break;
            case string s: Quote(b, s); break;
            case List<object> l:
                b.Append('[');
                for (int i = 0; i < l.Count; i++) { if (i > 0) b.Append(','); Write(b, l[i]); }
                b.Append(']');
                break;
            case Dictionary<string, object> o:
                b.Append('{');
                bool first = true;
                foreach (var p in o) { if (!first) b.Append(','); first = false; Quote(b, p.Key); b.Append(':'); Write(b, p.Value); }
                b.Append('}');
                break;
            default: throw new FormatException("no JSON for " + value.GetType());
        }
    }

    private static void Quote(StringBuilder b, string s)
    {
        b.Append('"');
        foreach (char c in s)
            if (c == '"' || c == '\\') b.Append('\\').Append(c);
            else if (c < ' ') b.Append("\\u").Append(((int)c).ToString("x4"));
            else b.Append(c);
        b.Append('"');
    }
}
