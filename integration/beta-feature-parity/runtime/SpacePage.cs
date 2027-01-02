using System;
using System.Collections.Generic;
using System.Linq;

namespace Sest.RuntimeFixes;

// F11: what each side's satellites do for it, the ground stations, and the
// orders a commander of the player's rank may give. The orders stand on the
// Orders page, the rest behind "Who can see whom" on Situation (WorldOperations).
// WorldSpace.cs carries the orders out.
internal static class SpacePage
{
    internal const string Satellites = "space:all", LookKey = "space:look";
    private static object of;              // the campaign the choices below belong to
    private static string place, armed;
    private static SpaceService jam, lift, shot;

    private static void Here(object state)
    {
        if (PageOrders.Open == null) armed = null;
        if (ReferenceEquals(of, state)) return;
        of = state; place = armed = null; jam = SpaceService.Radar; lift = SpaceService.Radar; shot = SpaceService.Radar;
    }

    // Changes with whatever is shown of it.
    internal static string Signature(object state)
    {
        if (!(WorldSpace.War(state) is SpaceWar w)) return "";
        Here(state);
        DateTime at = WorldSpace.Now(state);
        return string.Join("|", at.Date.AddHours(at.Hour).Ticks, WorldSpace.Rank(state), w.Jams.Count, w.Lifts.Count, w.Asks.Count, w.Shut.Count + "," + w.Shut.Values.Sum(t => t.Ticks % 1000003), w.Released.Count, w.Shot.Values.Sum(), w.Fired.Values.Sum(),
            w.Fleet.Values.Sum(n => n.Sum()), w.Hunted, w.Burst, WorldNuclear.Rules(state)?.Released.Count, place, jam, lift, shot, armed);
    }

    // The satellites' record, or null where they have no rules of their own.
    private static SpaceWar War(object state) => state == null || !WorldNuclear.InWorld(state) ? null : WorldSpace.War(state);
    private static int Left(SpaceWar w, int rank, DateTime at) => SpaceWar.AsksADay(rank) - w.AskedToday(at);
    internal static string Looks(int left) => left + (left == 1 ? " look" : " looks") + " left today";

    // ---- The orders ----------------------------------------------------------------------

    internal static List<PageOrder> Orders(object state, string side)
    {
        var all = new List<PageOrder>();
        if (!(War(state) is SpaceWar w)) return all;
        Here(state);
        DateTime at = WorldSpace.Now(state);
        List<string> ours = WorldSpace.Nations(state, side);
        int rank = WorldSpace.Rank(state), left = Left(w, rank, at);
        bool mayAll = rank >= WorldSpace.TopRank;
        string top = NuclearAuthority.Words(state) ?? "Theatre commander";
        void Add(string key, string title, string verb, string note, string held, Action<CampaignCosts.CostView> draw) => all.Add(new PageOrder { Key = "space:" + key, Title = title, Verb = verb, Note = note, Lock = held, Draw = draw == null ? (Action<CampaignCosts.CostView>)null : v => Safe(v, draw) });

        Add("look", "Satellite look at a place", "Order", left > 0 ? Looks(left) + ", pictures in about " + w.AskHours(side, ours, at).ToString("0") + " hours" : "No look left today", null, v => LookAt(v, state, side, w, ours, at, left));
        int free = w.JamsFree(side, ours, WorldSpace.BuiltJammers(state, side), at);
        bool mayJam = rank >= WorldSpace.JamRank;
        Add("jam", "Jam enemy satellites", "Order", free > 0 ? free + (free == 1 ? " transmitter free" : " transmitters free") : "No transmitter free: each rests for " + SpaceWar.JamRest.ToString("0") + " hours after its turn", mayJam ? null : "Sector commander", mayJam ? v => Jam(v, state, side, free) : (Action<CampaignCosts.CostView>)null);
        Add("launch", "Launch new satellites", "Order", "To replace what is lost, or for more", mayAll ? null : top, mayAll ? v => Launch(v, state, side, w, ours, at) : (Action<CampaignCosts.CostView>)null);
        if (!SpaceWar.Never)
        {
            bool open = w.Open(side);
            Add("shoot", "Shoot satellites down", "Open", open ? "Released" : "Locked until we are losing, or the enemy does it first", mayAll ? null : top + (open ? "" : ", when losing"), mayAll ? v => Shoot(v, state, side, w, at) : (Action<CampaignCosts.CostView>)null);
            if (!SpaceWar.NoBurst && mayAll && WorldNuclear.Rules(state)?.Open(side) == true) Add("burst", "A nuclear burst in orbit", "Open", w.Burst is DateTime when ? "One went off on " + MissileSite.At(when) : "It destroys most satellites in low orbits, ours too", null, v => Burst(v, state, side));
        }
        return all;
    }

    private static void Safe(CampaignCosts.CostView v, Action<CampaignCosts.CostView> draw)
    {
        try { draw(v); }
        catch (Exception ex) { WorldSpace.Stop(ex); v.AddDetail(CostLineKind.Body, "The satellites have stopped. The log says why."); }
    }

    private static PageChoice Pick(CampaignCosts.CostView v, string label, IList<string> names, int now, Action<int> set, IList<string> more = null, bool list = false) => v.AddChoice(new PageChoice { Label = label, Value = names[now], Names = names, More = more, Now = now, Long = list, Form = true, Set = i => { PageOrders.Say(null); armed = null; set(i); v.Changed(); } });
    private static List<string> Called(IEnumerable<SpaceService> kinds) => kinds.Select(k => GroundStation.Words(k)).Select(n => char.ToUpperInvariant(n[0]) + n.Substring(1)).ToList();

    private static void Give(CampaignCosts.CostView v, string button, string note, Func<string> order) => v.AddChoice(new PageChoice { Label = "", Note = note, Form = true }.Button(button, () => { armed = null; PageOrders.Done(order()); v.Changed(); }, true));

    // Two presses for what cannot be taken back.
    private static void Arm(CampaignCosts.CostView v, string button, string key, Func<string> order)
    {
        bool on = armed == key;
        var c = new PageChoice { Label = button, Value = on ? "ARMED" : "Safe", Form = true, Note = on ? "Press again to give the order. It cannot be taken back." : null };
        c.Button(on ? button + " now" : "Arm", () =>
        {
            if (armed != key) { armed = key; PageOrders.Say(null); }
            else { armed = null; PageOrders.Say(order()); }
            v.Changed();
        }, on);
        if (on) c.Button("Stand down", () => { armed = null; v.Changed(); });
        v.AddChoice(c);
    }

    private static void LookAt(CampaignCosts.CostView v, object state, string side, SpaceWar w, List<string> ours, DateTime at, int left)
    {
        var places = WorldSpace.Places(state);
        if (left <= 0) { v.AddDetail(CostLineKind.Body, "You have asked for all the looks you may have in a day."); return; }
        if (places.Count == 0) { v.AddDetail(CostLineKind.Body, "No place to look at yet. Let the campaign run for a moment."); return; }
        int now = Math.Max(0, places.FindIndex(p => p.Place == place)); place = places[now].Place;
        Pick(v, "Place", places.Select(p => char.ToUpper(p.Name[0]) + p.Name.Substring(1)).ToList(), now, i => place = places[i].Place, null, true);
        Give(v, "Order the look", Looks(left) + ", pictures in about " + w.AskHours(side, ours, at).ToString("0") + " hours.", () => WorldSpace.AskFor(state, places[now]));
    }

    private static void Jam(CampaignCosts.CostView v, object state, string side, int free)
    {
        var kinds = SpaceWar.Each.Where(SpaceWar.Jammable).ToList();
        Pick(v, "Against", Called(kinds), Math.Max(0, kinds.IndexOf(jam)), i => jam = kinds[i]);
        if (free > 0) Give(v, "Jam them", "For " + SpaceWar.JamHours.ToString("0") + " hours. " + free + (free == 1 ? " transmitter is free." : " transmitters are free."), () => WorldSpace.Jam(state, side, jam));
        else v.AddDetail(CostLineKind.Body, "No transmitter is free: each rests for " + SpaceWar.JamRest.ToString("0") + " hours after its turn.");
    }

    private static void Launch(CampaignCosts.CostView v, object state, string side, SpaceWar w, List<string> ours, DateTime at)
    {
        var kinds = SpaceWar.Each.ToList();
        Pick(v, "For", Called(kinds), Math.Max(0, kinds.IndexOf(lift)), i => lift = kinds[i], kinds.Select(k => SpaceWar.LiftGives(k) + " at a time, " + SpaceWar.LiftCost(k) + " points").ToList(), true);
        var pad = w.Pads(ours, at).FirstOrDefault(p => w.Room(p.Nation, lift));
        if (pad == null) v.AddDetail(CostLineKind.Body, "No launch site of ours is free for it.");
        else Give(v, "Launch", SpaceWar.LiftGives(lift) + " from " + pad.Name + " for " + SpaceWar.LiftCost(lift) + " points, at work in " + SpaceWar.LiftDays(lift).ToString("0") + " days.", () => WorldSpace.Launch(state, side, lift));
    }

    private static void Shoot(CampaignCosts.CostView v, object state, string side, SpaceWar w, DateTime at)
    {
        if (!w.Open(side))
        {
            v.AddDetail(CostLineKind.Body, "Locked until we are down to " + Percent(SpaceWar.LosingShare) + " of our war will and behind, or the enemy does it first. Fragments go on hitting every country's satellites, and the first to do it loses score and war will.");
            Arm(v, "Release", "release", () => WorldSpace.Release(state, side));
            return;
        }
        List<string> theirs = WorldSpace.Nations(state, CampaignScore.Other(side));
        var with = WorldSpace.Shooters(state, w, side, at).OrderByDescending(x => x.Chance).ToList();
        var low = SpaceWar.Each.Where(SpaceWar.Low).ToList();
        Pick(v, "At", Called(low), Math.Max(0, low.IndexOf(shot)), i => shot = low[i], low.Select(s => "the enemy has " + w.Count(theirs, s)).ToList(), true);
        if (with.Count == 0) { v.AddDetail(CostLineKind.Body, "Nothing of ours can reach them now: it takes a ship at sea with SM-3, or a battery ashore."); return; }
        v.AddDetail(CostLineKind.Item, with[0].Name + " fires, " + Percent(with[0].Chance) + " chance of a hit" + (with.Count > 1 ? " | " + (with.Count - 1) + " more in reach" : ""));
        Arm(v, "Fire", "fire", () => WorldSpace.Fire(state, side, shot));
    }

    private static void Burst(CampaignCosts.CostView v, object state, string side)
    {
        v.AddDetail(CostLineKind.Body, "What if: nobody has done it in a war. It destroys about two thirds of all satellites in low orbits, ours too, and it is the use of a nuclear weapon.");
        if (WorldSpace.Warheads(state, side).Any()) Arm(v, "Burst", "burst", () => WorldSpace.Blast(state, side));
        else v.AddDetail(CostLineKind.Body, "It takes a land-based nuclear missile that can be fired.");
    }

    // ---- What is under way ---------------------------------------------------------------

    internal static List<PageChoice> UnderWay(object state, string side)
    {
        var all = new List<PageChoice>();
        if (!(War(state) is SpaceWar w)) return all;
        foreach (var a in w.Asks.Where(a => a.Name != null)) all.Add(new PageChoice { Label = "Satellite look: " + a.Name, Value = "pictures on " + MissileSite.At(a.At) });
        if (WorldSpace.Rank(state) >= WorldSpace.TopRank) foreach (var l in w.Lifts.Where(l => l.Side == side)) all.Add(new PageChoice { Label = "New satellites: " + GroundStation.Words(l.Service), Value = MissileSite.At(l.At), Note = "From " + GroundStation.Of(l.Site).Name });
        return all;
    }

    // ---- Who can see whom ----------------------------------------------------------------

    internal static void Card(CampaignCosts.CostView v, object state, string side)
    {
        if (!(War(state) is SpaceWar w)) return;
        DateTime at = WorldSpace.Now(state); string enemy = CampaignScore.Other(side);
        List<string> theirs = WorldSpace.Nations(state, enemy);
        double us = w.Eyes(side, WorldSpace.Nations(state, side), at), them = w.Eyes(enemy, theirs, at);
        v.AddCard("Who sees whom", us > them + 0.1 ? "We see more" : them > us + 0.1 ? "He sees more" : "About even", Him(w, enemy, theirs, at), us > them + 0.1 ? 0 : them > us + 0.1 ? 1 : 2);
    }

    private static string Him(SpaceWar w, string enemy, List<string> theirs, DateTime at) => w.Blind(enemy, theirs, at) ? "he has lost sight of our ships" : w.Hunted ? "he has to find our ships" : "he knows where our ships are";

    internal static void Short(CampaignCosts.CostView v, object state, string side)
    {
        if (!(War(state) is SpaceWar w)) return;
        DateTime at = WorldSpace.Now(state); string enemy = CampaignScore.Other(side);
        List<string> theirs = WorldSpace.Nations(state, enemy);
        v.AddHeading("WHO CAN SEE WHOM", Him(w, enemy, theirs, at), true);
        v.AddDetail(CostLineKind.Item, "Our satellites over the sea | " + SpaceWar.Words(w.Eyes(side, WorldSpace.Nations(state, side), at)));
        v.AddDetail(CostLineKind.Item, "The enemy's | " + SpaceWar.Words(w.Eyes(enemy, theirs, at)));
        v.AddChoice(new PageChoice { Label = "Every satellite and ground station" }.Button("Show", () => { PageOrders.Show(Satellites); v.Changed(); }));
    }

    // The full lists, on a page of their own.
    internal static void All(CampaignCosts.CostView v, object state, string side)
    {
        if (!(War(state) is SpaceWar w)) { v.AddDetail(CostLineKind.Body, "The satellites of this campaign are switched off, or could not be read."); return; }
        Safe(v, _ => Lists(v, state, side, w));
    }

    private static void Lists(CampaignCosts.CostView v, object state, string side, SpaceWar w)
    {
        Here(state);
        DateTime at = WorldSpace.Now(state);
        string enemy = CampaignScore.Other(side);
        List<string> ours = WorldSpace.Nations(state, side), theirs = WorldSpace.Nations(state, enemy);
        int rank = WorldSpace.Rank(state);
        void Item(string text) => v.AddDetail(CostLineKind.Item, text);
        void Body(string text) => v.AddDetail(CostLineKind.Body, text);

        double Seen(string s, List<string> n) => w.Eyes(s, n, at);
        v.AddCard("Our eyes over the sea", SpaceWar.Words(Seen(side, ours)), Percent(Seen(side, ours)) + " of what we began with", 0);
        v.AddCard("The enemy's", SpaceWar.Words(Seen(enemy, theirs)), w.Hunted ? "he has to find us" : w.Blind(enemy, theirs, at) ? "he has lost sight of our ships" : Percent(Seen(enemy, theirs)) + " of what he began with", 1);
        v.AddCard("Weapons against satellites", w.Open(side) ? "Released" : "Locked", "the enemy's: " + (w.Open(enemy) ? "released" : "locked"), 2);

        v.AddHeading("WHAT SATELLITES DO FOR US");
        foreach (var s in SpaceWar.Each) Item(Line(w, side, ours, s, at));
        Body("Pictures reach you from " + (SpaceWar.ReachNm(rank) > 12000 ? "the whole world" : "up to " + SpaceWar.ReachNm(rank).ToString("#,0") + " nm around your forces") + ", about " + w.Delay(rank, side, ours, at).ToString("0") + " minutes after the look. A higher rank sees farther and sooner.");
        if (w.Aim(side, ours, at) < 0.995) Body("Our land-attack missiles do " + Percent(w.Aim(side, ours, at)) + " of their usual damage without full navigation.");
        if (!w.Links(side, ours, at)) Body("Our missiles get no updates by satellite in a battle.");
        if (!WorldSpace.Warned(state, side)) Body("We have no warning of nuclear missiles on their way.");

        v.AddHeading("WHAT THEY DO FOR THE ENEMY");
        foreach (var s in SpaceWar.Each) Item(Line(w, enemy, theirs, s, at));
        v.AddHeading("GROUND STATIONS OF THE ENEMY", null, true);
        foreach (var g in WorldSpace.StationsOf(state, enemy)) Item(Station(w, g, at));
        v.AddDetail(CostLineKind.Time, WorldSpace.Struck ? "Strike them from the same menus as a base: aircraft with a strike loadout, and land-attack missiles. A station is out of action for up to " + GroundStation.OutMost.ToString("0") + " hours." : "Ground stations cannot be struck in this campaign.");
        v.AddHeading("OUR GROUND STATIONS", null, true);
        foreach (var g in WorldSpace.StationsOf(state, side)) Item(Station(w, g, at));
        v.Notes[0] = "Satellites in low orbits can be shot down. Those far out can only be jammed or lose their ground stations.";
        v.Notes[1] = "Numbers of satellites and missiles are MNO's own estimates for 2028.";
    }

    // One of the war's rules (WorldRules.cs).
    internal static void Rule(CampaignCosts.CostView v, object state)
    {
        if (!(War(state) is SpaceWar w)) return;
        WorldRules.Row(v, state, "The enemy and our ships", new[] { "knows where they are", "has to find them" }, w.Hunted ? 1 : 0, i => { WorldScore.Change(state, x => x.Space.Hunted = i == 1); WorldSpace.Refresh(state); });
    }

    private static string Percent(double share) => (100 * share).ToString("0") + " %";

    internal static string Line(SpaceWar w, string side, List<string> nations, SpaceService s, DateTime at)
    {
        string name = GroundStation.Words(s);
        int jams = w.JamsOn(side, s, at);
        return char.ToUpperInvariant(name[0]) + name.Substring(1) + " | " + SpaceWar.Words(w.Level(side, nations, s, at)) + " | " + w.Count(nations, s) + " satellites" + (jams > 0 ? " | jammed" : "") + (w.Ground(nations, s, at) < 1 ? " | stations out of action" : "");
    }

    private static string Station(SpaceWar w, GroundStation g, DateTime at) => g.Name + " | " + WorldSidesRules.Name(g.Nation) + " | " + g.Tasks() + (g.Missiles > 0 ? " (" + w.Left(g) + " left)" : "") + (w.OutUntil(g.Id, at) is DateTime until ? " | out of action until " + MissileSite.At(until) : "");
}
