using System;
using System.Collections.Generic;
using System.Linq;

namespace Sest.RuntimeFixes;

// F11, Situation: the fights that are coming, which of them the player takes,
// and the calm pace. WorldSituation.cs reads them, WorldCalm.cs acts on them.
internal static class SituationPage
{
    internal static string Signature(object state)
    {
        if (!(WorldCalm.Play(state) is CalmPlay p)) return "";
        DateTime at = WorldCalm.Now(state);
        return string.Join("|", at.Date.AddHours(at.Hour).Ticks, p.Calm, p.Compact, p.Asked.Ticks, string.Join(",", p.Picks.Select(k => string.Join("+", k.Ours) + (k.Left ? "-" : "=") + string.Join("+", k.Theirs))), p.Days.Count == 0 ? "" : p.Days[0], p.Tally.Values.Sum(), SpacePage.Signature(state));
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
        card("Yours", p.Picks.Count(k => !k.Left).ToString(), "taken on this board", 1);
        card("Pace", p.Calm ? "Calm" : "As now", p.Calm && p.Quiet(at) ? "quiet until " + p.Asked.AddHours(CalmPlay.GapHours).ToString("HH:mm") + " UTC" : p.Calm ? "only what matters stops the clock" : "every contact stops the clock", 2);

        // The same satellites, looks and reach by rank as on the Space page.
        var w = WorldSpace.War(state);
        int looks = w == null ? 0 : SpaceWar.AsksADay(WorldSpace.Rank(state)) - w.AskedToday(at);
        for (int i = 0; i < board.Count; i++)
        {
            var c = board[i];
            Section((i + 1) + ". " + c.Group.ToUpperInvariant() + (string.IsNullOrEmpty(c.Place) ? "" : ", " + c.Place.ToUpperInvariant()));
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
        choose("Battles", p.Compact ? "Compact" : "As now", step => Change(x => x.Compact = !x.Compact));
        detail(CostLineKind.Body, p.Compact
            ? "About " + BattleShape.MostASide + " ships and aircraft a side join, with one carrier group and one airfield each. Those in contact always do. Convoy escorts, surface actions, raids on a base and submarine barriers have an aim of their own."
            : "Everyone within reach joins, as Dynamic Campaign Mod has it.");

        if (p.Days.Count > 0 || p.Tally.Count > 0)
        {
            Section("WHAT YOUR COMMANDERS SETTLED");
            if (p.Summary() is string today) detail(CostLineKind.Body, "So far today: " + today);
            foreach (string day in p.Days) detail(CostLineKind.Body, day);
        }
    }
}
