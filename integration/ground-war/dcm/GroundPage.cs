using System;
using System.Collections.Generic;
using System.Linq;
using Sest.RuntimeFixes;

namespace Mno.Ground;

// The ground missions in the GCO map's F11 window: the orders (troops,
// divisions, straits and canals, bridges) on Orders, what is taken and how the
// armies are fed on Forces, what was seen and has happened on Situation, the
// settings on Campaign (WorldOperations.Page). WorldGround.cs carries the
// orders out.
internal static class GroundPage
{
    private static object of;             // the campaign the choices below belong to
    private static string from, to, way, sort;
    private static int men, arms, zone;
    private static string asked; private static GroundSim.Outlook answer;

    private static readonly string[] Ways = { GroundWar.Road, GroundWar.Rail, GroundWar.Drop, GroundWar.Lift };
    private static readonly string[] WayWords = { "By road", "By rail", "Dropped", "Flown in" };
    private static readonly string[] Sorts = { "any", "key", "airfield", "port", "fuel", "base", "neutral" };
    private static readonly string[] SortWords = { "any place", "straits, canals, satellite stations", "airfields", "ports", "fuel", "bases of the campaign", "countries not in the war" };
    internal const int MostPlaces = 40, MostMarked = 12, MostBridges = 24;
    private const string Troops = "ground:troops", Army = "ground:divisions", Water = "ground:waters", Spans = "ground:bridges";

    internal static void Add() => WorldOperations.Add(new WorldOperations.Page { Signature = Signature, Orders = Orders, UnderWay = UnderWay, Situation = Situation, Forces = Forces, Rules = Rules, Habits = Habits });

    // From the map: the order with that place as the goal, from the nearest base that has troops and a way there.
    private static Place wanted, chosen;
    private static string water;
    private static string division, port; // the division that is looked at, and where it would go
    private static int bridge = -1, asBridge = -1; // the bridge that is looked at, and one clicked on the map
    internal static void Open(int key) { bridge = asBridge = key; WorldOperations.OpenOrder(Spans); }
    internal static void Open(Gate at) { water = at.Id; WorldOperations.OpenOrder(Water); }
    internal static void Open(Place goal) { if (goal == null) { WorldOperations.Open("Orders"); return; } wanted = goal; WorldOperations.OpenOrder(Troops); }
    internal static string Line(GroundSim sim, GroundWar.Mission m, DateTime at) => Head(sim, m).Replace(" | ", ": ") + "\n" + Where(sim, m, at).Replace(" | ", ", ");

    private static void Here(object state)
    {
        if (ReferenceEquals(of, state)) return;
        of = state; from = to = asked = water = division = port = null; if (bridge != asBridge) bridge = asBridge = -1; way = GroundWar.Road; sort = "any"; men = 1; arms = 0; zone = 1;
    }

    private static string Signature(object state)
    {
        if (!WorldGround.Running || state == null || !(Dcm.Record(state)?.War is GroundWar w)) return "";
        Here(state); DateTime at = Dcm.Time(state);
        return string.Join("|", at.Date.AddHours(at.Hour).Ticks, w.Made, w.Missions.Count, w.Missions.Sum(m => (int)m.Phase), w.Places.Count, w.Down.Count, w.Founded.Count, w.Enemy, w.Allies, w.Map, from, to, way, sort, men, arms, zone, bridge, water, w.Entered.Count, w.Targets.Count, w.Ashore.Sum(l => l.Battalions), w.Divisions.Count, division, port);
    }

    // Every part goes through here: an error stops the ground missions, never the window.
    private static T With<T>(object sim, object state, Func<WorldGround.Theatre, T> what, T otherwise)
    {
        if (sim == null || !WorldGround.Running) return otherwise;
        try { var t = WorldGround.Of(sim); if (t == null) return otherwise; Here(state); return what(t); }
        catch (Exception ex) { WorldGround.Stop(ex); return otherwise; }
    }
    private static void With(object sim, object state, Action<WorldGround.Theatre> what) => With(sim, state, t => { what(t); return true; }, false);

    private static void Section(CampaignCosts.CostView v, string text, string value = null, bool closed = false) => v.AddHeading(text, value, closed);
    private static void Item(CampaignCosts.CostView v, string text) => v.AddDetail(CostLineKind.Item, text);

    private static PageChoice Pick(CampaignCosts.CostView v, string label, IList<string> names, int now, Action<int> set, IList<string> more = null, IList<string> off = null, string note = null, bool list = false) =>
        v.AddChoice(new PageChoice { Label = label, Value = names[now] + (more == null ? "" : ", " + more[now]), Names = names, More = more, Off = off, Now = now, Note = note, Form = true, Long = list, Set = i => { PageOrders.Say(null); set(i); v.Changed(); } });

    private static void Do(CampaignCosts.CostView v, string label, string button, string note, Func<string> order, bool main = true) =>
        v.AddChoice(new PageChoice { Label = label, Note = note, Form = true }.Button(button, () => { PageOrders.Say(order()); asked = null; v.Changed(); }, main));

    // ---- The orders ----------------------------------------------------------------------

    private static List<PageOrder> Orders(object sim, object state, string side) => With(sim, state, t =>
    {
        DateTime at = Dcm.Time(t.State); int rank = WorldGround.Rank(t.State);
        var all = new List<PageOrder>();
        void Add(string key, string title, string verb, string note, Action<WorldGround.Theatre, CampaignCosts.CostView> draw) => all.Add(new PageOrder { Key = key, Title = title, Verb = verb, Note = note, Draw = v => With(sim, state, x => draw(x, v)) });
        var bases = Bases(t, side, rank);
        var ready = bases.Where(b => t.Sim.Ready(b, at) >= 1).ToList(); int men = (int)ready.Sum(b => Math.Floor(t.Sim.Ready(b, at)));
        Add(Troops, "Send troops to a place", "Plan", men == 0 ? "No battalion is ready at the bases in your reach" : Cap(GroundWar.Count(men)) + " ready at " + (ready.Count == 1 ? ready[0].Name : ready.Count + " bases"), (x, v) => Send(x, side, at, rank, v));
        int mine = WorldDivisions.Of(t).Count + t.War.Ashore.Count(l => l.Side == t.Player && l.Battalions >= 0.5);
        if (mine > 0) Add(Army, "Your divisions", "Open", mine + (mine == 1 ? " division you ordered" : " divisions you ordered"), (x, v) => Divisions(x, rank, v));
        if (t.Sim.Gates.Count > 0 && bases.Count > 0) Add(Water, "Straits and canals", "Open", "Who listens there, and what to take to have it. Also by a click on the map", (x, v) => Waters(x, side, at, bases, v));
        int targets = t.War.Targets.Count(x => x.Value == side);
        Add(Spans, "Bridges to strike", "Open", (targets == 0 ? "No bridge is a target" : targets + (targets == 1 ? " bridge is a target" : " bridges are targets")) + ". Also by a click on the map", (x, v) => Bridges(x, side, at, v));
        return all;
    }, new List<PageOrder>());

    private static List<Place> Bases(WorldGround.Theatre t, string side, int rank) => t.Within(side, SpaceWar.ReachNm(rank));

    private static List<PageChoice> UnderWay(object sim, object state, string side, CampaignCosts.CostView v) => With(sim, state, t => t.War.Missions.Where(m => m.Side == side && m.Own).Select(m =>
    {
        DateTime at = Dcm.Time(t.State);
        var row = new PageChoice { Label = Head(t.Sim, m).Replace(" | ", ", "), Note = Where(t.Sim, m, at).Replace(" | ", ", ") };
        if (m.Phase != GroundWar.Phase.Arrived && m.Phase != GroundWar.Phase.Flying && m.Way != GroundWar.Drop || m.Phase == GroundWar.Phase.Muster)
            row.Button("Call them back", () => { t.Change(() => t.Sim.Recall(m, at)); PageOrders.Say(Head(t.Sim, m).Replace(" | ", ", ") + ": called back."); v.Changed(); });
        return row;
    }).ToList(), new List<PageChoice>());

    private static void Send(WorldGround.Theatre t, string side, DateTime at, int rank, CampaignCosts.CostView v)
    {
        var sim = t.Sim; var war = t.War; string enemy = GroundSim.Other(side);
        void Say(string text) => v.AddDetail(CostLineKind.Body, text);
        v.Notes[0] = "Roads and railways: Natural Earth. Airfields: OurAirports. Both are in the public domain.";
        v.Notes[1] = "Troops of a base come back slowly: one battalion in " + GroundWar.RefillDays.ToString("0") + " days.";
        var bases = Bases(t, side, rank); int mine = war.Missions.Count(m => m.Side == side && m.Own);
        if (bases.Count == 0) { Say("No base of ours is in the reach of your command."); return; }
        if (mine >= GroundWar.MissionsFor(rank)) { Say("At your rank " + (mine == 1 ? "one force goes" : mine + " forces go") + " at a time. The next can go when " + (mine == 1 ? "it has" : "one of them has") + " arrived."); return; }
        if (wanted != null)
        {
            // By road from the nearest base that one goes from, otherwise by parachute from the nearest with a runway.
            var can = bases.Where(b => sim.Ready(b, at) >= 1).OrderBy(b => b.Km(wanted)).ToList();
            var first = can.Take(4).Where(b => b.Km(wanted) < Reach(GroundWar.Road)).FirstOrDefault(b => sim.Look(b, wanted, side, GroundWar.Road, 1, 0, 0, at).No == null); var flying = can.FirstOrDefault(GroundSim.Transports);
            if (first != null) way = GroundWar.Road; else if (flying != null && flying.Km(wanted) < sim.Flyers(flying, side).Km) { first = flying; way = GroundWar.Drop; }
            if (first != null) { from = first.Id; to = wanted.Id; sort = "any"; chosen = wanted; }
            else Say(can.Count == 0 ? "No base in the reach of your command has troops ready." : "No base in the reach of your command can send troops to " + wanted.Name + ".");
            wanted = null;
        }
        if (from == null || !bases.Any(b => b.Id == from)) Home(t, side, at, bases);
        if (from == null || !bases.Any(b => b.Id == from))
        {
            // Nobody near his own base: wherever troops are ready and have somewhere to go, by road first.
            foreach (string w in new[] { GroundWar.Road, GroundWar.Drop })
            {
                way = w;
                var near = bases.Where(b => sim.Ready(b, at) >= 1 && (w == GroundWar.Road || GroundSim.Transports(b)) && t.EnemyKm(b, side) < Reach(w, sim, b, side)).Take(10).Select(b => (b, goals: Goals(t, b, side, at))).Where(x => x.goals.Count > 0).OrderBy(x => x.goals[0].Far).FirstOrDefault().b;
                if (near != null) { from = near.Id; to = null; break; }
            }
            if (from == null || !bases.Any(b => b.Id == from)) { from = bases[0].Id; to = null; way = GroundWar.Road; }
        }
        // Those with troops first: a theatre commander has close to two hundred bases.
        bases = bases.OrderBy(b => sim.Ready(b, at) < 1).ToList();
        int s = bases.FindIndex(b => b.Id == from); var start = bases[s];
        Pick(v, "From", bases.Select(b => b.Name).ToList(), s, i => { from = bases[i].Id; to = null; }, bases.Select(b => (Land(b) == "Other" ? "" : Land(b) + ", ") + Ready(sim, b, at) + " ready").ToList(), null, null, true);

        // The ways that lead to somebody from here; the others say why not.
        var no = Ways.Select(w => No(t, start, side, at, w)).ToList();
        if (no[Array.IndexOf(Ways, way)] != null && no.FindIndex(x => x == null) is int other && other >= 0) { way = Ways[other]; to = null; }
        int how = Array.IndexOf(Ways, way);
        Pick(v, "How", WayWords, how, i => { way = Ways[i]; to = null; }, null, no, no[how] ?? (way == GroundWar.Rail ? "By rail, then by road." : null));
        var goals = Goals(t, start, side, at);
        if (chosen != null && chosen.Id == to && !goals.Any(g => g.Place == chosen)) goals = goals.Prepend((chosen, start.Km(chosen), start.Km(chosen).ToString("#,0") + " km")).ToList();
        if (goals.Count == 0)
        {
            if (sort != "any") Say("None of that kind is in reach from there.");
            else if (t.Bases.Where(b => sim.Holder(b) == side && b.Id != start.Id && t.EnemyKm(b, side) < Reach(GroundWar.Road) && sim.Spot(b) != null).OrderBy(b => b.Km(start)).FirstOrDefault() is Place front)
                Say("Our nearest base with the enemy in reach by road is " + front.Name + ", " + front.Km(start).ToString("#,0") + " km from there.");
        }
        Place goal = null;
        if (goals.Count > 0)
        {
            int g = Math.Max(0, goals.FindIndex(x => x.Place.Id == to)); goal = goals[g].Place; to = goal.Id;
            Pick(v, "To", goals.Select(x => x.Place.Name).ToList(), g, i => to = goals[i].Place.Id, goals.Select(x => x.Place.What + (sim.Holder(x.Place) == side ? ", ours" : sim.Neutral(x.Place) ? ", " + GroundSim.Country(x.Place) + ", not in the war" : "") + ", " + x.Words).ToList(), null, null, true);
            int most = sim.Most(start, rank); men = Math.Max(1, Math.Min(most, men));
            Pick(v, "How many", Enumerable.Range(1, most).Select(n => n.ToString()).ToList(), men - 1, i => men = i + 1, null, null, GroundWar.Count(men) + (most == 1 ? ", the most at your rank" : " of at most " + most + (most > GroundWar.BattalionsFor(rank) ? ", a division's" : ", the most at your rank")));
            if (way != GroundWar.Road && way != GroundWar.Rail) arms = 0;
            var o = Ask(sim, start, goal, side, at);
            v.AddHeading("WHAT TO EXPECT");
            if (o.No != null) Say(o.No);
            else
            {
                foreach (string line in Outlook(t, start, goal, side, o, at)) Item(v, line);
                v.AddChoice(new PageChoice { Label = "", Form = true }.Button("Send them", () =>
                {
                    string refused = null; t.Change(() => refused = sim.Order(start, goal, side, way, men, arms, zone, true, at)); asked = null;
                    if (refused != null) PageOrders.Say(refused); else PageOrders.Done(Cap(GroundWar.Count(men)) + " of " + start.Name + (men == 1 ? " has" : " have") + " orders for " + goal.Name + ".");
                    v.Changed();
                }, true).Button("Cancel", () => { PageOrders.Show(null); v.Changed(); }));
            }
        }
        v.AddHeading("MORE CHOICES", "kind of place" + (goal == null ? "" : way == GroundWar.Drop ? ", where to drop" : way == GroundWar.Lift ? "" : ", kind of troops"), true);
        Pick(v, "Looking for", SortWords, Array.IndexOf(Sorts, sort), i => { sort = Sorts[i]; to = null; });
        if (goal == null) return;
        if (way == GroundWar.Road || way == GroundWar.Rail) Pick(v, "With", GroundWar.ArmsWords, arms, i => arms = i);
        if (way == GroundWar.Drop) Pick(v, "Drop them", GroundWar.DropWords, zone, i => zone = i);
        // On the campaign's own map it can be struck from the air and the sea, or landed at.
        if (goal.Kind == "fuel" || sim.Holder(goal) != enemy || goal.Base || war.Founded.Contains(goal.Id)) return;
        if (t.Marked(enemy) >= MostMarked) Say(MostMarked + " such places are on the campaign map already.");
        else Do(v, "On the map", "Put it on the map", "Aircraft can strike it then, and ships land troops there.", () => { t.Change(() => t.Mark(goal, enemy)); return goal.Name + " is on the campaign map now, as a base of the enemy's."; }, false);
    }

    // Why nobody can be sent that way from there; null where it leads somewhere.
    private static string No(WorldGround.Theatre t, Place start, string side, DateTime at, string w)
    {
        bool air = w == GroundWar.Drop || w == GroundWar.Lift;
        if (air && !GroundSim.Transports(start)) return "No transport aircraft can use this base.";
        string was = way, kind = sort;
        try
        {
            way = w; sort = "any";
            if (w != GroundWar.Lift && t.EnemyKm(start, side) >= Reach(w, t.Sim, start, side) && !(chosen != null && chosen.Id == to)) return Far(t, start, side, w);
            return Goals(t, start, side, at).Count > 0 || chosen != null && chosen.Id == to && w == was ? null : Far(t, start, side, w);
        }
        finally { way = was; sort = kind; }
    }
    private static string Far(WorldGround.Theatre t, Place start, string side, string w) => w == GroundWar.Lift ? "No other runway of ours lies in the reach of the transports." : w == GroundWar.Road ? "No road goes from there to a place of the enemy's within two days." :
        w == GroundWar.Rail ? "No railway brings them near a place of the enemy's." : "No place of the enemy's lies within " + Reach(w, t.Sim, start, side).ToString("#,0") + " km of there.";

    private static void Bridges(WorldGround.Theatre t, string side, DateTime at, CampaignCosts.CostView v)
    {
        var sim = t.Sim; var war = t.War;
        var marked = war.Targets.Where(x => x.Value == side).Select(x => x.Key).ToList();
        var worth = Crossings(sim, side, at);
        if (asBridge >= 0 && sim.Span(asBridge) is GroundRoads.Bridge clicked && !worth.Any(c => c.Key == asBridge)) worth = worth.Prepend(new GroundSim.Crossing { Key = asBridge, Span = clicked, Why = "picked on the map", Ours = sim.SideAt(asBridge) == side }).ToList();
        if (worth.Count == 0) v.AddDetail(CostLineKind.Body, "No bridge is known that the enemy needs now. Any other can be picked on the road map: zoom in and click on it.");
        else
        {
            int i = Math.Max(0, worth.FindIndex(x => x.Key == bridge)); var c = worth[i]; bridge = c.Key; string called = BridgeSite.Called(c.Span, GroundSim.OfRail(c.Key));
            Pick(v, "Bridge", worth.Select(x => BridgeSite.Called(x.Span, GroundSim.OfRail(x.Key))).ToList(), i, n => bridge = worth[n].Key, worth.Select(x => x.Ours ? "on our ground" : "on the enemy's ground").ToList(), null, null, true);
            Item(v, "Why | " + c.Why);
            double wait = war.WaitNow(c.Key, c.Span.Wide, at);
            Item(v, wait > 0 ? "It is down already, until about " + GroundWar.Day(war.Down[c.Key].Until) + " | a column loses " + Math.Round(wait) + " hours" : "If it goes down | every column loses about " + GroundWar.WaitAt(c.Span.Wide).ToString("0") + " hours there, ours too | repaired in about " + GroundWar.RepairFor(c.Span.Wide, 1).ToString("0") + " days");
            if (c.Ours) { if (wait <= 0) Do(v, "", "Our engineers blow it up", "At once, and there is no way back.", () => { t.Change(() => sim.Break(c.Key, 1, side, at)); return called + " has been blown up."; }, false); }
            else if (marked.Contains(c.Key)) Do(v, "Your target", "No longer a target", null, () => { t.Change(() => war.Targets.RemoveAll(x => x.Key == c.Key && x.Value == side)); return called + " is no target any more."; }, false);
            else if (marked.Count >= GroundWar.MostTargets) v.AddDetail(CostLineKind.Body, GroundWar.MostTargets + " bridges are your targets already.");
            else Do(v, "", "Make it a target", "It comes into the strike menus of your ships and aircraft.", () => { t.Change(() => war.Targets.Add(new KeyValuePair<int, string>(c.Key, side))); return called + " is in the strike menus now: right-click a group or a flight in reach of it, Strike."; });
        }
        if (marked.Count > 0) Section(v, "YOUR TARGETS", marked.Count.ToString());
        foreach (int key in marked)
            if (sim.Span(key) is GroundRoads.Bridge s) Item(v, BridgeSite.Called(s, GroundSim.OfRail(key)) + " | takes " + GroundWar.BreakWeight(s.Wide).ToString("0") + " of warhead weight");
        var down = war.Down.Where(d => d.Value.Until > at).OrderBy(d => d.Value.Until).ToList();
        if (down.Count > 0) Section(v, "BRIDGES THAT ARE DOWN", down.Count.ToString());
        foreach (var d in down.Take(12))
        {
            var net = d.Value.Rail ? WorldGround.Rails : WorldGround.Roads; var s = net.Spans[d.Key - (d.Value.Rail ? GroundWar.RailBridges : 0)];
            Item(v, (d.Value.Rail ? "Railway, " : "Road, ") + s.Name + " | costs " + Math.Round(war.WaitNow(d.Key, s.Wide, at)) + " hours | whole again about " + d.Value.Until.ToString("d MMM", System.Globalization.CultureInfo.InvariantCulture));
        }
        v.AddDetail(CostLineKind.Time, "A bridge that is hit never stops a column: it finds another way, or waits for a ferry or a pontoon.");
    }

    // ---- Forces, Situation and Campaign ----------------------------------------------------

    private static void Forces(object sim0, object state, string side, CampaignCosts.CostView v) => With(sim0, state, t =>
    {
        var sim = t.Sim; var war = t.War; DateTime at = Dcm.Time(t.State);
        var held = war.Places.Where(h => h.Side == side).ToList();
        if (held.Count > 0) { int thin = held.Count(h => h.Supply < GroundWar.Short); Section(v, "PLACES WE HAVE TAKEN", held.Count + (thin > 0 ? ", " + thin + " short of supplies" : ""), true); }
        foreach (var h in held.OrderBy(h => h.Supply))
        {
            var p = sim.At(h.Place); if (p == null) continue;
            Item(v, p.Name + " | " + h.Troops.ToString("0.0") + (h.Troops < 1.05 && h.Troops > 0.95 ? " battalion" : " battalions") + ", " + GroundWar.SupplyWord(h.Supply) + " (" + Math.Round(h.Supply * 100) + " %) | " + h.How);
        }
        var others = war.Missions.Where(m => m.Side == side && !m.Own).ToList();
        if (others.Count > 0) Section(v, "TROOPS OTHER COMMANDERS HAVE SENT", others.Count.ToString(), true);
        foreach (var m in others) { Item(v, Head(sim, m)); Item(v, Where(sim, m, at)); }
        var armies = t.Armies().Where(a => a.Side == side).OrderBy(a => a.Stock.Days).ToList();
        if (armies.Count > 0) Section(v, "SUPPLIES OF OUR ARMIES", armies.Count(a => a.Stock.Spent) is int spent && spent > 0 ? spent + " used up" : null, true);
        foreach (var a in armies.Take(12)) Item(v, a.Name + " | " + (a.Stock.Days < 1 ? "used up" : "for " + a.Stock.Days.ToString("0") + (Math.Round(a.Stock.Days) == 1 ? " day" : " days")) + (a.Stock.Spent ? " | no attack until more has come" : a.Stock.Use > Pace.QuietUse + 0.5 ? " | attacking" : " | holding") + (a.Stock.Wait >= 1 ? " | bridges down behind it: " + Math.Round(100 * Pace.Crossing(a.Stock.Wait)) + " % comes through" : ""));
        if (armies.Count > 0) v.AddDetail(CostLineKind.Time, "An attack uses up several days' supplies in one. What comes forward gets less the farther an army has gone from its own ground.");
    });

    private static void Situation(object sim0, object state, string side, CampaignCosts.CostView v) => With(sim0, state, t =>
    {
        var sim = t.Sim; string enemy = GroundSim.Other(side);
        var seen = t.War.Missions.Where(m => m.Side == enemy && m.Seen).ToList();
        if (seen.Count > 0) Section(v, "ENEMY TROOPS SEEN", seen.Count.ToString());
        foreach (var m in seen) Item(v, Cap(GroundWar.Count(m.Battalions)) + " | probably for " + (sim.At(m.To)?.Name ?? "one of our places") + " | " + GroundRoads.Km(m.Lat, m.Lon, sim.At(m.To).Lat, sim.At(m.To).Lon).ToString("0") + " km away when last seen");
        if (t.War.Ended.Count > 0) Section(v, "WHAT HAS HAPPENED ON LAND", null, true);
        foreach (string line in t.War.Ended) Item(v, line);
    });

    // Of the war's rules (WorldRules.cs).
    private static void Rules(object sim, object state, string side, CampaignCosts.CostView v) => With(sim, state, t =>
    {
        var war = t.War; DateTime at = Dcm.Time(t.State);
        WorldRules.Row(v, state, "The enemy sends troops", GroundWar.Paces, war.Enemy, n => t.Change(() => { war.Enemy = n; if (war.NextEnemy < at) war.NextEnemy = at.AddDays(1); }));
        WorldRules.Row(v, state, "Our other commanders send", GroundWar.Paces, war.Allies, n => t.Change(() => { war.Allies = n; if (war.NextAllies < at) war.NextAllies = at.AddDays(1); }));
    });

    private static void Habits(object sim, object state, string side, CampaignCosts.CostView v) => With(sim, state, t =>
    {
        void Set(string label, IList<string> words, int value, Action<int> set) => v.AddChoice(new PageChoice { Label = label, Value = words[value], Names = words, Now = value, Set = n => { t.Change(() => set(n)); v.Changed(); } });
        if (WorldAttack.Running) Set("Battles for a place are fought by", GroundWar.Asks, t.War.Ask, n => t.War.Ask = n);
        Set("Roads on the campaign map", GroundWar.Maps, t.War.Map, n => t.War.Map = n);
    });

    // The page opens where a division has landed, or else on his own base or the airfield beside it: by road, or dropped
    // from the air where no road goes to the enemy.
    private static void Home(WorldGround.Theatre t, string side, DateTime at, List<Place> bases)
    {
        var his = bases.Where(t.His).ToList(); if (his.Count > 3) his.Clear(); else if (his.Count == 0) his = bases.Take(1).ToList(); // a theatre commander's are all of them; a captain's is the one his ships are at
        var home = bases.Where(b => t.Sim.Ready(b, at) >= 1 && (t.Sim.OfDivisions(b) >= 1 || his.Any(h => h.Km(b) <= GroundWar.PortKm))).OrderByDescending(b => t.Sim.OfDivisions(b) >= 1).ThenBy(b => bases.IndexOf(b)).Take(8).ToList();
        foreach (string w in new[] { GroundWar.Road, GroundWar.Drop })
            foreach (var b in home.Where(b => w == GroundWar.Road || GroundSim.Transports(b)))
            {
                way = w; if (Goals(t, b, side, at).Count > 0) { from = b.Id; to = null; return; }
            }
        way = GroundWar.Road; from = null;
    }

    // The divisions he has ordered, and where each of them goes.
    private static void Divisions(WorldGround.Theatre t, int rank, CampaignCosts.CostView v)
    {
        var all = WorldDivisions.Of(t); var ashore = t.War.Ashore.Where(l => l.Side == t.Player && l.Battalions >= 0.5).ToList();
        var free = all.Where(d => !d.Fixed).ToList();
        if (free.Count > 0)
        {
            int i = Math.Max(0, free.FindIndex(d => d.Key == division)); var now = free[i]; division = now.Key;
            Pick(v, "Division", free.Select(d => Cap(d.Name)).ToList(), i, n => { division = free[n].Key; port = null; }, free.Select(d => d.Where).ToList(), null, null, true);
            var goals = WorldDivisions.Goals(t, SpaceWar.ReachNm(rank)).Where(g => g.Id != now.Goal).ToList();
            if (goals.Count == 0) v.AddDetail(CostLineKind.Body, "We hold no other port it could go to.");
            else
            {
                int g = Math.Max(0, goals.FindIndex(x => x.Id == port)); var goal = goals[g]; port = goal.Id;
                Pick(v, "Send it to", goals.Select(x => x.Name).ToList(), g, n => port = goals[n].Id, null, null, null, true);
                string means = WorldDivisions.Means(t, now, goal.Id, goal.Front);
                if (means == null) v.AddDetail(CostLineKind.Body, "No way by sea goes there from where it is.");
                else
                {
                    Item(v, means);
                    Do(v, "", "Send it there", null, () => { string no = null; t.Change(() => no = WorldDivisions.Send(t, now, goal.Id)); port = null; return no ?? "The " + now.Name + " goes to " + goal.Name + "."; });
                }
            }
        }
        Section(v, "ALL YOUR DIVISIONS", (all.Count + ashore.Count).ToString());
        foreach (var d in all.Take(MostDivisions)) Item(v, Cap(d.Name) + " | " + d.Where);
        foreach (var l in ashore) Item(v, "Landed at " + (t.Sim.At(l.Place)?.Name ?? "one of our ports") + " | " + GroundWar.Count(l.Battalions) + " ready for missions | pick it under From" + (WorldDivisions.Airfield(t, l.Place) is Place field && field.Id != l.Place ? ", or " + field.Name : ""));
    }
    private const int MostDivisions = 12;

    // The straits and canals near the bases in his reach: who listens there, and where to go to have it.
    private static void Waters(WorldGround.Theatre t, string side, DateTime at, List<Place> bases, CampaignCosts.CostView v)
    {
        var sim = t.Sim; if (bases.Count == 0) return;
        var near = sim.Gates.Select(x => (g: x, km: bases.Min(b => x.Km(b.Lat, b.Lon)))).OrderBy(x => x.km).Where((x, n) => x.km < GroundWar.AirReachKm || n == 0 || x.g.Id == water).Take(MostWaters).ToList();
        int i = Math.Max(0, near.FindIndex(x => x.g.Id == water)); var g = near[i].g; water = g.Id;
        Pick(v, "Water", near.Select(x => x.g.Name).ToList(), i, n => water = near[n].g.Id, near.Select(x => x.km.ToString("#,0") + " km from a base of ours").ToList(), null, null, true);
        string enemy = GroundSim.Other(side); var ours = sim.Post(g, side); var theirs = sim.Post(g, enemy); var shore = sim.Shore(g);
        if (g.Canal)
        {
            bool us = sim.Shut(g, side), them = sim.Shut(g, enemy);
            Item(v, "Transports | " + (us && them ? "closed to both sides" : us ? "closed to ours: they take the way " + g.Round : them ? "closed to the enemy's: they take the way " + g.Round : "open to both sides"));
        }
        Item(v, "Listening posts | " + (ours == null && theirs == null ? "nobody's" : string.Join(" | ", new[] { ours == null ? null : "ours at " + ours.Name, theirs == null ? null : "the enemy's at " + theirs.Name }.Where(x => x != null))) + " | hears submarines up to " + g.HearNm.ToString("0") + " nm away");
        if (theirs != null) Item(v, "Our submarines | may be heard there every few hours");
        var goal = shore.Where(p => sim.Holder(p) == enemy || sim.Neutral(p)).OrderBy(p => bases.Where(b => sim.Ready(b, at) >= 1).Select(b => b.Km(p)).DefaultIfEmpty(9999).Min()).FirstOrDefault();
        if (goal == null) { Item(v, "Its shore | ours on both sides"); return; }
        Item(v, "Nearest place to take | " + goal.Name + ", " + goal.What + (sim.Neutral(goal) ? " | in " + GroundSim.Country(goal) + ", which is not in the war" : ""));
        Do(v, "", "Plan to take it", null, () => { Open(goal); return null; });
    }
    private const int MostWaters = 24;

    // Worked out anew every three hours, or when something has changed.
    private static string looked; private static List<GroundSim.Crossing> crossings;
    private static List<GroundSim.Crossing> Crossings(GroundSim sim, string side, DateTime at)
    {
        string key = string.Join("|", side, at.Ticks / TimeSpan.TicksPerHour / 3, sim.War.Made, sim.War.Missions.Count(m => m.Seen), sim.War.Places.Count, sim.War.Down.Count, sim.Arteries.Count, sim.World.Seed);
        if (key != looked) { crossings = sim.Crossings(side, at, MostBridges); looked = key; }
        return crossings;
    }

    private static string Ready(GroundSim sim, Place b, DateTime at) { int n = (int)Math.Floor(sim.Ready(b, at)); int of = (int)Math.Floor(sim.OfDivisions(b) + 1e-6); return n == 0 ? "nobody" : GroundWar.Count(n) + (of > 0 ? ", " + of + " of a division," : ""); }
    private static string Cap(string s) => char.ToUpperInvariant(s[0]) + s.Substring(1);
    private static string Land(Place b) { string land = GroundSim.Country(b); return land.Length == 0 ? "Other" : Cap(land); }
    private static double Reach(string way, GroundSim sim = null, Place from = null, string side = null) => // kilometres
         way == GroundWar.Drop || way == GroundWar.Lift ? sim == null ? GroundWar.AirReachKm : sim.Flyers(from, side).Km : way == GroundWar.Rail ? 1500 : 700;

    // The nearest places that fit: by road in hours, otherwise as the crow flies. Troops flown in go where the runway is ours.
    private static readonly Dictionary<string, List<(Place Place, double Far, string Words)>> listed = new Dictionary<string, List<(Place, double, string)>>();
    private static List<(Place Place, double Far, string Words)> Goals(WorldGround.Theatre t, Place start, string side, DateTime at)
    {
        string key = string.Join("|", start.Id, way, sort, way == GroundWar.Road ? arms : 0, at.Ticks / TimeSpan.TicksPerHour / 6, t.War.Made, t.War.Places.Count, t.War.Down.Count, t.War.Founded.Count, t.Sim.World.Seed);
        if (listed.TryGetValue(key, out var goalsNow)) return goalsNow;
        if (listed.Count >= 64) listed.Clear();
        string enemy = GroundSim.Other(side);
        bool Fits(Place p)
        {
            if (p.Kind == "base") return false;
            if (sort == "neutral") return way != GroundWar.Lift && t.Sim.Neutral(p);
            if (sort == "key") { if (t.Sim.Key(p) <= 1) return false; if (way != GroundWar.Lift && t.Sim.Neutral(p)) return true; }
            else if ( sort != "any" && (sort == "base" ? !p.Base : p.Base || p.Kind != sort)) return false;
            string h = t.Sim.Holder(p); return way == GroundWar.Lift ? h == side && (p.Base || t.War.At(p.Id) != null) : h == enemy || h == side && t.War.At(p.Id) != null;
        }
        if (way == GroundWar.Road) return listed[key] = t.Sim.Within(start, side, arms, RoadHours, at, Fits).Take(MostPlaces).Select(g => (g.Place, g.Hours, Hours(g.Hours) + " by road")).ToList();
        double reach = Reach(way, t.Sim, start, side), lat = reach / 110;
        return listed[key] = WorldGround.Places.Concat(t.Bases).Where(p => p.Id != start.Id && Math.Abs(p.Lat - start.Lat) < lat).Select(p => (p, km: start.Km(p))).Where(x => x.km < reach).OrderBy(x => x.km).Where(x => Fits(x.p)).Take(MostPlaces).Select(x => (x.p, x.km, x.km.ToString("#,0") + " km")).ToList();
    }
    private const double RoadHours = 48;

    private static GroundSim.Outlook Ask(GroundSim sim, Place start, Place goal, string side, DateTime at)
    {
        string key = string.Join("|", start.Id, goal.Id, way, men, arms, zone, at.Date.AddHours(at.Hour).Ticks, sim.War.Made, sim.War.Down.Count);
        if (key != asked) { answer = sim.Look(start, goal, side, way, men, arms, zone, at); asked = key; }
        return answer;
    }

    private static string Hours(double h) => h < 36 ? Math.Round(h).ToString("0") + " hours" : (h / 24).ToString("0.0") + " days";

    private static IEnumerable<string> Outlook(WorldGround.Theatre t, Place start, Place goal, string side, GroundSim.Outlook o, DateTime at)
    {
        string there = MissileSite.At(at.AddHours(o.Whole));
        if (way == GroundWar.Road) yield return "The way | " + o.Km.ToString("#,0") + " km by road | " + Hours(o.Muster) + " to get ready, " + Hours(o.Hours) + " on the way | there " + there;
        else if (way == GroundWar.Rail) yield return "The way | " + o.RailKm.ToString("#,0") + " km by rail to " + o.Via.Name + ", " + o.Km.ToString("#,0") + " km by road | there " + there;
        else yield return "The way | " + o.Km.ToString("#,0") + " km by air in " + t.Sim.Flyers(start, side).Name + (o.OffRoad > 0 ? ", " + o.OffRoad.ToString("0") + " km on foot" : "") + " | " + Hours(o.Muster) + " to get ready | there " + there;
        if (o.Down.Count > 0) yield return "Bridges down on the way | " + string.Join("; ", o.Down.Take(3)) + (o.Down.Count > 3 ? " and " + (o.Down.Count - 3) + " more" : "");
        if (way == GroundWar.Drop || way == GroundWar.Lift) yield return "Danger in the air | " + GroundWar.RiskWord(o.Risk);
        if (t.Sim.Holder(goal) != side)
        {
            yield return "Who holds it | " + (o.Garrison < 0.4 ? "a guard" : o.Garrison < 0.75 ? "about half a battalion" : "about " + GroundWar.Count(o.Garrison)) + " | our chances are " + GroundWar.OddsWord(o.Odds);
            if (t.Sim.Neutral(goal)) yield return GroundSim.Country(goal) + " is not in the war | going in costs " + -CampaignScore.Invasion + " points and goodwill in every neutral country, and it goes over to the enemy";
            else if (!goal.Base && t.Sim.Host(goal.Nation, goal.Lat, goal.Lon) is Place host) yield return GroundSim.Country(goal) + " has let the enemy in | his base is " + host.Name + ", so going in costs nothing";
            yield return "What it gives | " + Gives(goal);
            foreach (string more in Extra(t, goal, side)) yield return more;
            yield return "Supplies once we have it | " + (o.Share >= 0.9 ? "all it needs" : o.Share >= 0.6 ? "most of what it needs" : o.Share >= GroundWar.Short ? "half of what it needs" : "next to nothing: they have to be joined within a few days");
        }
    }

    // What holding it does beside that: waters, satellites, and a runway where there is no other.
    private static IEnumerable<string> Extra(WorldGround.Theatre t, Place p, string side)
    {
        foreach (var g in t.Sim.GatesAt(p).Take(3))
            yield return g.Name + " | " + (g.Canal ? "closed to the enemy's transports: they take the way " + g.Round : "a listening post of ours hears submarines up to " + g.HearNm.ToString("0") + " nm away");
        if (t.StationAt(p) is GroundStation s && t.SideOf(s.Nation) == GroundSim.Other(side)) yield return s.Name + " | silent for the enemy as long as we hold the place";
        if (!p.Airfield) yield break;
        double next = t.Bases.Where(b => b.Kind == "AirBase" && b.Id != p.Id && t.HolderOf(b) == side).Select(b => b.Km(p)).DefaultIfEmpty(9999).Min();
        if (next > 800) yield return "Our next air base | " + next.ToString("#,0") + " km away: aircraft from here reach where ours do not today";
    }

    private static string Gives(Place p) => p.Kind == "fuel" ? WorldGround.FuelPoints + " credits a day, no longer the enemy's; your troops take it on the map, without a battle to play" : p.Base ? "a base of the enemy's, with all that stands there" :
        p.Kind == "airfield" ? "a runway of " + p.Runway.ToString("#,0") + " m, room for " + WorldGround.Capacity(p.Runway) + " aircraft" : "a port for our ships and convoys";

    private static string Head(GroundSim sim, GroundWar.Mission m) => Cap(GroundWar.Count(m.Battalions)) + (m.Arms == 1 ? ", tanks and infantry" : "") + " | " + (sim.At(m.From)?.Name ?? "") + " to " + (sim.At(m.To)?.Name ?? "") + (m.Own ? "" : " | ordered by others");

    private static string Where(GroundSim sim, GroundWar.Mission m, DateTime at)
    {
        string what;
        switch (m.Phase)
        {
            case GroundWar.Phase.Muster: what = "Getting ready, off on " + MissileSite.At(m.Leaves); break;
            case GroundWar.Phase.Flying: what = "In the air, there in about " + Math.Max(1, Math.Round(m.HoursLeft)) + (Math.Round(m.HoursLeft) <= 1 ? " hour" : " hours"); break;
            case GroundWar.Phase.Riding: what = "On the train to " + (sim.At(m.Via)?.Name ?? "the railhead") + ", " + m.KmLeft.ToString("#,0") + " km to go"; break;
            case GroundWar.Phase.Arrived: case GroundWar.Phase.Fighting: what = "Before " + (sim.At(m.To)?.Name ?? "the place") + ": the attack begins"; break;
            default: what = (m.Way == GroundWar.Drop ? "On foot, " : "On the road, ") + m.KmLeft.ToString("#,0") + " km to go, there about " + MissileSite.At(at.AddHours(m.Way == GroundWar.Drop ? m.HoursLeft : GroundWar.WithHalts(m.HoursLeft, m.Driven))); break;
        }
        if (m.Turned > 0) what = "Held up: the enemy's army stands across every road";
        else if (m.Wait >= 1 && m.Phase == GroundWar.Phase.Moving) what += m.Wait <= GroundWar.RestHours && m.Driven < 0.01 ? " | halted for " + Math.Round(m.Wait) + " hours" : " | waits " + Math.Round(m.Wait) + " hours at a bridge";
        return what + (m.Strength < m.Battalions * 0.97 ? " | " + Math.Round(100 * m.Strength / m.Battalions) + " % of their strength left" : "") + (m.Seen ? " | the enemy has seen them" : "");
    }
}
