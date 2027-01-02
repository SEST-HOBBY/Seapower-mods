using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Sest.RuntimeFixes;

// Neutral countries that join the war of Global Command Operations (owner, 27
// Dec 2026). When and on which side is CampaignScore.Muster's; what a joined
// country's campaign looks like is WorldSidesRules.WithJoined's; this puts it
// into the running game.
//
// Dynamic Campaign Mod (DCM) builds its simulation, map and windows for the
// bases a campaign has when it is opened, and has one way to open a war on a
// campaign that gained bases since: its load (StateFactory.AddMissingBases). So
// a country joins through that. The game is written to text as for a save, read
// back for the campaign with the new country, given its bases and forces, and
// opened with CampaignSession.Load, as if the player had loaded it. The running
// game is not touched before that, so a fault on the way leaves it as it was. An
// autosave is made first.
//
// A save says which countries joined in a member of its own ("SestJoined"),
// written whenever there are any, whatever the other switches say, because DCM
// refuses a save with bases its campaign does not have. On reading, the campaign
// is made to fit the save: grown for one with joined countries, and as at the
// start for an earlier one. The line-up's id and so its folder stay the same.
// Saves without the member are read as before.
//
// Other features ask here who is at war with whom: SideOf and MayStrike.
internal static class WorldNeutrals
{
    private const string HarmonyId = "io.github.sest-hobby.world-neutrals";
    private const string Key = ",\"SestJoined\":", After = ",\"SestGco\":";
    private const string Core = "DynamicCampaignMod.Core.", Game = "DynamicCampaignMod.Game.";

    // WorldNeutralsJoin=0 in [Runtime]: nobody new joins. Saves in which
    // somebody has are read all the same.
    internal static bool On = true;
    internal static bool Joining => On && bound && !stopped;

    private static bool bound, stopped;
    private static readonly HashSet<string> refused = new HashSet<string>(StringComparer.Ordinal); // for this run of the game
    private static object dueState;
    private static List<string> due = new List<string>();

    private static FieldInfo definitionOf, definitionId, definitionFile, definitionBases, baseId, baseNation, owners, taskForces, squadrons, now, playerSide, difficulty, messages, messageText,
        forceId, forceShips, forceStations, forceConvoy, hullId, hullHome, squadronId, squadronBase, squadronFrames, frameId, simState, simCatalog, headerCampaign, headerName, headerSide, headerTime,
        optionSide, optionDifficulty, optionRules, newRules, fronts, divisions, divisionId, divisionName, orderName, pendingEngagement, pendingMerge;
    private static MethodInfo write, read, addMissing, create, nextId, nextShipId, given, newDivision, orderOfBattle, landMap, load, autosave, snapshot, stopFast;
    private static PropertyInfo active, testing, currentSim, clockStopped, decided, battleActive, fastActive;
    private static MethodInfo isPaused;
    private static ConstructorInfo newHeader, newOptions;

    internal static void Start(Assembly native) =>
        DcmAttach.When(native, "GCO's neutral countries", a => Install(a, native), Stop, onMainThread: true);

    private static void Stop(Exception ex)
    {
        if (stopped) return;
        stopped = true;
        Api.LogFailure("GCO: neutral countries can no longer join the war; the campaign goes on without that", ex);
    }

    // ---- Who is at war -------------------------------------------------------

    // "blue", "red" or "neutral" for a country of GCO at this moment; null in
    // any other campaign and for a country GCO does not have.
    internal static string SideOf(object state, string nation)
    {
        object definition = bound && state != null ? definitionOf.GetValue(state) : null;
        if (definition == null || nation == null || !GcoCampaigns.IsWorld(definitionId.GetValue(definition) as string) || !WorldSidesRules.Order.Contains(nation)) return null;
        return WorldSideChoice.SideOf(definition)(nation) ?? WorldSidesRules.Neutral;
    }

    // Only a country at war on the other side may be struck.
    internal static bool MayStrike(object state, string side, string nation) =>
        SideOf(state, nation) is string theirs && (side == WorldSidesRules.Blue || side == WorldSidesRules.Red) && theirs == CampaignScore.Other(side);

    // ---- Binding -------------------------------------------------------------

    internal static void Bind(Assembly a)
    {
        Type D(string name) => Api.Type(a, Core + name);
        FieldInfo F(Type t, string name, Type type = null) => WorldScore.F(t, name, type);
        Type state = D("State.CampaignState"), definition = D("Data.CampaignDefinition"), save = D("State.CampaignSave"), catalog = D("Data.IUnitCatalog"),
            options = D("State.StartOptions"), factory = D("Sim.StateFactory"), force = D("State.TaskForce"), hull = D("State.Hull"), squadron = D("State.Squadron"),
            frame = D("State.Airframe"), sim = D("Sim.CampaignSim"), place = D("Data.BaseDefinition"), text = typeof(string), number = typeof(int), none = typeof(void);
        var header = save.GetNestedType("Header", Api.All) ?? throw new MissingMemberException(save.FullName, "Header");
        definitionOf = F(state, "Definition", definition); definitionId = F(definition, "id", text); definitionFile = F(definition, "FilePath", text);
        definitionBases = F(definition, "bases"); baseId = F(place, "id", text); baseNation = F(place, "nation", text);
        owners = F(state, "BaseOwner", typeof(Dictionary<string, string>)); taskForces = F(state, "TaskForces"); squadrons = F(state, "Squadrons");
        now = F(state, "Now", typeof(DateTime)); playerSide = F(state, "PlayerSideId", text); difficulty = F(state, "Difficulty");
        messages = F(state, "Messages"); messageText = F(D("State.SideMessage"), "Text", text);
        forceId = F(force, "Id", number); forceShips = F(force, "Ships"); forceStations = F(force, "Stations"); forceConvoy = F(force, "Convoy");
        hullId = F(hull, "Id", number); hullHome = F(hull, "HomeId", text);
        squadronId = F(squadron, "Id", number); squadronBase = F(squadron, "BaseId", text); squadronFrames = F(squadron, "Airframes"); frameId = F(frame, "Id", number);
        simState = F(sim, "State", state); simCatalog = F(sim, "Catalog");
        headerCampaign = F(header, "CampaignId", text); headerName = F(header, "CampaignName", text); headerSide = F(header, "PlayerSideId", text); headerTime = F(header, "CampaignTime", typeof(DateTime));
        optionSide = F(options, "PlayerSideId", text); optionDifficulty = F(options, "Difficulty", difficulty.FieldType);
        optionRules = F(options, "NewRules", typeof(bool)); newRules = F(state, "NewRules", typeof(bool));
        Type land = D("State.FrontState"), division = D("State.DivisionState"), order = D("Data.DivisionDefinition");
        fronts = F(state, "Fronts", land); divisions = F(land, "Divisions"); divisionId = F(division, "Id", text); divisionName = F(division, "Name", text); orderName = F(order, "name", text);
        newDivision = WorldScore.M(land, "NewDivisionId", text); orderOfBattle = WorldScore.M(definition, "OrderOfBattle", typeof(IEnumerable<>).MakeGenericType(order));
        landMap = WorldScore.M(D("Sim.LandMap"), "For", D("Sim.LandMap"), definition);
        write = WorldScore.M(save, "Write", text, state, header);
        read = WorldScore.M(save, "Read", state, text, definition, header.MakeByRefType(), text.MakeByRefType());
        addMissing = WorldScore.M(factory, "AddMissingBases", typeof(List<>).MakeGenericType(place), state, catalog);
        create = WorldScore.M(factory, "Create", state, definition, catalog, options);
        nextId = WorldScore.M(state, "NextId", number); nextShipId = WorldScore.M(state, "NextShipId", number);
        given = WorldScore.M(D("Sim.HullNames"), "Given", none, state, text, hull);
        newHeader = header.GetConstructor(Type.EmptyTypes) ?? throw new MissingMethodException(header.FullName, ".ctor");
        newOptions = options.GetConstructor(Type.EmptyTypes) ?? throw new MissingMethodException(options.FullName, ".ctor");
    }

    private static MethodInfo makeLoaded, prepare;

    // What opens the game on the campaign map; not needed to read a save.
    private static void BindSession(Assembly a, Assembly native)
    {
        PropertyInfo P(Type t, string name, Type type = null)
        {
            var p = t.GetProperty(name, Api.All);
            return p != null && (type == null || p.PropertyType == type) ? p : throw new MissingMemberException(t.FullName, name);
        }
        Type session = Api.Type(a, Game + "Session.CampaignSession"), saves = Api.Type(a, Game + "Session.Saves"), fast = Api.Type(a, Game + "Session.FastForwarding"),
            battle = Api.Type(a, Game + "Battle.BattleSession"), state = definitionOf.DeclaringType, definition = definitionOf.FieldType, sim = simState.DeclaringType, flag = typeof(bool);
        load = WorldScore.M(session, "Load", typeof(void), definition, state);
        makeLoaded = WorldScore.M(session, "MakeLoaded", sim, definition, state, flag);
        prepare = WorldScore.M(session, "Prepare", typeof(void), definition);
        active = P(session, "Active", flag); testing = P(session, "Testing", flag); currentSim = P(session, "Sim", sim);
        battleActive = P(battle, "Active", flag); fastActive = P(fast, "Active", flag); stopFast = WorldScore.M(fast, "Stop", typeof(void));
        autosave = WorldScore.M(saves, "Autosave", typeof(void), typeof(string), flag, flag, flag);
        snapshot = WorldScore.M(Api.Type(a, "DynamicCampaignMod.UI.Map.DrawingTools"), "Snapshot", typeof(void), state);
        clockStopped = P(sim, "ClockStopped", flag); decided = P(state, "Decided", flag);
        pendingEngagement = WorldScore.F(state, "PendingEngagement"); pendingMerge = WorldScore.F(state, "PendingMerge");
        isPaused = WorldScore.M(Api.Type(native, "SeaPower.GameTime"), "IsPaused", flag);
    }

    private static void Install(Assembly a, Assembly native)
    {
        if (DcmAttach.Refusal(a, "GCO's neutral countries") is string why) { Api.Log("GCO: neutral countries stay out of the war: " + why); return; }
        if (a.GetType("DynamicCampaignMod.UI.Start.StartPage", false) == null) { Api.Log("GCO: no neutral countries on this Dynamic Campaign Mod: the player's own sides need 1.0.7 or later"); return; }
        Bind(a);
        BindSession(a, native);
        InstallSaves();
        Api.Hooks(makeLoaded, typeof(WorldNeutrals), nameof(BeforeMakeLoaded), null, HarmonyId);
        Api.Hooks(prepare, typeof(WorldNeutrals), nameof(BeforePrepare), null, HarmonyId);
        Api.Postfix(Api.Method(Api.Type(a, Game + "Session.CampaignDriver"), "Update", typeof(void)), typeof(WorldNeutrals), nameof(AfterFrame), HarmonyId);
        Api.Log("GCO's neutral countries installed: " + (On ? "a country at " + CampaignScore.JoinAt + " or more for " + CampaignScore.JoinDays + " days joins the war" : "none joins the war (WorldNeutralsJoin=0); saves in which one has still open"));
    }

    internal static void InstallSaves()
    {
        Api.Hooks(read, typeof(WorldNeutrals), nameof(BeforeRead), null, HarmonyId);
        Api.Postfix(write, typeof(WorldNeutrals), nameof(AfterWrite), HarmonyId);
        bound = true;
    }

    // ---- Saved games ---------------------------------------------------------

    private static Dictionary<string, string> JoinedIn(object definition)
    {
        string id = definition == null ? null : definitionId.GetValue(definition) as string;
        var start = GcoCampaigns.IsLineup(id) ? WorldSideChoice.StartOf(definitionFile.GetValue(definition) as string, id) : null;
        return start == null ? new Dictionary<string, string>() : WorldSidesRules.Joined(start, WorldSideChoice.Lineup(definition));
    }

    // Before the score's member, which must stay the last.
    internal static void AfterWrite(object __0, ref string __result)
    {
        if (__result == null) return;
        try
        {
            var joined = JoinedIn(definitionOf.GetValue(__0));
            if (joined.Count == 0) return;
            int at = __result.LastIndexOf(After, StringComparison.Ordinal);
            if (at < 0) at = __result.LastIndexOf('}');
            __result = __result.Insert(at, Key + WorldSidesRules.Json(joined.OrderBy(p => p.Key, StringComparer.Ordinal).ToDictionary(p => p.Key, p => (object)p.Value)));
        }
        catch (Exception ex) { Stop(ex); }
    }

    internal static Dictionary<string, string> Kept(string save)
    {
        int at = save.LastIndexOf(Key, StringComparison.Ordinal);
        if (at < 0) return new Dictionary<string, string>();
        at += Key.Length;
        var kept = (Dictionary<string, object>)StormSidecar.ParseJson(save.Substring(at, save.IndexOf('}', at) + 1 - at));
        return kept.Where(p => WorldSidesRules.Order.Contains(p.Key) && (p.Value as string == WorldSidesRules.Blue || p.Value as string == WorldSidesRules.Red)).ToDictionary(p => p.Key, p => (string)p.Value);
    }

    // The campaign a save is read for has the countries the save has.
    internal static void BeforeRead(string __0, ref object __1)
    {
        if (__0 == null || __1 == null) return;
        try
        {
            if (!GcoCampaigns.IsLineup(definitionId.GetValue(__1) as string)) return;
            var joined = Kept(__0);
            if (!WorldSidesRules.Same(joined, JoinedIn(__1))) __1 = Campaign(__1, joined);
        }
        catch (Exception ex) { Api.LogFailure("GCO: the countries that joined the war in this save cannot be added", ex); }
    }

    private static object Campaign(object definition, Dictionary<string, string> joined)
    {
        string file = definitionFile.GetValue(definition) as string, id = definitionId.GetValue(definition) as string;
        return WorldSideChoice.Make(file, WorldSideChoice.StartOf(file, id), joined, id);
    }

    // DCM goes on with the campaign it asked the save to be read for; the state
    // knows the one it was read for.
    internal static void BeforeMakeLoaded(ref object __0, object __1) => Follow(ref __0, __1);

    internal static void BeforePrepare(ref object __0)
    {
        if (currentSim.GetValue(null, null) is object sim) Follow(ref __0, simState.GetValue(sim));
    }

    private static void Follow(ref object definition, object state)
    {
        if (state != null && definitionOf.GetValue(state) is object own && GcoCampaigns.IsLineup(definitionId.GetValue(own) as string) &&
            definitionId.GetValue(definition) as string == definitionId.GetValue(own) as string) definition = own;
    }

    // ---- Joining -------------------------------------------------------------

    // Whether a country can join a side of this war, for CampaignScore.Muster.
    internal static Func<string, string, bool> May(object state)
    {
        object definition = definitionOf.GetValue(state);
        if (!GcoCampaigns.IsLineup(definitionId.GetValue(definition) as string)) return (nation, side) => false;
        string file = definitionFile.GetValue(definition) as string;
        var lineup = WorldSideChoice.Lineup(definition);
        return (nation, side) => !refused.Contains(nation) && WorldSideChoice.MayJoin(file, lineup, nation, side);
    }

    internal static void Due(object state, List<string> nations) { dueState = state; due = nations; }

    // Ends a fast-forward with the next frame: not from within one of its steps.
    private static bool stopForward;
    internal static void StopForward() => stopForward = true;

    // After a frame of the campaign map: not in a battle or a contact, and with
    // the clock running, so no plan of the player's is cut short.
    internal static void AfterFrame()
    {
        if (due.Count == 0 && !stopForward || stopped || !On) return;
        try
        {
            if (stopForward) { stopForward = false; if ((bool)fastActive.GetValue(null, null)) stopFast.Invoke(null, null); if (due.Count == 0) return; }
            bool Is(PropertyInfo p, object on = null) => (bool)p.GetValue(on, null);
            if (!Is(active) || Is(battleActive) || Is(testing) || !(currentSim.GetValue(null, null) is object sim)) return;
            object state = simState.GetValue(sim);
            if (!ReferenceEquals(state, dueState)) { due = new List<string>(); return; }
            if (Is(clockStopped, sim) || Is(decided, state) || pendingEngagement.GetValue(state) != null || pendingMerge.GetValue(state) != null) return;
            if (Is(fastActive)) stopFast.Invoke(null, null);
            else if ((bool)isPaused.Invoke(null, null)) return;
            var nations = due;
            due = new List<string>();
            Enter(sim, state, nations);
        }
        catch (Exception ex) { Stop(ex); }
    }

    private static void Enter(object sim, object state, List<string> nations)
    {
        string names = CampaignScore.Listed(nations);
        try
        {
            autosave.Invoke(null, new object[] { "Autosave before " + names + (nations.Count == 1 ? " joins" : " join") + " the war", false, false, false });
            snapshot.Invoke(null, new[] { state });
            object grown = Grown(sim, nations);
            load.Invoke(null, new[] { definitionOf.GetValue(grown), grown });
            Api.Log("GCO: " + names + (nations.Count == 1 ? " joins" : " join") + " the war; the campaign opens again with the new bases and forces");
        }
        catch (Exception ex)
        {
            // The war goes on as it was, without them.
            refused.UnionWith(nations);
            // DCM has one land map for all campaigns: it takes this war's sides again.
            try { landMap.Invoke(null, new[] { definitionOf.GetValue(state) }); } catch (TargetInvocationException) { }
            Api.LogFailure("GCO: " + names + " could not be brought into the war; no change to it", ex is TargetInvocationException && ex.InnerException != null ? ex.InnerException : ex);
        }
    }

    // The game of sim with these countries in the war. sim is only read.
    internal static object Grown(object sim, List<string> nations)
    {
        object state = simState.GetValue(sim), catalog = simCatalog.GetValue(sim), before = definitionOf.GetValue(state);
        var score = WorldScore.ScoreOf(state) ?? throw new InvalidOperationException("no score is kept");
        var sides = nations.ToDictionary(n => n, n => score.Ready[n].Key);
        var joined = JoinedIn(before);
        foreach (var p in sides) joined[p.Key] = p.Value;
        object definition = Campaign(before, joined);

        object header = newHeader.Invoke(null);
        headerCampaign.SetValue(header, definitionId.GetValue(before)); headerName.SetValue(header, "GCO");
        headerSide.SetValue(header, playerSide.GetValue(state)); headerTime.SetValue(header, now.GetValue(state));
        string text = (string)write.Invoke(null, new[] { state, header });
        int was = text.LastIndexOf(Key, StringComparison.Ordinal);
        if (was >= 0) text = text.Remove(was, text.IndexOf('}', was) + 1 - was);
        int at = text.LastIndexOf(After, StringComparison.Ordinal);
        if (at < 0) throw new FormatException("the game's text has no score");
        text = text.Insert(at, Key + WorldSidesRules.Json(joined.ToDictionary(p => p.Key, p => (object)p.Value)));
        var args = new[] { text, definition, null, null };
        object grown = read.Invoke(null, args) ?? throw new InvalidOperationException("the game was not read back: " + args[3]);

        var bases = new HashSet<string>(((IEnumerable)definitionBases.GetValue(definitionOf.GetValue(grown))).Cast<object>()
            .Where(b => sides.ContainsKey(baseNation.GetValue(b) as string ?? "")).Select(b => (string)baseId.GetValue(b)));
        var told = (IList)messages.GetValue(grown);
        int said = told.Count;
        addMissing.Invoke(null, new[] { grown, catalog });
        while (told.Count > said) told.RemoveAt(said); // DCM's own words for it: MNO says it better below
        var held = (Dictionary<string, string>)owners.GetValue(grown);
        if (bases.Count == 0 || !bases.All(held.ContainsKey)) throw new InvalidOperationException("the new bases were not added");
        var forces = Forces(grown, catalog, bases, before);

        score = WorldScore.ScoreOf(grown);
        var day = (DateTime)now.GetValue(grown);
        string player = playerSide.GetValue(grown) as string;
        foreach (var p in sides)
        {
            score.Join(p.Key, p.Value, day);
            var own = new HashSet<string>(((IEnumerable)definitionBases.GetValue(definition)).Cast<object>().Where(b => baseNation.GetValue(b) as string == p.Key).Select(b => (string)baseId.GetValue(b)));
            int ships = forces.Where(f => own.Contains(f.Key)).Sum(f => f.Value[0]), aircraft = forces.Where(f => own.Contains(f.Key)).Sum(f => f.Value[1]);
            string Many(int n, string one, string more) => n + " " + (n == 1 ? one : more);
            WorldScore.Say(grown, WorldSidesRules.Name(p.Key) + " has joined the war on " + (p.Value == player ? "our" : "the enemy's") + " side with " + Many(own.Count, "base", "bases") + ", " +
                Many(ships, "ship", "ships") + " and " + Many(aircraft, "aircraft", "aircraft") + ".");
        }
        return grown;
    }

    // The ships and squadrons these bases start a war with, as DCM makes them,
    // under numbers of the running game. By base: ships, aircraft.
    private static Dictionary<string, int[]> Forces(object grown, object catalog, HashSet<string> bases, object before)
    {
        object options = newOptions.Invoke(null);
        optionSide.SetValue(options, playerSide.GetValue(grown)); optionDifficulty.SetValue(options, difficulty.GetValue(grown)); optionRules.SetValue(options, newRules.GetValue(grown));
        object fresh = create.Invoke(null, new[] { definitionOf.GetValue(grown), catalog, options });
        var count = bases.ToDictionary(b => b, b => new int[2]);
        int Id(MethodInfo next) => (int)next.Invoke(grown, null);
        var into = (IList)taskForces.GetValue(grown);
        foreach (object force in ((IEnumerable)taskForces.GetValue(fresh)).Cast<object>().ToList())
        {
            var ships = ((IEnumerable)forceShips.GetValue(force)).Cast<object>().ToList();
            if (forceConvoy.GetValue(force) != null || ships.Count == 0 || !ships.All(s => hullHome.GetValue(s) is string home && bases.Contains(home))) continue;
            forceId.SetValue(force, Id(nextId));
            var stations = (IDictionary)forceStations.GetValue(force);
            var places = new Dictionary<int, object>();
            foreach (object s in ships)
            {
                int was = (int)hullId.GetValue(s), id = Id(nextShipId);
                hullId.SetValue(s, id);
                if (stations.Contains(was)) places[id] = stations[was];
                count[(string)hullHome.GetValue(s)][0]++;
                given.Invoke(null, new[] { grown, WorldScore.SideOfMover(force), s });
            }
            stations.Clear();
            foreach (var p in places) stations[p.Key] = p.Value;
            into.Add(force);
        }
        into = (IList)squadrons.GetValue(grown);
        foreach (object squadron in ((IEnumerable)squadrons.GetValue(fresh)).Cast<object>().ToList())
        {
            if (!(squadronBase.GetValue(squadron) is string at) || !bases.Contains(at)) continue;
            squadronId.SetValue(squadron, Id(nextId));
            foreach (object frame in (IEnumerable)squadronFrames.GetValue(squadron)) { frameId.SetValue(frame, Id(nextId)); count[at][1]++; }
            into.Add(squadron);
        }
        // Divisions have unique names in a campaign: the ones it did not have.
        object army = fronts.GetValue(grown);
        var had = new HashSet<string>(((IEnumerable)orderOfBattle.Invoke(before, null)).Cast<object>().Select(d => (string)orderName.GetValue(d)));
        into = (IList)divisions.GetValue(army);
        foreach (object d in ((IEnumerable)divisions.GetValue(fronts.GetValue(fresh))).Cast<object>().Where(d => !had.Contains((string)divisionName.GetValue(d))).ToList())
        {
            divisionId.SetValue(d, newDivision.Invoke(army, null));
            into.Add(d);
        }
        return count;
    }

    // ---- F11 -----------------------------------------------------------------

    internal static List<string> Report(object state, string side)
    {
        var lines = new List<string>();
        if (!bound || stopped) return lines;
        var joined = JoinedIn(definitionOf.GetValue(state));
        if (joined.Count == 0) return lines;
        lines.Add("#JOINED THE WAR SINCE IT BEGAN");
        foreach (string s in new[] { side, CampaignScore.Other(side) })
            if (joined.ContainsValue(s)) lines.Add((s == side ? "On our side: " : "On the enemy's side: ") + CampaignScore.Listed(joined.Where(p => p.Value == s).Select(p => p.Key).OrderBy(WorldSidesRules.Name, StringComparer.Ordinal)));
        return lines;
    }
}
