using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Sest.RuntimeFixes;

// sest-climate.json, the world-weather sidecar beside a campaign's
// campaign.json (written by integration/world-sandbox/world_climate.py, which
// documents every field and its sources). Pure C#, no DCM types: the
// reflection side (WorldClimate.cs) only copies these numbers into DCM
// ClimateRegion, TropicalBasin and WeatherTheatre objects. The checks here are
// the builder's check() rule for rule; any error rejects the whole file with
// one reason, and the campaign keeps Dynamic Campaign Mod's own weather.
// Data kind: climatological (monthly normals); the reader refuses any other.
internal sealed class ClimateSpec
{
    internal string Id, Name;
    internal bool Pacific, Atlantic;
    // ridgeN, westerlyN, ridgeS, westerlyS (12 months each), or null for the
    // mean of the included DCM theatres.
    internal double[][] Steering;
    // The 11 fields (ClimateSidecar.Fields order), or null for DCM's.
    internal double[][] Fallback;
    internal readonly List<ClimateRegionSpec> Regions = new List<ClimateRegionSpec>();
    internal readonly List<ClimateBasinSpec> Basins = new List<ClimateBasinSpec>();
    internal readonly List<double[]> Land = new List<double[]>();
}

internal sealed class ClimateRegionSpec
{
    internal string Name;
    internal double LatMin, LatMax, LonMin, LonMax, Feather, Priority;
    internal double[][] Fields;
    internal readonly List<int> RegimeFirst = new List<int>(), RegimeLast = new List<int>();
    internal readonly List<string> RegimeName = new List<string>();
}

internal sealed class ClimateBasinSpec
{
    internal string Id, Word;
    internal bool South;
    internal int SeasonStart;
    internal double[] Count, CoolLat, Recurve;
    internal double TyphoonShare;
    internal string[] Names;
    // Each box: latMin, latMax, lonMin, lonMax; Weights[i] is its 12 months.
    internal readonly List<double[]> Boxes = new List<double[]>();
    internal readonly List<double[]> Weights = new List<double[]>();
}

internal static class ClimateSidecar
{
    internal const string FileName = "sest-climate.json";
    internal const string Format = "sest-climate/1";
    internal static readonly string[] Fields = { "from", "kn", "var", "rain", "thunder", "snow", "fog", "cloud", "slp", "lows", "gales" };
    private static readonly double[] Lo = { 0, 0, 0, 0, 0, 0, 0, 0, 960, 0, 0 };
    private static readonly double[] Hi = { 360, 40, 15, 0.95, 0.95, 1, 0.9, 1, 1050, 0.4, 0.2 };
    private static readonly string[] Includes = { "dcm:pacific", "dcm:atlantic" };
    private static readonly string[] DcmBasins = { "wpac", "south", "atlantic" };
    private static readonly string[] Words = { "Cyclone", "Typhoon", "Hurricane" };
    // Region copies reach this far past the campaign's longitude frame: DCM
    // seeds lows over bounds +-15 degrees and tracks run on from there.
    internal const double FrameMargin = 30;

    // null and an error on any problem; never throws.
    internal static ClimateSpec Parse(string text, out string error)
    {
        error = null;
        try
        {
            var root = StormSidecar.ParseJson(text) as Dictionary<string, object>;
            if (root == null) throw new FormatException("the file is not a JSON object");
            Keys(root, "file", new[] { "format", "kind", "id", "name", "note", "licence", "method", "sources", "include", "steering",
                "fallback", "regions", "basins", "land" }, new[] { "format", "kind", "id", "name", "regions" });
            if (Text(root, "format", "file") != Format) throw new FormatException("format is not \"" + Format + "\"");
            if (Text(root, "kind", "file") != "climatological") throw new FormatException("kind must be \"climatological\" (the only kind this format carries)");
            var spec = new ClimateSpec { Id = Text(root, "id", "file"), Name = Text(root, "name", "file") };
            if (!spec.Id.StartsWith("sest-", StringComparison.Ordinal) || spec.Id.Length < 6 || spec.Id.Length > 32 ||
                spec.Id.Any(c => !(c >= 'a' && c <= 'z' || c >= '0' && c <= '9' || c == '-')))
                throw new FormatException("id must be sest- and up to 32 of a-z, 0-9 and -");
            if (spec.Name.Length < 1 || spec.Name.Length > 40) throw new FormatException("name must be 1-40 characters");
            if (root.TryGetValue("include", out var inc))
                foreach (var item in inc as List<object> ?? throw new FormatException("include must be a list"))
                {
                    if (!(item is string s) || Array.IndexOf(Includes, s) < 0) throw new FormatException("include: an entry is not one of dcm:pacific, dcm:atlantic");
                    if (s == "dcm:pacific") spec.Pacific = true; else spec.Atlantic = true;
                }
            if (root.TryGetValue("steering", out var st))
            {
                var row = st as Dictionary<string, object> ?? throw new FormatException("steering: not an object");
                var names = new[] { "ridgeN", "westerlyN", "ridgeS", "westerlyS" };
                Keys(row, "steering", names, names);
                spec.Steering = new[] { Months(row["ridgeN"], "steering ridgeN", 5, 50), Months(row["westerlyN"], "steering westerlyN", 0, 40),
                    Months(row["ridgeS"], "steering ridgeS", -50, -5), Months(row["westerlyS"], "steering westerlyS", 0, 40) };
            }
            if (root.TryGetValue("fallback", out var fb))
            {
                var row = fb as Dictionary<string, object> ?? throw new FormatException("fallback: not an object");
                Keys(row, "fallback", Fields, Fields);
                spec.Fallback = Climate(row, "fallback");
            }
            var regions = root["regions"] as List<object>;
            if (regions == null || regions.Count < 1 || regions.Count > 96) throw new FormatException("regions must hold 1 to 96 regions");
            var regionKeys = new[] { "name", "lat", "lon", "feather", "priority", "regimes" }.Concat(Fields).ToArray();
            var regionRequired = new[] { "name", "lat", "lon", "feather", "priority" }.Concat(Fields).ToArray();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < regions.Count; i++)
            {
                string where = "region " + (i + 1).ToString(CultureInfo.InvariantCulture);
                var row = regions[i] as Dictionary<string, object> ?? throw new FormatException(where + ": not an object");
                Keys(row, where, regionKeys, regionRequired);
                if (!(row["name"] is string name) || name.Length < 1 || name.Length > 60 || !seen.Add(name))
                    throw new FormatException(where + ": name must be 1-60 characters and unique");
                where = "region " + name;
                var r = new ClimateRegionSpec { Name = name };
                Span(row["lat"], where + " lat", -90, 90, 180, out r.LatMin, out r.LatMax);
                Span(row["lon"], where + " lon", -360, 360, 360, out r.LonMin, out r.LonMax);
                r.Feather = Number(row["feather"], where + ": feather must be 0-15", 0, 15);
                r.Priority = Number(row["priority"], where + ": priority must be 0.1-10", 0.1, 10);
                r.Fields = Climate(row, where);
                if (row.TryGetValue("regimes", out var regimes))
                    foreach (var g in regimes as List<object> ?? throw new FormatException(where + ": regimes must be a list"))
                    {
                        var l = g as List<object>;
                        if (l == null || l.Count != 3 || !Month(l[0], out int first) || !Month(l[1], out int last) ||
                            !(l[2] is string label) || label.Length < 1 || label.Length > 60)
                            throw new FormatException(where + ": a regime is [first month, last month, name of up to 60 characters]");
                        r.RegimeFirst.Add(first); r.RegimeLast.Add(last); r.RegimeName.Add(label);
                    }
                spec.Regions.Add(r);
            }
            if (root.TryGetValue("basins", out var bs))
            {
                var basins = bs as List<object> ?? throw new FormatException("basins must be a list");
                var basinKeys = new[] { "id", "word", "south", "seasonStart", "count", "boxes", "coolLat", "recurve", "typhoonShare", "names" };
                var ids = new HashSet<string>(StringComparer.Ordinal);
                for (int i = 0; i < basins.Count; i++)
                {
                    string where = "basin " + (i + 1).ToString(CultureInfo.InvariantCulture);
                    var row = basins[i] as Dictionary<string, object> ?? throw new FormatException(where + ": not an object");
                    Keys(row, where, basinKeys, basinKeys);
                    if (!(row["id"] is string id) || id.Length < 1 || id.Length > 16 || !ids.Add(id) || Array.IndexOf(DcmBasins, id) >= 0)
                        throw new FormatException(where + ": id must be 1-16 characters, unique and not one of DCM's (wpac, south, atlantic)");
                    where = "basin " + id;
                    var b = new ClimateBasinSpec { Id = id };
                    if (!(row["word"] is string word) || Array.IndexOf(Words, word) < 0) throw new FormatException(where + ": word must be Cyclone, Typhoon or Hurricane");
                    b.Word = word;
                    if (!(row["south"] is bool south)) throw new FormatException(where + ": south must be true or false");
                    b.South = south;
                    if (!Month(row["seasonStart"], out b.SeasonStart)) throw new FormatException(where + ": seasonStart must be a month 1-12");
                    b.Count = Months(row["count"], where + " count", 0, 8);
                    double latLo = south ? -40 : 0, latHi = south ? 0 : 40;
                    b.CoolLat = Months(row["coolLat"], where + " coolLat", latLo, latHi);
                    b.Recurve = Months(row["recurve"], where + " recurve", latLo, latHi);
                    b.TyphoonShare = Number(row["typhoonShare"], where + ": typhoonShare must be 0-1", 0, 1);
                    var names = row["names"] as List<object>;
                    if (names == null || names.Count < 1 || names.Count > 64 ||
                        names.Any(n => !(n is string s) || s.Length < 1 || s.Length > 24 || s.Any(c => c > 127)))
                        throw new FormatException(where + ": names must be 1-64 ASCII names of up to 24 characters");
                    b.Names = names.Cast<string>().ToArray();
                    var boxes = row["boxes"] as List<object>;
                    if (boxes == null || boxes.Count < 1 || boxes.Count > 8) throw new FormatException(where + ": boxes must hold 1 to 8 boxes");
                    for (int j = 0; j < boxes.Count; j++)
                    {
                        string bw = where + " box " + (j + 1).ToString(CultureInfo.InvariantCulture);
                        var box = boxes[j] as Dictionary<string, object> ?? throw new FormatException(bw + ": not an object");
                        var boxKeys = new[] { "lat", "lon", "weight" };
                        Keys(box, bw, boxKeys, boxKeys);
                        Span(box["lat"], bw + " lat", latLo, latHi, 40, out double la0, out double la1);
                        Span(box["lon"], bw + " lon", -360, 360, 120, out double lo0, out double lo1);
                        b.Boxes.Add(new[] { la0, la1, lo0, lo1 });
                        b.Weights.Add(Months(box["weight"], bw + " weight", 0, 5));
                    }
                    spec.Basins.Add(b);
                }
            }
            if (root.TryGetValue("land", out var ld))
            {
                var land = ld as List<object>;
                if (land == null || land.Count > 64) throw new FormatException("land must hold at most 64 boxes");
                for (int i = 0; i < land.Count; i++)
                {
                    var l = land[i] as List<object>;
                    if (l == null || l.Count != 4 || l.Any(v => !(v is double d) || double.IsNaN(d) || double.IsInfinity(d)))
                        throw new FormatException("land box " + (i + 1).ToString(CultureInfo.InvariantCulture) + ": [latMin, latMax, lonMin, lonMax], increasing");
                    var v4 = l.Cast<double>().ToArray();
                    if (!(-90 <= v4[0] && v4[0] < v4[1] && v4[1] <= 90 && -360 <= v4[2] && v4[2] < v4[3] && v4[3] <= 360 && v4[3] - v4[2] <= 360))
                        throw new FormatException("land box " + (i + 1).ToString(CultureInfo.InvariantCulture) + ": [latMin, latMax, lonMin, lonMax], increasing");
                    spec.Land.Add(v4);
                }
            }
            return spec;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return null;
        }
    }

    // The campaign's longitude frame: DCM's GeoBounds.Continuous maps every
    // longitude to within 180 degrees of the bounds' centre.
    internal static double Centre(double lonMin, double lonMax) => (lonMin + lonMax) / 2;

    // The shifts (multiples of 360) at which a region or land box spanning
    // lonMin..lonMax (plus half its feather each side) reaches into the frame
    // around centre, FrameMargin included. Ascending; may be empty.
    internal static List<double> Shifts(double lonMin, double lonMax, double feather, double centre)
    {
        var result = new List<double>();
        double lo = centre - 180 - FrameMargin, hi = centre + 180 + FrameMargin, h = feather / 2;
        for (int k = -2; k <= 2; k++)
        {
            double s = 360.0 * k;
            if (lonMax + s + h > lo && lonMin + s - h < hi) result.Add(s);
        }
        return result;
    }

    // A cyclone genesis box, moved by a multiple of 360 so its middle is
    // nearest the frame's centre and clipped to the frame (never copied, so no
    // storm is born twice). False when nothing of it is left.
    internal static bool Place(double lonMin, double lonMax, double centre, out double placedMin, out double placedMax)
    {
        double mid = (lonMin + lonMax) / 2, best = 0;
        for (int k = -2; k <= 2; k++)
            if (Math.Abs(mid + 360.0 * k - centre) < Math.Abs(mid + best - centre)) best = 360.0 * k;
        placedMin = Math.Max(lonMin + best, centre - 180);
        placedMax = Math.Min(lonMax + best, centre + 180);
        return placedMax > placedMin;
    }

    private static void Keys(Dictionary<string, object> row, string where, string[] allowed, string[] required)
    {
        foreach (var k in row.Keys) if (Array.IndexOf(allowed, k) < 0) throw new FormatException(where + ": unknown field \"" + k + "\"");
        foreach (var k in required) if (!row.ContainsKey(k)) throw new FormatException(where + ": missing field \"" + k + "\"");
    }
    private static string Text(Dictionary<string, object> row, string key, string where) =>
        row.TryGetValue(key, out var v) && v is string s ? s : throw new FormatException(where + ": " + key + " must be a string");
    private static double Number(object v, string message, double min, double max) =>
        v is double d && !double.IsNaN(d) && d >= min && d <= max ? d : throw new FormatException(message);
    private static bool Month(object v, out int month)
    {
        month = 0;
        if (!(v is double d) || d != Math.Floor(d) || d < 1 || d > 12) return false;
        month = (int)d;
        return true;
    }
    private static double[] Months(object v, string where, double min, double max)
    {
        var l = v as List<object>;
        if (l == null || l.Count != 12) throw new FormatException(where + ": 12 monthly values are needed");
        var a = new double[12];
        for (int i = 0; i < 12; i++)
        {
            if (!(l[i] is double d) || double.IsNaN(d) || d < min || d > max)
                throw new FormatException(where + ": a value is outside " + min.ToString(CultureInfo.InvariantCulture) + ".." + max.ToString(CultureInfo.InvariantCulture));
            a[i] = d;
        }
        return a;
    }
    private static double[][] Climate(Dictionary<string, object> row, string where)
    {
        var a = new double[Fields.Length][];
        for (int f = 0; f < Fields.Length; f++) a[f] = Months(row[Fields[f]], where + " " + Fields[f], Lo[f], Hi[f]);
        return a;
    }
    private static void Span(object v, string where, double lo, double hi, double width, out double a, out double b)
    {
        var l = v as List<object>;
        if (l == null || l.Count != 2 || !(l[0] is double x) || !(l[1] is double y) || double.IsNaN(x) || double.IsNaN(y))
            throw new FormatException(where + ": needs [min, max]");
        if (x < lo || y > hi || y <= x || y - x > width)
            throw new FormatException(where + ": [min, max] must be increasing, within " + lo.ToString(CultureInfo.InvariantCulture) + ".." +
                hi.ToString(CultureInfo.InvariantCulture) + " and at most " + width.ToString(CultureInfo.InvariantCulture) + " wide");
        a = x; b = y;
    }
}
