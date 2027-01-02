using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;

namespace Sest.RuntimeFixes;

// The missile sites of LandMissilesRules.cs, and the ground stations of
// SpaceStations.cs, as targets (owner, 27 December
// 2026: "attacking strategic sites, such as these, to negate opponents ability
// to utilise").
//
// Dynamic Campaign Mod strikes bases, and "land sites": places its Admiralty
// names in an order, with the strike menus, flights, salvos, air defences and
// reports all working on them by the order's number. A missile site is given
// such an order here, by a number below zero that DCM never uses and only
// where DCM asks for it (BaseStrikes.SiteOrder). It is in no list of orders:
// nobody is given it, it earns nothing, and it is not saved. A strike under
// way is saved with the number alone; without MNO it finds nothing to strike.
internal static class MissileSiteStrikes
{
    private const string HarmonyId = "io.github.sest-hobby.missile-site-strikes", Core = "DynamicCampaignMod.Core.", Map = "DynamicCampaignMod.UI.Map.";
    internal static bool Wanted = true; // WorldMissileSiteStrikes in sest_runtime.ini
    private static bool on, hooked, stopped;

    private static Type orderType;
    private static ConstructorInfo place;
    private static FieldInfo orderId, area, orders, salvoOrder, salvoFrom, salvoRoute, point, lat, lon, missions, mission, missionOrder, missionPoint, moverSide, moverPosition, groupId, sizes,
        done, notice, finished, entryKey, entryTip, entryEnabled, entryChildren, entryTarget, entrySite, entrySalvo;
    private static PropertyInfo atSea;
    private static MethodInfo siteOrder, siteHolder, landed, fireSite, releaseAt, view, seaMenu, airMenu, entry, orderFlight, orderGroup, refused, loadAt, loadOf, chosen, salvoWeight, loadWeight, strikeLoadout, distance, firingPoint;
    private static FieldInfo loadoutName, siteStrike, strikeOn, reportAt, facts, factsDone, boxes, targetLines, weightOf, weightShare, weightNote, boxLabel, boxValue, boxSub;
    private static MethodInfo stamp, targetOf;
    private static Type boxType;
    private static readonly Dictionary<int, object> made = new Dictionary<int, object>();

    internal static bool On => on && !stopped && !NuclearRules.Never && LandMissiles.On;
    private static bool Live => hooked && !stopped;

    // The place a strike's number stands for, or null: no such place, or not to be struck in this game.
    internal static StrikeSite Site(int order) => !Live || !(StrikeSite.At(order) is StrikeSite s) || !(s is MissileSite ? On : s is AddedSite || WorldSpace.Struck) ? null : s;

    // Asked by LandMissiles.Install.
    internal static void Install(Assembly a)
    {
        if (!Wanted) { Api.Log("GCO missile site strikes switched off"); return; }
        on = Hook(a);
        if (on) Api.Log("GCO missile site strikes installed: the sites can be struck like a base");
    }

    // Asked by WorldSpace.Install too, for the ground stations, and by whoever adds places of its own (AddedSite).
    internal static bool Hook(Assembly a)
    {
        if (hooked || stopped) return !stopped;
        try
        {
            WorldNuclear.Ready(a); // its readers are used here, also where the nuclear rules are switched off
            Bind(a);
            Type me = typeof(MissileSiteStrikes);
            Api.Postfix(siteOrder, me, nameof(AfterSiteOrder), HarmonyId);
            Api.Hooks(siteHolder, me, nameof(BeforeHolder), null, HarmonyId);
            Api.Postfix(landed, me, nameof(AfterLanded), HarmonyId);
            Api.Postfix(fireSite, me, nameof(AfterLaunch), HarmonyId);
            Api.Postfix(releaseAt, me, nameof(AfterLaunch), HarmonyId);
            Api.Postfix(orderFlight, me, nameof(AfterOrder), HarmonyId);
            Api.Hooks(view, me, nameof(BeforeView), null, HarmonyId, nameof(FinallyView));
            Api.Postfix(seaMenu, me, nameof(AfterSeaMenu), HarmonyId);
            Api.Postfix(airMenu, me, nameof(AfterAirMenu), HarmonyId);
            Api.Postfix(stamp, me, nameof(AfterStamp), HarmonyId);
            Api.Postfix(targetOf, me, nameof(AfterTarget), HarmonyId);
            return hooked = true;
        }
        catch (Exception ex) { Stop(ex); return false; }
    }

    private static void Stop(Exception ex)
    {
        if (stopped) return;
        stopped = true;
        Api.LogFailure("GCO missile site strikes stopped; the sites can no longer be struck", ex);
    }

    internal static void Bind(Assembly a)
    {
        Type D(string n) => Api.Type(a, Core + n);
        FieldInfo F(Type t, string n, Type expected = null) => WorldScore.F(t, n, expected);
        MethodInfo M(Type t, string n, Type returns, params Type[] parameters) => WorldScore.M(t, n, returns, parameters);
        Type state = D("State.CampaignState"), strikes = D("Sim.BaseStrikes"), sim = D("Sim.CampaignSim"), all = D("Sim.Missions"), salvo = D("State.Salvo"), geo = D("Geo.GeoPoint"), route = D("State.RoutePoint"),
            flight = D("State.Flight"), group = D("State.TaskForce"), mover = D("State.Mover"), task = D("State.GroupMission"), hit = D("Sim.StrikeLanded"), catalog = D("Data.IUnitCatalog"),
            menu = Api.Type(a, Map + "OrdersMenu"), item = Api.Type(a, Map + "OrderEntry"),
            text = typeof(string), whole = typeof(int), number = typeof(double), flag = typeof(bool), load = typeof(Dictionary<string, int>);
        orderType = D("State.AdmiraltyOrder");
        place = geo.GetConstructor(new[] { number, number }) ?? throw new MissingMethodException(geo.FullName, ".ctor");
        lat = F(geo, "Lat", number); lon = F(geo, "Lon", number);
        orderId = F(orderType, "Id", whole); area = F(orderType, "Area", geo);
        foreach (string name in new[] { "SiteName", "SiteType", "SiteEffect", "SiteDid", "Title" }) F(orderType, name, text);
        F(orderType, "Kind", D("State.OrderKind")); F(orderType, "StrikeTarget", D("State.LandTargetKind")); F(orderType, "Status", D("State.OrderStatus")); F(orderType, "Deadline", typeof(DateTime));
        orders = F(state, "AdmiraltyOrders"); missions = F(sim, "Missions", all);
        salvoOrder = F(salvo, "SiteOrderId", whole); salvoFrom = F(salvo, "LaunchedFrom", geo); salvoRoute = F(salvo, "Route", typeof(List<>).MakeGenericType(route)); point = F(route, "Point", geo);
        mission = F(flight, "Mission", task); missionOrder = F(task, "SiteOrderId", whole); missionPoint = F(task, "Point", geo); loadoutName = F(flight, "LoadoutName", text);
        moverSide = F(mover, "SideId", text); moverPosition = F(mover, "Position", geo); groupId = F(mover, "Id", whole);
        atSea = group.GetProperty("AtSea", Api.All);
        if (atSea?.PropertyType != flag) throw new MissingMemberException(group.FullName, "AtSea");
        done = F(hit, "Done", text); notice = F(hit, "Notice", text); finished = F(hit, "SiteFinished", flag);

        siteOrder = M(strikes, "SiteOrder", orderType, whole); siteHolder = M(strikes, "SiteHolder", text, orderType);
        landed = M(strikes, "LandedOnSite", hit, orderType, text, number, whole, whole, whole, typeof(DateTime), flag);
        fireSite = M(strikes, "FireSite", text, group, whole, whole, text.MakeByRefType(), typeof(IReadOnlyDictionary<string, int>));
        releaseAt = M(strikes, "ReleaseAtSite", text, flight, orderType);
        refused = M(strikes, "SiteRefused", text, flight, whole); loadAt = M(strikes, "LoadInReach", load, group, geo); loadOf = M(strikes, "LandAttackLoad", load, group);
        chosen = M(strikes, "ChosenSalvo", whole, typeof(int?), whole); strikeLoadout = M(strikes, "StrikeLoadout", flag, text); firingPoint = M(strikes, "FiringPoint", geo, group);
        salvoWeight = M(strikes, "SalvoWeight", number, group, geo, whole); loadWeight = M(strikes, "LoadWeight", number, flight);
        distance = M(geo, "DistanceNm", number, geo, geo);
        orderFlight = M(all, "StrikeSite", text, flight, whole); orderGroup = M(all, "StrikeSite", text, group, whole, whole);
        view = M(D("Intel.SalvoView"), "Of", D("Intel.SalvoView"), state, catalog, salvo);

        seaMenu = M(menu, "SeaStrikeEntries", typeof(void), sim, group, typeof(List<>).MakeGenericType(item));
        airMenu = M(menu, "StrikeEntry", item, sim, flight, typeof(Nullable<>).MakeGenericType(D("State.MissionKind")));
        entry = M(menu, "E", item, mover, text, text, typeof(Func<string>), text, typeof(bool?), flag);
        sizes = menu.GetField("SalvoSizes", Api.All);
        if (sizes?.FieldType != typeof(Dictionary<int, int>)) throw new MissingFieldException(menu.FullName, "SalvoSizes");
        entryKey = F(item, "Key", text); entryTip = F(item, "Tip", text); entryEnabled = F(item, "Enabled", flag); entryChildren = F(item, "Children", typeof(List<>).MakeGenericType(item));
        entryTarget = F(item, "Target", typeof(Nullable<>).MakeGenericType(geo)); entrySite = F(item, "Site", orderType); entrySalvo = F(item, "Salvo", whole);

        Type report = D("State.BattleReport"), paper = D("Sim.StrikePaper"), target = paper.GetNestedType("Target", Api.All) ?? throw new MissingMemberException(paper.FullName, "Target");
        boxType = paper.GetNestedType("Box", Api.All) ?? throw new MissingMemberException(paper.FullName, "Box");
        siteStrike = F(report, "SiteStrike", flag); strikeOn = F(report, "StrikeOn", text); reportAt = F(report, "At", typeof(DateTime));
        facts = F(report, "StrikeFacts", D("State.StrikeFacts")); factsDone = F(facts.FieldType, "Done", text);
        stamp = M(paper, "Stamp", text, report); targetOf = M(paper, "TargetOf", target, report, typeof(Func<IEnumerable<string>, string>));
        boxes = F(target, "Boxes", typeof(List<>).MakeGenericType(boxType)); targetLines = F(target, "Lines", typeof(List<string>)); weightShare = F(target, "WeightShare", number); weightNote = F(target, "WeightNote", text);
        boxLabel = F(boxType, "Label", text); boxValue = F(boxType, "Value", text); boxSub = F(boxType, "Sub", text); weightOf = F(target, "Weight", number);
        made.Clear();
    }

    private static object Order(StrikeSite s)
    {
        if (made.TryGetValue(s.Order, out object order)) return order;
        order = Activator.CreateInstance(orderType, true);
        void Set(string field, object value) => orderType.GetField(field, Api.All).SetValue(order, value);
        void Named(string field, string value) => Set(field, Enum.Parse(orderType.GetField(field, Api.All).FieldType, value));
        // Its time is long over, so that the Admiralty never counts a strike for it.
        Set("Deadline", DateTime.MinValue); Named("Status", "Active"); Named("Kind", "LandStrike"); Named("StrikeTarget", "CoastalMissileSite");
        Set("Id", s.Order); Set("Area", place.Invoke(new object[] { s.Lat, s.Lon }));
        Set("SiteName", s.Name); Set("Title", "Strike " + s.Name); Set("SiteType", s.Kind); Set("SiteDid", s.Done); Set("SiteEffect", s.Effect);
        return made[s.Order] = order;
    }

    // ---- What DCM asks about a site -----------------------------------------------

    internal static void AfterSiteOrder(object __instance, int __0, ref object __result)
    {
        if (!Live || __result != null || !(Site(__0) is StrikeSite s)) return;
        try { if (WorldNuclear.InWorld(WorldNuclear.StateOf(__instance))) __result = Order(s); }
        catch (Exception ex) { Stop(ex); }
    }

    internal static bool BeforeHolder(object __instance, object __0, ref string __result)
    {
        if (!Live || __0 == null) return true;
        try
        {
            if (!(Site((int)orderId.GetValue(__0)) is StrikeSite s)) return true;
            object state = WorldNuclear.StateOf(__instance);
            __result = s is AddedSite added ? added.Holder(state) : LandMissiles.SideOf(state, s.Nation);
            return false;
        }
        catch (Exception ex) { Stop(ex); return true; }
    }

    // The strike's result, conventional or nuclear: missiles destroyed.
    internal static void AfterLanded(object __instance, object __0, string __1, double __2, object __result)
    {
        if (!Live || __0 == null || __result == null) return;
        try
        {
            if (!(Site((int)orderId.GetValue(__0)) is StrikeSite s)) return;
            object state = WorldNuclear.StateOf(__instance);
            int? nuclear = WorldNuclear.Landing(__2);
            if (__2 <= 0) return; // DCM's words: nothing got through
            if (s is AddedSite added)
            {
                string said = added.Landed(state, __1, __2, nuclear != null, out bool over);
                done.SetValue(__result, said); finished.SetValue(__result, over); notice.SetValue(__result, s.Name + ": " + said + ".");
                return;
            }
            if (s is GroundStation)
            {
                double down = nuclear != null ? NuclearRules.OutHours : GroundStation.OutHours(__2);
                if (down >= 1) WorldScore.Change(state, score => score.Space.Close(s.Id, WorldNuclear.Now(state).AddHours(down)));
                string told = GroundStation.Did(down);
                done.SetValue(__result, told); finished.SetValue(__result, down >= 1);
                notice.SetValue(__result, s.Name + ": " + told + ".");
                WorldSpace.Refresh(state);
                return;
            }
            var m = (MissileSite)s;
            int left = LandMissiles.Left(state, m);
            double roll = new Random(s.Order * 7919 + (int)(WorldNuclear.Now(state).Ticks / 600000000) + (int)__2).NextDouble();
            int gone = nuclear is int n ? m.DestroyedNuclear(n, left) : m.Destroyed(__2, roll, left);
            if (gone > 0) WorldScore.Change(state, score => score.Nuclear.Lost[s.Id] = score.Nuclear.LostAt(s.Id) + gone);
            WorldNuclear.Destroyed(gone);
            double hours = gone >= left ? 0 : nuclear != null ? NuclearRules.OutHours : MissileSite.ShutHours(__2);
            if (hours >= 0.5) WorldScore.Change(state, score => score.Nuclear.Close(s.Id, WorldNuclear.Now(state).AddHours(hours)));
            string what = m.Did(gone, left, hours);
            done.SetValue(__result, what); finished.SetValue(__result, gone > 0);
            notice.SetValue(__result, s.Name + ": " + what + ".");
        }
        catch (Exception ex) { Stop(ex); }
    }

    // ---- The report ------------------------------------------------------------------
    // Dynamic Campaign Mod's paper of a strike on a land site says "CARRIED OUT"
    // and "needs one strike of 200 or more", which is about an Admiralty order.
    // Here it says what is gone and for how long, as after a strike on an airfield.

    private static MissileSite Reported(object report, out int gone, out int hours)
    {
        gone = hours = 0;
        if (report == null || !(bool)siteStrike.GetValue(report) || !(facts.GetValue(report) is object told)) return null;
        var s = MissileSite.All.FirstOrDefault(x => x.Name == strikeOn.GetValue(report) as string);
        return s != null && MissileSite.Read(factsDone.GetValue(told) as string, out gone, out hours) ? s : null;
    }

    private static GroundStation ReportedStation(object report, out int hours)
    {
        hours = 0;
        if (report == null || !(bool)siteStrike.GetValue(report) || !(facts.GetValue(report) is object told)) return null;
        var s = GroundStation.All.FirstOrDefault(x => x.Name == strikeOn.GetValue(report) as string);
        return s != null && GroundStation.Read(factsDone.GetValue(told) as string, out hours) ? s : null;
    }

    private static AddedSite.Paper ReportedAdded(object report)
    {
        if (report == null || AddedSite.Books.Count == 0 || !(bool)siteStrike.GetValue(report) || !(facts.GetValue(report) is object told)) return null;
        string name = strikeOn.GetValue(report) as string, what = factsDone.GetValue(told) as string;
        return name == null || what == null ? null : AddedSite.Books.Select(b => b.Report(name, what)).FirstOrDefault(p => p != null);
    }

    internal static void AfterStamp(object __0, ref string __result)
    {
        if (!Live) return;
        try
        {
            if (Reported(__0, out int gone, out int hours) is MissileSite s) __result = s.Stamp(gone, hours);
            else if (ReportedStation(__0, out int down) != null) __result = GroundStation.Stamp(down);
            else if (ReportedAdded(__0) is AddedSite.Paper p) __result = p.Stamp;
        }
        catch (Exception ex) { Stop(ex); }
    }

    internal static void AfterTarget(object __0, object __result)
    {
        if (!Live || __result == null) return;
        try
        {
            var s = Reported(__0, out int gone, out int hours);
            var added = s == null ? ReportedAdded(__0) : null;
            if (s == null && added == null && ReportedStation(__0, out hours) == null) return;
            void Box(string label, string value, string sub)
            {
                object box = Activator.CreateInstance(boxType, true);
                boxLabel.SetValue(box, label); boxValue.SetValue(box, value); boxSub.SetValue(box, sub);
                ((IList)boxes.GetValue(__result)).Add(box);
            }
            if (s != null) Box(s.Things(2).ToUpperInvariant(), gone + " of " + s.Missiles, "destroyed");
            if (added != null) { if (added.Value != null) Box(added.Label, added.Value, added.Sub); }
            else if (hours > 0) Box(s != null ? "LAUNCHES" : "STATION", "OUT " + hours + " H", "to " + MissileSite.At(((DateTime)reportAt.GetValue(__0)).AddHours(hours)));
            string done = (factsDone.GetValue(facts.GetValue(__0)) as string).ToUpperInvariant();
            ((List<string>)targetLines.GetValue(__result)).RemoveAll(l => l == done);
            weightShare.SetValue(__result, Math.Min(1, (double)weightOf.GetValue(__result) / (added?.Needs ?? (s != null ? MissileSite.ShutWeight : GroundStation.OutWeight))));
            weightNote.SetValue(__result, added != null ? added.Note : s != null ? "a " + s.Things(1) + " takes " + N(s.Each) : N(GroundStation.OutWeight) + " puts it out for " + N(GroundStation.OutMost) + " h");
        }
        catch (Exception ex) { Stop(ex); }
    }

    // The map is more than one turn of the globe wide, and DCM flies straight
    // across it: the way ends on the turn nearest its start.
    private static object Near(object target, object from)
    {
        double to = (double)lon.GetValue(target), at = (double)lon.GetValue(from);
        return place.Invoke(new[] { lat.GetValue(target), to + 360 * Math.Round((at - to) / 360) });
    }

    internal static void AfterLaunch(object __instance)
    {
        if (!Live) return;
        try
        {
            foreach (object salvo in WorldNuclear.Salvos(WorldNuclear.StateOf(__instance)))
            {
                if (Site((int)salvoOrder.GetValue(salvo)) == null) continue;
                foreach (object leg in (IEnumerable)salvoRoute.GetValue(salvo)) point.SetValue(leg, Near(point.GetValue(leg), salvoFrom.GetValue(salvo)));
            }
        }
        catch (Exception ex) { Stop(ex); }
    }

    internal static void AfterOrder(object __0, int __1, string __result)
    {
        if (!Live || __result != null || Site(__1) == null) return;
        try
        {
            object task = mission.GetValue(__0);
            if (task != null && (int)missionOrder.GetValue(task) == __1) missionPoint.SetValue(task, Near(missionPoint.GetValue(task), moverPosition.GetValue(__0)));
        }
        catch (Exception ex) { Stop(ex); }
    }

    // The map looks the target up in the list of orders: ours is there while it does.
    internal static void BeforeView(object __0, object __2, out object __state)
    {
        __state = null;
        if (!Live || __0 == null || __2 == null) return;
        try
        {
            if (!(Site((int)salvoOrder.GetValue(__2)) is StrikeSite s) || !WorldNuclear.InWorld(__0)) return;
            object order = Order(s);
            ((IList)orders.GetValue(__0)).Add(order);
            __state = order;
        }
        catch (Exception ex) { Stop(ex); }
    }

    internal static void FinallyView(object __0, object __state)
    {
        if (__state != null) ((IList)orders.GetValue(__0)).Remove(__state);
    }

    // ---- The strike menus ------------------------------------------------------------

    private static IEnumerable<StrikeSite> Targets(object state, string side)
    {
        if (!WorldNuclear.InWorld(state) || !(side == CampaignScore.Blue || side == CampaignScore.Red)) yield break;
        foreach (var b in AddedSite.Books) foreach (var s in b.Targets(state, side)) yield return s;
        if (WorldNuclear.Rules(state) == null) yield break;
        string enemy = CampaignScore.Other(side);
        if (On) foreach (var s in LandMissiles.Of(state, enemy).Where(s => LandMissiles.Left(state, s) > 0)) yield return s;
        if (WorldSpace.Struck) foreach (var g in WorldSpace.StationsOf(state, enemy).OrderBy(g => g.Name, StringComparer.Ordinal)) yield return g;
    }

    private static string N(double n) => n.ToString("#,0", CultureInfo.InvariantCulture);

    private static void Add(object menu, object mover, object from, StrikeSite s, string key, string more, Func<string> order, string tip, bool? pick, int salvo)
    {
        object target = area.GetValue(Order(s));
        object e = entry.Invoke(null, new object[] { mover, key + s.Order, s.Name + " (" + s.Label + ") · " + N((double)distance.Invoke(null, new[] { target, from })) + " nm" + more, order, tip, pick, true });
        entryTarget.SetValue(e, Near(target, from)); entrySite.SetValue(e, Order(s)); entrySalvo.SetValue(e, salvo);
        ((IList)entryChildren.GetValue(menu)).Add(e);
        // Greyed with the reason where no base is in reach.
        if (!(bool)entryEnabled.GetValue(menu)) { entryEnabled.SetValue(menu, true); entryTip.SetValue(menu, null); }
    }

    // How many go if everything gets through.
    private static string Hopes(StrikeSite site, double weight)
    {
        if (site is AddedSite added) return added.Hopes(weight);
        if (site is GroundStation) return GroundStation.OutHours(weight) < 1 ? "This is too light to put it out of action: it takes " + N(GroundStation.Least) + " of warhead weight at least." : "If all get through, it is out of action for about " + N(GroundStation.OutHours(weight)) + " hours.";
        var s = (MissileSite)site;
        int n = (int)(weight / s.Each);
        return n == 0 ? "This is light for the site: one " + s.Things(1) + " takes " + N(s.Each) + " of warhead weight, and this is " + N(weight) + "."
            : "If all get through, about " + Math.Min(n, s.Missiles) + " " + s.Things(n) + " are destroyed.";
    }

    internal static void AfterSeaMenu(object __0, object __1, object __2)
    {
        if (!Live) return;
        try
        {
            object state = WorldNuclear.StateIn(__0), menu = ((IList)__2).Cast<object>().FirstOrDefault(e => entryKey.GetValue(e) as string == "seastrike");
            if (menu == null || !(bool)atSea.GetValue(__1, null)) return;
            object strikes = WorldNuclear.Strikes(__0), all = missions.GetValue(__0), from = firingPoint.Invoke(strikes, new[] { __1 });
            var aboard = (Dictionary<string, int>)loadOf.Invoke(strikes, new[] { __1 });
            bool nuclear = aboard.Count > 0 && aboard.Keys.All(WorldNuclear.IsNuclear);
            object picked = ((Dictionary<int, int>)sizes.GetValue(null)).TryGetValue((int)groupId.GetValue(__1), out int size) ? (object)size : null;
            int wanted = (int)chosen.Invoke(null, new[] { picked, aboard.Values.Sum() });
            foreach (var s in Targets(state, moverSide.GetValue(__1) as string))
            {
                object at = area.GetValue(Order(s));
                int fire = Math.Min(wanted, ((Dictionary<string, int>)loadAt.Invoke(strikes, new[] { __1, at })).Values.Sum());
                if (fire <= 0) continue;
                string hopes = nuclear && s is MissileSite m ? "Each that gets through destroys up to " + m.DestroyedNuclear(1, m.Missiles) + " " + m.Things(2) + "." : Hopes(s, (double)salvoWeight.Invoke(strikes, new[] { __1, at, fire }));
                Add(menu, __1, from, s, "seastrike:site:", " · fire " + fire, () => (string)orderGroup.Invoke(all, new object[] { __1, s.Order, fire }), Tip(s, hopes), null, fire);
            }
        }
        catch (Exception ex) { Stop(ex); }
    }

    internal static void AfterAirMenu(object __0, object __1, object __result)
    {
        if (!Live || __result == null) return;
        try
        {
            if (!(bool)strikeLoadout.Invoke(null, new[] { loadoutName.GetValue(__1) })) return;
            object state = WorldNuclear.StateIn(__0), strikes = WorldNuclear.Strikes(__0), all = missions.GetValue(__0), task = mission.GetValue(__1);
            foreach (var s in Targets(state, moverSide.GetValue(__1) as string))
                if (refused.Invoke(strikes, new object[] { __1, s.Order }) == null)
                    Add(__result, __1, moverPosition.GetValue(__1), s, "strike:site:", "", () => (string)orderFlight.Invoke(all, new object[] { __1, s.Order }),
                        Tip(s, Hopes(s, (double)loadWeight.Invoke(strikes, new[] { __1 }))), task != null && (int)missionOrder.GetValue(task) == s.Order, 0);
        }
        catch (Exception ex) { Stop(ex); }
    }

    // For an AI side's own order. Null when the missiles are on their way.
    internal static string Fire(object strikes, object group, StrikeSite s, int n, Dictionary<string, int> spare) =>
        fireSite.Invoke(strikes, new object[] { group, s.Order, n, null, spare }) as string;

    private static string Tip(StrikeSite site, string hopes) => !(site is MissileSite s) ? site.Effect + " " + hopes + " The enemy's SAM sites in reach of it fire as at any strike. Settled without a battle unless enemy fighters meet your aircraft." :
        "Every " + s.Things(1) + " destroyed is one nuclear missile the enemy cannot fire, and a struck site fires none for up to " + N(MissileSite.ShutMost) + " hours. " + hopes + " The enemy's SAM sites in reach of it fire as at any strike. Settled without a battle unless enemy fighters meet your aircraft.";
}
