using System;
using System.Collections.Generic;
using System.Linq;

namespace Mno.Ground;

// The roads as a map draws them: squares of the globe, each with as few and as
// long lines as its roads make, finer the closer one looks. Motorways alone
// from far off, then the main roads, then every road.
internal sealed class RoadTiles
{
    internal sealed class Line { internal int Class; internal float[] Lat, Lon; }

    internal static readonly double[] From = { 22, 80, 150 };  // pixels a degree from which each level is drawn
    private static readonly double[] Wide = { 12, 6, 4 };    // the squares, in degrees
    private static readonly double[] Loose = { 0.04, 0.012, 0.004 }, // how far a line may cut a corner, in degrees: under a pixel
        Short = { 0.16, 0.09, 0 };                            // a line no longer than this, four pixels, is left out
    private static readonly int[] Least = { 0, 1, 3 };        // the smallest class of road

    private readonly GroundRoads net;
    private readonly Dictionary<int, List<int>>[] square = new Dictionary<int, List<int>>[3];
    private readonly Dictionary<(int, int), List<Line>> made = new Dictionary<(int, int), List<Line>>();

    internal RoadTiles(GroundRoads roads) { net = roads; }

    internal static int Level(double pixelsADegree, bool all) => pixelsADegree < From[0] ? -1 : pixelsADegree < From[1] ? 0 : pixelsADegree < From[2] || !all ? 1 : 2;

    // The squares within so many degrees of a point, up and down and, at that latitude, to the sides.
    internal static List<int> Around(int level, double lat, double lon, double high, double wide)
    {
        double d = Wide[level], side = Math.Min(180, wide / Math.Max(0.15, Math.Cos(Math.Min(85, Math.Abs(lat)) * Math.PI / 180)));
        int across = (int)(360 / d); var found = new List<int>();
        for (int y = (int)Math.Floor((Math.Max(-90, lat - high) + 90) / d); y <= (int)Math.Floor((Math.Min(89.99, lat + high) + 90) / d); y++)
            for (int x = (int)Math.Floor((lon - side + 540) / d), n = 0; x <= (int)Math.Floor((lon + side + 540) / d) && n < across; x++, n++) found.Add(y * 1000 + (x % across + across) % across);
        return found;
    }

    private static int Square(int level, double lat, double lon) { double d = Wide[level]; return (int)Math.Floor((lat + 90) / d) * 1000 + (int)Math.Floor((lon + 540) / d) % (int)(360 / d); }

    internal List<Line> Of(int level, int where)
    {
        if (made.TryGetValue((level, where), out var lines)) return lines;
        if (square[level] == null)
        {
            var into = square[level] = new Dictionary<int, List<int>>();
            foreach (var r in net.Roads)
            {
                if (r.Class > Least[level]) continue;
                int mid = r.Lat.Length / 2, at = Square(level, r.Lat[mid], r.Lon[mid]);
                if (!into.TryGetValue(at, out var list)) into[at] = list = new List<int>();
                list.Add(r.Number);
            }
        }
        lines = new List<Line>();
        if (square[level].TryGetValue(where, out var roads)) foreach (var of in roads.GroupBy(n => net.Roads[n].Class).OrderByDescending(g => g.Key)) Chain(of.ToList(), Loose[level], Short[level], lines);
        return made[(level, where)] = lines;
    }

    // Roads that meet are drawn in one line; at a crossing it goes on with the one that bends least.
    private void Chain(List<int> roads, double loose, double least, List<Line> into)
    {
        var meet = new Dictionary<int, List<int>>(); var left = new HashSet<int>(roads);
        void At(int node, int road) { if (!meet.TryGetValue(node, out var l)) meet[node] = l = new List<int>(); l.Add(road); }
        foreach (int n in roads) { At(net.Roads[n].A, n); At(net.Roads[n].B, n); }
        // Ends first, so a line does not begin in the middle of one.
        foreach (int first in roads.OrderBy(n => Math.Min(meet[net.Roads[n].A].Count, meet[net.Roads[n].B].Count)))
        {
            if (!left.Remove(first)) continue;
            var r = net.Roads[first]; bool back = meet[r.A].Count > meet[r.B].Count;
            var lat = new List<float>(); var lon = new List<float>(); int node = Add(r, back, lat, lon);
            while (true)
            {
                int next = -1; double best = -0.2; // no sharp turns
                int c = lat.Count; double dx = Turn(lon[c - 1] - lon[c - 2]), dy = lat[c - 1] - lat[c - 2];
                foreach (int n in meet[node])
                {
                    if (!left.Contains(n)) continue;
                    var q = net.Roads[n]; bool b = q.A != node; int p = b ? q.Lat.Length - 1 : 0, s = b ? p - 1 : 1;
                    double ex = Turn(q.Lon[s] - q.Lon[p]), ey = q.Lat[s] - q.Lat[p], l = Math.Sqrt((dx * dx + dy * dy) * (ex * ex + ey * ey)), same = l <= 0 ? 0 : (dx * ex + dy * ey) / l;
                    if (same > best) { best = same; next = n; }
                }
                if (next < 0) break;
                left.Remove(next); node = Add(net.Roads[next], net.Roads[next].A != node, lat, lon);
            }
            double whole = 0; for (int i = 1; i < lat.Count && whole <= least; i++) whole += Math.Sqrt(Math.Pow(lat[i] - lat[i - 1], 2) + Math.Pow(Turn(lon[i] - lon[i - 1]) * Math.Cos(lat[i] * Math.PI / 180), 2));
            if (whole <= least && least > 0) continue;
            var keep = Thin(lat, lon, loose);
            into.Add(new Line { Class = r.Class, Lat = keep.Select(i => lat[i]).ToArray(), Lon = keep.Select(i => lon[i]).ToArray() });
        }
    }

    private static int Add(GroundRoads.Road r, bool back, List<float> lat, List<float> lon)
    {
        for (int i = lat.Count == 0 ? 0 : 1; i < r.Lat.Length; i++) { int j = back ? r.Lat.Length - 1 - i : i; lat.Add(r.Lat[j]); lon.Add(r.Lon[j]); }
        return back ? r.A : r.B;
    }

    private static double Turn(double d) => d > 180 ? d - 360 : d < -180 ? d + 360 : d;

    // Only the points a line needs to stay that near to what it was.
    private static List<int> Thin(List<float> lat, List<float> lon, double loose)
    {
        var keep = new bool[lat.Count]; keep[0] = keep[lat.Count - 1] = true;
        var todo = new Stack<(int, int)>(); todo.Push((0, lat.Count - 1));
        while (todo.Count > 0)
        {
            var (a, b) = todo.Pop(); if (b - a < 2) continue;
            double w = Math.Cos(lat[a] * Math.PI / 180), dx = Turn(lon[b] - lon[a]) * w, dy = lat[b] - lat[a], l = dx * dx + dy * dy, far = loose * loose; int at = -1;
            for (int i = a + 1; i < b; i++)
            {
                double px = Turn(lon[i] - lon[a]) * w, py = lat[i] - lat[a], t = l <= 0 ? 0 : Math.Max(0, Math.Min(1, (px * dx + py * dy) / l)), ex = px - t * dx, ey = py - t * dy, d = ex * ex + ey * ey;
                if (d > far) { far = d; at = i; }
            }
            if (at < 0) continue;
            keep[at] = true; todo.Push((a, at)); todo.Push((at, b));
        }
        var found = new List<int>(); for (int i = 0; i < keep.Length; i++) if (keep[i]) found.Add(i);
        return found;
    }
}
