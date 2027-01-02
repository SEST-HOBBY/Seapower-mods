using System;
using System.Collections.Generic;
using System.Linq;

namespace Mno.Ground;

// What a ground mission brings to the battle for a place, and where it comes
// from, when the player leads the attack himself. Host-free.
internal static class GroundAttack
{
    internal const int MostVehicles = 24;    // of one side, so that the garrison, its guns and what else is near fit in a battle too
    private static readonly string[] Light = { "Carrier", "LightTank", "AntiTank", "AntiAir" };

    // The vehicles of one battalion: a second tank for an armoured column in the place of an infantry vehicle, nothing heavy for
    // troops that came by parachute, and of their four vehicles one against aircraft at most: it can do next to nothing
    // against a garrison, and half of a US drop was Avengers. The guns behind them come with every other battalion, as in DCM.
    internal static List<string> Vehicles(Battalion b, string way, int arms, int number)
    {
        var all = b.Vehicles.SelectMany(v => Enumerable.Repeat((v.Unit, v.Role), v.Count)).ToList();
        if (way == GroundWar.Drop)
        {
            var light = all.Where(v => Light.Contains(v.Role)).ToList(); if (light.Count == 0) light = all;
            var fight = light.Where(v => v.Role != "AntiAir").ToList(); var flak = light.Where(v => v.Role == "AntiAir").Take(fight.Count == 0 ? 4 : 1).ToList();
            return Enumerable.Range(0, 4).Select(i => (i < 4 - flak.Count ? fight[i % fight.Count] : flak[i - (4 - flak.Count)]).Unit).ToList();
        }
        if (arms == 1 && all.FindIndex(v => v.Role == "Tank") is int tank && tank >= 0 && all.FindIndex(v => v.Role == "Carrier" || v.Role == "AntiTank") is int infantry && infantry >= 0) all[infantry] = all[tank];
        var units = all.Select(v => v.Unit).ToList();
        if (number % 2 == 0) units.Add(b.Support.Unit);
        return units;
    }

    // The garrison of a place: four vehicles stand for a battalion, one at least for the platoon at a small strip.
    internal static int Garrison(double battalions) => Math.Max(1, Math.Min(MostVehicles, (int)Math.Round(battalions * 4, MidpointRounding.AwayFromZero)));

    // So many of a battalion's vehicles are there when it has lost a part of its strength.
    internal static int Standing(int vehicles, double strength) => Math.Max(1, Math.Min(vehicles, (int)Math.Round(vehicles * strength, MidpointRounding.AwayFromZero)));

    // The height DCM is told when it looks for room for vehicles: it takes land from 2 to 250 metres above the sea, so at an
    // airfield in the hills (Al Abraq, 660 m) it finds none. There the heights count from the place, and what stands 125
    // metres above it or more is still a mountain.
    private const double Highland = 125;
    internal static double Level(double height, double place) => place <= Highland || height < 2 ? height : Math.Max(2, height - place + Highland);

    // How far from the place they start, in kilometres.
    internal static double StartKm(string way, int zone) => way == GroundWar.Drop && zone == 0 ? 3 : 6;

    // The point on the way in from which they attack: that far back along the road they came on.
    internal static (double Lat, double Lon) Start(IReadOnlyList<(double Lat, double Lon)> road, double lat, double lon, double fromLat, double fromLon, double km)
    {
        if (road != null)
            for (int i = road.Count - 1; i > 0; i--)
            {
                if (i == road.Count - 1 && GroundRoads.Km(road[i].Lat, road[i].Lon, lat, lon) >= km) return Away(lat, lon, Bearing(lat, lon, road[i].Lat, road[i].Lon), km); // the road ends farther off
                if (GroundRoads.Km(road[i - 1].Lat, road[i - 1].Lon, lat, lon) < km) continue;
                double low = 0, high = 1; (double Lat, double Lon) At(double f) => (road[i].Lat + (road[i - 1].Lat - road[i].Lat) * f, road[i].Lon + (road[i - 1].Lon - road[i].Lon) * f);
                for (int n = 0; n < 20; n++) { double f = (low + high) / 2; var p = At(f); if (GroundRoads.Km(p.Lat, p.Lon, lat, lon) < km) low = f; else high = f; }
                return At(high);
            }
        return Away(lat, lon, Bearing(lat, lon, fromLat, fromLon), km);
    }

    // The way a vehicle drives to its aim: straight, else straight to the place, else by one point to the side of the way, else
    // as far towards the place as it is dry. The game finds no way round, and water ahead stops a vehicle for good.
    internal static List<(double Lat, double Lon)> Route(Func<double, double, double> height, (double Lat, double Lon) from, (double Lat, double Lon) aim, (double Lat, double Lon) place)
    {
        foreach (var end in new[] { aim, place }) if (Dry(height, from, end)) return new List<(double, double)> { end };
        double km = GroundRoads.Km(from.Lat, from.Lon, place.Lat, place.Lon), bearing = Bearing(from.Lat, from.Lon, place.Lat, place.Lon);
        foreach (int turn in new[] { 15, 30, 45, 60 }) foreach (int side in new[] { 1, -1 }) foreach (var end in new[] { aim, place })
        {
            var by = Away(from.Lat, from.Lon, bearing + side * turn, km / 2 / Math.Cos(turn * Math.PI / 180));
            if (Dry(height, from, by) && Dry(height, by, end)) return new List<(double, double)> { by, end };
        }
        return new List<(double, double)> { Reach(height, from, place) };
    }

    private const double StepKm = 0.1, Shore = 1; // metres above the sea, as Dynamic Campaign Mod asks of the way from a beach
    private static bool Dry(Func<double, double, double> height, (double Lat, double Lon) from, (double Lat, double Lon) to) => Reach(height, from, to) == to;
    private static (double Lat, double Lon) Reach(Func<double, double, double> height, (double Lat, double Lon) from, (double Lat, double Lon) to)
    {
        int steps = Math.Max(1, (int)Math.Ceiling(GroundRoads.Km(from.Lat, from.Lon, to.Lat, to.Lon) / StepKm)); double turn = ((to.Lon - from.Lon) % 360 + 540) % 360 - 180; var last = from;
        for (int i = 1; i <= steps; i++)
        {
            var p = i == steps ? to : (from.Lat + (to.Lat - from.Lat) * i / steps, from.Lon + turn * i / steps);
            if (height(p.Item1, p.Item2) < Shore) return last;
            last = p;
        }
        return to;
    }

    internal static double Bearing(double lat, double lon, double lat2, double lon2)
    {
        double turn = ((lon2 - lon) % 360 + 540) % 360 - 180;
        return (Math.Atan2(turn * Math.Cos(lat * Math.PI / 180), lat2 - lat) * 180 / Math.PI + 360) % 360;
    }
    internal static (double Lat, double Lon) Away(double lat, double lon, double bearing, double km) =>
        (lat + km / 111.2 * Math.Cos(bearing * Math.PI / 180), lon + km / 111.2 * Math.Sin(bearing * Math.PI / 180) / Math.Max(0.05, Math.Cos(lat * Math.PI / 180)));
}
