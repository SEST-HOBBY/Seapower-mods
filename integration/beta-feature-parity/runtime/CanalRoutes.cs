using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using SeaPower;

namespace Sest.RuntimeFixes;

// What an open canal needs beside the water (owner, 27 Dec 2026: "a lot of the
// other major shipping canals are not there or able to be traversed").
//
// The map's edge. A world campaign's map ends somewhere at sea; Global Command
// Operations' ends in the Pacific off Mexico (100 to 102 west). Dynamic Campaign
// Mod's route grid stops there on both sides, so San Diego could reach Panama
// only westward round the world. Where the sea goes on across the edge and that
// way is shorter, a route is joined from two of the grid's own: to the edge, and
// from the other edge on. The two sides meet at the middle of the gap, given
// twice, once by each side's longitude: the mod moves a ship between two such
// points in no time (they are no distance apart), and it draws its routes with
// longitudes that run on. Its supply lines are drawn without that, so those stay
// on this side of the edge.
//
// Who may pass. The mod's route search knows nothing of a ship's size or side.
// While it plots a course for a group, the canals that one of its ships is too
// long or too wide for (StraitsData.Gates, against Length and Beam in the
// ship's own file) are shut for that one search, and in Global Command Operations
// so are the passages inside an enemy's own waters (StraitsData.GateHolders: the
// Kiel and Corinth canals, the Kanmon Strait), by the sides being played. A
// group that has no other way keeps the way it was given. The player is told
// once why a group goes round.
//
// Called by StraitsRoutes on every route the mod plans. On a fault the mod's own.
internal static class CanalRoutes
{
	private const string HarmonyId = "io.github.sest-hobby.canal-routes";

	private const string Edge = "the map's edge in the campaign's ship routes", Locks = "the canals' limits";

	private const double CellDeg = 0.1;

	private const int MostKnown = 2048;

	// The widest gap between the map's two edges that is taken for one sea.
	private const double MostGap = 3.0;

	private sealed class World
	{
		internal double West, East, Middle, South;     // Middle: of the gap, by the eastern edge's longitude
		internal bool[] Open;                          // by row: sea on both sides of the gap
		internal double[] Crossings;                   // latitudes to try, not all of them
		// Ways already searched for, by both ends and the canals shut; null: none.
		internal readonly Dictionary<(double, double, double, double, int, bool), List<double[]>> Over = new Dictionary<(double, double, double, double, int, bool), List<double[]>>();
		internal readonly Dictionary<(double, double, double, double, int), List<double[]>> Round = new Dictionary<(double, double, double, double, int), List<double[]>>();
	}

	private static readonly ConditionalWeakTable<object, World> worlds = new ConditionalWeakTable<object, World>();

	private static bool edge, locks;

	private static MethodInfo find, route, basinOf, overWater;

	private static FieldInfo latField, lonField, seaField, colsField, rowsField, boundsField, southField, westField, eastField,
		searchingField, mapField, heightsField, col0Field, row0Field, mapColsField, shipsField, unitField;

	private static ConstructorInfo pointCtor;

	private static Type groupType;

	// The canals shut for the course being plotted on this thread, a bit each.
	[ThreadStatic] private static int shut;

	[ThreadStatic] private static bool inside, laying;

	// The canals the course just plotted goes round, a bit each.
	[ThreadStatic] private static int round;

	private static readonly HashSet<string> told = new HashSet<string>(StringComparer.Ordinal);

	private static FieldInfo stateField, idField, nameField, sideField, positionField, definitionField, campaignField, sidesField, sideIdField, nationsField;

	private static MethodInfo tell, isPlayer;

	private static object fleet, notice;

	private static readonly Dictionary<string, int> tooBig = new Dictionary<string, int>(StringComparer.Ordinal);

	// Length and beam of a unit in metres, from its file. Tests put their own here.
	internal static Func<string, double[]> Size = ReadSize;

	// A search of this class's own is under way: its result is not touched.
	internal static bool Inside => inside;

	internal static void Bind(Assembly a, bool withEdge, bool withLocks)
	{
		Type point = Api.Type(a, "DynamicCampaignMod.Core.Geo.GeoPoint"), grid = Api.Type(a, "DynamicCampaignMod.Core.Geo.NavGrid"),
			map = Api.Type(a, "DynamicCampaignMod.Core.Geo.Heightmap"), list = typeof(List<>).MakeGenericType(point);
		latField = Field(point, "Lat", typeof(double));
		lonField = Field(point, "Lon", typeof(double));
		pointCtor = point.GetConstructor(new[] { typeof(double), typeof(double) }) ?? throw new MissingMemberException("GeoPoint(double, double)");
		find = Api.Method(grid, "FindPath", list, point, point);
		seaField = Field(grid, "_sea", typeof(bool[]));
		colsField = Field(grid, "Cols", typeof(int));
		rowsField = Field(grid, "Rows", typeof(int));
		boundsField = grid.GetField("_bounds", Api.All) ?? throw new MissingMemberException("NavGrid._bounds");
		southField = Field(boundsField.FieldType, "latMin", typeof(double));
		westField = Field(boundsField.FieldType, "lonMin", typeof(double));
		eastField = Field(boundsField.FieldType, "lonMax", typeof(double));
		if (withEdge)
		{
			try
			{
				overWater = Api.Method(grid, "OverWater", typeof(bool), point, point);
				Type network = Api.Type(a, "DynamicCampaignMod.Core.Sim.LaneNetwork");
				MethodInfo build = network.GetMethods(Api.All).SingleOrDefault(m => m.Name == "Build" && m.IsStatic && m.ReturnType == network) ?? throw new MissingMethodException("LaneNetwork.Build");
				Api.Hooks(build, typeof(CanalRoutes), nameof(Laying), null, HarmonyId, nameof(Laid));
				edge = true;
				Api.Log(Edge + " installed: ships cross it where the sea goes on");
			}
			catch (Exception error) { Api.LogFailure(Edge + " unavailable; ships keep to one side of it", error); }
		}
		if (!withLocks)
		{
			Api.Log(Locks + ": switched off (CanalLimits=0); every ship may use every canal");
			return;
		}
		try
		{
			route = Api.Method(grid, "Route", list, point, point, typeof(bool).MakeByRefType());
			basinOf = Api.Method(grid, "BasinOf", typeof(int), point);
			searchingField = Field(grid, "_searching", typeof(object));
			mapField = Field(grid, "_heightmap", map);
			heightsField = Field(map, "_heights", typeof(short[]));
			col0Field = Field(map, "_col0", typeof(int));
			row0Field = Field(map, "_row0", typeof(int));
			mapColsField = Field(map, "_cols", typeof(int));
			Type mover = Api.Type(a, "DynamicCampaignMod.Core.State.Mover");
			groupType = Api.Type(a, "DynamicCampaignMod.Core.State.TaskForce");
			shipsField = groupType.GetField("Ships", Api.All) ?? throw new MissingMemberException("TaskForce.Ships");
			unitField = Field(Api.Type(a, "DynamicCampaignMod.Core.State.Hull"), "UnitIni", typeof(string));
			Type orders = Api.Type(a, "DynamicCampaignMod.Core.Sim.Orders"), state = Api.Type(a, "DynamicCampaignMod.Core.State.CampaignState");
			Type kind = Api.Type(a, "DynamicCampaignMod.Core.State.MessageKind"), level = Api.Type(a, "DynamicCampaignMod.Core.State.MessageLevel");
			stateField = Field(orders, "_state", state);
			Type campaign = Api.Type(a, "DynamicCampaignMod.Core.Data.CampaignDefinition"), side = Api.Type(a, "DynamicCampaignMod.Core.Data.SideDefinition");
			definitionField = Field(state, "Definition", campaign);
			campaignField = Field(campaign, "id", typeof(string));
			sidesField = Field(campaign, "sides", typeof(List<>).MakeGenericType(side));
			sideIdField = Field(side, "id", typeof(string));
			nationsField = Field(side, "nations", typeof(List<string>));
			idField = Field(mover, "Id", typeof(int));
			nameField = Field(mover, "Name", typeof(string));
			sideField = Field(mover, "SideId", typeof(string));
			positionField = Field(mover, "Position", point);
			isPlayer = Api.Method(state, "IsPlayerSide", typeof(bool), typeof(string));
			tell = Api.Method(state, "Tell", Api.Type(a, "DynamicCampaignMod.Core.State.SideMessage"), typeof(string), typeof(string), kind, level, typeof(Nullable<>).MakeGenericType(point), typeof(int));
			fleet = Enum.Parse(kind, "Fleet");
			notice = Enum.Parse(level, "Notice");
			MethodInfo order = Api.Method(orders, "SetCourse", typeof(string), mover, point, typeof(bool), typeof(bool), typeof(bool), typeof(bool));
			Api.Hooks(order, typeof(CanalRoutes), nameof(Ordered), null, HarmonyId, nameof(Plotted));
			locks = true;
			Api.Log(Locks + " installed: " + string.Join("; ", StraitsData.GateNames.Select((name, i) => name + " " + Limit(i))));
		}
		catch (Exception error) { Api.LogFailure(Locks + " unavailable; every ship may use every canal", error); }
	}

	private static FieldInfo Field(Type type, string name, Type expected)
	{
		FieldInfo field = type.GetField(name, Api.All);
		if (field == null || field.IsStatic || field.FieldType != expected) throw new MissingMemberException(type.Name + "." + name);
		return field;
	}

	private static string Limit(int canal)
	{
		double length = StraitsData.Gates[4 * canal], beam = StraitsData.Gates[4 * canal + 1];
		string size = beam == 0 ? "" : (length > 0 ? length.ToString("0.##", Dot) + " x " : "") + beam.ToString("0.##", Dot) + " m";
		string holder = StraitsData.GateHolders[canal];
		return holder == "" ? size : (size == "" ? "" : size + ", ") + "not for enemies of " + holder;
	}

	private static void Laying() => laying = true;

	private static void Laid() => laying = false;

	private static void Ordered(object __instance, object mover)
	{
		shut = round = 0;
		if (!locks || mover == null || !groupType.IsInstanceOfType(mover)) return;
		try
		{
			int canals = Hostile(stateField.GetValue(__instance), (string)sideField.GetValue(mover));
			foreach (string unit in UnitsOf(mover)) canals |= TooBigFor(unit);
			shut = canals;
		}
		catch (Exception error) { StopLocks(error); }
	}

	private static void Plotted(object __instance, object mover, Exception __exception)
	{
		int canals = round;
		shut = round = 0;
		if (canals == 0 || __exception != null || !locks) return;
		try
		{
			object state = stateField.GetValue(__instance);
			string side = (string)sideField.GetValue(mover);
			if (!(bool)isPlayer.Invoke(state, new object[] { side })) return;
			for (int i = 0; i < StraitsData.GateNames.Length; i++)
			{
				if ((canals & 1 << i) == 0) continue;
				lock (told) if (!told.Add(idField.GetValue(mover) + "|" + i)) continue;
				tell.Invoke(state, new[] { side, Reason((string)nameField.GetValue(mover), i, UnitsOf(mover).FirstOrDefault(u => (TooBigFor(u) & 1 << i) != 0)), fleet, notice, positionField.GetValue(mover), idField.GetValue(mover) });
			}
		}
		catch (Exception error) { StopLocks(error); }
	}

	private static IEnumerable<string> UnitsOf(object group)
	{
		foreach (object ship in (IEnumerable)shipsField.GetValue(group)) yield return (string)unitField.GetValue(ship);
	}

	// The passages in the waters of a side's enemy, a bit each. A neutral holder lets all pass.
	internal static int Hostile(object state, string side)
	{
		object campaign = definitionField.GetValue(state);
		if (!DcmAttach.IsGco((string)campaignField.GetValue(campaign))) return 0;
		int canals = 0;
		foreach (object other in (IEnumerable)sidesField.GetValue(campaign))
		{
			if ((string)sideIdField.GetValue(other) == side) continue;
			var nations = (List<string>)nationsField.GetValue(other);
			for (int i = 0; nations != null && i < StraitsData.GateHolders.Length; i++) if (StraitsData.GateHolders[i] != "" && nations.Contains(StraitsData.GateHolders[i])) canals |= 1 << i;
		}
		return canals;
	}

	// unit: the ship that is too big; none when the passage is an enemy's.
	internal static string Reason(string group, int canal, string unit)
	{
		if (unit == null) return group + " goes round: the " + StraitsData.GateNames[canal] + " is in the hands of " + StraitsData.GateHolders[canal] + ", an enemy.";
		double[] size = Size(unit);
		double length = StraitsData.Gates[4 * canal], beam = StraitsData.Gates[4 * canal + 1];
		bool wide = size[1] > beam;
		return group + " goes round: one of its ships is " + (wide ? size[1] : size[0]).ToString("0.##", Dot) + " m " + (wide ? "wide" : "long") + ", and the " + StraitsData.GateNames[canal] + " takes " + (wide ? beam : length).ToString("0.##", Dot) + " m at most.";
	}

	private static readonly System.Globalization.CultureInfo Dot = System.Globalization.CultureInfo.InvariantCulture;

	private static void StopLocks(Exception error)
	{
		shut = 0;
		if (!locks) return;
		locks = false;
		Api.LogFailure(Locks + " stopped; every ship may use every canal", error);
	}

	// The canals a unit does not fit, a bit each.
	internal static int TooBigFor(string unit)
	{
		if (string.IsNullOrEmpty(unit)) return 0;
		lock (tooBig)
		{
			if (tooBig.TryGetValue(unit, out int known)) return known;
			double[] size = Size(unit);
			int canals = 0;
			for (int i = 0; i < StraitsData.GateNames.Length; i++)
				if (StraitsData.Gates[4 * i] > 0 && size[0] > StraitsData.Gates[4 * i] || StraitsData.Gates[4 * i + 1] > 0 && size[1] > StraitsData.Gates[4 * i + 1]) canals |= 1 << i;
			return tooBig[unit] = canals;
		}
	}

	private static double[] ReadSize(string unit)
	{
		IniHandler file = Utils.openIniFile("/vessels", "/" + unit + ".ini", false, true);
		return file == null ? new double[2] : new double[] { file.readValue("General", "Length", 0f, false), file.readValue("General", "Beam", 0f, false) };
	}

	// The way to use for a route the mod found: the same list when that is it.
	internal static List<double[]> Best(object grid, List<double[]> way)
	{
		if (inside || !edge && shut == 0) return way;
		inside = true;
		try
		{
			bool over = edge && !laying;
			// Over the edge first: when that is shorter still than the way through a
			// canal the group does not fit, the long search round it is not needed.
			bool passes = PassesShut(way);
			List<double[]> best = over ? Across(grid, way, false) : way;
			if (!passes || best != way) return best;
			best = Round(grid, way);
			if (best == way) return way;
			round |= Shut(way);
			return over ? Across(grid, best, true) : best;
		}
		finally { inside = false; }
	}

	// ---- The gates

	// A gate shuts a block of three by three cells round one place on the narrow
	// part of a passage. On a canal nothing else is water there.
	private static bool Passes(List<double[]> way, int canal)
	{
		double south = Math.Floor(StraitsData.Gates[4 * canal + 2] / CellDeg + 1e-6) * CellDeg - CellDeg, west = Math.Floor(StraitsData.Gates[4 * canal + 3] / CellDeg + 1e-6) * CellDeg - CellDeg;
		double north = south + 3 * CellDeg, east = west + 3 * CellDeg;
		for (int i = 1; i < way.Count; i++)
		{
			double[] a = way[i - 1], b = way[i];
			if (Math.Max(a[0], b[0]) < south || Math.Min(a[0], b[0]) > north || Math.Max(a[1], b[1]) < west || Math.Min(a[1], b[1]) > east) continue;
			int steps = Math.Max(1, (int)Math.Ceiling(Math.Max(Math.Abs(b[0] - a[0]), Math.Abs(b[1] - a[1])) / 0.02));
			for (int j = 0; j <= steps; j++)
			{
				double lat = a[0] + (b[0] - a[0]) * j / steps, lon = a[1] + (b[1] - a[1]) * j / steps;
				if (lat > south && lat < north && lon > west && lon < east) return true;
			}
		}
		return false;
	}

	// The canals shut for this course that a way goes through, a bit each.
	private static int Shut(List<double[]> way)
	{
		int canals = 0;
		for (int i = 0; i < StraitsData.GateNames.Length; i++) if ((shut & 1 << i) != 0 && Passes(way, i)) canals |= 1 << i;
		return canals;
	}

	private static bool PassesShut(List<double[]> way) => shut != 0 && Shut(way) != 0;

	// The same way when there is no other.
	private static List<double[]> Round(object grid, List<double[]> way)
	{
		try
		{
			World world = worlds.GetValue(grid, Look);
			double[] from = way[0], to = way[way.Count - 1];
			var key = (from[0], from[1], to[0], to[1], shut);
			lock (world.Round) if (world.Round.TryGetValue(key, out List<double[]> known)) return known == null ? way : Copy(known);
			List<double[]> round = Round(grid, from, to);
			lock (world.Round)
			{
				if (world.Round.Count >= MostKnown) world.Round.Clear();
				world.Round[key] = round == null ? null : Copy(round);
			}
			return round ?? way;
		}
		catch (Exception error) { StopLocks(error); return way; }
	}

	private static List<double[]> Copy(List<double[]> way) => way.Select(p => new[] { p[0], p[1] }).ToList();

	// The mod's own search with the gates shut, under the lock it searches under.
	private static List<double[]> Round(object grid, double[] from, double[] to)
	{
		object a = Point(from), b = Point(to), bounds = boundsField.GetValue(grid), map = mapField.GetValue(grid);
		var sea = (bool[])seaField.GetValue(grid);
		var heights = (short[])heightsField.GetValue(map);
		int cols = (int)colsField.GetValue(grid), rows = (int)rowsField.GetValue(grid);
		int mapCols = (int)mapColsField.GetValue(map), col0 = (int)col0Field.GetValue(map), row0 = (int)row0Field.GetValue(map);
		double south = (double)southField.GetValue(bounds), west = (double)westField.GetValue(bounds);
		lock (searchingField.GetValue(grid))
		{
			basinOf.Invoke(grid, new[] { a });      // which seas join is worked out once, with every canal open
			var cells = new List<int>();
			var points = new List<KeyValuePair<int, short>>();
			try
			{
				for (int i = 0; i < StraitsData.GateNames.Length; i++)
				{
					if ((shut & 1 << i) == 0) continue;
					double lat = StraitsData.Gates[4 * i + 2], lon = StraitsData.Gates[4 * i + 3];
					int row = (int)Math.Floor((lat - south) / CellDeg + 1e-6), col = (int)Math.Floor((lon - west) / CellDeg + 1e-6);
					for (int r = row - 1; r <= row + 1; r++)
						for (int c = col - 1; c <= col + 1; c++)
							if (r >= 0 && c >= 0 && r < rows && c < cols && sea[r * cols + c]) { sea[r * cols + c] = false; cells.Add(r * cols + c); }
					// The heights of the same block, 0.05 degree: the mod pulls its routes straight over them.
					double top = south + (row + 2) * CellDeg, left = west + (col - 1) * CellDeg;
					int y0 = (int)Math.Round((90 - top) / 0.05) - row0, x0 = (int)Math.Round((left + 180) / 0.05) - col0;
					for (int y = y0; y < y0 + 6; y++)
						for (int x = x0; x < x0 + 6; x++)
						{
							int at = y * mapCols + x;
							if (y < 0 || x < 0 || x >= mapCols || at >= heights.Length || heights[at] >= 0) continue;
							points.Add(new KeyValuePair<int, short>(at, heights[at]));
							heights[at] = 1;
						}
				}
				return Read(route.Invoke(grid, new object[] { a, b, false }));
			}
			finally
			{
				foreach (int cell in cells) sea[cell] = true;
				foreach (KeyValuePair<int, short> point in points) heights[point.Key] = point.Value;
			}
		}
	}

	// ---- The map's edge

	private static List<double[]> Across(object grid, List<double[]> way, bool again)
	{
		try
		{
			World world = worlds.GetValue(grid, Look);
			double now = Length(way);
			if (world.Crossings.Length == 0 || now < 500) return way;
			double[] from = way[0], to = way[way.Count - 1];
			double here = from[1] > to[1] ? world.East : world.West, there = from[1] > to[1] ? world.West : world.East;
			var near = world.Crossings.Select(lat => new KeyValuePair<double, double>(Least(from[0], from[1], lat, here) + Least(lat, there, to[0], to[1]), lat)).OrderBy(c => c.Key).ToList();
			if (near[0].Key > 0.98 * now) return way;
			var key = (from[0], from[1], to[0], to[1], shut, again);
			lock (world.Over) if (world.Over.TryGetValue(key, out List<double[]> known)) return known == null ? way : Copy(known);
			List<double[]> best = null;
			double least = 0.995 * now;
			bool mayRound = true;       // round the Horn instead of through Panama is a long search: once
			double through = double.MaxValue;       // the shortest way found through a shut canal, and that canal
			int missed = 0;
			foreach (KeyValuePair<double, double> crossing in near.Take(4))
			{
				if (crossing.Key * 1.01 >= least) break;
				List<double[]> made = Join(grid, world, from, to, crossing.Value, ref mayRound, out int canals, out double open);
				if (canals != 0 && open < through) { through = open; missed = canals; }
				if (made == null || Length(made) >= least) continue;
				best = made;
				least = Length(made);
			}
			if (through < 0.98 * Length(best ?? way)) round |= missed;
			lock (world.Over)
			{
				if (world.Over.Count >= MostKnown) world.Over.Clear();
				world.Over[key] = best == null ? null : Copy(best);
			}
			return best ?? way;
		}
		catch (Exception error)
		{
			edge = false;
			Api.LogFailure(Edge + " stopped; ships keep to one side of it", error);
			return way;
		}
	}

	private static World Look(object grid)
	{
		object bounds = boundsField.GetValue(grid);
		var sea = (bool[])seaField.GetValue(grid);
		int cols = (int)colsField.GetValue(grid), rows = (int)rowsField.GetValue(grid);
		var world = new World { West = (double)westField.GetValue(bounds), East = (double)eastField.GetValue(bounds), South = (double)southField.GetValue(bounds), Open = new bool[rows], Crossings = new double[0] };
		double gap = world.West + 360 - world.East;
		if (gap < 0 || gap > MostGap || cols < 100) return world;
		world.Middle = world.East + gap / 2;
		// Sea for one degree on either side, and for half a degree north and south.
		Func<int, bool> wet = row => row >= 0 && row < rows && Enumerable.Range(0, 10).All(i => sea[row * cols + i] && sea[row * cols + cols - 1 - i]);
		for (int row = 0; row < rows; row++) world.Open[row] = Enumerable.Range(row - 5, 11).All(wet);
		var lats = new List<double>();
		int last = -1000;
		for (int row = rows - 1; row >= 0; row--)
		{
			if (!world.Open[row] || last >= 0 && last - row < 50) continue;
			last = row;
			lats.Add(world.South + (row + 0.5) * CellDeg);
		}
		world.Crossings = lats.ToArray();
		return world;
	}

	private static List<double[]> Join(object grid, World world, double[] from, double[] to, double lat, ref bool mayRound, out int canals, out double open)
	{
		canals = 0;
		open = Nm(lat, world.Middle, lat, world.West + 0.05) + Nm(lat, world.Middle, lat, world.East - 0.05);
		bool east = from[1] > to[1];       // over the eastern edge, or over the western one
		double here = east ? world.East - 0.05 : world.West + 0.05, there = east ? world.West + 0.05 : world.East - 0.05;
		bool beyond = east ? from[1] > here : from[1] < here, reached = east ? to[1] < there : to[1] > there;
		List<double[]> first = beyond ? new List<double[]> { from } : Leg(grid, from, new[] { lat, here }, ref mayRound, ref canals, ref open);
		List<double[]> second = reached ? new List<double[]> { to } : first == null ? null : Leg(grid, new[] { lat, there }, to, ref mayRound, ref canals, ref open);
		if (first == null || second == null) return null;
		// Both sides in one run of longitudes, then as straight as the sea allows.
		double turn = east ? 360 : -360, middle = east ? world.Middle : world.Middle - 360;
		if (first.Count > 1) first.RemoveAt(first.Count - 1);
		if (second.Count > 1) second.RemoveAt(0);
		bool straight = false;
		List<double[]> best = null;
		Func<List<double[]>, List<double[]>, double, bool, List<double[]>> whole = (a, b, at, edges) =>
		{
			var made = new List<double[]>(a);
			if (edges) made.Add(new[] { at, here });
			made.Add(new[] { at, middle });
			made.Add(new[] { at, middle - turn });
			if (edges) made.Add(new[] { at, there });
			made.AddRange(b);
			return made;
		};
		best = whole(first, second, lat, true);
		for (int tries = 0; tries < 12; tries++)
		{
			bool closer = false;
			// Straight over the edge, then without the turning point before it, or after it.
			for (int side = straight ? 1 : 0; side < 3; side++)
			{
				int a = first.Count - (side == 1 ? 2 : 1), b = side == 2 ? 1 : 0;
				if (a < 0 || b >= second.Count) continue;
				double[] p = first[a], q = second[b];
				Func<double, double> on = lon => p[0] + (q[0] - p[0]) * (lon - p[1]) / (q[1] + turn - p[1]);
				double cross = on(middle);
				if (!OpenAt(world, cross)) continue;
				double[] shore = { on(here), here }, far = { on(there + turn), there };
				if (!(a == 0 && beyond) && !Clear(grid, p, shore) || !(b == second.Count - 1 && reached) && !Clear(grid, far, q)) continue;
				List<double[]> before = first.Take(a + 1).ToList(), after = second.Skip(b).ToList(), made = whole(before, after, cross, false);
				if (Length(made) >= Length(best)) continue;
				first = before;
				second = after;
				best = made;
				straight = closer = true;
			}
			if (!closer) break;
		}
		return best;
	}

	private static bool OpenAt(World world, double lat)
	{
		int row = (int)Math.Floor((lat - world.South) / CellDeg);
		return row >= 0 && row < world.Open.Length && world.Open[row];
	}

	private static List<double[]> Leg(object grid, double[] from, double[] to, ref bool mayRound, ref int canals, ref double open)
	{
		List<double[]> way = Read(find.Invoke(grid, new[] { Point(from), Point(to) }));
		if (way == null || way.Count < 2) return null;
		open += Length(way);
		if (!PassesShut(way)) return way;
		canals |= Shut(way);
		if (!mayRound) return null;
		mayRound = false;
		return Round(grid, from, to);
	}

	private static bool Clear(object grid, double[] a, double[] b) => (bool)overWater.Invoke(grid, new[] { Point(a), Point(b) });

	private static object Point(double[] p) => pointCtor.Invoke(new object[] { p[0], p[1] });

	private static List<double[]> Read(object list)
	{
		if (!(list is IEnumerable points)) return null;
		var way = new List<double[]>();
		foreach (object point in points) way.Add(new[] { (double)latField.GetValue(point), (double)lonField.GetValue(point) });
		return way;
	}

	internal static double Length(List<double[]> way)
	{
		double nm = 0;
		for (int i = 1; i < way.Count; i++) nm += Nm(way[i - 1][0], way[i - 1][1], way[i][0], way[i][1]);
		return nm;
	}

	// No way between two places on this side of the edge is shorter: one that has
	// to go more than half round the world goes over a pole at best.
	private static double Least(double lat, double lon, double lat2, double lon2) => Math.Abs(lon2 - lon) <= 180 ? Nm(lat, lon, lat2, lon2) : 60 * Math.Min(180 - lat - lat2, 180 + lat + lat2);

	private static double Nm(double lat, double lon, double lat2, double lon2)
	{
		const double Rad = Math.PI / 180;
		double y = Math.Sin((lat2 - lat) * Rad / 2), x = Math.Sin((lon2 - lon) * Rad / 2);
		return 6880.13 * Math.Asin(Math.Min(1, Math.Sqrt(y * y + Math.Cos(lat * Rad) * Math.Cos(lat2 * Rad) * x * x)));
	}
}
