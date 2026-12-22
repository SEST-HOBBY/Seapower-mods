using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Sest.RuntimeFixes;

// Gridded weather data sets (format mno-weather-grid/1), the pure part: no
// game, Unity or DCM types, so tests/WeatherGridTests.cs runs all of it.
// Owner, 22 Dec 2026: "the point about the weather is the ability to load in
// complex data sets and telemetry, as well as play through a scenario that
// may take some time and see the weather change or experience different
// weather in different locations as you would in real life".
//
// A grid is weather on a regular latitude/longitude lattice at regular time
// steps: a forecast or a reanalysis fetched beforehand
// (tools/fetch_weather_grid.py), measured telemetry or any other table
// converted by the same tool, or, in memory, Dynamic Campaign Mod's own
// weather model sampled around a battle (BattleZones.cs). The game never
// goes online: the runtime only reads files already on disk, and a file
// always says what kind of data it holds (Kinds) and where it came from.
//
// The weather at a place and time is interpolated: between the four lattice
// points around the place and between the two steps around the time. Wind is
// interpolated as a vector, so a shift from north-west to north-east passes
// through north, never through the south. The game's own terms (sea state
// 0-12, eight wind points, rain, snow, thunder, fog) are read off the
// interpolated numbers: rain from 0.2 mm/h, fog under 1 km of visibility,
// snow and thunder where the nearer points have them. A place outside the
// lattice reads its nearest edge; a time before the first step or after the
// last reads that step (the weather then holds).
//
// MissionWeatherField takes a grid as its backdrop (GridBackdrop): the view,
// the sensors, the forecast and the map then read the grid where the field
// would read the mission's one written weather.
internal struct GridSample
{
    internal ViewWeather Weather;      // Clouds: a cover name from CloudPct, null when the grid has none
    internal double RainMmH;           // liquid rain at the surface, 0 when dry or snowing
    internal double WindKt, WindFromDeg;
    internal double GustKt, WaveM, VisKm, CloudPct;   // NaN when the grid has none

    internal MetocState ToMetoc()
    {
        var s = MetocState.Of(Weather);
        s.WindKnots = WindKt; s.GustKnots = GustKt; s.WaveMetres = WaveM; s.VisibilityKm = VisKm;
        return s;
    }
}

internal sealed class WeatherGrid
{
    internal const string Format = "mno-weather-grid/1";
    // What a file may call its data. "model" is kept for lattices made in
    // memory from a weather model; a file may not claim it.
    internal static readonly string[] Kinds = { "forecast", "reanalysis", "climatological", "observed", "synthetic" };
    internal const int MaxSide = 400, MaxSteps = 2000, MaxValues = 250000;
    internal const double RainMmH = 0.2, FogKm = 1.0;

    internal string Path, Name, Kind, Source, Licence;
    internal DateTime Retrieved, Start;
    internal double StepMinutes;
    internal double Lat0, Lon0, DLat, DLon;   // south-west corner, spacing in degrees (both positive)
    internal int Rows, Cols, Steps;           // rows south to north, columns west to east

    // One value per step, row and column: [(step * Rows + row) * Cols + col].
    internal float[] Sea, WindE, WindN, Rain, Snow, Thunder, Vis, Cloud, Wave, Gust;   // Vis..Gust may be null

    internal int Count => Rows * Cols * Steps;
    internal DateTime End => Start.AddMinutes(StepMinutes * (Steps - 1));
    internal double LatMax => Lat0 + DLat * (Rows - 1);
    internal double LonSpan => DLon * (Cols - 1);

    internal string SourceLine => Source + " (" + Kind + ")" +
        (Retrieved == default ? "" : ", retrieved " + Retrieved.ToString("yyyy-MM-dd HH:mm'Z'", CultureInfo.InvariantCulture));

    // An empty lattice to fill (BattleZones, tests).
    internal static WeatherGrid Make(string kind, string source, double lat0, double lon0, double dLat, double dLon, int rows, int cols, DateTime start, double stepMinutes, int steps)
    {
        var g = new WeatherGrid
        {
            Kind = kind, Source = source, Licence = "", Name = "", Lat0 = lat0, Lon0 = lon0, DLat = dLat, DLon = dLon, Rows = rows, Cols = cols,
            Start = DateTime.SpecifyKind(start, DateTimeKind.Utc), StepMinutes = stepMinutes, Steps = steps,
        };
        int n = g.Count;
        g.Sea = new float[n]; g.WindE = new float[n]; g.WindN = new float[n]; g.Rain = new float[n]; g.Snow = new float[n]; g.Thunder = new float[n];
        return g;
    }

    internal int Index(int step, int row, int col) => (step * Rows + row) * Cols + col;

    // The wind a point holds, from knots and the direction it blows from.
    internal void SetWind(int i, double knots, double fromDeg)
    {
        double a = fromDeg * Math.PI / 180;
        WindE[i] = (float)(knots * Math.Sin(a));
        WindN[i] = (float)(knots * Math.Cos(a));
    }

    // West to east from Lon0, 0..360.
    private double East(double lon)
    {
        double d = (lon - Lon0) % 360;
        if (d < 0) d += 360;
        // A point just west of the lattice reads as just west, not 359 degrees east.
        if (d > LonSpan && d - 360 >= -(360 - LonSpan) / 2) d -= 360;
        return d;
    }

    internal bool Covers(double lat, double lon)
    {
        double e = East(lon);
        return lat >= Lat0 - 1e-9 && lat <= LatMax + 1e-9 && e >= -1e-9 && e <= LonSpan + 1e-9;
    }

    // How far inside the lattice a point is, in degrees to its nearest edge (negative outside).
    internal double Inside(double lat, double lon)
    {
        double e = East(lon);
        return Math.Min(Math.Min(lat - Lat0, LatMax - lat), Math.Min(e, LonSpan - e));
    }

    // The step a time falls on, with its fraction (0 at the first step, Steps - 1 at the last and after).
    internal double StepAt(DateTime utc) => Math.Max(0, Math.Min(Steps - 1, (utc - Start).TotalMinutes / StepMinutes));

    // Where a mission that starts at `missionStart` begins in the data, as
    // the time to add to the mission clock. A data set that covers the
    // mission's own clock plays hour for hour (exact). Otherwise (a 2028
    // scenario with this week's weather) it plays from its first time with
    // the mission start's time of day, so night and day still match; a set
    // too short to hold that time of day plays from its first step.
    internal TimeSpan Anchor(DateTime missionStart, out bool exact)
    {
        var start = DateTime.SpecifyKind(missionStart, DateTimeKind.Utc);
        exact = start >= Start && start <= End;
        if (exact) return TimeSpan.Zero;
        double minutes = (start.TimeOfDay - Start.TimeOfDay).TotalMinutes % 1440;
        if (minutes < 0) minutes += 1440;
        var first = Start.AddMinutes(minutes);
        if (first > End) first = Start;
        return first - start;
    }

    private static readonly int[] CloudSteps = { 10, 25, 40, 50, 65, 80, 90, 100 };

    // The game's cover name for a total cover in percent (the fetch tool's steps).
    internal static string CloudName(double pct)
    {
        if (double.IsNaN(pct)) return null;
        for (int i = 0; i < CloudSteps.Length; i++)
            if (pct <= CloudSteps[i]) return LocalWeatherPolicy.CloudCovers[i];
        return LocalWeatherPolicy.CloudCovers[CloudSteps.Length - 1];
    }

    // The weather at a place and a step position (StepAt). Reads only the
    // arrays: safe from any thread once the grid is filled.
    internal GridSample Sample(double lat, double lon, double stepPos)
    {
        double r = (lat - Lat0) / DLat, c = East(lon) / DLon;
        if (r < 0) r = 0; else if (r > Rows - 1) r = Rows - 1;
        if (c < 0) c = 0; else if (c > Cols - 1) c = Cols - 1;
        if (!(stepPos > 0)) stepPos = 0; else if (stepPos > Steps - 1) stepPos = Steps - 1;
        int r0 = (int)r, c0 = (int)c, s0 = (int)stepPos;
        if (r0 > Rows - 2) r0 = Math.Max(0, Rows - 2);
        if (c0 > Cols - 2) c0 = Math.Max(0, Cols - 2);
        if (s0 > Steps - 2) s0 = Math.Max(0, Steps - 2);
        double fr = r - r0, fc = c - c0, fs = stepPos - s0;
        int r1 = Math.Min(r0 + 1, Rows - 1), c1 = Math.Min(c0 + 1, Cols - 1), s1 = Math.Min(s0 + 1, Steps - 1);
        int layer = Rows * Cols;
        int a = s0 * layer + r0 * Cols + c0, b = s0 * layer + r0 * Cols + c1, d = s0 * layer + r1 * Cols + c0, e = s0 * layer + r1 * Cols + c1;
        int up = (s1 - s0) * layer;
        double wa = (1 - fr) * (1 - fc), wb = (1 - fr) * fc, wd = fr * (1 - fc), we = fr * fc;

        double V(float[] f)
        {
            double x = f[a] * wa + f[b] * wb + f[d] * wd + f[e] * we;
            if (fs <= 0) return x;
            double y = f[a + up] * wa + f[b + up] * wb + f[d + up] * wd + f[e + up] * we;
            return x + (y - x) * fs;
        }

        double east = V(WindE), north = V(WindN);
        double knots = Math.Sqrt(east * east + north * north);
        double from = knots < 1e-6 ? 0 : Math.Atan2(east, north) * 180 / Math.PI;
        if (from < 0) from += 360;
        double rain = V(Rain), snow = V(Snow);
        bool snowing = snow >= 0.5, raining = !snowing && rain >= RainMmH;
        double vis = Vis == null ? double.NaN : V(Vis);
        double cloud = Cloud == null ? double.NaN : V(Cloud);
        var s = new GridSample
        {
            RainMmH = raining ? rain : 0, WindKt = knots, WindFromDeg = from,
            GustKt = Gust == null ? double.NaN : V(Gust), WaveM = Wave == null ? double.NaN : V(Wave), VisKm = vis, CloudPct = cloud,
        };
        s.Weather = new ViewWeather
        {
            SeaState = Math.Max(0, Math.Min(12, (int)Math.Round(V(Sea), MidpointRounding.AwayFromZero))),
            Wind = LocalWeatherPolicy.WindPoints[(int)Math.Round(from / 45) % 8],
            Rain = raining, Snow = snowing, Lightning = V(Thunder) >= 0.5, Fog = !double.IsNaN(vis) && vis < FogKm,
            Clouds = CloudName(cloud),
        };
        return s;
    }

    // ---- reading a file ---------------------------------------------------------

    // null and an error on any problem; never throws. headerOnly: the arrays
    // are checked for their place in the file but not read (choosing a file).
    internal static WeatherGrid Parse(string text, bool headerOnly, out string error)
    {
        error = null;
        try
        {
            var reader = new Reader(text ?? "");
            var g = reader.Document(headerOnly);
            if (!headerOnly) g.Check();
            return g;
        }
        catch (Exception e)
        {
            error = e.Message;
            return null;
        }
    }

    private void Check()
    {
        int n = Count;
        void Need(float[] f, string name, double lo, double hi, bool required)
        {
            if (f == null) { if (required) throw new FormatException("fields." + name + " missing"); return; }
            if (f.Length != n) throw new FormatException("fields." + name + " holds " + f.Length + " values, the grid needs " + n + " (steps x rows x cols)");
            // An optional field may hold null where its source has no value
            // (waves over land): the weather read there has none either.
            for (int i = 0; i < n; i++)
                if (!(f[i] >= lo && f[i] <= hi) && (required || !float.IsNaN(f[i]))) throw new FormatException("fields." + name + " value " + (i + 1) + " must be a number from " + lo + " to " + hi);
        }
        Need(Sea, "sea_state", 0, 12, true);
        Need(Rain, "rain_mmh", 0, 500, true);     // made of zeros when the file leaves it out
        Need(Snow, "snow", 0, 1, true);
        Need(Thunder, "thunder", 0, 1, true);
        Need(Vis, "vis_km", 0, 200, false);
        Need(Cloud, "cloud_pct", 0, 100, false);
        Need(Wave, "wave_m", 0, 30, false);
        Need(Gust, "gust_kt", 0, 300, false);
    }

    // The top-level object is walked here so the long number arrays go
    // straight into float arrays (StormSidecar's general reader would box
    // every number); everything else is read by that strict reader.
    private sealed class Reader
    {
        private readonly string s;
        private int i;
        internal Reader(string text) { s = text; if (s.Length > 0 && s[0] == '\uFEFF') i = 1; }

        private void Space() { while (i < s.Length && (s[i] == ' ' || s[i] == '\n' || s[i] == '\r' || s[i] == '\t')) i++; }
        private void Expect(char c) { Space(); if (i >= s.Length || s[i] != c) throw new FormatException("'" + c + "' expected at character " + (i + 1)); i++; }
        private bool Peek(char c) { Space(); return i < s.Length && s[i] == c; }

        private string Key()
        {
            Space();
            int start = i;
            SkipString();
            return (string)StormSidecar.ParseJson(s.Substring(start, i - start));
        }

        private void SkipString()
        {
            if (i >= s.Length || s[i] != '"') throw new FormatException("text expected at character " + (i + 1));
            for (i++; i < s.Length; i++)
            {
                if (s[i] == '\\') { i++; continue; }
                if (s[i] == '"') { i++; return; }
            }
            throw new FormatException("text does not end");
        }

        // Any value, unread.
        private void Skip()
        {
            Space();
            int depth = 0;
            do
            {
                if (i >= s.Length) throw new FormatException("the file ends early");
                char c = s[i];
                if (c == '"') { SkipString(); continue; }
                if (c == '{' || c == '[') depth++;
                else if (c == '}' || c == ']') { if (--depth < 0) throw new FormatException("unexpected '" + c + "' at character " + (i + 1)); }
                else if (depth == 0)
                {
                    // A bare number, true, false or null: up to the next comma or bracket.
                    while (i < s.Length && s[i] != ',' && s[i] != '}' && s[i] != ']') i++;
                    return;
                }
                i++;
            } while (depth > 0);
        }

        // A JSON array of numbers (null: not a number).
        private float[] Numbers(int expected)
        {
            Expect('[');
            var list = new float[expected];
            int n = 0;
            if (Peek(']')) { i++; return new float[0]; }
            while (true)
            {
                Space();
                float v = Number();
                if (n < expected) list[n] = v;
                n++;
                Space();
                if (i < s.Length && s[i] == ',') { i++; continue; }
                Expect(']');
                break;
            }
            if (n != expected) return new float[n];   // Check reports the count
            return list;
        }

        private float Number()
        {
            if (i + 3 < s.Length && s[i] == 'n' && s[i + 1] == 'u' && s[i + 2] == 'l' && s[i + 3] == 'l') { i += 4; return float.NaN; }
            int start = i;
            bool neg = false;
            if (i < s.Length && s[i] == '-') { neg = true; i++; }
            double v = 0;
            int digits = 0;
            while (i < s.Length && s[i] >= '0' && s[i] <= '9') { v = v * 10 + (s[i] - '0'); i++; digits++; }
            if (i < s.Length && s[i] == '.')
            {
                i++;
                double scale = 0.1;
                while (i < s.Length && s[i] >= '0' && s[i] <= '9') { v += (s[i] - '0') * scale; scale *= 0.1; i++; digits++; }
            }
            if (digits == 0) throw new FormatException("a number expected at character " + (start + 1));
            if (i < s.Length && (s[i] == 'e' || s[i] == 'E'))
            {
                // Rare: let the framework read it.
                while (i < s.Length && s[i] != ',' && s[i] != ']' && s[i] != ' ' && s[i] != '\n' && s[i] != '\r' && s[i] != '\t') i++;
                return float.Parse(s.Substring(start, i - start), NumberStyles.Float, CultureInfo.InvariantCulture);
            }
            return (float)(neg ? -v : v);
        }

        internal WeatherGrid Document(bool headerOnly)
        {
            // Pass 1: the header (everything but "fields"), through the strict reader.
            var header = new StringBuilder("{");
            int fieldsAt = -1;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            Expect('{');
            if (!Peek('}'))
                while (true)
                {
                    string key = Key();
                    if (!seen.Add(key)) throw new FormatException("\"" + key + "\" twice");
                    Expect(':');
                    Space();
                    int start = i;
                    if (key == "fields") { fieldsAt = i; Skip(); }
                    else
                    {
                        Skip();
                        if (header.Length > 1) header.Append(',');
                        header.Append('"').Append(key).Append("\":").Append(s, start, i - start);
                    }
                    Space();
                    if (i < s.Length && s[i] == ',') { i++; continue; }
                    Expect('}');
                    break;
                }
            else i++;
            Space();
            if (i != s.Length) throw new FormatException("text after the document");
            header.Append('}');
            var root = StormSidecar.ParseJson(header.ToString()) as Dictionary<string, object> ?? throw new FormatException("not a JSON object");

            string S(string k, bool required = true)
            {
                if (!root.TryGetValue(k, out var v) || v == null) { if (required) throw new FormatException(k + " missing"); return null; }
                return v as string ?? throw new FormatException(k + " is not text");
            }
            double D(string k, double lo, double hi)
            {
                if (!root.TryGetValue(k, out var v) || !(v is double d) || d < lo || d > hi) throw new FormatException(k + " must be a number from " + lo + " to " + hi);
                return d;
            }
            int I(string k, int lo, int hi)
            {
                double d = D(k, lo, hi);
                if (d != Math.Floor(d)) throw new FormatException(k + " must be a whole number");
                return (int)d;
            }
            if (S("format") != Format) throw new FormatException("format is not " + Format);
            var g = new WeatherGrid
            {
                Kind = S("kind"), Source = S("source"), Licence = S("licence"), Name = S("name", false) ?? "",
                Lat0 = D("lat0", -90, 90), Lon0 = D("lon0", -180, 180), DLat = D("dlat", 0.01, 10), DLon = D("dlon", 0.01, 10),
                Rows = I("rows", 2, MaxSide), Cols = I("cols", 2, MaxSide), Steps = I("steps", 1, MaxSteps), StepMinutes = D("step_minutes", 5, 1440),
                Start = Utc(S("start_utc"), "start_utc"),
            };
            if (Array.IndexOf(Kinds, g.Kind) < 0) throw new FormatException("kind must be one of " + string.Join(", ", Kinds));
            if (string.IsNullOrWhiteSpace(g.Source)) throw new FormatException("source must say where the data came from");
            string retrieved = S("retrieved_utc", false);
            if (retrieved != null) g.Retrieved = Utc(retrieved, "retrieved_utc");
            if (g.LatMax > 90 + 1e-9) throw new FormatException("the rows run past 90 north");
            if (g.LonSpan > 360) throw new FormatException("the columns run more than once round the globe");
            if ((long)g.Rows * g.Cols * g.Steps > MaxValues) throw new FormatException("steps x rows x cols is " + ((long)g.Rows * g.Cols * g.Steps) + ", more than " + MaxValues + " (use a coarser lattice, fewer steps or a smaller area)");
            if (fieldsAt < 0) throw new FormatException("fields missing");
            if (headerOnly) return g;

            // Pass 2: the arrays.
            i = fieldsAt;
            int n = g.Count;
            float[] knots = null, fromDeg = null;
            var names = new HashSet<string>(StringComparer.Ordinal);
            Expect('{');
            if (!Peek('}'))
                while (true)
                {
                    string key = Key();
                    if (!names.Add(key)) throw new FormatException("fields." + key + " twice");
                    Expect(':');
                    switch (key)
                    {
                        case "sea_state": g.Sea = Numbers(n); break;
                        case "wind_kt": knots = Numbers(n); break;
                        case "wind_from_deg": fromDeg = Numbers(n); break;
                        case "rain_mmh": g.Rain = Numbers(n); break;
                        case "snow": g.Snow = Numbers(n); break;
                        case "thunder": g.Thunder = Numbers(n); break;
                        case "vis_km": g.Vis = Numbers(n); break;
                        case "cloud_pct": g.Cloud = Numbers(n); break;
                        case "wave_m": g.Wave = Numbers(n); break;
                        case "gust_kt": g.Gust = Numbers(n); break;
                        default: Skip(); break;   // a later format's extra field
                    }
                    Space();
                    if (i < s.Length && s[i] == ',') { i++; continue; }
                    Expect('}');
                    break;
                }
            if (knots == null) throw new FormatException("fields.wind_kt missing");
            if (fromDeg == null) throw new FormatException("fields.wind_from_deg missing");
            if (knots.Length != n || fromDeg.Length != n) throw new FormatException("fields.wind_kt and wind_from_deg must hold " + n + " values each (steps x rows x cols)");
            g.WindE = new float[n]; g.WindN = new float[n];
            for (int k = 0; k < n; k++)
            {
                if (!(knots[k] >= 0 && knots[k] <= 250)) throw new FormatException("fields.wind_kt value " + (k + 1) + " must be a number from 0 to 250");
                if (!(fromDeg[k] >= 0 && fromDeg[k] <= 360)) throw new FormatException("fields.wind_from_deg value " + (k + 1) + " must be a number from 0 to 360");
                g.SetWind(k, knots[k], fromDeg[k]);
            }
            // A dry, snowless, thunderless grid may leave those out.
            g.Rain ??= new float[n]; g.Snow ??= new float[n]; g.Thunder ??= new float[n];
            return g;
        }

        private static DateTime Utc(string text, string what)
        {
            if (!DateTime.TryParseExact(text, "yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var t))
                throw new FormatException(what + " must read like 2026-12-18T06:00:00Z");
            return DateTime.SpecifyKind(t, DateTimeKind.Utc);
        }
    }

    // The file whose lattice holds the point deepest inside it (the most
    // data around the mission), the newest among equals; null when none covers it.
    internal static WeatherGrid Choose(IEnumerable<WeatherGrid> headers, double lat, double lon)
    {
        WeatherGrid best = null;
        double bestInside = double.NegativeInfinity;
        foreach (var g in headers)
        {
            if (g == null || !g.Covers(lat, lon)) continue;
            double inside = g.Inside(lat, lon);
            if (best == null || inside > bestInside + 1e-9 || (Math.Abs(inside - bestInside) <= 1e-9 && g.Retrieved > best.Retrieved)) { best = g; bestInside = inside; }
        }
        return best;
    }
}

// A grid as a mission weather field's backdrop: the field's frame (nm east
// and north of the map centre, seconds on its clock) onto the lattice.
internal sealed class GridBackdrop
{
    internal readonly WeatherGrid Grid;
    internal readonly double CentreLat, CentreLon;
    // The lattice step at field time 0, and steps per second (0: one fixed step).
    internal readonly double StepAtZero, StepsPerSecond;
    private readonly double cosLat;

    internal GridBackdrop(WeatherGrid grid, double centreLat, double centreLon, double stepAtZero, double stepsPerSecond)
    {
        Grid = grid; CentreLat = centreLat; CentreLon = centreLon; StepAtZero = stepAtZero; StepsPerSecond = stepsPerSecond;
        cosLat = Math.Max(0.05, Math.Cos(centreLat * Math.PI / 180));
    }

    // A mission that starts at `missionStart` (UTC) on its own clock.
    internal static GridBackdrop ForMission(WeatherGrid grid, double centreLat, double centreLon, DateTime missionStart, out bool exact)
    {
        var shift = grid.Anchor(missionStart, out exact);
        double at = (DateTime.SpecifyKind(missionStart, DateTimeKind.Utc) + shift - grid.Start).TotalMinutes / grid.StepMinutes;
        return new GridBackdrop(grid, centreLat, centreLon, at, 1.0 / (grid.StepMinutes * 60));
    }

    internal void Geo(double eastNm, double northNm, out double lat, out double lon)
    {
        lat = CentreLat + northNm / 60;
        lon = CentreLon + eastNm / (60 * cosLat);
    }

    internal double Step(double t) => StepAtZero + StepsPerSecond * t;

    // The hours of data left after field time t (0 once the last step is reached).
    internal double HoursLeft(double t) => Math.Max(0, (Grid.Steps - 1 - Step(t)) * Grid.StepMinutes / 60);

    internal GridSample At(double eastNm, double northNm, double t)
    {
        Geo(eastNm, northNm, out double lat, out double lon);
        return Grid.Sample(lat, lon, Step(t));
    }
}

// The lattice Dynamic Campaign Mod's weather is sampled onto around a battle
// (BattleZones.cs binds the game and DCM): RadiusNm each way from the map
// centre, a point every SpacingNm.
internal static class BattleLattice
{
    internal const double RadiusNm = 150, SpacingNm = 6;
    internal const int Side = 51;   // 2 x 150 / 6 + 1

    // An empty lattice around a battle centre: a point every 6 nm, rows
    // south to north and columns west to east (pure: the tests make one).
    internal static WeatherGrid Make(double lat, double lon, DateTime at)
    {
        double dLat = SpacingNm / 60, dLon = Math.Min(2.0, dLat / Math.Max(0.05, Math.Cos(lat * Math.PI / 180)));
        int half = Side / 2;
        double lat0 = Math.Max(-89.5, Math.Min(89.5 - dLat * (Side - 1), lat - half * dLat));
        double lon0 = lon - half * dLon;
        lon0 = ((lon0 + 180) % 360 + 360) % 360 - 180;
        var g = WeatherGrid.Make("model", "Dynamic Campaign Mod weather model", lat0, lon0, dLat, dLon, Side, Side, at, LocalWeatherPolicy.SampleMinutes, 1);
        g.Vis = new float[g.Count];
        return g;
    }

    // One lattice point from the weather DCM gives there (pure).
    internal static void Put(WeatherGrid g, int i, ViewWeather w)
    {
        g.Sea[i] = w.SeaState;
        int point = Array.IndexOf(LocalWeatherPolicy.WindPoints, w.Wind);
        g.SetWind(i, MetocState.GameKnots[Math.Max(0, Math.Min(12, w.SeaState))], point < 0 ? 0 : MissionWeatherField.WindDegrees[point]);
        // The rain rates the mission field gives rain it has no figure for.
        g.Rain[i] = w.Rain && !w.Snow ? (w.Lightning ? 12 : 3) : 0;
        g.Snow[i] = w.Snow ? 1 : 0;
        g.Thunder[i] = w.Lightning ? 1 : 0;
        g.Vis[i] = w.Fog ? 0.3f : 30f;
    }
}
