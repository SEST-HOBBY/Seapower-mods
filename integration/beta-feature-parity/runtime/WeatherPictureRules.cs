using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;

namespace Sest.RuntimeFixes;

// MNO's world weather picture: what a weather satellite and a rain radar
// would show, painted from one hour of weather on a regular lattice
// (Dynamic Campaign Mod's weather model, read by WorldWeatherSource.cs).
// Owner, 27 Dec 2026, with a satellite and rain map as the example: "maybe
// make something a bit more overhauled and MNO specific." The look is that
// kind of map's; every line and colour here is MNO's own.
//
// Pure C#: no game, Unity, Noesis or DCM type, so the review tests paint it
// without the game. WorldWeatherMap.cs puts it on GCO's campaign map,
// EditorWeatherMap.cs on the mission editor's globe.
//
// What it shows, from the ground up:
// - night: the side away from the sun a third darker, with a soft edge;
// - cloud: grey to white and see-through. The lattice gives the cover (its
//   share of sky), the picture gives it shape: noise carried along the
//   lattice's own wind for hours (Departures), so cloud winds into lows and
//   trails out along the flow, and moves on from hour to hour;
// - fog: a flat, faint veil;
// - rain by its rate (mm an hour): light blue, blue, purple, red, yellow;
//   snow in pale cyan;
// - tropical cyclones: a round shield with spiral bands and, from hurricane
//   strength, an eye, at the storm's own place and size.
// Rain is where the lattice has rain, to within ShapeDeg: the picture must
// not send a ship to look for a squall that is not there.
internal sealed class WeatherLattice
{
    internal readonly double South, West, Step;
    internal readonly int Rows, Cols;
    internal readonly DateTime Utc;
    internal readonly int Seed;
    // Wind in knots (toward east and north), cloud cover 0..1.
    internal readonly float[] U, V, Cloud;
    // 0 dry, 1 rain, 2 heavy rain, 3 thunderstorms; Snow 1 where it falls as snow; Fog 1 in fog.
    internal readonly float[] Wet, Snow, Fog;
    // The sea state, for the readout.
    internal readonly float[] Sea;
    internal readonly List<PictureStorm> Storms = new List<PictureStorm>();

    internal WeatherLattice(double south, double west, double step, int rows, int cols, DateTime utc, int seed)
    {
        if (!(step > 0) || rows < 2 || cols < 2) throw new ArgumentOutOfRangeException(nameof(step));
        South = south; West = west; Step = step; Rows = rows; Cols = cols; Utc = utc; Seed = seed;
        int n = rows * cols;
        U = new float[n]; V = new float[n]; Cloud = new float[n]; Wet = new float[n]; Snow = new float[n]; Fog = new float[n]; Sea = new float[n];
    }

    // It goes round the world: its east edge meets its west edge.
    internal bool Round => (Cols - 1) * Step >= 360 - 1e-6;

    // The lattice cell a place is in; false outside.
    internal bool Cell(double lat, double lon, out int row, out int col, out double fy, out double fx)
    {
        double y = (lat - South) / Step, x = (lon - 360 * Math.Floor((lon - West) / 360) - West) / Step;
        row = Math.Max(0, Math.Min(Rows - 2, (int)Math.Floor(y)));
        col = Math.Max(0, Math.Min(Cols - 2, (int)Math.Floor(x)));
        fy = Math.Max(0, Math.Min(1, y - row)); fx = Math.Max(0, Math.Min(1, x - col));
        return y >= -1e-9 && y <= Rows - 1 + 1e-9 && x >= -1e-9 && x <= Cols - 1 + 1e-9;
    }

    internal double At(float[] field, double lat, double lon)
    {
        if (!Cell(lat, lon, out int r, out int c, out double fy, out double fx)) return double.NaN;
        int i = r * Cols + c;
        return (field[i] * (1 - fx) + field[i + 1] * fx) * (1 - fy) + (field[i + Cols] * (1 - fx) + field[i + Cols + 1] * fx) * fy;
    }
}

internal struct PictureStorm
{
    internal double Lat, Lon, WindKn, CoreNm, OuterNm;
    internal bool Tropical;
}

// Where and how fine the picture is.
internal struct PictureFrame
{
    internal double South, West, Cell;
    internal int Width, Height;
    internal bool Night;      // shade the night side (off where the map does it itself)

    internal static PictureFrame Of(double south, double north, double west, double east, double cell, bool night) => new PictureFrame
    {
        South = south, West = west, Cell = cell, Night = night,
        Width = (int)Math.Ceiling((east - west) / cell - 1e-9), Height = (int)Math.Ceiling((north - south) / cell - 1e-9),
    };
}

// A picture that lies under the weather (sea ice): RGBA, straight alpha, its
// own size. Read between its pixels where the weather is painted finer.
internal sealed class PictureGround
{
    internal readonly byte[] Pixels;
    internal readonly PictureFrame Frame;
    private readonly bool[] rows;    // which rows have anything in them

    internal PictureGround(byte[] pixels, PictureFrame frame)
    {
        if (pixels.Length != frame.Width * frame.Height * 4) throw new ArgumentException("ground picture size");
        Pixels = pixels; Frame = frame; rows = new bool[frame.Height];
        for (int y = 0; y < frame.Height; y++)
            for (int i = y * frame.Width * 4 + 3, end = i + frame.Width * 4; i < end; i += 4)
                if (pixels[i] != 0) { rows[y] = true; break; }
    }

    // Colour times alpha, and alpha, 0..1.
    internal void At(double lat, double lon, out double r, out double g, out double b, out double a)
    {
        r = g = b = a = 0;
        double y = (lat - Frame.South) / Frame.Cell - 0.5, x = (lon - Frame.West) / Frame.Cell - 0.5;
        int y0 = Math.Max(0, Math.Min(Frame.Height - 1, (int)Math.Floor(y + 1e-6))), x0 = Math.Max(0, Math.Min(Frame.Width - 1, (int)Math.Floor(x + 1e-6)));
        int y1 = Math.Min(Frame.Height - 1, y0 + 1), x1 = Math.Min(Frame.Width - 1, x0 + 1);
        if (!rows[y0] && !rows[y1]) return;
        double fy = Math.Max(0, Math.Min(1, y - y0)), fx = Math.Max(0, Math.Min(1, x - x0));
        Add(y0, x0, (1 - fy) * (1 - fx), ref r, ref g, ref b, ref a); Add(y0, x1, (1 - fy) * fx, ref r, ref g, ref b, ref a);
        Add(y1, x0, fy * (1 - fx), ref r, ref g, ref b, ref a); Add(y1, x1, fy * fx, ref r, ref g, ref b, ref a);
    }

    private void Add(int y, int x, double w, ref double r, ref double g, ref double b, ref double a)
    {
        int o = (y * Frame.Width + x) * 4;
        double k = Pixels[o + 3] * w / 65025;
        if (k <= 0) return;
        r += Pixels[o] * k; g += Pixels[o + 1] * k; b += Pixels[o + 2] * k; a += 255 * k;
    }
}

internal static class WeatherPictureRules
{
    // The cloud's shape: carried by the wind for up to CarryHours, in two
    // sets half a period apart that fade into each other, so the picture
    // moves without a jump at any hour.
    internal const double CarryHours = 30, StepHours = 1.5, MaxTurn = 2.4;
    // The largest shift of rain against the lattice, degrees.
    internal const double ShapeDeg = 0.6;
    private const int Octaves = 5;
    private const double Rad = Math.PI / 180;

    // Half the processor's threads at the most: the game goes on drawing meanwhile.
    internal static readonly ParallelOptions Threads = new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) };

    // ---- the sun -----------------------------------------------------------------

    // Where the sun stands overhead: declination and longitude, degrees
    // (the usual low-precision series: within a degree and about a minute of time).
    internal static void SubSolar(DateTime utc, out double lat, out double lon)
    {
        double day = utc.DayOfYear - 1 + utc.TimeOfDay.TotalDays, g = 2 * Math.PI * day / 365.2422;
        lat = (0.006918 - 0.399912 * Math.Cos(g) + 0.070257 * Math.Sin(g) - 0.006758 * Math.Cos(2 * g) + 0.000907 * Math.Sin(2 * g)) / Rad;
        double equation = 229.18 * (0.000075 + 0.001868 * Math.Cos(g) - 0.032077 * Math.Sin(g) - 0.014615 * Math.Cos(2 * g) - 0.040849 * Math.Sin(2 * g));
        lon = -15 * (utc.TimeOfDay.TotalHours - 12 + equation / 60);
        lon -= 360 * Math.Floor((lon + 180) / 360);
    }

    // The sine of the sun's height above the horizon.
    internal static double SunHeight(double lat, double lon, double sunLat, double sunLon) =>
        Math.Sin(lat * Rad) * Math.Sin(sunLat * Rad) + Math.Cos(lat * Rad) * Math.Cos(sunLat * Rad) * Math.Cos((lon - sunLon) * Rad);

    // 0 by day, 1 at night, between them from sunset to nautical twilight.
    internal static double NightOf(double sunHeight) => Smooth((0.02 - sunHeight) / 0.22);

    // ---- rain rate -----------------------------------------------------------------

    // The rate for a wetness between the lattice's classes: from 0.5 up it
    // rains; 1 about 1 mm/h, 2 about 4, 3 about 12 (a battle's thunderstorm).
    internal static double RateOf(double wet)
    {
        if (!(wet >= 0.5)) return 0;
        return wet < 1 ? 0.1 * Math.Pow(10, (wet - 0.5) * 2) : wet < 2 ? Math.Pow(4, wet - 1) : Math.Min(60, 4 * Math.Pow(3, wet - 2));
    }

    // Rain colours by rate: value (mm/h), red, green, blue, opacity.
    internal static readonly double[][] RainStops =
    {
        new[] { 0.1, 164.0, 212, 255, 0.70 },
        new[] { 0.4, 132.0, 194, 255, 0.86 },
        new[] { 1.5, 98.0, 168, 255, 0.92 },
        new[] { 4.0, 72.0, 130, 250, 0.94 },
        new[] { 7.0, 78.0, 84, 222, 0.95 },
        new[] { 10.5, 134.0, 56, 190, 0.96 },
        new[] { 16.0, 236.0, 48, 104, 0.97 },
        new[] { 26.0, 252.0, 140, 44, 0.97 },
        new[] { 42.0, 255.0, 230, 84, 0.98 },
    };

    internal static readonly double[][] SnowStops =
    {
        new[] { 0.1, 224.0, 254, 254, 0.66 },
        new[] { 1.0, 196.0, 252, 254, 0.86 },
        new[] { 3.5, 150.0, 240, 252, 0.93 },
        new[] { 9.0, 110.0, 206, 246, 0.95 },
    };

    // A colour on one of the scales; the rate runs evenly in its logarithm.
    internal static void ColourOf(double[][] stops, double rate, out double r, out double g, out double b, out double a)
    {
        int k = 1;
        while (k < stops.Length - 1 && rate > stops[k][0]) k++;
        double[] p = stops[k - 1], q = stops[k];
        double f = Math.Max(0, Math.Min(1, Math.Log(Math.Max(rate, 1e-6) / p[0]) / Math.Log(q[0] / p[0])));
        r = p[1] + (q[1] - p[1]) * f; g = p[2] + (q[2] - p[2]) * f; b = p[3] + (q[3] - p[3]) * f; a = p[4] + (q[4] - p[4]) * f;
    }

    // The colour bar under the picture: rain by its rate along a logarithm,
    // then snow's colour at the end. Offset 0..1 and red, green, blue.
    private const double RainShare = 0.84;

    private static double LegendOffset(double rate) => RainShare * Math.Log(rate / RainStops[0][0]) / Math.Log(RainStops[RainStops.Length - 1][0] / RainStops[0][0]);

    internal static double[][] LegendStops()
    {
        var stops = new List<double[]>();
        foreach (var s in RainStops) stops.Add(new[] { LegendOffset(s[0]), s[1], s[2], s[3] });
        double[] snow = SnowStops[1];
        stops.Add(new[] { RainShare + 0.001, 20.0, 24, 32 });
        stops.Add(new[] { RainShare + 0.03, 20.0, 24, 32 });
        stops.Add(new[] { RainShare + 0.031, snow[1], snow[2], snow[3] });
        stops.Add(new[] { 1.0, SnowStops[2][1], SnowStops[2][2], SnowStops[2][3] });
        return stops.ToArray();
    }

    internal static (double Offset, string Text)[] LegendTicks() => new[]
    {
        (0.0, "0.1"), (LegendOffset(1), "1"), (LegendOffset(4), "4"), (LegendOffset(12), "12"), (LegendOffset(35), "35"), (0.94, "Snow"),
    };

    // The tile's own small preview: sea, cloud, light rain, heavy rain, thunder.
    internal static double[][] PreviewStops() => new[]
    {
        new[] { 0.0, 18.0, 34, 66 }, new[] { 0.22, 60.0, 76, 104 }, new[] { 0.42, 214.0, 218, 226 }, new[] { 0.55, 132.0, 194, 255 },
        new[] { 0.7, 72.0, 130, 250 }, new[] { 0.82, 134.0, 56, 190 }, new[] { 0.92, 236.0, 48, 104 }, new[] { 1.0, 255.0, 230, 84 },
    };

    // ---- words ----------------------------------------------------------------------

    // What the readout says of a place. cloudIndex (0..8), wet (0 dry, 1 rain,
    // 2 heavy, 3 thunder), snow and fog are the weather model's answer; the
    // rate comes from the picture and is held to what that answer means, so
    // the two never disagree.
    internal static string Words(int cloudIndex, int wet, bool snow, bool fog, bool day, double rate)
    {
        if (wet <= 0)
            return fog ? (cloudIndex >= 7 ? "Fog under cloud" : "Fog") : cloudIndex == 0 ? (day ? "Sunshine" : "Clear night") : cloudIndex <= 3 ? (day ? "Sunny spells" : "Clear spells") : cloudIndex <= 6 ? "Broken cloud" : "Overcast";
        double held = wet == 1 ? Math.Max(0.2, Math.Min(2.4, rate)) : wet == 2 ? Math.Max(2.5, Math.Min(9.5, rate)) : Math.Max(8, Math.Min(60, rate));
        string what =
            wet >= 3 ? (snow ? "Thunder and snow" : "Thunderstorms") :
            snow ? (wet == 2 ? "Heavy snow" : cloudIndex <= 6 ? "Snow showers" : "Snow") :
            wet == 2 ? (cloudIndex <= 6 ? "Heavy showers" : "Heavy rain") :
            cloudIndex <= 3 ? (day ? "Sunshine and showers" : "Clear spells and showers") : cloudIndex <= 6 ? "Showers" : held < 0.75 ? "Light rain" : "Rain";
        return what + (fog ? " and fog" : "") + " · " + held.ToString(held < 9.95 ? "0.0" : "0", CultureInfo.InvariantCulture) + " mm/h";
    }

    // ---- the globe -------------------------------------------------------------------

    // A patch of the map's globe: a point of the unit sphere every `step`
    // degrees (x, y up, z as the game's map has them, longitude 0 on x), its
    // place in the picture, and triangles that face outward in the order of
    // the game's own terrain.
    internal static void GlobePatch(double south, double north, double west, double east, double step, out float[] xyz, out float[] uv, out int[] triangles)
    {
        int rows = Math.Max(1, (int)Math.Ceiling((north - south) / step - 1e-9)), cols = Math.Max(1, (int)Math.Ceiling((east - west) / step - 1e-9));
        xyz = new float[(rows + 1) * (cols + 1) * 3]; uv = new float[(rows + 1) * (cols + 1) * 2]; triangles = new int[rows * cols * 6];
        for (int r = 0; r <= rows; r++)
            for (int c = 0; c <= cols; c++)
            {
                int i = r * (cols + 1) + c;
                double v = (double)r / rows, u = (double)c / cols, lat = (south + (north - south) * v) * Rad, lon = (west + (east - west) * u) * Rad;
                xyz[i * 3] = (float)(Math.Cos(lat) * Math.Cos(lon)); xyz[i * 3 + 1] = (float)Math.Sin(lat); xyz[i * 3 + 2] = (float)(Math.Cos(lat) * Math.Sin(lon));
                uv[i * 2] = (float)u; uv[i * 2 + 1] = (float)v;
            }
        int t = 0;
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < cols; c++)
            {
                int a = r * (cols + 1) + c, b = a + 1, d = a + cols + 1, e = d + 1;
                triangles[t++] = a; triangles[t++] = d; triangles[t++] = b;
                triangles[t++] = d; triangles[t++] = e; triangles[t++] = b;
            }
    }

    // ---- the seam ---------------------------------------------------------------------

    // Dynamic Campaign Mod's weather does not go round the world: at the
    // meridian where its map begins and ends (101 W in GCO, the date line in
    // the editor) the wind of one side knows nothing of the other's. The two
    // are led to their mean there over SeamDeg on each side, so that cloud
    // carried by the wind is not torn along a meridian.
    internal const double SeamDeg = 9;

    internal static void JoinSeam(WeatherLattice g)
    {
        if (!g.Round) return;
        int n = Math.Min(g.Cols / 4, (int)Math.Round(SeamDeg / g.Step));
        foreach (float[] f in new[] { g.U, g.V, g.Cloud })
            for (int r = 0; r < g.Rows; r++)
            {
                int first = r * g.Cols, last = first + g.Cols - 1;
                float west = f[first], east = f[last], mean = (west + east) / 2;
                for (int i = 0; i < n; i++)
                {
                    float share = (float)(1 - Smooth(i / (double)n));
                    f[first + i] += (mean - west) * share;
                    f[last - i] += (mean - east) * share;
                }
            }
        foreach (float[] f in new[] { g.Cloud }) for (int i = 0; i < f.Length; i++) f[i] = Math.Max(0, Math.Min(1, f[i]));
    }

    // ---- names ----------------------------------------------------------------------

    internal struct MapName
    {
        internal string Text;
        internal double Lat, Lon;
        internal bool Sea;
        internal MapName(string text, double lat, double lon, bool sea) { Text = text; Lat = lat; Lon = lon; Sea = sea; }
    }

    // Set where no base or capital of the campaign map has its own name.
    internal static readonly MapName[] Names =
    {
        new MapName("Europe", 50.5, 25, false), new MapName("Asia", 47, 92, false), new MapName("Africa", 6, 20, false), new MapName("Australia", -25, 134, false),
        new MapName("North America", 47, -103, false), new MapName("South America", -11, -58, false), new MapName("Antarctica", -76, 60, false),
        new MapName("North Atlantic\nOcean", 34, -42, true), new MapName("South Atlantic\nOcean", -27, -14, true), new MapName("Indian\nOcean", -20, 78, true),
        new MapName("North Pacific\nOcean", 34, -168, true), new MapName("South Pacific\nOcean", -30, -128, true), new MapName("Southern\nOcean", -58, 110, true), new MapName("Arctic\nOcean", 82, 170, true),
    };

    // ---- noise ---------------------------------------------------------------------

    private static readonly byte[] Perm = Permutation();
    private static readonly float[] Gx = new float[256], Gy = new float[256], Gz = new float[256];

    private static byte[] Permutation()
    {
        var p = new byte[256];
        for (int i = 0; i < 256; i++) p[i] = (byte)i;
        uint s = 0x5E57_0001;
        for (int i = 255; i > 0; i--)
        {
            s ^= s << 13; s ^= s >> 17; s ^= s << 5;
            int j = (int)(s % (uint)(i + 1));
            (p[i], p[j]) = (p[j], p[i]);
        }
        return p;
    }

    static WeatherPictureRules()
    {
        // Directions spread evenly over the sphere.
        for (int i = 0; i < 256; i++)
        {
            double z = 1 - (i + 0.5) / 128, r = Math.Sqrt(1 - z * z), a = i * 2.399963229728653;
            Gx[i] = (float)(r * Math.Cos(a)); Gy[i] = (float)(r * Math.Sin(a)); Gz[i] = (float)z;
        }
    }

    // Gradient noise in space, about -1..1.
    internal static float Noise(float x, float y, float z, int seed)
    {
        int xi = Floor(x), yi = Floor(y), zi = Floor(z);
        float fx = x - xi, fy = y - yi, fz = z - zi;
        float u = fx * fx * fx * (fx * (fx * 6 - 15) + 10), v = fy * fy * fy * (fy * (fy * 6 - 15) + 10), w = fz * fz * fz * (fz * (fz * 6 - 15) + 10);
        var p = Perm;
        int x0 = p[(xi + seed) & 255], x1 = p[(xi + 1 + seed) & 255];
        int a = p[(x0 + yi) & 255], b = p[(x0 + yi + 1) & 255], c = p[(x1 + yi) & 255], d = p[(x1 + yi + 1) & 255];
        float n000 = Dot(p[(a + zi) & 255], fx, fy, fz), n001 = Dot(p[(a + zi + 1) & 255], fx, fy, fz - 1);
        float n010 = Dot(p[(b + zi) & 255], fx, fy - 1, fz), n011 = Dot(p[(b + zi + 1) & 255], fx, fy - 1, fz - 1);
        float n100 = Dot(p[(c + zi) & 255], fx - 1, fy, fz), n101 = Dot(p[(c + zi + 1) & 255], fx - 1, fy, fz - 1);
        float n110 = Dot(p[(d + zi) & 255], fx - 1, fy - 1, fz), n111 = Dot(p[(d + zi + 1) & 255], fx - 1, fy - 1, fz - 1);
        float n00 = n000 + (n001 - n000) * w, n01 = n010 + (n011 - n010) * w, n10 = n100 + (n101 - n100) * w, n11 = n110 + (n111 - n110) * w;
        float n0 = n00 + (n01 - n00) * v, n1 = n10 + (n11 - n10) * v;
        return n0 + (n1 - n0) * u;
    }

    private static int Floor(float f) { int i = (int)f; return f < i ? i - 1 : i; }
    private static float Dot(int g, float x, float y, float z) => Gx[g] * x + Gy[g] * y + Gz[g] * z;

    // Several sizes of noise at a place on the unit sphere: the first about
    // eight degrees across, each next half that. Mean 0, spread about 1.
    // `fine` is the same without its two largest sizes: patches of two
    // degrees and less, for the ragged edge of rain.
    internal static float Cloudy(float x, float y, float z, int seed, int octaves, out float fine)
    {
        float sum = 0, size = 1, scale = 7.3f, total = 0, small = 0, few = 0;
        for (int k = 0; k < octaves; k++)
        {
            float part = size * Noise(x * scale + 11.3f * k, y * scale - 7.1f * k, z * scale + 3.7f * k, seed + 37 * k);
            sum += part; total += size * size;
            if (k >= 2) { small += part; few += size * size; }
            size *= 0.62f; scale *= 2.07f;
        }
        fine = few > 0 ? small / (0.27f * (float)Math.Sqrt(few)) : 0;
        return sum / (0.27f * (float)Math.Sqrt(total));
    }

    internal static double Smooth(double t) { t = Math.Max(0, Math.Min(1, t)); return t * t * (3 - 2 * t); }

    // How far noise with a normal spread must rise for that share of the sky to be cloud.
    internal static double Threshold(double cover)
    {
        double c = Math.Max(0.005, Math.Min(0.995, cover));
        // Logistic stand-in for the inverse normal: within 0.05 of it from 2 % to 98 %.
        return -Math.Log(c / (1 - c)) / 1.702;
    }

    // ---- the wind's work -------------------------------------------------------------

    // For every lattice point, where on the unit sphere its air was `hours`
    // ago in this hour's wind: x, y, z in three arrays' order (3 per point).
    // Fast turning (the heart of a low) is held to MaxTurn radians, beyond
    // which cloud would only be wound finer than the picture shows.
    internal static float[] Departures(WeatherLattice g, double hours)
    {
        int rows = g.Rows, cols = g.Cols;
        var result = new float[rows * cols * 3];
        int steps = Math.Max(1, (int)Math.Ceiling(hours / StepHours));
        double dt = hours / steps;
        Parallel.For(0, rows, Threads, r =>
        {
            double lat0 = g.South + r * g.Step, cos0 = Math.Max(0.12, Math.Cos(lat0 * Rad));
            for (int c = 0; c < cols; c++)
            {
                int i = r * cols + c;
                // Turning, radians an hour: the wind's curl over the lattice.
                int cw = c > 0 ? i - 1 : i, ce = c < cols - 1 ? i + 1 : i, rs = r > 0 ? i - cols : i, rn = r < rows - 1 ? i + cols : i;
                double curl = (g.V[ce] - g.V[cw]) / ((ce - cw) * g.Step * 60 * cos0) - (g.U[rn] - g.U[rs]) / ((rn - rs) / (double)cols * g.Step * 60);
                double turn = Math.Abs(curl) / 2 * hours, hold = turn > MaxTurn ? MaxTurn / turn : 1;
                double lat = lat0, lon = g.West + c * g.Step, h = dt * hold;
                for (int k = 0; k < steps; k++)
                {
                    if (!g.Cell(lat, lon, out int rr, out int cc, out double fy, out double fx) && !(lat >= g.South - 3 && lat <= g.South + (rows - 1) * g.Step + 3)) break;
                    int j = rr * cols + cc;
                    double w00 = (1 - fx) * (1 - fy), w01 = fx * (1 - fy), w10 = (1 - fx) * fy, w11 = fx * fy;
                    double u = g.U[j] * w00 + g.U[j + 1] * w01 + g.U[j + cols] * w10 + g.U[j + cols + 1] * w11;
                    double v = g.V[j] * w00 + g.V[j + 1] * w01 + g.V[j + cols] * w10 + g.V[j + cols + 1] * w11;
                    lat -= v * h / 60;
                    lon -= u * h / (60 * Math.Max(0.12, Math.Cos(lat * Rad)));
                }
                double cl = Math.Cos(lat * Rad);
                result[i * 3] = (float)(cl * Math.Cos(lon * Rad));
                result[i * 3 + 1] = (float)(cl * Math.Sin(lon * Rad));
                result[i * 3 + 2] = (float)Math.Sin(lat * Rad);
            }
        });
        return result;
    }

    // The two sets of cloud shapes for an hour: how long each has been
    // carried, its number (its own noise) and its share.
    internal static void Sets(DateTime utc, out double age0, out int number0, out double share0, out double age1, out int number1, out double share1)
    {
        double hours = (utc - new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalHours;
        double p0 = Math.Floor(hours / CarryHours), p1 = Math.Floor(hours / CarryHours + 0.5);
        age0 = hours - p0 * CarryHours; age1 = hours + CarryHours / 2 - p1 * CarryHours;
        number0 = 2 * (int)p0; number1 = 2 * (int)p1 + 1;
        share0 = 1 - Math.Abs(2 * age0 / CarryHours - 1); share1 = 1 - share0;
        double norm = 1 / Math.Sqrt(share0 * share0 + share1 * share1);
        share0 *= norm; share1 *= norm;
    }

    // ---- the picture -------------------------------------------------------------------

    // A field with its cells' corners taken off: the model draws its rain and
    // cloud classes from noise on a five-degree lattice, whose squares would
    // show. Averaged over SoftDeg each way (as wide on the ground at every
    // latitude), twice, which makes the edge a slope; the cloud's own shape
    // then decides where on that slope the rain ends.
    internal const double SoftDeg = 1.0;

    internal static float[] Soften(WeatherLattice g, float[] field)
    {
        int rows = g.Rows, cols = g.Cols, across = Math.Max(1, (int)Math.Round(SoftDeg / g.Step));
        bool round = g.Round;
        var a = (float[])field.Clone();
        var b = new float[a.Length];
        for (int pass = 0; pass < 2; pass++)
        {
            float[] from = a, to = b;
            Parallel.For(0, rows, Threads, r =>
            {
                double cos = Math.Max(0.12, Math.Cos((g.South + r * g.Step) * Rad));
                int half = Math.Min(cols / 4, (int)Math.Round(across / cos)), o = r * cols, period = cols - 1;
                int At(int c) => round ? ((c % period) + period) % period : Math.Max(0, Math.Min(cols - 1, c));
                double sum = 0;
                for (int c = -half; c <= half; c++) sum += from[o + At(c)];
                for (int c = 0; c < cols; c++)
                {
                    to[o + c] = (float)(sum / (2 * half + 1));
                    sum += from[o + At(c + half + 1)] - from[o + At(c - half)];
                }
            });
            Parallel.For(0, cols, Threads, c =>
            {
                double sum = 0;
                int At(int r) => Math.Max(0, Math.Min(rows - 1, r)) * cols + c;
                for (int r = -across; r <= across; r++) sum += to[At(r)];
                for (int r = 0; r < rows; r++)
                {
                    from[r * cols + c] = (float)(sum / (2 * across + 1));
                    sum += to[At(r + across + 1)] - to[At(r - across)];
                }
            });
        }
        return a;
    }

    // Small shifts for the rain, degrees north and east for each lattice
    // point: they break the lattice's smooth outlines, ShapeDeg at the most.
    private static void Shifts(WeatherLattice g, float[] from, int seed, float[] north, float[] east)
    {
        Parallel.For(0, g.Rows * g.Cols / 1024 + 1, Threads, block =>
        {
            for (int i = block * 1024, end = Math.Min(north.Length, i + 1024); i < end; i++)
            {
                float x = from[i * 3] * 2.2f, y = from[i * 3 + 1] * 2.2f, z = from[i * 3 + 2] * 2.2f;
                north[i] = (float)(ShapeDeg / 1.4142 * Math.Max(-1, Math.Min(1, 0.6 * Cloudy(x, y, z, seed + 501, 3, out _))));
                east[i] = (float)(ShapeDeg / 1.4142 * Math.Max(-1, Math.Min(1, 0.6 * Cloudy(x, y, z, seed + 907, 3, out _))));
            }
        });
    }

    // What a pixel shows: used by Paint for every pixel and by the readout
    // for the one under the cursor.
    internal struct Sky
    {
        internal double Cover;      // the picture's cloud here, 0..1
        internal double Thick;      // how bright that cloud is, 0..1
        internal double Rate;       // mm an hour, rain or (as water) snow
        internal double Snow;       // the share of it that is snow, 0..1
        internal double Fog;        // 0..1
    }

    // One hour made ready to paint: the wind's work is done once, then any
    // picture or place reads from it. Safe to read from several threads.
    internal sealed class Prepared
    {
        internal readonly WeatherLattice Lattice;
        private readonly float[] from0, from1, north, east, cloud, wetness, any, snowy, foggy;
        private readonly int seed0, seed1;
        private readonly float share0, share1;
        internal readonly double SunLat, SunLon;
        internal PictureGround Ground;    // under night, fog, cloud and rain; null for none

        internal Prepared(WeatherLattice g)
        {
            Lattice = g;
            Sets(g.Utc, out double age0, out int number0, out double s0, out double age1, out int number1, out double s1);
            from0 = Departures(g, age0); from1 = Departures(g, age1);
            share0 = (float)s0; share1 = (float)s1;
            seed0 = Hash(g.Seed, number0); seed1 = Hash(g.Seed, number1);
            north = new float[g.Rows * g.Cols]; east = new float[g.Rows * g.Cols];
            Shifts(g, s0 >= s1 ? from0 : from1, s0 >= s1 ? seed0 : seed1, north, east);
            cloud = Soften(g, g.Cloud); wetness = Soften(g, g.Wet); snowy = Soften(g, g.Snow); foggy = Soften(g, g.Fog);
            var wetAtAll = new float[g.Wet.Length];
            for (int i = 0; i < wetAtAll.Length; i++) wetAtAll[i] = g.Wet[i] > 0 ? 1 : 0;
            any = Soften(g, wetAtAll);
            SubSolar(g.Utc, out SunLat, out SunLon);
        }

        private static int Hash(int a, int b)
        {
            unchecked
            {
                uint h = (uint)a * 2654435761u ^ (uint)b * 2246822519u;
                h ^= h >> 15; h *= 3266489917u; h ^= h >> 13;
                return (int)(h & 255);
            }
        }

        private static float Lerp(float[] f, int i, int cols, float fy, float fx) =>
            (f[i] * (1 - fx) + f[i + 1] * fx) * (1 - fy) + (f[i + cols] * (1 - fx) + f[i + cols + 1] * fx) * fy;

        private static float Lerp3(float[] f, int i, int cols, float fy, float fx, int k) =>
            (f[i * 3 + k] * (1 - fx) + f[i * 3 + 3 + k] * fx) * (1 - fy) + (f[(i + cols) * 3 + k] * (1 - fx) + f[(i + cols) * 3 + 3 + k] * fx) * fy;

        internal Sky At(double lat, double lon)
        {
            var g = Lattice;
            if (!g.Cell(lat, lon, out int r, out int c, out double fy, out double fx)) return default;
            return At(lat, lon, r * g.Cols + c, (float)fy, (float)fx);
        }

        internal Sky At(double lat, double lon, int i, float fy, float fx)
        {
            var g = Lattice;
            int cols = g.Cols;
            float n = share0 * Cloudy(Lerp3(from0, i, cols, fy, fx, 0), Lerp3(from0, i, cols, fy, fx, 1), Lerp3(from0, i, cols, fy, fx, 2), seed0, Octaves, out float fine0)
                    + share1 * Cloudy(Lerp3(from1, i, cols, fy, fx, 0), Lerp3(from1, i, cols, fy, fx, 1), Lerp3(from1, i, cols, fy, fx, 2), seed1, Octaves, out float fine1);
            float fine = share0 * fine0 + share1 * fine1;
            double cover = Lerp(cloud, i, cols, fy, fx), fog = Lerp(foggy, i, cols, fy, fx);

            // Rain, a little off its lattice place.
            g.Cell(lat + Lerp(north, i, cols, fy, fx), lon + Lerp(east, i, cols, fy, fx), out int wr, out int wc, out double wy, out double wx);
            int j = wr * cols + wc;
            double wet = Lerp(wetness, j, cols, (float)wy, (float)wx), snow = 0;
            if (wet > 0.02) snow = Math.Min(1, Lerp(snowy, j, cols, (float)wy, (float)wx) / Math.Max(0.01, Lerp(any, j, cols, (float)wy, (float)wx)));

            // Over the Antarctic plateau, which no climate zone of the campaign covers, it never rains.
            if (lat < -70) snow = Math.Max(snow, Smooth((-70 - lat) / 4));

            double bright = 0;
            foreach (var s in g.Storms)
            {
                if (!s.Tropical) continue;
                double dn = (lat - s.Lat) * 60;
                if (Math.Abs(dn) > s.OuterNm) continue;
                double de = lon - s.Lon;
                de -= 360 * Math.Floor((de + 180) / 360);
                de *= 60 * Math.Cos(s.Lat * Rad);
                double d = Math.Sqrt(de * de + dn * dn);
                if (d > s.OuterNm) continue;
                double strength = Smooth((s.WindKn - 25) / 45), hemisphere = s.Lat >= 0 ? 1 : -1;
                // Two arms on a spiral that opens outward, turning in the storm's own sense.
                double angle = Math.Atan2(dn, de) * hemisphere, arm = Math.Cos(2 * (angle - 2.6 * Math.Log(Math.Max(d, 1) / Math.Max(s.CoreNm, 1))));
                double shield = Smooth(1.35 - d / (0.42 * s.OuterNm)), arms = Smooth(1.15 - d / s.OuterNm) * (1 - shield);
                cover = cover + (1 - cover) * strength * (0.96 * shield + 0.62 * arms * (0.5 + 0.5 * arm));
                cover -= strength * arms * 0.45 * (0.5 - 0.5 * arm);
                bright = Math.Max(bright, strength * (0.75 * shield + 0.3 * arms * Math.Max(0, arm)));
                wet += strength * arm * 0.35 * (shield > 0.05 ? 1 - 0.5 * shield : arms) * (wet > 0.2 ? 1 : 0);
                double eye = s.WindKn >= 64 ? Smooth(1.6 - d / (0.55 * s.CoreNm)) : 0;
                if (eye > 0) { cover *= 1 - eye; wet *= 1 - eye; }
            }

            var sky = new Sky { Fog = fog };
            // Rain falls from cloud: the sky closes toward it, and thicker cloud rains more.
            cover = Math.Max(cover, 0.95 * Smooth(wet / 0.7));
            wet += (0.16 * Math.Max(-2.2, Math.Min(2.2, n)) + 0.42 * Math.Max(-2.4, Math.Min(2.6, fine)) - 0.04) * Smooth(wet / 0.3);
            sky.Rate = RateOf(wet);
            sky.Snow = snow;
            double rise = n - Threshold(cover);
            sky.Cover = Smooth((rise + 0.75) / 1.7);
            sky.Thick = Math.Max(Math.Max(0, Math.Min(1, 0.12 + 0.36 * rise)), bright * Math.Min(1, sky.Cover * 1.4));
            return sky;
        }
    }

    internal const double CloudOpacity = 0.80, NightOpacity = 0.40, FogOpacity = 0.34;

    // The picture's pixels: RGBA, 8 bits each, straight (not premultiplied)
    // colour, the first row the southernmost, as a Unity texture holds them.
    internal static byte[] Paint(Prepared p, PictureFrame q, byte[] reuse = null)
    {
        int w = q.Width, h = q.Height;
        var g = p.Lattice;
        byte[] pixels = reuse != null && reuse.Length == w * h * 4 ? reuse : new byte[w * h * 4];
        // Each column's lattice cell, once.
        var col = new int[w];
        var fxs = new float[w];
        for (int x = 0; x < w; x++)
        {
            g.Cell(g.South, q.West + (x + 0.5) * q.Cell, out _, out col[x], out _, out double fx);
            fxs[x] = (float)fx;
        }
        double sinSun = Math.Sin(p.SunLat * Rad), cosSun = Math.Cos(p.SunLat * Rad);
        Parallel.For(0, h, Threads, y =>
        {
            double lat = q.South + (y + 0.5) * q.Cell;
            bool inside = g.Cell(lat, g.West, out int row, out _, out double fy, out _);
            double sinLat = Math.Sin(lat * Rad) * sinSun, cosLat = Math.Cos(lat * Rad) * cosSun;
            int o = y * w * 4;
            for (int x = 0; x < w; x++, o += 4)
            {
                double lon = q.West + (x + 0.5) * q.Cell;
                double r = 0, gr = 0, b = 0, a = 0;   // premultiplied while it is built
                p.Ground?.At(lat, lon, out r, out gr, out b, out a);
                double night = q.Night ? NightOf(sinLat + cosLat * Math.Cos((lon - p.SunLon) * Rad)) : 0;
                if (night > 0) Over(ref r, ref gr, ref b, ref a, 0.012, 0.02, 0.05, NightOpacity * night);
                if (inside)
                {
                    var s = p.At(lat, lon, row * g.Cols + col[x], (float)fy, fxs[x]);
                    double dim = 1 - 0.38 * night;
                    if (s.Fog > 0.02) Over(ref r, ref gr, ref b, ref a, 0.80 * dim, 0.82 * dim, 0.83 * dim, FogOpacity * Smooth(s.Fog));
                    if (s.Cover > 0.004)
                    {
                        double light = (0.735 + 0.225 * s.Thick) * dim;
                        Over(ref r, ref gr, ref b, ref a, light, light * 1.012, Math.Min(1, light * 1.045), s.Cover * (CloudOpacity - 0.18 * (1 - s.Thick)));
                    }
                    if (s.Rate > 0)
                    {
                        ColourOf(RainStops, s.Rate, out double cr, out double cg, out double cb, out double ca);
                        if (s.Snow > 0)
                        {
                            ColourOf(SnowStops, s.Rate, out double sr, out double sg, out double sb, out double sa);
                            double k = Smooth((s.Snow - 0.35) / 0.3);
                            cr += (sr - cr) * k; cg += (sg - cg) * k; cb += (sb - cb) * k; ca += (sa - ca) * k;
                        }
                        double glow = (1 - 0.14 * night) / 255;
                        Over(ref r, ref gr, ref b, ref a, cr * glow, cg * glow, cb * glow, ca);
                    }
                }
                double un = a > 0 ? 255 / a : 0;
                pixels[o] = (byte)Math.Min(255, r * un + 0.5);
                pixels[o + 1] = (byte)Math.Min(255, gr * un + 0.5);
                pixels[o + 2] = (byte)Math.Min(255, b * un + 0.5);
                pixels[o + 3] = (byte)Math.Min(255, a * 255 + 0.5);
            }
        });
        return pixels;
    }

    private static void Over(ref double r, ref double g, ref double b, ref double a, double cr, double cg, double cb, double ca)
    {
        double k = 1 - ca;
        r = cr * ca + r * k; g = cg * ca + g * k; b = cb * ca + b * k; a = ca + a * k;
    }
}
