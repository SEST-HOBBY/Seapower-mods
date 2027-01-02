using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Sest.RuntimeFixes;

// Nuclear weapons in Global Command Operations, on Dynamic Campaign Mod's
// campaign (NuclearRules.cs has the rules).
//
// DCM has no nuclear rules: to it a ballistic submarine's missiles are
// land-attack missiles like any Tomahawk, so either side could fire them at a
// base on the first day, for the damage of an ordinary strike. This changes,
// in GCO only:
//   - BaseStrikes.LandAttackLoad, which every strike menu, check, launch and AI
//     plan asks for the missiles a group has, leaves nuclear ones out until
//     its side is released. DCM's AI never gets them: it would fire half a
//     submarine's load at one airfield. The AI's use is decided here.
//   - Aircraft carry no nuclear loadouts: those would be ordinary strikes.
//   - BaseStrikes.Arrive with a nuclear salvo devastates the base (Wreck),
//     costs its side score, neutral opinion and war will, releases the side
//     fired on and brings its answer.
//   - A losing AI side, once released, uses one missile at a time.
// Submarines carry them, and since 1.2.15 sites ashore too (LandMissiles.cs);
// silos built with the Construction Extension follow the same rules (BuilderNuclear.cs).
// The strikes themselves are DCM's own: same menu, flight on the map, air
// defences, battle report and losses.
internal static class WorldNuclear
{
    private const string HarmonyId = "io.github.sest-hobby.world-nuclear";
    private const string Core = "DynamicCampaignMod.Core.";
    private static bool stopped;
    private static bool ours; // inside our own launch for an AI side
    internal static bool LandSites = true; // WorldLandMissiles in sest_runtime.ini

    private sealed class Strike { internal object Salvo, Spec; internal double Power; internal int Landed = -1, Destroyed; internal StrikeSite Site; internal bool Theirs; }
    private static Strike current;

    private static FieldInfo strikesState, strikesCatalog, simState, simStrikes, definitionField, definitionId, now, playerSide, taskForces, squadrons, bases, baseId, baseName, baseKind;
    private static FieldInfo salvoWeapon, salvoCount, salvoSide, salvoBase, salvoRail, salvoSite, moverSide, moverName, moverId, portId, ships, forces, forceSide, forceBase, forceName, forceNation, forceUnits, shipAmmo, moverNation, moverPosition, hullId, hullUnit, hullFuel, hullDamage, hullAmmo, specPower, specRange;
    private static FieldInfo wreckParked, wreckShips, wreckFields, wreckHours, squadronSide, squadronBase, airframes, airframeStatus, loadouts, loadoutWeapons, loadoutName, loadoutFuel, loadoutYear, salvos;
    private static FieldInfo entryKey, entryHeader, entryTip, entryClass, entryDescription;
    private static object strikeClass;
    private static PropertyInfo atSea;
    private static FieldInfo strikesInvasions;
    private static MethodInfo landAttackLoad, loadInReach, aiAllowance, arrive, wreck, place, runwayOut, ownerOf, isPlayer, weaponOf, shipOf, positionOf, parseUnit, nextId, nextShipId, fire, tell, inShort, stops, will, willStart, willOn, willChange, baseOf, advance, seaStrikes, entry, loadAircraft;
    private static ConstructorInfo made;
    private static Type loadoutType, catalogType, forceType, hullType;
    private static FieldInfo catalogAircraft;
    private static object otherKind, notice, alert, airBase, stopAttacked, stopInbound;

    internal static void Start(Assembly native) => DcmAttach.When(native, "the GCO nuclear rules", Install, Stop);

    private static void Stop(Exception ex)
    {
        if (stopped) return;
        stopped = true;
        Api.LogFailure("GCO nuclear rules stopped; Dynamic Campaign Mod fires nuclear missiles as any other", ex);
    }

    internal static void Bind(Assembly a)
    {
        Type D(string name) => Api.Type(a, Core + name);
        FieldInfo F(Type t, string name, Type expected = null) => WorldScore.F(t, name, expected);
        MethodInfo M(Type t, string name, Type returns, params Type[] parameters) => WorldScore.M(t, name, returns, parameters);
        Type strikes = D("Sim.BaseStrikes"), state = D("State.CampaignState"), sim = D("Sim.CampaignSim"), definition = D("Data.CampaignDefinition"), site = D("Data.BaseDefinition"),
            salvo = D("State.Salvo"), mover = D("State.Mover"), force = D("State.TaskForce"), hull = D("State.Hull"), catalog = D("Data.IUnitCatalog"), spec = D("Data.WeaponSpec"),
            squadron = D("State.Squadron"), airframe = D("State.Airframe"), aircraft = D("Data.AircraftSpec"), message = D("State.SideMessage"), geo = D("Geo.GeoPoint"),
            kind = D("State.MessageKind"), level = D("State.MessageLevel"), stop = D("State.FastForwardStop"), war = D("Sim.WarWill"), invasions = D("Sim.Invasions"),
            text = typeof(string), number = typeof(double), whole = typeof(int), flag = typeof(bool), none = typeof(void), load = typeof(Dictionary<string, int>), limit = typeof(IReadOnlyDictionary<string, int>);

        strikesState = F(strikes, "_state", state); strikesCatalog = F(strikes, "_catalog", catalog); simState = F(sim, "State", state); simStrikes = F(sim, "Strikes", strikes);
        definitionField = F(state, "Definition", definition); definitionId = F(definition, "id", text); now = F(state, "Now", typeof(DateTime)); playerSide = F(state, "PlayerSideId", text);
        taskForces = F(state, "TaskForces"); squadrons = F(state, "Squadrons"); salvos = F(state, "Salvos"); bases = F(definition, "bases"); baseId = F(site, "id", text); baseName = F(site, "name", text); baseKind = F(site, "kind");
        salvoWeapon = F(salvo, "Weapon", text); salvoCount = F(salvo, "Count", whole); salvoSide = F(salvo, "SideId", text); salvoBase = F(salvo, "BaseId", text);
        salvoRail = F(salvo, "RailNodeId", text); salvoSite = F(salvo, "SiteOrderId", whole);
        moverSide = F(mover, "SideId", text); moverName = F(mover, "Name", text); moverId = F(mover, "Id", whole); portId = F(force, "PortId", text); ships = F(force, "Ships");
        hullDamage = F(hull, "Damage", number); hullAmmo = F(hull, "Ammo", load); specPower = F(spec, "Power", number); specRange = F(spec, "RangeNm", number);
        Type listed = D("Data.ForceDefinition"), ship = D("Data.ShipSpec");
        forceType = force; hullType = hull;
        forces = F(definition, "forces", typeof(List<>).MakeGenericType(listed)); forceSide = F(listed, "side", text); forceBase = F(listed, "base", text); forceName = F(listed, "name", text);
        forceNation = F(listed, "nation", text); forceUnits = F(listed, "units", typeof(List<string>)); shipAmmo = F(ship, "Ammo", load);
        parseUnit = M(listed, "ParseUnit", typeof(ValueTuple<string, int>), text);
        moverNation = F(mover, "Nation", text); moverPosition = F(mover, "Position", geo); hullId = F(hull, "Id", whole); hullUnit = F(hull, "UnitIni", text); hullFuel = F(hull, "Fuel", number);
        shipOf = M(catalog, "Ship", ship, text); positionOf = M(state, "Position", geo, site); nextId = M(state, "NextId", whole); nextShipId = M(state, "NextShipId", whole);
        squadronSide = F(squadron, "SideId", text); squadronBase = F(squadron, "BaseId", text); airframes = F(squadron, "Airframes"); airframeStatus = F(airframe, "Status");
        atSea = force.GetProperty("AtSea", Api.All);
        if (atSea?.PropertyType != flag) throw new MissingMemberException(force.FullName, "AtSea");

        var damage = strikes.GetNestedType("Damage", Api.All) ?? throw new MissingMemberException(strikes.FullName, "Damage");
        wreckParked = F(damage, "Parked", typeof(List<>).MakeGenericType(typeof(ValueTuple<,>).MakeGenericType(squadron, airframe)));
        wreckShips = F(damage, "Ships", typeof(List<>).MakeGenericType(typeof(ValueTuple<,,>).MakeGenericType(force, hull, flag)));
        wreckFields = F(damage, "Fields", typeof(List<>).MakeGenericType(site)); wreckHours = F(damage, "Hours", number);

        landAttackLoad = M(strikes, "LandAttackLoad", load, force); loadInReach = M(strikes, "LoadInReach", load, force, site); aiAllowance = M(strikes, "AiAllowance", load, force, geo);
        arrive = M(strikes, "Arrive", text, salvo); wreck = M(strikes, "Wreck", damage, site, text, number, typeof(Random));
        runwayOut = M(strikes, "RunwayOutFor", number, state, site, number); fire = M(strikes, "Fire", text, force, site, whole, text.MakeByRefType(), limit);
        place = invasions.GetMethods(Api.All).Single(m => m.Name == "Place" && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType == site);
        strikesInvasions = F(strikes, "_invasions", invasions);
        ownerOf = M(state, "OwnerOf", text, text); isPlayer = M(state, "IsPlayerSide", flag, text); weaponOf = M(catalog, "Weapon", spec, text); baseOf = M(state, "Base", site, text);
        tell = M(state, "Tell", message, text, text, kind, level, typeof(Nullable<>).MakeGenericType(geo), whole);
        inShort = M(message, "InShort", message, text); stops = M(message, "Stops", message, stop, flag);
        will = M(war, "Of", number, state, text); willStart = M(war, "StartOf", number, state, text); willOn = M(war, "On", flag, state);
        willChange = M(war, "EventCard", none, state, text, number, text, flag);
        advance = M(sim, "Advance", none, typeof(DateTime));
        made = sim.GetConstructors(Api.All).Single(c => c.GetParameters().Length == 3 && c.GetParameters()[0].ParameterType == state && c.GetParameters()[2].ParameterType == catalog);
        otherKind = Enum.Parse(kind, "Other"); notice = Enum.Parse(level, "Notice"); alert = Enum.Parse(level, "Alert"); airBase = Enum.Parse(baseKind.FieldType, "AirBase");
        stopAttacked = Enum.Parse(stop, "BaseAttacked"); stopInbound = Enum.Parse(stop, "RaidInbound");

        loadoutType = D("Data.LoadoutSpec"); loadouts = F(aircraft, "Loadouts", typeof(List<>).MakeGenericType(loadoutType)); loadoutWeapons = F(loadoutType, "Weapons", load);
        loadoutName = F(loadoutType, "Name", text); loadoutFuel = F(loadoutType, "FuelKg", number); loadoutYear = F(loadoutType, "Year", whole);
        catalogType = Api.Type(a, "DynamicCampaignMod.Game.Units.UnitCatalog"); catalogAircraft = F(catalogType, "_aircraft", typeof(Dictionary<,>).MakeGenericType(text, aircraft));
        loadAircraft = M(catalogType, "LoadAircraft", aircraft, text);

        Type menu = Api.Type(a, "DynamicCampaignMod.UI.Map.OrdersMenu"), item = Api.Type(a, "DynamicCampaignMod.UI.Map.OrderEntry");
        seaStrikes = M(menu, "SeaStrikeEntries", none, sim, force, typeof(List<>).MakeGenericType(item));
        entry = M(menu, "E", item, mover, text, text, typeof(Func<string>), text, typeof(bool?), flag);
        entryKey = F(item, "Key", text); entryHeader = F(item, "Header", text); entryTip = F(item, "Tip", text);
        Type orderClass = Api.Type(a, "DynamicCampaignMod.UI.Map.MissionClass");
        entryClass = F(item, "Class", orderClass); entryDescription = F(item, "Description", text); strikeClass = Enum.Parse(orderClass, "Strike");
    }

    private static void Install(Assembly a)
    {
        if (DcmAttach.Refusal(a, "the GCO nuclear rules") is string refused)
        {
            Api.Log("GCO nuclear rules not installed: " + refused);
            return;
        }
        Bind(a);
        Api.Postfix(landAttackLoad, typeof(WorldNuclear), nameof(AfterLoad), HarmonyId);
        Api.Postfix(aiAllowance, typeof(WorldNuclear), nameof(AfterAllowance), HarmonyId);
        Api.Hooks(arrive, typeof(WorldNuclear), nameof(BeforeArrive), nameof(AfterArrive), HarmonyId, nameof(FinallyArrive));
        Api.Postfix(wreck, typeof(WorldNuclear), nameof(AfterWreck), HarmonyId);
        Api.Postfix(advance, typeof(WorldNuclear), nameof(AfterAdvance), HarmonyId);
        Api.Postfix(made, typeof(WorldNuclear), nameof(AfterMade), HarmonyId);
        Api.Postfix(loadAircraft, typeof(WorldNuclear), nameof(AfterAircraft), HarmonyId);
        Api.Postfix(seaStrikes, typeof(WorldNuclear), nameof(AfterMenu), HarmonyId);
        Api.Log("GCO nuclear rules installed: nuclear missiles are locked until a side is losing badly or is hit first");
        NuclearAuthority.Install(a);
        if (LandSites) LandMissiles.Install(a);
    }

    internal static bool Running => !stopped && willOn != null;
    private static bool World(object state) => state != null && definitionField != null && GcoCampaigns.IsWorld(definitionId.GetValue(definitionField.GetValue(state)) as string);
    internal static DateTime Now(object state) => (DateTime)now.GetValue(state);
    internal static bool Player(object state, string side) => (bool)isPlayer.Invoke(state, new object[] { side });
    internal static NuclearRules Rules(object state) => WorldScore.ScoreOf(state)?.Nuclear;
    private static bool Nuclear(string round) => NuclearBlast.Nuclear(round);
    private static IEnumerable<object> All(object list) => ((IEnumerable)list).Cast<object>();
    internal static string Name(object b) => baseName.GetValue(b) as string;

    // For LandMissiles.cs.
    internal static object StateOf(object strikes) => strikesState.GetValue(strikes);
    internal static object StateIn(object sim) => simState.GetValue(sim);
    internal static object Strikes(object sim) => simStrikes.GetValue(sim);
    internal static bool InWorld(object state) => World(state);
    internal static string CampaignId(object state) => definitionField == null ? null : definitionId.GetValue(definitionField.GetValue(state)) as string;
    internal static bool InTutorial(object state) => CampaignId(state) == GcoCampaigns.Tutorial;
    // For WorldSpace.cs, which asks here with these rules off too.
    internal static void Ready(Assembly a) { if (willOn == null) Bind(a); }
    internal static bool IsNuclear(string round) => Nuclear(round);
    internal static bool Armed(object state, string side) => Carriers(state, side).Count > 0 || LandMissiles.Any(state, side) || BuilderNuclear.Any(state, side);
    // Inside the arrival of a missile that has gone off by the Construction Extension's reckoning.
    internal static bool Burst => current?.Theirs == true;
    // The nuclear missiles that got through, where such a strike is arriving; else null.
    internal static int? Landing(double weight) => current == null ? (int?)null : current.Landed = (int)Math.Round(weight / NuclearRules.Weight);
    internal static void Destroyed(int missiles) { if (current != null) current.Destroyed = missiles; }

    internal static object Definition(object state) => definitionField.GetValue(state);
    internal static object Catalog(object sim) => strikesCatalog.GetValue(simStrikes.GetValue(sim));
    internal static object Spec(object catalog, string round) => weaponOf.Invoke(catalog, new object[] { round });
    internal static object Position(object state, object b) => positionOf.Invoke(state, new[] { b });
    internal static IList Salvos(object state) => (IList)salvos.GetValue(state);
    internal static IEnumerable<object> Bases(object state) => All(bases.GetValue(definitionField.GetValue(state)));
    internal static string Id(object b) => baseId.GetValue(b) as string;
    internal static string Owner(object state, object b) => ownerOf.Invoke(state, new[] { baseId.GetValue(b) }) as string;
    internal static IEnumerable<string> Owners(object state) => Bases(state).Select(b => (Owner(state, b) ?? "-").Substring(0, 1));
    internal static void Notice(object state, string words) => Tell(state, words, notice);

    // ---- The lock ------------------------------------------------------------

    internal static void AfterLoad(object __instance, object __0, Dictionary<string, int> __result)
    {
        if (stopped || __result == null || __result.Count == 0) return;
        try
        {
            if (!__result.Keys.Any(Nuclear)) return;
            object state = strikesState.GetValue(__instance);
            if (!World(state)) return;
            string side = moverSide.GetValue(__0) as string;
            // A group that also has conventional missiles strikes with those: DCM's
            // salvo would mix the two.
            bool open = ours || Player(state, side) && Rules(state)?.Open(side) == true && __result.Keys.All(Nuclear);
            foreach (string k in __result.Keys.Where(k => ours ? !Nuclear(k) : !open && Nuclear(k)).ToList()) __result.Remove(k);
        }
        catch (Exception ex) { Stop(ex); }
    }

    // DCM's AI also leads groups of the player's side outside his command.
    internal static void AfterAllowance(object __instance, Dictionary<string, int> __result)
    {
        if (stopped || __result == null || __result.Count == 0) return;
        try
        {
            if (!__result.Keys.Any(Nuclear) || !World(strikesState.GetValue(__instance))) return;
            foreach (string k in __result.Keys.Where(Nuclear).ToList()) __result.Remove(k);
        }
        catch (Exception ex) { Stop(ex); }
    }

    // Loadouts as DCM read them, by aircraft, while a GCO campaign has the
    // nuclear ones out. Another campaign gets them back.
    private static readonly Dictionary<object, object[]> taken = new Dictionary<object, object[]>();
    private static bool unarmed;

    internal static void AfterMade(object __0, object __2)
    {
        if (stopped) return;
        try
        {
            unarmed = World(__0);
            if (unarmed) BuilderNuclear.Attach(__0.GetType().Assembly);
            if (!unarmed)
            {
                foreach (var p in taken) Refill(p.Key, p.Value);
                taken.Clear();
            }
            else if (catalogType.IsInstanceOfType(__2))
                foreach (object spec in ((IDictionary)catalogAircraft.GetValue(__2)).Values.Cast<object>().ToList()) Disarm(spec);
        }
        catch (Exception ex) { Stop(ex); }
    }

    internal static void AfterAircraft(object __result)
    {
        if (stopped || !unarmed || __result == null) return;
        try { Disarm(__result); }
        catch (Exception ex) { Stop(ex); }
    }

    private static void Refill(object spec, IEnumerable<object> all)
    {
        var list = (IList)loadouts.GetValue(spec);
        list.Clear();
        foreach (object l in all) list.Add(l);
    }

    internal static void Disarm(object spec)
    {
        if (taken.ContainsKey(spec)) return;
        var all = All(loadouts.GetValue(spec)).ToArray();
        var keep = all.Where(l => !((Dictionary<string, int>)loadoutWeapons.GetValue(l)).Keys.Any(Nuclear)).ToList();
        if (keep.Count == all.Length) return;
        if (keep.Count == 0)
        {
            // DCM wants at least one: the first, without its nuclear rounds.
            object bare = Activator.CreateInstance(loadoutType, true);
            loadoutName.SetValue(bare, "Default"); loadoutFuel.SetValue(bare, loadoutFuel.GetValue(all[0])); loadoutYear.SetValue(bare, loadoutYear.GetValue(all[0]));
            foreach (var w in (Dictionary<string, int>)loadoutWeapons.GetValue(all[0]))
                if (!Nuclear(w.Key)) ((Dictionary<string, int>)loadoutWeapons.GetValue(bare))[w.Key] = w.Value;
            keep.Add(bare);
        }
        taken[spec] = all;
        Refill(spec, keep);
    }

    // ---- A nuclear strike --------------------------------------------------------

    internal static void BeforeArrive(object __instance, object __0, out object __state)
    {
        __state = null;
        if (stopped || __0 == null) return;
        try
        {
            string round = salvoWeapon.GetValue(__0) as string;
            if (!World(strikesState.GetValue(__instance))) return;
            bool theirs = !Nuclear(round) && BuilderNuclear.Is(strikesState.GetValue(__instance), __0);
            if (!theirs && !Nuclear(round)) return;
            string target = salvoBase.GetValue(__0) as string, side = salvoSide.GetValue(__0) as string;
            object state = strikesState.GetValue(__instance);
            string owner = target == null ? null : ownerOf.Invoke(state, new object[] { target }) as string;
            var site = target == null ? MissileSiteStrikes.Site((int)salvoSite.GetValue(__0)) : null;
            if (site != null) owner = LandMissiles.SideOf(state, site.Nation);
            if ((target != null || site != null) && (owner == null || owner == side)) return; // DCM: nothing struck
            object spec = weaponOf.Invoke(strikesCatalog.GetValue(__instance), new object[] { round });
            if (spec == null) return;
            // DCM weighs a strike by the round's Power, which for a carrier of
            // separate warheads is 0. Set for this arrival only.
            __state = current = new Strike { Theirs = theirs, Site = site, Salvo = __0, Spec = spec, Power = (double)specPower.GetValue(spec) };
            specPower.SetValue(spec, NuclearRules.Weight);
        }
        catch (Exception ex) { Stop(ex); }
    }

    internal static void FinallyArrive(object __state)
    {
        if (!(__state is Strike s)) return;
        specPower.SetValue(s.Spec, s.Power);
        current = null;
    }

    // Wreck(base, defender, weight, rng) has listed what an ordinary strike
    // destroys; Apply takes the list from there.
    internal static void AfterWreck(object __instance, object __0, string __1, double __2, Random __3, object __result)
    {
        if (stopped || current == null || __result == null) return;
        try
        {
            current.Landed = (int)Math.Round(__2 / NuclearRules.Weight);
            if (current.Landed <= 0) return;
            object state = strikesState.GetValue(__instance);
            var ids = new HashSet<string>(All(place.Invoke(strikesInvasions.GetValue(__instance), new[] { __0 })).Select(b => (string)baseId.GetValue(b)));
            var parked = (IList)wreckParked.GetValue(__result);
            var already = new HashSet<object>(parked.Cast<object>().Select(p => p.GetType().GetField("Item2").GetValue(p)));
            Type pair = wreckParked.FieldType.GetGenericArguments()[0];
            foreach (object s in All(squadrons.GetValue(state)).Where(s => (string)squadronSide.GetValue(s) == __1 && ids.Contains(squadronBase.GetValue(s) as string)))
                foreach (object f in All(airframes.GetValue(s)))
                    if (airframeStatus.GetValue(f).ToString() != "Airborne" && !already.Contains(f) && __3.NextDouble() < NuclearRules.ParkedLost)
                        parked.Add(Activator.CreateInstance(pair, s, f));
            var hulls = (IList)wreckShips.GetValue(__result);
            Type loss = wreckShips.FieldType.GetGenericArguments()[0];
            hulls.Clear();
            foreach (object g in All(taskForces.GetValue(state)).Where(t => (string)moverSide.GetValue(t) == __1 && ids.Contains(portId.GetValue(t) as string ?? "")))
                foreach (object h in All(ships.GetValue(g)))
                {
                    double roll = __3.NextDouble();
                    if (roll < NuclearRules.ShipsHurt) hulls.Add(Activator.CreateInstance(loss, g, h, roll < NuclearRules.ShipsSunk || (double)hullDamage.GetValue(h) + 0.3 >= 1));
                }
            foreach (object field in All(wreckFields.GetValue(__result)))
                wreckHours.SetValue(__result, runwayOut.Invoke(null, new[] { state, field, NuclearRules.OutHours }));
        }
        catch (Exception ex) { Stop(ex); }
    }

    internal static void AfterArrive(object __instance, object __state)
    {
        if (stopped || !(__state is Strike s) || s.Theirs) return; // BuilderNuclear.cs has charged those
        try
        {
            object state = strikesState.GetValue(__instance);
            if (WorldScore.ScoreOf(state) == null) return;
            string by = (string)salvoSide.GetValue(s.Salvo), on = CampaignScore.Other(by);
            int fired = (int)salvoCount.GetValue(s.Salvo), landed = s.Landed < 0 ? fired : s.Landed;
            object b = salvoBase.GetValue(s.Salvo) is string id ? baseOf.Invoke(state, new object[] { id }) : null;
            string where = s.Site?.Name ?? (b == null ? "a target ashore" : Name(b));
            string hit = landed == 0 ? (fired == 1 ? "it was shot down" : "all were shot down") : landed + " of " + fired + " got through";
            Charge(state, by, fired, where, Math.Max(NuclearRules.StruckWillMost, NuclearRules.StruckWill * landed), hit + ". " +
                (landed > 0 && b != null ? "The base is out for about a month. " : "") +
                (s.Destroyed > 0 ? s.Destroyed + (s.Destroyed == 1 ? " missile was" : " missiles were") + " destroyed there. " : ""));
        }
        catch (Exception ex) { Stop(ex); }
    }

    // What a nuclear strike costs and brings, whoever's missile it was. struck:
    // the war will the side hit loses; how: what became of the missiles, as sentences.
    internal static void Charge(object state, string by, int fired, string where, double struck, string how)
    {
        if (WorldScore.ScoreOf(state) == null) return;
        string on = CampaignScore.Other(by);
        DateTime at = Now(state);
        bool first = false, released = false, mine = Player(state, by);
        WorldScore.Change(state, score =>
        {
            first = score.Sides.Values.All(t => t.Nuclear == 0);
            score.NuclearUse(by, fired, where, at);
            released = score.Nuclear.Release(on, NuclearRules.Hit, at);
            score.Nuclear.Struck(on, fired, !Player(state, on), at);
        });
        Will(state, on, struck, "a nuclear strike on " + where);
        if (first) Will(state, by, NuclearRules.FirstWill, "the first use of nuclear weapons");
        Tell(state, (mine ? "Our nuclear strike on " : "The enemy's nuclear strike on ") + where + ": " + how +
            (mine ? "Expect an answer in kind." : released ? "Our own nuclear missiles are released. " + How(state, on) + "." : "Our nuclear missiles stay released."), alert, stopAttacked);
    }

    internal static string How(object state, string side) => "Order them from the menu of a ballistic missile submarine at sea" + (LandMissiles.Any(state, side) ? ", or from the silos and launchers ashore with F11, Orders" : "") + (BuilderNuclear.Any(state, side) ? ", or from your own silos and launchers" : "");

    private static void Will(object state, string side, double amount, string why)
    {
        if (amount != 0) willChange.Invoke(null, new object[] { state, side, amount, why, true });
    }

    private static void Tell(object state, string words, object level, object stop = null)
    {
        object message = tell.Invoke(state, new[] { playerSide.GetValue(state), words, otherKind, level, null, 0 });
        if (stop != null) stops.Invoke(message, new[] { stop, false });
    }

    // ---- Release and the AI's use ---------------------------------------------------

    private static object looked;
    private static DateTime lookedAt;

    internal static void AfterAdvance(object __instance)
    {
        if (stopped) return;
        try
        {
            object state = simState.GetValue(__instance);
            DateTime at = Now(state);
            // Once an hour is enough, and DCM advances in minutes.
            if (ReferenceEquals(looked, state) && at >= lookedAt && at < lookedAt.AddHours(1)) return;
            looked = state; lookedAt = at;
            if (World(state) && Rules(state) != null) Turn(__instance, state, at);
        }
        catch (Exception ex) { Stop(ex); }
    }

    private static bool Losing(object state, string side)
    {
        double Of(string s) => (double)will.Invoke(null, new object[] { state, s });
        return (bool)willOn.Invoke(null, new[] { state }) && NuclearRules.LosingAt(WorldSpace.Warned(state, side) ? NuclearRules.LosingShare : SpaceWar.NervousShare, Of(side), (double)willStart.Invoke(null, new object[] { state, side }), Of(CampaignScore.Other(side)));
    }

    private static void Turn(object sim, object state, DateTime at)
    {
        if (NuclearRules.Never) return;
        var rules = Rules(state);
        string his = playerSide.GetValue(state) as string;
        if (!rules.Authority && !rules.Open(his) && NuclearAuthority.May(state) && Armed(state, his))
        {
            WorldScore.Change(state, s => s.Nuclear.Authority = true);
            Tell(state, "Your rank now lets you order the first use of nuclear weapons: F11, Orders. The first use costs score and nearly every neutral friend, and the enemy will answer.", notice);
        }
        foreach (string side in new[] { CampaignScore.Blue, CampaignScore.Red })
            if (!rules.Open(side) && Losing(state, side) && (Armed(state, side) || !Player(state, side) && Boats(sim, state, side).Any()))
            {
                WorldScore.Change(state, s => s.Nuclear.Release(side, NuclearRules.Loses, at));
                Tell(state, Player(state, side)
                    ? "We are losing the war: our nuclear missiles are released. " + How(state, side) + ". The first use costs us score and nearly every neutral friend, and the enemy will answer."
                    : "Intelligence: the enemy is losing the war and has released its nuclear weapons. Expect them to be used.", alert, stopInbound);
            }
        foreach (var due in rules.Due.Where(d => d.At <= at).ToList())
        {
            int sent = Launch(sim, state, due.Side, due.Missiles);
            // Its sites were struck and there is no submarine: the answer waits for them.
            if (sent == 0 && LandMissiles.Again(state, due.Side) is DateTime again && again > at && again <= at.AddHours(MissileSite.ShutMost))
                WorldScore.Change(state, s => due.At = again);
            else if (sent > 0 || at > due.At.AddHours(NuclearRules.PatienceHours))
                WorldScore.Change(state, s => s.Nuclear.Due.Remove(due));
            if (sent > 0) return; // one strike an hour
        }
        foreach (string side in rules.Released.Keys.Where(s => !Player(state, s)).ToList())
            if (rules.Next.TryGetValue(side, out var next) && next <= at && !rules.Due.Any(d => d.Side == side) && Losing(state, side) && Launch(sim, state, side, 1) > 0)
                WorldScore.Change(state, s => s.Nuclear.Next[side] = at.AddHours(NuclearRules.AgainHours));
    }

    private static List<object> Carriers(object state, string side) =>
        All(taskForces.GetValue(state)).Where(t => (string)moverSide.GetValue(t) == side && All(ships.GetValue(t)).Any(h => ((Dictionary<string, int>)hullAmmo.GetValue(h)).Any(a => a.Value > 0 && Nuclear(a.Key)))).ToList();

    // The ballistic missile submarines a side's navies were given: ship, its
    // force and where that is based, while the side still holds the base.
    private static IEnumerable<(string Unit, object Force, object Base)> Boats(object sim, object state, string side)
    {
        object catalog = strikesCatalog.GetValue(simStrikes.GetValue(sim));
        foreach (object f in All(forces.GetValue(definitionField.GetValue(state))).Where(f => (string)forceSide.GetValue(f) == side))
        {
            object home = forceBase.GetValue(f) is string at && (string)ownerOf.Invoke(state, new object[] { at }) == side ? baseOf.Invoke(state, new object[] { at }) : null;
            if (home == null) continue;
            foreach (string listed in (List<string>)forceUnits.GetValue(f))
            {
                string unit = ((ValueTuple<string, int>)parseUnit.Invoke(null, new object[] { listed })).Item1;
                object ship = shipOf.Invoke(catalog, new object[] { unit });
                if (ship != null && ((Dictionary<string, int>)shipAmmo.GetValue(ship)).Any(a => a.Value > 0 && Nuclear(a.Key))) yield return (unit, f, home);
            }
        }
    }

    // Fires at the enemy base with the most aircraft and ships in reach that no
    // nuclear salvo is flying to. Returns the missiles fired. From a submarine on
    // the map if there is one; else from a site ashore, or a silo it built; else from a submarine
    // that is not on the map: DCM takes ships of its
    // AI sides off the map when it has no use for them, and these boats hide.
    private static int Launch(object sim, object state, string side, int missiles)
    {
        object strikes = simStrikes.GetValue(sim);
        ours = true;
        try
        {
            var under = new HashSet<string>(All(salvos.GetValue(state)).Where(s => Nuclear(salvoWeapon.GetValue(s) as string) || BuilderNuclear.Is(state, s)).Select(s => salvoBase.GetValue(s) as string ?? ""));
            var worth = new Dictionary<string, int>();
            void Add(string at, int n) { if (at != null) worth[at] = (worth.TryGetValue(at, out int w) ? w : 0) + n; }
            string enemy = CampaignScore.Other(side);
            foreach (object s in All(squadrons.GetValue(state))) if ((string)squadronSide.GetValue(s) == enemy) Add(squadronBase.GetValue(s) as string, ((ICollection)airframes.GetValue(s)).Count);
            foreach (object t in All(taskForces.GetValue(state))) if ((string)moverSide.GetValue(t) == enemy) Add(portId.GetValue(t) as string, 5 * ((ICollection)ships.GetValue(t)).Count);
            var targets = All(bases.GetValue(definitionField.GetValue(state))).Where(b => (string)ownerOf.Invoke(state, new[] { baseId.GetValue(b) }) == enemy && !under.Contains((string)baseId.GetValue(b)))
                .OrderByDescending(b => worth.TryGetValue((string)baseId.GetValue(b), out int w) ? w : 0).ThenBy(b => (string)baseId.GetValue(b), StringComparer.Ordinal).ToList();
            foreach (object group in Carriers(state, side).Where(g => (bool)atSea.GetValue(g, null)).OrderBy(g => (int)moverId.GetValue(g)))
            {
                int n = From(strikes, state, group, targets, missiles);
                if (n > 0) return n;
            }
            int ashore = LandMissiles.Answer(sim, state, side, targets, missiles);
            if (ashore > 0) return ashore;
            int built = BuilderNuclear.Answer(state, side, targets, missiles);
            if (built > 0) return built;
            var groups = (IList)taskForces.GetValue(state);
            foreach (var boat in Boats(sim, state, side).ToList())
            {
                object group = Activator.CreateInstance(forceType, true), hull = Activator.CreateInstance(hullType, true);
                hullId.SetValue(hull, nextShipId.Invoke(state, null)); hullUnit.SetValue(hull, boat.Unit); hullFuel.SetValue(hull, 1.0);
                var ammo = (Dictionary<string, int>)hullAmmo.GetValue(hull);
                foreach (var a in (Dictionary<string, int>)shipAmmo.GetValue(shipOf.Invoke(strikesCatalog.GetValue(strikes), new object[] { boat.Unit }))) if (Nuclear(a.Key)) ammo[a.Key] = a.Value;
                moverId.SetValue(group, nextId.Invoke(state, null)); moverSide.SetValue(group, side); moverName.SetValue(group, forceName.GetValue(boat.Force));
                moverNation.SetValue(group, forceNation.GetValue(boat.Force)); moverPosition.SetValue(group, positionOf.Invoke(state, new[] { boat.Base }));
                ((IList)ships.GetValue(group)).Add(hull);
                groups.Add(group);
                try
                {
                    int n = From(strikes, state, group, targets, missiles);
                    if (n > 0) return n;
                }
                finally { groups.Remove(group); }
            }
            return 0;
        }
        finally { ours = false; }
    }

    // A side without its warning satellites and radars hears nothing until they arrive.
    internal static void Warn(object state, int n, string where)
    {
        if (WorldSpace.Warned(state, playerSide.GetValue(state) as string)) Tell(state, "Early warning: " + n + (n == 1 ? " ballistic missile" : " ballistic missiles") + " launched at " + where + ". Nuclear warheads are likely.", alert, stopInbound);
    }

    private static int From(object strikes, object state, object group, List<object> targets, int missiles)
    {
        foreach (object b in targets)
        {
            int n = Math.Min(missiles, ((Dictionary<string, int>)loadInReach.Invoke(strikes, new[] { group, b })).Values.Sum());
            if (n <= 0) continue;
            if (fire.Invoke(strikes, new[] { group, b, n, null, null }) != null) return 0; // this group cannot fire
            Warn(state, n, Name(b));
            return n;
        }
        return 0;
    }

    // ---- The player's menu and F11 ---------------------------------------------------

    internal static void AfterMenu(object __0, object __1, object __2)
    {
        if (stopped) return;
        try
        {
            object state = simState.GetValue(__0);
            if (!World(state) || !Carries(__1)) return;
            var entries = (IList)__2;
            var load = (Dictionary<string, int>)landAttackLoad.Invoke(simStrikes.GetValue(__0), new[] { __1 });
            string cost = CostWords(state, moverSide.GetValue(__1) as string);
            if (load.Keys.Any(Nuclear))
                foreach (object e in entries)
                {
                    string key = entryKey.GetValue(e) as string;
                    if (key == "salvo") entryHeader.SetValue(e, "Nuclear missiles to fire (" + load.Values.Sum() + " aboard)");
                    else if (key == "seastrike") { entryHeader.SetValue(e, "Nuclear strike on base"); entryTip.SetValue(e, ((entryTip.GetValue(e) as string) + " " + cost).Trim()); }
                }
            else if (load.Count == 0)
            {
                object locked = entry.Invoke(null, new object[] { __1, "sest-nuclear", "Nuclear strike (locked)", null, "Its nuclear missiles are locked. " + LockWords(state), null, false });
                // Without a class the menu and the mission panel file it under Move, and Strike stays empty.
                entryClass.SetValue(locked, strikeClass);
                entryDescription.SetValue(locked, "Fires nuclear missiles at an enemy base, once they are released.");
                entries.Add(locked);
            }
        }
        catch (Exception ex) { Stop(ex); }
    }

    private static bool Carries(object group) =>
        All(ships.GetValue(group)).Any(h => ((Dictionary<string, int>)hullAmmo.GetValue(h)).Any(a => a.Value > 0 && Nuclear(a.Key)));

    private static string LockWords(object state) => NuclearRules.Never ? "They stay locked on both sides: NuclearRelease=0 in sest_runtime.ini." :
        "They are released when the enemy uses his first, or when our war will is down to " + Math.Round(NuclearRules.LosingShare * 100) + " % of what it was and below the enemy's." +
        (NuclearAuthority.May(state) ? " Your rank lets you release them yourself: F11, Orders." : NuclearAuthority.Words(state) is string rank ? " In a Career you can release them yourself from the rank of " + rank + "." : "");

    private static string CostWords(object state, string side)
    {
        var score = WorldScore.ScoreOf(state);
        bool first = score != null && score.Sides.Values.All(t => t.Nuclear == 0);
        return "Each missile costs " + -CampaignScore.NuclearMissile + " points" + (first ? ", the first use " + -CampaignScore.NuclearFirst + " more, " + -NuclearRules.FirstWill + " war will and the goodwill of neutral countries" : "") + ". The enemy answers in kind.";
    }

    // Lines for F11, "#" starts a heading.
    internal static List<string> Report(object state, string side)
    {
        var lines = new List<string>();
        if (stopped || willOn == null || !(Rules(state) is NuclearRules rules)) return lines;
        string enemy = CampaignScore.Other(side);
        lines.Add("#NUCLEAR WEAPONS  |  OURS " + (rules.Open(side) ? "RELEASED" : "LOCKED") + "  |  THE ENEMY'S " + (rules.Open(enemy) ? "RELEASED" : "LOCKED"));
        lines.Add(rules.Open(side) ? (rules.Why[side] == NuclearRules.Hit ? "Ours were released when the enemy used his. " : rules.Why[side] == NuclearRules.Ordered ? "You released ours. " : "Ours were released because we were losing the war. ") + CostWords(state, side) : LockWords(state));
        if (BuilderNuclear.On) lines.Add("Silos and launchers built with the Construction Extension follow the same lock and costs. You fire yours from their own windows on the map.");
        return lines;
    }
}
