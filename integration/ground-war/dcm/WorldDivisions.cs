using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Sest.RuntimeFixes;

namespace Mno.Ground;

// The divisions the player has ordered, and where he wants them (F11, Orders).
//
// A division that is bought, by Expanded Ground Forces or by anything else that
// puts it into DCM's land war, goes to the front it was bought for. Here the
// player sends it somewhere else while it musters, waits for its ships, is at
// sea or stands ashore: to another port of the land war, or to a port of ours
// outside it. At the second it is no part of DCM's land war any more, which
// would strike it off as stranded: it becomes battalions ready for missions
// from there (core/GroundSim.cs, Land). Ships, routes, losses at sea and the
// landing at a front stay DCM's own.
//
// Nobody tells which division came of which order. It is the one of the order's
// nation that was not there before the order was done. Other divisions belong to
// the land war's commanders; a theatre commander sends those at sea too.
internal static class WorldDivisions
{
    private const string HarmonyId = "io.github.sest-hobby.ground-war.divisions", Feature = "where the player sends his divisions";
    private static bool on, stopped;
    internal static bool Running => on && !stopped && WorldGround.Running;

    private static FieldInfo frontsOf, divisions, voyages, dId, dName, dSide, dNation, dCell, dStrength, dBrigade, dTerritorial, dAttacking, dMarch, vDivision, vGroup, vFrom, vTo, vShare, vSailAfter, vTries, vBeach,
        orders, oId, oSide, oNation, oAircraft, oRequested, career, requests, rOrder, rAt, rNation, rOfferNation, rName, rOfferName, rAccepted, simYards, simSupply, simNav, simFronts, battleOf, battleState, map, cells, cellIndex, forces, forceId, moverPosition;
    private static PropertyInfo oDue;
    private static MethodInfo describe, sendOn, seaNm, landsAt, embark, embarkPort, portCell, sendTo, cellBy, disembark, careerOn;

    internal static void Start(Assembly native) => DcmAttach.When(native, Feature, Install, Stop);

    private static void Stop(Exception ex)
    {
        if (stopped) return;
        stopped = true;
        Api.LogFailure("GCO ground missions: divisions go where Dynamic Campaign Mod sends them", ex);
    }

    internal static void Bind(Assembly a)
    {
        Dcm.Bind(a);
        Type T(string n) => Dcm.T(a, n);
        FieldInfo F(Type t, string n, Type e = null) => Dcm.F(t, n, e);
        MethodInfo M(Type t, string n, Type r, params Type[] p) => Dcm.M(t, n, r, p);
        Type text = typeof(string), number = typeof(double), none = typeof(void), whole = typeof(int), flag = typeof(bool), date = typeof(DateTime);
        Type front = T("State.FrontState"), division = T("State.DivisionState"), voyage = T("State.DivisionVoyage"), order = T("State.BuildOrder"), record = T("State.RequestRecord"), force = T("State.TaskForce"),
            yards = T("Sim.Shipyards"), supply = T("Sim.Supply"), nav = T("Geo.NavGrid"), land = T("Sim.LandFronts"), battle = T("Sim.LandBattle"), cell = T("Sim.LandCell");
        frontsOf = F(Dcm.State, "Fronts", front); divisions = F(front, "Divisions", Dcm.List(division)); voyages = F(front, "Voyages", Dcm.List(voyage));
        dId = F(division, "Id", text); dName = F(division, "Name", text); dSide = F(division, "SideId", text); dNation = F(division, "Nation", text); dCell = F(division, "CellId", text); dStrength = F(division, "Strength", number); dBrigade = F(division, "Brigade", flag); dTerritorial = F(division, "Territorial", flag); dAttacking = F(division, "Attacking", text); dMarch = F(division, "MarchTo", text);
        vDivision = F(voyage, "Division", division); vGroup = F(voyage, "GroupId", whole); vFrom = F(voyage, "FromBaseId", text); vTo = F(voyage, "ToBaseId", text); vShare = F(voyage, "Share", number); vSailAfter = F(voyage, "SailAfter", date); vTries = F(voyage, "Tries", whole); vBeach = F(voyage, "BeachCellId", text);
        orders = F(Dcm.State, "BuildOrders", Dcm.List(order)); oId = F(order, "Id", whole); oSide = F(order, "SideId", text); oNation = F(order, "Nation", text); oAircraft = F(order, "Aircraft", flag); oRequested = F(order, "Requested", flag); oDue = order.GetProperty("Due", Api.All) ?? throw new MissingMemberException("BuildOrder.Due");
        career = F(Dcm.State, "CareerProgress"); requests = F(career.FieldType, "Requests", Dcm.List(record));
        rOrder = F(record, "OrderId", whole); rAt = F(record, "At", date); rNation = F(record, "Nation", text); rOfferNation = F(record, "OfferNation", text); rName = F(record, "Name", text); rOfferName = F(record, "OfferName", text); rAccepted = F(record, "Accepted", flag);
        simYards = F(Dcm.Sim, "Shipyards", yards); simSupply = F(Dcm.Sim, "Supply", supply); simNav = F(Dcm.Sim, "Nav", nav); simFronts = F(Dcm.Sim, "Fronts", land); battleOf = F(land, "Battle", battle); battleState = F(battle, "_state", Dcm.State);
        map = F(land, "Map"); cells = F(map.FieldType, "Cells", Dcm.List(cell)); cellIndex = F(cell, "Index", whole);
        forces = F(Dcm.State, "TaskForces", Dcm.List(force)); forceId = F(force, "Id", whole); moverPosition = F(force, "Position", Dcm.Point);
        describe = M(yards, "Describe", text, order); sendOn = M(supply, "SendVoyageOn", none, force, Dcm.Base); seaNm = M(nav, "SeaNm", typeof(double?), Dcm.Point, Dcm.Point);
        landsAt = M(battle, "LandsAt", flag, Dcm.Base, text); embark = M(battle, "EmbarkAboard", voyage, division, Dcm.Base, Dcm.Base, whole); embarkPort = M(battle, "EmbarkPort", Dcm.Base, whole, text); sendTo = M(battle, "SendTo", none, division, cell, flag); disembark = M(battle, "Disembark", none);
        careerOn = M(T("Sim.Career"), "On", flag, Dcm.State); portCell = M(land, "PortCellOf", whole, text); cellBy = M(map.FieldType, "Cell", cell, text);
    }

    internal static void Install(Assembly a)
    {
        if (DcmAttach.Refusal(a, Feature) is string refused) { Api.Log("GCO divisions' destinations not installed: " + refused); return; }
        Bind(a);
        Api.Hooks(disembark, typeof(WorldDivisions), nameof(BeforeDisembark), null, HarmonyId);
        on = true;
        Api.Log("GCO divisions' destinations installed: an ordered division goes where the player sends it (F11, Orders)");
    }

    // ---- Which are his --------------------------------------------------------------------------

    // What the page shows of one of them.
    internal sealed class Item
    {
        internal GroundWar.Bound Bound;
        internal object Order, Division, Voyage;
        internal string Name, Where, Key;
        internal string Goal;      // the base it goes to; null: where the order said, or nowhere
        internal bool Fixed;       // it cannot be sent anywhere just now
    }

    private static object Fronts(WorldGround.Theatre t) => simFronts.GetValue(t.Game);
    private static object Battle(WorldGround.Theatre t) => battleOf.GetValue(Fronts(t));
    private static IList List(FieldInfo of, WorldGround.Theatre t) => frontsOf.GetValue(t.State) is object record ? (IList)of.GetValue(record) : Array.Empty<object>();
    private static object Base(WorldGround.Theatre t, string id) => string.IsNullOrEmpty(id) ? null : Dcm.BaseOf.Invoke(t.State, new object[] { id });
    private static string Called(WorldGround.Theatre t, string id) => Base(t, id) is object b ? (string)Dcm.BaseName.GetValue(b) : id;
    private static string Owner(WorldGround.Theatre t, string id) => Dcm.OwnerOf.Invoke(t.State, new object[] { id }) as string;
    private static int PortCell(WorldGround.Theatre t, string id) => (int)portCell.Invoke(Fronts(t), new object[] { id });

    // The orders for divisions that are still mustering, with the names the add-on gives them.
    private static List<(object Order, string Name)> Mustering(WorldGround.Theatre t)
    {
        bool career = Career(t); var found = new List<(object, string)>(); string side = t.Player;
        foreach (object o in Dcm.Each(orders.GetValue(t.State)))
        {
            if ((string)oSide.GetValue(o) != side || (bool)oAircraft.GetValue(o) || career && !(bool)oRequested.GetValue(o)) continue;
            string name = Record(t, (int)oId.GetValue(o)) is object r ? Given(r) : null;
            if (!GroundRequestRules.Division(name)) name = describe.Invoke(simYards.GetValue(t.Game), new[] { o }) as string;
            if (GroundRequestRules.Division(name)) found.Add((o, name));
        }
        return found;
    }
    private static bool Career(WorldGround.Theatre t) => (bool)careerOn.Invoke(null, new[] { t.State });
    private static IEnumerable<object> Records(WorldGround.Theatre t) => career.GetValue(t.State) is object c ? Dcm.Each(requests.GetValue(c)) : Enumerable.Empty<object>();
    private static object Record(WorldGround.Theatre t, int order) => Records(t).LastOrDefault(r => (int)rOrder.GetValue(r) == order);
    private static string Given(object r) => (string)((bool)rAccepted.GetValue(r) ? rOfferName : rName).GetValue(r);

    private static object Voyage(WorldGround.Theatre t, string division) => Dcm.Each(List(voyages, t)).LastOrDefault(v => (string)dId.GetValue(vDivision.GetValue(v)) == division);
    private static object Ashore(WorldGround.Theatre t, string division) => Dcm.Each(List(divisions, t)).FirstOrDefault(d => (string)dId.GetValue(d) == division);
    private static IEnumerable<object> All(WorldGround.Theatre t) => Dcm.Each(List(divisions, t)).Concat(Dcm.Each(List(voyages, t)).Select(v => vDivision.GetValue(v)));

    // Every hour: new orders are noted, a finished one is matched with its division, and what was ordered before the
    // division was there is carried out.
    internal static void Hour(WorldGround.Theatre t)
    {
        if (!Running || frontsOf.GetValue(t.State) == null) return;
        try { Note(t); foreach (var b in t.War.Divisions.ToList()) Follow(t, b); }
        catch (Exception ex) { Stop(ex); }
    }

    private static void Note(WorldGround.Theatre t)
    {
        var war = t.War; DateTime now = Dcm.Time(t.State); string side = t.Player; var open = Mustering(t); var ids = new HashSet<int>(open.Select(o => (int)oId.GetValue(o.Order)));
        foreach (var (order, name) in open)
        {
            var b = war.Divisions.FirstOrDefault(x => x.Order == (int)oId.GetValue(order)) ?? Add(war, (int)oId.GetValue(order), name, (string)oNation.GetValue(order), now);
            b.Since = now;
        }
        // Orders that were done before this was kept: a career has their records.
        foreach (object r in Records(t).Where(r => (int)rOrder.GetValue(r) > war.Asked && !ids.Contains((int)rOrder.GetValue(r)) && GroundRequestRules.Division(Given(r)) && (now - (DateTime)rAt.GetValue(r)).TotalDays < 45).OrderBy(r => (int)rOrder.GetValue(r)).ToList())
            Add(war, (int)rOrder.GetValue(r), Given(r), (string)((bool)rAccepted.GetValue(r) ? rOfferNation : rNation).GetValue(r), now);
        foreach (var b in war.Divisions.Where(b => b.Division.Length == 0 && !ids.Contains(b.Order)).OrderBy(b => b.Order).ToList())
        {
            var taken = new HashSet<string>(war.Divisions.Select(x => x.Division));
            var fresh = All(t).Where(x => (string)dSide.GetValue(x) == side && !(bool)dTerritorial.GetValue(x) && !taken.Contains((string)dId.GetValue(x)) && t.Known?.Contains((string)dId.GetValue(x)) != true).ToList();
            string first = GroundRequestRules.Plain(b.Name).Split(' ')[0]; var latest = t.Known != null ? fresh : fresh.Where(x => Voyage(t, (string)dId.GetValue(x)) != null).ToList();
            object d = fresh.LastOrDefault(x => (string)dNation.GetValue(x) == b.Nation) ?? fresh.LastOrDefault(x => ((string)dName.GetValue(x) ?? "").Contains(first)) ?? (latest.Count == 1 ? latest[0] : null); // an order may not say its nation
            if (d != null) b.Division = (string)dId.GetValue(d); else if ((now - b.Since).TotalDays > 3) war.Divisions.Remove(b);
        }
        t.Known = new HashSet<string>(All(t).Select(x => (string)dId.GetValue(x)));
    }
    private static GroundWar.Bound Add(GroundWar war, int order, string name, string nation, DateTime now)
    {
        var b = new GroundWar.Bound { Order = order, Name = name, Nation = nation ?? "", Since = now };
        war.Divisions.Add(b); war.Asked = Math.Max(war.Asked, order);
        return b;
    }

    // One division: still there, and on the way he wants.
    private static void Follow(WorldGround.Theatre t, GroundWar.Bound b)
    {
        if (b.Division.Length == 0) { if (b.To.Length > 0 && Owner(t, b.To) != t.Player) Given_up(t, b); return; }
        object v = Voyage(t, b.Division), d = v == null ? Ashore(t, b.Division) : vDivision.GetValue(v);
        if (d == null) { t.War.Divisions.Remove(b); return; } // fallen, or sunk
        if (b.To.Length == 0) return;
        if (Owner(t, b.To) != t.Player) { Given_up(t, b); return; }
        if (v != null) { if ((double)vShare.GetValue(v) < 0 && (string)vTo.GetValue(v) != b.To && Redirect(t, v, b.To) is string no) { b.To = ""; Dcm.Tell(t.State, t.Player, no, "Landing"); } return; }
        if (dAttacking.GetValue(d) != null) return;
        object cell = cellBy.Invoke(map.GetValue(Fronts(t)), new[] { dCell.GetValue(d) }); if (cell == null) return;
        int at = (int)cellIndex.GetValue(cell), goal = PortCell(t, b.To);
        if (at == goal) { b.To = ""; b.There = true; return; }
        object port = embarkPort.Invoke(Battle(t), new object[] { at, t.Player }); if (port == null) return;
        int quay = PortCell(t, (string)Dcm.BaseId.GetValue(port));
        if (at == quay) { embark.Invoke(Battle(t), new[] { d, port, Base(t, b.To), 0 }); return; }
        object there = ((IList)cells.GetValue(map.GetValue(Fronts(t))))[quay]; string id = WorldPace.CellId(there);
        if ((string)dMarch.GetValue(d) != id) sendTo.Invoke(null, new[] { d, there, (object)false });
    }

    // A division that is aboard, or about to be: null, or why it can't go there.
    private static string Redirect(WorldGround.Theatre t, object v, string to)
    {
        object ships = Ships(t, v), goal = Base(t, to); string name = (string)dName.GetValue(vDivision.GetValue(v));
        if (Way(t, ships == null ? Port(t, (string)vFrom.GetValue(v)) : moverPosition.GetValue(ships), to) == null) return "No way by sea goes to " + Called(t, to) + " for the " + name + ": it goes to " + Called(t, (string)vTo.GetValue(v)) + ".";
        vBeach.SetValue(v, null);
        if (ships == null)
        {
            vTo.SetValue(v, to); vTries.SetValue(v, 0);
            if ((string)vFrom.GetValue(v) == to) vShare.SetValue(v, 1.0); // it is there
            return null;
        }
        sendOn.Invoke(simSupply.GetValue(t.Game), new[] { ships, goal });
        return (string)vTo.GetValue(v) == to ? null : "The ships of the " + name + " can't go to " + Called(t, to) + ". They turn back to " + Called(t, (string)vTo.GetValue(v)) + ".";
    }
    private static void Given_up(WorldGround.Theatre t, GroundWar.Bound b)
    {
        string lost = Called(t, b.To); b.To = "";
        Dcm.Tell(t.State, t.Player, lost + " is not ours any more: the " + GroundRequestRules.Plain(b.Name) + " goes to the front instead.", "Landing");
    }

    // ---- The order ----------------------------------------------------------------------------------

    internal static List<Item> Of(WorldGround.Theatre t)
    {
        var items = new List<Item>(); if (!Running || frontsOf.GetValue(t.State) == null) return items;
        try
        {
            var open = Mustering(t).ToDictionary(o => (int)oId.GetValue(o.Order)); DateTime now = Dcm.Time(t.State);
            foreach (var b in t.War.Divisions.Where(b => b.Division.Length > 0)) if (Describe(t, b, now) is Item i) items.Add(i);
            foreach (var o in open.Values)
            {
                int id = (int)oId.GetValue(o.Order); var b = t.War.Divisions.FirstOrDefault(x => x.Order == id);
                if (b != null && b.Division.Length > 0) continue;
                string goal = b != null && b.To.Length > 0 ? b.To : null; var due = (DateTime?)oDue.GetValue(o.Order, null);
                items.Add(new Item { Bound = b, Order = o.Order, Key = "o" + id, Name = GroundRequestRules.Plain(o.Name), Goal = goal, Where = (due is DateTime d && d > now ? "musters, ready in " + In(d - now) : "musters") + ", then to " + (goal == null ? GroundRequestRules.Front(o.Name) ?? "where it is needed most" : Called(t, goal)) });
            }
            if (!Career(t)) // all that are at sea are a theatre commander's
                foreach (object v in Dcm.Each(List(voyages, t)).Where(v => (string)dSide.GetValue(vDivision.GetValue(v)) == t.Player && !t.War.Divisions.Any(b => b.Division == (string)dId.GetValue(vDivision.GetValue(v)))))
                {
                    object d = vDivision.GetValue(v);
                    items.Add(Describe(t, new GroundWar.Bound { Division = (string)dId.GetValue(d), Name = (string)dName.GetValue(d), Nation = (string)dNation.GetValue(d) ?? "", Since = now }, now));
                }
        }
        catch (Exception ex) { Stop(ex); items.Clear(); }
        return items.Where(i => i != null).ToList();
    }

    private static Item Describe(WorldGround.Theatre t, GroundWar.Bound b, DateTime now)
    {
        object v = Voyage(t, b.Division), d = v == null ? Ashore(t, b.Division) : vDivision.GetValue(v); if (d == null) return null;
        var i = new Item { Bound = b, Division = d, Voyage = v, Key = "d" + b.Division, Name = (string)dName.GetValue(d) ?? GroundRequestRules.Plain(b.Name), Goal = b.To.Length > 0 ? b.To : null };
        if (v == null)
        {
            i.Where = i.Goal != null ? "ashore, goes to a port and then by sea to " + Called(t, i.Goal) : b.There ? "ashore where you sent it, in the land war" : "ashore, in the land war";
            i.Fixed = dAttacking.GetValue(d) != null; if (i.Fixed) i.Where = "ashore, attacking";
            return i;
        }
        string to = (string)vTo.GetValue(v); i.Goal = to; double share = (double)vShare.GetValue(v); DateTime sails = (DateTime)vSailAfter.GetValue(v);
        if (share >= 0) { i.Where = "goes ashore at " + Called(t, to) + (sails > now ? ", done in " + In(sails - now) : ""); i.Fixed = true; }
        else if ((int)vGroup.GetValue(v) == 0) i.Where = "loads at " + Called(t, (string)vFrom.GetValue(v)) + (sails > now ? ", sails in " + In(sails - now) : "") + ", for " + Called(t, to);
        else
        {
            object ships = Ships(t, v); double? left = ships == null ? null : Way(t, moverPosition.GetValue(ships), to);
            i.Where = "at sea for " + Called(t, to) + (left is double nm ? ", " + nm.ToString("#,0") + " nm to go, about " + In(TimeSpan.FromHours(nm / Knots)) : "");
        }
        return i;
    }
    internal const double Knots = 12 * Mno.Ground.Pace.MapFactor; // a troop convoy on DCM's map
    internal static string In(TimeSpan time) => time.TotalHours < 1 ? "less than an hour" : time.TotalHours < 36 ? Count(time.TotalHours, "hour") : Count(time.TotalDays, "day");
    private static string Count(double n, string of) => Math.Round(n) + " " + of + (Math.Round(n) == 1 ? "" : "s");

    private static object Ships(WorldGround.Theatre t, object voyage) { int id = (int)vGroup.GetValue(voyage); return id == 0 ? null : Dcm.Each(forces.GetValue(t.State)).FirstOrDefault(f => (int)forceId.GetValue(f) == id); }
    private static double? Way(WorldGround.Theatre t, object from, string to) => Base(t, to) is object b ? (double?)seaNm.Invoke(simNav.GetValue(t.Game), new[] { from, Dcm.Position.Invoke(t.State, new[] { b }) }) : null;
    // Where the way by sea begins: the ships, the port it loads in, or the one it stands nearest to.
    private static object Start(WorldGround.Theatre t, Item i)
    {
        if (i.Voyage != null) return Ships(t, i.Voyage) is object f ? moverPosition.GetValue(f) : Port(t, (string)vFrom.GetValue(i.Voyage));
        if (i.Division == null || !(cellBy.Invoke(map.GetValue(Fronts(t)), new[] { dCell.GetValue(i.Division) }) is object cell)) return null;
        return embarkPort.Invoke(Battle(t), new object[] { (int)cellIndex.GetValue(cell), t.Player }) is object b ? Port(t, (string)Dcm.BaseId.GetValue(b)) : null;
    }
    private static object Port(WorldGround.Theatre t, string id) => Base(t, id) is object b ? Dcm.Position.Invoke(t.State, new[] { b }) : null;

    // The ports he can choose among: his own base's first, then ours near his forces, then those of the land war.
    internal static List<(string Id, string Name, bool Front)> Goals(WorldGround.Theatre t, double nm)
    {
        var goals = new List<(string, string, bool)>(); string side = t.Player; object battle = Battle(t), fronts = Fronts(t);
        goals.AddRange(t.Within(side, nm).Where(p => (p.Kind == "NavalBase" || p.Kind == "Port" || p.Kind == "port") && Base(t, p.Id) != null && PortCell(t, p.Id) < 0)
            .Select((p, i) => (p, i, his: t.His(p))).OrderByDescending(x => x.his).ThenBy(x => x.his ? t.EnemyKm(x.p, side) : x.i).Take(MostOwn).Select(x => (x.p.Id, x.p.Name, false)));
        var land = Dcm.Each(Dcm.Bases.GetValue(t.Definition)).Where(b => (bool)landsAt.Invoke(battle, new[] { b, side })).Select(b => (string)Dcm.BaseId.GetValue(b));
        goals.AddRange(land.Select(id => (id, name: Called(t, id), front: WorldPace.FrontName(fronts, PortCell(t, id)))).OrderBy(x => x.front, StringComparer.Ordinal).ThenBy(x => x.name, StringComparer.Ordinal).Select(x => (x.id, x.name + (x.front == null ? ", the land war" : ", " + x.front), true)));
        return goals;
    }
    internal const int MostOwn = 24;

    // What it would mean; null: no way there by sea is known from where it is.
    internal static string Means(WorldGround.Theatre t, Item i, string to, bool front)
    {
        object from = Start(t, i); double? nm = from == null ? null : Way(t, from, to);
        if (from != null && nm == null) return null;
        double n = Battalions(i); string stay = front ? "It fights in the land war there." : "It stays there as " + GroundWar.Count(n) + ", ready for missions from there" + (Airfield(t, to) is Place field ? ", by air from " + field.Name + "." : ", by road only: no airfield of ours is beside it.");
        return (nm < 1 ? "It is there already. " : nm is double d ? d.ToString("#,0") + " nm by sea, about " + In(TimeSpan.FromHours(d / Knots)) + (i.Voyage == null || Ships(t, i.Voyage) == null ? " after loading" : "") + ". " : "") + stay;
    }
    internal static Place Airfield(WorldGround.Theatre t, string port) => t.Sim.At(port) is Place p ? t.Bases.Where(b => GroundSim.Transports(b) && t.HolderOf(b) == t.Player && b.Km(p) <= GroundWar.PortKm).OrderBy(b => b.Km(p)).FirstOrDefault() : null;
    private static double Battalions(Item i) => i.Division == null ? i.Name.IndexOf("brigade", StringComparison.OrdinalIgnoreCase) >= 0 ? GroundWar.OfBrigade : GroundWar.OfDivision : Strong(i.Division, 1);
    private static double Strong(object d, double share) => ((bool)dBrigade.GetValue(d) ? GroundWar.OfBrigade : GroundWar.OfDivision) * Math.Max(0, Math.Min(100, (double)dStrength.GetValue(d) * share)) / 100;

    // null: it is on its way there.
    internal static string Send(WorldGround.Theatre t, Item i, string to)
    {
        if (i.Fixed) return "The " + i.Name + " can't be sent anywhere just now.";
        if (Owner(t, to) != t.Player) return Called(t, to) + " is not ours.";
        if (Start(t, i) is object from && Way(t, from, to) == null) return "No way by sea goes to " + Called(t, to) + " from there.";
        var b = i.Bound;
        if (b == null) b = Add(t.War, (int)oId.GetValue(i.Order), Given(t, i.Order), (string)oNation.GetValue(i.Order), Dcm.Time(t.State));
        else if (!t.War.Divisions.Contains(b)) t.War.Divisions.Add(b);
        b.To = to; b.There = false;
        if (i.Voyage != null) { string no = Redirect(t, i.Voyage, to); if (no != null) b.To = ""; return no; }
        if (b.Division.Length > 0) Follow(t, b);
        return null;
    }
    private static string Given(WorldGround.Theatre t, object order) => Mustering(t).First(o => ReferenceEquals(o.Order, order)).Name;

    // ---- Ashore ----------------------------------------------------------------------------------------

    // Before DCM sends the landed on: those at a port outside its land war have arrived. Runs after the pace has put
    // aside those that still unload.
    [HarmonyLib.HarmonyPriority(HarmonyLib.Priority.Low)]
    internal static void BeforeDisembark(object __instance)
    {
        if (!Running) return;
        try
        {
            object state = battleState.GetValue(__instance); if (!(WorldGround.With(state) is WorldGround.Theatre t) || t.War.Divisions.Count == 0) return;
            foreach (object v in Dcm.Each(List(voyages, t)).Where(v => (double)vShare.GetValue(v) >= 0).ToList())
            {
                object d = vDivision.GetValue(v); var b = t.War.Divisions.FirstOrDefault(x => x.Division == (string)dId.GetValue(d)); string to = (string)vTo.GetValue(v);
                if (b == null || b.To.Length == 0) continue;
                if (b.To != to) // no ships were found, or they had to turn back
                {
                    string wanted = Called(t, b.To); t.Change(() => b.To = "");
                    Dcm.Tell(state, t.Player, "The " + (string)dName.GetValue(d) + " could not get to " + wanted + " by sea. It is ashore at " + Called(t, to) + ".", "Landing");
                    continue;
                }
                if (PortCell(t, to) >= 0) { t.Change(() => { b.To = ""; b.There = true; }); continue; }
                double n = Strong(d, (double)vShare.GetValue(v)); var p = t.Sim.At(to);
                if (n < 0.3 || p == null || Owner(t, to) != t.Player) continue; // DCM strikes it off, or takes it elsewhere
                List(voyages, t).Remove(v);
                t.Change(() => { t.Sim.Land(p, n, Dcm.Time(state)); t.War.Divisions.Remove(b); });
                object said = Dcm.Tell(state, t.Player, "The " + (string)dName.GetValue(d) + " is ashore at " + p.Name + ": " + GroundWar.Count(n) + ", ready for missions from there (F11, Orders).", "Landing", Dcm.Alert, Port(t, to));
                WorldGround.Ours(said);
            }
        }
        catch (Exception ex) { Stop(ex); }
    }
}
