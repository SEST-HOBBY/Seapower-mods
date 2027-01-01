using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using AnchorChain;
using SeaPower;

namespace Sest.RuntimeFixes;

// Aircraft on their way home from a strike came into the next battle with new
// missiles (owner's play test, 1 Jan 2027: two MC-130J, "weapons expended" on
// the campaign map, had all four pallets of AGM-158C again).
//
// Dynamic Campaign Mod (DCM) counts a flight's rounds itself (Flight.Weapons)
// and takes what is fired off that count, in strikes and in battles. But the
// battle's file names only the loadout, which the game hangs up whole; for
// ships DCM writes what is left, for aircraft it does not. So a flight that had
// fired was armed again in every battle it was near, either side's, and what
// it fired there cost nobody anything.
//
// MissionWriter.WriteUnit: for an aircraft of a flight that is not full, the
// hardpoints get the game's own LoadedAmmunitions line, as its mission editor
// and its saves write it. Each aircraft gets DCM's own share of the flight's
// rounds (WeaponExchange.FlightShare). The guns, chaff and drop tanks stay. DCM
// counts what was fired from what came into the battle, so its result is right
// as it is. Rearming stays DCM's: on landing, with its turnaround time, from
// the base's stock.
//
// The rules are in FlightStoresRules.cs. For every DCM campaign; nothing is
// kept in a save. A fault leaves that battle's file as DCM wrote it.
internal static class FlightStores
{
    private const string HarmonyId = "io.github.sest-hobby.flight-stores";
    private const string Retained = "aircraft that have fired come into a battle with their whole loadout, as Dynamic Campaign Mod has it";

    private static MethodInfo writeUnit, find, aircraft, loadoutOf, resolve;
    private static PropertyInfo year;
    private static FieldInfo folder, unitFlight, unitIni, unitNation, unitLoadout, unitAirframe, weapons, airframes, unarmed, flightName, loadoutWeapons;
    private static Type catalog;
    private static bool bound, installed, stopped;

    // value(section, key) of a file, null when there is none. The tests,
    // without the game's file system, put their own readers here.
    internal static Func<string, Func<string, string, string>> OpenAircraft = unit => Reader(AircraftIni(unit));
    internal static Func<string, Func<string, string, string>> OpenAmmo = ammo => Reader(Utils.openIniFile("/ammunition", "/" + ammo + ".ini", logErrors: false));
    internal static Func<string, string, int, string> Dated = (unit, round, inYear) => (string)resolve.Invoke(null, new object[] { AircraftIni(unit), round, inYear });

    private static IniHandler AircraftIni(string unit) =>
        Utils.openIniFile("/" + ((string)folder.GetValue(find.Invoke(null, new object[] { unit })) ?? "aircraft"), "/" + unit + ".ini", logErrors: false);

    private static Func<string, string, string> Reader(IniHandler ini) =>
        ini == null ? null : (section, key) => ini.readValue(section, key, "", performLogging: false);

    internal static void Start(Assembly native) => DcmAttach.When(native, "weapons left aboard aircraft in battles", a => { if (Bind(a)) Install(); }, Stop);

    private static void Stop(Exception ex)
    {
        if (stopped) return;
        stopped = true;
        Api.LogFailure("weapons left aboard aircraft unavailable; " + Retained, ex);
    }

    private static FieldInfo F(Type t, string name, Type expected)
    {
        var f = t.GetField(name, Api.All);
        if (f == null || f.IsStatic || f.FieldType != expected) throw new MissingMemberException("captured " + t.Name + "." + name + " : " + expected.Name);
        return f;
    }

    internal static bool Bind(Assembly a)
    {
        if (DcmAttach.Refusal(a, "weapons left aboard aircraft in battles") is string refused)
        {
            Api.Log("weapons left aboard aircraft not installed: " + refused + "; " + Retained);
            return false;
        }
        Type D(string name) => Api.Type(a, "DynamicCampaignMod." + name);
        Type unit = D("Core.State.BattleUnit"), flight = D("Core.State.Flight"), airframe = D("Core.State.Airframe"), spec = D("Core.Data.AircraftSpec"),
            loadout = D("Core.Data.LoadoutSpec"), writer = D("Game.Battle.MissionWriter"), text = typeof(string), rounds = typeof(Dictionary<string, int>);
        catalog = D("Game.Units.UnitCatalog");
        // WriteUnit(ini, section, unit, player, select, center, stores, ...): the
        // seven that are read here, by place.
        writeUnit = writer.GetMethods(Api.All).SingleOrDefault(m => m.Name == "WriteUnit");
        var p = writeUnit?.GetParameters();
        if (p == null || !writeUnit.IsStatic || writeUnit.ReturnType != typeof(void) || p.Length < 7 || p[0].ParameterType != typeof(StringBuilder) || p[1].ParameterType != text ||
            p[2].ParameterType != unit || !p[6].ParameterType.IsAssignableFrom(catalog)) throw new MissingMethodException(writer.FullName, "WriteUnit as captured");
        find = catalog.GetMethod("Find", Api.All, null, new[] { text }, null);
        folder = find?.ReturnType.GetField("Item1");
        if (find == null || !find.IsStatic || folder?.FieldType != text) throw new MissingMethodException(catalog.FullName, "Find");
        aircraft = Api.Method(catalog, "Aircraft", spec, text);
        loadoutOf = Api.Method(spec, "Loadout", loadout, text);
        loadoutWeapons = F(loadout, "Weapons", rounds);
        year = catalog.GetProperty("WeaponsYear", Api.All);
        if (year?.PropertyType != typeof(int)) throw new MissingMemberException(catalog.FullName, "WeaponsYear");
        resolve = Api.Method(D("Game.Units.ShipStores"), "Resolve", text, typeof(IniHandler), text, typeof(int));
        unitFlight = F(unit, "Flight", flight); unitIni = F(unit, "UnitIni", text); unitNation = F(unit, "Nation", text); unitLoadout = F(unit, "LoadoutName", text); unitAirframe = F(unit, "Airframe", airframe);
        weapons = F(flight, "Weapons", rounds); airframes = F(flight, "Airframes", typeof(List<>).MakeGenericType(airframe)); unarmed = F(flight, "Unarmed", typeof(bool));
        flightName = F(flight, "Name", text);
        return bound = true;
    }

    internal static void Install()
    {
        if (!bound || installed || stopped) return;
        Api.Postfix(writeUnit, typeof(FlightStores), nameof(AfterWriteUnit), HarmonyId);
        installed = true;
        Api.Log("weapons left aboard aircraft installed: a flight that has fired comes into a battle with what it has left");
    }

    // Postfix on MissionWriter.WriteUnit, which has just ended the unit's own
    // section with an empty line, as it does before a ship's weapon sections.
    internal static void AfterWriteUnit(StringBuilder __0, string __1, object __2, object __6)
    {
        if (stopped || __2 == null) return;
        try
        {
            object flight = unitFlight.GetValue(__2);
            string unit = (string)unitIni.GetValue(__2), loadout = (string)unitLoadout.GetValue(__2);
            if (flight == null || !catalog.IsInstanceOfType(__6) || string.IsNullOrEmpty(unit) || string.IsNullOrEmpty(loadout)) return;
            var crew = (IList)airframes.GetValue(flight);
            int index = crew.IndexOf(unitAirframe.GetValue(__2));
            if (index < 0) return;
            var left = (Dictionary<string, int>)weapons.GetValue(flight);
            bool bare = (bool)unarmed.GetValue(flight);
            var full = (Dictionary<string, int>)loadoutWeapons.GetValue(loadoutOf.Invoke(aircraft.Invoke(__6, new object[] { unit }), new object[] { loadout }));
            if (FlightStoresRules.Full(full, left, bare, crew.Count)) return;
            // A later DCM that writes them itself.
            if (__0.ToString().Contains("[" + __1 + "_WeaponSystem")) return;
            var file = OpenAircraft(unit);
            if (file == null) return;
            int inYear = (int)year.GetValue(__6, null);
            var racks = FlightStoresRules.Racks(file, OpenAmmo, round => round.StartsWith("DateBased_", StringComparison.Ordinal) ? Dated(unit, round, inYear) : round, loadout, (string)unitNation.GetValue(__2));
            var lines = FlightStoresRules.Left(racks, full, left, bare, crew.Count, index);
            foreach (var line in lines)
                __0.AppendLine("[" + __1 + "_" + line.Key + "]").AppendLine("LoadedAmmunitions=" + line.Value).AppendLine();
            if (lines.Count > 0) Api.Log("weapons left aboard: " + flightName.GetValue(flight) + " aircraft " + (index + 1) + " (" + unit + ", " + loadout + ") comes into the battle with " + string.Join("|", lines.Select(l => l.Value)));
        }
        catch (Exception ex) { Stop(ex); }
    }
}
