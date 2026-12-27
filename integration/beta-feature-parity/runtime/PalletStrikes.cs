using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using AnchorChain;
using SeaPower;

namespace Sest.RuntimeFixes;

// Missiles dropped from a transport in a pallet box, in Dynamic Campaign Mod's
// strikes (owner's play test, 27 Dec 2026: a C-17A strike crossed the campaign
// map at 85 knots). The aircraft's loadout names the box, and DCM reads the
// box's file: 85 knots, which is how it sinks under its parachute, and warhead
// power 1, because the box has none. So DCM flew the strike at 85 knots and
// counted a box of sixteen missiles as one that does next to nothing.
//
// 1. UnitCatalog.Weapon: a box's facts get the speed, flight and seeker of the
//    round inside it, and the power of all its rounds together. Range, weight,
//    price and what it may attack stay the box's own. DCM's warnings, its AI's
//    choice of targets, its settled battles and strikes read these.
// 2. BaseStrikes.ShootersEngaged runs at the release point, after the losses to
//    the defences: the boxes left become the rounds they hold, so the salvo on
//    the map, its message, the defences' fire at it and the damage are those of
//    the real missiles.
// 3. BaseStrikes.FlySalvos: a box already on its way in an older save becomes
//    its rounds where it is, and flies on at their speed.
//
// PalletStrikesRules.cs tells a box by its file. A box DCM reads differently
// one day (another speed than its file's) is left to DCM. The battles the
// player fights are the game's and were right already. For every DCM campaign;
// any fault leaves DCM's own reading, with one log line.
internal static class PalletStrikes
{
    private const string HarmonyId = "io.github.sest-hobby.pallet-strikes";
    private const string Feature = "missiles dropped in pallets";
    private const string Retained = "Dynamic Campaign Mod counts a dropped pallet as one slow missile, as it does on its own";
    // Facts of the round the box takes over; one an older DCM lacks is left out.
    private static readonly string[] flown = { "SpeedKnots", "TerminalKnots", "AltitudeFt", "SeaSkimming", "Evasion", "SamDefence", "SelfJam", "AntiChaff", "AntiJam", "HomeOnJam",
        "SeekerOnNm", "SeekerNm", "SeekerReliability", "WarheadReliability", "GuidanceType", "VesselGuidanceType", "MidCourse" };

    private static readonly ConcurrentDictionary<string, PalletBox> boxes = new ConcurrentDictionary<string, PalletBox>(StringComparer.Ordinal);
    private static MethodInfo unitWeapon, weapon, shootersEngaged, flySalvos;
    private static FieldInfo knots, power, land, state, catalog, salvos, weapons, flightName, salvoName, salvoWeapon, salvoCount, salvoKnots;
    private static FieldInfo[] facts;
    private static bool bound, installed, stopped;

    // A key of an ammunition file. The tests, without the game's file system,
    // put their own reader here.
    internal static Func<string, Func<string, string, string>> Open = GameFile;

    private static Func<string, string, string> GameFile(string ammo)
    {
        IniHandler ini = Utils.openIniFile("/ammunition", "/" + ammo + ".ini", logErrors: false);
        if (ini == null) return null;
        return (section, key) => ini.readValue(section, key, "", performLogging: false);
    }

    internal static void Start(Assembly native) => DcmAttach.When(native, Feature, a => { if (Bind(a)) Install(); }, Stop);

    private static void Stop(Exception ex)
    {
        if (stopped) return;
        stopped = true;
        Api.LogFailure("pallet strikes unavailable; " + Retained, ex);
    }

    private static FieldInfo F(Type t, string name, Type expected)
    {
        var f = t.GetField(name, Api.All);
        if (f == null || f.IsStatic || f.FieldType != expected) throw new MissingMemberException("captured " + t.Name + "." + name + " : " + expected.Name);
        return f;
    }

    internal static bool Bind(Assembly a)
    {
        if (DcmAttach.Refusal(a, "missiles dropped in pallets") is string refused)
        {
            Api.Log("pallet strikes not installed: " + refused + "; " + Retained);
            return false;
        }
        Type D(string name) => Api.Type(a, "DynamicCampaignMod." + name);
        Type spec = D("Core.Data.WeaponSpec"), units = D("Core.Data.IUnitCatalog"), strikes = D("Core.Sim.BaseStrikes"), war = D("Core.State.CampaignState"),
            flight = D("Core.State.Flight"), salvo = D("Core.State.Salvo"), text = typeof(string);
        knots = F(spec, "SpeedKnots", typeof(double)); power = F(spec, "Power", typeof(double)); land = F(spec, "Land", typeof(bool));
        facts = flown.Select(n => spec.GetField(n, Api.All)).Where(f => f != null && !f.IsStatic).ToArray();
        unitWeapon = Api.Method(D("Game.Units.UnitCatalog"), "Weapon", spec, text);
        weapon = Api.Method(units, "Weapon", spec, text);
        state = F(strikes, "_state", war); catalog = F(strikes, "_catalog", units);
        shootersEngaged = Api.Method(strikes, "ShootersEngaged", text, flight, D("Core.Sim.BaseStrikes+StrikeAim"), D("Core.Geo.GeoPoint"));
        flySalvos = Api.Method(strikes, "FlySalvos", typeof(void), typeof(double));
        weapons = F(flight, "Weapons", typeof(Dictionary<string, int>)); flightName = F(flight, "Name", text);
        salvos = F(war, "Salvos", typeof(List<>).MakeGenericType(salvo));
        salvoName = F(salvo, "Name", text); salvoWeapon = F(salvo, "Weapon", text); salvoCount = F(salvo, "Count", typeof(int)); salvoKnots = F(salvo, "SpeedKnots", typeof(double));
        return bound = true;
    }

    internal static void Install()
    {
        if (!bound || installed || stopped) return;
        Api.Postfix(unitWeapon, typeof(PalletStrikes), nameof(AfterWeapon), HarmonyId);
        Api.Postfix(shootersEngaged, typeof(PalletStrikes), nameof(AfterEngaged), HarmonyId);
        Api.Hooks(flySalvos, typeof(PalletStrikes), nameof(BeforeFly), null, HarmonyId);
        installed = true;
        Api.Log("pallet strikes installed: missiles dropped in a pallet cross the campaign map at their own speed and each counts");
    }

    private static PalletBox Box(string ammo)
    {
        if (string.IsNullOrEmpty(ammo)) return null;
        if (boxes.TryGetValue(ammo, out PalletBox known)) return known;
        var file = Open(ammo);
        return boxes[ammo] = file == null ? null : PalletBox.Read(file);
    }

    // Postfix on UnitCatalog.Weapon(string). The spec is DCM's own, kept for
    // the session, so a box is changed once: after that its speed is no longer
    // the file's.
    internal static void AfterWeapon(object __instance, string __0, object __result)
    {
        if (stopped || __result == null) return;
        try
        {
            var box = Box(__0);
            if (box == null || (double)knots.GetValue(__result) != box.Knots || box.Round == __0) return;
            object round = unitWeapon.Invoke(__instance, new object[] { box.Round });
            double each = (double)power.GetValue(round);
            if (!box.Carries((double)knots.GetValue(round)) || each <= 0) return;
            power.SetValue(__result, box.Count * each);
            foreach (var f in facts) f.SetValue(__result, f.GetValue(round));
            Api.Log("pallet strikes: " + __0 + " counts as " + Rounds(box, 1, round) + ", warhead power " + box.Count * each);
        }
        catch (Exception ex) { Stop(ex); }
    }

    private static string Rounds(PalletBox box, int n, object round) => n * box.Count + " x " + box.Round + " at " + knots.GetValue(round) + " kn";

    // The box and its round when both strike land targets, as DCM's strikes on
    // bases, sites and railways ask; else false and the box stays a box.
    private static bool Opens(object strikes, string ammo, out PalletBox box, out object round)
    {
        round = null;
        box = Box(ammo);
        if (box == null) return false;
        object units = catalog.GetValue(strikes), whole = weapon.Invoke(units, new object[] { ammo });
        round = weapon.Invoke(units, new object[] { box.Round });
        return whole != null && round != null && (bool)land.GetValue(whole) && (bool)land.GetValue(round) && box.Carries((double)knots.GetValue(round));
    }

    // Postfix on BaseStrikes.ShootersEngaged(Flight, StrikeAim, GeoPoint),
    // which only ReleaseAt calls, just before it makes a salvo of each weapon.
    internal static void AfterEngaged(object __instance, object __0)
    {
        if (stopped || __0 == null) return;
        try
        {
            var load = (Dictionary<string, int>)weapons.GetValue(__0);
            foreach (var item in load.Where(w => w.Value > 0).ToList())
            {
                if (!Opens(__instance, item.Key, out var box, out object round)) continue;
                load.TryGetValue(box.Round, out int loose);
                load[box.Round] = loose + item.Value * box.Count;
                load[item.Key] = 0;
                Api.Log("pallet strikes: " + flightName.GetValue(__0) + " drops " + item.Value + " x " + item.Key + ": " + Rounds(box, item.Value, round));
            }
        }
        catch (Exception ex) { Stop(ex); }
    }

    // Prefix on BaseStrikes.FlySalvos(double).
    internal static void BeforeFly(object __instance)
    {
        if (stopped) return;
        try
        {
            foreach (object salvo in (IEnumerable)salvos.GetValue(state.GetValue(__instance)))
            {
                string ammo = (string)salvoWeapon.GetValue(salvo);
                if (!Opens(__instance, ammo, out var box, out object round)) continue;
                int n = (int)salvoCount.GetValue(salvo);
                salvoWeapon.SetValue(salvo, box.Round);
                salvoCount.SetValue(salvo, n * box.Count);
                salvoKnots.SetValue(salvo, knots.GetValue(round));
                Api.Log("pallet strikes: " + salvoName.GetValue(salvo) + "'s " + n + " x " + ammo + " already on the way fly on as " + Rounds(box, n, round));
            }
        }
        catch (Exception ex) { Stop(ex); }
    }
}
