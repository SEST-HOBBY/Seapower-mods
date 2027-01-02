using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Mno.Ground;

// A real place on the map that troops can be sent to: an airfield, a port or a
// source of fuel from data/places.py, or a base of the campaign.
internal sealed class Place
{
    internal string Id, Name, Kind, Nation, Land = "", From = ""; // Land: the country, where it is in nobody's camp; its Nation is then "~" and a code
    internal double Lat, Lon, Heading, Worth, Road = 0;  // Road: -1 = no road can be got to over land
    internal int Runway;
    internal bool Paved, Base;
    internal bool Airfield => Kind == "airfield" || Kind == "AirBase" || Runway > 0;
    internal bool Port => Kind == "port" || Kind == "NavalBase" || Kind == "Port";
    internal string What => Kind == "AirBase" ? "air base" : Kind == "NavalBase" ? "naval base" : Kind == "Port" ? "port" : Kind == "airfield" ? (Paved ? "airfield" : "airstrip") : Kind;
    internal double Km(Place to) => GroundRoads.Km(Lat, Lon, to.Lat, to.Lon);

    internal const string Format = "mno-ground-places/4";

    // One place a line: id, name, kind, nation, latitude, longitude, runway in metres, its heading, paved, worth,
    // kilometres to a road over land (-1: none), source. Rows of the kind "base" only carry that for the campaign's own bases.
    internal static List<Place> Read(string text)
    {
        var lines = text.Split('\n');
        if (!lines[0].StartsWith(Format, StringComparison.Ordinal)) throw new FormatException("not a list of places");
        double N(string s) => s.Length == 0 ? 0 : double.Parse(s, CultureInfo.InvariantCulture);
        return lines.Skip(1).Where(l => l.Length > 0).Select(l => l.TrimEnd('\r').Split('\t')).Select(w => new Place
        {
            Id = w[0], Name = w[1], Kind = w[2], Nation = w[3].Split(' ')[0], Land = w[3].StartsWith("~", StringComparison.Ordinal) ? w[3].Substring(w[3].IndexOf(' ') + 1) : "", Lat = N(w[4]), Lon = N(w[5]), Runway = (int)N(w[6]), Heading = N(w[7]), Paved = w[8] == "1", Worth = N(w[9]), Road = N(w[10]), From = w[11]
        }).ToList();
    }
}
