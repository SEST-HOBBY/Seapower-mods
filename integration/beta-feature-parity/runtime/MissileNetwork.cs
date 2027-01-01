using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using SeaPower;
using UnityEngine;

namespace Sest.RuntimeFixes;

// MNO's modern network (owner, 19 Dec 2026: "MNO's own modern network"; 27 Dec:
// "so ships and aircraft share what they detect (if valuable and doable)").
//
// Ships and aircraft share what they detect in the game itself: every unit's
// contacts go into its side's picture once a second, on both game versions. What
// does not use that picture is a missile in flight. It reckons on from where the
// target was at launch, or is told by its own launcher's radar only, and once
// that turns away it reckons on from there. After 20 minutes a ship that turned
// is outside what the seeker sees.
//
// With NetworkGuidance=1 a modern missile that really has such a link
// (MissileNetworkRules.Families) is told where its target is every 2 seconds:
//  - by its launcher first, as in the game; the network takes over once that
//    link is gone;
//  - while a ship, aircraft or ground unit of its side that is on the network
//    has the target live on radar, by eye or on camera (not by a radar's
//    emissions or by sound alone, which give no place);
//  - while the missile has one of those in radio line of sight. Low over the sea
//    that is about 15 nm from a ship and some 200 nm from an aircraft at 30,000
//    ft. A few talk by satellite and need none.
// If the aircraft goes down or the contact is lost, the missile reckons on from
// the last update, as in the game. Its own seeker, jamming, decoys and hits stay
// the game's. The same holds for every side.
//
// Other authors' guidance goes first. A missile with a link of its author's own
// kind, such as Euromod's SATCOM (Tomahawk Block IV and V, LRASM C-3 and others),
// is left alone. While another mod reckons for itself where missiles in flight
// have their target (Euromod's Extended Guidance), this whole feature is off.
//
// No hook in the missile's own code: a look every 2 seconds of game time writes
// the three values the game's own link writes. Nothing else goes into a save.
// The time it takes goes into the log once a minute.
internal static class MissileNetwork
{
    internal const string HarmonyId = "io.github.sest-hobby.missile-network";
    private const string Retained = "missiles in flight are guided as the game has it";
    private const double ReportSeconds = 60;

    // One side's units on the network, gathered once a look.
    private sealed class Side
    {
        internal readonly List<ObjectBase> Units = new List<ObjectBase>();
        internal readonly List<MissileNetworkRules.Node> Net = new List<MissileNetworkRules.Node>();
        internal readonly Dictionary<ObjectBase, bool> Held = new Dictionary<ObjectBase, bool>();
        internal void Clear() { Units.Clear(); Net.Clear(); Held.Clear(); }
    }

    // The sides of the look at hand, and their lists kept for the next one.
    private static readonly Dictionary<Taskforce, Side> sides = new Dictionary<Taskforce, Side>();
    private static readonly Stack<Side> spare = new Stack<Side>();
    private static readonly Dictionary<string, MissileNetworkRules.Family> families = new Dictionary<string, MissileNetworkRules.Family>(StringComparer.OrdinalIgnoreCase);
    private static bool stopped, gathered, alone;
    private static MethodBase reckoning;
    private static double lastSeen, due;

    // For the log.
    private static readonly HashSet<int> told = new HashSet<int>(), untold = new HashSet<int>();
    private static readonly HashSet<string> named = new HashSet<string>(), left = new HashSet<string>();
    private static long windowStart, ticks, worst;
    private static int looks, updates, mostMissiles;
    private static float largest;

    internal static void Start(Assembly native, bool on)
    {
        if (!on)
        {
            Api.Log("network guidance off (NetworkGuidance=0): " + Retained);
            return;
        }
        try
        {
            string missing = Missing(native);
            if (missing != null) throw new MissingMemberException(missing);
            reckoning = Api.Method(Api.Type(native, "SeaPower.Missile"), "CalcEstimatedTargetPosition", typeof(void));
            Api.Postfix(Api.Method(Api.Type(native, "SeaPower.GameMain"), "Update", typeof(void)), typeof(MissileNetwork), nameof(AfterUpdate), HarmonyId);
            Api.Log("network guidance installed: missiles with a link in flight follow their side's live contacts (" + MissileNetworkRules.Families.Length + " weapon families)");
        }
        catch (Exception ex)
        {
            stopped = true;
            Api.LogFailure("network guidance not installed, " + Retained, ex);
        }
    }

    // Everything of the game this file uses, so a game version without one of
    // them is told apart at start and not in a battle.
    internal static string Missing(Assembly game)
    {
        Type T(string name) => game.GetType("SeaPower." + name, false);
        Type weapon = T("WeaponBase"), missile = T("Missile"), unit = T("ObjectBase"), seeker = T("SeekerBase"), rounds = T("AmmunitionParameters"), vehicle = T("Vehicle"), table = T("PlottingTable");
        foreach (var (type, member) in new[]
        {
            (weapon, "_ap"), (weapon, "_seeker"), (weapon, "_flightStage"), (weapon, "_lostGuidanceTime"), (weapon, "_requiresExternalGuidance"), (weapon, "InitialTargetGeoPosition"),
            (weapon, "CurrentIntendedTargetObject"), (weapon, "CurrentStrongestTargetEcho"), (weapon, "ConnectionLost"), (weapon, "ConnectionLostForever"),
            (missile, "_lastKnownTargetVelocity"), (missile, "_wasInMissileGroup"), (missile, "GroupWingman"),
            (unit, "_taskforce"), (unit, "_type"), (unit, "_geoPosition"), (unit, "UnityVelocityVector"), (unit, "PlottingTable"), (unit, "IsDestroyed"), (unit, "IsAirUnit"), (unit, "UniqueID"), (unit, "isSubmerged"),
            (seeker, "_guidanceType"), (seeker, "_lockedOnTarget"), (seeker, "_lockedOnCountermeasure"), (seeker, "isActive"),
            (rounds, "_ammunitionFileName"), (rounds, "_midCourseCorrection"), (rounds, "CanFinishOnOwnSeeker"), (missile, "CalcEstimatedTargetPosition"),
            (vehicle, "HasLiveTrack"), (vehicle, "DetectingSensors"), (table, "LocalVehicles"),
            (T("ReactionTime"), "DatalinkTier"), (T("ReactionTime"), "IsDatalinkSource"), (T("ObjectsManager"), "_listOfAllWeapons"), (T("ObjectsManager"), "_listOfAllUnits"),
            (T("GameTime"), "missionElapsedTime"), (T("SensorEcho"), "_objectBase"), (T("GeoPosition"), "ToUnity")
        })
        {
            if (type == null) return "the type that holds " + member;
            if (type.GetMember(member, Api.All | BindingFlags.FlattenHierarchy).Length == 0) return type.Name + "." + member;
        }
        return null;
    }

    // Postfix on GameMain.Update, after the game has looked at each launcher's link.
    internal static void AfterUpdate()
    {
        if (stopped) return;
        try { Frame(); }
        catch (Exception ex)
        {
            stopped = true;
            Api.LogFailure("network guidance stopped, " + Retained, ex);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Frame()
    {
        double now = GameTime.missionElapsedTime;
        // Another battle, or a save loaded.
        if (now < lastSeen) { due = 0; alone = false; }
        lastSeen = now;
        if (now < due) return;
        due = now + MissileNetworkRules.Every;
        if (!Singleton<ObjectsManager>.InstanceExists()) return;
        long started = Stopwatch.GetTimestamp();
        int missiles = Look(now);
        if (missiles == 0) return;
        long took = Stopwatch.GetTimestamp() - started;
        looks++; ticks += took; worst = Math.Max(worst, took); mostMissiles = Math.Max(mostMissiles, missiles);
        Report();
    }

    // Returns how many missiles with a link are in flight.
    private static int Look(double now)
    {
        gathered = false;
        int missiles = 0;
        var weapons = Singleton<ObjectsManager>.Instance._listOfAllWeapons;
        for (int i = 0; i < weapons.Count; i++)
        {
            if (!(weapons[i] is Missile missile) || missile == null || missile.IsDestroyed || missile._ap == null || missile._seeker == null) continue;
            var family = FamilyOf(missile._ap._ammunitionFileName);
            if (family == null) continue;
            if (MissileNetworkRules.AuthorsOwnLink(missile._ap._midCourseCorrection.Index))
            {
                if (left.Add(missile._ap._ammunitionFileName)) Api.Log("network guidance: " + missile._ap._ammunitionFileName + " has a link of its author's own (" + missile._ap._midCourseCorrection + ") and is left to it");
                continue;
            }
            if (!Alone()) return 0;
            missiles++;
            if (!Wants(missile, out ObjectBase target)) continue;
            if (!gathered) Gather();
            if (missile._taskforce == null || !sides.TryGetValue(missile._taskforce, out Side side) || !Holds(side, target) || !(family.Satellite && WorldSpace.Link(missile._taskforce) || Hears(side, missile)))
            {
                untold.Add(missile.UniqueID);
                continue;
            }
            Tell(missile, target, now, family);
        }
        // Nothing of a battle is held on to beyond the look.
        foreach (var side in sides.Values) { side.Clear(); spare.Push(side); }
        sides.Clear();
        return missiles;
    }

    // Whether no other mod guides missiles in flight. Asked with the first such
    // missile of a battle, when every mod has long started.
    private static bool Alone()
    {
        if (alone) return true;
        string other = MissileNetworkRules.OtherGuidance(Harmony.GetPatchInfo(reckoning)?.Owners);
        if (other != null)
        {
            stopped = true;
            Api.Log("network guidance off: another mod guides missiles in flight (" + other + "), and they are left to it");
            return false;
        }
        return alone = true;
    }

    private static MissileNetworkRules.Family FamilyOf(string id)
    {
        if (id == null) return null;
        if (!families.TryGetValue(id, out var family)) families.Add(id, family = MissileNetworkRules.Of(id));
        return family;
    }

    private static bool Wants(Missile missile, out ObjectBase target)
    {
        target = null;
        var stage = missile._flightStage;
        // From level flight to the last approach, where the game's own link runs.
        if (stage < WeaponBase.FlightStage.MaintainHeight || stage > WeaponBase.FlightStage.TerminalApproach || missile.GroupWingman.Value || missile._lostGuidanceTime < 0) return false;
        var seeker = missile._seeker;
        var kind = seeker._guidanceType;
        if (kind != AmmunitionParameters.GuidanceType.ActiveRadarHoming && kind != AmmunitionParameters.GuidanceType.IRHoming) return false;
        // Its own seeker has something: that goes first.
        if (seeker.isActive() && (seeker._lockedOnTarget != null || seeker._lockedOnCountermeasure != null || missile.CurrentStrongestTargetEcho?._objectBase != null)) return false;
        var link = missile._ap._midCourseCorrection;
        if (link.IsWireGuided) return false;
        if (MissileNetworkRules.LauncherHasIt(link.AllowsLauncherGuidance && missile._requiresExternalGuidance && !missile._wasInMissileGroup,
            missile.ConnectionLost.Value, missile.ConnectionLostForever.Value, missile._ap.CanFinishOnOwnSeeker(kind))) return false;
        var aim = missile.CurrentIntendedTargetObject;
        if (aim == null || aim.IsDestroyed || aim._taskforce == missile._taskforce) return false;
        switch (aim._type)
        {
            case ObjectBase.ObjectType.Vessel:
            case ObjectBase.ObjectType.Aircraft:
            case ObjectBase.ObjectType.Helicopter:
                break;
            case ObjectBase.ObjectType.Submarine:
                if (aim.isSubmerged()) return false;
                break;
            default:
                return false;
        }
        target = aim;
        return true;
    }

    // The units on the network, by side.
    private static void Gather()
    {
        gathered = true;
        var units = Singleton<ObjectsManager>.Instance._listOfAllUnits;
        for (int i = 0; i < units.Count; i++)
        {
            ObjectBase unit = units[i];
            if (unit == null || unit.IsDestroyed || unit._taskforce == null || unit.PlottingTable == null) continue;
            if (ReactionTime.DatalinkTier(unit) < MissileNetworkRules.Tier || !ReactionTime.IsDatalinkSource(unit) || unit.isSubmerged()) continue;
            if (!sides.TryGetValue(unit._taskforce, out Side side)) sides.Add(unit._taskforce, side = spare.Count > 0 ? spare.Pop() : new Side());
            Vector3 at = unit.transform.position;
            double feet = at.y * MissileNetworkRules.FeetInUnit;
            side.Units.Add(unit);
            side.Net.Add(new MissileNetworkRules.Node { X = at.x, Z = at.z, Sight = MissileNetworkRules.Sight(unit.IsAirUnit ? feet : Math.Max(0, feet) + MissileNetworkRules.MastFeet) });
        }
    }

    private const SensorSystem.SensorTypeSet Places = SensorSystem.SensorTypeSet.Visual | SensorSystem.SensorTypeSet.TVSeeker | SensorSystem.SensorTypeSet.SearchRadar
        | SensorSystem.SensorTypeSet.FCR | SensorSystem.SensorTypeSet.ARS;

    private static bool Holds(Side side, ObjectBase target)
    {
        if (side.Held.TryGetValue(target, out bool held)) return held;
        for (int i = 0; i < side.Units.Count && !held; i++)
            held = side.Units[i].PlottingTable.LocalVehicles.TryGetValue(target, out Vehicle contact) && contact != null && (contact.DetectingSensors & Places) != 0 && contact.HasLiveTrack;
        side.Held.Add(target, held);
        return held;
    }

    private static bool Hears(Side side, Missile missile)
    {
        Vector3 at = missile.transform.position;
        return MissileNetworkRules.Hears(side.Net, at.x, at.z, MissileNetworkRules.Sight(at.y * MissileNetworkRules.FeetInUnit));
    }

    // What the game's own link writes, a moment old.
    private static void Tell(Missile missile, ObjectBase target, double now, MissileNetworkRules.Family family)
    {
        Vector3 reckoned = missile.InitialTargetGeoPosition.ToUnity() + missile._lastKnownTargetVelocity * (float)(now - missile._lostGuidanceTime), at = target._geoPosition.ToUnity();
        float off = new Vector2(at.x - reckoned.x, at.z - reckoned.z).magnitude / MissileNetworkRules.UnitsInNm;
        missile.InitialTargetGeoPosition = target._geoPosition;
        missile._lastKnownTargetVelocity = target.UnityVelocityVector;
        missile._lostGuidanceTime = now - MissileNetworkRules.Age;
        updates++;
        largest = Math.Max(largest, off);
        told.Add(missile.UniqueID);
        if (named.Add(family.Name)) Api.Log("network guidance: first update in flight for a " + family.Name + " (" + missile._ap._ammunitionFileName + ")");
    }

    private static void Report()
    {
        long at = Stopwatch.GetTimestamp();
        if (windowStart == 0) windowStart = at;
        if (at - windowStart < ReportSeconds * Stopwatch.Frequency) return;
        untold.ExceptWith(told);
        Api.Log(string.Format(CultureInfo.InvariantCulture,
            "network guidance: up to {0} missiles with a link in flight at once; {1} updated {2} times, largest correction {3:0.0} nm; {4} got none (no live contact, or nobody in radio range); {5} looks took {6:0.0} ms, the longest {7:0.00} ms",
            mostMissiles, told.Count, updates, largest, untold.Count, looks, ticks * 1000.0 / Stopwatch.Frequency, worst * 1000.0 / Stopwatch.Frequency));
        windowStart = at;
        ticks = worst = 0; looks = updates = mostMissiles = 0; largest = 0;
        told.Clear(); untold.Clear();
    }
}
