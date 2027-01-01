using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Sest.RuntimeFixes;

// A fixed fleet in Global Command Operations (owner, 31 Dec 2026: "Fixed
// fleet", the first rule taken from a sandbox ruleset for GCO; then "Ways to
// make unique and realistic as well as flexible for other uses").
//
// A choice on GCO's start page, off unless taken, kept in the save. With it:
//
//   The player: the Shipyard and the Admiralty build no warship during the
//   war, only aircraft, troops and craft under 1,000 t (FixedFleetSmallCraftTons).
//   The fleets of his own side that he does not command get no ships in
//   place of those they lose; their aircraft still come.
//
//   The enemy: Dynamic Campaign Mod plays the other side as a game master. It
//   keeps as many of his warships at sea as fit the player's own numbers,
//   takes groups off the map and puts new ones on it, and the ships of a new
//   group are made on the spot. So a ship sunk today can be at sea again
//   tomorrow under another name. Here every ship the enemy sends out is one
//   he began the war with: the fleet ledger (FleetLedgerRules.cs) knows each
//   class he started with and lost, the ships off the map are his reserve,
//   and a new group takes its ships from it. A class with none left gives
//   way to the nearest ship of its kind and navy in reserve, and when nothing
//   of the kind is left the group sails without her; with less than half its
//   ships it does not sail. What is sunk stays sunk, and he can be worn down
//   to nothing.
//
// DCM's own pace stays: how many groups it sends, where and when. Only what
// they are made of changes. Repairs, refits, weapons, fuel and aircraft are
// DCM's as before. The record travels in the save itself as one member
// ("SestFleet", the ledger's own saved form), so a save taken with this
// choice keeps it and one taken without it never gets it. GCO's world only:
// its own sides or the player's, not the tutorial, not other campaigns.
internal static class WorldFixedFleet
{
    private const string HarmonyId = "io.github.sest-hobby.world-fixed-fleet";
    private const string Core = "DynamicCampaignMod.Core.";
    private const string Retained = "Dynamic Campaign Mod's own shipbuilding and enemy groups retained";
    internal const string Key = ",\"SestFleet\":";
    // Members MNO's other features write at the end of a save; this one goes before them, so each still finds its own.
    private static readonly string[] Later = { ",\"SestJoined\":", ",\"SestGco\":" };

    internal sealed class Fleet
    {
        internal readonly FleetLedger Ledger;
        internal int Drawn, Stood, Refused; // enemy ships sent out as asked, by a like ship, not at all
        internal bool Told;
        internal Fleet(FleetLedger ledger) { Ledger = ledger; }
    }

    // By campaign state. Only a state that plays with a fixed fleet is here.
    private static readonly ConditionalWeakTable<object, Fleet> fleets = new ConditionalWeakTable<object, Fleet>();
    private static bool stopped;

    // The start page's choice for the next new game.
    internal static bool Chosen;
    internal static int SmallCraftTonnes = FleetLedger.DefaultSmallCraftTonnes;
    internal static bool Installed { get; private set; }

    private static FieldInfo definitionField, definitionId, playerSide, taskForces, forceSide, forceConvoy, forceShips, hullUnit, hullId;
    private static FieldInfo castState, castCatalog, subsState, subsCatalog, yardsState, yardsCatalog, admiraltyState, admiraltyCatalog, alliedState;
    private static FieldInfo arrivalSide, arrivalClasses, arrivalNavies, recordClasses, entryUnit, entryAircraft, entryGround, entrySide, entryNation, catalogue;
    private static FieldInfo askedUnit, askedAircraft, resultAnswer, resultReply, resultRefused, specTonnes, specValue, specCapacity;
    private static MethodInfo create, write, read, sunk, castMake, subsMake, order, ask, deliverShips, shipOf, isSubmarine, displayName;
    private static Type resultType;
    private static object refusedAnswer;

    internal static void Start(Assembly native)
    {
        try { DcmAttach.When(native, "the GCO fixed fleet", Install, Stop); }
        catch (Exception ex) { Stop(ex); }
    }

    private static void Stop(Exception ex)
    {
        if (stopped) return;
        stopped = true;
        Api.LogFailure("GCO fixed fleet unavailable; " + Retained, ex);
    }

    private static void Install(Assembly a)
    {
        if (DcmAttach.Refusal(a, "the GCO fixed fleet") is string refused) throw new InvalidOperationException(refused);
        Bind(a);
        Hook();
        Installed = true;
        Api.Log("GCO fixed fleet installed: a choice on the start page of " + GcoCampaigns.WorldTitle + "; off unless taken, other campaigns unchanged");
    }

    // Every member is checked before anything is patched.
    internal static void Bind(Assembly a)
    {
        Type D(string name) => Api.Type(a, Core + name);
        FieldInfo F(Type t, string name, Type type = null) => WorldScore.F(t, name, type);
        MethodInfo M(Type t, string name, Type returns, params Type[] parameters) => WorldScore.M(t, name, returns, parameters);
        Type saveType = D("State.CampaignSave"), saveHeader = saveType.GetNestedType("Header", Api.All) ?? throw new MissingMemberException(saveType.FullName, "Header");
        Type text = typeof(string), flag = typeof(bool), names = typeof(List<string>), state = D("State.CampaignState"), definition = D("Data.CampaignDefinition"),
            force = D("State.TaskForce"), hull = D("State.Hull"), catalog = D("Data.IUnitCatalog"), spec = D("Data.ShipSpec"), entry = D("Data.CatalogueEntry"),
            save = D("State.CampaignSave"), header = saveHeader, cast = D("AI.Cast"), arrival = D("AI.Arrival"), subs = D("AI.HiddenSubs"), record = D("AI.HiddenSub"),
            yards = D("Sim.Shipyards"), admiralty = D("Sim.Admiralty"), asked = D("Sim.RequestClass"), allied = D("AI.AlliedWar"), geo = D("Geo.GeoPoint");
        resultType = D("Sim.RequestResult");
        Type answer = D("Sim.RequestAnswer");
        refusedAnswer = Enum.Parse(answer, "Refused");

        definitionField = F(state, "Definition", definition); definitionId = F(definition, "id", text); playerSide = F(state, "PlayerSideId", text);
        taskForces = F(state, "TaskForces", typeof(List<>).MakeGenericType(force));
        forceSide = F(force, "SideId", text); forceConvoy = F(force, "Convoy"); forceShips = F(force, "Ships", typeof(List<>).MakeGenericType(hull));
        hullUnit = F(hull, "UnitIni", text); hullId = F(hull, "Id", typeof(int));
        castState = F(cast, "_state", state); castCatalog = F(cast, "_catalog", catalog); subsState = F(subs, "_state", state); subsCatalog = F(subs, "_catalog", catalog);
        yardsState = F(yards, "_state", state); yardsCatalog = F(yards, "_catalog", catalog);
        admiraltyState = F(admiralty, "_state", state); admiraltyCatalog = F(admiralty, "_catalog", catalog); alliedState = F(allied, "_state", state);
        arrivalSide = F(arrival, "SideId", text); arrivalClasses = F(arrival, "Classes", names); arrivalNavies = F(arrival, "Navies", names); recordClasses = F(record, "Classes", names);
        entryUnit = F(entry, "unit", text); entryAircraft = F(entry, "aircraft", flag); entryGround = F(entry, "ground", flag);
        entrySide = F(entry, "side", text); entryNation = F(entry, "nation", text); catalogue = F(definition, "catalogue", typeof(List<>).MakeGenericType(entry));
        askedUnit = F(asked, "Unit", text); askedAircraft = F(asked, "Aircraft", flag);
        resultAnswer = F(resultType, "Answer", answer); resultReply = F(resultType, "Reply", text); resultRefused = F(resultType, "Refused", text);
        specTonnes = F(spec, "DisplacementT", typeof(double)); specValue = F(spec, "Value", typeof(double)); specCapacity = F(spec, "AircraftCapacity", typeof(int));

        create = M(D("Sim.StateFactory"), "Create", state, definition, catalog, D("State.StartOptions"));
        write = M(save, "Write", text, state, header);
        read = M(save, "Read", state, text, definition, header.MakeByRefType(), text.MakeByRefType());
        sunk = M(D("Sim.HullNames"), "Sunk", typeof(void), state, text, hull);
        castMake = cast.GetMethods(Api.All).SingleOrDefault(m => m.Name == "Make" && m.ReturnType == force && m.GetParameters().Length == 3 && m.GetParameters()[0].ParameterType == arrival)
            ?? throw new MissingMethodException(cast.FullName, "Make");
        subsMake = M(subs, "Make", force, text, record, geo);
        order = yards.GetMethods(Api.All).SingleOrDefault(m => m.Name == "Order" && m.ReturnType == text && !m.IsStatic && m.GetParameters().Length > 0 && m.GetParameters()[0].ParameterType == entry)
            ?? throw new MissingMethodException(yards.FullName, "Order");
        ask = M(admiralty, "Ask", resultType, asked, flag);
        deliverShips = allied.GetMethods(Api.All).SingleOrDefault(m => m.Name == "DeliverShips" && m.ReturnType == flag && m.GetParameters().Length == 5)
            ?? throw new MissingMethodException(allied.FullName, "DeliverShips");
        shipOf = M(catalog, "Ship", spec, text); isSubmarine = M(catalog, "IsSubmarine", flag, text); displayName = M(catalog, "DisplayName", text, text);
        foreach (var m in new[] { create, write, read, sunk })
            if (!m.IsStatic) throw new MissingMethodException(m.DeclaringType.FullName, "static " + m.Name);
    }

    internal static void Hook()
    {
        Api.Postfix(create, typeof(WorldFixedFleet), nameof(AfterCreate), HarmonyId);
        Api.Postfix(write, typeof(WorldFixedFleet), nameof(AfterWrite), HarmonyId);
        Api.Postfix(read, typeof(WorldFixedFleet), nameof(AfterRead), HarmonyId);
        Api.Postfix(sunk, typeof(WorldFixedFleet), nameof(AfterSunk), HarmonyId);
        Api.Hooks(castMake, typeof(WorldFixedFleet), nameof(BeforeCastMake), null, HarmonyId);
        Api.Hooks(subsMake, typeof(WorldFixedFleet), nameof(BeforeSubsMake), null, HarmonyId);
        Api.Hooks(order, typeof(WorldFixedFleet), nameof(BeforeOrder), null, HarmonyId);
        Api.Hooks(ask, typeof(WorldFixedFleet), nameof(BeforeAsk), null, HarmonyId);
        Api.Hooks(deliverShips, typeof(WorldFixedFleet), nameof(BeforeDeliverShips), null, HarmonyId);
    }

    // ---- Which campaigns ---------------------------------------------------------

    private static bool IsWorld(object state)
    {
        if (state == null || definitionField == null) return false;
        string id = definitionField.GetValue(state) is object d ? definitionId.GetValue(d) as string : null;
        return GcoCampaigns.IsWorld(id) && id != GcoCampaigns.Tutorial;
    }

    internal static Fleet Of(object state)
    {
        if (stopped || state == null) return null;
        lock (fleets) return fleets.TryGetValue(state, out var f) ? f : null;
    }

    // For other features: does this campaign play with a fixed fleet?
    internal static bool On(object state) => Of(state) != null;

    private static void Keep(object state, Fleet fleet)
    {
        lock (fleets) { fleets.Remove(state); fleets.Add(state, fleet); }
    }

    // ---- Counting ------------------------------------------------------------------

    // The ships of one side on the map by class; convoys' own ships are DCM's traffic, not the fleet.
    internal static Dictionary<string, int> Afloat(object state, string side)
    {
        var afloat = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (object force in (IEnumerable)taskForces.GetValue(state))
        {
            if (forceSide.GetValue(force) as string != side || forceConvoy.GetValue(force) != null) continue;
            foreach (object hull in (IEnumerable)forceShips.GetValue(force))
                if (hullUnit.GetValue(hull) is string unit) afloat[unit] = (afloat.TryGetValue(unit, out int n) ? n : 0) + 1;
        }
        return afloat;
    }

    private static IEnumerable<string> EnemySides(object state)
    {
        string player = playerSide.GetValue(state) as string;
        return ((IEnumerable)taskForces.GetValue(state)).Cast<object>().Select(f => forceSide.GetValue(f) as string)
            .Where(s => s != null && s != player).Distinct().OrderBy(s => s, StringComparer.Ordinal).ToList();
    }

    // Takes in what is at sea: at the start, after a load, and when a country has joined the war.
    private static void Sight(object state, Fleet fleet)
    {
        foreach (string side in EnemySides(state)) fleet.Ledger.Sight(side, Afloat(state, side));
    }

    // ---- A new war, and saved games --------------------------------------------------

    internal static void AfterCreate(object __result)
    {
        if (stopped || !Chosen || __result == null) return;
        try
        {
            if (!IsWorld(__result)) return;
            var fleet = new Fleet(new FleetLedger { SmallCraftTonnes = SmallCraftTonnes });
            Sight(__result, fleet);
            Keep(__result, fleet);
            Api.Log("GCO fixed fleet: a new war with it; " + string.Join(", ", fleet.Ledger.Sides.Select(p => p.Key + " begins with " + p.Value.StartTotal + " ships")));
        }
        catch (Exception ex) { Stop(ex); }
    }

    internal static void AfterWrite(object __0, ref string __result)
    {
        if (stopped || __result == null) return;
        try
        {
            if (!(Of(__0) is Fleet fleet)) return;
            string kept;
            lock (fleet) kept = WorldSidesRules.Json(fleet.Ledger.Save());
            __result = Insert(__result, kept);
        }
        catch (Exception ex) { Stop(ex); }
    }

    // The member goes before MNO's other members at the end of the save, else before the last brace.
    internal static string Insert(string save, string ledger)
    {
        int at = -1;
        foreach (string later in Later)
        {
            int found = save.LastIndexOf(later, StringComparison.Ordinal);
            if (found >= 0 && (at < 0 || found < at)) at = found;
        }
        if (at < 0) at = save.LastIndexOf('}');
        return at < 0 ? save : save.Substring(0, at) + Key + ledger + save.Substring(at);
    }

    // The ledger's text in a save, or null: from its key to the brace that closes it.
    internal static string Member(string save) => Member(save, Key);
    internal static string Member(string save, string key)
    {
        int at = save == null ? -1 : save.LastIndexOf(key, StringComparison.Ordinal);
        if (at < 0) return null;
        int from = at + key.Length, depth = 0;
        bool quoted = false;
        for (int i = from; i < save.Length; i++)
        {
            char c = save[i];
            if (quoted) { if (c == '\\') i++; else if (c == '"') quoted = false; }
            else if (c == '"') quoted = true;
            else if (c == '{') depth++;
            else if (c == '}' && --depth == 0) return save.Substring(from, i - from + 1);
        }
        return null;
    }

    internal static void AfterRead(string __0, object __result)
    {
        if (stopped || __result == null) return;
        try
        {
            string kept = Member(__0);
            if (kept == null || !IsWorld(__result)) return; // begun without a fixed fleet: it stays so
            FleetLedger ledger;
            try { ledger = FleetLedger.Load((Dictionary<string, object>)StormSidecar.ParseJson(kept)); }
            catch (Exception ex) { Api.LogFailure("GCO fixed fleet of this save cannot be read; the war goes on with what is at sea now", ex); ledger = new FleetLedger { SmallCraftTonnes = SmallCraftTonnes }; }
            var fleet = new Fleet(ledger) { Told = true };
            Sight(__result, fleet);
            Keep(__result, fleet);
        }
        catch (Exception ex) { Stop(ex); }
    }

    // ---- The enemy -------------------------------------------------------------------

    // DCM has struck an enemy ship off for good (a battle's result, a port that fell).
    internal static void AfterSunk(object __0, string __1, object __2)
    {
        if (stopped || __2 == null || __1 == null) return;
        try
        {
            if (!(Of(__0) is Fleet fleet)) return;
            lock (fleet) fleet.Ledger.Lose(__1, hullUnit.GetValue(__2) as string, (int)hullId.GetValue(__2));
        }
        catch (Exception ex) { Stop(ex); }
    }

    // What may stand in for what: a ship of the same navy and the same kind. A navy's ships do not turn up in another's group.
    private static string KindOf(object state, object catalog, string side, string unit)
    {
        string navy = NavyOf(state, side, unit);
        if ((bool)isSubmarine.Invoke(catalog, new object[] { unit })) return navy + "|submarine";
        object spec = shipOf.Invoke(catalog, new object[] { unit });
        return navy + (spec != null && (int)specCapacity.GetValue(spec) >= 20 ? "|carrier" : "|surface");
    }

    // The navy a class sails for on this side: the campaign's own buy list says it. A class that is not on the list
    // (the game master draws from every ship the game has) goes by the start of its name, as most of the listed
    // classes with that start do: plan_ is China's, wp_ and rfn_ are Russia's.
    private static readonly ConditionalWeakTable<object, Dictionary<string, string>> navies = new ConditionalWeakTable<object, Dictionary<string, string>>();
    private static string Family(string unit) { int cut = unit.IndexOf('_'); return cut > 0 ? unit.Substring(0, cut) : unit; }
    internal static string NavyOf(object state, string side, string unit)
    {
        object definition = definitionField.GetValue(state);
        Dictionary<string, string> table;
        lock (navies)
            if (!navies.TryGetValue(definition, out table))
            {
                table = new Dictionary<string, string>(StringComparer.Ordinal);
                var families = new Dictionary<string, Dictionary<string, int>>(StringComparer.Ordinal);
                foreach (object e in (IEnumerable)catalogue.GetValue(definition))
                    if (!(bool)entryAircraft.GetValue(e) && !(bool)entryGround.GetValue(e) && entryUnit.GetValue(e) is string u && entryNation.GetValue(e) is string n)
                    {
                        string of = entrySide.GetValue(e) + "|", key = of + u, family = of + "*" + Family(u);
                        if (!table.ContainsKey(key)) table[key] = n;
                        if (!families.TryGetValue(family, out var count)) families[family] = count = new Dictionary<string, int>(StringComparer.Ordinal);
                        count[n] = (count.TryGetValue(n, out int c) ? c : 0) + 1;
                    }
                foreach (var f in families) table[f.Key] = f.Value.OrderByDescending(c => c.Value).ThenBy(c => c.Key, StringComparer.Ordinal).First().Key;
                navies.Add(definition, table);
            }
        string start = Family(unit);
        return table.TryGetValue(side + "|" + unit, out string navy) || table.TryGetValue(side + "|*" + start, out navy) ? navy : start;
    }

    private static double StrengthOf(object catalog, string unit) =>
        shipOf.Invoke(catalog, new object[] { unit }) is object spec ? (double)specValue.GetValue(spec) : 0;

    // The ships of a group about to be put on the map, from the reserve. Returns the ships it gets.
    private static List<string> FromReserve(object state, object catalog, string side, List<string> classes, List<string> navies)
    {
        if (!(Of(state) is Fleet fleet) || side == null || side == playerSide.GetValue(state) as string || classes == null) return classes;
        lock (fleet)
        {
            var given = fleet.Ledger.Draw(side, classes, Afloat(state, side), u => KindOf(state, catalog, side, u), u => StrengthOf(catalog, u));
            // A group sails at half its strength or more, else not at all: one corvette is no landing force.
            if (given.Count(g => g != null) * 2 < given.Count) for (int i = 0; i < given.Count; i++) given[i] = null;
            bool paired = navies != null && navies.Count == classes.Count;
            var keptNavies = new List<string>();
            var kept = new List<string>();
            for (int i = 0; i < given.Count; i++)
            {
                if (given[i] == null) { fleet.Refused++; continue; }
                if (given[i] == classes[i]) fleet.Drawn++; else fleet.Stood++;
                kept.Add(given[i]);
                if (paired) keptNavies.Add(navies[i]);
            }
            if (kept.Count != classes.Count || !kept.SequenceEqual(classes))
                Api.Log("GCO fixed fleet: " + side + " group of " + classes.Count + " asked (" + string.Join(", ", classes) + "), " + kept.Count + " in reserve (" + string.Join(", ", kept) + ")");
            classes.Clear(); classes.AddRange(kept);
            if (paired) { navies.Clear(); navies.AddRange(keptNavies); }
            return classes;
        }
    }

    // Prefix on Cast.Make(Arrival, Spot, string): a group DCM is about to put on the map.
    internal static void BeforeCastMake(object __instance, object __0)
    {
        if (stopped || __0 == null) return;
        try
        {
            FromReserve(castState.GetValue(__instance), castCatalog.GetValue(__instance), arrivalSide.GetValue(__0) as string,
                arrivalClasses.GetValue(__0) as List<string>, arrivalNavies.GetValue(__0) as List<string>);
        }
        catch (Exception ex) { Stop(ex); }
    }

    // Prefix on HiddenSubs.Make(side, record, at): a submarine DCM puts in a group's way.
    internal static void BeforeSubsMake(object __instance, string __0, object __1)
    {
        if (stopped || __1 == null) return;
        try { FromReserve(subsState.GetValue(__instance), subsCatalog.GetValue(__instance), __0, recordClasses.GetValue(__1) as List<string>, null); }
        catch (Exception ex) { Stop(ex); }
    }

    // ---- The player's side --------------------------------------------------------------

    // Why a ship is not built in this war, or null when she may be.
    private static string NotBuilt(object state, object catalog, string unit)
    {
        if (!(Of(state) is Fleet fleet) || unit == null || !(shipOf.Invoke(catalog, new object[] { unit }) is object spec)) return null;
        if (fleet.Ledger.MayBuild(FleetLedger.Build.Ship, (double)specTonnes.GetValue(spec))) return null;
        return Refusal(displayName.Invoke(catalog, new object[] { unit }) as string ?? unit, fleet.Ledger.SmallCraftTonnes);
    }

    internal static string Refusal(string name, int tonnes) =>
        name + " cannot be built in this war. This campaign is fought with a fixed fleet: the yards deliver aircraft, troops and craft under "
        + tonnes.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " t, and every larger ship is one you began with.";

    // Prefix on Shipyards.Order: DCM's own refusal text is what the Shipyard shows.
    internal static bool BeforeOrder(object __instance, object __0, ref string __result)
    {
        if (stopped || __0 == null) return true;
        try
        {
            if ((bool)entryAircraft.GetValue(__0) || (bool)entryGround.GetValue(__0)) return true;
            string why = NotBuilt(yardsState.GetValue(__instance), yardsCatalog.GetValue(__instance), entryUnit.GetValue(__0) as string);
            if (why == null) return true;
            __result = why;
            return false;
        }
        catch (Exception ex) { Stop(ex); return true; }
    }

    // Prefix on Admiralty.Ask: a Career's request for a ship.
    internal static bool BeforeAsk(object __instance, object __0, ref object __result)
    {
        if (stopped || __0 == null) return true;
        try
        {
            if ((bool)askedAircraft.GetValue(__0)) return true;
            string why = NotBuilt(admiraltyState.GetValue(__instance), admiraltyCatalog.GetValue(__instance), askedUnit.GetValue(__0) as string);
            if (why == null) return true;
            object refused = Activator.CreateInstance(resultType, true);
            resultAnswer.SetValue(refused, refusedAnswer); resultReply.SetValue(refused, why); resultRefused.SetValue(refused, why);
            __result = refused;
            return false;
        }
        catch (Exception ex) { Stop(ex); return true; }
    }

    // Prefix on AlliedWar.DeliverShips: the fleets beside the player's get no new ships either.
    internal static bool BeforeDeliverShips(object __instance, ref bool __result)
    {
        if (stopped) return true;
        try
        {
            if (!On(alliedState.GetValue(__instance))) return true;
            __result = false;
            return false;
        }
        catch (Exception ex) { Stop(ex); return true; }
    }

    // ---- What the player is told ---------------------------------------------------------

    // Lines for World Operations' overview; "#" starts a heading. The enemy's reserve is not told: that is for intelligence to find.
    internal static List<string> Report(object state, string side)
    {
        var lines = new List<string>();
        try
        {
            if (!(Of(state) is Fleet fleet)) return lines;
            lock (fleet)
            {
                lines.Add("#FIXED FLEET  |  NO NEW WARSHIPS IN THIS WAR");
                foreach (var p in fleet.Ledger.Sides)
                    if (p.Key != side && p.Value.StartTotal > 0)
                        lines.Add("The enemy (" + CampaignScore.Label(p.Key) + ") went to war with " + p.Value.StartTotal.ToString("N0") + " ships and submarines  |  " + p.Value.LostTotal.ToString("N0") + " lost for good");
                lines.Add("Every ship he sends out is one of those. A ship you sink does not come back, and a class he has run out of is replaced by an older or smaller one.");
                lines.Add("Your yards deliver aircraft, troops and craft under " + fleet.Ledger.SmallCraftTonnes.ToString("N0") + " t. Repairs, refits, weapons and fuel are as before.");
            }
        }
        catch (Exception ex) { Stop(ex); }
        return lines;
    }
}
