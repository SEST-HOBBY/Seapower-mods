using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using AnchorChain;

namespace Sest.RuntimeFixes;

// The world moves on while a battle is fought (owner, 27 Dec 2026: "Missiles
// now do, but ships, aircraft and the campaign clock still wait").
//
// Dynamic Campaign Mod's clock stands still during a battle the player fights:
// a battle of three hours costs nobody a minute. Here, once DCM has brought the
// result in and before it builds the campaign map again, its own clock runs on
// by the hours fought, by its own CampaignSim.Advance in steps of a minute, as
// its fast-forward does (longer ones after more than three hours). So movement, fuel, arrivals, repairs, strikes, supply,
// weather and the enemy's plans all go by DCM's own rules, and nothing here
// moves a ship or lands a missile itself.
//
// - Those who fought have spent that time already. DCM put them where the
//   battle ended and took their aircraft's fuel, so they hold still, burn
//   nothing and open no new battle until the clock has caught up.
// - What DCM counts from the end of a battle (the hour in which the two sides
//   don't meet again, aircraft being turned round) is moved on with the clock,
//   or it would run out before the player is back on the map.
// - The clock stops where DCM stops it: at a new contact, two groups to sort, a
//   decided war. The rest of the time is then let go, except that missiles in
//   flight still fly it (SalvosFlyOn.cs), never both.
//
// Battles settled without the player take no time, as in DCM. For every DCM
// campaign, old saves too: nothing is added to a save. Every member is checked
// first; on a fault the clock stays where it got to, with one log line.
internal static class WorldMovesOn
{
    private const string HarmonyId = "io.github.sest-hobby.world-moves-on";
    private const string Retained = "the campaign clock stands still while a battle is fought, as Dynamic Campaign Mod has it";
    private const double LongestHours = 24, LongestSeconds = 20, Steps = 180;

    private sealed class Battle
    {
        internal object Sim, State;
        internal double Hours;
        internal HashSet<object> Fought;
        internal HashSet<object> Pairs;
        internal Dictionary<object, DateTime> Airframes;
    }

    private static MethodInfo leave, backOnMap, movers, advanceMover, updateFlight, canMeet, advance, tell;
    private static PropertyInfo clockStopped, decided;
    private static FieldInfo simState, now, playerSide, victoryShown, contact, merge, planEngagement, ourSide, theirSide, resultHours, squadrons, airframes, airframeUntil;
    private static KeyValuePair<FieldInfo, FieldInfo>[] pairs;
    private static object other, notice;
    private static bool bound, installed, stopped;
    private static Battle battle;
    private static HashSet<object> holding;

    internal static void Start(Assembly native) => DcmAttach.When(native, "the world moving on during a battle", a => { if (Bind(a)) Install(); }, Stop);

    private static void Stop(Exception ex)
    {
        holding = null;
        if (stopped) return;
        stopped = true;
        Api.LogFailure("the world moving on unavailable; " + Retained, ex);
    }

    private static FieldInfo F(Type t, string field, Type expected = null)
    {
        var f = t.GetField(field, Api.All);
        if (f == null || f.IsStatic || expected != null && f.FieldType != expected) throw new MissingMemberException("captured " + t.Name + "." + field + (expected == null ? "" : " : " + expected.Name));
        return f;
    }

    internal static bool Bind(Assembly a)
    {
        if (DcmAttach.Refusal(a, "the world moving on during a battle") is string refused)
        {
            Api.Log("the world moving on not installed: " + refused + "; " + Retained);
            return false;
        }
        Type D(string n) => Api.Type(a, "DynamicCampaignMod." + n);
        Type sim = D("Core.Sim.CampaignSim"), war = D("Core.State.CampaignState"), exit = D("Core.Sim.BattleExit"), plan = D("Core.State.BattlePlan"), mover = D("Core.State.Mover"),
            flight = D("Core.State.Flight"), battles = D("Core.Sim.Battles"), engagement = D("Core.State.Engagement"), squadron = D("Core.State.Squadron"), airframe = D("Core.State.Airframe"),
            kind = D("Core.State.MessageKind"), level = D("Core.State.MessageLevel"), at = D("Core.Geo.GeoPoint");
        Type readback = exit.GetNestedType("Readback", Api.All), result = exit.GetNestedType("Result", Api.All);
        leave = Api.Method(exit, "Leave", result, sim, plan, readback);
        backOnMap = Api.Method(D("Game.Session.BrokenObjectsWatch"), "AfterBattle", typeof(void), war);
        movers = Api.Method(battles, "Movers", typeof(IEnumerable<>).MakeGenericType(mover), plan, typeof(string));
        canMeet = Api.Method(battles, "CanMeet", typeof(bool), mover, mover, typeof(bool));
        advanceMover = Api.Method(D("Core.Sim.Movement"), "Advance", typeof(double), mover, typeof(double));
        updateFlight = Api.Method(D("Core.Sim.AirOperations"), "UpdateFlight", typeof(void), flight, typeof(double), typeof(double), typeof(bool));
        advance = Api.Method(sim, "Advance", typeof(void), typeof(DateTime));
        tell = war.GetMethods(Api.All).SingleOrDefault(m => m.Name == "Tell" && m.GetParameters().Select(p => p.ParameterType).SequenceEqual(new[] { typeof(string), typeof(string), kind, level, typeof(Nullable<>).MakeGenericType(at), typeof(int) }));
        if (tell == null) throw new MissingMethodException("CampaignState.Tell(side, text, kind, level, where, mover)");
        clockStopped = sim.GetProperty("ClockStopped", Api.All);
        if (clockStopped?.PropertyType != typeof(bool)) throw new MissingMemberException("CampaignSim.ClockStopped : Boolean");
        decided = war.GetProperty("Decided", Api.All);
        if (decided?.PropertyType != typeof(bool)) throw new MissingMemberException("CampaignState.Decided : Boolean");
        simState = F(sim, "State", war);
        now = F(war, "Now", typeof(DateTime)); playerSide = F(war, "PlayerSideId", typeof(string));
        victoryShown = F(war, "VictoryShown", typeof(bool));
        contact = F(war, "PendingEngagement", engagement); merge = F(war, "PendingMerge");
        planEngagement = F(plan, "Engagement", engagement);
        ourSide = F(engagement, "PlayerSideId", typeof(string)); theirSide = F(engagement, "EnemySideId", typeof(string));
        resultHours = F(result, "Hours", typeof(double));
        squadrons = F(war, "Squadrons", typeof(List<>).MakeGenericType(squadron)); airframes = F(squadron, "Airframes", typeof(List<>).MakeGenericType(airframe)); airframeUntil = F(airframe, "Until", typeof(DateTime));
        pairs = new[] { "Disengaged", "BrokeAway", "Fought" }.Select(n =>
        {
            FieldInfo list = F(war, n);
            if (!list.FieldType.IsGenericType || list.FieldType.GetGenericTypeDefinition() != typeof(List<>)) throw new MissingMemberException("CampaignState." + n + " : List");
            return new KeyValuePair<FieldInfo, FieldInfo>(list, F(list.FieldType.GetGenericArguments()[0], "Until", typeof(DateTime)));
        }).ToArray();
        other = Enum.Parse(kind, "Other"); notice = Enum.Parse(level, "Notice");
        return bound = true;
    }

    internal static void Install()
    {
        if (!bound || installed || stopped) return;
        Api.Hooks(leave, typeof(WorldMovesOn), nameof(BeforeResult), nameof(AfterResult), HarmonyId);
        Api.Hooks(advanceMover, typeof(WorldMovesOn), nameof(BeforeMove), null, HarmonyId);
        Api.Hooks(updateFlight, typeof(WorldMovesOn), nameof(BeforeFlight), null, HarmonyId);
        Api.Hooks(canMeet, typeof(WorldMovesOn), nameof(BeforeMeeting), null, HarmonyId);
        Api.Postfix(backOnMap, typeof(WorldMovesOn), nameof(BackOnMap), HarmonyId);
        installed = true;
        Api.Log("the world moving on installed: the campaign clock runs on by the time a battle you fight takes");
    }

    // SalvosFlyOn asks: does the clock move this war's missiles after the battle?
    internal static bool Takes(object state) => !stopped && battle != null && ReferenceEquals(battle.State, state);

    // Prefix on BattleExit.Leave(sim, plan, readback), which brings in a battle the player fought.
    internal static void BeforeResult(object __0)
    {
        battle = null;
        if (stopped || __0 == null) return;
        try
        {
            object state = simState.GetValue(__0);
            var pairsBefore = new HashSet<object>(ReferenceComparer.One);
            foreach (var list in pairs) foreach (object pair in (IEnumerable)list.Key.GetValue(state)) pairsBefore.Add(pair);
            var until = new Dictionary<object, DateTime>(ReferenceComparer.One);
            foreach (object a in Airframes(state)) until[a] = (DateTime)airframeUntil.GetValue(a);
            battle = new Battle { Sim = __0, State = state, Pairs = pairsBefore, Airframes = until };
        }
        catch (Exception ex) { battle = null; Stop(ex); }
    }

    internal static void AfterResult(object __1, object __result)
    {
        if (stopped || battle == null) return;
        try
        {
            object engagement = planEngagement.GetValue(__1);
            battle.Fought = new HashSet<object>(ReferenceComparer.One);
            foreach (FieldInfo side in new[] { ourSide, theirSide })
                foreach (object m in (IEnumerable)movers.Invoke(null, new[] { __1, side.GetValue(engagement) })) battle.Fought.Add(m);
            battle.Hours = Math.Min(LongestHours, (double)resultHours.GetValue(__result));
        }
        catch (Exception ex) { battle = null; Stop(ex); }
    }

    // DCM looks after its objects here, between the battle and the campaign map, and after a battle only.
    internal static void BackOnMap(object __0)
    {
        Battle b = battle;
        battle = null;
        if (stopped || b == null || !ReferenceEquals(b.State, __0) || !(b.Hours > 0)) return;
        double gone = 0;
        try { gone = Run(b); }
        catch (Exception ex) { Stop(ex); }
        SalvosFlyOn.Move(b.State, b.Hours - gone);
    }

    private static double Run(Battle b)
    {
        DateTime start = Now(b), end = start.AddHours(b.Hours);
        var moved = Stamps(b, start).ToList();
        TimeSpan all = end - start, step = TimeSpan.FromMinutes(Math.Max(1, all.TotalMinutes / Steps));
        foreach (var s in moved) s.Key.SetValue(s.Value, (DateTime)s.Key.GetValue(s.Value) + all);
        var watch = Stopwatch.StartNew();
        int steps = 0;
        holding = b.Fought;
        try
        {
            while (Now(b) < end && watch.Elapsed.TotalSeconds < LongestSeconds && !(bool)clockStopped.GetValue(b.Sim, null) && (!(bool)decided.GetValue(b.State, null) || (bool)victoryShown.GetValue(b.State)))
            {
                DateTime was = Now(b), next = was + step;
                advance.Invoke(b.Sim, new object[] { next < end ? next : end });
                if (Now(b) <= was) break;
                steps++;
            }
        }
        finally
        {
            holding = null;
            // Stopped early: what was moved on for the whole battle comes back by the rest.
            TimeSpan rest = end - Now(b);
            if (rest > TimeSpan.Zero) foreach (var s in moved) s.Key.SetValue(s.Value, (DateTime)s.Key.GetValue(s.Value) - rest);
        }
        DateTime at = Now(b);
        string why = at >= end ? "" : contact.GetValue(b.State) != null ? "a new contact" : merge.GetValue(b.State) != null ? "two groups that met" : (bool)decided.GetValue(b.State, null) ? "the end of the war" : "a stop of the clock";
        string took = Span(b.Hours);
        string line = why == "" ? "The battle took " + took + ", and the war went on meanwhile: it is now " + Clock(at) + "."
            : "The battle took " + took + ". The war went on meanwhile, until " + why + " at " + Clock(at) + ".";
        tell.Invoke(b.State, new[] { playerSide.GetValue(b.State), line, other, notice, null, 0 });
        Api.Log("the world moving on: " + Clock(start) + " to " + Clock(at) + " in " + steps + " steps, " + watch.ElapsedMilliseconds + " ms, " + b.Fought.Count + " groups and flights that fought held" + (why == "" ? "" : ", stopped by " + why));
        return (at - start).TotalHours;
    }

    // What the battle's result set to run out later than now.
    private static IEnumerable<KeyValuePair<FieldInfo, object>> Stamps(Battle b, DateTime start)
    {
        foreach (var list in pairs)
            foreach (object pair in (IEnumerable)list.Key.GetValue(b.State))
                if (!b.Pairs.Contains(pair)) yield return new KeyValuePair<FieldInfo, object>(list.Value, pair);
        foreach (object a in Airframes(b.State))
        {
            var until = (DateTime)airframeUntil.GetValue(a);
            if (until > start && until < DateTime.MaxValue.AddDays(-2) && (!b.Airframes.TryGetValue(a, out DateTime before) || before != until)) yield return new KeyValuePair<FieldInfo, object>(airframeUntil, a);
        }
    }

    private static IEnumerable<object> Airframes(object state)
    {
        foreach (object squadron in (IEnumerable)squadrons.GetValue(state))
            foreach (object a in (IEnumerable)airframes.GetValue(squadron)) yield return a;
    }

    private static DateTime Now(Battle b) => (DateTime)now.GetValue(b.State);
    private static string Clock(DateTime at) => at.ToString("HH:mm") + "Z";
    private static string Span(double hours)
    {
        int minutes = Math.Max(1, (int)Math.Round(hours * 60));
        return (minutes >= 60 ? minutes / 60 + " h" : "") + (minutes >= 60 && minutes % 60 > 0 ? " " : "") + (minutes % 60 > 0 ? minutes % 60 + " min" : "");
    }

    // Prefix on Movement.Advance(mover, hours): who fought holds still.
    internal static bool BeforeMove(object __0, ref double __result)
    {
        if (holding == null || !holding.Contains(__0)) return true;
        __result = 0;
        return false;
    }

    // Prefix on AirOperations.UpdateFlight: its fuel for these hours went in the battle.
    internal static bool BeforeFlight(object __0) => holding == null || !holding.Contains(__0);

    // Prefix on Battles.CanMeet(ours, enemy, fog): no new battle for those still in the last one.
    internal static bool BeforeMeeting(object __0, object __1, ref bool __result)
    {
        if (holding == null || !holding.Contains(__0) && !holding.Contains(__1)) return true;
        __result = false;
        return false;
    }

    private sealed class ReferenceComparer : IEqualityComparer<object>
    {
        internal static readonly ReferenceComparer One = new ReferenceComparer();
        bool IEqualityComparer<object>.Equals(object a, object b) => ReferenceEquals(a, b);
        int IEqualityComparer<object>.GetHashCode(object a) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(a);
    }
}
