using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Sest.RuntimeFixes;

// Campaign routes that follow the water in the Bosporus and the Dardanelles
// (seen on the owner's PC, 26 Dec 2026: the lines crossed the Gallipoli
// peninsula beside the strait), and in the canals and other passages opened on
// 27 Dec 2026.
//
// Dynamic Campaign Mod searches its routes on 0.1 degree cells and then pulls
// them straight, which leaves them up to 4 km off a strait 1 to 6 km wide, and
// its ships and supply lines follow the route. The part of a route that runs
// along one of the straits is put on the middle of the water here
// (StraitsData.Fairways and CanalWays, from the real shoreline). The rest of the
// route, its first point and its last point stay as they are, and a route that only comes
// near a strait is left alone.
//
// The same grid joins the Gulf of Saros to the Sea of Marmara: two cells at the
// head of the gulf touch the strait's across the neck of the peninsula, so
// routes to the northern Aegean went over land there. Those two are land here.
//
// NavGrid.FindPath keeps its own copy of every route it remembers, so the list
// that is changed is the caller's. For every campaign of that mod; one that
// has no passage there never makes such a route. On any fault its own routes.
internal static class StraitsRoutes
{
	private const string HarmonyId = "io.github.sest-hobby.straits-routes";

	private const string Feature = "ship routes in the straits";

	private const string Kept = "Dynamic Campaign Mod's own routes are used";

	// How far from the middle a route counts as in the strait, and how much of
	// the strait it must run along, in nautical miles.
	private const double NearNm = 3.0, AlongNm = 3.0, StepNm = 0.5;

	// A route that goes on past a mouth this close goes out by the mouth, not
	// over the cape beside it.
	private const double MouthNm = 14.0;

	private sealed class Fairway
	{
		internal double[] Lat, Lon, At;
		internal double South, North, West, East, Wide;
	}

	private static Fairway[] fairways = StraitsData.Fairways.Concat(StraitsData.CanalWays).Select(Read).ToArray();

	private static bool turkish = true;

	// The head of the Gulf of Saros, [lat, lon] of the two cells' middles.
	private static readonly double[][] neck = { new[] { 40.55, 26.65 }, new[] { 40.55, 26.75 } };

	private static FieldInfo latField, lonField, seaField, clearField, colsField, rowsField, boundsField, southField, westField;

	private static ConstructorInfo pointCtor;

	private static volatile bool stopped;

	private static bool ready;

	// straits: the Turkish ones; canals: the canals and other passages, and the
	// map's edge between them; locks: who may pass.
	internal static void Start(Assembly game, bool straits, bool canals, bool locks)
	{
		if (!straits && !canals) return;
		turkish = straits;
		fairways = (straits ? StraitsData.Fairways : new double[0][]).Concat(canals ? StraitsData.CanalWays : new double[0][]).Select(Read).ToArray();
		try
		{
			DcmAttach.When(game, Feature, a =>
			{
				Bind(a);
				if (canals && ready) CanalRoutes.Bind(a, true, locks);
			}, Stop);
		}
		catch (Exception error) { Stop(error); }
	}

	private static void Stop(Exception error)
	{
		if (stopped) return;
		stopped = true;
		Api.LogFailure(Feature + " unavailable; " + Kept, error);
	}

	internal static void Bind(Assembly a)
	{
		if (DcmAttach.Refusal(a, "ship routes in the straits") is string refused)
		{
			Api.Log(Feature + " not installed: " + refused);
			return;
		}
		Type point = Api.Type(a, "DynamicCampaignMod.Core.Geo.GeoPoint");
		latField = Number(point, "Lat");
		lonField = Number(point, "Lon");
		pointCtor = point.GetConstructor(new[] { typeof(double), typeof(double) }) ?? throw new MissingMemberException("GeoPoint(double, double)");
		Type grid = Api.Type(a, "DynamicCampaignMod.Core.Geo.NavGrid"), heights = Api.Type(a, "DynamicCampaignMod.Core.Geo.Heightmap");
		seaField = Field(grid, "_sea", typeof(bool[]));
		clearField = Field(grid, "_clear", typeof(bool[]));
		colsField = Field(grid, "Cols", typeof(int));
		rowsField = Field(grid, "Rows", typeof(int));
		boundsField = grid.GetField("_bounds", Api.All) ?? throw new MissingMemberException("NavGrid._bounds");
		southField = Number(boundsField.FieldType, "latMin");
		westField = Number(boundsField.FieldType, "lonMin");
		ConstructorInfo make = grid.GetConstructor(Api.All, null, new[] { heights, boundsField.FieldType }, null) ?? throw new MissingMemberException("NavGrid(Heightmap, GeoBounds)");
		MethodInfo find = Api.Method(grid, "FindPath", typeof(List<>).MakeGenericType(point), point, point);
		Api.Postfix(make, typeof(StraitsRoutes), nameof(Made), HarmonyId);
		Api.Postfix(find, typeof(StraitsRoutes), nameof(Found), HarmonyId);
		ready = true;
		Api.Log(Feature + " installed: campaign routes keep to the water in " + fairways.Length + " straits and canals");
	}

	private static FieldInfo Number(Type type, string name) => Field(type, name, typeof(double));

	private static FieldInfo Field(Type type, string name, Type expected)
	{
		FieldInfo field = type.GetField(name, Api.All);
		if (field == null || field.IsStatic || field.FieldType != expected) throw new MissingMemberException(type.Name + "." + name);
		return field;
	}

	// After the route grid is made and before anything searches it.
	private static void Made(object __instance)
	{
		if (stopped || !turkish) return;
		try
		{
			object bounds = boundsField.GetValue(__instance);
			double south = (double)southField.GetValue(bounds), west = (double)westField.GetValue(bounds);
			int cols = (int)colsField.GetValue(__instance), rows = (int)rowsField.GetValue(__instance);
			var sea = (bool[])seaField.GetValue(__instance);
			var clear = (bool[])clearField.GetValue(__instance);
			foreach (double[] cell in neck)
			{
				int col = (int)Math.Floor((cell[1] - west) / 0.1), row = (int)Math.Floor((cell[0] - south) / 0.1);
				if (col < 0 || row < 0 || col >= cols || row >= rows) continue;
				sea[row * cols + col] = clear[row * cols + col] = false;
			}
		}
		catch (Exception error) { Stop(error); }
	}

	private static void Found(object __instance, object __result)
	{
		if (stopped || CanalRoutes.Inside || !(__result is IList route) || route.Count < 2) return;
		try
		{
			var points = new List<double[]>(route.Count);
			foreach (object point in route) points.Add(new[] { (double)latField.GetValue(point), (double)lonField.GetValue(point) });
			List<double[]> bent = Follow(CanalRoutes.Best(__instance, points));
			if (ReferenceEquals(bent, points)) return;
			// All made before the first change, so a fault leaves the route whole.
			List<object> made = bent.Select(p => pointCtor.Invoke(new object[] { p[0], p[1] })).ToList();
			route.Clear();
			foreach (object point in made) route.Add(point);
		}
		catch (Exception error) { Stop(error); }
	}

	// The route itself when it runs along none of them.
	internal static List<double[]> Follow(List<double[]> route)
	{
		foreach (Fairway fairway in fairways) route = Follow(route, fairway);
		return route;
	}

	private static List<double[]> Follow(List<double[]> route, Fairway way)
	{
		int first = -1, last = -1;
		double from = 0, to = 0;
		bool startsInside = false, endsInside = false;
		for (int i = 1; i < route.Count; i++)
		{
			double[] a = route[i - 1], b = route[i];
			if (Math.Abs(b[1] - a[1]) > 300) continue;      // over the map's edge (CanalRoutes)
			if (Math.Max(a[0], b[0]) < way.South || Math.Min(a[0], b[0]) > way.North || Math.Max(a[1], b[1]) < way.West || Math.Min(a[1], b[1]) > way.East) continue;
			int steps = Math.Max(1, (int)Math.Ceiling(Nm(way, a[0], a[1], b[0], b[1]) / StepNm));
			for (int j = 0; j <= steps; j++)
			{
				double t = (double)j / steps;
				double lat = a[0] + (b[0] - a[0]) * t, lon = a[1] + (b[1] - a[1]) * t;
				if (lat < way.South || lat > way.North || lon < way.West || lon > way.East || Nearest(way, lat, lon, out double along) > NearNm) continue;
				if (first < 0) { first = i; from = along; startsInside = i == 1 && j == 0; }
				last = i;
				to = along;
				endsInside = i == route.Count - 1 && j == steps;
			}
		}
		if (first < 0 || Math.Abs(to - from) < AlongNm) return route;
		double whole = way.At[way.At.Length - 1];
		bool forth = from < to;
		if (!startsInside && (forth ? from : whole - from) < MouthNm) from = forth ? 0 : whole;
		if (!endsInside && (forth ? whole - to : to) < MouthNm) to = forth ? whole : 0;
		// Turning points beside the strait are on its banks (the mod's cells
		// reach over them); the ones from the strait outward stay.
		Func<int, bool> clear = i => i == 0 || i == route.Count - 1 || Nearest(way, route[i][0], route[i][1], out _) > 2 * NearNm;
		var made = Enumerable.Range(0, first).Where(clear).Select(i => route[i]).ToList();
		made.Add(Place(way, from));
		IEnumerable<int> inside = Enumerable.Range(0, way.At.Length).Where(i => way.At[i] > Math.Min(from, to) + 0.1 && way.At[i] < Math.Max(from, to) - 0.1);
		made.AddRange((from < to ? inside : inside.Reverse()).Select(i => new[] { way.Lat[i], way.Lon[i] }));
		made.Add(Place(way, to));
		made.AddRange(Enumerable.Range(last, route.Count - last).Where(clear).Select(i => route[i]));
		// A route that starts or ends on the fairway has that point once.
		for (int i = made.Count - 2; i > 0; i--)
			if (Nm(way, made[i][0], made[i][1], made[i - 1][0], made[i - 1][1]) < 0.05 || Nm(way, made[i][0], made[i][1], made[made.Count - 1][0], made[made.Count - 1][1]) < 0.05) made.RemoveAt(i);
		return made;
	}

	private static double Nm(Fairway way, double lat, double lon, double lat2, double lon2)
	{
		double x = (lon2 - lon) * way.Wide, y = (lat2 - lat) * 60;
		return Math.Sqrt(x * x + y * y);
	}

	// Distance to the fairway, and how far along it that nearest place is.
	private static double Nearest(Fairway way, double lat, double lon, out double along)
	{
		double best = double.MaxValue;
		along = 0;
		for (int i = 1; i < way.At.Length; i++)
		{
			double x = (way.Lon[i] - way.Lon[i - 1]) * way.Wide, y = (way.Lat[i] - way.Lat[i - 1]) * 60, size = way.At[i] - way.At[i - 1];
			double t = Math.Max(0, Math.Min(1, ((lon - way.Lon[i - 1]) * way.Wide * x + (lat - way.Lat[i - 1]) * 60 * y) / (size * size)));
			double off = Nm(way, lat, lon, way.Lat[i - 1] + (way.Lat[i] - way.Lat[i - 1]) * t, way.Lon[i - 1] + (way.Lon[i] - way.Lon[i - 1]) * t);
			if (off < best) { best = off; along = way.At[i - 1] + size * t; }
		}
		return best;
	}

	private static double[] Place(Fairway way, double along)
	{
		int i = 1;
		while (i < way.At.Length - 1 && way.At[i] < along) i++;
		double t = (along - way.At[i - 1]) / (way.At[i] - way.At[i - 1]);
		return new[] { way.Lat[i - 1] + (way.Lat[i] - way.Lat[i - 1]) * t, way.Lon[i - 1] + (way.Lon[i] - way.Lon[i - 1]) * t };
	}

	private static Fairway Read(double[] numbers)
	{
		int count = numbers.Length / 2;
		var way = new Fairway { Lat = new double[count], Lon = new double[count], At = new double[count] };
		for (int i = 0; i < count; i++) { way.Lat[i] = numbers[2 * i]; way.Lon[i] = numbers[2 * i + 1]; }
		way.Wide = 60 * Math.Cos(way.Lat.Average() * Math.PI / 180);
		for (int i = 1; i < count; i++) way.At[i] = way.At[i - 1] + Nm(way, way.Lat[i - 1], way.Lon[i - 1], way.Lat[i], way.Lon[i]);
		way.South = way.Lat.Min() - NearNm / 60;
		way.North = way.Lat.Max() + NearNm / 60;
		way.West = way.Lon.Min() - NearNm / way.Wide;
		way.East = way.Lon.Max() + NearNm / way.Wide;
		return way;
	}
}
