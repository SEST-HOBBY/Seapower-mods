using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Mno.Ground;

// A strait, a canal or another water (pack/gates.tsv) whose shore is worth more
// than its runway. Whoever holds a place on it has a listening post there and
// hears submarines that pass. Nobody's transports go through a canal on whose
// bank the other side stands: they take the way round.
internal sealed class Gate
{
    internal string Id, Name, Round = "";
    internal double Lat, Lon, HearNm, ShoreKm;
    internal List<(double Lat, double Lon)> Course = new List<(double Lat, double Lon)>(), Way = new List<(double Lat, double Lon)>();
    internal bool Canal => Course.Count > 0;

    internal const string Format = "mno-ground-gates/1";

    internal static List<Gate> Read(string text)
    {
        var lines = text.Split('\n');
        if (!lines[0].StartsWith(Format, StringComparison.Ordinal)) throw new FormatException("not a list of gates");
        double N(string s) => double.Parse(s, CultureInfo.InvariantCulture);
        List<(double, double)> Line(string s) => s.Length == 0 ? new List<(double, double)>() : s.Split(';').Select(p => p.Split(',')).Select(p => (N(p[0]), N(p[1]))).ToList();
        return lines.Skip(1).Where(l => l.Length > 0).Select(l => l.TrimEnd('\r').Split('\t')).Select(w => new Gate
        { Id = w[0], Name = w[1], Lat = N(w[2]), Lon = N(w[3]), HearNm = N(w[4]), ShoreKm = N(w[5]), Course = Line(w[6]), Way = Line(w[7]), Round = w[8] }).ToList();
    }

    internal double Km(double lat, double lon) => Canal ? Course.Min(p => GroundRoads.Km(lat, lon, p.Lat, p.Lon)) : GroundRoads.Km(lat, lon, Lat, Lon);

    // ---- Canals ---------------------------------------------------------------------------------------

    internal const double Knots = 16, LeastDays = 0.5;

    // Whether a way over the sea goes through it: it passes the middle of the canal.
    internal bool On(IEnumerable<(double Lat, double Lon)> way) => Canal && way.Any(p => GroundRoads.Km(p.Lat, p.Lon, Lat, Lon) < 60);

    // Days a ship loses that goes round the cape instead. sea: the shortest way over water between two points. From a sea
    // that the canal is the short way out of, it first has to leave by the other end: Way is that end, the cape, the far end.
    internal double Days(IReadOnlyList<(double Lat, double Lon)> way, Func<(double Lat, double Lon), (double Lat, double Lon), IReadOnlyList<(double Lat, double Lon)>> sea)
    {
        if (way.Count < 2 || Way.Count != 3) return 0;
        double To((double Lat, double Lon) from)
        {
            var path = sea(from, Way[1]); if (!On(path)) return Nm(path);
            return new[] { Way[0], Way[2] }.Select(end => (leave: sea(from, end), on: sea(end, Way[1]))).Where(x => !On(x.leave) && !On(x.on)).Select(x => Nm(x.leave) + Nm(x.on)).DefaultIfEmpty(Nm(path)).Min();
        }
        return Math.Max(LeastDays, (To(way[0]) + To(way[way.Count - 1]) - Nm(way)) / Knots / 24);
    }
    internal static double Nm(IReadOnlyList<(double Lat, double Lon)> way) { double km = 0; for (int i = 1; i < way.Count; i++) km += GroundRoads.Km(way[i - 1].Lat, way[i - 1].Lon, way[i].Lat, way[i].Lon); return km / 1.852; }

    // A point at least every 50 km, so that a way through a canal is seen to go through it.
    internal static List<(double Lat, double Lon)> Dense(IReadOnlyList<(double Lat, double Lon)> way)
    {
        var all = new List<(double Lat, double Lon)>();
        for (int i = 0; i < way.Count; i++)
        {
            if (i > 0)
            {
                var (la, lo) = way[i - 1]; double turn = ((way[i].Lon - lo) % 360 + 540) % 360 - 180; int n = (int)(GroundRoads.Km(la, lo, way[i].Lat, way[i].Lon) / 50);
                for (int k = 1; k <= n; k++) all.Add((la + (way[i].Lat - la) * k / (n + 1), lo + turn * k / (n + 1)));
            }
            all.Add(way[i]);
        }
        return all;
    }
}

internal sealed partial class GroundSim
{
    internal IReadOnlyList<Gate> Gates = new List<Gate>();

    private readonly Dictionary<string, List<Gate>> gatesAt = new Dictionary<string, List<Gate>>(StringComparer.Ordinal);
    internal List<Gate> GatesAt(Place p) => gatesAt.TryGetValue(p.Id, out var known) ? known : gatesAt[p.Id] = Gates.Where(g => g.Km(p.Lat, p.Lon) <= g.ShoreKm).ToList();

    private Dictionary<string, List<Place>> shores;
    internal List<Place> Shore(Gate g)
    {
        if (shores == null) { shores = new Dictionary<string, List<Place>>(StringComparer.Ordinal); foreach (var p in Places.Concat(World.Bases)) foreach (var x in GatesAt(p)) { if (!shores.TryGetValue(x.Id, out var l)) shores[x.Id] = l = new List<Place>(); l.Add(p); } }
        return shores.TryGetValue(g.Id, out var all) ? all : new List<Place>();
    }

    // Who listens there: a base of the campaign has the post from the start, and so has whoever took a place and is not
    // short of supplies. A small airfield that nobody has fought for has none.
    internal Place Post(Gate g, string side) => Shore(g).FirstOrDefault(p => War.At(p.Id) is GroundWar.Held h ? h.Side == side && h.Supply >= GroundWar.Short : p.Base && Holder(p) == side);

    // What a place is worth beside its runway or its quays, for the commanders who choose among them.
    internal Func<Place, bool> Station = p => false; // a satellite ground station stands beside it
    internal double Key(Place p) => Math.Min(3, 1 + GatesAt(p).Count * 0.7 + (Station(p) ? 1 : 0));

    // Who stands on the bank and keeps the other side's transports out: whoever holds any place on it.
    internal bool Shut(Gate canal, string to) => Shore(canal).Any(p => Holder(p) == Other(to));
}
