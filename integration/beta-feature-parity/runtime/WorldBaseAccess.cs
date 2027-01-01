using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Sest.RuntimeFixes;

// Base access in Global Command Operations (owner, 1 Jan 2027: "when starting
// a particular campaign as a airbase, naval base, or submarine, make part of
// the story/progression path priority getting other base access"; then, asked
// whether allied bases are closed until then: "Closed until earned").
//
// For a Career that begins at an air base, at a naval base or in a submarine.
// Dynamic Campaign Mod has no such idea: every port and field of the side is
// open from the first day. Here the player's own nation's bases are open and
// his allies' are closed. A host nation near him asks for help: a lane to
// cover, a submarine to hunt, a harbour to guard. Its job comes first, before
// the start's own opening order, and while a host waits to be heard HQ's
// other offers wait too. Done, the base opens: a field or a port comes under
// his command with what is based there (three at most, later ones only open),
// a submarine gets a port to rearm, refuel and repair in. A day later the next
// host asks, near what he holds now. Where no ally is within reach, air and
// naval base commanders earn their own nation's other bases the same way.
//
// The jobs are DCM's own orders, made by the method that makes a start's first
// order (Admiralty.FirstOrder), so they are judged, paid and counted towards
// promotion by DCM. Closed means the player cannot send a group into the port
// or base aircraft at the field. Exceptions: a group with a damaged ship or
// under 30 % fuel may enter any port, aircraft short of fuel land where DCM
// sends them, and refuelling stops on the way to an open field are free. From
// the command of a sector up, every base is open. The side's other commanders
// are never held to it.
//
// The record (BaseAccessRules.cs) travels in the save as one member,
// "SestAccess". A Career begun before this, with a task force, or with
// WorldBaseAccess=0, has none and plays as it did.
internal static class WorldBaseAccess
{
    private const string HarmonyId = "io.github.sest-hobby.world-base-access";
    private const string Core = "DynamicCampaignMod.Core.";
    private const string Retained = "every base of the side stays open, as Dynamic Campaign Mod has it";
    internal const string Key = ",\"SestAccess\":";
    // Members MNO's other features write at the end of a save; this one goes before them, so each still finds its own.
    private static readonly string[] Later = { ",\"SestFleet\":", ",\"SestJoined\":", ",\"SestGco\":" };
    // A naval base start in campaign.json: DCM knows none, so it is a task force start with this in its id, and the port it
    // commands is the base its first order guards (world-sandbox/command_structure.py).
    internal const string NavalStart = "_navbase_";
    internal const double EmergencyFuel = 0.3;
    private const int Theatre = 0, Sector = 2, TaskForceLevel = 3, BaseLevel = 4; // State.CommandLevel

    private static readonly ConditionalWeakTable<object, BaseAccess> records = new ConditionalWeakTable<object, BaseAccess>();
    private static bool stopped;
    [ThreadStatic] private static object starting; // the start CareerStarts.Apply is beginning now
    [ThreadStatic] private static bool asking;     // our own look at the room for orders

    internal static bool Installed { get; private set; }

    private static FieldInfo definitionField, definitionId, sides, sideId, sideNations, bases, baseId, baseName, baseNation, baseKind, careerStarts, startList;
    private static FieldInfo playerSide, nowField, commandField, taskForces, orders, careerNation;
    private static FieldInfo moverSide, moverPosition, moverSpeed, moverMission, missionKind, missionBase, forceName, forceShips, hullUnit, hullDamage, hullId;
    private static FieldInfo nodeId, nodeParent, nodeLevel, nodeBase, nodeLost, orderId, orderStatus, orderTitle, orderDeadline;
    private static FieldInfo admiraltyState, admiraltyCatalog, admiraltyNav, writtenForStart, missionsState, ordersState, rebasesState, choiceField, choiceNoWay;
    private static FieldInfo startId, startName, startNations, startKind, startLat, startLon, startBase, startOrder;
    private static FieldInfo wishKind, wishTitle, wishBriefing, wishBase, wishLat, wishLon, wishRadius, wishHours, wishDays;
    private static PropertyInfo playerNode, standing;
    private static MethodInfo apply, firstOrder, update, careerRoom, written, fits, sided, placeOf, portsOf, returnToPort, setCourse, friendlyPortNear, choices, syncSectors, sync, nodeOfBase;
    private static MethodInfo write, read, careerOn, commandsMover, commandsBase, directly, ownerOf, baseOf, positionOf, tell, distance, fuelLevel, nationName, isSubmarine, openWaterNear, findPath, lengthNm;
    private static Type startType, wishType, pointType;
    private static object airBaseKind, returnKind, tellKind, tellLevel;
    private static object[] startKinds; // tf, sub, air

    internal static void Start(Assembly native)
    {
        try { DcmAttach.When(native, "GCO base access", Install, Stop); }
        catch (Exception ex) { Stop(ex); }
    }

    private static void Stop(Exception ex)
    {
        if (stopped) return;
        stopped = true;
        Api.LogFailure("GCO base access unavailable; " + Retained, ex);
    }

    private static void Install(Assembly a)
    {
        if (DcmAttach.Refusal(a, "GCO base access") is string refused) throw new InvalidOperationException(refused);
        Bind(a);
        Hook();
        Installed = true;
        Api.Log("GCO base access installed: in " + GcoCampaigns.WorldTitle + ", a Career begun at an air base, a naval base or in a submarine earns its allies' bases; careers already begun unchanged");
    }

    // Every member is checked before anything is patched.
    internal static void Bind(Assembly a)
    {
        Type D(string name) => Api.Type(a, Core + name);
        FieldInfo F(Type t, string name, Type type = null) => WorldScore.F(t, name, type);
        MethodInfo M(Type t, string name, Type returns, params Type[] parameters) => WorldScore.M(t, name, returns, parameters);
        Type Of(Type t) => typeof(List<>).MakeGenericType(t);
        Type Maybe(Type t) => typeof(Nullable<>).MakeGenericType(t);
        Type text = typeof(string), flag = typeof(bool), number = typeof(int), real = typeof(double), time = typeof(DateTime);
        Type state = D("State.CampaignState"), definition = D("Data.CampaignDefinition"), side = D("Data.SideDefinition"), place = D("Data.BaseDefinition"), kind = D("Data.BaseKind"),
            starts = D("Data.CareerStartsDefinition"), startKindType = D("Data.CareerStartKind"), catalog = D("Data.IUnitCatalog"), mover = D("State.Mover"), force = D("State.TaskForce"), hull = D("State.Hull"),
            mission = D("State.GroupMission"), missionKinds = D("State.MissionKind"), tree = D("State.CommandTree"), node = D("State.CommandNode"), level = D("State.CommandLevel"),
            order = D("State.AdmiraltyOrder"), status = D("State.OrderStatus"), admiralty = D("Sim.Admiralty"), missions = D("Sim.Missions"), sailing = D("Sim.Orders"), rebases = D("Sim.Rebases"),
            career = D("Sim.Career"), sim = D("Sim.CampaignSim"), save = D("State.CampaignSave"), nav = D("Geo.NavGrid"), messageKind = D("State.MessageKind"), messageLevel = D("State.MessageLevel");
        Type header = save.GetNestedType("Header", Api.All) ?? throw new MissingMemberException(save.FullName, "Header");
        Type pick = D("Sim.CareerStarts").GetNestedType("Pick", Api.All) ?? throw new MissingMemberException("CareerStarts.Pick");
        Type choice = rebases.GetNestedType("Choice", Api.All) ?? throw new MissingMemberException(rebases.FullName, "Choice");
        startType = D("Data.CareerStartDefinition"); wishType = D("Data.FirstOrderDefinition"); pointType = D("Geo.GeoPoint");

        definitionField = F(state, "Definition", definition); definitionId = F(definition, "id", text);
        sides = F(definition, "sides", Of(side)); sideId = F(side, "id", text); sideNations = F(side, "nations", typeof(List<string>));
        bases = F(definition, "bases", Of(place)); baseId = F(place, "id", text); baseName = F(place, "name", text); baseNation = F(place, "nation", text); baseKind = F(place, "kind", kind);
        careerStarts = F(definition, "careerStarts", starts); startList = F(starts, "starts", Of(startType));
        playerSide = F(state, "PlayerSideId", text); nowField = F(state, "Now", time); commandField = F(state, "Command", tree);
        taskForces = F(state, "TaskForces", Of(force)); orders = F(state, "AdmiraltyOrders", Of(order)); careerNation = F(state, "CareerNation", text);
        moverSide = F(mover, "SideId", text); moverPosition = F(mover, "Position", pointType); moverSpeed = F(mover, "SpeedKnots", real); moverMission = F(mover, "Mission", mission);
        missionKind = F(mission, "Kind", missionKinds); missionBase = F(mission, "BaseId", text);
        forceName = F(force, "Name", text); forceShips = F(force, "Ships", Of(hull)); hullUnit = F(hull, "UnitIni", text); hullDamage = F(hull, "Damage", real); hullId = F(hull, "Id", number);
        nodeId = F(node, "Id", number); nodeParent = F(node, "ParentId", number); nodeLevel = F(node, "Level", level); nodeBase = F(node, "BaseId", text); nodeLost = F(node, "Lost", flag);
        orderId = F(order, "Id", number); orderStatus = F(order, "Status", status); orderTitle = F(order, "Title", text); orderDeadline = F(order, "Deadline", time);
        admiraltyState = F(admiralty, "_state", state); admiraltyCatalog = F(admiralty, "_catalog", catalog); admiraltyNav = F(admiralty, "_nav", nav); writtenForStart = F(admiralty, "_writtenForStart", flag);
        missionsState = F(missions, "_state", state); ordersState = F(sailing, "_state", state); rebasesState = F(rebases, "_state", state);
        choiceField = F(choice, "Field", place); choiceNoWay = F(choice, "NoWay", text);
        startId = F(startType, "id", text); startName = F(startType, "name", text); startNations = F(startType, "nations", typeof(List<string>)); startKind = F(startType, "kind", Maybe(startKindType));
        startLat = F(startType, "lat", typeof(double?)); startLon = F(startType, "lon", typeof(double?)); startBase = F(startType, "base", text); startOrder = F(startType, "firstOrder", wishType);
        wishKind = F(wishType, "kind", text); wishTitle = F(wishType, "title", text); wishBriefing = F(wishType, "briefing", text); wishBase = F(wishType, "base", text);
        wishLat = F(wishType, "lat", typeof(double?)); wishLon = F(wishType, "lon", typeof(double?)); wishRadius = F(wishType, "radiusNm", real); wishHours = F(wishType, "hours", real); wishDays = F(wishType, "days", real);

        playerNode = tree.GetProperty("PlayerNode", Api.All); standing = admiralty.GetProperty("Standing", Api.All);
        if (playerNode?.PropertyType != node || standing?.PropertyType != typeof(IEnumerable<>).MakeGenericType(order)) throw new MissingMemberException("CommandTree.PlayerNode, Admiralty.Standing");
        apply = M(D("Sim.CareerStarts"), "Apply", text, sim, startType, text, pick);
        firstOrder = M(admiralty, "FirstOrder", order, startType); update = M(admiralty, "Update", typeof(void), real);
        careerRoom = M(admiralty, "CareerRoom", flag, typeof(IEnumerable<>).MakeGenericType(order));
        written = M(admiralty, "Written", order, wishType, pointType, text); fits = M(admiralty, "Fits", flag, order); sided = M(admiralty, "Sided", order, order, text, wishType);
        placeOf = M(admiralty, "PlaceOf", pointType, wishType, startType);
        portsOf = M(missions, "PortsOf", Of(place), force); returnToPort = M(missions, "ReturnToPort", text, force, place);
        setCourse = M(sailing, "SetCourse", text, mover, pointType, flag, flag, flag, flag); friendlyPortNear = M(sailing, "FriendlyPortNear", text, text, pointType);
        choices = M(rebases, "Choices", Of(choice), text, pointType, text, hull, text, number);
        syncSectors = M(tree, "SyncSectors", typeof(void), state, node, typeof(Dictionary<,>).MakeGenericType(number, force), Of(node));
        sync = M(tree, "Sync", typeof(void), state); nodeOfBase = M(tree, "NodeOfBase", node, text); directly = M(tree, "DirectlyCommanded", flag, state, force);
        write = M(save, "Write", text, state, header);
        read = M(save, "Read", state, text, definition, header.MakeByRefType(), text.MakeByRefType());
        careerOn = M(career, "On", flag, state); commandsMover = M(career, "Commands", flag, state, mover); commandsBase = M(career, "CommandsBase", flag, state, text);
        ownerOf = M(state, "OwnerOf", text, text); baseOf = M(state, "Base", place, text); positionOf = M(state, "Position", pointType, place);
        tell = M(state, "Tell", D("State.SideMessage"), text, text, messageKind, messageLevel, Maybe(pointType), number);
        distance = M(pointType, "DistanceNm", real, pointType, pointType); fuelLevel = M(D("Sim.Logistics"), "FuelLevel", real, force);
        nationName = M(D("Sim.CareerRecord"), "NationName", text, text); isSubmarine = M(catalog, "IsSubmarine", flag, text);
        openWaterNear = M(nav, "OpenWaterNear", Maybe(pointType), pointType, real, number, typeof(Func<,>).MakeGenericType(pointType, flag));
        findPath = nav.GetMethods(Api.All).FirstOrDefault(m => m.Name == "FindPath" && m.ReturnType == Of(pointType) && m.GetParameters().Length >= 2 &&
            m.GetParameters().Take(2).All(p => p.ParameterType == pointType) && m.GetParameters().Skip(2).All(p => p.IsOptional)) ?? throw new MissingMethodException(nav.FullName, "FindPath");
        lengthNm = nav.GetMethods(Api.All).FirstOrDefault(m => m.Name == "LengthNm" && m.IsStatic && m.ReturnType == real && m.GetParameters().Length == 1) ?? throw new MissingMethodException(nav.FullName, "LengthNm");
        foreach (var m in new[] { apply, sided, write, read, careerOn, commandsMover, commandsBase, directly, distance, fuelLevel, nationName })
            if (!m.IsStatic) throw new MissingMethodException(m.DeclaringType.FullName, "static " + m.Name);

        airBaseKind = Enum.Parse(kind, "AirBase"); returnKind = Enum.Parse(missionKinds, "ReturnToPort");
        tellKind = Enum.Parse(messageKind, "Admiralty"); tellLevel = Enum.Parse(messageLevel, "Notice");
        startKinds = new[] { "Tf", "Sub", "Air" }.Select(n => Enum.Parse(startKindType, n)).ToArray();
        foreach (var (name, value) in new[] { ("Theatre", Theatre), ("Sector", Sector), ("TaskForce", TaskForceLevel), ("Base", BaseLevel) })
            if (Convert.ToInt32(Enum.Parse(level, name)) != value) throw new MissingMemberException(level.FullName, name);
        foreach (string name in new[] { "Offered", "Active", "Pending", "Completed", "Cancelled" }) Enum.Parse(status, name);
    }

    internal static void Hook()
    {
        Type me = typeof(WorldBaseAccess);
        Api.Hooks(apply, me, nameof(BeforeApply), null, HarmonyId, nameof(AfterApply));
        Api.Hooks(firstOrder, me, nameof(BeforeFirstOrder), null, HarmonyId);
        Api.Postfix(update, me, nameof(AfterUpdate), HarmonyId);
        Api.Postfix(careerRoom, me, nameof(AfterCareerRoom), HarmonyId);
        Api.Postfix(syncSectors, me, nameof(AfterSyncSectors), HarmonyId);
        Api.Postfix(portsOf, me, nameof(AfterPortsOf), HarmonyId);
        Api.Hooks(returnToPort, me, nameof(BeforeReturnToPort), null, HarmonyId);
        Api.Hooks(setCourse, me, nameof(BeforeSetCourse), null, HarmonyId);
        Api.Postfix(choices, me, nameof(AfterChoices), HarmonyId);
        Api.Postfix(write, me, nameof(AfterWrite), HarmonyId);
        Api.Postfix(read, me, nameof(AfterRead), HarmonyId);
    }

    // ---- The campaign, and what the player holds in it ---------------------------------

    private static bool IsWorld(object state)
    {
        string id = state != null && definitionField?.GetValue(state) is object d ? definitionId.GetValue(d) as string : null;
        return GcoCampaigns.IsWorld(id) && id != GcoCampaigns.Tutorial;
    }

    internal static BaseAccess Of(object state)
    {
        if (stopped || state == null) return null;
        lock (records) return records.TryGetValue(state, out var r) ? r : null;
    }

    private static void Keep(object state, BaseAccess record)
    {
        lock (records) { records.Remove(state); records.Add(state, record); }
    }

    private static object Post(object state) => commandField.GetValue(state) is object tree ? playerNode.GetValue(tree, null) : null;
    private static int LevelOf(object node) => Convert.ToInt32(nodeLevel.GetValue(node));
    private static bool Yes(MethodInfo m, params object[] args) => (bool)m.Invoke(null, args);
    private static object Base(object state, string id) => id == null ? null : baseOf.Invoke(state, new object[] { id });
    private static bool Ours(object state, string id) => id != null && ownerOf.Invoke(state, new object[] { id }) as string == playerSide.GetValue(state) as string;
    private static double Nm(object from, object to) => (double)distance.Invoke(null, new[] { from, to });
    private static object At(object state, object place) => positionOf.Invoke(state, new[] { place });
    private static IEnumerable<object> Each(object list) => ((IEnumerable)list).Cast<object>();
    private static string Name(object place) => BaseAccess.Short(baseName.GetValue(place) as string);
    private static string Country(object place) => BaseAccess.Country(nationName.Invoke(null, new[] { baseNation.GetValue(place) }) as string ?? "");
    private static void Say(object state, string text, object place = null) =>
        tell.Invoke(state, new[] { playerSide.GetValue(state), text, tellKind, tellLevel, place == null ? null : At(state, place), 0 });

    // From the command of a sector up no base of the side is closed.
    private static bool Free(object state) => Post(state) is object post && LevelOf(post) <= Sector;

    private static List<string> OurNations(object state)
    {
        object side = Each(sides.GetValue(definitionField.GetValue(state))).FirstOrDefault(s => sideId.GetValue(s) as string == playerSide.GetValue(state) as string);
        return side == null ? new List<string>() : (List<string>)sideNations.GetValue(side) ?? new List<string>();
    }

    private static bool Closed(object state, BaseAccess record, object place, ICollection<string> nations = null) =>
        record != null && place != null && !Free(state) && Ours(state, baseId.GetValue(place) as string) &&
        record.Closed(baseId.GetValue(place) as string, baseNation.GetValue(place) as string, nations ?? OurNations(state));

    internal static bool Closed(object state, string id) => Closed(state, Of(state), Base(state, id));

    // A group that needs a port, any port: a ship damaged, or little fuel left.
    private static bool Emergency(object force) =>
        Each(forceShips.GetValue(force)).Any(h => (double)hullDamage.GetValue(h) > 0) || (double)fuelLevel.Invoke(null, new[] { force }) < EmergencyFuel;

    // The player's own group, sailed by him and not by one of his commanders.
    private static bool His(object state, object force) => Yes(commandsMover, state, force) && Yes(directly, state, force);

    private static List<object> Groups(object state) =>
        Each(taskForces.GetValue(state)).Where(t => Yes(commandsMover, state, t) && Yes(directly, state, t) && Each(forceShips.GetValue(t)).Any()).ToList();

    // What he commands now; a group post keeps what it was.
    private static string ModeOf(object state, object catalog, BaseAccess record)
    {
        object post = Post(state);
        int level = post == null ? -1 : LevelOf(post);
        if (level == BaseLevel) return BaseAccess.Air;
        if (level != TaskForceLevel) return record.Mode;
        var ships = Groups(state).SelectMany(g => Each(forceShips.GetValue(g))).ToList();
        return ships.Count > 0 && ships.All(h => (bool)isSubmarine.Invoke(catalog, new[] { hullUnit.GetValue(h) })) ? BaseAccess.Sub : BaseAccess.Port;
    }

    // ---- The start -----------------------------------------------------------------------

    internal static void BeforeApply(object __1) { starting = stopped ? null : __1; }
    internal static void AfterApply() { starting = null; }

    private static int KindOf(object start) => Array.IndexOf(startKinds, startKind.GetValue(start));
    internal static bool IsNavalBase(object start) => (startId.GetValue(start) as string ?? "").Contains(NavalStart);
    private static string PortOf(object start) => startOrder.GetValue(start) is object wish ? wishBase.GetValue(wish) as string : null;

    // Prefix on Admiralty.FirstOrder, as a Career begins: the first host is heard before the start's own order.
    internal static bool BeforeFirstOrder(object __instance, object __0, ref object __result)
    {
        if (stopped || __0 == null || !ReferenceEquals(starting, __0)) return true;
        starting = null;
        try
        {
            object state = admiraltyState.GetValue(__instance);
            int kind = KindOf(__0);
            bool naval = kind == 0 && IsNavalBase(__0);
            if (!IsWorld(state) || kind < 0 || (kind == 0 && !naval)) return true;
            var now = (DateTime)nowField.GetValue(state);
            var record = new BaseAccess { Nation = careerNation.GetValue(state) as string ?? "", Mode = kind == 2 ? BaseAccess.Air : naval ? BaseAccess.Port : BaseAccess.Sub, Next = now };
            Keep(state, record);
            if (naval) { record.Home = PortOf(__0); Attach(state); }
            object order = Ask(__instance, state, record);
            string opening = startOrder.GetValue(__0) is object wish ? wishTitle.GetValue(wish) as string : null;
            Say(state, "Our allies' bases are closed to your command for now: " + (record.Mode == BaseAccess.Air ? "no aircraft of yours is based there" : "no group of yours puts in there") +
                " until you have helped the country that owns them. Your own nation's are open, and " + (record.Mode == BaseAccess.Air ? "aircraft short of fuel" : "a damaged ship or one short of fuel") + " may always come in." +
                (order == null ? "" : " The first request is here" + (string.IsNullOrEmpty(opening) ? "." : "; HQ's own order, \"" + opening + "\", follows when it is done.")));
            if (order == null) { record.Next = now.AddHours(BaseAccess.RestHours); return true; }
            record.Opening = startId.GetValue(__0) as string;
            __result = order;
            return false;
        }
        catch (Exception ex) { Stop(ex); return true; }
    }

    // ---- The hosts' jobs -------------------------------------------------------------------

    private static List<BaseAccess.Candidate> Hosts(object state, BaseAccess record, string mode, bool own)
    {
        var nations = OurNations(state);
        var places = Each(bases.GetValue(definitionField.GetValue(state))).ToList();
        string side = playerSide.GetValue(state) as string;
        var enemy = places.Where(p => ownerOf.Invoke(state, new[] { baseId.GetValue(p) }) is string o && o != side).Select(p => At(state, p)).ToList();
        // From where he is: an air commander's fields, else his groups.
        var from = mode == BaseAccess.Air ? places.Where(p => Equals(baseKind.GetValue(p), airBaseKind) && Yes(commandsBase, state, baseId.GetValue(p))).Select(p => At(state, p)).ToList()
            : Groups(state).Select(g => moverPosition.GetValue(g)).ToList();
        var hosts = new List<BaseAccess.Candidate>();
        if (from.Count == 0) return hosts;
        foreach (object p in places)
        {
            string id = baseId.GetValue(p) as string, nation = baseNation.GetValue(p) as string;
            if (!Ours(state, id) || Equals(baseKind.GetValue(p), airBaseKind) != (mode == BaseAccess.Air)) continue;
            if (own ? nation != record.Nation || Yes(commandsBase, state, id) : !record.Closed(id, nation, nations)) continue;
            object at = At(state, p);
            double nm = from.Min(f => Nm(f, at));
            if (nm <= BaseAccess.Reach(mode)) hosts.Add(new BaseAccess.Candidate { Id = id, Nation = nation, Nm = nm, EnemyNm = enemy.Count == 0 ? 0 : enemy.Min(e => Nm(e, at)) });
        }
        return hosts;
    }

    // Has the next host ask. The order, or null when none has a job he can do.
    internal static object Ask(object admiralty, object state, BaseAccess record)
    {
        string mode = record.Mode = ModeOf(state, admiraltyCatalog.GetValue(admiralty), record);
        bool full = record.Commanded.Count >= BaseAccess.MostCommanded;
        foreach (bool own in mode == BaseAccess.Sub || full ? new[] { false } : new[] { false, true })
        {
            var hosts = Hosts(state, record, mode, own);
            for (int tried = 0; tried < 4 && hosts.Count > 0; tried++)
            {
                var host = record.Pick(hosts);
                hosts.Remove(host);
                if (!(Base(state, host.Id) is object place)) continue;
                double sea = mode == BaseAccess.Air ? host.Nm : SeaNm(admiralty, state, place);
                if (double.IsNaN(sea)) continue;
                foreach (string job in record.Jobs(mode, host.Id))
                    if (Issue(admiralty, state, record, place, job, mode, own, sea) is object order)
                    {
                        record.Goal = host.Id;
                        record.Order = (int)orderId.GetValue(order);
                        Api.Log("GCO base access: " + host.Id + " asks (" + job + ", " + host.Nm.ToString("0", CultureInfo.InvariantCulture) + " nm off" + (own ? ", own nation" : "") + ")");
                        return order;
                    }
            }
        }
        return null;
    }

    // The way by sea from his nearest group, NaN when there is none.
    private static double SeaNm(object admiralty, object state, object place)
    {
        object nav = admiraltyNav.GetValue(admiralty), to = At(state, place);
        object group = Groups(state).OrderBy(g => Nm(moverPosition.GetValue(g), to)).FirstOrDefault();
        if (group == null) return double.NaN;
        object from = moverPosition.GetValue(group);
        if (nav == null) return Nm(from, to);
        var args = findPath.GetParameters().Select((p, i) => i == 0 ? from : i == 1 ? to : p.DefaultValue).ToArray();
        object path = findPath.Invoke(nav, args);
        // DCM reckons a way at the straight line and a quarter; a longer way counts as it is.
        return path == null ? double.NaN : Math.Max(Nm(from, to), (double)lengthNm.Invoke(null, new[] { path }) / 1.25);
    }

    // One job as DCM's own order, made as a start's first order is; null when DCM finds nothing of the kind there or his forces cannot do it.
    private static object Issue(object admiralty, object state, BaseAccess record, object place, string job, string mode, bool own, double nm)
    {
        bool air = mode == BaseAccess.Air;
        double hours = job == BaseAccess.Hunt || job == BaseAccess.Intercept ? 0 : job == BaseAccess.Hold ? 18 : 12;
        double radius = job == BaseAccess.Hold ? 40 : job == BaseAccess.Defend ? 60 : job == BaseAccess.CoverLane ? 250 : job == BaseAccess.Hunt ? 300 : 400;
        double knots = air ? 0 : Groups(state).Select(g => (double)moverSpeed.GetValue(g)).DefaultIfEmpty(0).Max();
        // A search takes longer than the way there.
        int days = BaseAccess.Days(mode, nm, knots, hours) + (hours == 0 ? 2 : 0);
        if (days > BaseAccess.MostDays) return null;
        object start = Activator.CreateInstance(startType, true), wish = Activator.CreateInstance(wishType, true), at = At(state, place);
        if (job == BaseAccess.Hold && admiraltyNav.GetValue(admiralty) is object nav && openWaterNear.Invoke(nav, new[] { at, 60.0, 30, null }) is object water) at = water;
        string id = baseId.GetValue(place) as string, name = Name(place);
        double lat = (double)pointType.GetField("Lat").GetValue(at), lon = (double)pointType.GetField("Lon").GetValue(at);
        startId.SetValue(start, "sest_access_" + id); startName.SetValue(start, name); startNations.SetValue(start, new List<string> { record.Nation });
        startKind.SetValue(start, startKinds[air ? 2 : mode == BaseAccess.Sub ? 1 : 0]);
        if (air) startBase.SetValue(start, id); else { startLat.SetValue(start, lat); startLon.SetValue(start, lon); }
        wishKind.SetValue(wish, job); wishBase.SetValue(wish, id); wishLat.SetValue(wish, lat); wishLon.SetValue(wish, lon);
        wishRadius.SetValue(wish, radius); wishHours.SetValue(wish, Math.Max(1, hours)); wishDays.SetValue(wish, (double)days);
        wishTitle.SetValue(wish, BaseAccess.Title(job, name));
        wishBriefing.SetValue(wish, BaseAccess.Briefing(job, mode, name, Country(place), own, mode != BaseAccess.Sub && record.Commanded.Count < BaseAccess.MostCommanded, radius, hours, days));
        startOrder.SetValue(start, wish);

        // DCM's own two questions first: FirstOrder would put another order in place of one that does not fit.
        writtenForStart.SetValue(admiralty, true);
        try
        {
            object side = playerSide.GetValue(state), draft = written.Invoke(admiralty, new[] { wish, placeOf.Invoke(admiralty, new[] { wish, start }), side });
            if (draft == null || !(bool)fits.Invoke(admiralty, new[] { sided.Invoke(null, new[] { draft, side, wish }) })) return null;
        }
        finally { writtenForStart.SetValue(admiralty, false); }
        return firstOrder.Invoke(admiralty, new[] { start });
    }

    private static bool Due(object state, BaseAccess record) =>
        record.Order == 0 && (DateTime)nowField.GetValue(state) >= record.Next && !Free(state) && Post(state) != null;

    // Postfix on Admiralty.CareerRoom: a host that waits to be heard goes before HQ's other offers.
    internal static void AfterCareerRoom(object __instance, ref bool __result)
    {
        if (stopped || asking || !__result) return;
        try
        {
            object state = admiraltyState.GetValue(__instance);
            if (Of(state) is BaseAccess record && Due(state, record)) __result = false;
        }
        catch (Exception ex) { Stop(ex); }
    }

    // Postfix on Admiralty.Update, DCM's own step of the orders.
    internal static void AfterUpdate(object __instance)
    {
        if (stopped) return;
        try
        {
            object state = admiraltyState.GetValue(__instance);
            if (!(Of(state) is BaseAccess record) || !Yes(careerOn, state)) return;
            if (record.Order != 0) Judge(__instance, state, record);
            if (Free(state))
            {
                if (!record.FreeTold) { record.FreeTold = true; Say(state, "At your rank every base of our allies is open to your command."); }
                return;
            }
            if (!Due(state, record)) return;
            bool room;
            asking = true;
            try { room = (bool)careerRoom.Invoke(__instance, new[] { standing.GetValue(__instance, null) }); }
            finally { asking = false; }
            if (!room) return;
            if (Ask(__instance, state, record) != null) { record.NoneTold = false; return; }
            record.Next = ((DateTime)nowField.GetValue(state)).AddHours(BaseAccess.RetryHours);
            if (!record.NoneTold) { record.NoneTold = true; Api.Log("GCO base access: no host within reach has a job for this command now"); }
        }
        catch (Exception ex) { Stop(ex); }
    }

    private static void Judge(object admiralty, object state, BaseAccess record)
    {
        object order = Each(orders.GetValue(state)).FirstOrDefault(o => (int)orderId.GetValue(o) == record.Order);
        string status = order == null ? "Cancelled" : orderStatus.GetValue(order).ToString();
        if (status == "Offered" || status == "Active" || status == "Pending") return;
        var now = (DateTime)nowField.GetValue(state);
        string goal = record.Goal;
        object place = Base(state, goal);
        if (status == "Completed" && place != null && Ours(state, goal)) { record.Done(now); Open(state, record, goal, place); }
        else if (status == "Completed" || status == "Cancelled") record.Withdrawn(now);
        else
        {
            record.Failed(now);
            if (place != null && Ours(state, goal)) Say(state, Name(place) + " stays " + (baseNation.GetValue(place) as string == record.Nation ? "under its own command" : "closed to you") + " for now. There will be another request.", place);
        }
        Api.Log("GCO base access: job for " + goal + " " + status.ToLowerInvariant() + "; open " + record.Opened.Count + ", commanded " + record.Commanded.Count);
        // The start's own first order, put off for the first host.
        if (record.Opening == null) return;
        string opening = record.Opening;
        record.Opening = null;
        object start = Each(startList.GetValue(careerStarts.GetValue(definitionField.GetValue(state)))).FirstOrDefault(s => startId.GetValue(s) as string == opening);
        if (start != null && !Free(state) && Post(state) != null) firstOrder.Invoke(admiralty, new[] { start });
    }

    private static void Open(object state, BaseAccess record, string id, object place)
    {
        bool own = baseNation.GetValue(place) as string == record.Nation, commanded = record.Mode != BaseAccess.Sub && record.Command(id);
        string name = Name(place), who = BaseAccess.Capital(Country(place));
        if (commanded) Attach(state);
        Say(state, own ? name + " is under your command now, with its squadrons and stocks."
            : commanded ? who + " puts " + name + " under your command, with its squadrons and stocks."
            : who + " opens " + name + " to you: " + (record.Mode == BaseAccess.Air ? "your aircraft may be based there." : "your " + (record.Mode == BaseAccess.Sub ? "boat" : "group") + " may rearm, refuel and repair there."), place);
    }

    // ---- Bases under his command --------------------------------------------------------------

    private static void Attach(object state) { if (commandField.GetValue(state) is object tree) sync.Invoke(tree, new[] { state }); }

    // Postfix on CommandTree.SyncSectors, which puts every base under the sector it lies in, at each sync.
    internal static void AfterSyncSectors(object __instance, object __0)
    {
        if (stopped) return;
        try
        {
            if (!(Of(__0) is BaseAccess record) || (record.Home == null && record.Commanded.Count == 0)) return;
            object post = playerNode.GetValue(__instance, null);
            if (post == null || LevelOf(post) <= Sector) return;
            foreach (string id in record.Home == null ? record.Commanded : record.Commanded.Concat(new[] { record.Home }))
                if (nodeOfBase.Invoke(__instance, new object[] { id }) is object node && !ReferenceEquals(node, post) && !(bool)nodeLost.GetValue(node))
                    nodeParent.SetValue(node, nodeId.GetValue(post));
        }
        catch (Exception ex) { Stop(ex); }
    }

    // Fly Out (WorldRestation.cs): what was opened stays open, the bases he commanded stay behind with their own commanders.
    internal static void Moved(object state, object start)
    {
        if (!(Of(state) is BaseAccess record)) return;
        try
        {
            record.Commanded.Clear();
            string port = KindOf(start) == 0 && IsNavalBase(start) ? PortOf(start) : null;
            record.Home = Ours(state, port) ? port : null;
            if (record.Home != null) record.Opened.Add(port);
            Attach(state);
        }
        catch (Exception ex) { Stop(ex); }
    }

    // ---- Closed ports and fields ---------------------------------------------------------------

    private static string Refusal(object place) => BaseAccess.Capital(Country(place)) + " has not opened " + Name(place) + " to your command yet";

    // Postfix on Missions.PortsOf: the ports a group may be sent to, in the right-click menu and the group's window.
    internal static void AfterPortsOf(object __instance, object __0, object __result)
    {
        if (stopped || __0 == null || __result == null) return;
        try
        {
            object state = missionsState.GetValue(__instance);
            if (!(Of(state) is BaseAccess record) || Free(state) || !His(state, __0) || Emergency(__0)) return;
            var nations = OurNations(state);
            var list = (IList)__result;
            for (int i = list.Count - 1; i >= 0; i--) if (Closed(state, record, list[i], nations)) list.RemoveAt(i);
        }
        catch (Exception ex) { Stop(ex); }
    }

    // Prefix on Missions.ReturnToPort: DCM's own refusal text is what the player reads.
    internal static bool BeforeReturnToPort(object __instance, object __0, object __1, ref string __result)
    {
        if (stopped || __0 == null || __1 == null) return true;
        try
        {
            object state = missionsState.GetValue(__instance);
            if (!Closed(state, Of(state), __1) || !His(state, __0) || Emergency(__0)) return true;
            __result = forceName.GetValue(__0) + ": " + Refusal(__1) + ".";
            return false;
        }
        catch (Exception ex) { Stop(ex); return true; }
    }

    // Prefix on Orders.SetCourse: a course drawn to a closed port ends off it. One that DCM sails to a port already granted stays.
    internal static void BeforeSetCourse(object __instance, object __0, object __1, ref bool __3)
    {
        if (stopped || !__3 || __0 == null || !forceShips.DeclaringType.IsInstanceOfType(__0)) return;
        try
        {
            object state = ordersState.GetValue(__instance);
            if (!(Of(state) is BaseAccess record) || Free(state) || moverSide.GetValue(__0) as string != playerSide.GetValue(state) as string) return;
            string port = friendlyPortNear.Invoke(__instance, new[] { moverSide.GetValue(__0), __1 }) as string;
            if (port == null || !Closed(state, record, Base(state, port)) || !His(state, __0) || Emergency(__0)) return;
            if (moverMission.GetValue(__0) is object mission && Equals(missionKind.GetValue(mission), returnKind) && missionBase.GetValue(mission) as string == port) return;
            __3 = false;
            Say(state, forceName.GetValue(__0) + " will wait off " + Name(Base(state, port)) + ": " + Refusal(Base(state, port)) + ".", Base(state, port));
        }
        catch (Exception ex) { Stop(ex); }
    }

    // Postfix on Rebases.Choices: the fields and carriers a squadron may be moved to.
    internal static void AfterChoices(object __instance, string __0, string __2, object __3, object __result)
    {
        if (stopped || __result == null) return;
        try
        {
            object state = rebasesState.GetValue(__instance);
            if (!(Of(state) is BaseAccess record) || Free(state) || __0 != playerSide.GetValue(state) as string) return;
            if (__2 != null ? !Yes(commandsBase, state, __2)
                : __3 != null && !Each(taskForces.GetValue(state)).Any(t => Each(forceShips.GetValue(t)).Contains(__3) && Yes(commandsMover, state, t))) return;
            var nations = OurNations(state);
            foreach (object choice in Each(__result))
                if (choiceField.GetValue(choice) is object place && Closed(state, record, place, nations)) choiceNoWay.SetValue(choice, "no way: " + Refusal(place));
        }
        catch (Exception ex) { Stop(ex); }
    }

    // ---- Saved games ------------------------------------------------------------------------------

    internal static void AfterWrite(object __0, ref string __result)
    {
        if (stopped || __result == null) return;
        try { if (Of(__0) is BaseAccess record) __result = Insert(__result, WorldSidesRules.Json(record.Save())); }
        catch (Exception ex) { Stop(ex); }
    }

    internal static string Insert(string save, string record)
    {
        int at = Later.Select(later => save.LastIndexOf(later, StringComparison.Ordinal)).Where(i => i >= 0).DefaultIfEmpty(-1).Min();
        if (at < 0) at = save.LastIndexOf('}');
        return at < 0 ? save : save.Substring(0, at) + Key + record + save.Substring(at);
    }

    internal static void AfterRead(string __0, object __result)
    {
        if (stopped || __result == null) return;
        try
        {
            string kept = WorldFixedFleet.Member(__0, Key);
            if (kept == null || !IsWorld(__result)) return; // begun without it: every base stays open
            BaseAccess record;
            try { record = BaseAccess.Load((Dictionary<string, object>)StormSidecar.ParseJson(kept)); }
            catch (Exception ex) { Api.LogFailure("GCO base access of this save cannot be read; every base is open in it", ex); return; }
            Keep(__result, record);
            if (record.Home != null || record.Commanded.Count > 0) Attach(__result);
        }
        catch (Exception ex) { Stop(ex); }
    }

    // ---- What the player is told ------------------------------------------------------------------

    // Lines for World Operations' overview; "#" starts a heading.
    internal static List<string> Report(object state)
    {
        var lines = new List<string>();
        try
        {
            if (!(Of(state) is BaseAccess record)) return lines;
            lines.Add("#BASE ACCESS  |  OUR ALLIES' BASES OPEN AS YOU HELP THEM");
            if (Free(state)) { lines.Add("At your rank every base of our allies is open to your command."); return lines; }
            var nations = OurNations(state);
            string List(IEnumerable<string> ids) => string.Join(", ", ids.Select(id => Base(state, id)).Where(p => p != null).Select(p => Name(p) + " (" + nationName.Invoke(null, new[] { baseNation.GetValue(p) }) + ")"));
            var commanded = record.Commanded.Concat(record.Home == null ? new string[0] : new[] { record.Home }).Where(id => Ours(state, id)).ToList();
            var opened = record.Opened.Where(id => Ours(state, id) && !commanded.Contains(id)).ToList();
            lines.Add("Your own nation's bases are open. " + (commanded.Count == 0 ? "" : "Under your command as well  |  " + List(commanded)));
            if (opened.Count > 0) lines.Add("Opened to you  |  " + List(opened));
            object order = record.Order == 0 ? null : Each(orders.GetValue(state)).FirstOrDefault(o => (int)orderId.GetValue(o) == record.Order);
            if (order != null && Base(state, record.Goal) is object goal)
                lines.Add("Now  |  " + orderTitle.GetValue(order) + ", for " + Country(goal) + ", until " + ((DateTime)orderDeadline.GetValue(order)).ToString("d MMM HHmm'Z'", CultureInfo.InvariantCulture));
            else lines.Add("The next request comes when a host within your reach needs help and you have no other order, not before " + record.Next.ToString("d MMM HHmm'Z'", CultureInfo.InvariantCulture) + ".");
            lines.Add("A group with a damaged ship or under 30 % fuel may enter any port of our side, and aircraft short of fuel land where they can. " +
                Each(bases.GetValue(definitionField.GetValue(state))).Count(p => Closed(state, record, p, nations)) + " allied bases are still closed.");
        }
        catch (Exception ex) { Stop(ex); }
        return lines;
    }
}
