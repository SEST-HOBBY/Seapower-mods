using System;
using System.Collections.Generic;
using System.Linq;
using Sest.RuntimeFixes;

namespace Mno.Ground;

// F11, Ground: troops on the way, orders for new ones, the places that are
// held, the armies' supplies, the roads that are hit and the settings. Its
// rows are the same as on the other pages (SpacePage.cs); WorldGround.cs
// carries the orders out.
internal static class GroundPage
{
    private static object of;             // the campaign the choices below belong to
    private static string from, to, way, sort, said;
    private static int men, arms, zone;
    private static string asked; private static GroundSim.Outlook answer;

    private static readonly string[] Ways = { GroundWar.Road, GroundWar.Rail, GroundWar.Drop, GroundWar.Lift };
    private static readonly string[] WayWords = { "by road", "by rail, then by road", "dropped from the air", "flown in" };
    private static readonly string[] Sorts = { "any", "key", "airfield", "port", "fuel", "base", "neutral" };
    private static readonly string[] SortWords = { "any", "straits, canals, satellite stations", "airfields", "ports", "fuel", "bases of the campaign", "countries not in the war" };
    internal const int MostPlaces = 40, MostMarked = 12, MostBridges = 24;

    internal static void Add() => WorldOperations.Add(new WorldOperations.Page { Name = "Ground", Signature = Signature, Draw = Page });

    // From the map: the page with that place as the goal, from the nearest base that has troops and a way there.
    private static Place wanted, chosen;
    private static string water;
    private static string division, port; // the division that is looked at, and where it would go
    private static int bridge = -1, asBridge = -1; // the bridge that is looked at, and one clicked on the map
    internal static void Open(int key) { bridge = asBridge = key; said = null; WorldOperations.Open("Ground"); }
    internal static void Open(Gate at) { water = at.Id; said = null; WorldOperations.Open("Ground"); }
    internal static void Open(Place goal) { if (goal != null) { wanted = goal; said = null; } WorldOperations.Open("Ground"); }
    internal static string Line(GroundSim sim, GroundWar.Mission m, DateTime at) => Head(sim, m).Replace(" | ", ": ") + "\n" + Where(sim, m, at).Replace(" | ", ", ");

    private static void Here(object state)
    {
        if (ReferenceEquals(of, state)) return;
        of = state; from = to = said = asked = water = division = port = null; if (bridge != asBridge) bridge = asBridge = -1; way = GroundWar.Road; sort = "any"; men = 1; arms = 0; zone = 1;
    }

    private static string Signature(object state)
    {
        if (!WorldGround.Running || state == null || !(Dcm.Record(state)?.War is GroundWar w)) return "";
        Here(state); DateTime at = Dcm.Time(state);
        return string.Join("|", at.Date.AddHours(at.Hour).Ticks, w.Made, w.Missions.Count, w.Missions.Sum(m => (int)m.Phase), w.Places.Count, w.Down.Count, w.Founded.Count, w.Enemy, w.Allies, w.Map, from, to, way, sort, men, arms, zone, bridge, water, w.Entered.Count, w.Targets.Count, w.Ashore.Sum(l => l.Battalions), w.Divisions.Count, division, port, said);
    }

    private static void Page(CampaignCosts.CostView v, object sim, object state, string side, Action changed)
    {
        v.Notes[0] = "Roads and railways: Natural Earth. Airfields: OurAirports. Both are in the public domain.";
        v.Notes[1] = "Troops of a base come back slowly: one battalion in " + GroundWar.RefillDays.ToString("0") + " days.";
        string why = WorldGround.Running ? "Ground missions belong to Global Command Operations." : "Ground missions are switched off, or could not be read.";
        WorldGround.Theatre t = null;
        try { if (sim != null && WorldGround.Running) t = WorldGround.Of(sim); if (t != null) { Here(state); Draw(t, side, v.AddCard, v.AddDetail, v.AddChoice, changed); return; } }
        catch (Exception ex) { WorldGround.Stop(ex); why = "The ground missions have stopped. The log says why."; }
        v.AddDetail(CostLineKind.Body, why);
    }

    // The page as lines, and what its arrows do: for the tests that have no window.
    internal static List<(string Text, Action<int> Arrow)> Rows(object sim, string side)
    {
        var rows = new List<(string, Action<int>)>(); var t = WorldGround.Of(sim); Here(t.State);
        Draw(t, side, (name, value, note, tone) => rows.Add(("[" + name + ": " + value + ", " + note + "]", null)), (kind, text) => rows.Add(((kind == CostLineKind.Section ? "== " : "   ") + text, null)), (label, value, arrow) => rows.Add((" > " + label + ": " + value, arrow)), () => { });
        return rows;
    }

    private static T Step<T>(IList<T> all, T now, int step)
    {
        int at = all.IndexOf(now);
        return at < 0 ? all[0] : all[((at + step) % all.Count + all.Count) % all.Count];
    }

    internal static void Draw(WorldGround.Theatre t, string side, Action<string, string, string, int> card, Action<CostLineKind, string> detail, Action<string, string, Action<int>> choose, Action changed)
    {
        var sim = t.Sim; var war = t.War; DateTime at = Dcm.Time(t.State); int rank = WorldGround.Rank(t.State); string enemy = GroundSim.Other(side);
        void Section(string text) => detail(CostLineKind.Section, text);
        void Item(string text) => detail(CostLineKind.Item, text);
        void Pick(string label, string value, Action<int> change) => choose(label, value, step => { said = moved = null; change(step); changed(); });
        void Do(string label, string idle, Func<string> order) => choose(label, idle, step => { said = step < 0 ? null : order(); asked = null; changed(); });

        var bases = t.Within(side, SpaceWar.ReachNm(rank));
        var ours = war.Missions.Where(m => m.Side == side).OrderByDescending(m => m.Own).ToList(); var held = war.Places.Where(h => h.Side == side).ToList();
        int ready = (int)bases.Sum(b => Math.Floor(sim.Ready(b, at)));
        card("Troops ready", ready == 0 ? "None" : ready.ToString(), ready == 0 ? "at the bases in your reach" : (ready == 1 ? "battalion" : "battalions") + " at " + bases.Count + (bases.Count == 1 ? " base" : " bases") + " in your reach", 0);
        card("On the way", ours.Count == 0 ? "None" : ours.Count.ToString(), ours.Count(m => m.Own) + " on your orders, " + ours.Count(m => !m.Own) + " on others'", 1);
        card("Places taken", held.Count == 0 ? "None" : held.Count.ToString(), held.Count(h => h.Supply < GroundWar.Short) is int thin && thin > 0 ? thin + " short of supplies" : war.Places.Count(h => h.Side == enemy) + " taken by the enemy", 2);
        // The line is always there, so that an answer never pushes the row just clicked from under the mouse.
        detail(CostLineKind.Amount, said ?? "The arrows change a line. An order is given with its right arrow.");

        if (ours.Count > 0) Section("OUR TROOPS ON THE WAY");
        foreach (var m in ours)
        {
            Item(Head(sim, m)); Item(Where(sim, m, at));
            if (m.Own && m.Phase != GroundWar.Phase.Arrived && m.Phase != GroundWar.Phase.Flying && m.Way != GroundWar.Drop || m.Own && m.Phase == GroundWar.Phase.Muster)
                Do("Call them back", "right arrow: they turn round and go home", () => { t.Change(() => sim.Recall(m, at)); return Head(sim, m) + ": called back."; });
        }

        Divisions(t, rank, Section, Item, Pick, Do, detail);

        Section("SEND TROOPS");
        int most = GroundWar.BattalionsFor(rank), mine = ours.Count(m => m.Own);
        if (bases.Count == 0) detail(CostLineKind.Time, "No base of ours is in the reach of your command.");
        else if (mine >= GroundWar.MissionsFor(rank)) detail(CostLineKind.Time, "At your rank " + (mine == 1 ? "one force goes" : mine + " forces go") + " at a time. The next can go when " + (mine == 1 ? "it has" : "one of them has") + " arrived.");
        else
        {
            if (wanted != null)
            {
                // By road from the nearest base that one goes from, otherwise by parachute from the nearest with a runway.
                var can = bases.Where(b => sim.Ready(b, at) >= 1).OrderBy(b => b.Km(wanted)).ToList();
                var first = can.Take(4).Where(b => b.Km(wanted) < Reach(GroundWar.Road)).FirstOrDefault(b => sim.Look(b, wanted, side, GroundWar.Road, 1, 0, 0, at).No == null); var flying = can.FirstOrDefault(GroundSim.Transports);
                if (first != null) way = GroundWar.Road; else if (flying != null && flying.Km(wanted) < sim.Flyers(flying, side).Km) { first = flying; way = GroundWar.Drop; }
                if (first != null) { from = first.Id; to = wanted.Id; sort = "any"; }
                else said = can.Count == 0 ? "No base in the reach of your command has troops ready." : "No base in the reach of your command can send troops to " + wanted.Name + ".";
                chosen = wanted; wanted = null;
            }
            if (from == null) Home(t, side, at, bases);
            bool air = way == GroundWar.Drop || way == GroundWar.Lift;
            // Nobody in reach by road from here: the page opens on the air drop.
            if (from == null && way == GroundWar.Road && !bases.Any(b => t.EnemyKm(b, side) < Reach(way)) && bases.Any(b => GroundSim.Transports(b) && t.EnemyKm(b, side) < sim.Flyers(b, side).Km)) { way = GroundWar.Drop; air = true; }
            var near = bases.Where(b => t.EnemyKm(b, side) < Reach(way, sim, b, side) && (!air || GroundSim.Transports(b))).ToList(); // where there is somebody to go to
            if (near.Count > 0) bases = near;
            if (!bases.Any(b => b.Id == from))
            {
                var first = bases.Where(b => sim.Ready(b, at) >= 1).Take(10).Select(b => (b, goals: Goals(t, b, side, at))).Where(x => x.goals.Count > 0).OrderBy(x => x.goals[0].Far).FirstOrDefault().b;
                from = (first ?? bases[0]).Id; to = null;
            }
            else moved = null;
            var start = bases.First(b => b.Id == from);
            // A country at a time first: a theatre commander has close to two hundred bases.
            var lands = bases.Select(Land).Distinct().OrderBy(x => x, StringComparer.Ordinal).ToList();
            if (lands.Count > 1) Pick("Country", Land(start) + (bases.Count(b => Land(b) == Land(start)) is int many && many > 1 ? ", " + many + " bases" : ", one base") + " (" + lands.Count + " countries)", step =>
            {
                string land = Step(lands, Land(start), step); var there = bases.Where(b => Land(b) == land).ToList();
                from = (there.FirstOrDefault(b => sim.Ready(b, at) >= 1) ?? there[0]).Id; to = null;
            });
            Pick("From", start.Name + ", " + Ready(sim, start, at) + " ready" + (moved != null ? " (nobody to go to that way from " + moved + ")" : ""), step => { from = Step(bases.Where(b => Land(b) == Land(start)).Select(b => b.Id).ToList(), from, step); to = null; });
            // Where the new way leads nowhere from this base, the page goes to one where it does, and says so.
            Pick("How", WayWords[Array.IndexOf(Ways, way)], step => { way = Step(Ways, way, step); moved = start.Name; if (Goals(t, start, side, at).Count == 0) { from = ""; to = null; } });
            Pick("Looking for", SortWords[Array.IndexOf(Sorts, sort)], step => { sort = Step(Sorts, sort, step); to = null; });
            var goals = Goals(t, start, side, at);
            if (chosen != null && chosen.Id == to && !goals.Any(g => g.Place == chosen)) goals = goals.Prepend((chosen, start.Km(chosen), start.Km(chosen).ToString("#,0") + " km")).ToList();
            if (goals.Count == 0) detail(CostLineKind.Time, way == GroundWar.Lift ? "No other runway of ours lies in the reach of the transports." : way == GroundWar.Road ? "No road goes from there to such a place of the enemy's within two days. Another base, or another way?" : "No such place of the enemy's lies within " + Reach(way, sim, start, side).ToString("#,0") + " km of there.");
            if (goals.Count == 0 && way != GroundWar.Lift && sort == "any")
            {
                var front = t.Bases.Where(b => sim.Holder(b) == side && b.Id != start.Id && t.EnemyKm(b, side) < Reach(GroundWar.Road) && sim.Spot(b) != null).OrderBy(b => b.Km(start)).FirstOrDefault();
                if (front != null) detail(CostLineKind.Body, "Our nearest base with the enemy in reach by road is " + front.Name + ", " + front.Km(start).ToString("#,0") + " km from there.");
            }
            if (goals.Count > 0)
            {
                if (!goals.Any(g => g.Place.Id == to)) to = goals[0].Place.Id;
                var (goal, _, far) = goals.First(g => g.Place.Id == to);
                Pick("To", goal.Name + ", " + goal.What + ", " + far + (sim.Holder(goal) == side ? ", ours" : sim.Neutral(goal) ? ", " + GroundSim.Country(goal) + ", not in the war" : ""), step => to = Step(goals.Select(g => g.Place.Id).ToList(), to, step));
                most = sim.Most(start, rank); men = Math.Max(1, Math.Min(most, men));
                Pick("How many", GroundWar.Count(men) + (most == 1 ? ", the most at your rank" : " of at most " + most + (most > GroundWar.BattalionsFor(rank) ? ", a division's" : "")), step => men = (men - 1 + step + most) % most + 1);
                if (way == GroundWar.Road || way == GroundWar.Rail) Pick("With", GroundWar.ArmsWords[arms], step => arms = 1 - arms); else if (arms != 0) arms = 0;
                if (way == GroundWar.Drop) Pick("Drop them", GroundWar.DropWords[zone], step => zone = (zone + step + 3) % 3);
                var o = Ask(sim, start, goal, side, at);
                if (o.No != null) detail(CostLineKind.Time, o.No);
                else
                {
                    foreach (string line in Outlook(t, start, goal, side, o, at)) Item(line);
                    Do("Order", "right arrow to send them", () =>
                    {
                        string no = null; t.Change(() => no = sim.Order(start, goal, side, way, men, arms, zone, true, at));
                        return no ?? Cap(GroundWar.Count(men)) + " of " + start.Name + (men == 1 ? " has" : " have") + " orders for " + goal.Name + ".";
                    });
                }
                // On the campaign's own map it can be struck from the air and the sea, or landed at.
                if (goal.Kind != "fuel" && sim.Holder(goal) == enemy && !goal.Base && !war.Founded.Contains(goal.Id))
                {
                    if (t.Marked(enemy) >= MostMarked) detail(CostLineKind.Body, MostMarked + " such places are on the campaign map already.");
                    else Do("Put it on the map", "right arrow: aircraft can strike it and ships land troops there", () => { t.Change(() => t.Mark(goal, enemy)); return goal.Name + " is on the campaign map now, as a base of the enemy's."; });
                }
            }
        }

        if (held.Count > 0) Section("PLACES WE HAVE TAKEN");
        foreach (var h in held.OrderBy(h => h.Supply))
        {
            var p = sim.At(h.Place); if (p == null) continue;
            Item(p.Name + " | " + h.Troops.ToString("0.0") + (h.Troops < 1.05 && h.Troops > 0.95 ? " battalion" : " battalions") + ", " + GroundWar.SupplyWord(h.Supply) + " (" + Math.Round(h.Supply * 100) + " %) | " + h.How);
        }

        var seen = war.Missions.Where(m => m.Side == enemy && m.Seen).ToList();
        if (seen.Count > 0) Section("ENEMY TROOPS SEEN");
        foreach (var m in seen) Item(Cap(GroundWar.Count(m.Battalions)) + " | probably for " + (sim.At(m.To)?.Name ?? "one of our places") + " | " + GroundRoads.Km(m.Lat, m.Lon, sim.At(m.To).Lat, sim.At(m.To).Lon).ToString("0") + " km away when last seen");

        if (sim.Gates.Count > 0) Waters(t, side, at, bases, Section, Item, Pick, Do, detail);

        Section("BRIDGES TO STRIKE");
        var marked = war.Targets.Where(x => x.Value == side).Select(x => x.Key).ToList();
        foreach (int key in marked)
        {
            var s = sim.Span(key); if (s == null) continue;
            Item(BridgeSite.Called(s, GroundSim.OfRail(key)) + " | in the strike menus of your ships and aircraft in reach of it | takes " + GroundWar.BreakWeight(s.Wide).ToString("0") + " of warhead weight");
        }
        var worth = Crossings(sim, side, at);
        if (asBridge >= 0 && sim.Span(asBridge) is GroundRoads.Bridge clicked && !worth.Any(c => c.Key == asBridge)) worth = worth.Prepend(new GroundSim.Crossing { Key = asBridge, Span = clicked, Why = "picked on the map", Ours = sim.SideAt(asBridge) == side }).ToList();
        if (worth.Count == 0) detail(CostLineKind.Body, "No bridge is known that the enemy needs now. Any other can be picked on the road map: zoom in and click on it.");
        else
        {
            var c = worth.FirstOrDefault(x => x.Key == bridge) ?? worth[0]; bridge = c.Key; string called = BridgeSite.Called(c.Span, GroundSim.OfRail(c.Key));
            Pick("Bridge", called, step => bridge = Step(worth.Select(x => x.Key).ToList(), bridge, step));
            Item("Why | " + c.Why + " | " + (c.Ours ? "on our ground" : "on the enemy's ground"));
            double wait = war.WaitNow(c.Key, c.Span.Wide, at);
            Item(wait > 0 ? "It is down already, until about " + GroundWar.Day(war.Down[c.Key].Until) + " | a column loses " + Math.Round(wait) + " hours" : "If it goes down | every column loses about " + GroundWar.WaitAt(c.Span.Wide).ToString("0") + " hours there, ours too | repaired in about " + GroundWar.RepairFor(c.Span.Wide, 1).ToString("0") + " days");
            if (c.Ours) { if (wait <= 0) Do("Our engineers blow it up", "right arrow: at once, and there is no way back", () => { t.Change(() => sim.Break(c.Key, 1, side, at)); return called + " has been blown up."; }); }
            else if (marked.Contains(c.Key)) Do("Your target", "yes. Right arrow: no longer", () => { t.Change(() => war.Targets.RemoveAll(x => x.Key == c.Key && x.Value == side)); return called + " is no target any more."; });
            else if (marked.Count >= GroundWar.MostTargets) detail(CostLineKind.Body, GroundWar.MostTargets + " bridges are your targets already.");
            else Do("Make it a target", "right arrow: it comes into the strike menus", () => { t.Change(() => war.Targets.Add(new KeyValuePair<int, string>(c.Key, side))); return called + " is in the strike menus now: right-click a group or a flight in reach of it, Strike."; });
        }

        var down = war.Down.Where(d => d.Value.Until > at).OrderBy(d => d.Value.Until).ToList();
        if (down.Count > 0) Section("BRIDGES THAT ARE DOWN");
        foreach (var d in down.Take(12))
        {
            var net = d.Value.Rail ? WorldGround.Rails : WorldGround.Roads; var s = net.Spans[d.Key - (d.Value.Rail ? GroundWar.RailBridges : 0)];
            Item((d.Value.Rail ? "Railway, " : "Road, ") + s.Name + " | costs " + Math.Round(war.WaitNow(d.Key, s.Wide, at)) + " hours | whole again about " + d.Value.Until.ToString("d MMM", System.Globalization.CultureInfo.InvariantCulture));
        }

        var armies = t.Armies().Where(a => a.Side == side).OrderBy(a => a.Stock.Days).ToList();
        if (armies.Count > 0) Section("SUPPLIES OF OUR ARMIES");
        foreach (var a in armies.Take(12)) Item(a.Name + " | " + (a.Stock.Days < 1 ? "used up" : "for " + a.Stock.Days.ToString("0") + (Math.Round(a.Stock.Days) == 1 ? " day" : " days")) + (a.Stock.Spent ? " | no attack until more has come" : a.Stock.Use > Pace.QuietUse + 0.5 ? " | attacking" : " | holding") + (a.Stock.Wait >= 1 ? " | bridges down behind it: " + Math.Round(100 * Pace.Crossing(a.Stock.Wait)) + " % comes through" : ""));
        if (armies.Count > 0) detail(CostLineKind.Body, "An attack uses up several days' supplies in one. What comes forward gets less the farther an army has gone from its own ground.");

        Section("HOW THE GROUND WAR IS PLAYED");
        void Set(string label, string[] words, int value, Action<int> set) => Pick(label, words[value], step => t.Change(() => set((value + step + words.Length) % words.Length)));
        Set("The enemy sends troops", GroundWar.Paces, war.Enemy, n => { war.Enemy = n; if (war.NextEnemy < at) war.NextEnemy = at.AddDays(1); });
        Set("Our other commanders send", GroundWar.Paces, war.Allies, n => { war.Allies = n; if (war.NextAllies < at) war.NextAllies = at.AddDays(1); });
        if (WorldAttack.Running) Set("Battles for a place are fought by", GroundWar.Asks, war.Ask, n => war.Ask = n);
        Set("Roads on the campaign map", GroundWar.Maps, war.Map, n => war.Map = n);
        detail(CostLineKind.Body, "A bridge that is hit never stops a column: it finds another way, or waits for a ferry or a pontoon. An army that stands across a road does stop it. A place you take becomes a base of ours, and lives on what reaches it.");
        if (war.Ended.Count > 0) { Section("WHAT HAS HAPPENED"); foreach (string line in war.Ended) Item(line); }
    }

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
        way = GroundWar.Road;
    }

    // The divisions he has ordered, and where each of them goes.
    private static void Divisions(WorldGround.Theatre t, int rank, Action<string> section, Action<string> item, Action<string, string, Action<int>> pick, Action<string, string, Func<string>> order, Action<CostLineKind, string> detail)
    {
        var all = WorldDivisions.Of(t); var ashore = t.War.Ashore.Where(l => l.Side == t.Player && l.Battalions >= 0.5).ToList(); if (all.Count == 0 && ashore.Count == 0) return;
        section("YOUR DIVISIONS");
        foreach (var d in all.Take(MostDivisions)) item(Cap(d.Name) + " | " + d.Where);
        foreach (var l in ashore) item("Landed at " + (t.Sim.At(l.Place)?.Name ?? "one of our ports") + " | " + GroundWar.Count(l.Battalions) + " ready for missions | pick it under From" + (WorldDivisions.Airfield(t, l.Place) is Place field && field.Id != l.Place ? ", or " + field.Name : ""));
        var free = all.Where(d => !d.Fixed).ToList(); if (free.Count == 0) return;
        var now = free.FirstOrDefault(d => d.Key == division) ?? free[0]; division = now.Key;
        pick("Division", Cap(now.Name) + (free.Count > 1 ? ", " + (free.IndexOf(now) + 1) + " of " + free.Count : ""), step => { division = Step(free.Select(d => d.Key).ToList(), division, step); port = null; });
        var goals = WorldDivisions.Goals(t, SpaceWar.ReachNm(rank)).Where(g => g.Id != now.Goal).ToList();
        if (goals.Count == 0) { detail(CostLineKind.Time, "We hold no other port it could go to."); return; }
        if (!goals.Any(g => g.Id == port)) port = goals[0].Id;
        var goal = goals.First(g => g.Id == port);
        pick("Send it to", goal.Name, step => port = Step(goals.Select(g => g.Id).ToList(), port, step));
        string means = WorldDivisions.Means(t, now, goal.Id, goal.Front);
        if (means == null) { detail(CostLineKind.Time, "No way by sea goes there from where it is."); return; }
        item(means);
        order("Send it there", "right arrow to give the order", () => { string no = null; t.Change(() => no = WorldDivisions.Send(t, now, goal.Id)); port = null; return no ?? "The " + now.Name + " goes to " + goal.Name + "."; });
    }
    private const int MostDivisions = 12;

    // The straits and canals near the bases in his reach: who listens there, and where to go to have it.
    private static void Waters(WorldGround.Theatre t, string side, DateTime at, List<Place> bases, Action<string> section, Action<string> item, Action<string, string, Action<int>> pick, Action<string, string, Func<string>> order, Action<CostLineKind, string> detail)
    {
        var sim = t.Sim; if (bases.Count == 0) return;
        var near = sim.Gates.Select(g => (g, km: bases.Min(b => g.Km(b.Lat, b.Lon)))).OrderBy(x => x.km).Where((x, i) => x.km < GroundWar.AirReachKm || i == 0).Take(MostWaters).ToList();
        section("STRAITS AND CANALS");
        var (g, far) = near.FirstOrDefault(x => x.g.Id == water); if (g == null) (g, far) = near[0]; water = g.Id;
        pick("Water", g.Name + ", " + far.ToString("#,0") + " km from a base of ours", step => water = Step(near.Select(x => x.g.Id).ToList(), water, step));
        string enemy = GroundSim.Other(side); var ours = sim.Post(g, side); var theirs = sim.Post(g, enemy); var shore = sim.Shore(g);
        if (g.Canal)
        {
            bool us = sim.Shut(g, side), them = sim.Shut(g, enemy);
            item("Transports | " + (us && them ? "closed to both sides" : us ? "closed to ours: they take the way " + g.Round : them ? "closed to the enemy's: they take the way " + g.Round : "open to both sides"));
        }
        item("Listening posts | " + (ours == null && theirs == null ? "nobody's" : string.Join(" | ", new[] { ours == null ? null : "ours at " + ours.Name, theirs == null ? null : "the enemy's at " + theirs.Name }.Where(x => x != null))) + " | hears submarines up to " + g.HearNm.ToString("0") + " nm away");
        if (theirs != null) item("Our submarines | may be heard there every few hours");
        var goal = shore.Where(p => sim.Holder(p) == enemy || sim.Neutral(p)).OrderBy(p => bases.Where(b => sim.Ready(b, at) >= 1).Select(b => b.Km(p)).DefaultIfEmpty(9999).Min()).FirstOrDefault();
        if (goal == null) { item("Its shore | ours on both sides"); return; }
        item("Nearest place to take | " + goal.Name + ", " + goal.What + (sim.Neutral(goal) ? " | in " + GroundSim.Country(goal) + ", which is not in the war" : ""));
        order("Plan it", "right arrow: it becomes the goal above", () => { wanted = goal; return goal.Name + " is the goal now, under Send troops."; });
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
    private static string moved;
    private static string Land(Place b) { string land = GroundSim.Country(b); return land.Length == 0 ? "Other" : Cap(land); }
    private static double Reach(string way, GroundSim sim = null, Place from = null, string side = null) => // kilometres
         way == GroundWar.Drop || way == GroundWar.Lift ? sim == null ? GroundWar.AirReachKm : sim.Flyers(from, side).Km : way == GroundWar.Rail ? 1500 : 700;

    // The nearest places that fit: by road in hours, otherwise as the crow flies. Troops flown in go where the runway is ours.
    private static string listed; private static List<(Place Place, double Far, string Words)> goalsNow;
    private static List<(Place Place, double Far, string Words)> Goals(WorldGround.Theatre t, Place start, string side, DateTime at)
    {
        string key = string.Join("|", start.Id, way, sort, arms, at.Ticks / TimeSpan.TicksPerHour / 6, t.War.Made, t.War.Places.Count, t.War.Down.Count, t.War.Founded.Count);
        if (key == listed) return goalsNow;
        string enemy = GroundSim.Other(side);
        bool Fits(Place p)
        {
            if (p.Kind == "base") return false;
            if (sort == "neutral") return way != GroundWar.Lift && t.Sim.Neutral(p);
            if (sort == "key") { if (t.Sim.Key(p) <= 1) return false; if (way != GroundWar.Lift && t.Sim.Neutral(p)) return true; }
            else if ( sort != "any" && (sort == "base" ? !p.Base : p.Base || p.Kind != sort)) return false;
            string h = t.Sim.Holder(p); return way == GroundWar.Lift ? h == side && (p.Base || t.War.At(p.Id) != null) : h == enemy || h == side && t.War.At(p.Id) != null;
        }
        listed = key;
        if (way == GroundWar.Road) return goalsNow = t.Sim.Within(start, side, arms, RoadHours, at, Fits).Take(MostPlaces).Select(g => (g.Place, g.Hours, Hours(g.Hours) + " by road")).ToList();
        double reach = Reach(way, t.Sim, start, side), lat = reach / 110;
        return goalsNow = WorldGround.Places.Concat(t.Bases).Where(p => p.Id != start.Id && Math.Abs(p.Lat - start.Lat) < lat).Select(p => (p, km: start.Km(p))).Where(x => x.km < reach).OrderBy(x => x.km).Where(x => Fits(x.p)).Take(MostPlaces).Select(x => (x.p, x.km, x.km.ToString("#,0") + " km")).ToList();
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
