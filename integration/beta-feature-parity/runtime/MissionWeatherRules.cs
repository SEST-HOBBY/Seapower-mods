using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Sest.RuntimeFixes;

// Moving, zoned weather for missions that are not Dynamic Campaign Mod
// battles (MNO's own campaigns, the game's and other mods' missions), the
// pure part: no game, Unity or DCM types, so tests/MissionWeatherTests.cs
// runs all of it. MissionWeather.cs binds the game.
//
// The game holds one weather for the whole map. A mission's own [Environment]
// is the weather at its map centre at the start (the baseline); its timed
// Set Weather triggers change it for the whole map at a minute. Here:
//
// FRONTS. Each timed change becomes a front: a straight line across the map
// that crosses the map centre exactly at the trigger's time (so the
// mission's own words, a BUREAU line about the squall reaching the lane,
// still come when the weather does) and moves on with the mission's steering
// flow. Ahead of it the weather is as before, behind it the change holds.
// Two changes that set a channel and set it back (rain on, rain off) make a
// band that sweeps across: a squall line, a rain band. The steering flow
// carries weather from upwind (the baseline wind's direction, turned by up
// to 20 degrees for each play) at 12 to 28 kn (0.8 of the baseline sea
// state's wind, varied by up to 15 % for each play), the same for every
// front, so a band keeps its width.
//
// SHOWERS AND FOG BANKS. Round cells that drift with the same flow: showers
// (6 to 18 nm across, 40 to 120 minutes from first rain to last, growing
// and dying), some with thunder (thunder and one sea state more in their
// core), and fog banks where the climate has fog and the wind is light. How
// much of the map they cover comes from the weather on the day: the share of
// rain, thunder and fog that Dynamic Campaign Mod's weather model (GCO's,
// with MNO's world climate) gives around the map centre for this play's
// seed (MissionWeatherRegime), scaled by the mission's own cloud cover
// (none under a clear sky, all under overcast). No cell covers the map
// centre at the start, so the mission opens with the weather it was written
// with; a mission that starts in rain gets thunder cells only.
//
// Everything follows from the seed: the same seed gives the same weather at
// every point and time (a save keeps the seed), a new play draws a new one.
// The weather a view samples (MissionWeather.cs) reaches the game's one
// weather through the same hysteresis as Dynamic Campaign Mod battles
// (LocalWeatherHysteresis); clouds stay the mission's own (a trigger's Set
// Clouds still changes the sky for the whole map at its minute).

// The day's weather around the map centre, as shares of samples.
internal struct MissionWeatherRegime
{
    internal double Rain, Thunder, Fog;  // 0..1 of the area and hours sampled
    internal string Source;               // "Dynamic Campaign Mod weather (GCO world climate)", null when none
    internal static MissionWeatherRegime None => new MissionWeatherRegime { Source = null };
    internal bool Known => Source != null;
}

internal sealed class MissionWeatherSpec
{
    internal double CentreLat, CentreLon;
    internal ViewWeather Baseline;                 // the mission's [Environment]
    internal readonly List<ScriptedWeather> Changes = new List<ScriptedWeather>();  // timed, from mission start
    internal MissionWeatherRegime Regime = MissionWeatherRegime.None;
    internal int Seed;
    internal double RadiusNm = MissionWeatherField.DefaultRadiusNm;
    // Kept by a save (MissionWeatherSave), so a reload rebuilds the same
    // field whatever the weather is by then; NaN: derived as above.
    internal double TowardDeg = double.NaN, SpeedKn = double.NaN, ShowerCover = double.NaN, ThunderShare = double.NaN, FogCover = double.NaN;
}

internal struct MissionFront
{
    internal ScriptedWeather Change;   // what it sets (Clouds ignored)
    internal double AtSeconds;         // when it crosses the map centre
}

internal enum MissionCellKind { Shower, Thunder, Fog }

internal struct MissionCell
{
    internal MissionCellKind Kind;
    internal double BornSeconds, LifeSeconds;  // mission time
    internal double EastNm, NorthNm;           // centre at birth, from the map centre
    internal double RadiusNm;                  // at maturity
    internal double SpeedFactor;               // of the steering speed (fog banks drift slower)

    // The radius at a time (0 outside its life): grows over the first
    // quarter, mature, then shrinks over the last quarter.
    internal double RadiusAt(double t)
    {
        double a = (t - BornSeconds) / LifeSeconds;
        if (a <= 0 || a >= 1) return 0;
        double g = a < 0.25 ? a / 0.25 : a > 0.75 ? (1 - a) / 0.25 : 1;
        return RadiusNm * Math.Sqrt(g);
    }
}

internal sealed class MissionWeatherField
{
    internal const double DefaultRadiusNm = 90;
    internal const double MinSpeedKn = 12, MaxSpeedKn = 28;
    // Cells are made for this window of mission time (hours), and again past it.
    internal const double CellWindowHours = 6;

    internal readonly MissionWeatherSpec Spec;
    internal readonly double TowardDeg;   // where the flow carries weather to (0 = north)
    internal readonly double SpeedKn;
    internal readonly List<MissionFront> Fronts = new List<MissionFront>();
    internal readonly List<MissionCell> Cells = new List<MissionCell>();
    internal readonly double ShowerCover, ThunderShare, FogCover;
    private readonly double ux, uy;       // unit vector of the flow (east, north)
    private int cellWindows;              // windows of cells made so far

    internal static readonly double[] WindDegrees = { 0, 45, 90, 135, 180, 225, 270, 315 };

    internal MissionWeatherField(MissionWeatherSpec spec)
    {
        Spec = spec;
        var rng = new Rng((ulong)(uint)spec.Seed ^ 0x9E3779B97F4A7C15UL);
        int from = Array.IndexOf(LocalWeatherPolicy.WindPoints, spec.Baseline.Wind);
        double fromDeg = from < 0 ? 270 : WindDegrees[from];
        TowardDeg = Norm(fromDeg + 180 + rng.Range(-20, 20));
        double knots = MetocState.GameKnots[Math.Max(0, Math.Min(12, spec.Baseline.SeaState))];
        SpeedKn = Math.Max(MinSpeedKn, Math.Min(MaxSpeedKn, 0.8 * knots)) * rng.Range(0.85, 1.15);
        if (!double.IsNaN(spec.TowardDeg)) TowardDeg = Norm(spec.TowardDeg);
        if (!double.IsNaN(spec.SpeedKn)) SpeedKn = Math.Max(1, spec.SpeedKn);
        ux = Math.Sin(TowardDeg * Math.PI / 180);
        uy = Math.Cos(TowardDeg * Math.PI / 180);
        foreach (var c in spec.Changes.Where(c => c != null && c.Any).OrderBy(c => c.AtSeconds))
            if (Touches(c)) Fronts.Add(new MissionFront { Change = c, AtSeconds = c.AtSeconds });

        // Cover from the day's regime, scaled by the mission's cloud.
        double cloud = CloudFactor(spec.Baseline.Clouds);
        var r = spec.Regime;
        double rain = r.Known ? r.Rain : 0, thunder = r.Known ? r.Thunder : 0, fog = r.Known ? r.Fog : 0;
        bool wet = spec.Baseline.Rain || spec.Baseline.Snow;
        ThunderShare = rain > 1e-6 ? Math.Min(1, thunder / rain) : 0;
        ShowerCover = Math.Min(0.45, rain * cloud);
        if (wet) ShowerCover = Math.Min(0.45, thunder * cloud);   // only thunder cells in a wet mission
        if (wet) ThunderShare = ShowerCover > 0 ? 1 : 0;
        // DCM's own rule: fog fades out from 12 to 24 kn of wind.
        double calm = knots <= 12 ? 1 : knots >= 24 ? 0 : (24 - knots) / 12;
        FogCover = wet ? 0 : Math.Min(0.3, fog * calm);
        if (!double.IsNaN(spec.ShowerCover)) ShowerCover = Clamp01(spec.ShowerCover);
        if (!double.IsNaN(spec.ThunderShare)) ThunderShare = Clamp01(spec.ThunderShare);
        if (!double.IsNaN(spec.FogCover)) FogCover = Clamp01(spec.FogCover);
        MakeCells(0);
    }

    // A front only for a change that sets a channel the view manages.
    private static bool Touches(ScriptedWeather c) => c.SeaState.HasValue || c.Wind != null || c.Rain.HasValue || c.Thunder.HasValue || c.Snow.HasValue || c.Fog.HasValue;

    internal static double CloudFactor(string clouds)
    {
        int i = LocalWeatherPolicy.CloudIndex(clouds);
        // Clear, Scattered, Scattered_1, Scattered_2, Broken, Broken_2, Broken_3, Overcast
        double[] f = { 0, 0.15, 0.25, 0.4, 0.6, 0.7, 0.85, 1 };
        return i < 0 ? 0.5 : f[i];
    }

    internal static double Norm(double deg) => ((deg % 360) + 360) % 360;
    private static double Clamp01(double v) => Math.Max(0, Math.Min(1, v));

    // Cells for window w (mission time [w*6 h - 2 h, (w+1)*6 h]); window 0 also
    // makes the cells already alive at the start, none over the centre then.
    private void MakeCells(int upTo)
    {
        while (cellWindows <= upTo) MakeWindow(cellWindows);
    }

    private void MakeWindow(int w)
    {
        var rng = new Rng(((ulong)(uint)Spec.Seed << 16) ^ (ulong)(w + 1) * 0xD1B54A32D192ED03UL);
        double t0 = w * CellWindowHours * 3600 - (w == 0 ? 2 * 3600 : 0), t1 = (w + 1) * CellWindowHours * 3600;
        double R = Spec.RadiusNm;
        // The cells drift: sow them over the area plus the distance the flow
        // covers in a cell's life, upwind.
        double reach = R + SpeedKn * 2;
        double area = Math.PI * reach * reach, span = (t1 - t0) / 60;  // nm2, minutes
        void Sow(MissionCellKind kind, double cover, double rMin, double rMax, double lifeMin, double lifeMax, double speed)
        {
            if (cover <= 1e-6) return;
            double meanArea = 0.75 * Math.PI * ((rMin + rMax) / 2) * ((rMin + rMax) / 2), meanLife = (lifeMin + lifeMax) / 2;
            int n = (int)Math.Round(cover * area * span / (meanArea * meanLife));
            n = Math.Min(n, 4000);
            for (int i = 0; i < n; i++)
            {
                double a = rng.Range(0, 2 * Math.PI), d = reach * Math.Sqrt(rng.Next());
                var c = new MissionCell
                {
                    Kind = kind,
                    BornSeconds = rng.Range(t0, t1),
                    LifeSeconds = rng.Range(lifeMin, lifeMax) * 60,
                    EastNm = d * Math.Sin(a) - ux * SpeedKn * lifeMax / 120,
                    NorthNm = d * Math.Cos(a) - uy * SpeedKn * lifeMax / 120,
                    RadiusNm = rng.Range(rMin, rMax),
                    SpeedFactor = speed,
                };
                if (kind == MissionCellKind.Shower && rng.Next() < ThunderShare) c.Kind = MissionCellKind.Thunder;
                if (w == 0 && Covers(c, 0, 0, 0, out _)) continue;   // the mission opens as written
                Cells.Add(c);
            }
        }
        Sow(MissionCellKind.Shower, ShowerCover, 3, 9, 40, 120, 1);
        Sow(MissionCellKind.Fog, FogCover, 5, 15, 180, 480, 0.3);
        cellWindows = w + 1;
    }

    // Where a cell's centre is at t, from the map centre.
    internal void CellAt(MissionCell c, double t, out double east, out double north)
    {
        double nm = SpeedKn * c.SpeedFactor * (t - c.BornSeconds) / 3600;
        east = c.EastNm + ux * nm;
        north = c.NorthNm + uy * nm;
    }

    // Whether a cell covers a point at t; depth is 0 at its edge, 1 at its centre.
    internal bool Covers(MissionCell c, double eastNm, double northNm, double t, out double depth)
    {
        depth = 0;
        double r = c.RadiusAt(t);
        if (r <= 0) return false;
        CellAt(c, t, out double e, out double n);
        double d = Math.Sqrt((eastNm - e) * (eastNm - e) + (northNm - n) * (northNm - n));
        if (d >= r) return false;
        depth = 1 - d / r;
        return true;
    }

    // How far along the flow a point lies, nm (positive downwind of the centre).
    internal double Along(double eastNm, double northNm) => eastNm * ux + northNm * uy;

    // When a front crosses a point (mission seconds).
    internal double ArrivalSeconds(MissionFront f, double eastNm, double northNm) => f.AtSeconds + Along(eastNm, northNm) / SpeedKn * 3600;

    // Where a front is at t: its distance along the flow from the map centre, nm.
    internal double FrontAlongNm(MissionFront f, double t) => SpeedKn * (t - f.AtSeconds) / 3600;

    // The weather at a point (nm from the map centre) and mission time, on
    // the given baseline (the mission's own weather as it stands: a trigger
    // that is not timed may have changed it). Clouds pass through.
    internal ViewWeather At(double eastNm, double northNm, double t, ViewWeather baseline, out string why)
    {
        MakeCells((int)Math.Floor(Math.Max(0, t) / 3600 / CellWindowHours));
        var s = baseline;
        var parts = new List<string>();
        double along = Along(eastNm, northNm);
        foreach (var f in Fronts)
        {
            if (along > FrontAlongNm(f, t) + 1e-9) continue;   // not reached here yet
            s = Apply(f.Change, s);
            parts.Add("behind " + (f.Change.Name ?? "front"));
        }
        bool showered = false, thunder = false, fogged = false;
        foreach (var c in Cells)
        {
            if (!Covers(c, eastNm, northNm, t, out double depth)) continue;
            if (c.Kind == MissionCellKind.Fog) fogged = true;
            else
            {
                showered = true;
                if (c.Kind == MissionCellKind.Thunder && depth >= 0.4) thunder = true;
            }
        }
        if (showered)
        {
            if (Spec.Baseline.Snow || s.Snow) s.Snow = true; else s.Rain = true;
            s.Fog = false;
            parts.Add(thunder ? "in a thunderstorm cell" : "in a shower");
        }
        if (thunder)
        {
            s.Lightning = true;
            s.SeaState = Math.Min(Math.Max(s.SeaState, baseline.SeaState) + 1, 8);
        }
        if (fogged && !s.Rain && !s.Snow) { s.Fog = true; parts.Add("in a fog bank"); }
        why = parts.Count == 0 ? "ahead of every front, no cell" : string.Join(", ", parts);
        return s;
    }

    internal static ViewWeather Apply(ScriptedWeather c, ViewWeather s)
    {
        if (c.SeaState.HasValue) s.SeaState = c.SeaState.Value;
        if (c.Wind != null) s.Wind = c.Wind;
        if (c.Rain.HasValue) s.Rain = c.Rain.Value;
        if (c.Thunder.HasValue) s.Lightning = c.Thunder.Value;
        if (c.Snow.HasValue) s.Snow = c.Snow.Value;
        if (c.Fog.HasValue) s.Fog = c.Fog.Value;
        return s;
    }

    // The mission's timed changes as they will reach a point (METOC's
    // timetable for that point): each front's change at its arrival there.
    internal List<ScriptedWeather> ArrivalsAt(double eastNm, double northNm)
    {
        var list = new List<ScriptedWeather>();
        foreach (var f in Fronts)
        {
            var c = f.Change;
            list.Add(new ScriptedWeather
            {
                AtSeconds = ArrivalSeconds(f, eastNm, northNm), Name = c.Name,
                SeaState = c.SeaState, Wind = c.Wind, Rain = c.Rain, Snow = c.Snow, Thunder = c.Thunder, Fog = c.Fog,
            });
        }
        return list;
    }

    // Eight compass words for a heading.
    internal static string Compass(double deg) => LocalWeatherPolicy.WindPoints[(int)Math.Round(Norm(deg) / 45) % 8];

    // The forecaster's outlook for the cells: "" when there are none.
    // "Showers about, moving NW at 18 kt: rain about 1 hour in 4 at any spot, a third with thunder. Fog banks in the light winds."
    internal string Outlook()
    {
        var parts = new List<string>();
        if (ShowerCover > 0.005)
        {
            // The nearest of 1 in 2, 3, 4, 6 or 10.
            string share = ShowerCover >= 0.42 ? "1 hour in 2" : ShowerCover >= 0.29 ? "1 hour in 3" : ShowerCover >= 0.21 ? "1 hour in 4" : ShowerCover >= 0.13 ? "1 hour in 6" : ShowerCover >= 0.06 ? "1 hour in 10" : "now and then";
            string thunder = ThunderShare >= 0.99 ? "thunderstorms" : ThunderShare >= 0.6 ? "most with thunder" : ThunderShare >= 0.3 ? "some with thunder" : ThunderShare >= 0.1 ? "a few with thunder" : null;
            string what = ThunderShare >= 0.99 ? "Thunderstorm cells about" : "Showers about";
            parts.Add(what + ", moving " + Compass(TowardDeg) + " at " + Math.Round(SpeedKn).ToString(CultureInfo.InvariantCulture) + " kt: rain " +
                      (share == "now and then" ? "now and then" : "about " + share) + " at any spot" + (thunder == null || ThunderShare >= 0.99 ? "" : ", " + thunder) + ".");
        }
        if (FogCover > 0.005) parts.Add("Fog banks drifting in the light winds.");
        return string.Join(" ", parts);
    }

    internal string Summary() =>
        "flow toward " + Compass(TowardDeg) + " (" + Math.Round(TowardDeg).ToString(CultureInfo.InvariantCulture) + " deg) at " + SpeedKn.ToString("0.0", CultureInfo.InvariantCulture) + " kn, " +
        Fronts.Count + " front" + (Fronts.Count == 1 ? "" : "s") + ", showers " + (ShowerCover * 100).ToString("0", CultureInfo.InvariantCulture) + " % cover (" +
        (ThunderShare * 100).ToString("0", CultureInfo.InvariantCulture) + " % thunder), fog " + (FogCover * 100).ToString("0", CultureInfo.InvariantCulture) + " %, " +
        Cells.Count + " cells so far, seed " + Spec.Seed.ToString(CultureInfo.InvariantCulture) +
        (Spec.Regime.Known ? ", day's weather from " + Spec.Regime.Source : ", no day's weather (fronts only)");

    // SplitMix64: the same numbers in every runtime.
    internal sealed class Rng
    {
        private ulong s;
        internal Rng(ulong seed) { s = seed; }
        internal ulong NextU()
        {
            ulong z = s += 0x9E3779B97F4A7C15UL;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }
        internal double Next() => (NextU() >> 11) * (1.0 / 9007199254740992.0);
        internal double Range(double a, double b) => a + (b - a) * Next();
    }
}

// The field in a saved game: a section the game itself never reads
// ([SEST_MissionWeather]), written beside the mission's own sections. An
// in-game save restarts the mission clock at the save (the game rebases its
// pending triggers' times and drops the fired ones), so the section keeps
// the field on its original timeline: the seed, the flow, the covers, the
// baseline, every front with its original time (passed ones too), and the
// mission time at the save (Offset); a reload adds Offset to the new clock.
internal static class MissionWeatherSave
{
    internal const string Section = "SEST_MissionWeather";
    internal const int Format = 1;

    private static string N(double v) => v.ToString("R", CultureInfo.InvariantCulture);
    private static string B(bool? v) => v.HasValue ? (v.Value ? "1" : "0") : "";

    internal static string Sets(ScriptedWeather c) =>
        "sea=" + (c.SeaState.HasValue ? c.SeaState.Value.ToString(CultureInfo.InvariantCulture) : "") + ";wind=" + (c.Wind ?? "") + ";rain=" + B(c.Rain) +
        ";thunder=" + B(c.Thunder) + ";snow=" + B(c.Snow) + ";fog=" + B(c.Fog);

    internal static List<KeyValuePair<string, string>> Write(MissionWeatherField f, double offsetSeconds)
    {
        var s = f.Spec;
        var b = s.Baseline;
        var kv = new List<KeyValuePair<string, string>>();
        void Add(string k, string v) => kv.Add(new KeyValuePair<string, string>(k, v));
        Add("Format", Format.ToString(CultureInfo.InvariantCulture));
        Add("Seed", s.Seed.ToString(CultureInfo.InvariantCulture));
        Add("Offset", N(offsetSeconds));
        Add("CentreLat", N(s.CentreLat));
        Add("CentreLon", N(s.CentreLon));
        Add("RadiusNm", N(s.RadiusNm));
        Add("TowardDeg", N(f.TowardDeg));
        Add("SpeedKn", N(f.SpeedKn));
        Add("ShowerCover", N(f.ShowerCover));
        Add("ThunderShare", N(f.ThunderShare));
        Add("FogCover", N(f.FogCover));
        Add("Baseline", "sea=" + b.SeaState.ToString(CultureInfo.InvariantCulture) + ";wind=" + (b.Wind ?? "") + ";rain=" + B(b.Rain) + ";thunder=" + B(b.Lightning) +
                        ";snow=" + B(b.Snow) + ";fog=" + B(b.Fog) + ";clouds=" + (b.Clouds ?? ""));
        Add("Regime", s.Regime.Known ? N(s.Regime.Rain) + "|" + N(s.Regime.Thunder) + "|" + N(s.Regime.Fog) + "|" + s.Regime.Source.Replace("|", "/") : "");
        Add("Fronts", f.Fronts.Count.ToString(CultureInfo.InvariantCulture));
        for (int i = 0; i < f.Fronts.Count; i++)
            Add("Front" + (i + 1).ToString(CultureInfo.InvariantCulture), (f.Fronts[i].Change.Name ?? "").Replace("|", "/") + "|" + N(f.Fronts[i].AtSeconds) + "|" + Sets(f.Fronts[i].Change));
        return kv;
    }

    private static Dictionary<string, string> Fields(string text)
    {
        var d = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var part in (text ?? "").Split(';'))
        {
            int i = part.IndexOf('=');
            if (i > 0) d[part.Substring(0, i).Trim()] = part.Substring(i + 1).Trim();
        }
        return d;
    }

    private static bool? Flag(Dictionary<string, string> d, string k) =>
        d.TryGetValue(k, out var v) && v.Length > 0 ? v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase) : (bool?)null;

    private static double D(string v) => double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var x) ? x : double.NaN;

    // The spec a save holds, or null (error says why: no section, another
    // format, a value that does not read).
    internal static MissionWeatherSpec Read(Func<string, string> value, out double offsetSeconds, out string error)
    {
        offsetSeconds = 0; error = null;
        string format = value("Format");
        if (string.IsNullOrEmpty(format)) { error = "no " + Section + " section"; return null; }
        if (format != Format.ToString(CultureInfo.InvariantCulture)) { error = Section + " format " + format + " (this runtime reads " + Format + ")"; return null; }
        if (!int.TryParse(value("Seed"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int seed)) { error = "Seed does not read"; return null; }
        var spec = new MissionWeatherSpec { Seed = seed };
        offsetSeconds = D(value("Offset"));
        spec.CentreLat = D(value("CentreLat")); spec.CentreLon = D(value("CentreLon"));
        spec.TowardDeg = D(value("TowardDeg")); spec.SpeedKn = D(value("SpeedKn"));
        spec.ShowerCover = D(value("ShowerCover")); spec.ThunderShare = D(value("ThunderShare")); spec.FogCover = D(value("FogCover"));
        double radius = D(value("RadiusNm"));
        if (!double.IsNaN(radius) && radius > 0) spec.RadiusNm = radius;
        if (double.IsNaN(offsetSeconds) || double.IsNaN(spec.CentreLat) || double.IsNaN(spec.CentreLon) || double.IsNaN(spec.TowardDeg) || double.IsNaN(spec.SpeedKn))
        { error = "Offset, CentreLat, CentreLon, TowardDeg or SpeedKn does not read"; return null; }
        var b = Fields(value("Baseline"));
        if (!b.TryGetValue("sea", out var sea) || !int.TryParse(sea, NumberStyles.Integer, CultureInfo.InvariantCulture, out int ss) ||
            !b.TryGetValue("wind", out var wind) || Array.IndexOf(LocalWeatherPolicy.WindPoints, wind) < 0) { error = "Baseline does not read"; return null; }
        spec.Baseline = new ViewWeather
        {
            SeaState = ss, Wind = wind, Rain = Flag(b, "rain") ?? false, Lightning = Flag(b, "thunder") ?? false, Snow = Flag(b, "snow") ?? false, Fog = Flag(b, "fog") ?? false,
            Clouds = b.TryGetValue("clouds", out var cl) && cl.Length > 0 ? cl : null,
        };
        string regime = value("Regime");
        if (!string.IsNullOrEmpty(regime))
        {
            var r = regime.Split(new[] { '|' }, 4);
            if (r.Length == 4) spec.Regime = new MissionWeatherRegime { Rain = D(r[0]), Thunder = D(r[1]), Fog = D(r[2]), Source = r[3] };
        }
        if (!int.TryParse(value("Fronts"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) || n < 0 || n > 500) { error = "Fronts does not read"; return null; }
        for (int i = 1; i <= n; i++)
        {
            var parts = (value("Front" + i.ToString(CultureInfo.InvariantCulture)) ?? "").Split(new[] { '|' }, 3);
            double at = parts.Length == 3 ? D(parts[1]) : double.NaN;
            if (double.IsNaN(at)) { error = "Front" + i + " does not read"; return null; }
            var f = Fields(parts[2]);
            var c = new ScriptedWeather { Name = parts[0].Length == 0 ? null : parts[0], AtSeconds = at };
            if (f.TryGetValue("sea", out var fs) && int.TryParse(fs, NumberStyles.Integer, CultureInfo.InvariantCulture, out int fss)) c.SeaState = fss;
            if (f.TryGetValue("wind", out var fw) && Array.IndexOf(LocalWeatherPolicy.WindPoints, fw) >= 0) c.Wind = fw;
            c.Rain = Flag(f, "rain"); c.Thunder = Flag(f, "thunder"); c.Snow = Flag(f, "snow"); c.Fog = Flag(f, "fog");
            spec.Changes.Add(c);
        }
        return spec;
    }
}
