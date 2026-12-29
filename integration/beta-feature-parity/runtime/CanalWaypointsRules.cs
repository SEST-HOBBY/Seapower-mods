using System;
using System.Collections.Generic;
using System.Linq;

namespace Sest.RuntimeFixes;

// The turns a ship makes through a canal or strait in a battle, and the file its
// formation goes through in. Without the game: CanalWaypoints.cs is the rest.
//
// A ship in a battle goes straight from waypoint to waypoint. When the straight way
// to where it is sent crosses land and there is a way by one of the passages
// (StraitsData.Turns), that way is searched here: over open water on a grid laid from
// the ship to its destination, along a passage on its own turning points. Only the
// turns are given back; an order that needs no passage is not touched.

internal sealed class PilotWay
{
	internal string Name;
	internal double[] Lat, Lon;
}

internal sealed class PilotTurn
{
	internal double Lat, Lon;
	internal string Passage;    // null: on the way to one
}

internal static class CanalPilot
{
	// Nautical miles. Beside: water because a passage lies there, whatever the coarse
	// heights say (its channel is 0.27 to each side). Room: to each side of a leg over open water.
	internal const double Beside = 0.15, Room = 0.25, InIt = 0.5;
	private const double Sample = 0.15, Start = 0.3, End = 0.5;
	private const int MostSteps = 16000;

	internal static PilotWay[] Ways(bool straits, bool canals)
	{
		return Enumerable.Range(0, StraitsData.Turns.Length)
			.Where(i => i < StraitsData.Fairways.Length ? straits : canals)
			.Select(i => Way(StraitsData.TurnNames[i], StraitsData.Turns[i])).ToArray();
	}

	internal static PilotWay Way(string name, double[] numbers)
	{
		int[] at = Enumerable.Range(0, numbers.Length / 2).ToArray();
		return new PilotWay { Name = name, Lat = at.Select(i => numbers[2 * i]).ToArray(), Lon = at.Select(i => numbers[2 * i + 1]).ToArray() };
	}

	internal static double Nm(double lat, double lon, double lat2, double lon2)
	{
		double x = Turn(lon2 - lon) * 60 * Math.Cos((lat + lat2) * Math.PI / 360), y = (lat2 - lat) * 60;
		return Math.Sqrt(x * x + y * y);
	}

	private static double Turn(double degrees) => degrees > 180 ? degrees - 360 : degrees < -180 ? degrees + 360 : degrees;

	// Distance to a leg, and the share of it at the nearest place.
	internal static double ToLeg(double lat, double lon, double lat1, double lon1, double lat2, double lon2, out double share)
	{
		double wide = 60 * Math.Cos(lat * Math.PI / 180);
		double x = Turn(lon2 - lon1) * wide, y = (lat2 - lat1) * 60, px = Turn(lon - lon1) * wide, py = (lat - lat1) * 60, size = x * x + y * y;
		share = size == 0 ? 0 : Math.Max(0, Math.Min(1, (px * x + py * y) / size));
		x = px - x * share;
		y = py - y * share;
		return Math.Sqrt(x * x + y * y);
	}

	// Distance to a passage, and the turning point before the nearest place.
	internal static double ToWay(PilotWay way, double lat, double lon, out int leg)
	{
		double best = double.MaxValue;
		leg = 0;
		for (int i = 0; i < way.Lat.Length - 1; i++)
		{
			double off = ToLeg(lat, lon, way.Lat[i], way.Lon[i], way.Lat[i + 1], way.Lon[i + 1], out _);
			if (off < best) { best = off; leg = i; }
		}
		return best;
	}

	// The turns between the two places, or null when no passage is needed or none leads there.
	// dry: whether the battle's ground is too high for a ship at a place.
	internal static List<PilotTurn> Plan(double lat, double lon, double lat2, double lon2, PilotWay[] all, Func<double, double, bool> dry)
	{
		double straight = Nm(lat, lon, lat2, lon2), most = Math.Max(2 * straight, straight + 60);
		if (!(straight > 0.5) || straight > 3000) return null;
		PilotWay[] ways = all.Where(w => Enumerable.Range(0, w.Lat.Length).Any(i => Nm(lat, lon, w.Lat[i], w.Lon[i]) + Nm(w.Lat[i], w.Lon[i], lat2, lon2) <= most)).ToArray();
		if (ways.Length == 0) return null;
		var water = new Water { Ways = ways, Dry = dry };
		if (water.Clear(lat, lon, lat2, lon2, 0, Start, End)) return null;
		List<Node> path = new Search(water, lat, lon, lat2, lon2, most).Run();
		return path == null ? null : Pulled(path, water);
	}

	private sealed class Node
	{
		internal double Lat, Lon;
		internal int Way = -1, At;
	}

	private sealed class Water
	{
		internal PilotWay[] Ways;
		internal Func<double, double, bool> Dry;

		internal bool Closed(double lat, double lon)
		{
			return Dry(lat, lon) && !Ways.Any(w => ToWay(w, lat, lon, out _) < Beside);
		}

		// Whether a ship can go straight, with room to each side; the first and last miles are not asked about.
		internal bool Clear(double lat, double lon, double lat2, double lon2, double room, double start = 0, double end = 0)
		{
			double far = Nm(lat, lon, lat2, lon2), across = Turn(lon2 - lon);
			int steps = Math.Max(1, (int)Math.Ceiling(far / Sample));
			double wide = 60 * Math.Cos((lat + lat2) * Math.PI / 360);
			double sideLat = far == 0 ? 0 : -across * wide / far * room / 60, sideLon = far == 0 ? 0 : (lat2 - lat) * 60 / far * room / wide;
			for (int i = 0; i <= steps; i++)
			{
				double t = (double)i / steps, gone = far * t;
				if (gone < start || far - gone < end) continue;
				double y = lat + (lat2 - lat) * t, x = lon + across * t;
				if (Closed(y, x)) return false;
				// Room is only asked for in open water; a passage has its own.
				if (room > 0 && (Dry(y + sideLat, x + sideLon) || Dry(y - sideLat, x - sideLon)) && !Ways.Any(w => ToWay(w, y, x, out _) < Beside)) return false;
			}
			return true;
		}
	}

	// A* over a grid of open water and the turning points of the passages.
	private sealed class Search
	{
		private readonly Water water;
		private readonly double lat, lon, lat2, lon2, most, step, stepLat, stepLon;
		private readonly bool endDry;
		private readonly Dictionary<long, bool> open = new Dictionary<long, bool>();
		private readonly Dictionary<long, List<Node>> near = new Dictionary<long, List<Node>>();

		internal Search(Water water, double lat, double lon, double lat2, double lon2, double most)
		{
			this.water = water;
			this.lat = lat; this.lon = lon; this.lat2 = lat2; this.lon2 = lon2; this.most = most;
			step = Math.Max(0.4, Math.Min(2, most / 140));
			stepLat = step / 60;
			stepLon = step / (60 * Math.Max(0.05, Math.Cos((lat + lat2) * Math.PI / 360)));
			endDry = water.Closed(lat2, lon2);
			for (int w = 0; w < water.Ways.Length; w++)
				for (int i = 0; i < water.Ways[w].Lat.Length; i++)
				{
					Node node = Point(w, i);
					long cell = Key((int)Math.Round((node.Lat - lat) / stepLat), (int)Math.Round(Turn(node.Lon - lon) / stepLon));
					for (int dy = -1; dy <= 1; dy++)
						for (int dx = -1; dx <= 1; dx++)
						{
							long key = Key(Row(cell) + dy, Column(cell) + dx);
							if (!near.TryGetValue(key, out List<Node> there)) near[key] = there = new List<Node>();
							there.Add(node);
						}
				}
		}

		private static long Key(int row, int column) => ((long)row << 32) | (uint)column;
		private static int Row(long key) => (int)(key >> 32);
		private static int Column(long key) => (int)key;
		// Turning points: rows no grid of 3,000 miles has.
		private static long Key(Node node) => node.Way < 0 ? Key((int)node.Lat, (int)node.Lon) : Key(1000000 + node.Way, node.At);

		private Node Point(int way, int at) => new Node { Way = way, At = at, Lat = water.Ways[way].Lat[at], Lon = water.Ways[way].Lon[at] };
		private Node Cell(long key) => new Node { Lat = lat + Row(key) * stepLat, Lon = Turn(lon + Column(key) * stepLon) };

		private bool Open(long key)
		{
			if (!open.TryGetValue(key, out bool is_))
			{
				Node c = Cell(key);
				double a = Room / 60, b = Room / step * stepLon;
				open[key] = is_ = Math.Abs(c.Lat) < 89 && !water.Dry(c.Lat, c.Lon) && !water.Dry(c.Lat + a, c.Lon) && !water.Dry(c.Lat - a, c.Lon)
					&& !water.Dry(c.Lat, c.Lon + b) && !water.Dry(c.Lat, c.Lon - b);
			}
			return is_;
		}

		internal List<Node> Run()
		{
			var best = new Dictionary<long, double>();
			var from = new Dictionary<long, long>();
			var nodes = new Dictionary<long, Node>();
			var queue = new Heap();
			long start = Key(0, 0), goal = long.MaxValue;
			nodes[start] = new Node { Lat = lat, Lon = lon };
			nodes[goal] = new Node { Lat = lat2, Lon = lon2 };
			best[start] = 0;
			queue.Add(Nm(lat, lon, lat2, lon2), start);
			// Ends inside a passage: the turning points to each side of them.
			var last = new Dictionary<long, double>();
			for (int w = 0; w < water.Ways.Length; w++)
				if (ToWay(water.Ways[w], lat2, lon2, out int leg) < InIt)
					foreach (int i in new[] { leg, leg + 1 }) last[Key(Point(w, i))] = Nm(water.Ways[w].Lat[i], water.Ways[w].Lon[i], lat2, lon2);

			void Reach(long at, long to, Func<Node> make, double cost)
			{
				double sum = best[at] + cost;
				if (best.TryGetValue(to, out double had) && had <= sum) return;
				if (!nodes.TryGetValue(to, out Node node)) nodes[to] = node = make();
				double whole = sum + Nm(node.Lat, node.Lon, lat2, lon2);
				if (whole > most) return;
				best[to] = sum;
				from[to] = at;
				queue.Add(whole, to);
			}

			var done = new HashSet<long>();
			for (int steps = 0; steps < MostSteps && queue.Take(out long at);)
			{
				if (at == goal) return Path(from, nodes, start, goal);
				if (!done.Add(at)) continue;
				steps++;
				Node here = nodes[at];
				if (last.TryGetValue(at, out double rest)) Reach(at, goal, null, rest);
				if (at == start)
					for (int w = 0; w < water.Ways.Length; w++)
						if (ToWay(water.Ways[w], lat, lon, out int leg) < InIt)
							foreach (int i in new[] { leg, leg + 1 })
							{
								Node node = Point(w, i);
								Reach(at, Key(node), () => node, Nm(lat, lon, node.Lat, node.Lon));
							}
				if (here.Way >= 0)
				{
					foreach (int i in new[] { here.At - 1, here.At + 1 })
						if (i >= 0 && i < water.Ways[here.Way].Lat.Length)
						{
							Node node = Point(here.Way, i);
							Reach(at, Key(node), () => node, Nm(here.Lat, here.Lon, node.Lat, node.Lon));
						}
					long cell = Key((int)Math.Round((here.Lat - lat) / stepLat), (int)Math.Round(Turn(here.Lon - lon) / stepLon));
					for (int dy = -1; dy <= 1; dy++)
						for (int dx = -1; dx <= 1; dx++) ToCell(Key(Row(cell) + dy, Column(cell) + dx));
				}
				else
				{
					for (int dy = -1; dy <= 1; dy++)
						for (int dx = -1; dx <= 1; dx++)
							if (dy != 0 || dx != 0) ToCell(Key(Row(at) + dy, Column(at) + dx));
					if (near.TryGetValue(at, out List<Node> points))
						foreach (Node node in points)
							if (water.Clear(here.Lat, here.Lon, node.Lat, node.Lon, 0)) Reach(at, Key(node), () => node, Nm(here.Lat, here.Lon, node.Lat, node.Lon));
					// A place on land, or closer to it than the grid goes, is reached beside it.
					double left = Nm(here.Lat, here.Lon, lat2, lon2);
					if (left < 1.5 * step && (endDry || water.Clear(here.Lat, here.Lon, lat2, lon2, 0, 0, End))) Reach(at, goal, null, left);
				}

				void ToCell(long key)
				{
					if (done.Contains(key) || !Open(key)) return;
					Node cell = Cell(key);
					if (!water.Closed((here.Lat + cell.Lat) / 2, here.Lon + Turn(cell.Lon - here.Lon) / 2)) Reach(at, key, () => cell, Nm(here.Lat, here.Lon, cell.Lat, cell.Lon));
				}
			}
			return null;
		}

		private static List<Node> Path(Dictionary<long, long> from, Dictionary<long, Node> nodes, long start, long goal)
		{
			var path = new List<Node>();
			for (long at = goal; ; at = from[at])
			{
				path.Add(nodes[at]);
				if (at == start) break;
			}
			path.Reverse();
			return path;
		}
	}

	private sealed class Heap
	{
		private readonly List<KeyValuePair<double, long>> items = new List<KeyValuePair<double, long>>();

		internal void Add(double cost, long key)
		{
			items.Add(new KeyValuePair<double, long>(cost, key));
			for (int i = items.Count - 1; i > 0 && items[(i - 1) / 2].Key > items[i].Key; i = (i - 1) / 2) Swap(i, (i - 1) / 2);
		}

		internal bool Take(out long key)
		{
			key = 0;
			if (items.Count == 0) return false;
			key = items[0].Value;
			items[0] = items[items.Count - 1];
			items.RemoveAt(items.Count - 1);
			for (int i = 0; ;)
			{
				int least = i;
				for (int child = 2 * i + 1; child <= 2 * i + 2; child++)
					if (child < items.Count && items[child].Key < items[least].Key) least = child;
				if (least == i) return true;
				Swap(i, least);
				i = least;
			}
		}

		private void Swap(int a, int b)
		{
			KeyValuePair<double, long> held = items[a];
			items[a] = items[b];
			items[b] = held;
		}
	}

	// Null when the path uses no passage. Its turning points stay; before, between and after
	// them the grid's steps become as few straight legs as the water allows.
	private static List<PilotTurn> Pulled(List<Node> path, Water water)
	{
		int end = path.Count - 1;
		var runs = new List<int[]>();
		for (int i = 1; i < end; i++)
		{
			int last = i;
			while (path[i].Way >= 0 && last + 1 < end && path[last + 1].Way == path[i].Way) last++;
			// A single turning point is one only for a ship that is in the passage already, or stays there.
			if (last > i || path[i].Way >= 0 && (i == 1 || i == end - 1)) runs.Add(new[] { i, last });
			i = last;
		}
		if (runs.Count == 0) return null;
		var made = new List<Node> { path[0] };
		int from = 1;
		for (int r = 0; r < runs.Count; r++)
		{
			int first = runs[r][0], last = runs[r][1];
			Node before = made[made.Count - 1], after = path[r + 1 < runs.Count ? runs[r + 1][0] : end];
			List<Node> between = path.GetRange(from, first - from);
			from = last + 1;
			// Join it, and leave it, where the open water lets a ship.
			while (first < last && water.Clear(before.Lat, before.Lon, path[first + 1].Lat, path[first + 1].Lon, Room, r == 0 ? Start : 0)) { first++; between.Clear(); }
			while (first < last && water.Clear(path[last - 1].Lat, path[last - 1].Lon, after.Lat, after.Lon, Room, 0, r + 1 == runs.Count ? End : 0)) last--;
			Legs(made, between, path[first], water, false);
			made.AddRange(path.GetRange(first + 1, last - first));
		}
		Legs(made, path.GetRange(from, end - from), path[end], water, true);
		return made.Skip(1).Take(made.Count - 2).Select(n => new PilotTurn { Lat = n.Lat, Lon = n.Lon, Passage = n.Way < 0 ? null : water.Ways[n.Way].Name }).ToList();
	}

	// From the last point made to another, by as few of the grid's steps between them as the water allows.
	private static void Legs(List<Node> made, List<Node> between, Node to, Water water, bool end)
	{
		var points = new List<Node>(between) { to };
		for (int at = 0; at < points.Count;)
		{
			Node here = made[made.Count - 1];
			int next = points.Count - 1;
			while (next > at && !water.Clear(here.Lat, here.Lon, points[next].Lat, points[next].Lon, Room, made.Count == 1 ? Start : 0, end && next == points.Count - 1 ? End : 0)) next--;
			made.Add(points[next]);
			at = next + 1;
		}
	}
}

// A formation in single file: its leader goes from turn to turn, and each of the others is
// kept on the way the leader has gone (or will go, for those ahead of it), half a mile apart.
internal sealed class CanalFile
{
	internal const double Apart = 0.5;
	private const double Crumb = 0.1, Far = 20;

	private readonly PilotWay[] ways;
	private readonly List<double[]> trail = new List<double[]>();      // the leader's own way, oldest first
	private List<double[]> ahead = new List<double[]>();
	private readonly Dictionary<object, int> places = new Dictionary<object, int>();
	private double[] leader;

	internal bool Formed;

	internal CanalFile(PilotWay[] ways) { this.ways = ways; }

	internal static bool IsTurn(PilotWay[] ways, double lat, double lon)
	{
		foreach (PilotWay way in ways)
			for (int i = 0; i < way.Lat.Length; i++)
				if (Math.Abs(way.Lat[i] - lat) < 1e-4 && Math.Abs(way.Lon[i] - lon) < 1e-4) return true;
		return false;
	}

	private bool InPassage(double[] at) => ways.Any(w => CanalPilot.ToWay(w, at[0], at[1], out _) < CanalPilot.InIt);

	// Where the leader is now.
	internal void Move(double lat, double lon)
	{
		leader = new[] { lat, lon };
		if (trail.Count == 0 || Nm(trail[trail.Count - 1], leader) >= Crumb) trail.Add(new[] { lat, lon, InPassage(leader) ? 1 : 0 });
		if (trail.Count > 8000) trail.RemoveRange(0, 1000);
	}

	// Where the leader is sent, and where the others are. True when the file forms or ends.
	internal bool Look(List<double[]> waypoints, IEnumerable<KeyValuePair<object, double[]>> others)
	{
		ahead = waypoints;
		Dictionary<object, double[]> ships = others.ToDictionary(s => s.Key, s => s.Value);
		// Time to fall in: two miles, and more for a wide formation.
		double form = Math.Min(12, 2 + 1.5 * ships.Values.Select(s => Nm(s, leader)).Where(d => d < 30).DefaultIfEmpty(0).Max());
		bool within = InPassage(leader) && ahead.Any(p => IsTurn(ways, p[0], p[1]));
		if (!Formed)
		{
			if (!within && !Near(form)) return false;
			Formed = true;
			Order(ships);
			return true;
		}
		foreach (object lost in places.Keys.Where(s => !ships.ContainsKey(s)).ToList()) places.Remove(lost);
		if (within || InPassage(leader) || Near(form + 1))
		{
			if (ships.Keys.Any(s => !places.ContainsKey(s))) Order(ships);
			return false;
		}
		// The leader is through: each of the others goes back to its station once it is out as well.
		foreach (object ship in places.Keys.ToList())
			if (!InPassage(ships[ship]) && !Between(ships[ship])) places.Remove(ship);
		Formed = places.Count > 0;
		return !Formed;
	}

	// The order they are in already. Those well ahead of the leader stay ahead: it would run them down otherwise.
	private void Order(Dictionary<object, double[]> ships)
	{
		places.Clear();
		var order = ships.Select(s => new KeyValuePair<object, double>(s.Key, Along(s.Value[0], s.Value[1], out _))).ToList();
		int place = 0;
		foreach (KeyValuePair<object, double> ship in order.Where(s => s.Value > Apart).OrderBy(s => s.Value)) places[ship.Key] = ++place;
		place = 0;
		foreach (KeyValuePair<object, double> ship in order.Where(s => s.Value <= Apart).OrderByDescending(s => s.Value)) places[ship.Key] = --place;
	}

	// Whether a passage lies between a ship and its leader, on the way the leader came.
	private bool Between(double[] at)
	{
		int near = Enumerable.Range(0, trail.Count).OrderBy(i => Nm(trail[i], at)).First();
		return trail.Skip(near).Any(p => p[2] > 0);
	}

	// A turn of a passage within some miles along the leader's way.
	private bool Near(double miles)
	{
		double gone = 0;
		double[] last = leader;
		foreach (double[] point in ahead)
		{
			gone += Nm(last, point);
			last = point;
			if (gone > miles) return false;
			if (IsTurn(ways, point[0], point[1])) return true;
		}
		return false;
	}

	// Where a ship of the formation steers, or null when it is not in the file.
	internal double[] Place(object ship, double lat, double lon)
	{
		if (!Formed || leader == null || !places.TryGetValue(ship, out int place)) return null;
		double slot = place * Apart, own = Along(lat, lon, out double off);
		// Inside a passage a ship too far ahead of its place goes on with the leader's speed:
		// turning back or stopping there is what puts it on the bank.
		if (own > slot + 0.1 && off < CanalPilot.InIt && InPassage(new[] { lat, lon })) return At(own + 0.1);
		// A ship far behind its place follows the way itself, not the straight line across the bends.
		if (slot - own > 0.6 && off < 0.4) return At(own + 0.4);
		return At(slot);
	}

	// Miles along the leader's way from the leader: behind it below zero.
	internal double Along(double lat, double lon, out double off)
	{
		off = double.MaxValue;
		double found = 0, gone = 0;
		double[] last = leader;
		foreach (double[] point in Ahead())
		{
			double size = Nm(last, point), away = CanalPilot.ToLeg(lat, lon, last[0], last[1], point[0], point[1], out double share);
			if (away < off) { off = away; found = gone + size * share; }
			gone += size;
			last = point;
			if (gone > Far) break;
		}
		gone = 0;
		last = leader;
		foreach (double[] point in Behind())
		{
			double size = Nm(last, point), away = CanalPilot.ToLeg(lat, lon, last[0], last[1], point[0], point[1], out double share);
			if (away < off - 1e-9) { off = away; found = -gone - size * share; }
			gone += size;
			last = point;
			if (gone > Far) break;
		}
		return found;
	}

	internal double[] At(double miles)
	{
		double left = Math.Abs(miles);
		double[] last = leader, before = null;
		foreach (double[] point in miles >= 0 ? Ahead() : Behind())
		{
			double size = Nm(last, point);
			if (size >= left && size > 0) return Between(last, point, left / size);
			left -= size;
			if (size > 0) before = last;
			last = point;
		}
		// Past the end of the way: straight on.
		double leg = before == null ? 0 : Nm(before, last);
		return leg == 0 ? last : Between(before, last, 1 + left / leg);
	}

	private static double[] Between(double[] a, double[] b, double t) => new[] { a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t };

	private IEnumerable<double[]> Ahead() => ahead;

	// The leader's trail back from it; from its first point on, the passage it began in, or straight astern.
	private IEnumerable<double[]> Behind()
	{
		for (int i = trail.Count - 1; i >= 0; i--) yield return trail[i];
		if (trail.Count == 0) yield break;
		double[] first = trail[0], next = trail.Count > 1 ? trail[Math.Min(trail.Count - 1, 10)] : ahead.Count > 0 ? ahead[0] : null;
		if (next == null) yield break;
		double north = (next[0] - first[0]) * 60, east = (next[1] - first[1]) * 60 * Math.Cos(first[0] * Math.PI / 180), size = Math.Sqrt(north * north + east * east);
		if (size < 1e-6) yield break;
		foreach (PilotWay way in ways)
		{
			if (CanalPilot.ToWay(way, first[0], first[1], out int leg) >= CanalPilot.InIt) continue;
			double up = (way.Lat[leg + 1] - way.Lat[leg]) * 60 * north + (way.Lon[leg + 1] - way.Lon[leg]) * 60 * Math.Cos(first[0] * Math.PI / 180) * east;
			double[] last = first;
			if (up > 0) for (int i = leg; i >= 0; i--) yield return last = new[] { way.Lat[i], way.Lon[i] };
			else for (int i = leg + 1; i < way.Lat.Length; i++) yield return last = new[] { way.Lat[i], way.Lon[i] };
			yield break;
		}
		yield return new[] { first[0] - north / size * 30 / 60, first[1] - east / size * 30 / 60 / Math.Cos(first[0] * Math.PI / 180) };
	}

	private static double Nm(double[] a, double[] b) => CanalPilot.Nm(a[0], a[1], b[0], b[1]);
}
