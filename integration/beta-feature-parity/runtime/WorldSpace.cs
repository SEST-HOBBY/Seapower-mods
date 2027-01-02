using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using SeaPower;

namespace Sest.RuntimeFixes;

// The satellites of SpaceRules.cs in Global Command Operations, on Dynamic
// Campaign Mod's campaign.
//
// DCM gives every side but the Soviet one a single KH-11 camera satellite, in
// any year: one daylight look at a place in about six days. The enemy plans on
// the truth whatever its satellites see. In GCO only, this changes:
//   - Each side has the satellites of its countries (SpaceWar.Groups). Their
//     looks go through DCM's own Detection.SatelliteFix and Invasions.SatelliteLook,
//     so a contact is a contact as before: it ages, and weapons use it.
//   - What reaches the player, and when, follows his rank and the state of his
//     communications satellites. He can ask for a look at a place.
//   - An enemy whose eyes over the sea are mostly gone plans on its contacts
//     (Knowledge.Truth and Thin say no), and with "has to find you" on, always.
//   - Cruise missiles do less where navigation is jammed (Wreck, LandedOnSite).
//   - Ground stations can be struck (MissileSiteStrikes.cs), satellites shot
//     down, and after nuclear weapons are released a warhead set off in orbit.
// Everything is kept with the score (CampaignScoreRules.cs), so it needs
// WorldScore. Routine passes are not told one by one: twelve satellites make
// hundreds a day.
//
// The Construction Extension (Workshop 3849094699) is optional: satellites it
// gives a side join in, its jammers count as transmitters, its warning radars
// for the warning, and its own shots at satellites wait for the same step as
// ours. Nothing of it is copied or needed.
internal static partial class WorldSpace
{
    private const string HarmonyId = "io.github.sest-hobby.world-space", Core = "DynamicCampaignMod.Core.", Feature = "the GCO satellites";
    internal static bool EnemyHunts;     // WorldSpaceEnemyLooks in sest_runtime.ini: how a campaign begins
    internal static bool Stations = true; // WorldSpaceStations
    private static bool on, stopped;

    internal static bool Running => on && !stopped;
    internal static bool Struck => Running && Stations;

    private static Type satelliteType, passType, pointType;
    private static FieldInfo simState, simSatellites, watchState, watchDetection, watchInvasions, watchAll, watchDay, watchPasses, watchNext, watchRecent, recentPass, recentText,
        satId, satName, satSide, satKind, satSwath, satInclination, satPeriod, satNode, satNodeRate, satPhase, passEnd, reported, now, playerSide, mode, definitionField, sides, sideId, sideNations, fog, begins,
        taskForces, moverSide, moverId, moverName, moverPosition, moverNation, lat, lon, ships, hullAmmo, hullName, baseId, baseKind, intelContacts, contactSeen, contactPosition, contactFixPosition, contactFixTime, contactKind, contactName,
        points, salvoSide, salvoWeapon, strikesState;
    private static PropertyInfo atSea, watchRevision;
    private static ConstructorInfo place;
    private static MethodInfo allGet, setOf, sees, cloudy, update, compute, report, passAlong, fix, look, truth, thin, arrive, wreck, landed, advance, tasked, revolution, ownerOf, positionOf, intelOf, commands, rankIndex, tell, will, willStart, willOn, willChange, aiAllowance, nextOver;
    private static object contactKindMessage, otherKind, routine, notice, alert, airBase;
    private static object[] kinds; // camera, radar, elint, as SatelliteKind has them

    internal static void Start(Assembly native) => DcmAttach.When(native, Feature, Install, Stop);

    internal static void Stop(Exception ex)
    {
        if (stopped) return;
        stopped = true;
        Api.LogFailure("GCO satellites stopped; Dynamic Campaign Mod's own are used from the next load", ex);
    }

    internal static void Bind(Assembly a)
    {
        Type D(string n) => Api.Type(a, Core + n);
        FieldInfo F(Type t, string n, Type expected = null) => WorldScore.F(t, n, expected);
        MethodInfo M(Type t, string n, Type returns, params Type[] parameters) => WorldScore.M(t, n, returns, parameters);
        Type List(Type t) => typeof(List<>).MakeGenericType(t);
        Type state = D("State.CampaignState"), sim = D("Sim.CampaignSim"), watch = D("Intel.SatelliteWatch"), orbits = D("Intel.SatelliteOrbits"), kind = D("Intel.SatelliteKind"), detection = D("Intel.Detection"), invasions = D("Sim.Invasions"),
            definition = D("Data.CampaignDefinition"), side = D("Data.SideDefinition"), site = D("Data.BaseDefinition"), mover = D("State.Mover"), force = D("State.TaskForce"), hull = D("State.Hull"), knowledge = D("Intel.Knowledge"),
            node = D("State.CommandNode"), strikes = D("Sim.BaseStrikes"), salvo = D("State.Salvo"), order = D("State.AdmiraltyOrder"), intel = D("State.SideIntel"), contact = D("State.Contact"), message = D("State.SideMessage"),
            messageKind = D("State.MessageKind"), level = D("State.MessageLevel"), war = D("Sim.WarWill"), board = D("Intel.IntelBoard"),
            text = typeof(string), number = typeof(double), whole = typeof(int), flag = typeof(bool), none = typeof(void), date = typeof(DateTime), load = typeof(Dictionary<string, int>);
        satelliteType = D("Intel.Satellite"); passType = D("Intel.SatellitePass"); pointType = D("Geo.GeoPoint");
        Type recent = watch.GetNestedType("RecentPass", Api.All) ?? throw new MissingMemberException(watch.FullName, "RecentPass");

        simState = F(sim, "State", state); simSatellites = F(sim, "Satellites", watch);
        watchState = F(watch, "_state", state); watchDetection = F(watch, "_detection", detection); watchInvasions = F(watch, "_invasions", invasions); watchAll = F(watch, "_satellites", List(satelliteType));
        watchDay = F(watch, "_day", date); watchPasses = F(watch, "_passes", List(passType)); watchNext = F(watch, "_next", whole); watchRecent = F(watch, "Recent", List(recent)); recentPass = F(recent, "Pass", passType); recentText = F(recent, "Text", text);
        watchRevision = watch.GetProperty("Revision", Api.All);
        if (watchRevision?.GetSetMethod(true) == null) throw new MissingMemberException(watch.FullName, "Revision");
        satId = F(satelliteType, "Id", text); satName = F(satelliteType, "Name", text); satSide = F(satelliteType, "SideId", text); satKind = F(satelliteType, "Kind", kind); satSwath = F(satelliteType, "SwathNm", number);
        satInclination = F(satelliteType, "InclinationDeg", number); satPeriod = F(satelliteType, "PeriodMinutes", number); satNode = F(satelliteType, "NodeLon0Deg", number); satNodeRate = F(satelliteType, "NodeRateDegPerDay", number); satPhase = F(satelliteType, "Phase0Deg", number);
        passEnd = F(passType, "End", date); reported = F(state, "SatellitesReportedThrough", date); now = F(state, "Now", date); playerSide = F(state, "PlayerSideId", text); mode = F(state, "Mode");
        definitionField = F(state, "Definition", definition); sides = F(definition, "sides", List(side)); sideId = F(side, "id", text); sideNations = F(side, "nations", typeof(List<string>)); fog = F(definition, "fogOfWar", flag); begins = F(definition, "start", date);
        taskForces = F(state, "TaskForces", List(force)); moverSide = F(mover, "SideId", text); moverId = F(mover, "Id", whole); moverName = F(mover, "Name", text); moverPosition = F(mover, "Position", pointType); moverNation = F(mover, "Nation", text);
        lat = F(pointType, "Lat", number); lon = F(pointType, "Lon", number); ships = F(force, "Ships", List(hull)); hullAmmo = F(hull, "Ammo", load); hullName = F(hull, "Name", text); baseId = F(site, "id", text); baseKind = F(site, "kind");
        intelContacts = F(intel, "Contacts", typeof(SortedDictionary<,>).MakeGenericType(whole, contact)); contactSeen = F(contact, "LastSeen", date); contactPosition = F(contact, "Position", pointType); contactFixPosition = F(contact, "FixPosition", pointType); contactFixTime = F(contact, "FixTime", date);
        contactKind = F(contact, "Kind"); contactName = F(contact, "Name", text); points = F(state, "Points", typeof(Dictionary<string, int>));
        salvoSide = F(salvo, "SideId", text); salvoWeapon = F(salvo, "Weapon", text); strikesState = F(strikes, "_state", state);
        atSea = force.GetProperty("AtSea", Api.All);
        if (atSea?.PropertyType != flag) throw new MissingMemberException(force.FullName, "AtSea");
        place = pointType.GetConstructor(new[] { number, number }) ?? throw new MissingMethodException(pointType.FullName, ".ctor");

        allGet = watch.GetProperty("All", Api.All)?.GetGetMethod(true) ?? throw new MissingMemberException(watch.FullName, "All");
        setOf = M(orbits, "SetOf", List(satelliteType), state, side); sees = M(watch, "Sees", flag, satelliteType, force); cloudy = M(watch, "Cloudy", flag, pointType);
        update = M(watch, "Update", none); compute = M(watch, "Compute", none, date); report = M(watch, "Report", none, passType);
        tasked = M(satelliteType, "Tasked", flag, typeof(long)); revolution = M(orbits, "Revolution", typeof(long), satelliteType, date);
        passAlong = M(orbits, "PassAlong", passType, satelliteType, typeof(IList<>).MakeGenericType(pointType), date, flag);
        fix = M(detection, "SatelliteFix", none, text, mover, text, flag); look = M(invasions, "SatelliteLook", none, text, site, kind);
        truth = M(knowledge, "Truth", flag, state, text, node); thin = M(knowledge, "Thin", flag, state, text); nextOver = M(board, "NextOurPassOver", text, sim, pointType);
        arrive = M(strikes, "Arrive", text, salvo); aiAllowance = M(strikes, "AiAllowance", load, force, pointType);
        wreck = strikes.GetMethods(Api.All).Single(m => m.Name == "Wreck" && m.GetParameters().Length == 4 && m.GetParameters()[2].ParameterType == number);
        landed = strikes.GetMethods(Api.All).Single(m => m.Name == "LandedOnSite" && m.GetParameters().Length == 8 && m.GetParameters()[0].ParameterType == order && m.GetParameters()[2].ParameterType == number);
        advance = M(sim, "Advance", none, date); ownerOf = M(state, "OwnerOf", text, text); positionOf = M(state, "Position", pointType, site); intelOf = M(state, "IntelOf", intel, text);
        commands = M(D("Sim.Career"), "Commands", flag, state, mover); rankIndex = M(D("Sim.PlayerCommander"), "RankIndex", whole, state);
        tell = M(state, "Tell", message, text, text, messageKind, level, typeof(Nullable<>).MakeGenericType(pointType), whole);
        will = M(war, "Of", number, state, text); willStart = M(war, "StartOf", number, state, text); willOn = M(war, "On", flag, state); willChange = M(war, "EventCard", none, state, text, number, text, flag);
        kinds = new[] { "Camera", "Radar", "Elint" }.Select(k => Enum.Parse(kind, k)).ToArray();
        contactKindMessage = Enum.Parse(messageKind, "Contact"); otherKind = Enum.Parse(messageKind, "Other"); routine = Enum.Parse(level, "Routine"); notice = Enum.Parse(level, "Notice"); alert = Enum.Parse(level, "Alert");
        airBase = Enum.Parse(baseKind.FieldType, "AirBase");
        Type session = Api.Type(a, "DynamicCampaignMod.Game.Battle.BattleSession"), campaign = Api.Type(a, "DynamicCampaignMod.Game.Session.CampaignSession");
        battlePlan = session.GetProperty("Plan", Api.All); battleSim = campaign.GetProperty("Sim", Api.All); battleStart = session.GetField("_startTime", Api.All);
        if (battlePlan?.GetGetMethod(true)?.IsStatic != true || battleSim?.PropertyType != sim || battleStart?.FieldType != typeof(float)) throw new MissingMemberException("BattleSession.Plan, CampaignSession.Sim");
    }

    private static void Install(Assembly a)
    {
        if (DcmAttach.Refusal(a, "the GCO satellites") is string refused)
        {
            Api.Log("GCO satellites not installed: " + refused);
            return;
        }
        Bind(a);
        WorldNuclear.Ready(a); LandMissiles.Ready(a); // both are asked for sides, strikes and targets
        Type me = typeof(WorldSpace);
        Api.Hooks(allGet, me, nameof(BeforeAll), null, HarmonyId, nameof(FinallyAll));
        Api.Postfix(setOf, me, nameof(AfterSetOf), HarmonyId);
        Api.Hooks(compute, me, nameof(BeforeCompute), null, HarmonyId);
        Api.Hooks(report, me, nameof(BeforeReport), null, HarmonyId);
        Api.Hooks(update, me, nameof(BeforeUpdate), nameof(AfterUpdate), HarmonyId);
        Api.Postfix(nextOver, me, nameof(AfterNextOver), HarmonyId);
        Api.Postfix(truth, me, nameof(AfterKnows), HarmonyId);
        Api.Postfix(thin, me, nameof(AfterKnows), HarmonyId);
        Api.Hooks(arrive, me, nameof(BeforeArrive), null, HarmonyId, nameof(FinallyArrive));
        Api.Hooks(wreck, me, nameof(BeforeWreck), null, HarmonyId);
        Api.Hooks(landed, me, nameof(BeforeWreck), null, HarmonyId);
        Api.Postfix(advance, me, nameof(AfterAdvance), HarmonyId);
        on = true;
        if (Stations && !MissileSiteStrikes.Hook(a)) Stations = false;
        Api.Log("GCO satellites installed: each side has its countries' own, " + GroundStation.All.Length + " ground stations" + (Stations ? "" : " (not to be struck)") + ", F11, Orders");
    }

    // ---- The campaign ---------------------------------------------------------------

    internal static SpaceWar War(object state) => !Running || state == null || !WorldNuclear.InWorld(state) || Tutorial(state) ? null : WorldScore.ScoreOf(state)?.Space;
    private static bool Tutorial(object state) => WorldNuclear.InTutorial(state);
    internal static DateTime Now(object state) => (DateTime)now.GetValue(state);
    private static IEnumerable<object> All(object list) => ((IEnumerable)list).Cast<object>();
    private static string Player(object state) => playerSide.GetValue(state) as string;

    internal static List<string> Nations(object state, string side)
    {
        foreach (object s in (IEnumerable)sides.GetValue(definitionField.GetValue(state)))
            if ((string)sideId.GetValue(s) == side) return (List<string>)sideNations.GetValue(s);
        return new List<string>();
    }

    internal static IEnumerable<GroundStation> StationsOf(object state, string side)
    {
        var nations = Nations(state, side);
        return GroundStation.All.Where(g => nations.Contains(g.Nation));
    }

    // His place in the ladder; a Theatre Commander has it all.
    internal static int Rank(object state) => mode.GetValue(state).ToString() == "TheatreCommander" ? 5 : (int)rankIndex.Invoke(null, new[] { state });
    internal const int JamRank = 2; // a sector's commander orders jamming; launches and shots are the theatre commander's
    internal static int TopRank => Math.Max(0, Math.Min(5, NuclearRules.FirstUseRank));
    private static bool Orders(object state, string side, int rank) => side == Player(state) && Rank(state) >= rank;

    internal static int BuiltJammers(object state, string side) => BuilderNuclear.Built(state, side, "IsJammer");

    internal static double Level(object state, string side, SpaceService s) => War(state) is SpaceWar w ? w.Level(side, Nations(state, side), s, Now(state)) : 1;

    // For the nuclear rules: whether a side sees missiles coming.
    internal static bool Warned(object state, string side)
    {
        try { return !(War(state) is SpaceWar w) || w.Warned(side, Nations(state, side), Now(state)) || BuilderNuclear.Built(state, side, "IsIcbmRadar") > 0; }
        catch (Exception ex) { Stop(ex); return true; }
    }

    private static object Tell(object state, string words, object kind, object level, object at = null, int mover = 0) => tell.Invoke(state, new[] { Player(state), words, kind, level, at, mover });

    // ---- A day's passes ------------------------------------------------------------------

    private sealed class Day
    {
        internal object State, Watch;
        internal DateTime Date, Shown;
        internal readonly List<SpaceOrbit> Orbits = new List<SpaceOrbit>();
        internal readonly List<SpacePass> Passes = new List<SpacePass>();
        internal int Next;
        internal List<double[]> Near = new List<double[]>();    // where the player's own forces are
        internal DateTime NearAt;
        internal int Passed, Found;
        internal readonly Dictionary<string, bool> Blind = new Dictionary<string, bool>();
    }
    private static Day day;
    [ThreadStatic] private static bool making;
    internal static long SpentMs; // for the tests

    internal static void BeforeAll(object __instance)
    {
        making = Running;
    }
    internal static void FinallyAll() { making = false; }

    private static string NameOf(SpaceService s) => s == SpaceService.Radar ? "Radar satellites" : s == SpaceService.Camera ? "Camera satellites" : "Signals satellites";
    private static object KindOf(SpaceService s) => kinds[s == SpaceService.Camera ? 0 : s == SpaceService.Radar ? 1 : 2];
    private static SpaceService ServiceOf(object kind) => Equals(kind, kinds[0]) ? SpaceService.Camera : Equals(kind, kinds[1]) ? SpaceService.Radar : SpaceService.Signals;
    private static readonly HashSet<string> theirs = new HashSet<string> { "KH-11", "RORSAT", "EORSAT" };

    // Only for the watch that flies them. Where DCM asks for a side's satellites
    // elsewhere (Cast: where a new group may appear unseen), it gets its own.
    internal static void AfterSetOf(object __0, object __1, object __result)
    {
        if (!making || __result == null || __1 == null) return;
        try
        {
            if (!(War(__0) is SpaceWar w)) return;
            string side = (string)sideId.GetValue(__1);
            var list = (IList)__result;
            foreach (object old in list.Cast<object>().Where(s => theirs.Contains(satId.GetValue(s) as string)).ToList()) list.Remove(old);
            int n = 0;
            foreach (var g in w.Groups((List<string>)sideNations.GetValue(__1)))
            {
                object made = Activator.CreateInstance(satelliteType, true);
                var orbit = SpaceOrbit.Of(g, side, WorldNuclear.CampaignId(__0) ?? "");
                satId.SetValue(made, "mno:" + orbit.Id); satName.SetValue(made, NameOf(g.Service)); satSide.SetValue(made, side); satKind.SetValue(made, KindOf(g.Service)); satSwath.SetValue(made, g.SwathNm);
                satInclination.SetValue(made, g.Inclination); satPeriod.SetValue(made, g.Minutes);
                // DCM counts from 1970, and turns the same orbit by its own way of counting: these are for its pictures only.
                double days = (new DateTime(2000, 1, 1) - new DateTime(1970, 1, 1)).TotalDays;
                satNodeRate.SetValue(made, orbit.NodePerDay); satNode.SetValue(made, orbit.Node - orbit.NodePerDay * days); satPhase.SetValue(made, orbit.Phase - 360 * (days * 1440 / g.Minutes % 1));
                orbit.Shown = made;
                lock (orbits) orbits[made] = orbit;
                list.Insert(n++, made);
            }
        }
        catch (Exception ex) { Stop(ex); }
    }
    private static readonly Dictionary<object, SpaceOrbit> orbits = new Dictionary<object, SpaceOrbit>();

    private static SpaceOrbit Orbit(object satellite)
    {
        lock (orbits) if (orbits.TryGetValue(satellite, out var known)) return known;
        double days = (new DateTime(2000, 1, 1) - new DateTime(1970, 1, 1)).TotalDays, minutes = (double)satPeriod.GetValue(satellite), rate = (double)satNodeRate.GetValue(satellite);
        return new SpaceOrbit
        {
            Id = satId.GetValue(satellite) as string, Side = satSide.GetValue(satellite) as string, Service = ServiceOf(satKind.GetValue(satellite)), SwathNm = (double)satSwath.GetValue(satellite),
            Inclination = (double)satInclination.GetValue(satellite), Minutes = minutes, NodePerDay = rate, Node = (double)satNode.GetValue(satellite) + rate * days % 360,
            Phase = (double)satPhase.GetValue(satellite) + 360 * (days * 1440 / minutes % 1), Shown = satellite
        };
    }

    // DCM's own working out of two days is replaced: with this many satellites
    // it would take seconds, and fill the Intelligence window with hundreds of rows.
    internal static bool BeforeCompute(object __instance, DateTime __0)
    {
        if (!Running) return true;
        try
        {
            object state = watchState.GetValue(__instance);
            if (!(War(state) is SpaceWar w)) return true;
            var clock = Stopwatch.StartNew();
            lock (orbits) orbits.Clear();
            watchAll.SetValue(__instance, null);
            var satellites = (IList)allGet.Invoke(__instance, null);
            if (day == null || !ReferenceEquals(day.State, state)) day = new Day { State = state };
            if (w.ToldAt == default) w.ToldAt = w.WarnedAt = Now(state);
            day.Watch = __instance; day.Date = __0; day.Next = 0; day.Passes.Clear(); day.Orbits.Clear();
            day.Orbits.AddRange(satellites.Cast<object>().Select(Orbit));
            DateTime since = (DateTime)reported.GetValue(state);
            foreach (var o in day.Orbits) SpacePass.Into(day.Passes, o, __0.AddMinutes(-15), __0.AddHours(36));
            day.Passes.RemoveAll(p => p.End <= since || !Tasked(p));
            day.Passes.Sort((a, b) => a.End != b.End ? a.End.CompareTo(b.End) : string.CompareOrdinal(a.Orbit.Id, b.Orbit.Id));
            w.Changed = false;
            watchDay.SetValue(__instance, __0);
            Show(state, w);
            SpentMs += clock.ElapsedMilliseconds;
            return false;
        }
        catch (Exception ex) { Stop(ex); return true; }
    }

    // The campaign's own list, for its map layer and Intelligence window: each
    // side's next looks at the player's forces, a few of each.
    internal const int ShownMost = 8;
    private static void Show(object state, SpaceWar w)
    {
        day.Shown = Now(state);
        Near(state);
        var list = (IList)watchPasses.GetValue(day.Watch);
        list.Clear();
        string player = Player(state);
        var counted = new Dictionary<bool, int> { [true] = 0, [false] = 0 };
        for (int i = day.Next; i < day.Passes.Count && (counted[true] < ShownMost || counted[false] < ShownMost); i++)
        {
            var p = day.Passes[i];
            bool ours = p.Orbit.Side == player;
            if (counted[ours] >= ShownMost || p.Start > day.Shown.AddHours(24) || !day.Near.Any(n => p.Covers(n[0], n[1]))) continue;
            object shown = Made(state, p, ours);
            if (shown == null) continue;
            counted[ours]++; list.Add(shown);
        }
        watchNext.SetValue(day.Watch, 0);
        watchRevision.SetValue(day.Watch, (int)watchRevision.GetValue(day.Watch, null) + 1, null);
    }

    private static object Made(object state, SpacePass p, bool ours)
    {
        // One line on the map: it ends where the globe is cut.
        var track = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(pointType));
        double middle = p.Lon[p.Lon.Length / 2];
        for (int i = 0; i < p.Lat.Length; i++) track.Add(place.Invoke(new object[] { p.Lat[i], middle + SpaceOrbit.Turn(p.Lon[i] - middle) }));
        return passAlong.Invoke(null, new[] { p.Orbit.Shown, track, p.Start, ours });
    }

    // Own commanded forces, or nobody's: then every force of the side.
    private static void Near(object state)
    {
        day.NearAt = Now(state);
        string player = Player(state);
        var his = All(taskForces.GetValue(state)).Where(t => (string)moverSide.GetValue(t) == player).ToList();
        var own = his.Where(t => (bool)commands.Invoke(null, new[] { state, t })).ToList();
        day.Near = (own.Count > 0 ? own : his).Select(t => Point(moverPosition.GetValue(t))).ToList();
        if (day.Near.Count > 0) return;
        // An air base's commander has no ships: his side's bases stand for them.
        day.Near = WorldNuclear.Bases(state).Where(b => WorldNuclear.Owner(state, b) == player).Select(b => Point(WorldNuclear.Position(state, b))).ToList();
    }

    private static double[] Point(object at) => new[] { (double)lat.GetValue(at), (double)lon.GetValue(at) };

    // Other mods' satellites may look only on some of their rounds.
    private static bool Tasked(SpacePass p) => p.Orbit.Ours || (bool)tasked.Invoke(p.Orbit.Shown, new[] { revolution.Invoke(null, new[] { p.Orbit.Shown, p.Start }) });

    internal static bool BeforeReport(object __instance) => !(Running && War(watchState.GetValue(__instance)) != null); // told in AfterUpdate

    internal static void BeforeUpdate(object __instance)
    {
        if (!Running) return;
        try
        {
            if (War(watchState.GetValue(__instance)) is SpaceWar w && w.Changed) watchDay.SetValue(__instance, DateTime.MinValue);
        }
        catch (Exception ex) { Stop(ex); }
    }

    internal static void AfterNextOver(object __0, object __1, ref string __result)
    {
        if (!Running || day == null || string.IsNullOrEmpty(__result)) return;
        try
        {
            object state = simState.GetValue(__0);
            if (!ReferenceEquals(day.State, state) || War(state) == null) return;
            var at = Point(__1); DateTime from = Now(state); string player = Player(state);
            var next = day.Passes.Skip(day.Next).FirstOrDefault(p => p.Orbit.Side == player && p.Start >= from && p.Start <= from.AddHours(24) && p.Covers(at[0], at[1]));
            __result = next == null ? "No satellite of ours passes over it in the next 24 hours." : "Our next satellites over it: " + GroundStation.Words(next.Orbit.Service) + ", " + MissileSite.At(next.End) + ".";
        }
        catch (Exception ex) { Stop(ex); }
    }

    // ---- What they see --------------------------------------------------------------------------

    internal static void AfterUpdate(object __instance)
    {
        if (!Running) return;
        try
        {
            object state = watchState.GetValue(__instance);
            if (!(War(state) is SpaceWar w) || day == null || !ReferenceEquals(day.State, state) || !(bool)fog.GetValue(definitionField.GetValue(state))) return;
            var clock = Stopwatch.StartNew();
            DateTime at = Now(state);
            if (at >= day.NearAt.AddHours(1) || at < day.NearAt) Near(state);
            if (at >= day.Shown.AddHours(2) || at < day.Shown) Show(state, w);
            List<object> groups = null;
            List<double[]> spots = null;
            for (; day.Next < day.Passes.Count && day.Passes[day.Next].End <= at; day.Next++)
            {
                if (groups == null) { groups = All(taskForces.GetValue(state)).ToList(); spots = groups.Select(g => Point(moverPosition.GetValue(g))).ToList(); }
                Flown(state, w, day.Passes[day.Next], groups, spots, at);
            }
            Deliver(state, w, at);
            Asked(state, w, at);
            Digest(state, at);
            SpentMs += clock.ElapsedMilliseconds;
        }
        catch (Exception ex) { Stop(ex); }
    }

    private static bool PlansOnContacts(object state, SpaceWar w, string side) => w.Hunted || Blinded(state, side);

    private static void Flown(object state, SpaceWar w, SpacePass p, List<object> groups, List<double[]> spots, DateTime at)
    {
        string side = p.Orbit.Side, player = Player(state);
        bool ours = side == player;
        if (!w.Works(side, Nations(state, side), p.Orbit.Service, at, SpaceWar.Draw(p.Orbit.Id + p.Start.Ticks))) return;
        // An enemy that plans on the truth has no use for the list; the player is told that it looks.
        bool kept = ours || PlansOnContacts(state, w, side);
        int rank = ours ? Rank(state) : 5;
        double reach = SpaceWar.ReachNm(rank), minutes = ours ? w.Delay(rank, side, Nations(state, side), at) : 10;
        if (ours) day.Passed++;
        bool under = false;
        for (int i = 0; i < groups.Count; i++)
        {
            if ((string)moverSide.GetValue(groups[i]) == side) continue;
            double la = spots[i][0], lo = spots[i][1];
            if (ours && !Within(la, lo, reach) || !p.Covers(la, lo) || !(bool)sees.Invoke(day.Watch, new[] { p.Orbit.Shown, groups[i] })) continue;
            under = true;
            if (!ours) Watched(state, groups[i], la, lo, p.Orbit.Service, at); // the map shows the player that it did
            if (kept) w.Looks.Add(new SpaceWar.Look { Side = side, Source = "satellite " + satName.GetValue(p.Orbit.Shown) + " pass", Mover = (int)moverId.GetValue(groups[i]), Lat = la, Lon = lo, Known = p.Orbit.Service != SpaceService.Signals, Seen = at, At = at.AddMinutes(minutes) });
        }
        if (!ours && under) w.Under++;
        if (!kept) return;
        foreach (object b in WorldNuclear.Bases(state))
        {
            string owner = WorldNuclear.Owner(state, b);
            if (owner == null || owner == side) continue;
            object spot = WorldNuclear.Position(state, b); var q = Point(spot);
            if (p.Covers(q[0], q[1]) && (!ours || Within(q[0], q[1], reach))) LookAt(state, side, b, spot, p.Orbit.Service);
        }
    }

    // As DCM's own satellites do: a radar tells nothing of an airfield, a camera nothing through cloud.
    private static bool LookAt(object state, string side, object b, object spot, SpaceService s)
    {
        if (s == SpaceService.Camera && (bool)cloudy.Invoke(day.Watch, new[] { spot }) || s == SpaceService.Radar && Equals(baseKind.GetValue(b), airBase)) return false;
        look.Invoke(watchInvasions.GetValue(day.Watch), new[] { side, b, KindOf(s) });
        return true;
    }

    private static bool Within(double la, double lo, double nm) => nm > 12000 || day.Near.Any(n => WorldScore.Miles(n[0], n[1], la, lo) <= nm);

    // Pictures reach whoever needs them after a while, with the place and the
    // time of the look: an older one never replaces a fresher report.
    private static void Deliver(object state, SpaceWar w, DateTime at)
    {
        if (w.Looks.Count == 0 || !w.Looks.Any(l => l.At <= at)) return;
        var groups = All(taskForces.GetValue(state)).ToDictionary(t => (int)moverId.GetValue(t));
        object detection = watchDetection.GetValue(day.Watch);
        string player = Player(state);
        foreach (var l in w.Looks.Where(l => l.At <= at).ToList())
        {
            w.Looks.Remove(l);
            if (!groups.TryGetValue(l.Mover, out object group)) continue;
            bool ours = l.Side == player;
            var contacts = (IDictionary)intelContacts.GetValue(intelOf.Invoke(state, new object[] { l.Side }));
            object had = contacts.Contains(l.Mover) ? contacts[l.Mover] : null;
            DateTime before = had == null ? DateTime.MinValue : (DateTime)contactSeen.GetValue(had);
            if (before >= l.Seen) continue;
            fix.Invoke(detection, new[] { l.Side, group, l.Source, (object)l.Known });
            object contact = contacts[l.Mover];
            if (contact == null) continue;
            object spot = place.Invoke(new object[] { l.Lat, l.Lon });
            contactPosition.SetValue(contact, spot); contactSeen.SetValue(contact, l.Seen);
            if ((DateTime)contactFixTime.GetValue(contact) > l.Seen) { contactFixTime.SetValue(contact, l.Seen); contactFixPosition.SetValue(contact, spot); }
            if (!ours) continue;
            day.Found++;
            if (before < l.Seen.AddHours(-12)) { w.New++; w.Newest = Words(l.Lat, l.Lon); }
        }
    }

    private static string Words(double la, double lo)
    {
        lo = SpaceOrbit.Turn(lo);
        string at = Math.Abs(la).ToString("0") + (la < 0 ? "S " : "N ") + Math.Abs(lo).ToString("0") + (lo < 0 ? "W" : "E");
        if (day.Near.Count == 0) return at;
        return at + ", " + day.Near.Min(n => WorldScore.Miles(n[0], n[1], la, lo)).ToString("#,0") + " nm from " + (day.Near.Count == 1 ? "you" : "your nearest forces");
    }

    internal const double DigestHours = 6, WarnHours = 12;

    private static void Digest(object state, DateTime at)
    {
        var w = War(state);
        if (w == null) return;
        if (at < w.ToldAt || at < w.WarnedAt) { w.ToldAt = w.WarnedAt = at; }
        // A calm campaign has both in its daily summary (CalmRules.cs).
        var calm = WorldCalm.Calm(state);
        if (at >= w.ToldAt.AddHours(DigestHours))
        {
            // Nothing new is no message.
            if (w.New > 0 && calm != null) calm.Count("located", w.New);
            else if (w.New > 0) Tell(state, "Satellites, last " + DigestHours.ToString("0") + " hours: " + (w.New == 1 ? "one group located that we had lost or not seen before" : w.New + " groups located that we had lost or not seen before") + ", the latest at " + w.Newest + ".", contactKindMessage, notice);
            w.ToldAt = at; w.New = day.Found = day.Passed = 0;
        }
        if (at >= w.WarnedAt.AddHours(WarnHours))
        {
            if (w.Under > 0 && calm != null) calm.Count("looked at", w.Under);
            else if (w.Under > 0) Tell(state, "Enemy satellites looked at our forces at sea " + (w.Under == 1 ? "once" : w.Under + " times") + " in the last " + WarnHours.ToString("0") + " hours.", contactKindMessage, routine);
            w.WarnedAt = at; w.Under = 0;
        }
    }

    // ---- A look the player asked for ------------------------------------------------------------

    internal static List<SpaceWar.Ask> Places(object state)
    {
        if (day == null || !ReferenceEquals(day.State, state)) return new List<SpaceWar.Ask>();
        string player = Player(state), enemy = CampaignScore.Other(player);
        var all = new List<SpaceWar.Ask>();
        DateTime at = Now(state);
        foreach (DictionaryEntry e in (IDictionary)intelContacts.GetValue(intelOf.Invoke(state, new object[] { player })))
        {
            DateTime seen = (DateTime)contactSeen.GetValue(e.Value);
            if (at < seen.AddHours(1) || at > seen.AddHours(48)) continue;
            var q = Point(contactPosition.GetValue(e.Value));
            all.Add(new SpaceWar.Ask { Place = "c:" + e.Key, Name = "the last known place of " + (contactName.GetValue(e.Value) as string ?? "a contact"), Lat = q[0], Lon = q[1] });
        }
        foreach (object b in WorldNuclear.Bases(state).Where(b => WorldNuclear.Owner(state, b) == enemy))
        {
            var q = Point(WorldNuclear.Position(state, b));
            all.Add(new SpaceWar.Ask { Place = (string)baseId.GetValue(b), Name = WorldNuclear.Name(b), Lat = q[0], Lon = q[1] });
        }
        double Off(SpaceWar.Ask a) => day.Near.Count == 0 ? 0 : day.Near.Min(n => WorldScore.Miles(n[0], n[1], a.Lat, a.Lon));
        return all.OrderBy(Off).ThenBy(a => a.Place, StringComparer.Ordinal).Take(30).ToList();
    }

    internal static string AskFor(object state, SpaceWar.Ask p)
    {
        string player = Player(state); DateTime at = Now(state); var w = War(state);
        if (w == null || w.AskedToday(at) >= SpaceWar.AsksADay(Rank(state))) return "No more looks for you today.";
        double hours = w.AskHours(player, Nations(state, player), at);
        WorldScore.Change(state, s => s.Space.Asks.Add(new SpaceWar.Ask { Place = p.Place, Name = p.Name, Lat = p.Lat, Lon = p.Lon, Given = at, At = at.AddHours(hours) }));
        return "A satellite is being turned to " + p.Name + ": pictures in about " + hours.ToString("0") + " hours.";
    }

    private static void Asked(object state, SpaceWar w, DateTime at)
    {
        foreach (var a in w.Asks.Where(a => a.At <= at && a.Name != null).ToList())
        {
            string side = Player(state), name = a.Name; var nations = Nations(state, side);
            a.Name = null; // done; it still counts for the day
            bool radar = w.Count(nations, SpaceService.Radar) * w.Share(side, nations, SpaceService.Radar, at) >= 0.5;
            object spot = place.Invoke(new object[] { a.Lat, a.Lon });
            // Each kind by itself: a radar sees ships in any weather and nothing of an airfield, a camera needs light and a clear sky.
            bool camera = w.Count(nations, SpaceService.Camera) * w.Share(side, nations, SpaceService.Camera, at) >= 0.5 && SpaceOrbit.Sun(a.Lat, a.Lon, at) >= SpacePass.Light && !(bool)cloudy.Invoke(day.Watch, new[] { spot });
            if (!radar && !camera) { Tell(state, "The look at " + name + " brought nothing: " + (w.Share(side, nations, SpaceService.Radar, at) < 1 ? "our satellites are being disturbed." : "no radar satellite, and no light or too much cloud for a camera."), contactKindMessage, notice, spot); continue; }
            object satellite = Activator.CreateInstance(satelliteType, true);
            satKind.SetValue(satellite, KindOf(radar ? SpaceService.Radar : SpaceService.Camera)); satSide.SetValue(satellite, side);
            int found = 0;
            foreach (object t in All(taskForces.GetValue(state)).Where(t => (string)moverSide.GetValue(t) != side))
            {
                var q = Point(moverPosition.GetValue(t));
                if (WorldScore.Miles(q[0], q[1], a.Lat, a.Lon) > SpaceWar.AskNm || !(bool)sees.Invoke(day.Watch, new[] { satellite, t })) continue;
                fix.Invoke(watchDetection.GetValue(day.Watch), new[] { side, t, "satellite look you asked for", (object)true });
                found++;
            }
            object b = WorldNuclear.Bases(state).FirstOrDefault(x => (string)baseId.GetValue(x) == a.Place);
            // The pictures of a place ashore come from every kind that can have one.
            bool seen = false;
            if (b != null && WorldNuclear.Owner(state, b) != side) { if (radar) seen |= LookAt(state, side, b, spot, SpaceService.Radar); if (camera) seen |= LookAt(state, side, b, spot, SpaceService.Camera); }
            Tell(state, "The look you asked for, " + name + ": " + (found == 0 ? "no ships at sea within " + SpaceWar.AskNm.ToString("0") + " nm" : found == 1 ? "one group at sea within " + SpaceWar.AskNm.ToString("0") + " nm" : found + " groups at sea within " + SpaceWar.AskNm.ToString("0") + " nm") + (seen ? "; new pictures of the base." : b != null && WorldNuclear.Owner(state, b) != side ? "; none of the base itself, for want of light or a clear sky." : "."), contactKindMessage, notice, spot);
        }
    }

    // ---- An enemy that no longer sees ---------------------------------------------------------------

    private static bool Blinded(object state, string side) => day != null && ReferenceEquals(day.State, state) && day.Blind.TryGetValue(side, out bool blind) && blind;

    // Asked all through an enemy's planning, so the answer is kept from the last hour's turn.
    internal static void AfterKnows(object __0, string __1, ref bool __result)
    {
        if (!__result || !Running || __0 == null || __1 == null || day == null || !ReferenceEquals(day.State, __0) || __1 == Player(__0)) return;
        if (day.Blind.TryGetValue(__1, out bool blind) && blind || day.Blind.TryGetValue("hunt", out bool hunts) && hunts) __result = false;
    }

    internal static void Refresh(object state)
    {
        if (!(War(state) is SpaceWar w) || day == null || !ReferenceEquals(day.State, state)) return;
        string player = Player(state), enemy = CampaignScore.Other(player); DateTime at = Now(state);
        bool known = day.Blind.ContainsKey(enemy), was = Blinded(state, enemy), blind = w.Blind(enemy, Nations(state, enemy), at);
        day.Blind[enemy] = blind; day.Blind["hunt"] = w.Hunted;
        if (blind == was || w.Hunted || !known) return; // not told again after loading
        Tell(state, blind ? "Intelligence: the enemy's satellites over the sea are mostly out of action. He no longer knows where our ships are unless his own forces find them."
            : "Intelligence: the enemy's satellites see our ships again.", otherKind, notice);
    }

    // ---- Cruise missiles without navigation satellites ------------------------------------------------

    [ThreadStatic] private static double aim;

    internal static void BeforeArrive(object __instance, object __0, out bool __state)
    {
        __state = false;
        if (!Running || __0 == null) return;
        try
        {
            object state = strikesState.GetValue(__instance);
            if (!(War(state) is SpaceWar w) || WorldNuclear.IsNuclear(salvoWeapon.GetValue(__0) as string)) return;
            string side = salvoSide.GetValue(__0) as string;
            aim = w.Aim(side, Nations(state, side), Now(state)); __state = true;
        }
        catch (Exception ex) { Stop(ex); }
    }
    internal static void FinallyArrive(bool __state) { if (__state) aim = 0; }
    internal static void BeforeWreck(ref double __2) { if (aim > 0 && aim < 1) __2 *= aim; }

    // ---- The hour's turn -------------------------------------------------------------------------------

    private static object turned;
    private static DateTime turnedAt;

    internal static void AfterAdvance(object __instance)
    {
        if (!Running) return;
        try
        {
            object state = simState.GetValue(__instance);
            DateTime at = Now(state);
            if (ReferenceEquals(turned, state) && at >= turnedAt && at < turnedAt.AddHours(1)) return;
            bool first = !ReferenceEquals(turned, state);
            turned = state; turnedAt = at;
            if (War(state) is SpaceWar w) Turn(__instance, state, w, at, first);
        }
        catch (Exception ex) { Stop(ex); }
    }

    private static void Turn(object sim, object state, SpaceWar w, DateTime at, bool first)
    {
        if (w.Day == default) { w.Day = at.Date; w.Hunted = EnemyHunts && (at - (DateTime)begins.GetValue(definitionField.GetValue(state))).TotalDays < 1; } // one from before satellites keeps its enemy
        if (first) BuiltSpace.Attach(state.GetType().Assembly);
        string player = Player(state);
        if (player == null) return;
        w.Forget(at);
        foreach (var l in w.Up(at))
            if (l.Side == player) Tell(state, "New satellites in orbit from " + GroundStation.Of(l.Site).Name + ": " + SpaceWar.LiftGives(l.Service) + " " + GroundStation.Kinds(l.Service) + ".", otherKind, notice);
        var worn = w.Wears(at);
        int lost = worn.Count(p => Nations(state, player).Contains(p.Key));
        if (lost > 0) Tell(state, "Fragments of shot-down satellites have destroyed " + (lost == 1 ? "one satellite" : lost + " satellites") + " of ours. They hit every country's.", otherKind, notice);
        foreach (string side in new[] { CampaignScore.Blue, CampaignScore.Red })
        {
            if (!w.Open(side) && !SpaceWar.Never && (bool)willOn.Invoke(null, new[] { state }) && SpaceWar.Losing(Will(state, side), (double)willStart.Invoke(null, new object[] { state, side }), Will(state, CampaignScore.Other(side))) && Shooters(state, w, side, at).Any())
            {
                w.Release(side, SpaceWar.Loses, at);
                Tell(state, side == player ? "We are behind in this war: weapons against satellites are released. " + (Orders(state, side, TopRank) ? "Order them with F11, Orders." : "The theatre commander decides on their use.")
                    : "Intelligence: the enemy has released his weapons against satellites.", otherKind, notice);
            }
            Staff(sim, state, w, side, at, side == player);
        }
        Refresh(state);
    }

    private static double Will(object state, string side) => (double)will.Invoke(null, new object[] { state, side });

    // What an enemy does in orbit, and the player's headquarters where the order is not his.
    private static void Staff(object sim, object state, SpaceWar w, string side, DateTime at, bool his)
    {
        var nations = Nations(state, side); string enemy = CampaignScore.Other(side); var against = Nations(state, enemy);
        bool Due(string what, double first, double again)
        {
            string key = side + " " + what;
            if (!w.Next.TryGetValue(key, out DateTime next)) { w.Next[key] = at.AddHours(first + 12 * SpaceWar.Draw(key + at.Ticks)); return false; }
            if (next > at) return false;
            w.Next[key] = at.AddHours(again);
            return true;
        }

        if (!(his && Orders(state, side, JamRank)) && Due("jam", 18, his ? 42 : 30) && w.JamsFree(side, nations, BuiltJammers(state, side), at) > 0)
        {
            var choices = new[] { SpaceService.Radar, SpaceService.Comms, SpaceService.Navigation, SpaceService.Camera }.Where(s => w.Count(against, s) > 0).ToList();
            var s = choices[(int)(SpaceWar.Draw(side + "jam" + at.Ticks) * choices.Count) % choices.Count];
            if (w.Disturb(side, nations, BuiltJammers(state, side), s, at) == null)
                Tell(state, his ? "Headquarters is jamming the enemy's " + GroundStation.Kinds(s) + " satellites for " + SpaceWar.JamHours.ToString("0") + " hours." : "Our " + GroundStation.Kinds(s) + " satellites are being jammed." + Effect(s), otherKind, his ? routine : notice);
        }

        if (!(his && Orders(state, side, TopRank)) && Due("lift", 48, 96))
        {
            // Losses first; nothing more without an order.
            foreach (var pad in w.Pads(nations, at))
            {
                var short_ = SpaceWar.Each.Where(s => w.Of(pad.Nation)[(int)s] + w.Lifts.Where(l => l.Nation == pad.Nation && l.Service == s).Sum(l => SpaceWar.LiftGives(s)) < SpaceWar.Began(pad.Nation, s)).ToList();
                if (short_.Count == 0) continue;
                w.Send(side, pad, short_[0], at);
                break;
            }
        }

        if (w.Open(side) && !(his && Orders(state, side, TopRank)))
        {
            int mine = w.Shot.TryGetValue(side, out int m) ? m : 0, other = w.Shot.TryGetValue(enemy, out int o) ? o : 0;
            if ((other > mine || w.Why[side] == SpaceWar.Loses) && Due("shot", 6, SpaceWar.ShotAiHours)) Shoot(state, side, w.Best(against));
            if (!his && !SpaceWar.NoBurst && w.Burst == null && WorldNuclear.Rules(state)?.Open(side) == true && Low(w, nations) < 0.5 * Low(w, against) && Warheads(state, side).Any() && Due("burst", 24, 240)) Burst(state, side);
        }

        if (!his && Struck && Due("station", 36, 48)) Raid(sim, state, w, side, enemy, at);
    }

    private static int Low(SpaceWar w, List<string> nations) => SpaceWar.Each.Where(SpaceWar.Low).Sum(s => w.Count(nations, s));

    internal static string Effect(SpaceService s) => s == SpaceService.Comms ? " Reports reach you later." : s == SpaceService.Navigation ? " Our land-attack missiles are less accurate." : s == SpaceService.Warning ? "" : " We see less of the sea.";

    // A few cruise missiles at a station in reach of one of the enemy's groups, from what DCM's AI may spare.
    private static void Raid(object sim, object state, SpaceWar w, string side, string enemy, DateTime at)
    {
        object strikes = WorldNuclear.Strikes(sim);
        foreach (object t in All(taskForces.GetValue(state)).Where(t => (string)moverSide.GetValue(t) == side && (bool)atSea.GetValue(t, null)).OrderBy(t => (int)moverId.GetValue(t)))
            foreach (var g in StationsOf(state, enemy).Where(g => !w.Out(g.Id, at)))
            {
                var q = Point(moverPosition.GetValue(t));
                if (WorldScore.Miles(q[0], q[1], g.Lat, g.Lon) > 1500) continue;
                var spare = (Dictionary<string, int>)aiAllowance.Invoke(strikes, new[] { t, place.Invoke(new object[] { g.Lat, g.Lon }) });
                int n = Math.Min(8, spare.Values.Sum());
                if (n < 4 || MissileSiteStrikes.Fire(strikes, t, g, n, spare) != null) continue;
                return;
            }
    }

    // ---- Orders in orbit ----------------------------------------------------------------------------------

    internal static string Jam(object state, string side, SpaceService s)
    {
        string no = "The order was refused.";
        if (!Orders(state, side, JamRank)) return no;
        DateTime at = Now(state);
        WorldScore.Change(state, x => no = x.Space.Disturb(side, Nations(state, side), BuiltJammers(state, side), s, at));
        if (no != null) return no;
        Refresh(state);
        return "Jamming the enemy's " + GroundStation.Kinds(s) + " satellites until " + MissileSite.At(at.AddHours(SpaceWar.JamHours)) + ".";
    }

    internal static string Launch(object state, string side, SpaceService s)
    {
        if (!Orders(state, side, TopRank) || !(War(state) is SpaceWar w)) return "The order was refused.";
        DateTime at = Now(state); var purse = (Dictionary<string, int>)points.GetValue(state);
        var pad = w.Pads(Nations(state, side), at).FirstOrDefault(p => w.Room(p.Nation, s));
        if (pad == null) return "No launch site of ours is free for it.";
        if (!purse.TryGetValue(side, out int have) || have < SpaceWar.LiftCost(s)) return "It costs " + SpaceWar.LiftCost(s) + " points, and we have " + have + ".";
        purse[side] = have - SpaceWar.LiftCost(s);
        SpaceWar.Lift lift = null;
        WorldScore.Change(state, x => lift = x.Space.Send(side, pad, s, at));
        return "A rocket for " + GroundStation.Words(s) + " goes up from " + pad.Name + " on " + MissileSite.At(lift.At) + ".";
    }

    internal static string Release(object state, string side)
    {
        if (!Orders(state, side, TopRank) || SpaceWar.Never || !(War(state) is SpaceWar w) || w.Open(side)) return "The order was refused.";
        WorldScore.Change(state, x => x.Space.Release(side, SpaceWar.Ordered, Now(state)));
        return "Our weapons against satellites are released.";
    }

    // What a side can shoot with now: batteries ashore, and ships at sea with SM-3.
    internal sealed class Shooter { internal string Name; internal GroundStation Site; internal Dictionary<string, int> Magazine; internal string Round; internal int Built; internal double Chance; }

    internal static IEnumerable<Shooter> Shooters(object state, SpaceWar w, string side, DateTime at)
    {
        foreach (var g in w.Batteries(Nations(state, side), at)) yield return new Shooter { Name = g.Name, Site = g, Chance = SpaceWar.Hits };
        // Sites built with the Construction Extension: each needs a day between shots.
        int built = BuilderNuclear.Built(state, side, "IsAsat");
        if (built > 0 && !(w.Next.TryGetValue(side + " built", out DateTime again) && again > at)) yield return new Shooter { Name = "Our anti-satellite site", Built = built, Chance = SpaceWar.Hits };
        foreach (object t in All(taskForces.GetValue(state)))
        {
            if ((string)moverSide.GetValue(t) != side || !(bool)atSea.GetValue(t, null)) continue;
            foreach (object h in All(ships.GetValue(t)))
            {
                var ammo = (Dictionary<string, int>)hullAmmo.GetValue(h);
                string round = ammo.Where(a => a.Value > 0 && Sm3(a.Key) > 0).OrderByDescending(a => Sm3(a.Key)).ThenBy(a => a.Key, StringComparer.Ordinal).Select(a => a.Key).FirstOrDefault();
                if (round != null) yield return new Shooter { Name = hullName.GetValue(h) as string ?? "a ship of " + moverName.GetValue(t), Magazine = ammo, Round = round, Chance = Sm3(round) };
            }
        }
    }

    // SM-3 by its file's name: RIM-161D is Block IIA, which reaches most low orbits; B and C shot one down at 247 km.
    internal static double Sm3(string round)
    {
        string plain = MissileNetworkRules.Plain(round);
        return plain.Contains("rim161d") || plain.Contains("sm3blk2") || plain.Contains("sm3block2") ? SpaceWar.Hits : plain.Contains("rim161") || plain.Contains("sm3blk1") || plain.Contains("sm3block1") ? SpaceWar.HitsOld : 0;
    }

    internal static string Fire(object state, string side, SpaceService s) =>
        !Orders(state, side, TopRank) || War(state)?.Open(side) != true ? "The order was refused: weapons against satellites are locked." : Shoot(state, side, s);

    private static string Shoot(object state, string side, SpaceService s)
    {
        var w = War(state); DateTime at = Now(state); string other = CampaignScore.Other(side), player = Player(state);
        bool his = side == player;
        var with = Shooters(state, w, side, at).OrderByDescending(x => x.Chance).FirstOrDefault();
        string nation = w.Target(Nations(state, other), s);
        if (with == null) return "Nothing of ours can reach them now: it takes a ship at sea with SM-3, or a battery ashore.";
        if (nation == null) return "The enemy has none left of that kind.";
        bool hit = false, first = false, released = false;
        WorldScore.Change(state, x =>
        {
            if (with.Site != null) { x.Space.Fired.TryGetValue(with.Site.Id, out int gone); x.Space.Fired[with.Site.Id] = gone + 1; }
            else if (with.Built > 0) x.Space.Next[side + " built"] = at.AddHours(24.0 / with.Built);
            else with.Magazine[with.Round]--;
            hit = x.Space.Hit(side, nation, s, with.Chance, SpaceWar.Draw(side + with.Name + at.Ticks + x.Space.Try(side) + x.Space.Of(nation)[(int)s]));
            released = x.Space.Release(other, SpaceWar.First, at);
            if (hit) first = x.SpaceUse(side, "a satellite of " + WorldSidesRules.Name(nation), at);
        });
        if (first && (bool)willOn.Invoke(null, new[] { state })) willChange.Invoke(null, new object[] { state, side, SpaceWar.FirstWill, "the first satellite shot down in this war", true });
        string what = (hit ? "shot down" : "missed") + " a " + GroundStation.Kinds(s) + " satellite of " + WorldSidesRules.Name(nation);
        Tell(state, his ? with.Name + " " + what + "." + (released ? " The enemy will answer in kind." : "")
            : hit ? "The enemy shot down one of our " + GroundStation.Kinds(s) + " satellites." + Effect(s) + (released ? " Our own weapons against satellites are released." : "")
            : "The enemy shot at one of our satellites and missed." + (released ? " Our own weapons against satellites are released." : ""), otherKind, alert);
        Refresh(state);
        return with.Name + " " + what + ".";
    }

    internal static IEnumerable<MissileSite> Warheads(object state, string side) => !LandMissiles.On ? Enumerable.Empty<MissileSite>() : LandMissiles.Of(state, side).Where(m => LandMissiles.Left(state, m) > 0 && LandMissiles.Shut(state, m) == null);

    internal static string Blast(object state, string side) =>
        SpaceWar.NoBurst || !Orders(state, side, TopRank) || WorldNuclear.Rules(state)?.Open(side) != true || !Warheads(state, side).Any() ? "The order was refused." : Burst(state, side);

    private static string Burst(object state, string side)
    {
        var from = Warheads(state, side).OrderByDescending(m => LandMissiles.Left(state, m)).First();
        int gone = 0;
        WorldScore.Change(state, x => { x.Nuclear.Fire(from.Id, 1); gone = x.Space.Blast(Now(state)); });
        WorldNuclear.Charge(state, side, 1, "low orbit", 0, "a warhead from " + from.Name + " went off above the atmosphere. About two thirds of all satellites in low orbits are lost, " + gone + " in all, whoever they belong to. ");
        Refresh(state);
        return "The warhead went off in orbit. " + gone + " satellites are lost, whoever they belonged to.";
    }

    // ---- In a battle: missiles that are told of their target by satellite ------------------------------------

    private static PropertyInfo battlePlan, battleSim;
    private static FieldInfo battleStart;
    private static int linkAsked = int.MinValue;
    private static bool ourLink = true, theirLink = true;

    internal static bool Link(Taskforce of)
    {
        if (!Running || battlePlan == null) return true;
        try
        {
            int tick = System.Environment.TickCount;
            if (unchecked(tick - linkAsked) > 5000 || unchecked(tick - linkAsked) < 0)
            {
                linkAsked = tick; ourLink = theirLink = true;
                object sim = battlePlan.GetValue(null, null) == null || (float)battleStart.GetValue(null) < 0 ? null : battleSim.GetValue(null, null), state = sim == null ? null : simState.GetValue(sim);
                if (War(state) is SpaceWar w)
                {
                    string player = Player(state), enemy = CampaignScore.Other(player); DateTime at = Now(state);
                    bool ours = w.Links(player, Nations(state, player), at), other = w.Links(enemy, Nations(state, enemy), at);
                    if (!ours || !other) Api.Log("GCO satellites: no updates by satellite for missiles of " + (ours ? "the enemy" : other ? "our side" : "either side") + " in this battle");
                    ourLink = ours; theirLink = other;
                }
            }
            return of == Globals._enemyTaskforce ? theirLink : ourLink;
        }
        catch (Exception ex) { Stop(ex); return true; }
    }
}
