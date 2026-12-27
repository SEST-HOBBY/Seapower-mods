using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using SeaPower;
using UnityEngine;

namespace Sest.RuntimeFixes;

// Turns through canals and straits set by MNO in battles (owner, 27 Dec 2026: "MNO sets
// the turns through Suez, Panama and the others for you in battles"). CanalWaypoints=0 in
// [Runtime] leaves every waypoint to the player.
//
// The game has no path finding for ships in a battle: they go straight from waypoint to
// waypoint and stop where the hull meets the ground (Vessel.OnCollisionEnter). So:
//
// - A ship or submarine the player sends somewhere (a click on the map, or a waypoint added
//   with Shift) whose straight way crosses land gets the turns of the canal or strait that
//   leads there, as ordinary waypoints before the one the player set. They can be moved and
//   deleted like any other. An order that needs no passage is not touched
//   (CanalWaypointsRules.cs; the turning points: integration/straits/pilot_turns.py).
// - A turn counts as reached 400 m from it, not 50: a carrier cannot turn on the spot.
// - A formation follows its leader in single file, half a mile apart, on the leader's own
//   track, from a few miles before the first turn until the last ship is out; then the
//   ships go back to their stations. Stations beside the leader would be on the banks.
//
// Computer ships are not touched: Dynamic Campaign Mod finds the ways of its own, and a
// mission's ships keep the author's waypoints. Any fault leaves the game's own behaviour.
internal static class CanalWaypoints
{
	private const string HarmonyId = "io.github.sest-hobby.canal-waypoints";
	private const string Feature = "Canal waypoints";
	private const float Metres = 67.200066f;       // in a unit of the game's map
	private const float ReachedUnits = 400f / Metres;
	private const float DraughtMetres = 8f;

	private sealed class Watch
	{
		internal CanalFile File;
		internal float NextLook;
		internal double LookedAt = double.MinValue;
		internal int Frame = -1;
	}

	private static PilotWay[] ways = new PilotWay[0];
	private static HashSet<long> turns = new HashSet<long>();
	private static readonly Dictionary<ObjectBase, Watch> watches = new Dictionary<ObjectBase, Watch>();
	private static MethodInfo setWaypoint;
	private static FieldInfo userRoot, taskUnit;
	private static PropertyInfo selectedTask, waypointPosition;
	private static bool setting, stopped = true;

	internal static void Start(Assembly game, bool on, bool straits, bool canals)
	{
		if (!on)
		{
			Api.Log(Feature + ": switched off (CanalWaypoints=0)");
			return;
		}
		Use(straits, canals);
		if (ways.Length == 0) return;
		try
		{
			Bind(game);
			Type relative = Api.Type(game, "SeaPower.GoToRelativePoint"), station = Api.Type(game, "SeaPower.GoToRelativeToStationPoint");
			Api.Hooks(setWaypoint, typeof(CanalWaypoints), nameof(Ordered), null, HarmonyId);
			Api.Postfix(Tolerance(game), typeof(CanalWaypoints), nameof(Reached), HarmonyId);
			Api.Postfix(Api.Method(relative, "OnUpdate", typeof(void)), typeof(CanalWaypoints), nameof(Following), HarmonyId);
			Api.Postfix(Api.Method(station, "OnUpdate", typeof(void)), typeof(CanalWaypoints), nameof(Following), HarmonyId);
			Api.Hooks(Api.Method(typeof(UnitFormation), "PerformConsequetiveTurn", typeof(void)), typeof(CanalWaypoints), nameof(Turning), null, HarmonyId);
			Api.Postfix(Api.Method(typeof(GameMain), "OnDestroy", typeof(void)), typeof(CanalWaypoints), nameof(Ended), HarmonyId);
			stopped = false;
			Api.Log(Feature + " installed: ships ordered through " + ways.Length + " canals and straits in a battle get their turns, and formations go through in single file");
		}
		catch (Exception error)
		{
			Stop(error);
		}
	}

	internal static void Use(bool straits, bool canals)
	{
		ways = CanalPilot.Ways(straits, canals);
		turns = new HashSet<long>(ways.SelectMany(w => w.Lat.Select((lat, i) => Key(lat, w.Lon[i]))));
	}

	internal static void Bind(Assembly game)
	{
		Type task = Api.Type(game, "SeaPower.VisualActionTask");
		setWaypoint = Api.Method(typeof(ObjectBase), "setWaypointTask", Api.Type(game, "SeaPower.GoToWaypointTask"), typeof(GeoPosition), typeof(string), typeof(WaypointData.WaypointHeightState));
		userRoot = typeof(ObjectBase).GetField("_userRoot", Api.All) ?? throw new MissingFieldException("ObjectBase._userRoot");
		selectedTask = userRoot.FieldType.GetProperty("SelectedTask", Api.All) ?? throw new MissingMemberException("UserRootNode.SelectedTask");
		taskUnit = task.GetField("_baseObject", Api.All);
		if (taskUnit == null || taskUnit.FieldType != typeof(ObjectBase)) throw new MissingFieldException("VisualActionTask._baseObject");
		waypointPosition = task.GetProperty("WaypointPosition", Api.All);
		if (waypointPosition == null || waypointPosition.PropertyType != typeof(GeoPosition)) throw new MissingMemberException("VisualActionTask.WaypointPosition");
		if (typeof(ObjectBase).GetMethod("GetAllWaypointsGeoPositions", Api.All) == null) throw new MissingMethodException("ObjectBase.GetAllWaypointsGeoPositions");
	}

	internal static MethodInfo Tolerance(Assembly game)
	{
		PropertyInfo tolerance = Api.Type(game, "SeaPower.GoToWaypointTask").GetProperty("Tolerance", Api.All);
		if (tolerance == null || tolerance.PropertyType != typeof(float) || tolerance.GetGetMethod(true) == null) throw new MissingMemberException("GoToWaypointTask.Tolerance");
		return tolerance.GetGetMethod(true);
	}

	private static void Stop(Exception error)
	{
		Api.LogFailure(Feature + " stopped; the game's own waypoints and stations", error);
		stopped = true;
		watches.Clear();
	}

	private static long Key(double lat, double lon) => (long)Math.Round(lat * 1e4) * 10000000L + (long)Math.Round(lon * 1e4);

	private static bool Afloat(ObjectBase unit) => unit is Vessel || unit is Submarine;

	// Before a waypoint is set.
	private static void Ordered(ObjectBase __instance, GeoPosition geoPos, string name, WaypointData.WaypointHeightState wpHeightState)
	{
		// "wp" is a player's order; the game, missions and other mods name theirs.
		if (stopped || setting || name != "wp" || !Afloat(__instance)) return;
		try
		{
			if (!__instance.IsPlayerObject || __instance.IsDestroyed || __instance.FollowingFormation && !__instance.IsFormationLeader) return;
			GeoPosition from = From(__instance);
			List<PilotTurn> plan = CanalPilot.Plan(from._latitude, from._longitude, geoPos._latitude, geoPos._longitude, ways, Dry);
			if (plan == null || plan.Count == 0) return;
			setting = true;
			try
			{
				foreach (PilotTurn turn in plan)
					setWaypoint.Invoke(__instance, new object[] { new GeoPosition { _latitude = turn.Lat, _longitude = turn.Lon, _height = geoPos._height }, "wp", wpHeightState });
			}
			finally
			{
				setting = false;
			}
			Tell(__instance, plan);
		}
		catch (Exception error)
		{
			Stop(error);
		}
	}

	// Where the ship sets out from: the waypoint the new one goes after, the last one, or its own place.
	private static GeoPosition From(ObjectBase ship)
	{
		object root = userRoot.GetValue(ship), selected = root == null ? null : selectedTask.GetValue(root, null);
		if (selected != null) return (GeoPosition)waypointPosition.GetValue(selected, null);
		var set = ship.GetAllWaypointsGeoPositions(false);
		return set.Count > 0 ? set[set.Count - 1].Item1 : ship.Position.Value;
	}

	private static bool Dry(double lat, double lon)
	{
		return TerrainUtils.GetHeightAt(new GeoPosition { _latitude = lat, _longitude = lon }) * Metres > -DraughtMetres;
	}

	internal static string Words(List<PilotTurn> plan)
	{
		string[] names = plan.Where(t => t.Passage != null).Select(t => t.Passage).Distinct().ToArray();
		return "Way set through " + string.Join(" and ", names) + ": " + plan.Count + (plan.Count == 1 ? " turn" : " turns");
	}

	private static void Tell(ObjectBase ship, List<PilotTurn> plan)
	{
		string words = Words(plan);
		Api.Log(Feature + ": " + ship.Name.Value + ": " + words);
		try
		{
			Globals._mainGameViewModel?.RaiseAlert(ship, "${OwnTrackId} ${Name}: " + words);
		}
		catch (Exception error)
		{
			Api.LogFailure(Feature + ": the message was not shown", error);
		}
	}

	// GoToWaypointTask.Tolerance, in units of the game's map.
	private static void Reached(object __instance, ref float __result)
	{
		if (stopped || __result < 0 || __result >= ReachedUnits) return;
		try
		{
			if (!Afloat((ObjectBase)taskUnit.GetValue(__instance))) return;
			var at = (GeoPosition)waypointPosition.GetValue(__instance, null);
			if (turns.Contains(Key(at._latitude, at._longitude))) __result = ReachedUnits;
		}
		catch (Exception error)
		{
			Stop(error);
		}
	}

	// After a ship of a formation was given its station to steer for.
	private static void Following(object __instance)
	{
		if (stopped) return;
		try
		{
			var ship = (ObjectBase)taskUnit.GetValue(__instance);
			if (!Afloat(ship) || !ship.IsPlayerObject || ship.IsDestroyed || !ship.FollowingFormation || ship._patrolZone != null) return;
			ObjectBase leader = ship.Formation.LeaderStation?.UnitObject;
			if (leader == null || leader == ship || !Afloat(leader)) return;
			CanalFile file = File(leader);
			if (file == null || !file.Formed || !ship.CommandPosition.HasValue) return;
			GeoPosition own = ship.Position.Value, to = ship.CommandPosition.Value;
			double[] place = file.Place(ship, own._latitude, own._longitude);
			if (place == null) return;
			to._latitude = place[0];
			to._longitude = place[1];
			ship.CommandPosition = to;
		}
		catch (Exception error)
		{
			Stop(error);
		}
	}

	private static CanalFile File(ObjectBase leader)
	{
		if (!watches.TryGetValue(leader, out Watch watch)) watches[leader] = watch = new Watch();
		if (watch.Frame == Time.frameCount) return watch.File;
		watch.Frame = Time.frameCount;
		GeoPosition at = leader.Position.Value;
		double now = GameTime.missionElapsedTime;
		if (watch.File == null)
		{
			if (Time.unscaledTime < watch.NextLook && now - watch.LookedAt < 20) return null;
			watch.NextLook = Time.unscaledTime + 1f;
			watch.LookedAt = now;
			if (!Waypoints(leader).Any(p => turns.Contains(Key(p[0], p[1])))) return null;
			watch.File = new CanalFile(ways);
			watch.LookedAt = double.MinValue;
		}
		watch.File.Move(at._latitude, at._longitude);
		if (Math.Abs(now - watch.LookedAt) < 2) return watch.File;
		watch.LookedAt = now;
		List<double[]> ahead = Waypoints(leader);
		bool changed = watch.File.Look(ahead, Ships(leader));
		if (changed) Api.Log(Feature + ": " + leader.Name.Value + (watch.File.Formed ? ": the formation goes in single file" : ": the formation goes back to its stations"));
		if (!watch.File.Formed && !ahead.Any(p => turns.Contains(Key(p[0], p[1])))) watch.File = null;
		return watch.File;
	}

	private static List<double[]> Waypoints(ObjectBase leader)
	{
		var made = new List<double[]>();
		foreach (var point in leader.GetAllWaypointsGeoPositions(false)) made.Add(new[] { point.Item1._latitude, point.Item1._longitude });
		return made;
	}

	private static IEnumerable<KeyValuePair<object, double[]>> Ships(ObjectBase leader)
	{
		foreach (Station station in leader.Formation.Stations)
		{
			ObjectBase ship = station?.UnitObject;
			if (ship == null || ship == leader || ship.IsDestroyed || !Afloat(ship) || station.UnitActsIndependently.Value) continue;
			GeoPosition at = ship.Position.Value;
			yield return new KeyValuePair<object, double[]>(ship, new[] { at._latitude, at._longitude });
		}
	}

	// UnitFormation.PerformConsequetiveTurn sends the ships beside the leader round it at each
	// of its waypoints; in single file each turns where the leader did.
	private static bool Turning(UnitFormation __instance)
	{
		if (stopped) return true;
		ObjectBase leader = __instance.LeaderStation?.UnitObject;
		return leader == null || !watches.TryGetValue(leader, out Watch watch) || watch.File == null || !watch.File.Formed;
	}

	private static void Ended() => watches.Clear();
}
