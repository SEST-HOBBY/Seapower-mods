using System;
using System.Collections.Generic;
using System.Linq;

namespace Sest.RuntimeFixes;

// F11, Space: what each side's satellites do for it, the ground stations, and
// the orders a commander of the player's rank may give. Drawn line by line as
// the Nuclear page (LandMissilesRules.cs). WorldSpace.cs carries the orders out.
internal static class SpacePage
{
    private static object of;              // the campaign the choices below belong to
    private static string place, said, armed;
    private static DateTime saidAt;       // the campaign's time the answer in "said" was given
    private static SpaceService jam, lift, shot;

    private static void Here(object state)
    {
        // An answer is about the hour it was given in: "pictures in about 2 hours" is wrong once they are in.
        if (said != null && Math.Abs((WorldSpace.Now(state) - saidAt).TotalHours) >= 1) said = null;
        if (ReferenceEquals(of, state)) return;
        of = state; place = said = armed = null; jam = SpaceService.Radar; lift = SpaceService.Radar; shot = SpaceService.Radar;
    }

    // Changes with whatever the page shows.
    internal static string Signature(object state)
    {
        if (!(WorldSpace.War(state) is SpaceWar w)) return "";
        Here(state);
        DateTime at = WorldSpace.Now(state);
        return string.Join("|", at.Date.AddHours(at.Hour).Ticks, WorldSpace.Rank(state), w.Jams.Count, w.Lifts.Count, w.Asks.Count, w.Shut.Count + "," + w.Shut.Values.Sum(t => t.Ticks % 1000003), w.Released.Count, w.Shot.Values.Sum(), w.Fired.Values.Sum(),
            w.Fleet.Values.Sum(n => n.Sum()), w.Hunted, w.Burst, WorldNuclear.Rules(state)?.Released.Count, place, jam, lift, shot, armed, said);
    }

    private static T Step<T>(IList<T> all, T now, int step)
    {
        int at = all.IndexOf(now);
        return at < 0 ? all[0] : all[((at + step) % all.Count + all.Count) % all.Count];
    }

    // False with the reason where there is no such page.
    internal static bool Page(object state, string side, Action<string, string, string, int> card, Action<CostLineKind, string> summary, Action<CostLineKind, string> detail, Action<string, string, Action<int>> choose, Action changed, out string reason)
    {
        reason = "Satellites have their own rules in Global Command Operations only.";
        if (state == null || !WorldNuclear.InWorld(state)) return false;
        reason = "The satellites of this campaign are switched off, or could not be read.";
        if (!(WorldSpace.War(state) is SpaceWar w)) return false;
        try { Draw(state, side, w, card, summary, detail, choose, changed); return true; }
        catch (Exception ex) { WorldSpace.Stop(ex); return false; }
    }

    private static void Draw(object state, string side, SpaceWar w, Action<string, string, string, int> card, Action<CostLineKind, string> summary, Action<CostLineKind, string> detail, Action<string, string, Action<int>> choose, Action changed)
    {
        Here(state);
        DateTime at = WorldSpace.Now(state);
        string enemy = CampaignScore.Other(side);
        List<string> ours = WorldSpace.Nations(state, side), theirs = WorldSpace.Nations(state, enemy);
        int rank = WorldSpace.Rank(state), built = WorldSpace.BuiltJammers(state, side);
        bool mayJam = rank >= WorldSpace.JamRank, mayAll = rank >= WorldSpace.TopRank;

        void Section(string text) => detail(CostLineKind.Section, text);
        void Item(string text) => detail(CostLineKind.Item, text);
        void Pick(string label, string value, Action<int> change) => choose(label, value, step => { said = armed = null; change(step); changed(); });
        void Do(string label, string idle, Func<string> order) => choose(label, idle + ": right arrow to order", step => { armed = null; said = step < 0 ? null : order(); saidAt = at; changed(); });
        // Two presses for what cannot be taken back.
        void Arm(string label, string key, Func<string> order) => choose(label, armed == key ? "ARMED: right arrow again to order, left to stand down" : "Safe: right arrow to arm", step =>
        {
            said = null;
            if (step < 0) armed = null;
            else if (armed != key) armed = key;
            else { armed = null; said = order(); saidAt = at; }
            changed();
        });

        double Seen(string s, List<string> n) => w.Eyes(s, n, at);
        card("Our eyes over the sea", SpaceWar.Words(Seen(side, ours)), Percent(Seen(side, ours)) + " of what we began with", 0);
        card("The enemy's", SpaceWar.Words(Seen(enemy, theirs)), w.Hunted ? "he has to find us" : w.Blind(enemy, theirs, at) ? "he has lost sight of our ships" : Percent(Seen(enemy, theirs)) + " of what he began with", 1);
        card("Weapons against satellites", w.Open(side) ? "Released" : "Locked", "the enemy's: " + (w.Open(enemy) ? "released" : "locked"), 2);

        if (said != null) detail(CostLineKind.Amount, said);

        Section("WHAT SATELLITES DO FOR US");
        foreach (var s in SpaceWar.Each) Item(Line(w, side, ours, s, at));
        detail(CostLineKind.Body, "Pictures reach you from " + (SpaceWar.ReachNm(rank) > 12000 ? "the whole world" : "up to " + SpaceWar.ReachNm(rank).ToString("#,0") + " nm around your forces") + ", about " + w.Delay(rank, side, ours, at).ToString("0") + " minutes after the look. A higher rank sees farther and sooner.");
        if (w.Aim(side, ours, at) < 0.995) detail(CostLineKind.Body, "Our land-attack missiles do " + Percent(w.Aim(side, ours, at)) + " of their usual damage without full navigation.");
        if (!w.Links(side, ours, at)) detail(CostLineKind.Body, "Our missiles get no updates by satellite in a battle.");
        if (!WorldSpace.Warned(state, side)) detail(CostLineKind.Body, "We have no warning of nuclear missiles on their way.");

        Section("WHAT THEY DO FOR THE ENEMY");
        foreach (var s in SpaceWar.Each) Item(Line(w, enemy, theirs, s, at));

        Section("ASK FOR A LOOK AT A PLACE");
        int left = SpaceWar.AsksADay(rank) - w.AskedToday(at);
        foreach (var a in w.Asks.Where(a => a.Name != null)) Item(a.Name + " | pictures on " + MissileSite.At(a.At));
        var places = WorldSpace.Places(state);
        if (left <= 0) detail(CostLineKind.Time, "You have asked for all the looks you may have in a day.");
        else if (places.Count == 0) detail(CostLineKind.Time, "No place to look at yet. Let the campaign run for a moment.");
        else
        {
            var ids = places.Select(p => p.Place).ToList();
            if (!ids.Contains(place)) place = ids[0];
            var there = places.First(p => p.Place == place);
            Pick("Place", there.Name, step => place = Step(ids, place, step));
            Do("Look", left + (left == 1 ? " look" : " looks") + " left today, about " + w.AskHours(side, ours, at).ToString("0") + " hours", () => WorldSpace.AskFor(state, there));
        }

        Section("JAM THE ENEMY'S");
        if (!mayJam) detail(CostLineKind.Time, "Headquarters orders this. It is yours from the command of a sector.");
        else
        {
            var kinds = SpaceWar.Each.Where(SpaceWar.Jammable).ToList();
            int free = w.JamsFree(side, ours, built, at);
            Pick("Against", GroundStation.Words(jam), step => jam = Step(kinds, jam, step));
            if (free > 0) Do("Jam", "for " + SpaceWar.JamHours.ToString("0") + " hours, " + free + (free == 1 ? " transmitter" : " transmitters") + " free", () => WorldSpace.Jam(state, side, jam));
            else detail(CostLineKind.Time, "No transmitter is free: each rests for " + SpaceWar.JamRest.ToString("0") + " hours after its turn.");
        }

        Section("LAUNCH NEW SATELLITES");
        foreach (var l in w.Lifts.Where(l => l.Side == side)) Item(GroundStation.Words(l.Service) + " | " + GroundStation.Of(l.Site).Name + " | " + MissileSite.At(l.At));
        if (!mayAll) detail(CostLineKind.Time, "Headquarters replaces what is lost. More is ordered by the theatre's commander.");
        else
        {
            Pick("For", GroundStation.Words(lift) + ", " + SpaceWar.LiftGives(lift) + " at a time", step => lift = Step(SpaceWar.Each, lift, step));
            var pad = w.Pads(ours, at).FirstOrDefault(p => w.Room(p.Nation, lift));
            if (pad == null) detail(CostLineKind.Time, "No launch site of ours is free for it.");
            else Do("Launch", pad.Name + ", " + SpaceWar.LiftCost(lift) + " points, " + SpaceWar.LiftDays(lift).ToString("0") + " days", () => WorldSpace.Launch(state, side, lift));
        }

        if (!SpaceWar.Never)
        {
            Section("SHOOT SATELLITES DOWN");
            if (!w.Open(side)) detail(CostLineKind.Body, "Locked until we are down to " + Percent(SpaceWar.LosingShare) + " of our war will and behind, or the enemy does it first. Fragments go on hitting every country's satellites, and the first to do it loses score and war will.");
            if (!mayAll) detail(CostLineKind.Time, "The theatre's commander decides on it.");
            else if (!w.Open(side)) Arm("Release", "release", () => WorldSpace.Release(state, side));
            else
            {
                var with = WorldSpace.Shooters(state, w, side, at).OrderByDescending(x => x.Chance).ToList();
                var low = SpaceWar.Each.Where(SpaceWar.Low).ToList();
                Pick("At", GroundStation.Words(shot) + ", the enemy has " + w.Count(theirs, shot), step => shot = Step(low, shot, step));
                if (with.Count == 0) detail(CostLineKind.Time, "Nothing of ours can reach them now: it takes a ship at sea with SM-3, or a battery ashore.");
                else
                {
                    Item(with[0].Name + " fires, " + Percent(with[0].Chance) + " chance of a hit" + (with.Count > 1 ? " | " + (with.Count - 1) + " more in reach" : ""));
                    Arm("Fire", "fire", () => WorldSpace.Fire(state, side, shot));
                }
            }
            if (!SpaceWar.NoBurst && mayAll && WorldNuclear.Rules(state)?.Open(side) == true)
            {
                Section("A NUCLEAR BURST IN ORBIT");
                if (w.Burst is DateTime when) Item("One went off on " + MissileSite.At(when) + ".");
                detail(CostLineKind.Body, "What if: nobody has done it in a war. It destroys about two thirds of all satellites in low orbits, ours too, and it is the use of a nuclear weapon.");
                if (WorldSpace.Warheads(state, side).Any()) Arm("Burst", "burst", () => WorldSpace.Blast(state, side));
                else detail(CostLineKind.Time, "It takes a land-based nuclear missile that can be fired.");
            }
        }

        Section("GROUND STATIONS OF THE ENEMY");
        foreach (var g in WorldSpace.StationsOf(state, enemy)) Item(Station(w, g, at));
        detail(CostLineKind.Time, WorldSpace.Struck ? "Strike them from the same menus as a base: aircraft with a strike loadout, and land-attack missiles. A station is out of action for up to " + GroundStation.OutMost.ToString("0") + " hours." : "Ground stations cannot be struck in this campaign.");
        Section("OUR GROUND STATIONS");
        foreach (var g in WorldSpace.StationsOf(state, side)) Item(Station(w, g, at));

        Section("WHAT THE ENEMY KNOWS");
        detail(CostLineKind.Body, "As Dynamic Campaign Mod has it, the enemy plans with our ships' true places while his satellites work. He can also be made to plan only with what his own forces and satellites have found.");
        choose("The enemy", w.Hunted ? "has to find our ships" : "knows where our ships are", step => { said = armed = null; WorldScore.Change(state, x => x.Space.Hunted = !x.Space.Hunted); WorldSpace.Refresh(state); changed(); });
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
