using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using SeaPower;
using UnityEngine;

namespace Sest.RuntimeFixes;

// A strike's missiles on the campaign map fly through a battle fought where
// they pass (owner, 1 Jan 2027: "loaded to a GCO battle, there's no missiles
// simulated from a strike that may be happening at the exact same location";
// his 24 JASSM-ER for Ningbo were 110 nm from it when a battle began 59 nm
// from it, and crossed that sea unseen).
//
// Dynamic Campaign Mod builds a battle from ships, aircraft and bases. The
// missiles of a strike (CampaignState.Salvos) are never in it: they wait on the
// campaign map and are settled by its dice on arrival (BaseStrikes.Arrive).
// Here, in a battle the player fights:
//   - A strike of either side whose line to its target comes within
//     BattleSalvosNm of the battle's centre is put into the battle as the
//     game's own missiles, at the place and minute the campaign has them, by
//     the call the game's developer console uses to place a weapon in flight.
//     They fly, are seen, shot at and hit as any missile.
//   - One missile in the battle is one missile of the strike. At most
//     BattleSalvosMax are put in; the rest of a strike stays on the campaign
//     map and is settled there as before.
//   - When DCM takes the battle's result in, the strike on the campaign map
//     is cut by what the battle did to it (BattleSalvoRules.Spent): missiles
//     lost on the way are gone; if their target stood in the battle, all that
//     entered are spent, for they struck it there and DCM books what they
//     destroyed with the battle. What is left flies on and arrives by DCM's
//     own rules, so nothing is struck twice and nothing is lost unfought.
//   - The rounds were counted out of stock when the strike was launched, and
//     nothing in the battle fires them again: they have no launcher here, and
//     the side's count of weapons launched in the battle leaves them out.
//
// Nuclear and lofted ballistic missiles, and a pallet not yet opened, are left to the campaign. A battle
// settled without the player is untouched. Nothing is added to a save; where a
// missile was at a minute of the battle follows from its line, so a battle
// loaded again gets them back in place. Every member of DCM is checked first;
// on a fault the strike stays on the campaign map as DCM has it, with one log
// line. BattleSalvos=0 in sest_runtime.ini leaves all of it out.
internal static class BattleSalvos
{
    private const string HarmonyId = "io.github.sest-hobby.battle-salvos";
    private const string Feature = "campaign missiles in battles";
    private const string Retained = "a strike's missiles stay on the campaign map during a battle, as Dynamic Campaign Mod has it";
    private const double LookSeconds = 0.25;
    private const int PerLook = 6;
    private const float UnityPerFoot = 0.00453571f, UnityPerKnot = 0.0076554087f; // the game's own factors (DM.cs, SceneCreator.cs)

    internal static double RadiusNm = 120;
    internal static int Limit = 36;

    internal sealed class Shot
    {
        internal double RightNm, BackNm, FateHours = -1, LastLat, LastLon;
        internal BattleSalvoRules.Fate Fate;
        internal bool Entered;
        internal object Missile; // WeaponBase
        internal int Uid;
    }

    internal sealed class Strike
    {
        internal object Salvo;
        internal string Weapon, WeaponName, Name, Side, Nation, Target, BaseId;
        internal BattleSalvoRules.Line Line;
        internal double EntryHours, AltitudeFt;
        internal int Count;
        internal bool Ours, Allied, TargetInBattle, Resolved, Left, Told;
        internal readonly List<Shot> Shots = new List<Shot>();
        internal readonly List<double[]> TargetSpots = new List<double[]>();
        internal List<object> Targets;
    }

    internal sealed class Battle
    {
        internal string Key;
        internal object Plan;
        internal double Hours = -1;
        internal readonly List<Strike> Strikes = new List<Strike>();
    }

    private static PropertyInfo sessionPlan, sessionSim;
    private static FieldInfo sessionStart, simState, simCatalog, planEngagement, planUnits, engagementId, engagementPoint, ourSide, theirSide,
        unitSide, unitKind, unitPosition, unitBase, salvos, now, salvoWeapon, salvoCount, salvoBase, salvoOwn, moverName, moverSide, moverNation, moverPosition, moverRoute,
        routePoint, lat, lon, specAltitude, baseName;
    private static MethodInfo leave, speed, weaponOf, ammoName, baseOf, tell;
    private static object land, field, air, notice;
    private static bool bound, installed, stopped, sceneChanged, watching;
    private static Battle battle;
    private static double nextLook;
    private static double Clock => (double)Stopwatch.GetTimestamp() / Stopwatch.Frequency;

    internal static void Start(Assembly native)
    {
        Native = native;
        DcmAttach.When(native, Feature, a => { if (Bind(a)) Install(); }, Stop);
    }

    private static Assembly Native;

    private static void Stop(Exception ex)
    {
        battle = null;
        if (stopped) return;
        stopped = true;
        Api.LogFailure("campaign missiles in battles unavailable; " + Retained, ex);
    }

    private static FieldInfo F(Type t, string name, Type expected = null)
    {
        FieldInfo f = null;
        for (Type at = t; at != null && f == null; at = at.BaseType) f = at.GetField(name, Api.All | BindingFlags.DeclaredOnly);
        if (f == null || expected != null && f.FieldType != expected) throw new MissingMemberException("captured " + t.Name + "." + name + (expected == null ? "" : " : " + expected.Name));
        return f;
    }

    private static PropertyInfo P(Type t, string name, Type expected)
    {
        var p = t.GetProperty(name, Api.All);
        if (p == null || p.PropertyType != expected) throw new MissingMemberException("captured " + t.Name + "." + name + " : " + expected.Name);
        return p;
    }

    internal static bool Bind(Assembly a)
    {
        if (DcmAttach.Refusal(a, "campaign missiles in battles") is string refused)
        {
            Api.Log("campaign missiles in battles not installed: " + refused + "; " + Retained);
            return false;
        }
        Type D(string n) => Api.Type(a, "DynamicCampaignMod." + n);
        Type session = D("Game.Battle.BattleSession"), campaign = D("Game.Session.CampaignSession"), sim = D("Core.Sim.CampaignSim"), war = D("Core.State.CampaignState"),
            plan = D("Core.State.BattlePlan"), engagement = D("Core.State.Engagement"), unit = D("Core.State.BattleUnit"), kind = D("Core.State.BattleUnitKind"),
            salvo = D("Core.State.Salvo"), mover = D("Core.State.Mover"), leg = D("Core.State.RoutePoint"), at = D("Core.Geo.GeoPoint"), exit = D("Core.Sim.BattleExit"),
            catalog = D("Core.Data.IUnitCatalog"), spec = D("Core.Data.WeaponSpec"), definition = D("Core.Data.BaseDefinition"),
            messageKind = D("Core.State.MessageKind"), level = D("Core.State.MessageLevel");
        sessionPlan = P(session, "Plan", plan);
        sessionStart = session.GetField("_startTime", Api.All);
        if (sessionStart == null || !sessionStart.IsStatic || sessionStart.FieldType != typeof(float)) throw new MissingMemberException("captured BattleSession._startTime : Single");
        sessionSim = P(campaign, "Sim", sim);
        simState = F(sim, "State", war); simCatalog = F(sim, "Catalog", catalog);
        planEngagement = F(plan, "Engagement", engagement); planUnits = F(plan, "Units", typeof(List<>).MakeGenericType(unit));
        engagementId = F(engagement, "Id", typeof(int)); engagementPoint = F(engagement, "Point", at);
        ourSide = F(engagement, "PlayerSideId", typeof(string)); theirSide = F(engagement, "EnemySideId", typeof(string));
        unitSide = F(unit, "SideId", typeof(string)); unitKind = F(unit, "Kind", kind); unitPosition = F(unit, "Position", at); unitBase = F(unit, "BaseId", typeof(string));
        salvos = F(war, "Salvos", typeof(List<>).MakeGenericType(salvo)); now = F(war, "Now", typeof(DateTime));
        salvoWeapon = F(salvo, "Weapon", typeof(string)); salvoCount = F(salvo, "Count", typeof(int)); salvoBase = F(salvo, "BaseId", typeof(string)); salvoOwn = F(salvo, "ByHisCommand", typeof(bool));
        moverName = F(mover, "Name", typeof(string)); moverSide = F(mover, "SideId", typeof(string)); moverNation = F(mover, "Nation", typeof(string));
        moverPosition = F(mover, "Position", at); moverRoute = F(mover, "Route", typeof(List<>).MakeGenericType(leg));
        routePoint = F(leg, "Point", at); lat = F(at, "Lat", typeof(double)); lon = F(at, "Lon", typeof(double));
        specAltitude = F(spec, "AltitudeFt", typeof(double)); baseName = F(definition, "name", typeof(string));
        Type readback = exit.GetNestedType("Readback", Api.All), result = exit.GetNestedType("Result", Api.All);
        if (readback == null || result == null) throw new MissingMemberException("captured BattleExit.Readback and Result");
        leave = Api.Method(exit, "Leave", result, sim, plan, readback);
        speed = Api.Method(D("Core.Sim.Movement"), "MapKnots", typeof(double), mover);
        weaponOf = Api.Method(catalog, "Weapon", spec, typeof(string));
        ammoName = Api.Method(catalog, "AmmoName", typeof(string), typeof(string));
        baseOf = Api.Method(war, "Base", definition, typeof(string));
        tell = war.GetMethods(Api.All).SingleOrDefault(m => m.Name == "Tell" && m.GetParameters().Select(p => p.ParameterType).SequenceEqual(new[] { typeof(string), typeof(string), messageKind, level, typeof(Nullable<>).MakeGenericType(at), typeof(int) }));
        if (tell == null) throw new MissingMethodException("CampaignState.Tell(side, text, kind, level, where, mover)");
        land = Enum.Parse(kind, "Land"); field = Enum.Parse(kind, "Field");
        air = Enum.Parse(messageKind, "Air"); notice = Enum.Parse(level, "Notice");
        return bound = true;
    }

    internal static void Install()
    {
        if (!bound || installed || stopped) return;
        Api.Hooks(leave, typeof(BattleSalvos), nameof(BeforeLeave), null, HarmonyId);
        if (Native != null) Api.Postfix(Api.Method(Api.Type(Native, "SeaPower.GameMain"), "Update", typeof(void)), typeof(BattleSalvos), nameof(Look), HarmonyId + ".look");
        installed = true;
        Api.Log("campaign missiles in battles installed: a strike crossing within " + RadiusNm.ToString("0") + " nm of a battle you fight flies through it, at most " + Limit + " missiles");
    }

    private static double Lat(object point) => (double)lat.GetValue(point);
    private static double Lon(object point) => (double)lon.GetValue(point);

    // ---- the battle's strikes, from the campaign alone ----

    // The strikes that come into this battle and when. No type of the game.
    internal static Battle Open(object plan, object sim)
    {
        object war = simState.GetValue(sim), catalog = simCatalog.GetValue(sim), engagement = planEngagement.GetValue(plan);
        var opened = new Battle { Plan = plan, Key = engagementId.GetValue(engagement) + "|" + ((DateTime)now.GetValue(war)).Ticks };
        object centre = engagementPoint.GetValue(engagement);
        string ours = (string)ourSide.GetValue(engagement), theirs = (string)theirSide.GetValue(engagement);
        var found = new List<Strike>();
        foreach (object salvo in (IEnumerable)salvos.GetValue(war))
        {
            string side = (string)moverSide.GetValue(salvo), weapon = (string)salvoWeapon.GetValue(salvo);
            int count = (int)salvoCount.GetValue(salvo);
            var route = ((IEnumerable)moverRoute.GetValue(salvo)).Cast<object>().ToList();
            if (count <= 0 || route.Count == 0 || string.IsNullOrEmpty(weapon) || side != ours && side != theirs) continue;
            string name = (string)moverName.GetValue(salvo);
            if (WorldNuclear.IsNuclear(weapon)) { Api.Log("campaign missiles in battles: " + name + "'s " + weapon + " are nuclear and stay on the campaign map"); continue; }
            // A pallet box still on the map as a box (an older save, or missiles the campaign may not open): in a battle it would only fall, and let its missiles out far from their target.
            if (PalletRelease.Kind(weapon) != null) { Api.Log("campaign missiles in battles: " + name + "'s " + weapon + " are still in their pallet and stay on the campaign map"); continue; }
            object from = moverPosition.GetValue(salvo), aim = routePoint.GetValue(route[route.Count - 1]);
            var line = new BattleSalvoRules.Line { Lat = Lat(from), Lon = Lon(from), AimLat = Lat(aim), AimLon = Lon(aim), Knots = (double)speed.Invoke(null, new[] { salvo }) };
            double entry = BattleSalvoRules.EntryHours(line, Lat(centre), Lon(centre), RadiusNm);
            if (entry < 0) continue;
            string baseId = (string)salvoBase.GetValue(salvo);
            object spec = weaponOf.Invoke(catalog, new object[] { weapon });
            var strike = new Strike
            {
                Salvo = salvo, Weapon = weapon, Name = name, Side = side, Nation = (string)moverNation.GetValue(salvo), BaseId = baseId, Line = line, EntryHours = entry, Count = count,
                Ours = side == ours, Allied = side == ours && !(bool)salvoOwn.GetValue(salvo),
                WeaponName = (string)ammoName.Invoke(catalog, new object[] { weapon }) ?? weapon,
                AltitudeFt = spec == null ? 0 : (double)specAltitude.GetValue(spec),
                Target = "its target",
            };
            if (baseId != null)
            {
                object b = baseOf.Invoke(war, new object[] { baseId });
                if (b != null && baseName.GetValue(b) is string called && called.Length > 0) strike.Target = called;
                foreach (object unit in (IEnumerable)planUnits.GetValue(plan))
                {
                    object kind = unitKind.GetValue(unit);
                    if ((string)unitBase.GetValue(unit) != baseId || (string)unitSide.GetValue(unit) == side || !kind.Equals(land) && !kind.Equals(field)) continue;
                    object spot = unitPosition.GetValue(unit);
                    strike.TargetSpots.Add(new[] { Lat(spot), Lon(spot) });
                }
            }
            found.Add(strike);
        }
        found = found.OrderBy(s => s.EntryHours).ToList();
        int[] shown = BattleSalvoRules.Shares(found.Select(s => s.Count).ToList(), Limit);
        for (int i = 0; i < found.Count; i++)
        {
            for (int k = 0; k < shown[i]; k++)
            {
                BattleSalvoRules.Place(k, out double right, out double back);
                found[i].Shots.Add(new Shot { RightNm = right, BackNm = back });
            }
            if (shown[i] > 0) opened.Strikes.Add(found[i]);
            Api.Log("campaign missiles in battles: " + found[i].Name + "'s " + found[i].Count + " " + found[i].WeaponName + " for " + found[i].Target + " cross this battle " +
                (found[i].EntryHours * 60).ToString("0") + " min in, " + shown[i] + " put into it" + (found[i].TargetSpots.Count > 0 ? "; their target stands in it" : ""));
        }
        return opened;
    }

    // ---- in the battle ----

    private static void SceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode) => sceneChanged = true;

    // Postfix on GameMain.Update.
    internal static void Look()
    {
        if (stopped || !installed) return;
        double clock = Clock;
        if (clock < nextLook) return;
        nextLook = clock + LookSeconds;
        try
        {
            object plan = sessionPlan.GetValue(null, null);
            if (plan == null) return;
            object sim = sessionSim.GetValue(null, null);
            if (sim == null) return;
            if (battle == null || !ReferenceEquals(battle.Plan, plan))
            {
                Battle opened = Open(plan, sim);
                // The same battle loaded again keeps what is known of its missiles.
                if (battle != null && battle.Key == opened.Key) { battle.Plan = plan; sceneChanged = true; }
                else battle = opened;
            }
            if (battle.Strikes.Count == 0 || (float)sessionStart.GetValue(null) < 0) return;
            InBattle();
        }
        catch (Exception ex) { Stop(ex); }
    }

    private static void InBattle()
    {
        if (!watching) { UnityEngine.SceneManagement.SceneManager.sceneLoaded += SceneLoaded; watching = true; }
        if (Globals._playerTaskforce == null || Globals._enemyTaskforce == null) return;
        double hours = GameTime.missionElapsedTime / 3600.0;
        if (sceneChanged || hours < battle.Hours - 2 / 3600.0)
        {
            sceneChanged = false;
            Rewind(battle, hours);
        }
        battle.Hours = hours;
        int placed = 0;
        foreach (Strike strike in battle.Strikes)
        {
            if (strike.Left) continue;
            foreach (Shot shot in strike.Shots)
            {
                if (shot.Fate != BattleSalvoRules.Fate.Flying) continue;
                if (shot.Missile != null) { Follow(strike, shot, hours); continue; }
                double nm = hours * strike.Line.Knots - shot.BackNm, gate = strike.EntryHours * strike.Line.Knots;
                if (nm < gate) continue;
                if (nm >= strike.Line.Nm - BattleSalvoRules.ReachedNm)
                {
                    // Only after a battle was opened again late: by its line it is there already.
                    shot.Entered = true; shot.Fate = BattleSalvoRules.Fate.Reached; shot.FateHours = hours;
                    continue;
                }
                if (placed >= PerLook) continue;
                placed++;
                if (!Place(strike, shot, nm)) { strike.Left = true; break; }
            }
        }
    }

    // A battle loaded again from a save: what happened after that minute did
    // not happen, and the missiles then in flight are put back by their line.
    internal static void Rewind(Battle b, double hours)
    {
        foreach (Strike strike in b.Strikes)
        {
            strike.Targets = null; strike.Resolved = false;
            foreach (Shot shot in strike.Shots)
            {
                shot.Missile = null;
                if (shot.Fate != BattleSalvoRules.Fate.Flying && shot.FateHours <= hours) continue;
                shot.Fate = BattleSalvoRules.Fate.Flying; shot.FateHours = -1;
                shot.Entered = false;
            }
        }
    }

    private static Taskforce SideOf(Strike strike, bool target)
    {
        if (strike.Ours == target) return Globals._enemyTaskforce;
        if (!target && strike.Allied)
        {
            Taskforce allied = Singleton<TaskforceManager>.Instance?._taskForces?.FirstOrDefault(t => t != null && t._nameInMissionFile == "Taskforce3");
            if (allied != null) return allied;
        }
        return Globals._playerTaskforce;
    }

    // The game's units that stand where DCM put the target base's units.
    private static void Resolve(Strike strike)
    {
        strike.Resolved = true;
        strike.Targets = new List<object>();
        if (strike.TargetSpots.Count == 0) { strike.TargetInBattle = false; return; }
        var sides = new List<Taskforce> { SideOf(strike, true) };
        if (!strike.Ours)
        {
            Taskforce allied = Singleton<TaskforceManager>.Instance?._taskForces?.FirstOrDefault(t => t != null && t._nameInMissionFile == "Taskforce3");
            if (allied != null) sides.Add(allied);
        }
        foreach (Taskforce side in sides)
            foreach (ObjectBase unit in side._taskforceLandUnits.Concat(side._taskforceVessels))
            {
                if (unit == null || unit.IsDestroyed) continue;
                GeoPosition at = unit._geoPosition;
                if (strike.TargetSpots.Any(s => BattleSalvoRules.DistanceNm(s[0], s[1], at.Latitude, at.Longitude) <= 0.3)) strike.Targets.Add(unit);
            }
        strike.TargetInBattle = strike.Targets.Count > 0;
    }

    private static FieldInfo quietLaunch;
    private static bool quietLooked;

    // One missile into the battle, `nm` along the strike's line. False: this
    // strike cannot be shown (no such missile in the game), and it stays whole.
    private static bool Place(Strike strike, Shot shot, double nm)
    {
        if (!strike.Resolved) Resolve(strike);
        var ammo = new Ammunition(strike.Weapon, 0, null);
        if (ammo._ap == null || ammo._ap._type != Ammunition.Type.Missile || ammo._ap._ballisticLoft)
        {
            Api.Log("campaign missiles in battles: " + strike.Name + "'s " + strike.Weapon + (ammo._ap == null ? " is not in the game" : ammo._ap._ballisticLoft ? " is a lofted ballistic missile" : " is not a missile") + "; it stays on the campaign map");
            foreach (Shot s in strike.Shots) if (s.Missile == null && s.Fate == BattleSalvoRules.Fate.Flying) s.Entered = false;
            return false;
        }
        BattleSalvoRules.Along(strike.Line, nm, out double la, out double lo);
        double course = BattleSalvoRules.BearingDeg(la, lo, strike.Line.AimLat, strike.Line.AimLon);
        BattleSalvoRules.Offset(la, lo, course + 90, shot.RightNm, out la, out lo);
        GameObject made = DevModeUtils.createAmmunitionObjectInstance(ammo, SideOf(strike, false), strike.Nation ?? "Unknown", null);
        WeaponBase missile = made == null ? null : made.GetComponent<WeaponBase>();
        if (missile == null) { Api.Log("campaign missiles in battles: the game made no " + strike.Weapon + "; " + strike.Name + "'s stay on the campaign map"); return false; }
        int index = strike.Shots.IndexOf(shot);
        ObjectBase target = null;
        for (int i = 0; i < strike.Targets.Count && target == null; i++)
        {
            var candidate = (ObjectBase)strike.Targets[(index + i) % strike.Targets.Count];
            if (candidate != null && !candidate.IsDestroyed) target = candidate;
        }
        Vector3 here = Utils.longLatToLocalV3(new GeoPosition(la, lo, 0), Globals._currentCenterTile);
        here.y = (float)Math.Max(300, strike.AltitudeFt) * UnityPerFoot;
        Vector3 aim = target != null ? target.transform.position : Utils.longLatToLocalV3(new GeoPosition(strike.Line.AimLat, strike.Line.AimLon, 0), Globals._currentCenterTile);
        Vector3 ahead = aim - here; ahead.y = 0;
        missile.transform.position = here;
        if (ahead.sqrMagnitude > 1e-6f) missile.transform.rotation = Quaternion.LookRotation(ahead.normalized, Vector3.up);
        missile._geoPosition = Utils.worldPositionFromUnityToLongLat(here, Globals._currentCenterTile);
        // As for a weapon in flight in a saved game: not one more launch in the side's count.
        if (!quietLooked) { quietLooked = true; quietLaunch = typeof(WeaponBase).GetField("_skipWeaponReportLaunch", Api.All); }
        quietLaunch?.SetValue(missile, true);
        missile.Container_Launch(target, aim, Vector3.zero, null);
        float knots = (float)strike.Line.Knots;
        missile._velocityInKnots = knots;
        missile._velocityInUnity = knots * UnityPerKnot;
        missile._velocityVecInUnity = missile._velocityInUnity * missile.transform.forward;
        shot.Missile = missile; shot.Uid = missile.UniqueID; shot.Entered = true; shot.LastLat = la; shot.LastLon = lo;
        if (!strike.Told)
        {
            strike.Told = true;
            int here2 = strike.Shots.Count;
            Api.Log("campaign missiles in battles: " + strike.Name + "'s " + strike.WeaponName + " enter the battle " + (battle.Hours * 60).ToString("0") + " min in, " + (strike.Line.Nm - nm).ToString("0") + " nm from " + strike.Target +
                (strike.TargetInBattle ? ", which stands in it (" + strike.Targets.Count + " units)" : ", passing through"));
            if (strike.Ours)
                try { Globals._mainGameViewModel?.RaiseAlert(here2 + " " + strike.WeaponName + " of " + strike.Name + " crossing the area for " + strike.Target + "."); }
                catch (Exception ex) { Api.LogFailure("campaign missiles in battles: no line in the battle's messages", ex); }
        }
        return true;
    }

    // Where a missile is, or what became of it once it is gone.
    private static void Follow(Strike strike, Shot shot, double hours)
    {
        var missile = shot.Missile as WeaponBase;
        if (missile != null && !missile.IsDestroyed && missile.UniqueID == shot.Uid)
        {
            GeoPosition at = missile._geoPosition;
            shot.LastLat = at.Latitude; shot.LastLon = at.Longitude;
            return;
        }
        shot.Missile = null;
        shot.FateHours = hours;
        bool there = BattleSalvoRules.DistanceNm(shot.LastLat, shot.LastLon, strike.Line.AimLat, strike.Line.AimLon) <= BattleSalvoRules.ReachedNm
            || strike.TargetSpots.Any(s => BattleSalvoRules.DistanceNm(shot.LastLat, shot.LastLon, s[0], s[1]) <= BattleSalvoRules.ReachedNm);
        shot.Fate = there ? BattleSalvoRules.Fate.Reached : BattleSalvoRules.Fate.Lost;
    }

    // ---- back to the campaign ----

    // Prefix on BattleExit.Leave(sim, plan, readback): before DCM brings the
    // battle's result in, and before the missiles fly on by its hours.
    internal static void BeforeLeave(object __0, object __1)
    {
        if (stopped) return;
        Battle ended = battle;
        battle = null;
        try
        {
            if (ended == null || __0 == null || !ReferenceEquals(ended.Plan, __1)) return;
            try { if (ended.Hours >= 0) foreach (Strike strike in ended.Strikes) foreach (Shot shot in strike.Shots) if (shot.Missile != null && shot.Fate == BattleSalvoRules.Fate.Flying) Follow(strike, shot, ended.Hours); }
            catch (Exception ex) { Api.LogFailure("campaign missiles in battles: the last look failed, the missiles count as still in flight", ex); }
            Settle(ended, simState.GetValue(__0));
        }
        catch (Exception ex) { Stop(ex); }
    }

    // The campaign's strikes cut by what the battle did to them.
    internal static void Settle(Battle ended, object war)
    {
        var list = (IList)salvos.GetValue(war);
        foreach (Strike strike in ended.Strikes)
        {
            int entered = strike.Shots.Count(s => s.Entered), lost = strike.Shots.Count(s => s.Entered && s.Fate == BattleSalvoRules.Fate.Lost),
                reached = strike.Shots.Count(s => s.Entered && s.Fate == BattleSalvoRules.Fate.Reached);
            if (entered == 0 || !list.Contains(strike.Salvo)) continue;
            int count = (int)salvoCount.GetValue(strike.Salvo);
            int spent = Math.Min(count, BattleSalvoRules.Spent(strike.TargetInBattle, entered, lost));
            string text = BattleSalvoRules.Told(strike.Name, strike.WeaponName, strike.Target, strike.TargetInBattle, count, Math.Min(entered, count), Math.Min(lost, count), Math.Min(reached, count));
            if (spent > 0)
            {
                salvoCount.SetValue(strike.Salvo, count - spent);
                if (count - spent <= 0) list.Remove(strike.Salvo);
            }
            Api.Log("campaign missiles in battles: " + text);
            try { tell.Invoke(war, new object[] { strike.Side, text, air, notice, moverPosition.GetValue(strike.Salvo), 0 }); }
            catch (Exception ex) { Api.LogFailure("campaign missiles in battles: the campaign message was not written", ex); }
        }
    }
}
