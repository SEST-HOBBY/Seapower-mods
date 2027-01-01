using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Sest.RuntimeFixes;

// What the situation board (SituationPage.cs) shows: the two or three fights
// that are most likely to matter next, from what the player's side knows and
// nothing else. Read from Dynamic Campaign Mod's campaign; nothing is changed.
internal static class WorldSituation
{
    internal const double LookNm = 300, SameNm = 80, OldHours = 12;
    internal const int Most = 3;

    internal sealed class Case
    {
        internal int Id;                     // our leading group
        internal string Group, Place, Ours, Theirs, Who, Seen;
        internal bool His, Capital, Convoy;
        internal int Units;
        internal double Nm, Hours, Weight;
        internal object At;
        internal int Target;                 // the nearest enemy we know of: what a satellite look is for
        internal object TargetAt;
        internal string TargetName;
        internal double Old;                 // hours since he was seen
        internal List<int> OurIds, TheirIds; // whom a decision on this line is about
    }

    private static FieldInfo taskForces, now, playerSide, moverSide, moverId, moverName, moverPosition, ships, convoy, intelContacts, seen, position, contactKind, contactCount, contactSide, contactName, contactSpeed, messageSide, simBattles, simCatalog, hullUnit, contactMover;
    private static PropertyInfo atSea;
    private static MethodInfo intelOf, isSubmarine, commands, rankIndex, where, isCapital, commandOf;
    private static Type bound;

    internal static void Bind(Assembly a)
    {
        Type D(string n) => Api.Type(a, "DynamicCampaignMod.Core." + n);
        FieldInfo F(Type t, string n, Type expected = null) => WorldScore.F(t, n, expected);
        MethodInfo M(Type t, string n, Type returns, params Type[] parameters) => WorldScore.M(t, n, returns, parameters);
        Type state = D("State.CampaignState"), mover = D("State.Mover"), force = D("State.TaskForce"), hull = D("State.Hull"), contact = D("State.Contact"), intel = D("State.SideIntel"), point = D("Geo.GeoPoint"), sim = D("Sim.CampaignSim"), battles = D("Sim.Battles"),
            text = typeof(string), whole = typeof(int);
        taskForces = F(state, "TaskForces", typeof(List<>).MakeGenericType(force)); now = F(state, "Now", typeof(DateTime)); playerSide = F(state, "PlayerSideId", text);
        moverSide = F(mover, "SideId", text); moverId = F(mover, "Id", whole); moverName = F(mover, "Name", text); moverPosition = F(mover, "Position", point); ships = F(force, "Ships", typeof(List<>).MakeGenericType(hull)); convoy = F(force, "Convoy");
        atSea = force.GetProperty("AtSea", Api.All);
        if (atSea?.PropertyType != typeof(bool)) throw new MissingMemberException(force.FullName, "AtSea");
        intelContacts = F(intel, "Contacts", typeof(SortedDictionary<,>).MakeGenericType(whole, contact)); contactMover = F(contact, "MoverId", whole); seen = F(contact, "LastSeen", typeof(DateTime)); position = F(contact, "Position", point); contactKind = F(contact, "Kind"); contactCount = F(contact, "Count", whole);
        contactSide = F(contact, "SideId", text); contactName = F(contact, "Name", text); contactSpeed = F(contact, "SpeedKnots", typeof(double)); messageSide = F(D("State.SideMessage"), "SideId", text); simBattles = F(sim, "Battles", battles); simCatalog = F(sim, "Catalog");
        intelOf = M(state, "IntelOf", intel, text); commands = M(D("Sim.Career"), "Commands", typeof(bool), state, mover); commandOf = M(D("Sim.Career"), "CommandOf", text, state, mover); rankIndex = M(D("Sim.PlayerCommander"), "RankIndex", whole, state);
        where = M(battles, "Where", text, point); isCapital = M(D("Sim.BattleImportance"), "IsCapital", typeof(bool), D("Data.IUnitCatalog"), hull);
        hullUnit = F(hull, "UnitIni", text); isSubmarine = M(D("Data.IUnitCatalog"), "IsSubmarine", typeof(bool), text);
        bound = state;
    }

    private static void Ready(object state) { if (bound != state.GetType()) Bind(state.GetType().Assembly); }

    private static IEnumerable<object> Each(object list) => ((IEnumerable)list).Cast<object>();
    internal static object Forces(object state) { Ready(state); return taskForces.GetValue(state); }
    internal static object Position(object mover) => moverPosition.GetValue(mover);
    internal static string MessageSide(object message) => messageSide == null ? null : messageSide.GetValue(message) as string;
    internal static string Side(object state) { Ready(state); return playerSide.GetValue(state) as string; }
    internal static int Rank(object state) { Ready(state); return (int)rankIndex.Invoke(null, new[] { state }); }

    private static string Names(int ships, int submarines) => string.Join(" and ", new[] { ships == 0 ? null : CalmPlay.Number(ships, "ship"), submarines == 0 ? null : CalmPlay.Number(submarines, "submarine") }.Where(x => x != null));

    internal static List<Case> Board(object sim, object state)
    {
        Ready(state);
        DateTime at = (DateTime)now.GetValue(state);
        string side = playerSide.GetValue(state) as string;
        // Known, lately seen, and not in the air: flights are gone before one can decide on them.
        var enemies = Each(((IDictionary)intelContacts.GetValue(intelOf.Invoke(state, new object[] { side }))).Values).Where(c => contactKind.GetValue(c).ToString() != "Air" && (at - (DateTime)seen.GetValue(c)).TotalHours <= OldHours && (string)contactSide.GetValue(c) != side).ToList();
        var cases = new List<Case>();
        if (enemies.Count == 0) return cases;
        object battles = simBattles.GetValue(sim), catalog = simCatalog.GetValue(sim);
        var ours = Each(taskForces.GetValue(state)).Where(f => (string)moverSide.GetValue(f) == side && (bool)atSea.GetValue(f, null)).ToList();
        foreach (object f in ours)
        {
            object here = moverPosition.GetValue(f);
            var near = enemies.Select(c => new { c, nm = WorldCalm.Miles(here, position.GetValue(c)) }).Where(x => x.nm <= LookNm).OrderBy(x => x.nm).ToList();
            if (near.Count == 0) continue;
            var close = near.Where(x => x.nm <= near[0].nm + SameNm).Select(x => x.c).ToList();
            int subs = close.Count(c => contactKind.GetValue(c).ToString() == "Submarine"), surface = close.Where(c => contactKind.GetValue(c).ToString() != "Submarine").Sum(c => Math.Max(1, (int)contactCount.GetValue(c)));
            var hulls = Each(ships.GetValue(f)).ToList();
            int boats = hulls.Count(h => (bool)isSubmarine.Invoke(catalog, new[] { hullUnit.GetValue(h) }));
            bool his = (bool)commands.Invoke(null, new[] { state, f }), capital = hulls.Any(h => (bool)isCapital.Invoke(null, new[] { catalog, h })), merchants = convoy.GetValue(f) != null;
            double hours = BattleShape.HoursTo(near[0].nm, 20 + Math.Min(25, (double)contactSpeed.GetValue(near[0].c))), old = (at - (DateTime)seen.GetValue(near[0].c)).TotalHours;
            cases.Add(new Case
            {
                OurIds = ours.Where(x => WorldCalm.Miles(here, moverPosition.GetValue(x)) <= SameNm).Select(x => (int)moverId.GetValue(x)).ToList(), TheirIds = close.Select(c => (int)contactMover.GetValue(c)).ToList(),
                Target = (int)contactMover.GetValue(near[0].c), TargetAt = position.GetValue(near[0].c), TargetName = contactName.GetValue(near[0].c) as string, Old = old,
                Id = (int)moverId.GetValue(f), Group = moverName.GetValue(f) as string, His = his, Capital = capital, Convoy = merchants, Nm = near[0].nm, Hours = hours, At = here, Units = hulls.Count + surface + subs,
                Ours = Names(hulls.Count - boats, boats) + (merchants ? ", a convoy" : capital ? ", with a carrier or capital ship" : ""), Who = his ? "your command" : commandOf.Invoke(null, new[] { state, f }) as string ?? "another commander",
                Theirs = Names(surface, subs),
                Seen = old < 1 ? "seen within the hour" : "last seen " + CalmPlay.Number((int)Math.Round(old), "hour") + " ago",
                Weight = BattleShape.Weight(his, capital, merchants, surface + subs, near[0].nm)
            });
        }
        // One line for groups that sail together: the one that matters most.
        var board = new List<Case>();
        foreach (var c in cases.OrderByDescending(c => c.Weight).ThenBy(c => c.Id))
        {
            if (board.Any(b => WorldCalm.Miles(b.At, c.At) <= SameNm)) continue;
            c.Place = where.Invoke(battles, new[] { c.At }) as string;
            board.Add(c);
            if (board.Count == Most) break;
        }
        return board;
    }
}
