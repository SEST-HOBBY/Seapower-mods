using System;
using System.Collections.Generic;

namespace Sest.RuntimeFixes;

// Where satellites pass over the Earth, and what a pass covers: a circular orbit
// over a turning globe, in steps of half a minute. No game types. Positions in
// degrees, distances in nautical miles, times in UTC.
internal sealed class SpaceOrbit
{
    internal string Id, Side;
    internal SpaceService Service;
    internal bool Ours;             // one of SpaceWar.Groups; else a satellite another mod gave the side
    internal double SwathNm, Inclination, Minutes, Node, NodePerDay, Phase;
    internal object Shown;          // the campaign's own record of it

    private static readonly DateTime epoch = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Unspecified);
    private const double Rad = Math.PI / 180;
    internal const double StepSeconds = 30, EarthDegPerDay = 360.98565;

    // An orbit that follows the sun crosses each place at the same hours; the
    // others drift as their height and inclination have it.
    internal static SpaceOrbit Of(SpaceWar.Group g, string side, string seed)
    {
        string id = side + ":" + g.Service + ":" + g.Index;
        bool sun = g.Service != SpaceService.Signals;
        // The groups of a service are spread around the globe.
        double draw = SpaceWar.Draw(seed + ":" + side + ":" + g.Service), spread = (double)g.Index / SpaceWar.Tracks;
        return new SpaceOrbit
        {
            Id = id, Side = side, Service = g.Service, Ours = true, SwathNm = g.SwathNm, Inclination = g.Inclination, Minutes = g.Minutes,
            // Cameras come over in the morning and at noon, when there is light.
            Node = g.Service == SpaceService.Camera ? 15 * (22.5 + 1.5 * g.Index + draw) : 360 * (draw + spread * (sun ? 0.5 : 1)),
            NodePerDay = sun ? -360 : -EarthDegPerDay, Phase = 360 * (SpaceWar.Draw(id + seed) + spread)
        };
    }

    internal void At(DateTime utc, out double lat, out double lon)
    {
        double minutes = (utc - epoch).TotalMinutes, u = (Phase + 360 * (minutes / Minutes % 1)) * Rad, i = Inclination * Rad;
        lat = Math.Asin(Math.Sin(i) * Math.Sin(u)) / Rad;
        lon = Turn(Node + NodePerDay * (minutes / 1440 % 1) + NodePerDay * Math.Floor(minutes / 1440) % 360 + Math.Atan2(Math.Cos(i) * Math.Sin(u), Math.Cos(u)) / Rad);
    }

    internal static double Turn(double lon) { lon %= 360; return lon > 180 ? lon - 360 : lon <= -180 ? lon + 360 : lon; }

    // How high the sun stands, near enough to tell day from night.
    internal static double Sun(double lat, double lon, DateTime utc)
    {
        double tilt = -23.44 * Math.Cos(2 * Math.PI * (utc.DayOfYear + 10) / 365) * Rad, hour = (utc.TimeOfDay.TotalHours + lon / 15 - 12) * 15 * Rad;
        return Math.Asin(Math.Sin(lat * Rad) * Math.Sin(tilt) + Math.Cos(lat * Rad) * Math.Cos(tilt) * Math.Cos(hour)) / Rad;
    }
}

// A quarter of an hour of one orbit: about 3,300 nm of track.
internal sealed class SpacePass
{
    internal const int Steps = 30;
    internal const double Light = 10; // degrees of sun a camera needs

    internal SpaceOrbit Orbit;
    internal DateTime Start, End;
    internal double[] Lat, Lon;
    private double[] x, y, z;
    private double south = 90, north = -90;

    internal static void Into(List<SpacePass> into, SpaceOrbit orbit, DateTime from, DateTime to)
    {
        for (DateTime at = from; at < to; at = at.AddSeconds(Steps * SpaceOrbit.StepSeconds))
        {
            var p = new SpacePass { Orbit = orbit, Start = at, End = at.AddSeconds(Steps * SpaceOrbit.StepSeconds), Lat = new double[Steps + 1], Lon = new double[Steps + 1], x = new double[Steps + 1], y = new double[Steps + 1], z = new double[Steps + 1] };
            for (int i = 0; i <= Steps; i++)
            {
                orbit.At(at.AddSeconds(i * SpaceOrbit.StepSeconds), out double lat, out double lon);
                p.Lat[i] = lat; p.Lon[i] = lon;
                Point(lat, lon, out p.x[i], out p.y[i], out p.z[i]);
                p.south = Math.Min(p.south, lat); p.north = Math.Max(p.north, lat);
            }
            into.Add(p);
        }
    }

    private static void Point(double lat, double lon, out double x, out double y, out double z)
    {
        double a = lat * Math.PI / 180, o = lon * Math.PI / 180, c = Math.Cos(a);
        x = c * Math.Cos(o); y = c * Math.Sin(o); z = Math.Sin(a);
    }

    // Steps are 110 nm apart and swaths wider than that, so the nearest point of
    // the track is near enough to one of them: half a step is allowed for.
    internal bool Covers(double lat, double lon, double swath = 0)
    {
        double half = (swath > 0 ? swath : Orbit.SwathNm) / 2;
        if (lat < south - half / 60 - 1 || lat > north + half / 60 + 1) return false;
        Point(lat, lon, out double a, out double b, out double c);
        int best = 0; double most = -2;
        for (int i = 0; i < x.Length; i++) { double d = a * x[i] + b * y[i] + c * z[i]; if (d > most) { most = d; best = i; } }
        double angle = Math.Acos(Math.Max(-1, Math.Min(1, most))) * 3440.065;
        // Past either end of the quarter of an hour it belongs to the next one.
        if (angle > Math.Sqrt(half * half + 55.0 * 55.0) || (best == 0 || best == x.Length - 1) && angle > half) return false;
        return Orbit.Service != SpaceService.Camera || SpaceOrbit.Sun(lat, lon, Start.AddSeconds(best * SpaceOrbit.StepSeconds)) >= Light;
    }
}
