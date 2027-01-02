using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Sest.RuntimeFixes;

// The calm pace of CalmRules.cs in Global Command Operations, on Dynamic
// Campaign Mod's campaign.
//
// DCM stops the clock for every contact of the player's own forces: a tanker
// drone that meets a fighter asks as loudly as a carrier battle. Its commanders
// can settle a fight (CommandBattles.Settle), but only for posts the player has
// handed over. With Calm on, in GCO only:
//   - A contact that is not worth the player's time (CalmPlay.Stops) is settled
//     by DCM's own call, as if he had left it to the commander. First the same
//     quick count is made without being applied: one that would sink a ship of
//     his, or cripple it, is put to him after all.
//   - What those fights and the supply and economy reports have to say comes as
//     one summary a day. The messages stay in DCM's log as routine ones.
//   - DCM's own numbers for the enemy's pace are slowed for the campaign's
//     difficulty (Rhythm.Table, set before they are read, put back otherwise).
//   - At most one decision memo a day, and no new order while one is under way.
//   - A new Career with a task force starts one rank up, with a task group of
//     DCM's own choosing, and the war reaches the seas one after another.
// The row "Pace" on GCO's first page sets it for a new game; F11, Campaign
// changes it in any. The record is kept with the score, so it needs WorldScore.
internal static class WorldCalm
{
    private const string HarmonyId = "io.github.sest-hobby.world-calm", Core = "DynamicCampaignMod.Core.", Feature = "the GCO calm pace";
    internal static bool Chosen, Usual; // on GCO's first page, for the next new game; and WorldCalmChosen in sest_runtime.ini
    private static bool on, stopped;
    internal static bool Running => on && !stopped;

    private static FieldInfo simState, simBattles, simFlagship, simOrders, now, playerSide, messages, reports, pendingEngagement, careerProgress, seeded, papers, startKind, startId, definitionStart, definitionField, sectors, sectorIds, sectorLabels,
        engagementSide, engagementPoint, engagementContacts, engagementInsertion, engagementLanding, moverSide, moverId, ships, airframes, factCapital, factEnemyCapital, factLanding, factEnemyLanding,
        outcomeDestroyed, outcomeDamage, planUnits, unitTag, unitSide, unitKind, messageLevel, messageKind, messageStop, reportSeen, reportSides, resultSide, resultShips, resultAircraft,
        pacing, perDay, hoursApart, orderSide, orderStatus, orders, operations, operationSide, operationStatus, admiraltyState, positionLat, positionLon;
    private static PropertyInfo memoState;
    private static MethodInfo leave, playersBattle, deployed, settle, settledTold, facts, isCapital, makePlan, fight, seed, quiet, paceOf, paced, holds, advance, where, tell, quietMessage, apply, offer, choose, regionOf, commands;
    private static ConstructorInfo paceMake;
    private static FieldInfo[] paceParts;
    private static Array table;
    private static object[] original;
    private static object routine, notice, otherKind, active, noStop, taskForceStart, shipUnit, boatUnit;
    private static object[] noted;
    private static Type forceType, flightType;

    internal static void Start(Assembly native)
    {
        try { DcmAttach.When(native, Feature, Install, Stop, onMainThread: true); }
        catch (Exception ex) { Stop(ex); }
    }

    internal static void Stop(Exception ex)
    {
        if (stopped) return;
        stopped = true;
        try { Pace(null); } catch (Exception) { }
        Api.LogFailure("GCO calm pace stopped; Dynamic Campaign Mod's own pace is used", ex);
    }

    internal static void Bind(Assembly a)
    {
        Type D(string n) => Api.Type(a, Core + n);
        FieldInfo F(Type t, string n, Type expected = null) => WorldScore.F(t, n, expected);
        MethodInfo M(Type t, string n, Type returns, params Type[] parameters) => WorldScore.M(t, n, returns, parameters);
        Type List(Type t) => typeof(List<>).MakeGenericType(t);
        Type text = typeof(string), flag = typeof(bool), whole = typeof(int), number = typeof(double), none = typeof(void), date = typeof(DateTime);
        Type state = D("State.CampaignState"), sim = D("Sim.CampaignSim"), battles = D("Sim.Battles"), engagement = D("State.Engagement"), mover = D("State.Mover"), fleet = D("Sim.CommandBattles"), importance = D("Sim.BattleImportance"),
            fact = importance.GetNestedType("Facts", Api.All) ?? throw new MissingMemberException(importance.FullName, "Facts"), deployment = D("State.Deployment"), defaults = D("Sim.ContactDefaults"), plan = D("State.BattlePlan"), unit = D("State.BattleUnit"),
            resolve = D("Sim.AutoResolve"), outcome = resolve.GetNestedType("Outcome", Api.All) ?? throw new MissingMemberException(resolve.FullName, "Outcome"), message = D("State.SideMessage"), kind = D("State.MessageKind"), level = D("State.MessageLevel"),
            stop = D("State.FastForwardStop"), report = D("State.BattleReport"), result = D("State.SideResult"), rhythm = D("AI.Rhythm"), pace = rhythm.GetNestedType("Pace", Api.All) ?? throw new MissingMemberException(rhythm.FullName, "Pace"),
            events = D("Sim.Events.CampaignEvents"), book = D("Data.EventBook"), rate = D("Data.EventPacing"), admiralty = D("Sim.Admiralty"), order = D("State.AdmiraltyOrder"), operation = D("State.AdmiraltyOperation"), status = D("State.OrderStatus"),
            point = D("Geo.GeoPoint"), starts = D("Sim.CareerStarts"), start = D("Data.CareerStartDefinition"), pick = starts.GetNestedType("Pick", Api.All) ?? throw new MissingMemberException(starts.FullName, "Pick"), promotions = D("Sim.Promotions"),
            paper = D("State.CareerPaper"), career = D("State.CareerState"), catalog = D("Data.IUnitCatalog"), map = D("Sim.SectorMap"), definition = D("Data.CampaignDefinition"), hull = D("State.Hull");
        forceType = D("State.TaskForce"); flightType = D("State.Flight");

        simState = F(sim, "State", state); simBattles = F(sim, "Battles", battles); simFlagship = F(sim, "FlagshipId", whole); simOrders = F(sim, "Catalog", catalog); now = F(state, "Now", date); playerSide = F(state, "PlayerSideId", text);
        messages = F(state, "Messages", List(message)); reports = F(state, "Reports", List(report)); pendingEngagement = F(state, "PendingEngagement", engagement); careerProgress = F(state, "CareerProgress", career);
        seeded = F(career, "Seeded", flag); papers = F(career, "Papers", List(paper)); startKind = F(start, "kind"); startId = F(start, "id", text); definitionField = F(state, "Definition", definition); definitionStart = F(definition, "start", date);
        sectors = F(state, "Sectors", map); sectorIds = F(map, "SectorIds", typeof(string[])); sectorLabels = F(map, "Labels", point.MakeArrayType());
        engagementSide = F(engagement, "PlayerSideId", text); engagementPoint = F(engagement, "Point", point); engagementContacts = F(engagement, "Contacts", List(mover)); engagementInsertion = F(engagement, "Insertion"); engagementLanding = F(engagement, "Landing");
        moverSide = F(mover, "SideId", text); moverId = F(mover, "Id", whole); ships = F(forceType, "Ships", List(hull)); airframes = F(flightType, "Airframes");
        factCapital = F(fact, "OurCapital", flag); factEnemyCapital = F(fact, "EnemyCapital", flag); factLanding = F(fact, "Landing", flag); factEnemyLanding = F(fact, "EnemyLanding", flag);
        outcomeDestroyed = F(outcome, "Destroyed", typeof(HashSet<string>)); outcomeDamage = F(outcome, "Damage", typeof(Dictionary<string, double>)); planUnits = F(plan, "Units", List(unit)); unitTag = F(unit, "Tag", text); unitSide = F(unit, "SideId", text); unitKind = F(unit, "Kind");
        messageLevel = F(message, "Level", level); messageKind = F(message, "Kind", kind); messageStop = F(message, "Stop", stop); reportSeen = F(report, "Seen", flag); reportSides = F(report, "Sides", typeof(Dictionary<,>).MakeGenericType(text, result));
        resultShips = F(result, "ShipsLost", whole); resultAircraft = F(result, "AircraftLost", whole); positionLat = F(point, "Lat", number); positionLon = F(point, "Lon", number);
        pacing = F(book, "pacing", rate); perDay = F(rate, "perDay", whole); hoursApart = F(rate, "hoursApart", number); memoState = events.GetProperty("State", Api.All);
        if (memoState?.PropertyType != state) throw new MissingMemberException(events.FullName, "State");
        admiraltyState = F(admiralty, "_state", state); orders = F(state, "AdmiraltyOrders", List(order)); operations = F(state, "Operations", List(operation)); orderSide = F(order, "SideId", text); orderStatus = F(order, "Status", status);
        operationSide = F(operation, "SideId", text); operationStatus = F(operation, "Status", status);

        leave = M(fleet, "LeaveToCommanders", flag, sim, engagement); playersBattle = M(fleet, "PlayersBattle", flag, state, engagement); deployed = M(fleet, "Deployed", deployment, sim, engagement, deployment); settle = M(fleet, "Settle", text, sim, engagement, deployment);
        settledTold = M(sim, "OnCommanderSettled", none, engagement, text); facts = M(importance, "Of", fact, sim, engagement, whole); isCapital = M(importance, "IsCapital", flag, catalog, hull); makePlan = M(defaults, "Plan", plan, sim, engagement, deployment, flag); fight = M(defaults, "Fight", outcome, sim, plan, whole, flag); seed = M(defaults, "Seed", whole, engagement);
        quiet = M(rhythm, "Quiet", flag, state, D("AI.SideAiState"), text); paceOf = M(rhythm, "Of", pace, state); regionOf = M(rhythm, "RegionKey", text, state, point); paced = M(events, "Paced", flag, book);
        holds = admiralty.GetProperty("HoldsOffers", Api.All)?.GetGetMethod(true) ?? throw new MissingMemberException(admiralty.FullName, "HoldsOffers");
        advance = M(sim, "Advance", none, date); where = M(battles, "Where", text, point); quietMessage = M(state, "Quiet", none, message); tell = M(state, "Tell", message, text, text, kind, level, typeof(Nullable<>).MakeGenericType(point), whole);
        apply = M(starts, "Apply", text, sim, start, text, pick); offer = M(promotions, "Offer", paper, state, catalog, whole); choose = M(promotions, "Choose", text, state, catalog, paper, whole); commands = M(D("Sim.Career"), "Commands", flag, state, mover);

        table = (rhythm.GetField("Table", Api.All) is FieldInfo pages && pages.IsStatic ? pages.GetValue(null) : null) as Array;
        if (table == null || table.GetType() != pace.MakeArrayType()) throw new MissingFieldException(rhythm.FullName, "Table");
        paceMake = pace.GetConstructors(Api.All).SingleOrDefault(c => c.GetParameters().Length == 9 && c.GetParameters().All(p => p.ParameterType == number)) ?? throw new MissingMethodException(pace.FullName, ".ctor");
        paceParts = new[] { "Low", "High", "PeakFactor", "PeakEveryDays", "Warned", "BackHours", "Counter", "HiddenSub", "Cap" }.Select(n => F(pace, n, number)).ToArray();
        if (original == null) original = table.Cast<object>().ToArray();
        // The constructor's order is checked by making one of DCM's own again.
        object again = paceMake.Invoke(paceParts.Select(p => p.GetValue(original[0])).ToArray());
        if (!paceParts.All(p => Equals(p.GetValue(again), p.GetValue(original[0])))) throw new MissingMemberException("captured Rhythm.Pace's nine numbers");

        routine = Enum.Parse(level, "Routine"); notice = Enum.Parse(level, "Notice"); otherKind = Enum.Parse(kind, "Other"); active = Enum.Parse(status, "Active"); noStop = Enum.Parse(stop, "None");
        noted = new[] { "Economy", "Production", "Supply" }.Select(k => Enum.Parse(kind, k)).ToArray();
        Type starting = Nullable.GetUnderlyingType(startKind.FieldType) ?? throw new MissingMemberException(start.FullName, "kind");
        taskForceStart = Enum.GetValues(starting).GetValue(0); // what DCM takes a start without a kind for
        shipUnit = Enum.Parse(unitKind.FieldType, "Ship"); boatUnit = Enum.Parse(unitKind.FieldType, "Submarine");
    }

    private static void Install(Assembly a)
    {
        if (DcmAttach.Refusal(a, "the GCO calm pace") is string refused)
        {
            Api.Log("GCO calm pace not installed: " + refused);
            return;
        }
        Bind(a);
        WorldNuclear.Ready(a);
        Type me = typeof(WorldCalm);
        Api.Hooks(leave, me, nameof(BeforeLeave), nameof(AfterLeave), HarmonyId);
        Api.Postfix(playersBattle, me, nameof(AfterPlayersBattle), HarmonyId);
        Api.Hooks(paceOf, me, nameof(BeforePace), null, HarmonyId);
        Api.Postfix(quiet, me, nameof(AfterQuiet), HarmonyId);
        Api.Hooks(paced, me, nameof(BeforePaced), null, HarmonyId);
        Api.Postfix(holds, me, nameof(AfterHolds), HarmonyId);
        Api.Postfix(apply, me, nameof(AfterApply), HarmonyId);
        Api.Postfix(advance, me, nameof(AfterAdvance), HarmonyId);
        on = true;
        bool row = false;
        try { row = WorldTutorial.Rows(a, FirstPage); }
        catch (Exception ex) { Api.LogFailure("GCO calm pace: no row on the first page; F11, Campaign has the choice", ex); }
        Api.Log("GCO calm pace installed: F11, Situation and Campaign" + (row ? ", and a row on the first page" : ""));
    }

    private static IEnumerable<object> Each(object list) => ((IEnumerable)list).Cast<object>();
    internal static DateTime Now(object state) => (DateTime)now.GetValue(state);

    internal static CalmPlay Play(object state) => !Running || state == null || !WorldNuclear.InWorld(state) || WorldNuclear.InTutorial(state) ? null : WorldScore.ScoreOf(state)?.Calm;
    internal static CalmPlay Calm(object state) => Play(state) is CalmPlay p && p.Calm ? p : null;

    // ---- GCO's first page ------------------------------------------------------

    private static string Line => Chosen ? "Calm: fewer stops, smaller battles, one summary a day" : "As now: every contact stops the clock";

    private static void FirstPage(WorldTutorial.Page page)
    {
        if (!Running) return;
        object plate = null;
        plate = page.Add(1, "Pace", Line, () => { Chosen = !Chosen; page.Say(plate, Line); });
    }

    // ---- A new game --------------------------------------------------------------

    private static bool Fresh(object state) => Math.Abs((Now(state) - (DateTime)definitionStart.GetValue(definitionField.GetValue(state))).TotalHours) < 1;

    // Calm from the first minute. near: where the player begins; null = the war reaches every sea at once.
    private static void Begin(object state, object near)
    {
        Chosen = Usual;
        WorldScore.Change(state, s =>
        {
            var p = s.Calm;
            p.Calm = p.Compact = true;
            if (WorldZones.Running) s.Zones.Begin(); // fights to choose from, in place of a stream of contacts
            object map = sectors.GetValue(state);
            if (near == null || map == null) return;
            var at = (Array)sectorLabels.GetValue(map);
            string own = regionOf.Invoke(null, new[] { state, near }) as string;
            p.Opening = Now(state);
            p.Regions = ((string[])sectorIds.GetValue(map)).Take(at.Length).Select((id, i) => new { id, nm = Miles(near, at.GetValue(i)) }).OrderBy(x => x.id == own ? -1 : x.nm).Select(x => x.id).ToList();
        });
        Api.Log("GCO calm pace: a new campaign begins with it");
    }

    internal static double[] Spot(object point) => new[] { (double)positionLat.GetValue(point), (double)positionLon.GetValue(point) };
    internal static double Miles(object a, object b) => WorldScore.Miles((double)positionLat.GetValue(a), (double)positionLon.GetValue(a), (double)positionLat.GetValue(b), (double)positionLon.GetValue(b));

    // Postfix on CareerStarts.Apply(sim, start, nation, pick): null = the Career has begun.
    internal static void AfterApply(object __0, object __1, string __result)
    {
        if (!Running || !Chosen || __result != null) return;
        try
        {
            object state = simState.GetValue(__0);
            if (Play(state) == null) return;
            object own = Each(WorldSituation.Forces(state)).FirstOrDefault(f => (bool)commands.Invoke(null, new[] { state, f }));
            Begin(state, own == null ? null : WorldSituation.Position(own));
            object kind = startKind.GetValue(__1);
            // A submarine, an air base and a naval base keep their own start (WorldBaseAccess.cs).
            if (own == null || kind != null && !kind.Equals(taskForceStart) || (startId.GetValue(__1) as string ?? "").Contains(WorldBaseAccess.NavalStart)) return;
            object career = careerProgress.GetValue(state), catalog = simOrders.GetValue(__0);
            seeded.SetValue(career, true);
            object paper = offer.Invoke(null, new[] { state, catalog, 1 });
            string refused = choose.Invoke(null, new[] { state, catalog, paper, (object)(-1) }) as string;
            if (refused != null)
            {
                ((IList)papers.GetValue(career)).Remove(paper);
                Api.Log("GCO calm pace: the Career starts with one task force: " + refused);
            }
        }
        catch (Exception ex) { Stop(ex); }
    }

    // ---- Contacts --------------------------------------------------------------------

    // The groups of a contact, ours or his; flights too where asked.
    private static List<int> Ids(object engagement, bool ours, bool flights)
    {
        string side = engagementSide.GetValue(engagement) as string;
        return Each(engagementContacts.GetValue(engagement)).Where(m => ((string)moverSide.GetValue(m) == side) == ours && (flights || forceType.IsInstanceOfType(m))).Select(m => (int)moverId.GetValue(m)).ToList();
    }

    private static CalmPlay.Pick TakenOn(CalmPlay p, object engagement) => p.Picks.Count == 0 ? null : p.Find(Ids(engagement, true, true), Ids(engagement, false, true), false);
    private static CalmPlay.Pick LeftOn(CalmPlay p, object engagement) => p.Picks.Count == 0 ? null : p.Leaves(Ids(engagement, true, false), Ids(engagement, false, false));

    // A fight he took on the board is his, whoever commands there.
    internal static void AfterPlayersBattle(object __0, object __1, ref bool __result)
    {
        if (__result || __1 == null || !Running) return;
        try { __result = Play(__0) is CalmPlay p && TakenOn(p, __1) != null; }
        catch (Exception ex) { Stop(ex); }
    }

    internal static bool BeforeLeave(object __0, object __1, ref bool __result)
    {
        if (!Running || __1 == null) return true;
        try
        {
            object state = simState.GetValue(__0);
            if (!(Play(state) is CalmPlay p) || !(TakenOn(p, __1) is CalmPlay.Pick pick)) return true;
            WorldScore.Change(state, s => { pick.Met = true; s.Calm.Changed = true; }); // used up once this contact is over (AfterAdvance)
            __result = false;
            return false;
        }
        catch (Exception ex) { Stop(ex); return true; }
    }

    // Postfix on CommandBattles.LeaveToCommanders(sim, engagement): false = DCM would stop the clock.
    internal static void AfterLeave(object __0, object __1, ref bool __result)
    {
        if (__result || !Running || __1 == null) return;
        try
        {
            object state = simState.GetValue(__0);
            if (!(Play(state) is CalmPlay p)) return;
            DateTime at = Now(state);
            var m = Meet(__0, state, p, __1);
            if (!p.Calm && !m.Left) return;
            string why = p.Stops(m, at) ?? (m.His && !m.Left ? Dear(__0, state, __1) : null);
            if (why != null)
            {
                WorldScore.Change(state, s => s.Calm.Asked = at);
                Api.Log("GCO calm pace: the clock stops for a contact: " + why);
                return;
            }
            __result = Settle(__0, state, __1, p.Calm);
            if (__result && LeftOn(p, __1) is CalmPlay.Pick done) WorldScore.Change(state, s => { s.Calm.Picks.Remove(done); s.Calm.Changed = true; });
        }
        catch (Exception ex) { Stop(ex); }
    }

    private static CalmPlay.Meeting Meet(object sim, object state, CalmPlay p, object engagement)
    {
        object f = facts.Invoke(null, new[] { sim, engagement, simFlagship.GetValue(sim) });
        string side = engagementSide.GetValue(engagement) as string;
        var all = Each(engagementContacts.GetValue(engagement)).ToList();
        int Ships(bool ours) => all.Where(m => forceType.IsInstanceOfType(m) && ((string)moverSide.GetValue(m) == side) == ours).Sum(m => ((IList)ships.GetValue(m)).Count);
        int Aircraft(bool ours) => all.Where(m => flightType.IsInstanceOfType(m) && ((string)moverSide.GetValue(m) == side) == ours).Sum(m => ((IList)airframes.GetValue(m)).Count);
        return new CalmPlay.Meeting
        {
            Landing = engagementInsertion.GetValue(engagement) != null || engagementLanding.GetValue(engagement) != null || (bool)factLanding.GetValue(f) || (bool)factEnemyLanding.GetValue(f),
            Taken = TakenOn(p, engagement) != null, Left = LeftOn(p, engagement) != null, His = (bool)playersBattle.Invoke(null, new[] { state, engagement }),
            OurCapital = (bool)factCapital.GetValue(f), EnemyCapital = (bool)factEnemyCapital.GetValue(f), OurShips = Ships(true), EnemyShips = Ships(false), OurAircraft = Aircraft(true), EnemyAircraft = Aircraft(false)
        };
    }

    // DCM's own quick count, as its contact window makes it, without applying it.
    private static string Dear(object sim, object state, object engagement)
    {
        object pending = pendingEngagement.GetValue(state);
        try
        {
            pendingEngagement.SetValue(state, engagement);
            object deployment = deployed.Invoke(null, new[] { sim, engagement, null }), plan = makePlan.Invoke(null, new[] { sim, engagement, deployment, false });
            object outcome = fight.Invoke(null, new[] { sim, plan, seed.Invoke(null, new[] { engagement }), false });
            string side = engagementSide.GetValue(engagement) as string;
            var tags = new HashSet<string>(Each(planUnits.GetValue(plan)).Where(u => (string)unitSide.GetValue(u) == side && (unitKind.GetValue(u).Equals(shipUnit) || unitKind.GetValue(u).Equals(boatUnit))).Select(u => (string)unitTag.GetValue(u)));
            int sunk = ((HashSet<string>)outcomeDestroyed.GetValue(outcome)).Count(tags.Contains);
            double worst = ((Dictionary<string, double>)outcomeDamage.GetValue(outcome)).Where(d => tags.Contains(d.Key)).Select(d => d.Value).DefaultIfEmpty(0).Max();
            return CalmPlay.TooDear(sunk, worst) ? "left to its commander it could cost a ship" : null;
        }
        finally { pendingEngagement.SetValue(state, pending); }
    }

    private static bool Settle(object sim, object state, object engagement, bool calm)
    {
        var had = new HashSet<object>(Each(reports.GetValue(state)));
        int said = ((IList)messages.GetValue(state)).Count;
        string how = settle.Invoke(null, new[] { sim, engagement, null }) as string;
        if (how == null) return false;
        settledTold.Invoke(sim, new[] { engagement, how });
        if (!calm) return true; // left on the board at DCM's own pace: its report and messages come as they do there
        string side = engagementSide.GetValue(engagement) as string;
        int ourShips = 0, ourAircraft = 0, theirShips = 0, theirAircraft = 0;
        foreach (object r in Each(reports.GetValue(state)).Where(r => !had.Contains(r)))
        {
            reportSeen.SetValue(r, true);
            foreach (DictionaryEntry e in (IDictionary)reportSides.GetValue(r))
            {
                int s = (int)resultShips.GetValue(e.Value), a = (int)resultAircraft.GetValue(e.Value);
                if ((string)e.Key == side) { ourShips += s; ourAircraft += a; } else { theirShips += s; theirAircraft += a; }
            }
        }
        // A lost ship is told at once; the rest waits for the day's summary.
        if (ourShips == 0)
            foreach (object m in Each(messages.GetValue(state)).Skip(said).Where(m => messageLevel.GetValue(m).Equals(notice) && messageStop.GetValue(m).Equals(noStop)).ToList()) quietMessage.Invoke(state, new[] { m });
        string place = where.Invoke(simBattles.GetValue(sim), new[] { engagementPoint.GetValue(engagement) }) as string;
        WorldScore.Change(state, s => s.Calm.Settled(place, ourShips, ourAircraft, theirShips, theirAircraft));
        return true;
    }

    // ---- The enemy, the news and HQ ------------------------------------------------------

    private static bool slow;

    private static void Pace(CalmPlay p)
    {
        bool want = p != null;
        if (want == slow || table == null || original == null) return;
        for (int i = 0; i < original.Length; i++)
            table.SetValue(want ? paceMake.Invoke(CalmPlay.Slower(paceParts.Select(f => (double)f.GetValue(original[i])).ToArray()).Cast<object>().ToArray()) : original[i], i);
        slow = want;
    }

    // Prefix on Rhythm.Of(state), through which every part of DCM's enemy reads its pace.
    internal static void BeforePace(object __0)
    {
        try { Pace(Calm(__0)); }
        catch (Exception ex) { Stop(ex); }
    }

    internal static void AfterQuiet(object __0, string __2, ref bool __result)
    {
        if (__result || !Running) return;
        try { __result = Calm(__0) is CalmPlay p && p.Shut(__2, Now(__0)); }
        catch (Exception ex) { Stop(ex); }
    }

    private static object slowed; private static int wasPerDay; private static double wasApart;

    // Prefix on CampaignEvents.Paced(book): DCM's own rule, with our numbers in it.
    internal static void BeforePaced(object __instance, object __0)
    {
        if (!Running) return;
        try
        {
            object rate = pacing.GetValue(__0);
            bool calm = Calm(memoState.GetValue(__instance, null)) != null;
            if (slowed != null && (!calm || !ReferenceEquals(slowed, rate))) { perDay.SetValue(slowed, wasPerDay); hoursApart.SetValue(slowed, wasApart); slowed = null; }
            if (!calm || slowed != null || rate == null) return;
            wasPerDay = (int)perDay.GetValue(rate); wasApart = (double)hoursApart.GetValue(rate);
            perDay.SetValue(rate, Math.Min(wasPerDay, CalmPlay.MemosADay)); hoursApart.SetValue(rate, Math.Max(wasApart, CalmPlay.MemosApart));
            slowed = rate;
        }
        catch (Exception ex) { Stop(ex); }
    }

    // Postfix on Admiralty.HoldsOffers: one order at a time below a fleet's command.
    internal static void AfterHolds(object __instance, ref bool __result)
    {
        if (__result || !Running) return;
        try
        {
            object state = admiraltyState.GetValue(__instance);
            if (Calm(state) == null || WorldSituation.Rank(state) >= 3) return;
            string side = playerSide.GetValue(state) as string;
            __result = Each(orders.GetValue(state)).Any(o => (string)orderSide.GetValue(o) == side && orderStatus.GetValue(o).Equals(active)) || Each(operations.GetValue(state)).Any(o => (string)operationSide.GetValue(o) == side && operationStatus.GetValue(o).Equals(active));
        }
        catch (Exception ex) { Stop(ex); }
    }

    // From the page. A day half counted is told at once when the calm pace ends.
    internal static void SetPace(object state, bool calm)
    {
        string said = null;
        WorldScore.Change(state, s => said = s.Calm.Pace(calm, Now(state)));
        if (said != null) tell.Invoke(state, new[] { playerSide.GetValue(state), said, otherKind, notice, null, (object)0 });
    }

    // ---- Every step ------------------------------------------------------------------------

    internal static void AfterAdvance(object __instance)
    {
        if (!Running) return;
        try
        {
            object state = simState.GetValue(__instance);
            if (!(Play(state) is CalmPlay p)) return;
            DateTime at = Now(state);
            if (p.Day == default)
            {
                // The first step of a campaign, or of one begun before this.
                if (Chosen && !p.Calm && Fresh(state)) Begin(state, null); // a game without a Career
                p.Digest(at);
            }
            if (p.Picks.Count > 0) p.Forget(at, pendingEngagement.GetValue(state) == null);
            if (!p.Calm) return;
            string side = playerSide.GetValue(state) as string;
            foreach (object m in Each(messages.GetValue(state)).Where(m => messageLevel.GetValue(m).Equals(notice) && noted.Contains(messageKind.GetValue(m)) && messageStop.GetValue(m).Equals(noStop) && WorldNuclear.Player(state, WorldSituation.MessageSide(m))).ToList())
            {
                p.Count("note:" + messageKind.GetValue(m).ToString().ToLowerInvariant());
                quietMessage.Invoke(state, new[] { m });
            }
            if (p.Digest(at) is string day) tell.Invoke(state, new[] { side, day, otherKind, notice, null, (object)0 });
        }
        catch (Exception ex) { Stop(ex); }
    }
}
