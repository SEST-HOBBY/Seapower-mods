using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace Mno.Ground;

// The roads of the world as one network, and the way a column takes through it.
// The file is made by integration/ground-war/data/roads.py from Natural Earth
// (public domain). Nothing here knows the game or Dynamic Campaign Mod: who may
// drive where, and which bridge is down, is asked of the caller.
internal sealed class GroundRoads
{
    internal const string Magic = "MNOROAD1";
    internal sealed class Country { internal string Code, Name, Nation; }
    internal sealed class Road
    {
        internal int Number, A, B, Class, Metres, Country, FirstBridge, Bridges;
        internal bool Steep;
        internal float[] Lat, Lon; // the whole line, both ends with it
        internal double Km => Metres / 1000.0;
    }
    internal sealed class Bridge { internal int Number, Road, Along, Wide; internal double Lat, Lon; internal string River, Town; internal string Name => River + " bridge" + (Town.Length == 0 ? "" : ", " + Town); }
    // A point on the network: so many metres along that road, and how far off it lies.
    internal struct Spot { internal int Road; internal double Along, OffKm, Lat, Lon; }
    internal struct Leg { internal int Road; internal double From, To; } // metres along the road, either way
    internal sealed class Way { internal double Km, Hours, Waits; internal readonly List<Leg> Legs = new List<Leg>(); internal readonly List<int> Crossed = new List<int>(); internal double OffKm; }

    internal Country[] Countries;
    internal double[] NodeLat, NodeLon;
    internal Road[] Roads;
    internal Bridge[] Spans;
    private int[] first, links; // the roads that meet at each node
    private readonly Dictionary<int, List<int>> cells = new Dictionary<int, List<int>>();

    // ---- Reading -----------------------------------------------------------------------

    private byte[] data; private int at;
    private int N() { int value = 0, shift = 0; while (true) { byte b = data[at++]; value |= (b & 0x7F) << shift; if (b < 0x80) return value; shift += 7; if (shift > 28) throw new InvalidDataException("damaged road file"); } }
    private int S() { int n = N(); return (n & 1) == 0 ? n >> 1 : -((n + 1) >> 1); }
    private string T() { int n = N(); string s = Encoding.ASCII.GetString(data, at, n); at += n; return s; }

    internal static GroundRoads Read(byte[] file)
    {
        if (file.Length < 12 || Encoding.ASCII.GetString(file, 0, 8) != Magic) throw new InvalidDataException("not a road file");
        var r = new GroundRoads { data = new byte[BitConverter.ToInt32(file, 8)] };
        using (var packed = new DeflateStream(new MemoryStream(file, 12, file.Length - 12), CompressionMode.Decompress))
            for (int have = 0, n; have < r.data.Length; have += n) if ((n = packed.Read(r.data, have, r.data.Length - have)) == 0) throw new InvalidDataException("road file ends early");
        r.Take();
        r.data = null;
        r.Index();
        return r;
    }

    private void Take()
    {
        const double step = 1e-4;
        Countries = new Country[N()];
        for (int i = 0; i < Countries.Length; i++) Countries[i] = new Country { Code = T(), Name = T(), Nation = T() };
        var names = new string[N()];
        for (int i = 0; i < names.Length; i++) names[i] = T();
        int nodes = N();
        NodeLat = new double[nodes]; NodeLon = new double[nodes];
        var xs = new int[nodes]; var ys = new int[nodes];
        for (int i = 0, x = 0, y = 0; i < nodes; i++) { xs[i] = x += S(); ys[i] = y += S(); NodeLon[i] = x * step; NodeLat[i] = y * step; }
        Roads = new Road[N()];
        for (int i = 0, last = 0; i < Roads.Length; i++)
        {
            int a = last += S(), b = a + S(), kind = N();
            var road = Roads[i] = new Road { Number = i, A = a, B = b, Class = kind & 3, Steep = (kind & 4) != 0, Country = N(), Metres = N() };
            int points = N();
            road.Lat = new float[points + 2]; road.Lon = new float[points + 2];
            int x = xs[a], y = ys[a];
            road.Lon[0] = (float)(x * step); road.Lat[0] = (float)(y * step);
            for (int j = 1; j <= points; j++) { x += S(); y += S(); road.Lon[j] = (float)(x * step); road.Lat[j] = (float)(y * step); }
            road.Lon[points + 1] = (float)NodeLon[b]; road.Lat[points + 1] = (float)NodeLat[b];
        }
        Spans = new Bridge[N()];
        for (int i = 0, road = 0; i < Spans.Length; i++)
        {
            road += N();
            Spans[i] = new Bridge { Number = i, Road = road, Along = N(), Lon = S() * step, Lat = S() * step, River = names[N()], Town = names[N()], Wide = N() };
            if (Roads[road].Bridges++ == 0) Roads[road].FirstBridge = i;
        }
        if (at != data.Length) throw new InvalidDataException("damaged road file");
    }

    private void Index()
    {
        first = new int[NodeLat.Length + 1];
        foreach (var r in Roads) { first[r.A + 1]++; first[r.B + 1]++; }
        for (int i = 1; i < first.Length; i++) first[i] += first[i - 1];
        links = new int[Roads.Length * 2];
        var next = (int[])first.Clone();
        foreach (var r in Roads) { links[next[r.A]++] = r.Number; links[next[r.B]++] = r.Number; }
        // Squares of a degree, each with the roads that touch it.
        foreach (var r in Roads)
            for (int i = 1; i < r.Lat.Length; i++)
                for (int y = (int)Math.Floor(Math.Min(r.Lat[i], r.Lat[i - 1])); y <= Math.Floor(Math.Max(r.Lat[i], r.Lat[i - 1])); y++)
                    for (int x = (int)Math.Floor(Math.Min(r.Lon[i], r.Lon[i - 1])); x <= Math.Floor(Math.Max(r.Lon[i], r.Lon[i - 1])); x++)
                    {
                        if (!cells.TryGetValue(Cell(x, y), out var list)) cells[Cell(x, y)] = list = new List<int>();
                        if (list.Count == 0 || list[list.Count - 1] != r.Number) list.Add(r.Number);
                    }
    }

    private static int Cell(int x, int y) => (y + 90) * 360 + ((x % 360 + 540) % 360);
    internal IEnumerable<int> Near(int lon, int lat) => cells.TryGetValue(Cell(lon, lat), out var list) ? list : (IEnumerable<int>)Array.Empty<int>();

    // ---- Distances ------------------------------------------------------------------------

    internal static double Km(double lat, double lon, double lat2, double lon2)
    {
        const double rad = Math.PI / 180;
        double a = Math.Sin((lat2 - lat) * rad / 2), b = Math.Sin((lon2 - lon) * rad / 2);
        return 12742 * Math.Asin(Math.Min(1, Math.Sqrt(a * a + Math.Cos(lat * rad) * Math.Cos(lat2 * rad) * b * b)));
    }

    private static double Turn(double lon) => lon > 180 ? lon - 360 : lon < -180 ? lon + 360 : lon;

    // The nearest point of any road within so many km that the caller lets through.
    internal Spot? Nearest(double lat, double lon, double withinKm, Func<Road, bool> allowed = null)
    {
        lon = Turn(lon);
        double wide = Math.Cos(lat * Math.PI / 180), reach = withinKm / 111.2, best = withinKm;
        if (wide < 0.05) wide = 0.05;
        Spot? found = null;
        var seen = new HashSet<int>();
        for (int y = (int)Math.Floor(lat - reach); y <= Math.Floor(lat + reach); y++)
            for (int x = (int)Math.Floor(lon - reach / wide); x <= Math.Floor(lon + reach / wide); x++)
                foreach (int n in Near(x, y))
                {
                    if (!seen.Add(n) || allowed != null && !allowed(Roads[n])) continue;
                    var r = Roads[n];
                    double whole = Drawn(r), sofar = 0;
                    for (int i = 1; i < r.Lat.Length; i++)
                    {
                        double ax = Turn(r.Lon[i - 1] - lon) * wide, ay = r.Lat[i - 1] - lat, bx = Turn(r.Lon[i] - lon) * wide, by = r.Lat[i] - lat, dx = bx - ax, dy = by - ay, l = dx * dx + dy * dy;
                        double t = l <= 0 ? 0 : Math.Max(0, Math.Min(1, -(ax * dx + ay * dy) / l)), px = ax + t * dx, py = ay + t * dy, km = Math.Sqrt(px * px + py * py) * 111.2, piece = Math.Sqrt(l) * 111.2;
                        if (km < best) { best = km; found = new Spot { Road = n, Along = whole <= 0 ? 0 : (sofar + t * piece) / whole * r.Metres, OffKm = km, Lat = lat + py, Lon = Turn(lon + px / wide) }; }
                        sofar += piece;
                    }
                }
        return found;
    }

    private static double Drawn(Road r) { double d = 0; for (int i = 1; i < r.Lat.Length; i++) d += Flat(r, i); return d; }
    private static double Flat(Road r, int i) { double w = Math.Cos(r.Lat[i] * Math.PI / 180), dx = Turn(r.Lon[i] - r.Lon[i - 1]) * w, dy = r.Lat[i] - r.Lat[i - 1]; return Math.Sqrt(dx * dx + dy * dy) * 111.2; }

    // Where one is so many metres along a road.
    internal void Place(int road, double along, out double lat, out double lon)
    {
        var r = Roads[road];
        double left = Math.Max(0, Math.Min(1, along / r.Metres)) * Drawn(r);
        for (int i = 1; i < r.Lat.Length; i++)
        {
            double piece = Flat(r, i);
            if (left <= piece || i == r.Lat.Length - 1) { double t = piece <= 0 ? 0 : Math.Min(1, left / piece); lat = r.Lat[i - 1] + t * (r.Lat[i] - r.Lat[i - 1]); lon = Turn(r.Lon[i - 1] + t * Turn(r.Lon[i] - r.Lon[i - 1])); return; }
            left -= piece;
        }
        lat = r.Lat[0]; lon = r.Lon[0];
    }

    // The line of a way, leg by leg.
    internal List<(double Lat, double Lon)> Line(Way way)
    {
        var line = new List<(double, double)>();
        foreach (var leg in way.Legs)
        {
            var r = Roads[leg.Road]; double whole = Drawn(r), a = leg.From / r.Metres * whole, b = leg.To / r.Metres * whole, sofar = 0;
            var inside = new List<(double, double)>();
            for (int i = 1; i < r.Lat.Length - 1; i++) { sofar += Flat(r, i); if (sofar > Math.Min(a, b) && sofar < Math.Max(a, b)) inside.Add((r.Lat[i], r.Lon[i])); }
            if (b < a) inside.Reverse();
            Place(leg.Road, leg.From, out double la, out double lo); line.Add((la, lo)); line.AddRange(inside);
            Place(leg.Road, leg.To, out la, out lo); line.Add((la, lo));
        }
        return line;
    }

    // ---- The way ------------------------------------------------------------------------------

    // The quickest way between two points of the network. speed gives a road's km/h (0 = closed),
    // wait the hours a bridge costs at present. Null = there is none within the hours.
    internal Way Find(Spot from, Spot to, Func<Road, double> speed, Func<Bridge, double> wait, double mostHours = 2000, double fastest = 60)
    {
        double v1 = speed(Roads[from.Road]), v2 = speed(Roads[to.Road]);
        if (v1 <= 0 || v2 <= 0) return null;
        int nodes = NodeLat.Length, goal = nodes;
        var hours = new Dictionary<int, double>(); var came = new Dictionary<int, Leg>(); var before = new Dictionary<int, int>();
        var heap = new Heap();
        double Left(double lat, double lon) => Km(lat, lon, to.Lat, to.Lon) / fastest * 0.98;
        void Reach(int node, double h, Leg leg, int prior)
        {
            if (h > mostHours || hours.TryGetValue(node, out double was) && was <= h) return;
            hours[node] = h; came[node] = leg; before[node] = prior;
            heap.Push(h + (node == goal ? 0 : Left(NodeLat[node], NodeLon[node])), node);
        }
        double Cost(Road r, double v, double a, double b) => Math.Abs(b - a) / 1000 / v + Waits(r, a, b, wait);
        var f = Roads[from.Road]; var g = Roads[to.Road];
        if (from.Road == to.Road) Reach(goal, Cost(f, v1, from.Along, to.Along), new Leg { Road = from.Road, From = from.Along, To = to.Along }, -1);
        Reach(f.A, Cost(f, v1, from.Along, 0), new Leg { Road = f.Number, From = from.Along, To = 0 }, -1);
        Reach(f.B, Cost(f, v1, from.Along, f.Metres), new Leg { Road = f.Number, From = from.Along, To = f.Metres }, -1);
        var done = new HashSet<int>();
        while (heap.Count > 0)
        {
            int n = heap.Pop();
            if (!done.Add(n)) continue;
            if (n == goal) return Walk(goal, hours[goal], came, before, wait, from, to);
            double h = hours[n];
            if (n == g.A) Reach(goal, h + Cost(g, v2, 0, to.Along), new Leg { Road = g.Number, From = 0, To = to.Along }, n);
            if (n == g.B) Reach(goal, h + Cost(g, v2, g.Metres, to.Along), new Leg { Road = g.Number, From = g.Metres, To = to.Along }, n);
            for (int i = first[n]; i < first[n + 1]; i++)
            {
                var r = Roads[links[i]];
                int other = r.A == n ? r.B : r.A;
                if (other == n || done.Contains(other)) continue;
                double v = speed(r);
                if (v <= 0) continue;
                bool up = r.A == n;
                Reach(other, h + Cost(r, v, up ? 0 : r.Metres, up ? r.Metres : 0), new Leg { Road = r.Number, From = up ? 0 : r.Metres, To = up ? r.Metres : 0 }, n);
            }
        }
        return null;
    }

    // The hours from one point to everywhere that lies within so many: asked for any spot afterwards, -1 where it is farther or closed.
    internal Func<Spot, double> Spread(Spot from, Func<Road, double> speed, Func<Bridge, double> wait, double mostHours)
    {
        var hours = new Dictionary<int, double>(); var done = new HashSet<int>(); var heap = new Heap(); var start = Roads[from.Road]; double v0 = speed(start);
        double Cost(Road r, double v, double a, double b) => Math.Abs(b - a) / 1000 / v + Waits(r, a, b, wait);
        void Reach(int node, double h) { if (h > mostHours || hours.TryGetValue(node, out double was) && was <= h) return; hours[node] = h; heap.Push(h, node); }
        if (v0 > 0) { Reach(start.A, Cost(start, v0, from.Along, 0)); Reach(start.B, Cost(start, v0, from.Along, start.Metres)); }
        while (heap.Count > 0)
        {
            int n = heap.Pop(); if (!done.Add(n)) continue;
            for (int i = first[n]; i < first[n + 1]; i++) { var r = Roads[links[i]]; int other = r.A == n ? r.B : r.A; double v; if (other == n || done.Contains(other) || (v = speed(r)) <= 0) continue; Reach(other, hours[n] + Cost(r, v, 0, r.Metres)); }
        }
        return to =>
        {
            var r = Roads[to.Road]; double v = speed(r), best = -1; if (v <= 0) return -1;
            void Try(double h) { if (h <= mostHours && (best < 0 || h < best)) best = h; }
            if (to.Road == from.Road) Try(Cost(r, v, from.Along, to.Along));
            if (hours.TryGetValue(r.A, out double a)) Try(a + Cost(r, v, 0, to.Along));
            if (hours.TryGetValue(r.B, out double b)) Try(b + Cost(r, v, r.Metres, to.Along));
            return best;
        };
    }

    private double Waits(Road r, double a, double b, Func<Bridge, double> wait)
    {
        double all = 0;
        if (wait != null) for (int i = 0; i < r.Bridges; i++) { var s = Spans[r.FirstBridge + i]; if (Between(s, a, b)) all += wait(s); }
        return all;
    }
    private static bool Between(Bridge s, double a, double b) => s.Along >= Math.Min(a, b) && s.Along <= Math.Max(a, b);

    private Way Walk(int goal, double hours, Dictionary<int, Leg> came, Dictionary<int, int> before, Func<Bridge, double> wait, Spot from, Spot to)
    {
        var way = new Way { Hours = hours, OffKm = from.OffKm + to.OffKm };
        for (int n = goal; n >= 0; n = before[n]) way.Legs.Add(came[n]);
        way.Legs.Reverse();
        foreach (var leg in way.Legs)
        {
            var r = Roads[leg.Road];
            way.Km += Math.Abs(leg.To - leg.From) / 1000;
            way.Waits += Waits(r, leg.From, leg.To, wait);
            for (int i = 0; i < r.Bridges; i++) { int s = r.FirstBridge + (leg.To >= leg.From ? i : r.Bridges - 1 - i); if (Between(Spans[s], leg.From, leg.To)) way.Crossed.Add(s); }
        }
        return way;
    }

    private sealed class Heap
    {
        private readonly List<KeyValuePair<double, int>> list = new List<KeyValuePair<double, int>>();
        internal int Count => list.Count;
        internal void Push(double key, int value)
        {
            list.Add(new KeyValuePair<double, int>(key, value));
            for (int i = list.Count - 1; i > 0;) { int up = (i - 1) / 2; if (list[up].Key <= list[i].Key) break; var t = list[up]; list[up] = list[i]; list[i] = t; i = up; }
        }
        internal int Pop()
        {
            int top = list[0].Value, end = list.Count - 1;
            list[0] = list[end]; list.RemoveAt(end);
            for (int i = 0; ;) { int c = 2 * i + 1; if (c >= list.Count) break; if (c + 1 < list.Count && list[c + 1].Key < list[c].Key) c++; if (list[i].Key <= list[c].Key) break; var t = list[c]; list[c] = list[i]; list[i] = t; i = c; }
            return top;
        }
    }
}
