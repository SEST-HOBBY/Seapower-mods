using System;
using System.Collections.Generic;
using System.Linq;

namespace Sest.RuntimeFixes;

// F11, Situation: the fights that are coming, which of them the player takes,
// the action zones and the calm pace. WorldSituation.cs reads them, WorldCalm.cs
// and WorldZones.cs act on them.
internal static class SituationPage
{
    internal static string Signature(object state)
    {
        if (!(WorldCalm.Play(state) is CalmPlay p)) return "";
        DateTime at = WorldCalm.Now(state);
        return string.Join("|", at.Date.AddHours(at.Hour).Ticks, p.Calm, p.Compact, p.Asked.Ticks, string.Join(",", p.Picks.Select(k => string.Join("+", k.Ours) + (k.Left ? "-" : "=") + string.Join("+", k.Theirs))), p.Days.Count == 0 ? "" : p.Days[0], p.Tally.Values.Sum(), SpacePage.Signature(state), WorldZones.Signature(state));
    }

    // False with the reason where there is no such page.
    internal static bool Page(object sim, object state, Action<string, string, string, int> card, Action<CostLineKind, string> summary, Action<CostLineKind, string> detail, Action<string, string, Action<int>> choose, Action changed, out string reason)
    {
        reason = "The situation board belongs to Global Command Operations.";
        if (state == null || !WorldNuclear.InWorld(state)) return false;
        reason = "The calm pace of this campaign is switched off, or could not be read.";
        if (sim == null || !(WorldCalm.Play(state) is CalmPlay p)) return false;
        try { Draw(sim, state, p, card, detail, choose, changed); return true; }
        catch (Exception ex) { WorldCalm.Stop(ex); return false; }
    }

    private static void Draw(object sim, object state, CalmPlay p, Action<string, string, string, int> card, Action<CostLineKind, string> detail, Action<string, string, Action<int>> choose, Action changed)
    {
        DateTime at = WorldCalm.Now(state);
        void Section(string text) => detail(CostLineKind.Section, text);
        void Item(string text) => detail(CostLineKind.Item, text);
        void Change(Action<CalmPlay> how) { WorldScore.Change(state, s => how(s.Calm)); changed(); }

        var board = WorldSituation.Board(sim, state);
        card("Coming fights", board.Count == 0 ? "None" : board.Count.ToString(), board.Count == 0 ? "nothing known near our ships" : "the ones that matter most", 0);
        if (WorldZones.Of(state) is ActionZones z0 && (z0.Count > 0 || z0.Zones.Count > 0)) card("Action zones", z0.Zones.Count.ToString(), z0.Zones.Count(z => z.Phase == ActionZones.Phase.Open) + " to decide, " + z0.Zones.Count(z => z.Phase == ActionZones.Phase.Taken) + " yours", 1);
        else card("Yours", p.Picks.Count(k => !k.Left).ToString(), "taken on this board", 1);
        card("Pace", p.Calm ? "Calm" : "As now", p.Calm && p.Quiet(at) ? "quiet until " + p.Asked.AddHours(CalmPlay.GapHours).ToString("HH:mm") + " UTC" : p.Calm ? "only what matters stops the clock" : "every contact stops the clock", 2);

        // The same satellites, looks and reach by rank as on the Space page.
        var w = WorldSpace.War(state);
        int looks = w == null ? 0 : SpaceWar.AsksADay(WorldSpace.Rank(state)) - w.AskedToday(at);
        var zones = WorldZones.Of(state);
        if (zones != null) Zones(sim, state, zones, w, looks, at, Section, Item, detail, choose, changed);
        for (int i = 0; i < board.Count; i++)
        {
            var c = board[i];
            // Names as they are written: a heading all in capitals is set in lower case by the page (PageBoardRules.Sentence).
            Section((i + 1) + ". " + c.Group + (string.IsNullOrEmpty(c.Place) ? "" : ", " + c.Place));
            Item("Ours: " + c.Ours + " | " + c.Who);
            Item("Against: " + c.Theirs + " | " + c.Nm.ToString("0") + " nm away, " + c.Seen);
            Item("It could come " + BattleShape.When(c.Hours) + " | a " + BattleShape.Size(c.Units) + " battle");
            if (w != null)
            {
                string place = "c:" + c.Target;
                if (w.Asks.FirstOrDefault(a => a.Name != null && a.Place == place) is SpaceWar.Ask coming) Item("Satellite pictures of them on " + MissileSite.At(coming.At));
                else if (looks > 0 && c.Old >= 1) choose("Satellite look", looks + (looks == 1 ? " look" : " looks") + " left today: right arrow to order", step =>
                {
                    if (step < 0) return;
                    double[] spot = WorldCalm.Spot(c.TargetAt);
                    WorldSpace.AskFor(state, new SpaceWar.Ask { Place = place, Name = "the last known place of " + (c.TargetName ?? "a contact"), Lat = spot[0], Lon = spot[1] });
                    changed();
                });
            }
            choose("This fight is", p.Choice(c.OurIds, c.TheirIds), step => Change(x => x.Choose(c.OurIds, c.TheirIds, step, at)));
        }
        if (board.Count == 0) detail(CostLineKind.Body, "No enemy ship or submarine that we know of is within " + WorldSituation.LookNm.ToString("0") + " nm of our ships at sea. Look again in some hours.");

        if (w != null)
        {
            string side = WorldSituation.Side(state), enemy = CampaignScore.Other(side);
            List<string> ours = WorldSpace.Nations(state, side), theirs = WorldSpace.Nations(state, enemy);
            Section("WHO CAN SEE WHOM");
            Item("Our satellites over the sea | " + SpaceWar.Words(w.Eyes(side, ours, at)));
            Item("The enemy's | " + SpaceWar.Words(w.Eyes(enemy, theirs, at)) + " | " + (w.Blind(enemy, theirs, at) ? "he has lost sight of our ships" : w.Hunted ? "he has to find our ships" : "he knows where our ships are"));
            detail(CostLineKind.Body, "F11, Space has the orders to change that." + (looks > 0 ? "" : " You have asked for all the looks you may have in a day."));
        }

        Section("HOW THIS CAMPAIGN IS PLAYED");
        choose("Pace", p.Calm ? "Calm" : "As now", step => { WorldCalm.SetPace(state, !p.Calm); changed(); });
        detail(CostLineKind.Body, p.Calm
            ? "Ships against ships, carriers, landings and large air battles stop the clock. Commanders settle the small ones: they may lose aircraft without asking you, but never knowingly a ship. For " + CalmPlay.GapHours.ToString("0") + " hours after each contact you were asked about, only the most important ones come to you."
            : "Every contact of your own forces stops the clock, as Dynamic Campaign Mod has it.");
        if (WorldSkip.Running && !WorldNuclear.InTutorial(state)) detail(CostLineKind.Body, "To let a day go by, press FAST-FORWARD at the top right, then Forward a day. It stops when something needs you, and sums up the day at the end." + (WorldWeek.Running ? " Forward a week does the same for seven days, with standing orders for your staff." : ""));
        choose("Battles", p.Compact ? "Compact" : "As now", step => Change(x => x.Compact = !x.Compact));
        detail(CostLineKind.Body, p.Compact
            ? "About " + BattleShape.MostASide + " ships and aircraft a side join, with one carrier group and one airfield each. Those in contact always do. Convoy escorts, surface actions, raids on a base and submarine barriers have an aim of their own."
            : "Everyone within reach joins, as Dynamic Campaign Mod has it.");
        if (zones != null) Settings(state, zones, detail, choose, changed);

        if (p.Days.Count > 0 || p.Tally.Count > 0)
        {
            Section("WHAT YOUR COMMANDERS SETTLED");
            if (p.Summary() is string today) detail(CostLineKind.Body, "So far today: " + today);
            foreach (string day in p.Days) detail(CostLineKind.Body, day);
        }
    }

    // ---- Action zones (ZoneRules.cs) ---------------------------------------------------

    private static void Zones(object sim, object state, ActionZones all, SpaceWar w, int looks, DateTime at, Action<string> section, Action<string> item, Action<CostLineKind, string> detail, Action<string, string, Action<int>> choose, Action changed)
    {
        if (all.Count == 0 && all.Zones.Count == 0) return;
        foreach (var z in all.Zones.ToList())
        {
            section("Action zone " + z.Name + ", " + z.Where);
            item(ActionZones.Story(z) + " | " + z.Nm.ToString("0") + " nm from our nearest forces when it was reported");
            item("His strength: " + ActionZones.Estimate(z));
            if (w != null && !z.Known)
            {
                if (z.Look != default) item("Satellite pictures of it on " + MissileSite.At(z.Look));
                else if (looks > 0) choose("Look first", looks + (looks == 1 ? " look" : " looks") + " left today: right arrow to order", step => { if (step > 0) { WorldZones.Look(state, z); changed(); } });
            }
            if (z.Phase == ActionZones.Phase.Open)
            {
                choose("How we go in", ActionZones.WayWords(z.Way, z.Foe), step => { WorldScore.Change(state, s => z.Way = z.Ways[ActionZones.Turn(z.Ways.IndexOf(z.Way), step, z.Ways.Count)]); changed(); });
                detail(CostLineKind.Body, ActionZones.Terms(z, z.Way) + " Worth " + ActionZones.Reward(z, z.Way) + " points.");
                choose("Take it", "open until " + MissileSite.At(z.Until) + ": right arrow to take it", step => { if (step > 0) { WorldZones.Decide(state, z, true); changed(); } });
                choose("Or not", "right: leave it to others, left: let it go", step => { if (step > 0) WorldZones.Decide(state, z, false); else WorldZones.LetGo(state, z); changed(); });
            }
            else if (z.Phase == ActionZones.Phase.Left) item("Left to the other commanders until " + MissileSite.At(z.Until));
            else { item("Yours: " + ActionZones.WayWords(z.Way, z.Foe)); item(WorldZones.Progress(sim, state, z)); }
        }
        if (all.Zones.Count == 0) { section("ACTION ZONES"); detail(CostLineKind.Body, "None for now. " + (all.Next > at ? "The next one is reported on " + MissileSite.At(all.Next) + " at the earliest." : "The next one is reported as the clock runs.")); }
    }

    private static void Settings(object state, ActionZones all, Action<CostLineKind, string> detail, Action<string, string, Action<int>> choose, Action changed)
    {
        void Row(string label, string[] words, int value, Action<ActionZones, int> set) => choose(label, words[value], step => { WorldScore.Change(state, s => set(s.Zones, ActionZones.Turn(value, step, words.Length))); changed(); });
        detail(CostLineKind.Section, "ACTION ZONES, AS YOU LIKE THEM");
        Row("Action zones", ActionZones.Counts, all.Count, (a, v) => a.Count = v);
        if (all.Count == 0) { detail(CostLineKind.Body, "Places within reach where something is at stake, each with an enemy of its own. You pick which to fight for, and how."); return; }
        int stage = WorldZones.Stage(state, all);
        Row("His strength", ActionZones.Strengths, all.Strength, (a, v) => a.Strength = v);
        Row("He may send", ActionZones.Senders, all.Sender, (a, v) => a.Sender = v);
        Row("Escalation", ActionZones.Growths, all.Growth, (a, v) => a.Growth = v);
        Row("A new one", ActionZones.Everies.Select(d => d == 1 ? "every day" : "every " + d + " days").ToArray(), Math.Max(0, Array.IndexOf(ActionZones.Everies, all.Every)), (a, v) => a.Every = ActionZones.Everies[v]);
        detail(CostLineKind.Body, "For the zones to come. He sends now: " + ActionZones.Stages[stage] + ". Strength is measured against your strongest group. A zone you lose or let go makes him stronger in those waters, a zone you win makes him weaker there.");
        if (all.Won + all.Lost + all.Passed > 0) detail(CostLineKind.Body, "So far: " + all.Won + " won, " + all.Lost + " lost, " + all.Passed + " let go.");
        foreach (string line in all.Ended) detail(CostLineKind.Body, line);
    }
}
