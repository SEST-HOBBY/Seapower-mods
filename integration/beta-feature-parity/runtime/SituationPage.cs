using System;
using System.Collections.Generic;
using System.Linq;

namespace Sest.RuntimeFixes;

// F11, Situation: what needs the player (a coming fight, an action zone to
// decide), the other fights that are coming, and what commanders settled. The
// calm pace and the rules of the action zones are on Campaign. WorldSituation.cs
// reads the fights and zones, WorldCalm.cs and WorldZones.cs act on them.
internal static class SituationPage
{
    private const string ZoneKey = "zone:";

    internal static string Signature(object state)
    {
        if (!(WorldCalm.Play(state) is CalmPlay p)) return "";
        DateTime at = WorldCalm.Now(state);
        return string.Join("|", at.Date.AddHours(at.Hour).Ticks, p.Calm, p.Compact, p.Asked.Ticks, string.Join(",", p.Picks.Select(k => string.Join("+", k.Ours) + (k.Left ? "-" : "=") + string.Join("+", k.Theirs))), p.Days.Count == 0 ? "" : p.Days[0], p.Tally.Values.Sum(), SpacePage.Signature(state), WorldZones.Signature(state));
    }

    // False with the reason where there is no board.
    internal static bool Page(object sim, object state, CampaignCosts.CostView v, out string reason)
    {
        reason = "The situation board belongs to Global Command Operations.";
        if (state == null || !WorldNuclear.InWorld(state)) return false;
        reason = "The calm pace of this campaign is switched off, or could not be read.";
        if (sim == null || !(WorldCalm.Play(state) is CalmPlay p)) return false;
        try { Draw(sim, state, p, v); return true; }
        catch (Exception ex) { WorldCalm.Stop(ex); return false; }
    }

    private static void Draw(object sim, object state, CalmPlay p, CampaignCosts.CostView v)
    {
        DateTime at = WorldCalm.Now(state);
        var board = WorldSituation.Board(sim, state);
        string side = WorldSituation.Side(state);
        // The same satellites, looks and reach by rank as on the Orders page.
        var w = WorldSpace.War(state);
        int looks = w == null ? 0 : SpaceWar.AsksADay(WorldSpace.Rank(state)) - w.AskedToday(at);
        var zones = WorldZones.Of(state);
        var open = zones == null ? new List<ActionZones.Zone>() : zones.Zones.Where(z => z.Phase == ActionZones.Phase.Open).ToList();
        var now = board.Where(c => Undecided(p, c)).ToList(); var rest = board.Where(c => !Undecided(p, c)).ToList();
        var until = WorldRules.Until(state);

        int needs = now.Count + open.Count + (until == null ? 0 : 1);
        v.AddCard("Needs you", needs == 0 ? "Nothing" : needs.ToString(), needs == 0 ? null : string.Join(", ", new[] { Count(now.Count, "fight", "fights"), Count(open.Count, "action zone", "action zones"), until == null ? null : "the rules" }.Where(x => x != null)), needs == 0 ? 2 : 1);
        v.AddCard("Fights coming", board.Count == 0 ? "None" : board.Count.ToString(), board.Count == 0 ? "known near our ships" : p.Calm && p.Quiet(at) ? "only the gravest until " + p.Asked.AddHours(CalmPlay.GapHours).ToString("HH:mm") + " UTC" : "the ones that matter most", 2);
        SpacePage.Card(v, state, side);

        v.AddHeading("NEEDS YOU", needs == 0 ? "nothing now" : needs.ToString());
        if (until is DateTime last) v.AddChoice(new PageChoice { Label = "The rules of this campaign", Note = "How strong the enemy is and how often he comes. Open until " + MissileSite.At(last) + ", then fixed." }.Button("Look at them", () => { WorldOperations.Open("Campaign"); v.Changed(); }));
        foreach (var c in now) Fight(state, p, v, c, w, looks, at);
        foreach (var z in open) v.AddChoice(new PageChoice { Label = "Action zone " + z.Name + ", " + z.Where, Note = "His strength: " + ActionZones.Estimate(z) + ". Open until " + MissileSite.At(z.Until) + ". Worth " + ActionZones.Reward(z, z.Way) + " points." }.Button("Look at it", () => { PageOrders.Show(ZoneKey + z.Name); v.Changed(); }));
        if (board.Count == 0) v.AddDetail(CostLineKind.Body, "No enemy ship or submarine that we know of is within " + WorldSituation.LookNm.ToString("0") + " nm of our ships at sea. Look again in some hours.");

        if (rest.Count > 0) v.AddHeading("OTHER FIGHTS COMING", rest.Count.ToString());
        foreach (var c in rest) Fight(state, p, v, c, w, looks, at);

        if (zones != null && (zones.Count > 0 || zones.Zones.Count > 0))
        {
            var others = zones.Zones.Where(z => z.Phase != ActionZones.Phase.Open).ToList();
            v.AddHeading("ACTION ZONES", others.Count(z => z.Phase == ActionZones.Phase.Taken) is int mine && mine > 0 ? mine + (mine == 1 ? " is yours" : " are yours") : zones.Zones.Count == 0 ? "none for now" : null, others.Count == 0);
            foreach (var z in others)
                v.AddChoice(new PageChoice { Label = "Action zone " + z.Name + ", " + z.Where, Note = z.Phase == ActionZones.Phase.Left ? "Left to the other commanders until " + MissileSite.At(z.Until) + "." : "Yours: " + ActionZones.WayWords(z.Way, z.Foe) + ". " + WorldZones.Progress(sim, state, z) }.Button("Look at it", () => { PageOrders.Show(ZoneKey + z.Name); v.Changed(); }));
            if (zones.Zones.Count == 0) v.AddDetail(CostLineKind.Body, zones.Next > at ? "The next one is reported on " + MissileSite.At(zones.Next) + " at the earliest." : "The next one is reported as the clock runs.");
            if (zones.Won + zones.Lost + zones.Passed > 0) v.AddDetail(CostLineKind.Body, "So far: " + zones.Won + " won, " + zones.Lost + " lost, " + zones.Passed + " let go.");
            foreach (string line in zones.Ended) v.AddDetail(CostLineKind.Body, line);
        }
    }

    private static string Count(int n, string one, string many) => n == 0 ? null : n == 1 ? "one " + one : n + " " + many;
    private static bool Undecided(CalmPlay p, WorldSituation.Case c) => p.Find(c.OurIds, c.TheirIds, false) == null && p.Find(c.OurIds, c.TheirIds, true) == null;

    private static void Fight(object state, CalmPlay p, CampaignCosts.CostView v, WorldSituation.Case c, SpaceWar w, int looks, DateTime at)
    {
        string place = "c:" + c.Target;
        var coming = w?.Asks.FirstOrDefault(a => a.Name != null && a.Place == place);
        var row = new PageChoice
        {
            Label = c.Group + (string.IsNullOrEmpty(c.Place) ? "" : ", " + c.Place),
            Note = "Against " + c.Theirs + ", " + c.Nm.ToString("0") + " nm away, " + c.Seen + ". It could come " + BattleShape.When(c.Hours) + ", a " + BattleShape.Size(c.Units) + " battle. Ours: " + c.Ours + ", " + c.Who + "." + (coming == null ? "" : " Satellite pictures of them on " + MissileSite.At(coming.At) + "."),
        };
        // 0 decided when it comes, 1 his, 2 left: as CalmPlay.Choose steps through them.
        int now = p.Find(c.OurIds, c.TheirIds, false) != null ? 1 : p.Find(c.OurIds, c.TheirIds, true) != null ? 2 : 0;
        void To(int what) { WorldScore.Change(state, s => s.Calm.Choose(c.OurIds, c.TheirIds, what - now, at)); v.Changed(); }
        row.Value = now == 0 ? null : p.Choice(c.OurIds, c.TheirIds);
        if (now != 1) row.Button("I take it", () => To(1), now == 0);
        if (now != 2) row.Button("Leave it", () => To(2));
        if (now != 0) row.Button("Ask me then", () => To(0));
        if (coming == null && looks > 0 && c.Old >= 1) row.Button("Satellite look", () =>
        {
            double[] spot = WorldCalm.Spot(c.TargetAt);
            PageOrders.Say(WorldSpace.AskFor(state, new SpaceWar.Ask { Place = place, Name = "the last known place of " + (c.TargetName ?? "a contact"), Lat = spot[0], Lon = spot[1] }));
            v.Changed();
        });
        v.AddChoice(row);
    }

    // ---- One action zone, on a page of its own (ZoneRules.cs) --------------------------

    internal static PageOrder Zone(object sim, object state)
    {
        string key = PageOrders.Open;
        if (key == null || !key.StartsWith(ZoneKey, StringComparison.Ordinal) || WorldCalm.Play(state) == null) return null;
        var z = WorldZones.Of(state)?.Zones.FirstOrDefault(x => ZoneKey + x.Name == key);
        return new PageOrder { Key = key, Title = z == null ? "Action zone" : "Action zone " + z.Name + ", " + z.Where, Draw = v =>
        {
            if (z == null) { v.AddDetail(CostLineKind.Body, "This action zone is over."); return; }
            try { Zone(sim, state, z, v); }
            catch (Exception ex) { WorldCalm.Stop(ex); v.AddDetail(CostLineKind.Body, "The situation board has stopped. The log says why."); }
        } };
    }

    private static void Zone(object sim, object state, ActionZones.Zone z, CampaignCosts.CostView v)
    {
        DateTime at = WorldCalm.Now(state);
        var w = WorldSpace.War(state);
        int looks = w == null ? 0 : SpaceWar.AsksADay(WorldSpace.Rank(state)) - w.AskedToday(at);
        void Item(string text) => v.AddDetail(CostLineKind.Item, text);
        Item(ActionZones.Story(z) + " | " + z.Nm.ToString("0") + " nm from our nearest forces when it was reported");
        if (w != null && !z.Known && z.Look == default && looks > 0) v.AddChoice(new PageChoice { Label = "His strength", Value = ActionZones.Estimate(z), Note = SpacePage.Looks(looks) }.Button("Satellite look", () => { WorldZones.Look(state, z); v.Changed(); }));
        else Item("His strength: " + ActionZones.Estimate(z));
        if (w != null && !z.Known && z.Look != default) Item("Satellite pictures of it on " + MissileSite.At(z.Look));
        if (z.Phase == ActionZones.Phase.Open)
        {
            var words = z.Ways.Select(x => ActionZones.WayWords(x, z.Foe)).ToList();
            v.AddChoice(new PageChoice { Label = "How we go in", Value = ActionZones.WayWords(z.Way, z.Foe), Names = words, More = z.Ways.Select(x => ActionZones.Reward(z, x) + " points").ToList(), Now = z.Ways.IndexOf(z.Way), Form = true, Long = true, Set = i => { WorldScore.Change(state, s => z.Way = z.Ways[i]); v.Changed(); } });
            v.AddDetail(CostLineKind.Body, ActionZones.Terms(z, z.Way) + " Worth " + ActionZones.Reward(z, z.Way) + " points.");
            void Decide(Action how, string said) { how(); PageOrders.Done(said); v.Changed(); }
            v.AddChoice(new PageChoice { Label = "", Form = true, Note = "Open until " + MissileSite.At(z.Until) + ". After that it counts as let go." }
                .Button("Take it", () => Decide(() => WorldZones.Decide(state, z, true), "Action zone " + z.Name + " is yours."), true)
                .Button("Leave it to others", () => Decide(() => WorldZones.Decide(state, z, false), "Action zone " + z.Name + " is left to the other commanders."))
                .Button("Let it go", () => Decide(() => WorldZones.LetGo(state, z), "Action zone " + z.Name + " has been let go.")));
        }
        else if (z.Phase == ActionZones.Phase.Left) Item("Left to the other commanders until " + MissileSite.At(z.Until));
        else { Item("Yours: " + ActionZones.WayWords(z.Way, z.Foe)); Item(WorldZones.Progress(sim, state, z)); }
    }

    // ---- What commanders settled, and the choices on Campaign ----------------------------

    internal static void Settled(CampaignCosts.CostView v, object state)
    {
        if (!(WorldCalm.Play(state) is CalmPlay p) || p.Days.Count == 0 && p.Tally.Count == 0) return;
        string today = p.Summary();
        v.AddHeading("WHAT YOUR COMMANDERS SETTLED", today != null ? "today" : p.Days.Count == 1 ? "one day" : p.Days.Count + " days", true);
        if (today != null) v.AddDetail(CostLineKind.Body, "So far today: " + today);
        foreach (string day in p.Days) v.AddDetail(CostLineKind.Body, day);
    }

    // Of the war's rules (WorldRules.cs): the action zones.
    internal static void Rules(CampaignCosts.CostView v, object state)
    {
        if (WorldCalm.Play(state) == null || !(WorldZones.Of(state) is ActionZones all)) return;
        void Row(string label, string[] words, int value, Action<ActionZones, int> set) => WorldRules.Row(v, state, label, words, value, i => WorldScore.Change(state, s => set(s.Zones, i)));
        Row("Action zones", ActionZones.Counts, all.Count, (a, n) => a.Count = n);
        if (all.Count > 0)
        {
            Row("His strength there", ActionZones.Strengths, all.Strength, (a, n) => a.Strength = n);
            Row("What he may send", ActionZones.Senders, all.Sender, (a, n) => a.Sender = n);
            Row("Escalation", ActionZones.Growths, all.Growth, (a, n) => a.Growth = n);
            Row("A new one", ActionZones.Everies.Select(d => d == 1 ? "every day" : "every " + d + " days").ToArray(), Math.Max(0, Array.IndexOf(ActionZones.Everies, all.Every)), (a, n) => a.Every = ActionZones.Everies[n]);
        }
        v.AddDetail(CostLineKind.Time, "Action zones are places within reach where something is at stake, each with an enemy of its own. You pick which to fight for, and how." + (all.Count == 0 ? "" : " He sends now: " + ActionZones.Stages[WorldZones.Stage(state, all)] + ". A zone you lose or let go makes him stronger in those waters, a zone you win makes him weaker there."));
    }

    internal static void Habits(CampaignCosts.CostView v, object state)
    {
        if (!(WorldCalm.Play(state) is CalmPlay p)) return;
        v.AddChoice(new PageChoice { Label = "Pace", Value = p.Calm ? "Calm" : "As now", Names = new[] { "Calm", "As now" }, Now = p.Calm ? 0 : 1, Set = i => { WorldCalm.SetPace(state, i == 0); v.Changed(); }, Note = p.Calm
            ? "Ships against ships, carriers, landings and large air battles stop the clock. Commanders settle the small ones: they may lose aircraft without asking you, but never knowingly a ship. For " + CalmPlay.GapHours.ToString("0") + " hours after each contact you were asked about, only the most important ones come to you."
            : "Every contact of your own forces stops the clock, as Dynamic Campaign Mod has it." });
        v.AddChoice(new PageChoice { Label = "Battles", Value = p.Compact ? "Compact" : "As now", Names = new[] { "Compact", "As now" }, Now = p.Compact ? 0 : 1, Set = i => { WorldScore.Change(state, s => s.Calm.Compact = i == 0); v.Changed(); }, Note = p.Compact
            ? "About " + BattleShape.MostASide + " ships and aircraft a side join, with one carrier group and one airfield each. Those in contact always do. Convoy escorts, surface actions, raids on a base and submarine barriers have an aim of their own."
            : "Everyone within reach joins, as Dynamic Campaign Mod has it." });
        if (WorldSkip.Running && !WorldNuclear.InTutorial(state)) v.AddDetail(CostLineKind.Time, "To let a day go by, press FAST-FORWARD at the top right, then Forward a day. It stops when something needs you, and sums up the day at the end." + (WorldWeek.Running ? " Forward a week does the same for seven days, with standing orders for your staff." : ""));
    }
}
