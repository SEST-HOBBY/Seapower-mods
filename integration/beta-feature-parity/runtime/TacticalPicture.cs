using System;
using System.Collections.Generic;
using System.Linq;
using SeaPower;
using SeapowerUI;
using UnityEngine;

namespace Sest.RuntimeFixes;

// A shooter's answer for one weapon against one contact.
internal sealed class ReachRow
{
    internal ObjectBase Shooter;
    internal string AmmoId, Weapon = "", Issue = "";
    internal int Rounds;
    internal double RangeNm, Bearing, MaxNm, Flight = double.NaN;
    internal bool InRange;
    // For an aircraft that could fly nearer: how far the weapon carries before
    // land in the way is counted, its least range, and its time over that reach.
    internal double FlyNm, LeastNm, FlyFlight = double.NaN;
    internal bool CanFly, NoFuel;
    internal StrikeRules.Leg Way;
}

// Everything MNO's contacts window, strike planner and map tools read from the
// game. A contact is described by the player's plotting table (Vehicle): its
// reported class, side, place, course and height, with the same words as the
// game's own label on the map. What the unit really is stays unread, except
// that the names of its sensors and weapons are given once its reported class
// is the right one, which is what the encyclopedia would tell the player.
internal static class TacticalPicture
{
    private static readonly Dictionary<ObjectBase, double> held = new Dictionary<ObjectBase, double>();
    private static Taskforce heldFor;
    private static double nextHeld;

    internal static Taskforce Side => Globals._playerTaskforce;
    internal static bool Playing => Side?.PlottingTable?.LocalVehicles != null && Globals._mainGameViewModel != null;
    internal static bool Alive(ObjectBase o) => o != null && !o.IsDestroyed;
    internal static bool Ours(ObjectBase o) => Alive(o) && o._taskforce == Side;

    // Once a second: when each contact was last held by a sensor, on the
    // mission's clock (the table itself only says whether it is held now).
    internal static void Watch()
    {
        double t = GameTime.missionElapsedTime;
        if (!ReferenceEquals(heldFor, Side)) { held.Clear(); heldFor = Side; nextHeld = 0; }
        if (t < nextHeld && t > nextHeld - 5) return;
        nextHeld = t + 1;
        foreach (var p in Side.PlottingTable.LocalVehicles)
            if (p.Key != null && (p.Value.HasLiveTrack || !held.ContainsKey(p.Key))) held[p.Key] = t;
        if (held.Count > 2 * Side.PlottingTable.LocalVehicles.Count + 50)
            foreach (var gone in held.Keys.Where(k => k == null || !Side.PlottingTable.LocalVehicles.ContainsKey(k)).ToList()) held.Remove(gone);
    }

    internal static void Forget() { held.Clear(); heldFor = null; }

    internal static Vehicle Contact(ObjectBase o)
    {
        if (!Alive(o) || !Playing || Ours(o)) return null;
        return Side.PlottingTable.LocalVehicles.TryGetValue(o, out var v) && v.IsVisible() ? v : null;
    }

    internal static bool Kind(Vehicle v, out ContactKind kind)
    {
        switch (v.GetMapType())
        {
            case MapVisualType.Air: kind = ContactKind.Air; return true;
            case MapVisualType.Helicopter: kind = ContactKind.Helicopter; return true;
            case MapVisualType.Surface: kind = ContactKind.Surface; return true;
            case MapVisualType.Submarine: kind = ContactKind.Submarine; return true;
            case MapVisualType.Missile: kind = ContactKind.Missile; return true;
            case MapVisualType.Torpedo: kind = ContactKind.Torpedo; return true;
            case MapVisualType.ActiveSonobouy:
            case MapVisualType.PassiveSonobouy: kind = ContactKind.Buoy; return true;
            case MapVisualType.Invisible: kind = default; return false;
            default: kind = ContactKind.Land; return true;
        }
    }

    private static string ReportedClass(Vehicle v) => v.Class.HasValue ? v.Class.Value.Value : null;

    // Type and name as the game's map label gives them.
    private static void Names(Vehicle v, out string type, out string name)
    {
        type = ""; name = "";
        var o = v.Object;
        if (v.Identified.Value && v.UnitTaskforce.Value != null)
        {
            type = o.TypeAbbreviation ?? "";
            name = o.ClassNameShort ?? "";
            string reported = ReportedClass(v);
            var units = Singleton<UnitMetadataProvider>.Instance?.UnitData;
            if (reported != null && o._obp != null && units != null && units.TryGetValue((o._obp._objectIniFolder, reported), out var data) && data.Item2._variants.TryGetValue("Default", out var variant))
            {
                type = variant.TypeAbbr ?? type;
                name = variant.ClassName ?? name;
            }
        }
        if (v.HasReportedIdentity) name = o.DisplayNameShort ?? name;
        else if (!v.Identified.Value) name = v.IncomingSignalInfo() ?? "";
        name = name.Replace('\n', ' ').Trim();
    }

    internal static string Label(Vehicle v)
    {
        Names(v, out string type, out string name);
        return v.Id + (type.Length > 0 ? " " + type : "") + (name.Length > 0 ? " " + name : "");
    }

    // The reported class is the unit's own, so its fit is public knowledge.
    internal static bool ClassKnown(Vehicle v) =>
        v.Object._obp != null && v.Identified.Value && (v.HasReportedIdentity || ReportedClass(v) == v.Object._obp._objectIniName);

    internal static void Relative(GeoPosition from, GeoPosition to, out double bearing, out double nm, out double east, out double north)
    {
        var (heading, range) = from.HeadingRangeUnity(to);
        bearing = TacticalRules.Norm(heading);
        nm = range * TacticalRules.NmPerUnit;
        TacticalRules.Polar(bearing, nm, out east, out north);
    }

    internal static void Motion(Vector3 unity, out double vEast, out double vNorth)
    {
        vEast = unity.x * TacticalRules.KnotsPerUnit; vNorth = unity.z * TacticalRules.KnotsPerUnit;
    }

    internal static void OwnMotion(ObjectBase o, out double vEast, out double vNorth) =>
        TacticalRules.Polar(o.Heading.Value, o.getVelocityInKnots(), out vEast, out vNorth);

    // The unit bearings and ranges are taken from: the one selected if it is
    // the player's, else the last such, else his first.
    private static ObjectBase reference;
    internal static ObjectBase Reference()
    {
        var now = Singleton<RenderPosition>.InstanceExists() ? Singleton<RenderPosition>.Instance.getSelectedObject() : null;
        if (Ours(now) && now.isUnit()) return reference = now;
        if (Ours(reference)) return reference;
        foreach (var u in Side._taskforceUnits) if (Ours(u)) return reference = u;
        return reference = null;
    }

    internal static ContactRow Row(Vehicle v, ObjectBase from)
    {
        if (!Alive(v.Object) || v.Object._taskforce == Side || !v.IsVisible() || !Kind(v, out var kind)) return null;
        var r = new ContactRow { Key = v.Object, Track = v.Id, Kind = kind, Side = (ContactSide)(int)v.CurrentRelationship(), Live = v.HasLiveTrack };
        Names(v, out r.Type, out r.Name);
        r.Sensors = SensorSystem.MakeSourceDescription(v.DetectingSensors) ?? "";
        r.Age = r.Live ? 0 : held.TryGetValue(v.Object, out double at) ? Math.Max(0, GameTime.missionElapsedTime - at) : double.NaN;
        Motion(v.UnityVelocityVector, out double ve, out double vn);
        double kt = Math.Sqrt(ve * ve + vn * vn);
        if (kt >= 0.5) { r.Knots = kt; r.Course = TacticalRules.Bearing(ve, vn); }
        if (v.Altitude.HasValue && (kind == ContactKind.Air || kind == ContactKind.Helicopter || kind == ContactKind.Missile))
            r.Feet = v.Altitude.Value.Value.Estimate * TacticalRules.FeetPerUnit;
        if (from == null || !v.KnownUnityPosition.HasValue) return r;
        Relative(from._geoPosition, v.Position.Value, out r.Bearing, out r.Range, out r.East, out r.North);
        OwnMotion(from, out double oe, out double on);
        if (kt >= 0.5 && TacticalRules.Closest(r.East, r.North, ve - oe, vn - on, out double s, out double nm)) { r.ClosestSeconds = s; r.ClosestNm = nm; }
        return r;
    }

    internal static List<ContactRow> Rows(ObjectBase from)
    {
        var o = new List<ContactRow>();
        foreach (var p in Side.PlottingTable.LocalVehicles)
        {
            var r = Row(p.Value, from);
            if (r != null) o.Add(r);
        }
        return o;
    }

    // Names only, each once, in the unit's own order.
    internal static string SensorNames(ObjectBase o) => string.Join(", ", o._obp._sensorSystems.Select(s => s?.DisplayName?.Value).Where(n => !string.IsNullOrWhiteSpace(n)).Distinct());

    internal static string WeaponNames(ObjectBase o)
    {
        var names = new List<string>();
        foreach (var pair in o.AmmunitionNameToAmmunitionDictionary)
        {
            var ap = pair.Value?._ap;
            if (ap == null || ap._targetType == Ammunition.Target.UNKNOWN || !Weapon(ap)) continue;
            string n = ap._displayedName;
            if (!string.IsNullOrWhiteSpace(n) && !names.Contains(n)) names.Add(n);
        }
        return string.Join(", ", names);
    }

    internal static bool Weapon(AmmunitionParameters ap)
    {
        switch (ap._type)
        {
            case Ammunition.Type.Projectile: case Ammunition.Type.Missile: case Ammunition.Type.ASROC: case Ammunition.Type.RBU: case Ammunition.Type.MLRS:
            case Ammunition.Type.Torpedo: case Ammunition.Type.AerialRocket: return true;
            case Ammunition.Type.Bomb: return ap._subType != Ammunition.Type.Sonobuoy && ap._subType != Ammunition.Type.Fueltank;
            default: return false;
        }
    }

    internal static bool Armed(ObjectBase u) => Ours(u) && u.isUnit() && u._obp != null && u.AcceptsOrdersFromPlayer && u._obp._weaponSystems.Count > 0;

    // The player's units that could shoot at all: armed, his to command.
    internal static List<ObjectBase> Shooters()
    {
        var o = new List<ObjectBase>();
        foreach (var u in Side._taskforceUnits) if (Armed(u) && Placed(u)) o.Add(u);
        return o;
    }

    // An aircraft on deck or in a hangar has no shot.
    internal static bool Placed(ObjectBase u) => u is Aircraft a ? a._isInFlight : !(u is Helicopter h) || h._isInFlight;

    // Every weapon of one unit that fits the target, best first (in range,
    // then the longest reach). The game's own answers, as its attack menu asks.
    internal static List<ReachRow> Reach(ObjectBase shooter, Vehicle target)
    {
        var o = new List<ReachRow>();
        foreach (var pair in shooter.GetAllAvailableAmmoSorted())
        {
            if (pair.Value <= 0 || string.IsNullOrEmpty(pair.Key)) continue;
            var ammo = shooter.getAmmunitionByName(pair.Key);
            if (ammo?._ap == null || !Weapon(ammo._ap) || !shooter.DoesAmmoMatchTarget(pair.Key, target.Object, false)) continue;
            var r = Shot(shooter, target, pair.Key);
            if (r != null) o.Add(r);
        }
        return o.OrderByDescending(r => r.InRange).ThenByDescending(r => r.MaxNm).ToList();
    }

    // The game's own answer: no open guidance channel asked for, the first land
    // in the way ends it, exact flight. The public beta's method has one
    // argument more than the default version's (a trailing rangeOnly), so it is
    // called by what it has.
    private static System.Reflection.MethodInfo ranges;
    private static object[] rangeArguments;
    internal static void Bind()
    {
        var found = typeof(ObjectBase).GetMethods(Api.All).Where(m => m.Name == "GetMaxEngagementRanges").ToList();
        if (found.Count != 1) throw new MissingMethodException("ObjectBase.GetMaxEngagementRanges, " + found.Count + " found");
        var p = found[0].GetParameters();
        if (found[0].ReturnType != typeof(ObjectBase.EngagementRange) || p.Length < 5 || p[0].ParameterType != typeof(ObjectBase) || p[1].ParameterType != typeof(Ammunition) ||
            p[2].ParameterType != typeof(bool) || p[3].ParameterType != typeof(bool) || p[4].ParameterType != typeof(bool) || p.Skip(5).Any(x => !x.IsOptional))
            throw new MissingMethodException("ObjectBase.GetMaxEngagementRanges with the reviewed arguments");
        rangeArguments = new object[p.Length];
        rangeArguments[2] = false; rangeArguments[3] = true; rangeArguments[4] = true;
        for (int i = 5; i < p.Length; i++) rangeArguments[i] = p[i].ParameterType == typeof(bool) ? (object)false : null;
        ranges = found[0];
        route = typeof(ObjectBase).GetField("_userRoot", Api.All) ?? throw new MissingFieldException("ObjectBase", "_userRoot");
        refuelling = typeof(Aircraft).GetProperty("ActiveRefuelTask", Api.All);
    }

    private static ObjectBase.EngagementRange Ranges(ObjectBase shooter, ObjectBase target, Ammunition ammo)
    {
        rangeArguments[0] = target; rangeArguments[1] = ammo;
        try { return (ObjectBase.EngagementRange)ranges.Invoke(shooter, rangeArguments); }
        finally { rangeArguments[0] = rangeArguments[1] = null; }
    }

    internal static ReachRow Shot(ObjectBase shooter, Vehicle target, string ammoId)
    {
        var ammo = shooter.getAmmunitionByName(ammoId);
        if (ammo?._ap == null) return null;
        var ap = ammo._ap;
        var e = Ranges(shooter, target.Object, ammo);
        double max = Math.Min(e.KinematicRange, Math.Min(e.SensorRange, e.TerrainRange)) * TacticalRules.NmPerUnit;
        Relative(shooter._geoPosition, target.Position.Value, out double bearing, out double nm, out double east, out double north);
        var r = new ReachRow
        {
            Shooter = shooter, AmmoId = ammoId, Weapon = ap._displayedName ?? ammoId, Rounds = shooter.getAmmunitionAmountByName(ammoId),
            RangeNm = nm, Bearing = bearing, MaxNm = max, InRange = nm <= max && nm >= ap._launchRangesInUnity.x * TacticalRules.NmPerUnit
        };
        r.LeastNm = ap._launchRangesInUnity.x * TacticalRules.NmPerUnit;
        r.FlyNm = Math.Min(e.KinematicRange, e.SensorRange) * TacticalRules.NmPerUnit;
        double least = ap._maxVelocityInKnots > 0 ? r.FlyNm * StrikeRules.LaunchShare / ap._maxVelocityInKnots * 3600 : double.NaN;
        if (ap._type == Ammunition.Type.Bomb && shooter.IsAirUnit)
        {
            // It falls ahead at the aircraft's own speed.
            double kt = shooter.getVelocityInKnots();
            r.Flight = r.FlyFlight = kt > 1 ? e.KinematicRange * TacticalRules.NmPerUnit / kt * 3600 : double.NaN;
        }
        else if (ap._type == Ammunition.Type.Missile && e.TimeOfFlight > 0 && e.TimeOfFlight < 36000) { r.Flight = e.TimeOfFlight; r.FlyFlight = Math.Max(least, r.Flight * StrikeRules.LaunchShare); }
        else
        {
            Motion(target.UnityVelocityVector, out double ve, out double vn);
            r.Flight = TacticalRules.Intercept(east, north, ve, vn, ap._maxVelocityInKnots);
            r.FlyFlight = least;
        }
        if (!r.InRange && nm > r.LeastNm && Flyer(shooter))
        {
            Motion(target.UnityVelocityVector, out double te, out double tn);
            r.CanFly = StrikeRules.FlyIn(east, north, te, tn, r.FlyNm, r.LeastNm, shooter.getVelocityInKnots(), shooter.Heading.Value, out r.Way) && !double.IsNaN(r.FlyFlight);
            if (r.CanFly && !shooter._unlimitedFuel && !StrikeRules.FuelLasts(r.Way.Nm, FuelNm(shooter))) { r.CanFly = false; r.NoFuel = true; }
        }
        if (nm < ap._launchRangesInUnity.x * TacticalRules.NmPerUnit) r.Issue = "too close";
        else if (!r.InRange) r.Issue = e.TerrainRange < e.KinematicRange && nm > e.TerrainRange * TacticalRules.NmPerUnit ? "behind land"
            : nm <= e.KinematicRange * TacticalRules.NmPerUnit ? "no guidance there" : TacticalRules.Range(nm - max) + " nm short";
        return r;
    }

    // An aircraft the player can send somewhere now: flying, not landing, not taking fuel.
    internal static bool Flyer(ObjectBase u) => u.IsAirUnit && Placed(u) && !u.isLanding && u.HasControl && Routes(u) && !Refuelling(u);
    private static bool Refuelling(ObjectBase u) => u is Aircraft && (refuelling != null ? refuelling.GetValue(u, null) != null : u.CurrentOrder.Value?.OrderType == SeaPower.Order.Type.Refuel);

    // It has the game's list of waypoints. Read by name: its type needs an
    // assembly (ParadoxNotion) that the plugin is not built against.
    private static System.Reflection.FieldInfo route;
    private static System.Reflection.PropertyInfo refuelling;       // the public beta's; null on the default version
    internal static bool Routes(ObjectBase u) => route.GetValue(u) != null;

    private static double FuelNm(ObjectBase u) => (u is Aircraft a ? a.ActualRangeInKm.Value : u is Helicopter h ? h.ActualRangeInKm.Value : 0) / 1.852;

    internal static ObjectBase SelectedOwn()
    {
        var o = Singleton<RenderPosition>.InstanceExists() ? Singleton<RenderPosition>.Instance.getSelectedObject() : null;
        return Ours(o) && o.isUnit() ? o : null;
    }

    internal static void Motion(Vehicle v, out double nm, out double knots)
    {
        Motion(v.UnityVelocityVector, out double ve, out double vn);
        knots = Math.Sqrt(ve * ve + vn * vn);
        nm = double.NaN;
        var from = Reference();
        if (from != null && v.KnownUnityPosition.HasValue) Relative(from._geoPosition, v.Position.Value, out _, out nm, out _, out _);
    }

    // The contact the player has selected on the game's map, if any.
    internal static ObjectBase SelectedContact()
    {
        var picked = Globals._mainGameViewModel?.Map?.SelectedObject?.Value;
        var o = picked is Vehicle v ? v.Object : picked as ObjectBase;
        return Contact(o) != null ? o : null;
    }
}
