using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Sest.RuntimeFixes;

// Friendly forces in a Global Command Operations battle are the player's to
// command (owner, 26 Dec 2026, on a battle off Cyprus lost through three
// Israeli missile boats and six F-16s he could give no order to: "They should
// be able to be controlled by me ... Unless some specific reason, or they're
// on some actual tasking").
//
// In a Career, Dynamic Campaign Mod marks every unit of the player's side
// outside his own command (BattleSides.Mark, BattleUnit.Allied) and the
// mission writer puts the marked ones on a third side, "Allied forces", run by
// DCM's battle AI. DCM's own switch for it, Options > Battles > "Command every
// ally yourself", gives the player all of them, convoys and strikes too.
//
// Here the mark is taken off again after Mark, for every force that is not on
// a planned task (WorldBattleCommandRules.cs). An unmarked unit takes the way
// DCM's own switch gives it: the player's side in the mission, and its kills
// are his. CommandBattles.AlliedIn, which tags
// the groups YOURS or BESIDE YOU before the battle, is filtered by the same
// rule, and the two lines DCM words from it are put right. The campaign is
// untouched: after the battle each force is back under its own commander.
//
// GCO campaigns only; DCM's battle tests and its own switch are left alone.
// Every member is checked before the hooks go in; on any fault DCM marks the
// units as it ships, with one log line.
internal static class WorldBattleCommand
{
    private const string HarmonyId = "io.github.sest-hobby.world-battle-command";
    private const string Feature = "command of friendly forces";
    private const string Retained = "Dynamic Campaign Mod's AI commands the friendly forces outside your own command, unless you tick \"Command every ally yourself\" in its Options";
    private const string Prefix = "DynamicCampaignMod.";

    private static bool installed, stopped;
    private static string lastLine;

    private static Type taskForceType, flightType, airTaskType;
    private static MethodInfo mark, alliedIn, besideYou, joinLine, destinationOf, fieldsStood;
    private static FieldInfo planUnits, planTest, planEngagement, playerSide, stateDefinition, stateCommand, definitionId, simState, simAir, simBattles,
        uAllied, uTag, uSide, uKind, uTaskForce, uFlight, uHull, uAshoreShip, uBaseId, uHomeTag, uGroupName, hullId,
        mId, mName, mMission, missionKind, convoy, returning, airlift, rebase, hops, frontSupport,
        commandMemory, memoryTasks, taskMover, airMission, airBase, homeGroup, homeBase, baseId;

    internal static void Start(Assembly native)
    {
        try { DcmAttach.When(native, Feature, Install, Stop); }
        catch (Exception ex) { Stop(ex); }
    }

    private static void Stop(Exception ex)
    {
        bool first = !stopped;
        stopped = true;
        if (first) Api.LogFailure(Feature + " unavailable; " + Retained, ex);
    }

    private static FieldInfo F(Type t, string name, Type expected = null)
    {
        var f = t.GetField(name, Api.All);
        if (f == null || f.IsStatic || (expected != null && f.FieldType != expected)) throw new MissingMemberException("captured " + t.Name + "." + name);
        return f;
    }

    private static MethodInfo M(Type t, string name, bool isStatic, Type returns, params Type[] args)
    {
        var m = t.GetMethod(name, Api.All, null, args, null);
        if (m == null || m.IsStatic != isStatic || m.ReturnType != returns) throw new MissingMemberException("captured " + t.Name + "." + name);
        return m;
    }

    internal static void Bind(Assembly a)
    {
        if (DcmAttach.Refusal(a, "command of friendly forces") is string refused) throw new InvalidOperationException(refused);
        Type T(string name) => a.GetType(Prefix + name, true);
        var state = T("Core.State.CampaignState");
        var plan = T("Core.State.BattlePlan");
        var unit = T("Core.State.BattleUnit");
        var engagement = T("Core.State.Engagement");
        var mover = T("Core.State.Mover");
        var mission = T("Core.State.GroupMission");
        var kind = T("Core.State.MissionKind");
        var hull = T("Core.State.Hull");
        var command = T("Core.State.CommandTree");
        var sim = T("Core.Sim.CampaignSim");
        var air = T("Core.Sim.AirOperations");
        var battles = T("Core.Sim.Battles");
        var home = T("Core.Sim.Home");
        var definition = T("Core.Data.CampaignDefinition");
        var baseDefinition = T("Core.Data.BaseDefinition");
        taskForceType = T("Core.State.TaskForce");
        flightType = T("Core.State.Flight");
        airTaskType = T("Core.AI.AirMissionTask");

        planUnits = F(plan, "Units", typeof(List<>).MakeGenericType(unit));
        planTest = F(plan, "TestBattle", typeof(bool));
        planEngagement = F(plan, "Engagement", engagement);
        playerSide = F(engagement, "PlayerSideId", typeof(string));
        stateDefinition = F(state, "Definition", definition);
        stateCommand = F(state, "Command", command);
        definitionId = F(definition, "id", typeof(string));
        simState = F(sim, "State", state);
        simAir = F(sim, "Air", air);
        simBattles = F(sim, "Battles", battles);
        uAllied = F(unit, "Allied", typeof(bool));
        uTag = F(unit, "Tag", typeof(string));
        uSide = F(unit, "SideId", typeof(string));
        uKind = F(unit, "Kind", T("Core.State.BattleUnitKind"));
        if (!Enum.GetNames(uKind.FieldType).Contains("Aircraft")) throw new MissingMemberException("captured BattleUnitKind.Aircraft");
        uTaskForce = F(unit, "TaskForce", taskForceType);
        uFlight = F(unit, "Flight", flightType);
        uHull = F(unit, "Hull", hull);
        uAshoreShip = F(unit, "AshoreShipId", typeof(int));
        uBaseId = F(unit, "BaseId", typeof(string));
        uHomeTag = F(unit, "HomeTag", typeof(string));
        uGroupName = F(unit, "GroupName", typeof(string));
        hullId = F(hull, "Id", typeof(int));
        mId = F(mover, "Id", typeof(int));
        mName = F(mover, "Name", typeof(string));
        mMission = F(mover, "Mission", mission);
        missionKind = F(mission, "Kind", kind);
        foreach (string name in WorldBattleCommandRules.TaskKinds)
            if (!Enum.GetNames(kind).Contains(name)) throw new MissingMemberException("captured MissionKind." + name);
        convoy = F(taskForceType, "Convoy");
        returning = F(flightType, "Returning", typeof(bool));
        airlift = F(flightType, "Airlift");
        rebase = F(flightType, "Rebase");
        hops = F(flightType, "Hops");
        frontSupport = F(flightType, "FrontSupportId", typeof(int));
        commandMemory = F(command, "Memory");
        memoryTasks = F(commandMemory.FieldType, "Tasks");
        if (!typeof(IEnumerable).IsAssignableFrom(memoryTasks.FieldType)) throw new MissingMemberException("captured " + commandMemory.FieldType.Name + ".Tasks");
        taskMover = F(airTaskType, "MoverId", typeof(int));
        airMission = F(airTaskType, "Mission", T("Core.AI.AirMission"));
        if (new[] { "Escort", "StrikeBase", "StrikeRail", "Ferry" }.Except(Enum.GetNames(airMission.FieldType)).Any()) throw new MissingMemberException("captured AirMission");
        airBase = F(airTaskType, "BaseId", typeof(string));
        homeGroup = F(home, "Group", taskForceType);
        homeBase = F(home, "BaseId", typeof(string));
        baseId = F(baseDefinition, "id", typeof(string));

        var sides = T("Core.Sim.BattleSides");
        var commands = T("Core.Sim.CommandBattles");
        mark = M(sides, "Mark", true, typeof(void), state, plan);
        alliedIn = M(commands, "AlliedIn", true, typeof(List<>).MakeGenericType(mover), sim, engagement, typeof(bool));
        besideYou = M(commands, "BesideYouLine", true, typeof(string), sim, engagement);
        joinLine = M(commands, "JoinLine", true, typeof(string), sim, engagement);
        destinationOf = M(air, "DestinationOf", false, home, flightType);
        fieldsStood = M(battles, "FieldsStood", false, typeof(List<>).MakeGenericType(baseDefinition), engagement);
    }

    internal static void Install(Assembly a)
    {
        if (stopped || installed) return;
        Bind(a);
        Api.Postfix(mark, typeof(WorldBattleCommand), nameof(AfterMark), HarmonyId);
        Api.Postfix(alliedIn, typeof(WorldBattleCommand), nameof(AfterAlliedIn), HarmonyId);
        Api.Postfix(besideYou, typeof(WorldBattleCommand), nameof(AfterBesideYou), HarmonyId);
        Api.Postfix(joinLine, typeof(WorldBattleCommand), nameof(AfterJoinLine), HarmonyId);
        installed = true;
        Api.Log(Feature + " installed on Dynamic Campaign Mod " + DcmAttach.Version(a) + ": in a Global Command Operations battle every friendly force is yours but those on a planned task");
    }

    private static bool Gco(object state)
    {
        object definition = state == null ? null : stateDefinition.GetValue(state);
        return definition != null && DcmAttach.IsGco((string)definitionId.GetValue(definition));
    }

    // The planned task a task force or flight is on, in words; null for none.
    private static string TaskOf(object mover, Dictionary<int, string> airTasks)
    {
        if (mover == null) return null;
        bool flight = flightType.IsInstanceOfType(mover);
        // On its way home a flight has done its task.
        if (flight && (bool)returning.GetValue(mover)) return null;
        if (!flight && convoy.GetValue(mover) != null) return "a convoy under way";
        object mission = mMission.GetValue(mover);
        string task = mission == null ? null : WorldBattleCommandRules.TaskOf(missionKind.GetValue(mission).ToString());
        if (task != null || !flight) return task;
        if (airlift.GetValue(mover) != null) return "an airlift";
        if (rebase.GetValue(mover) != null || hops.GetValue(mover) != null) return "moving to another base";
        if ((int)frontSupport.GetValue(mover) != 0) return WorldBattleCommandRules.TaskOf("FrontSupport");
        return airTasks.TryGetValue((int)mId.GetValue(mover), out string given) ? given : null;
    }

    // What the theatre staff has given flights beyond Flight.Mission: the
    // fighters sent with a strike on a base, a strike still to turn in, a ferry.
    private static Dictionary<int, string> AirTasks(object state)
    {
        var found = new Dictionary<int, string>();
        object command = stateCommand.GetValue(state);
        object memory = command == null ? null : commandMemory.GetValue(command);
        if (!((memory == null ? null : memoryTasks.GetValue(memory)) is IEnumerable tasks)) return found;
        foreach (object task in tasks)
        {
            if (!airTaskType.IsInstanceOfType(task)) continue;
            string words = null;
            switch (airMission.GetValue(task).ToString())
            {
                case "StrikeBase": words = WorldBattleCommandRules.TaskOf("StrikeBase"); break;
                case "StrikeRail": words = WorldBattleCommandRules.TaskOf("StrikeRail"); break;
                case "Escort": if (airBase.GetValue(task) != null) words = "escorting a planned strike"; break;
                case "Ferry": words = "moving to another base"; break;
            }
            int id = (int)taskMover.GetValue(task);
            if (words != null && id != 0) found[id] = words;
        }
        return found;
    }

    // Postfix on BattleSides.Mark(CampaignState, BattlePlan).
    internal static void AfterMark(object __0, object __1)
    {
        if (stopped || !installed || __0 == null || __1 == null) return;
        try
        {
            object engagement = planEngagement.GetValue(__1);
            if (engagement == null || (bool)planTest.GetValue(__1) || !Gco(__0)) return;
            object side = playerSide.GetValue(engagement);
            var ours = ((IEnumerable)planUnits.GetValue(__1)).Cast<object>().Where(u => Equals(uSide.GetValue(u), side)).ToList();
            var marked = ours.Where(u => (bool)uAllied.GetValue(u)).ToList();
            if (marked.Count == 0) return;
            var byTag = new Dictionary<string, object>(StringComparer.Ordinal);
            var byHull = new Dictionary<int, object>();
            foreach (object u in ours)
            {
                if (uTag.GetValue(u) is string tag) byTag[tag] = u;
                object hull = uHull.GetValue(u), group = uTaskForce.GetValue(u);
                if (hull != null && group != null) byHull[(int)hullId.GetValue(hull)] = group;
            }
            // The bond of anything but an aircraft.
            string Place(object u)
            {
                object group = uTaskForce.GetValue(u);
                if (group == null && byHull.TryGetValue((int)uAshoreShip.GetValue(u), out object ship)) group = ship;
                if (group != null) return "group " + mId.GetValue(group);
                return uBaseId.GetValue(u) is string field ? "base " + field : "unit " + uTag.GetValue(u);
            }
            var airTasks = AirTasks(__0);
            var forces = marked.Select(u =>
            {
                bool aircraft = uKind.GetValue(u).ToString() == "Aircraft";
                object flight = uFlight.GetValue(u);
                string bond = !aircraft ? Place(u)
                    : uHomeTag.GetValue(u) is string at && byTag.TryGetValue(at, out object home) ? Place(home)
                    : flight != null ? "flight " + mId.GetValue(flight) : "unit " + uTag.GetValue(u);
                return new WorldBattleCommandRules.Force { Item = u, Bond = bond, Aircraft = aircraft, Task = TaskOf(aircraft ? flight : uTaskForce.GetValue(u), airTasks) };
            }).ToList();
            var kept = WorldBattleCommandRules.Kept(forces);
            var stay = new HashSet<object>(kept.Select(f => f.Item));
            // Read in full before the first write: a fault leaves DCM's marks whole.
            foreach (object u in marked) if (!stay.Contains(u)) uAllied.SetValue(u, false);
            string names = WorldBattleCommandRules.Named(kept.Where(f => f.Task != null)
                .Select(f => new KeyValuePair<string, string>(uGroupName.GetValue(f.Item) as string ?? uTag.GetValue(f.Item) as string ?? "a unit", f.Task)));
            string line = Feature + ": " + (marked.Count - kept.Count) + " of " + marked.Count + " friendly units outside your command are yours in this battle"
                + (kept.Count == 0 ? "" : "; " + kept.Count + " stay with their commanders: " + names);
            // Mark runs several times while a battle is prepared.
            if (line != lastLine) Api.Log(line);
            lastLine = line;
        }
        catch (Exception ex) { Stop(ex); }
    }

    // The movers of DCM's list that stay with their own commander, each with its task.
    private static List<WorldBattleCommandRules.Force> KeptIn(object sim, object engagement, IEnumerable movers)
    {
        var list = movers.Cast<object>().ToList();
        if (list.Count == 0) return new List<WorldBattleCommandRules.Force>();
        object air = simAir.GetValue(sim), battles = simBattles.GetValue(sim);
        HashSet<string> stood = null;
        var airTasks = AirTasks(simState.GetValue(sim));
        var forces = list.Select(m =>
        {
            bool aircraft = flightType.IsInstanceOfType(m);
            string bond = (aircraft ? "flight " : "group ") + mId.GetValue(m);
            object home = aircraft && air != null ? destinationOf.Invoke(air, new[] { m }) : null;
            if (home != null)
            {
                if (homeGroup.GetValue(home) is object group) bond = "group " + mId.GetValue(group);
                else if (homeBase.GetValue(home) is string field && battles != null)
                {
                    stood = stood ?? new HashSet<string>(((IEnumerable)fieldsStood.Invoke(battles, new[] { engagement })).Cast<object>().Select(b => (string)baseId.GetValue(b)));
                    if (stood.Contains(field)) bond = "base " + field;
                }
            }
            return new WorldBattleCommandRules.Force { Item = m, Bond = bond, Aircraft = aircraft, Task = TaskOf(m, airTasks) };
        }).ToList();
        return WorldBattleCommandRules.Kept(forces);
    }

    // Postfix on CommandBattles.AlliedIn(sim, engagement, evenWithFriendlyAiOff).
    // With the third argument true DCM asks who would be allied if its own
    // switch were off; that answer stays DCM's.
    internal static void AfterAlliedIn(object __0, object __1, bool __2, object __result)
    {
        if (stopped || !installed || __2 || __0 == null || !(__result is IList list) || list.Count == 0) return;
        try
        {
            if (!Gco(simState.GetValue(__0))) return;
            var stay = new HashSet<object>(KeptIn(__0, __1, list).Select(f => f.Item));
            for (int i = list.Count - 1; i >= 0; i--) if (!stay.Contains(list[i])) list.RemoveAt(i);
        }
        catch (Exception ex) { Stop(ex); }
    }

    // Postfix on CommandBattles.BesideYouLine(sim, engagement): only where DCM
    // has a line, and not over the one for its own switch.
    internal static void AfterBesideYou(object __0, object __1, ref string __result)
    {
        if (stopped || !installed || __result == null || __0 == null || __1 == null) return;
        try
        {
            if (!Gco(simState.GetValue(__0)) || __result.Contains("Command every ally yourself")) return;
            var kept = KeptIn(__0, __1, (IEnumerable)alliedIn.Invoke(null, new[] { __0, __1, false }));
            __result = WorldBattleCommandRules.DeployLine(WorldBattleCommandRules.Named(
                kept.Select(f => new KeyValuePair<string, string>((string)mName.GetValue(f.Item), f.Task))));
        }
        catch (Exception ex) { Stop(ex); }
    }

    // Postfix on CommandBattles.JoinLine(sim, engagement).
    internal static void AfterJoinLine(object __0, ref string __result)
    {
        if (stopped || !installed || __result == null || __0 == null) return;
        try { if (Gco(simState.GetValue(__0))) __result = WorldBattleCommandRules.JoinLine(__result); }
        catch (Exception ex) { Stop(ex); }
    }
}
