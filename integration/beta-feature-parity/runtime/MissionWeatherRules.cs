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
// STORMS. On a day whose weather has a tropical cyclone or a deep low about, one
// of them may cross the map while the mission is played, with its winds, seas
// and rain (MissionStormRules.cs); an author can also place one.
//
// WHOLE-MAP CHANGES. A Set Weather trigger that is not time-only (a story
// event: a unit reaches an area, a ship is lost) still changes the weather
// everywhere at once, as the mission's author meant, and wins over every
// front that crossed the centre before it; a timed trigger enabled later
// becomes a front from its own time.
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
    internal MissionStorm.Found Storm;    // the storm nearest the mission that day; null when none is about
    internal string Source;               // "Dynamic Campaign Mod weather (GCO world climate)", null when none
    internal static MissionWeatherRegime None => new MissionWeatherRegime { Source = null };
    internal bool Known => Source != null;
}

internal sealed class MissionWeatherSpec
{
    internal double CentreLat, CentreLon;
    internal ViewWeather Baseline;                 // the mission's [Environment]
    internal readonly List<ScriptedWeather> Changes = new List<ScriptedWeather>();  // timed, from mission start
    // Whole-map changes already made (a Set Weather trigger that is not
    // time-only fired then): they hold everywhere at once, over every front
    // that crossed the centre before them.
    internal readonly List<ScriptedWeather> Instants = new List<ScriptedWeather>();
    internal MissionWeatherRegime Regime = MissionWeatherRegime.None;
    internal int Seed;
    internal double RadiusNm = MissionWeatherField.DefaultRadiusNm;
    // Kept by a save (MissionWeatherSave), so a reload rebuilds the same
    // field whatever the weather is by then; NaN: derived as above.
    internal double TowardDeg = double.NaN, SpeedKn = double.NaN, ShowerCover = double.NaN, ThunderShare = double.NaN, FogCover = double.NaN;
    // A gridded data set as the weather (WeatherGridRules.cs): every point
    // and time reads the grid where it would read Baseline. The grid carries
    // its own rain areas and their movement, so the field then makes no
    // showers or fog banks of its own; whole-map changes still apply on top.
    internal GridBackdrop Backdrop;
    // From a save made under a data set: its file name and where on the
    // lattice's steps field time 0 lies, so a reload continues the same
    // weather while the file is still there (null: none).
    internal string GridFile;
    internal double GridStepAtZero = double.NaN;
    // Weather the mission's author placed in the editor (PlacedWeatherRules.cs):
    // solid areas apply where they lie; areas of scattered cells let the
    // field's drifting cells live inside them. With any placed weather the
    // day's own random cells are left out (the author's picture is the
    // weather) unless KeepDay (the author's "WX detailed" switch); DayAmount
    // thins or thickens the day's cells (1: as the climate gives).
    internal readonly List<PlacedWeather> Placed = new List<PlacedWeather>();
    internal bool KeepDay;
    internal double DayAmount = 1;
    // Storms that cross the map (MissionStormRules.cs): the author's, or the
    // one the day's weather gives this play.
    internal readonly List<MissionStorm> Storms = new List<MissionStorm>();
    internal bool AuthorsWeather => Placed.Count > 0 || Storms.Any(s => s.Placed);
    // Whether the day may send one: the author wrote no weather over time, placed none (unless
    // the day was asked to stay on), left no clear sky, and no data set is the weather.
    internal bool TakesStorm => Backdrop == null && Storms.Count == 0 && !Changes.Any(c => c != null && c.Any) && (Placed.Count == 0 || KeepDay) &&
                                LocalWeatherPolicy.CloudIndex(Baseline.Clouds) != 0;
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

// The game's world as the field's frame (MissionWeather.ToField): tiles of
// 330.71396 Unity units (12 nm, 0.2 degree); a position's global tile
// coordinate is pos / 330.71396 + floor(centre tile) + 0.5 with y = -z
// (Utils.worldPositionFromUnityToLongLat*); the map centre's global tile
// coordinate is (cx, cy). East and north in nm, height in metres.
internal static class MissionWeatherFrame
{
    internal const double TileUnits = 330.71396, TileNm = 12.0, MetresPerUnit = 67.2000656;

    internal static void Offset(double posX, double posY, double posZ, double tileX, double tileY, double cx, double cy, out double eastNm, out double northNm, out double heightM)
    {
        double dx = posX / TileUnits + Math.Floor(tileX) + 0.5 - cx;
        double dy = -posZ / TileUnits + Math.Floor(tileY) + 0.5 - cy;
        if (dx > 900) dx -= 1800; else if (dx < -900) dx += 1800;   // 0.2-degree tiles across 180
        eastNm = dx * TileNm;
        northNm = -dy * TileNm;
        heightM = posY * MetresPerUnit;
    }

    // Offset's inverse: the local Unity position (x, z) under the centre tile
    // of a field point (nm east and north of the map centre).
    internal static void Local(double eastNm, double northNm, double tileX, double tileY, double cx, double cy, out double localX, out double localZ)
    {
        double gx = cx + eastNm / TileNm, gy = cy - northNm / TileNm;
        double dx = gx - Math.Floor(tileX) - 0.5;
        if (dx > 900) dx -= 1800; else if (dx < -900) dx += 1800;
        localX = dx * TileUnits;
        localZ = -(gy - Math.Floor(tileY) - 0.5) * TileUnits;
    }

    // The map centre's global tile coordinate from its local position (x, z)
    // under a centre tile (Utils.longLatToLocal's result).
    internal static void Centre(double localX, double localZ, double tileX, double tileY, out double cx, out double cy)
    {
        cx = localX / TileUnits + Math.Floor(tileX) + 0.5;
        cy = -localZ / TileUnits + Math.Floor(tileY) + 0.5;
    }
}

// The weather at one point, for sensors as well as the view.
internal struct ZonePoint
{
    internal ViewWeather Weather;     // fronts, whole-map changes and cells there
    internal double RainMmH;          // rain rate at the surface, 0 when dry (snow counts 0)
    internal bool InCell;             // under a shower, thunder or fog cell
    internal MissionCellKind Cell;    // the deepest cell there (when InCell)
    internal double CellDepth;        // 0 at its edge, 1 at its centre
    internal double CellTopM;         // a shower's or thunderstorm's cloud top; NaN otherwise
}

// What a line of sight between two points passes through (visual and IR).
internal struct OpticalPath
{
    internal bool Rain, Snow, Fog;    // somewhere along it below the cloud base
    internal bool HeavyRain;          // through a thunderstorm's core (25 mm/h or more)
    internal double CloudFactor;      // 1 clear; 0.25 through a shower's cloud; 0.001 through a thunderstorm's
    internal int Samples;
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
    internal readonly List<ScriptedWeather> Instants = new List<ScriptedWeather>();
    internal readonly List<MissionCell> Cells = new List<MissionCell>();
    internal readonly double ShowerCover, ThunderShare, FogCover;
    private readonly double ux, uy;       // unit vector of the flow (east, north)
    // Placed weather: the solid areas and the areas cells live in; masked:
    // a cell counts only inside such an area (or as one of the day's kept share).
    internal readonly PlacedWeather[] Solids, Scatters;
    private readonly bool masked;
    private readonly MissionStorm[] storms;
    internal IReadOnlyList<MissionStorm> Storms => storms;
    private readonly double dayKeepShower, dayKeepThunder, dayKeepFog;
    internal const double ScatterCover = 0.30, ScatterFogCover = 0.25;
    private int cellWindows;              // windows of cells made so far
    // Read by sensors (perhaps off the main thread): replaced whole, never
    // changed in place, so a reader always sees one consistent picture.
    private volatile CellIndex index;
    private volatile TimelineEvent[] timeline = new TimelineEvent[0];
    // Where cells were made up to (mission seconds): sensors read nothing past it.
    internal double PreparedUntil => cellWindows * CellWindowHours * 3600;
    // No showers or fog banks to make: every time is ready to read.
    internal bool NoCells => ShowerCover <= 1e-6 && FogCover <= 1e-6;

    // Cloud base, tops and rain rates (MissionWeatherRules header, SENSORS).
    internal const double CloudBaseM = 1066.8;          // the game's own: 15.874985 Unity units (3,500 ft)
    internal const double ShowerTopM = 4500, ThunderTopM = 12000, StormRainTopM = 8000;
    internal const double FrontRainTopM = 3000, LiquidTopM = 5000;
    internal const double HeavyRainMmH = 25;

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
        foreach (var c in spec.Instants.Where(c => c != null && Touches(c)).OrderBy(c => c.AtSeconds)) Instants.Add(c);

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
        if (spec.Backdrop != null) { ShowerCover = 0; ThunderShare = 0; FogCover = 0; }
        if (!double.IsNaN(spec.ShowerCover)) ShowerCover = Clamp01(spec.ShowerCover);
        if (!double.IsNaN(spec.ThunderShare)) ThunderShare = Clamp01(spec.ThunderShare);
        if (!double.IsNaN(spec.FogCover)) FogCover = Clamp01(spec.FogCover);

        // Placed weather: each area's drift, and the cells its scatter areas need.
        foreach (var a in spec.Placed)
        {
            double toward = double.IsNaN(a.TowardDeg) ? TowardDeg : a.TowardDeg, speed = double.IsNaN(a.SpeedKn) ? SpeedKn : a.SpeedKn;
            a.Vx = Math.Sin(toward * Math.PI / 180) * speed / 3600;
            a.Vy = Math.Cos(toward * Math.PI / 180) * speed / 3600;
        }
        foreach (var s in spec.Storms)
        {
            if (double.IsNaN(s.TowardDeg)) s.TowardDeg = TowardDeg;
            if (double.IsNaN(s.SpeedKn)) s.SpeedKn = SpeedKn;
        }
        storms = spec.Storms.Where(s => s.Placed || spec.Backdrop == null).ToArray();
        Solids = spec.Placed.Where(a => !a.Scatter).ToArray();
        Scatters = spec.Backdrop != null ? new PlacedWeather[0] : spec.Placed.Where(a => a.Scatter).ToArray();
        if (spec.AuthorsWeather && spec.Backdrop == null)
        {
            bool keep = spec.KeepDay;
            double dayShower = keep ? Math.Min(0.45, ShowerCover * Math.Max(0, spec.DayAmount)) : 0, dayShare = keep ? ThunderShare : 0, dayFog = keep ? Math.Min(0.3, FogCover * Math.Max(0, spec.DayAmount)) : 0;
            bool areaShowers = Scatters.Any(a => a.Kind == PlacedKind.Showers || a.Kind == PlacedKind.Mixed), areaThunder = Scatters.Any(a => a.Kind == PlacedKind.Thunderstorms || a.Kind == PlacedKind.Mixed);
            bool areaFog = Scatters.Any(a => a.Kind == PlacedKind.FogPatches);
            bool needShowers = areaShowers || (dayShower > 1e-6 && dayShare < 1 - 1e-6), needThunder = areaThunder || (dayShower > 1e-6 && dayShare > 1e-6);
            double sown = Math.Max(areaShowers || areaThunder ? ScatterCover : 0, dayShower);
            double share = needShowers && needThunder ? (areaShowers || areaThunder ? 0.5 : dayShare) : needThunder ? 1 : 0;
            double sownFog = Math.Max(areaFog ? ScatterFogCover : 0, dayFog);
            // The day's share of what is sown, by kind.
            dayKeepShower = sown * (1 - share) > 1e-9 ? Math.Min(1, dayShower * (1 - dayShare) / (sown * (1 - share))) : 0;
            dayKeepThunder = sown * share > 1e-9 ? Math.Min(1, dayShower * dayShare / (sown * share)) : 0;
            dayKeepFog = sownFog > 1e-9 ? Math.Min(1, dayFog / sownFog) : 0;
            ShowerCover = sown; ThunderShare = share; FogCover = sownFog;
            masked = Scatters.Length > 0 || !keep;
        }
        else if (spec.DayAmount != 1 && spec.Backdrop == null)
        {
            ShowerCover = Math.Min(0.45, ShowerCover * Math.Max(0, spec.DayAmount));
            FogCover = Math.Min(0.3, FogCover * Math.Max(0, spec.DayAmount));
        }
        RebuildTimeline();
        MakeCells(0);
    }

    // One front or whole-map change, as Probe applies them: in the order they
    // crossed the centre or were made, a front only once it has reached the point.
    private struct TimelineEvent
    {
        internal double Key;              // its time at the centre (+1 us for a whole-map change)
        internal bool Front;
        internal double AtSeconds;
        internal ScriptedWeather Change;
    }

    private void RebuildTimeline()
    {
        var list = new List<TimelineEvent>();
        // A front's own change: a later whole-map change comes after it in
        // this order, so it overrules the front wherever the front reaches,
        // once it has been made (Effective is for timetables, which look ahead).
        foreach (var f in Fronts) list.Add(new TimelineEvent { Key = f.AtSeconds, Front = true, AtSeconds = f.AtSeconds, Change = f.Change });
        foreach (var i in Instants) list.Add(new TimelineEvent { Key = i.AtSeconds + 1e-6, Front = false, AtSeconds = i.AtSeconds, Change = i });
        timeline = list.OrderBy(e => e.Key).ToArray();
    }

    // A timed change enabled later in the mission (a trigger that was
    // disabled at the start): a front like the others, from its own time.
    // False when it sets nothing the view manages.
    internal bool AddFront(ScriptedWeather c)
    {
        if (c == null || !Touches(c)) return false;
        int i = Fronts.FindIndex(f => f.AtSeconds > c.AtSeconds);
        var front = new MissionFront { Change = c, AtSeconds = c.AtSeconds };
        if (i < 0) Fronts.Add(front); else Fronts.Insert(i, front);
        RebuildTimeline();
        return true;
    }

    // A whole-map change made now (field time); false when it sets nothing the view manages.
    internal bool AddInstant(ScriptedWeather c)
    {
        if (c == null || !Touches(c)) return false;
        Instants.Add(c);
        RebuildTimeline();
        return true;
    }

    // A front's change without the channels a later whole-map change has
    // set since (that change is the mission's word on them); null when
    // nothing is left.
    internal ScriptedWeather Effective(MissionFront f)
    {
        ScriptedWeather e = null;
        foreach (var i in Instants)
        {
            if (i.AtSeconds <= f.AtSeconds) continue;
            e ??= Copy(f.Change);
            if (i.SeaState.HasValue) e.SeaState = null;
            if (i.Wind != null) e.Wind = null;
            if (i.Rain.HasValue) e.Rain = null;
            if (i.Thunder.HasValue) e.Thunder = null;
            if (i.Snow.HasValue) e.Snow = null;
            if (i.Fog.HasValue) e.Fog = null;
        }
        if (e == null) return f.Change;
        return Touches(e) ? e : null;
    }

    private static ScriptedWeather Copy(ScriptedWeather c) => new ScriptedWeather
    {
        AtSeconds = c.AtSeconds, Name = c.Name, Id = c.Id, SeaState = c.SeaState, Wind = c.Wind, Rain = c.Rain, Snow = c.Snow, Thunder = c.Thunder, Fog = c.Fog,
    };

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
        index = new CellIndex(this, Cells);
    }

    // The index again after Cells changed from outside (tests place cells by hand).
    internal void Rebuild() => index = new CellIndex(this, Cells);

    // Cells for the hours up to t (main thread: the view's tick and saves).
    internal void Prepare(double t) => MakeCells((int)Math.Floor(Math.Max(0, t) / 3600 / CellWindowHours));

    // The cells in buckets of the frame that moves with them (a cell sits
    // still there), one frame per drift speed: a point looks at one bucket.
    private sealed class CellIndex
    {
        internal const double BucketNm = 12;
        private readonly MissionWeatherField field;
        private readonly MissionCell[] cells;
        private readonly Dictionary<long, int[]> moving, slow;

        internal CellIndex(MissionWeatherField f, List<MissionCell> list)
        {
            field = f;
            cells = list.ToArray();
            moving = Build(1);
            slow = Build(0.3);
        }

        private static long Key(int x, int y) => ((long)x << 32) ^ (uint)y;

        private Dictionary<long, int[]> Build(double factor)
        {
            var d = new Dictionary<long, List<int>>();
            for (int i = 0; i < cells.Length; i++)
            {
                var c = cells[i];
                if (Math.Abs(c.SpeedFactor - factor) > 1e-9) continue;
                field.Frame(c.EastNm, c.NorthNm, c.BornSeconds, factor, out double qe, out double qn);
                int x0 = (int)Math.Floor((qe - c.RadiusNm) / BucketNm), x1 = (int)Math.Floor((qe + c.RadiusNm) / BucketNm);
                int y0 = (int)Math.Floor((qn - c.RadiusNm) / BucketNm), y1 = (int)Math.Floor((qn + c.RadiusNm) / BucketNm);
                for (int x = x0; x <= x1; x++)
                    for (int y = y0; y <= y1; y++)
                    {
                        long k = Key(x, y);
                        if (!d.TryGetValue(k, out var l)) d[k] = l = new List<int>();
                        l.Add(i);
                    }
            }
            return d.ToDictionary(p => p.Key, p => p.Value.ToArray());
        }

        // The deepest cell covering a point at t (false when none); fog
        // banks only when no shower covers it.
        internal bool Deepest(double eastNm, double northNm, double t, out MissionCell cell, out double depth)
        {
            cell = default; depth = 0;
            bool found = Look(moving, 1, eastNm, northNm, t, ref cell, ref depth);
            if (!found) found = Look(slow, 0.3, eastNm, northNm, t, ref cell, ref depth);
            return found;
        }

        private bool Look(Dictionary<long, int[]> buckets, double factor, double eastNm, double northNm, double t, ref MissionCell cell, ref double depth)
        {
            field.Frame(eastNm, northNm, t, factor, out double qe, out double qn);
            if (!buckets.TryGetValue(Key((int)Math.Floor(qe / BucketNm), (int)Math.Floor(qn / BucketNm)), out var ids)) return false;
            bool found = false;
            foreach (int i in ids)
            {
                var c = cells[i];
                if (!field.Covers(c, eastNm, northNm, t, out double d) || !field.Allowed(c, t)) continue;
                // Thunder before showers at the same depth: the storm is what matters.
                if (!found || d > depth || (c.Kind == MissionCellKind.Thunder && cell.Kind != MissionCellKind.Thunder && d >= 0.4))
                {
                    cell = c; depth = d; found = true;
                }
            }
            return found;
        }
    }

    // A point (nm from the map centre) at time t, in the frame that drifts
    // with the flow at `factor` of its speed (a cell of that drift sits still there).
    private void Frame(double eastNm, double northNm, double t, double factor, out double qe, out double qn)
    {
        double nm = SpeedKn * factor * t / 3600;
        qe = eastNm - ux * nm;
        qn = northNm - uy * nm;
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

    // A number in [0, 1) that is a cell's own (the same in every runtime).
    private static double Hash01(MissionCell c, ulong salt)
    {
        ulong z = (ulong)BitConverter.DoubleToInt64Bits(c.BornSeconds) ^ ((ulong)BitConverter.DoubleToInt64Bits(c.EastNm) * 0x9E3779B97F4A7C15UL) ^ (salt * 0xD1B54A32D192ED03UL);
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        z ^= z >> 31;
        return (z >> 11) / 9007199254740992.0;
    }

    private static bool Accepts(PlacedKind area, MissionCellKind cell) =>
        cell == MissionCellKind.Fog ? area == PlacedKind.FogPatches :
        cell == MissionCellKind.Thunder ? area == PlacedKind.Thunderstorms || area == PlacedKind.Mixed : area == PlacedKind.Showers || area == PlacedKind.Mixed;

    // Whether a cell counts at t: always without placed weather; with it,
    // while its centre lies in an area of scattered cells that takes its
    // kind (thinned by the area's amount), or as one of the day's kept share
    // (the author's "WX detailed" switch).
    internal bool Allowed(MissionCell c, double t)
    {
        if (!masked) return true;
        if (Scatters.Length > 0)
        {
            double h = Hash01(c, 1);
            CellAt(c, t, out double e, out double n);
            foreach (var a in Scatters)
                if (Accepts(a.Kind, c.Kind) && h < a.Density && a.Depth(e, n, t) >= 0) return true;
        }
        double keep = c.Kind == MissionCellKind.Fog ? dayKeepFog : c.Kind == MissionCellKind.Thunder ? dayKeepThunder : dayKeepShower;
        return keep > 0 && Hash01(c, 2) < keep;
    }

    // The deepest solid placed area over a point at t; null when none.
    internal PlacedWeather PlacedOver(double eastNm, double northNm, double t, out double depth)
    {
        depth = -1;
        PlacedWeather best = null;
        foreach (var a in Solids)
        {
            double d = a.Depth(eastNm, northNm, t);
            if (d < 0) continue;
            bool storm = a.Kind == PlacedKind.Thunderstorm, bestStorm = best != null && best.Kind == PlacedKind.Thunderstorm;
            if (best == null || (storm && !bestStorm) || (storm == bestStorm && d > depth)) { best = a; depth = d; }
        }
        return best;
    }

    // The placed solid areas over a point, on top of what the fronts and
    // cells gave: rain areas 2.5 mm/h at the edge to 6 in the middle (light
    // 0.5 to 2, heavy 10 to 30; a written rate holds throughout), a storm as
    // a thunderstorm cell (8 to 55, or the written rate at its core), snow,
    // fog where it is dry, and the area's own sea state and wind.
    private void ApplyPlaced(ref ViewWeather s, ref ZonePoint p, double eastNm, double northNm, double t, ViewWeather baseline)
    {
        foreach (var a in Solids)
        {
            double d = a.Depth(eastNm, northNm, t);
            if (d < 0) continue;
            bool snowy = Spec.Baseline.Snow || s.Snow;
            switch (a.Kind)
            {
                case PlacedKind.Rain:
                case PlacedKind.Thunderstorm:
                {
                    bool storm = a.Kind == PlacedKind.Thunderstorm;
                    if (snowy) { s.Snow = true; s.Rain = false; } else s.Rain = true;
                    s.Fog = false;
                    double rate = storm ? (double.IsNaN(a.RainMmH) ? 8 + 47 * d : a.RainMmH * (0.15 + 0.85 * Math.Min(1, d / 0.4)))
                                        : !double.IsNaN(a.RainMmH) ? a.RainMmH : a.Intensity > 0 ? 10 + 20 * d : a.Intensity < 0 ? 0.5 + 1.5 * d : 2.5 + 3.5 * d;
                    if (!snowy) p.RainMmH = Math.Max(p.RainMmH, rate);
                    if (storm)
                    {
                        if (!(p.InCell && p.Cell == MissionCellKind.Thunder && p.CellDepth >= d)) { p.InCell = true; p.Cell = MissionCellKind.Thunder; p.CellDepth = d; p.CellTopM = ThunderTopM; }
                        if (d >= 0.4)
                        {
                            s.Lightning = true;
                            if (!a.SeaState.HasValue) s.SeaState = Math.Min(Math.Max(s.SeaState, baseline.SeaState) + 1, 8);
                        }
                    }
                    else if (!(p.InCell && p.Cell != MissionCellKind.Fog)) { p.InCell = true; p.Cell = MissionCellKind.Shower; p.CellDepth = d; p.CellTopM = ShowerTopM; }
                    break;
                }
                case PlacedKind.Snow:
                    s.Snow = true; s.Rain = false; s.Fog = false;
                    if (!(p.InCell && p.Cell == MissionCellKind.Thunder)) p.RainMmH = 0;
                    if (!(p.InCell && p.Cell != MissionCellKind.Fog)) { p.InCell = true; p.Cell = MissionCellKind.Shower; p.CellDepth = d; p.CellTopM = ShowerTopM; }
                    break;
                case PlacedKind.Fog:
                    if (!s.Rain && !s.Snow)
                    {
                        s.Fog = true;
                        if (!p.InCell) { p.InCell = true; p.Cell = MissionCellKind.Fog; p.CellDepth = d; }
                    }
                    break;
            }
            if (a.SeaState.HasValue) s.SeaState = a.SeaState.Value;
            if (a.Wind != null) s.Wind = a.Wind;
        }
    }

    // The storm that matters at a point: the one with the stronger wind there.
    internal MissionStormPoint StormAt(double eastNm, double northNm, double t)
    {
        MissionStormPoint best = default;
        foreach (var storm in storms)
        {
            var p = storm.At(eastNm, northNm, t);
            if (p.Inside && (!best.Inside || p.WindKn > best.WindKn)) best = p;
        }
        return best;
    }

    // A storm over a point: its wind and the sea it raises where they are more
    // than the mission's own, its rain or snow, its cloud, and no fog in its wind.
    private void ApplyStorm(ref ViewWeather s, ref ZonePoint p, MissionStormPoint at)
    {
        if (!at.Inside) return;
        double own = MetocState.GameKnots[Math.Max(0, Math.Min(12, s.SeaState))];
        if (at.WindKn > own) { s.SeaState = Math.Max(s.SeaState, at.SeaState); s.Wind = at.Wind; }
        if (at.WindKn > 20) s.Fog = false;
        if (at.RainMmH <= 0) return;
        bool snowy = !at.Storm.Tropical && (at.Storm.Snow || Spec.Baseline.Snow || s.Snow);
        if (snowy) { s.Snow = true; s.Rain = false; } else { s.Rain = true; s.Snow = false; }
        s.Fog = false;
        if (at.Thunder) s.Lightning = true;
        if (!snowy) p.RainMmH = Math.Max(p.RainMmH, at.RainMmH);
        if (p.InCell && p.Cell == MissionCellKind.Thunder && !at.Thunder) return;   // a thunderstorm of the day inside it
        p.InCell = true;
        p.Cell = at.Thunder ? MissionCellKind.Thunder : MissionCellKind.Shower;
        p.CellDepth = at.Thunder ? 0.5 : 0.3;
        p.CellTopM = at.Thunder ? ThunderTopM : StormRainTopM;
    }

    // The sea a storm puts on the game's one sea, from the mission's own there.
    internal static int ViewSea(int own, int storm) => Math.Max(own, Math.Min(MissionStorm.ViewSeaMax, storm));

    // How far along the flow a point lies, nm (positive downwind of the centre).
    internal double Along(double eastNm, double northNm) => eastNm * ux + northNm * uy;

    // When a front crosses a point (mission seconds).
    internal double ArrivalSeconds(MissionFront f, double eastNm, double northNm) => f.AtSeconds + Along(eastNm, northNm) / SpeedKn * 3600;

    // Where a front is at t: its distance along the flow from the map centre, nm.
    internal double FrontAlongNm(MissionFront f, double t) => SpeedKn * (t - f.AtSeconds) / 3600;

    // The weather at a point (nm from the map centre) and mission time, on
    // the given baseline (the mission's own weather as it stands: a trigger
    // that is not timed may have changed it). Clouds pass through.
    internal ViewWeather At(double eastNm, double northNm, double t, ViewWeather baseline, out string why) => At(eastNm, northNm, t, baseline, true, out why);

    // cells false: the fronts and whole-map changes only (the mission's
    // weather as the game would hold it without SEST, at the map centre).
    // Main thread (it makes cells as the clock reaches them).
    internal ViewWeather At(double eastNm, double northNm, double t, ViewWeather baseline, bool cells, out string why)
    {
        if (cells) Prepare(t);
        var p = Probe(eastNm, northNm, t, baseline, cells);
        var parts = new List<string>();
        double along = Along(eastNm, northNm);
        foreach (var f in Fronts)
            if (along <= FrontAlongNm(f, t) + 1e-9) parts.Add("behind " + (f.Change.Name ?? "front"));
        int made = Instants.Count(i => i.AtSeconds <= t + 1e-9);
        if (made > 0) parts.Add(made + " whole-map change" + (made == 1 ? "" : "s"));
        if (Spec.Backdrop != null) parts.Add("the data set's weather there");
        var over = cells ? PlacedOver(eastNm, northNm, t, out _) : null;
        var storm = cells ? StormAt(eastNm, northNm, t) : default;
        if (storm.Inside) parts.Add("in " + MissionStorm.PartWords(storm.Part) + " of " + storm.Storm.Title() + ", " + storm.DistanceNm.ToString("0", CultureInfo.InvariantCulture) + " nm from its centre");
        else if (over != null) parts.Add("in the mission's placed " + over.Words().ToLowerInvariant());
        else if (p.InCell)
            parts.Add(p.Cell == MissionCellKind.Fog ? "in a fog bank" : p.Cell == MissionCellKind.Thunder && p.CellDepth >= 0.4 ? "in a thunderstorm cell" : "in a shower");
        why = parts.Count == 0 ? (cells ? "ahead of every front, no cell" : "ahead of every front") : string.Join(", ", parts);
        return p.Weather;
    }

    // The weather at a point and time, with its rain rate and the cell over
    // it. Reads only snapshots: safe from any thread, makes nothing (cells
    // past PreparedUntil are not there yet; the view's tick prepares them).
    //
    // Rain rates (mm/h at the surface; AMS Glossary: light under 2.5,
    // moderate to 7.6, heavy above; convective cores commonly 25 to 50 and
    // more): rain behind a front or over the whole map 3, with thunder 12;
    // a shower 4 at its edge to 12 at its centre; a thunderstorm cell 8 at
    // its edge to 55 at its core. Snow counts 0 for radar.
    internal ZonePoint Probe(double eastNm, double northNm, double t, ViewWeather baseline, bool cells = true)
    {
        var s = baseline;
        var backdrop = Spec.Backdrop;
        GridSample g = default;
        if (backdrop != null)
        {
            g = backdrop.At(eastNm, northNm, t);
            string clouds = s.Clouds;
            s = g.Weather;
            s.Clouds = clouds;   // the sky stays the mission's own
        }
        double along = Along(eastNm, northNm);
        foreach (var e in timeline)
        {
            if (e.Front ? along > SpeedKn * (t - e.AtSeconds) / 3600 + 1e-9 : e.AtSeconds > t + 1e-9) continue;
            s = Apply(e.Change, s);
        }
        var p = new ZonePoint { CellTopM = double.NaN };
        if (s.Rain && !s.Snow) p.RainMmH = backdrop != null && g.Weather.Rain ? g.RainMmH : s.Lightning ? 12 : 3;
        if (backdrop != null && s.Lightning)
        {
            // A thunderstorm in the data: its cloud stands as a storm cell's does.
            p.InCell = true; p.Cell = MissionCellKind.Thunder; p.CellDepth = 0.5; p.CellTopM = ThunderTopM;
        }
        var ix = index;
        if (cells && backdrop == null && ix != null && ix.Deepest(eastNm, northNm, t, out var c, out double depth))
        {
            p.InCell = true; p.Cell = c.Kind; p.CellDepth = depth;
            if (c.Kind == MissionCellKind.Fog)
            {
                if (!s.Rain && !s.Snow) s.Fog = true;
            }
            else
            {
                p.CellTopM = c.Kind == MissionCellKind.Thunder ? ThunderTopM : ShowerTopM;
                bool snowy = Spec.Baseline.Snow || s.Snow;
                if (snowy) s.Snow = true; else s.Rain = true;
                s.Fog = false;
                double rate = c.Kind == MissionCellKind.Thunder ? 8 + 47 * depth : 4 + 8 * depth;
                if (!snowy) p.RainMmH = Math.Max(p.RainMmH, rate);
                if (c.Kind == MissionCellKind.Thunder && depth >= 0.4)
                {
                    s.Lightning = true;
                    s.SeaState = Math.Min(Math.Max(s.SeaState, baseline.SeaState) + 1, 8);
                }
            }
        }
        if (cells && storms.Length > 0) ApplyStorm(ref s, ref p, StormAt(eastNm, northNm, t));
        if (cells && Solids.Length > 0) ApplyPlaced(ref s, ref p, eastNm, northNm, t, baseline);
        p.Weather = s;
        return p;
    }

    // What a line of sight between two points (nm from the map centre,
    // metres above the sea) passes through at t: precipitation and fog where
    // it runs below the cloud base, a shower's or thunderstorm's cloud where
    // it runs through one between the base and its top. Samples every 2 nm,
    // at least 3 and at most 48. Safe from any thread.
    internal OpticalPath Optical(double e1, double n1, double h1, double e2, double n2, double h2, double t, ViewWeather baseline)
    {
        var o = new OpticalPath { CloudFactor = 1 };
        int n = Samples(e1, n1, e2, n2);
        o.Samples = n;
        for (int i = 0; i < n; i++)
        {
            double a = n == 1 ? 0 : (double)i / (n - 1);
            double h = h1 + (h2 - h1) * a;
            var p = Probe(e1 + (e2 - e1) * a, n1 + (n2 - n1) * a, t, baseline);
            if (h < CloudBaseM)
            {
                o.Rain |= p.Weather.Rain; o.Snow |= p.Weather.Snow; o.Fog |= p.Weather.Fog;
                o.HeavyRain |= p.RainMmH >= HeavyRainMmH;
            }
            else if (p.InCell && p.Cell != MissionCellKind.Fog && h <= p.CellTopM)
                o.CloudFactor = Math.Min(o.CloudFactor, p.Cell == MissionCellKind.Thunder ? 0.001 : 0.25);
        }
        return o;
    }

    // Two-way rain loss (dB) for a radar at `freqGHz` between two points:
    // ITU-R P.838-3 specific attenuation along the path wherever it runs
    // through liquid rain (below 3,000 m for front rain, 5,000 m in a shower
    // or thunderstorm), both ways. targetRainMmH: the rain at the far end
    // (rain clutter there). Safe from any thread.
    internal double RadarLossDb(double e1, double n1, double h1, double e2, double n2, double h2, double t, ViewWeather baseline, double freqGHz, out double targetRainMmH)
    {
        targetRainMmH = 0;
        int n = Samples(e1, n1, e2, n2);
        double km = Math.Sqrt((e2 - e1) * (e2 - e1) + (n2 - n1) * (n2 - n1)) * 1.852;
        double seg = n > 1 ? km / (n - 1) : 0, sum = 0, last = 0;
        for (int i = 0; i < n; i++)
        {
            double a = n == 1 ? 0 : (double)i / (n - 1);
            double h = h1 + (h2 - h1) * a;
            var p = Probe(e1 + (e2 - e1) * a, n1 + (n2 - n1) * a, t, baseline);
            double top = p.InCell && p.Cell != MissionCellKind.Fog ? LiquidTopM : FrontRainTopM;
            double g = h < top ? ZoneSensorRules.RainDbPerKm(freqGHz, p.RainMmH) : 0;
            if (i > 0) sum += (g + last) / 2 * seg;   // trapezoid
            last = g;
            if (i == n - 1 && h < top) targetRainMmH = p.RainMmH;
        }
        return 2 * sum;
    }

    // One-way loss (dB) for an infrared seeker at `micron` looking from one
    // point to another at t (ZoneSensorRules: rain, snow and fog where the
    // line runs through them), and the cloud of a shower or thunderstorm on
    // the line (cloudFactor, as Optical gives it). Safe from any thread.
    internal double InfraredLossDb(double e1, double n1, double h1, double e2, double n2, double h2, double t, ViewWeather baseline, double micron, out double cloudFactor)
    {
        cloudFactor = 1;
        int n = Samples(e1, n1, e2, n2);
        double dh = (h2 - h1) / 1000;
        double flat = Math.Sqrt((e2 - e1) * (e2 - e1) + (n2 - n1) * (n2 - n1)) * 1.852;
        double km = Math.Sqrt(flat * flat + dh * dh);
        double seg = n > 1 ? km / (n - 1) : 0, sum = 0, last = 0;
        double fogDb = ZoneSensorRules.FogDbPerKm(micron), snowDb = ZoneSensorRules.InfraredSnowDbPerKm(micron);
        for (int i = 0; i < n; i++)
        {
            double a = n == 1 ? 0 : (double)i / (n - 1);
            double h = h1 + (h2 - h1) * a;
            var p = Probe(e1 + (e2 - e1) * a, n1 + (n2 - n1) * a, t, baseline);
            bool cell = p.InCell && p.Cell != MissionCellKind.Fog;
            double g = 0;
            if (h < (cell ? LiquidTopM : FrontRainTopM))
                g = p.Weather.Snow ? snowDb : ZoneSensorRules.InfraredRainDbPerKm(p.RainMmH);
            if (p.Weather.Fog && h < ZoneSensorRules.FogTopM) g += fogDb;
            if (cell && h >= CloudBaseM && h <= p.CellTopM)
                cloudFactor = Math.Min(cloudFactor, p.Cell == MissionCellKind.Thunder ? 0.001 : 0.25);
            if (i > 0) sum += (g + last) / 2 * seg;   // trapezoid
            last = g;
        }
        return sum;
    }

    private static int Samples(double e1, double n1, double e2, double n2)
    {
        double nm = Math.Sqrt((e2 - e1) * (e2 - e1) + (n2 - n1) * (n2 - n1));
        return Math.Max(3, Math.Min(48, (int)Math.Ceiling(nm / 2) + 1));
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
            var c = Effective(f);
            if (c == null) continue;
            list.Add(new ScriptedWeather
            {
                AtSeconds = ArrivalSeconds(f, eastNm, northNm), Name = c.Name,
                // The front's own key (its time at the centre), the same wherever it is forecast.
                Id = f.Change.Key,
                SeaState = c.SeaState, Wind = c.Wind, Rain = c.Rain, Snow = c.Snow, Thunder = c.Thunder, Fog = c.Fog,
            });
        }
        return list;
    }

    // A storm's coming and going at a point as METOC's timetable takes it: its
    // gales and its rain begin, the worst of it, and each ends, with the
    // weather it brings then. Keys stay the same wherever they are forecast.
    internal const double StormLookHours = 24, StormStepSeconds = 600;

    internal List<ScriptedWeather> StormArrivals(double eastNm, double northNm, double t)
    {
        var list = new List<ScriptedWeather>();
        foreach (var storm in storms)
        {
            int Class(MissionStormPoint p) => !p.Inside ? 0 : (p.WindKn >= 64 ? 4 : p.WindKn >= 48 ? 3 : p.WindKn >= 34 ? 2 : p.WindKn >= 22 ? 1 : 0) * 2 + (p.Part == MissionStormPart.Shield || p.Part == MissionStormPart.EyeWall || p.Part == MissionStormPart.Front ? 1 : 0);
            double closest = storm.ClosestSeconds(eastNm, northNm);
            // From a whole step of the storm's own clock, so that a change keeps its time from one forecast to the next.
            double first = Math.Floor(t / StormStepSeconds) * StormStepSeconds;
            int held = Class(storm.At(eastNm, northNm, t));
            for (double at = first + StormStepSeconds; at <= t + StormLookHours * 3600; at += StormStepSeconds)
            {
                var p = storm.At(eastNm, northNm, at);
                int c = Class(p);
                if (c == held || at <= t) continue;
                // The eye is an hour of calm between two walls: not a change to plan by.
                if (p.Part == MissionStormPart.Eye) continue;
                held = c;
                if (c == 0) p = default;
                var w = Probe(eastNm, northNm, at, Spec.Baseline, false).Weather;
                int own = w.SeaState;
                var point = new ZonePoint { CellTopM = double.NaN };
                if ((c & 1) == 0 && p.RainMmH > 0) { p.RainMmH = 0; p.Thunder = false; }   // a band is a shower, not the storm's rain
                ApplyStorm(ref w, ref point, p);
                w.SeaState = ViewSea(own, w.SeaState);
                list.Add(new ScriptedWeather
                {
                    AtSeconds = at, Name = storm.Title(), Id = "storm " + storm.Title() + (at < closest ? " in " : " out ") + c.ToString(CultureInfo.InvariantCulture),
                    SeaState = w.SeaState, Wind = w.Wind, Rain = w.Rain, Snow = w.Snow, Thunder = w.Lightning, Fog = w.Fog,
                });
            }
        }
        return list.OrderBy(c => c.AtSeconds).ToList();
    }

    // The storms in words for a point: METOC's outlook begins with them.
    internal string StormOutlook(double eastNm, double northNm, double t) =>
        string.Join(" ", storms.Select(s => s.Outlook(eastNm, northNm, t)).Where(s => s.Length > 0));

    // Eight compass words for a heading.
    internal static string Compass(double deg) => LocalWeatherPolicy.WindPoints[(int)Math.Round(Norm(deg) / 45) % 8];

    // The forecaster's outlook for the cells: "" when there are none.
    // "Showers about, moving NW at 18 kt: rain about 1 hour in 4 at any spot, a third with thunder. Fog banks in the light winds."
    internal string Outlook()
    {
        var parts = new List<string>();
        if (Spec.Backdrop != null) return "";
        if (masked)
        {
            // Placed weather: the areas by name; the day's own share, when kept, in a word.
            foreach (var g in Spec.Placed.GroupBy(a => a.Words()).Take(6))
                parts.Add(g.Key + (g.Count() > 1 ? " (" + g.Count().ToString(CultureInfo.InvariantCulture) + " areas)" : "") + " in the area.");
            if (dayKeepShower > 0 || dayKeepThunder > 0) parts.Add("Other showers about.");
            if (dayKeepFog > 0) parts.Add("Fog banks drifting in the light winds.");
            return string.Join(" ", parts);
        }
        foreach (var g in Solids.GroupBy(a => a.Words()).Take(6))
            parts.Add(g.Key + (g.Count() > 1 ? " (" + g.Count().ToString(CultureInfo.InvariantCulture) + " areas)" : "") + " in the area.");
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
        string.Concat(storms.Select(s => ", " + s.Title() + " (winds to " + s.WindKn.ToString("0", CultureInfo.InvariantCulture) + " kn, gales out to " + s.GaleNm.ToString("0", CultureInfo.InvariantCulture) + " nm) " +
            Math.Sqrt(s.East * s.East + s.North * s.North).ToString("0", CultureInfo.InvariantCulture) + " nm " + Compass(Math.Atan2(s.East, s.North) * 180 / Math.PI) + " of the map centre at first, moving " + Compass(s.TowardDeg) + " at " + s.SpeedKn.ToString("0", CultureInfo.InvariantCulture) + " kn")) +
        (Spec.Placed.Count == 0 ? "" : ", " + Solids.Length + " placed area" + (Solids.Length == 1 ? "" : "s") + " and " + Scatters.Length + " of scattered cells from the mission's WX map symbols" +
            (Spec.KeepDay ? " (the day's own cells kept)" : " (no other cells)")) +
        (Spec.Backdrop != null ? ", weather from the data set " + Spec.Backdrop.Grid.SourceLine + " (" + Spec.Backdrop.HoursLeft(0).ToString("0", CultureInfo.InvariantCulture) + " h from the start)" :
         Spec.Regime.Known ? ", day's weather from " + Spec.Regime.Source : ", no day's weather (fronts only)");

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
// baseline, every front with its original time (passed ones too), every
// whole-map change made so far, and the mission time at the save (Offset); a
// reload adds Offset to the new clock.
internal static class MissionWeatherSave
{
    // A mission's own [Environment] weather as the game reads it
    // (SceneCreator, 0.9.3-261216): SeaState (default 4), WindDirection (N,
    // any case), Clouds (Clear), Weather (a comma list of Rain, Snow, Fog,
    // Thunderstorm, case as written), FogAmount (fog needs more than 0;
    // default 2 when Weather has Fog). value(key) gives "" for a missing key.
    internal static ViewWeather Baseline(Func<string, string> value)
    {
        int sea = int.TryParse(value("SeaState"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int ss) ? ss : 4;
        string windText = (value("WindDirection") ?? "").Trim();
        string wind = LocalWeatherPolicy.WindPoints.FirstOrDefault(w => string.Equals(w, windText, StringComparison.OrdinalIgnoreCase)) ?? "N";
        string clouds = (value("Clouds") ?? "").Trim();
        int ci = LocalWeatherPolicy.CloudIndex(clouds.Length == 0 ? "Clear" : clouds);
        var b = new ViewWeather { SeaState = sea, Wind = wind, Clouds = ci >= 0 ? LocalWeatherPolicy.CloudCovers[ci] : (clouds.Length == 0 ? "Clear" : clouds) };
        foreach (var token in (value("Weather") ?? "").Split(','))
            switch (token.Trim())
            {
                case "Rain": b.Rain = true; break;
                case "Snow": b.Snow = true; break;
                case "Fog": b.Fog = true; break;
                case "Thunderstorm": b.Lightning = true; break;
            }
        string amount = value("FogAmount");
        if (b.Fog && !string.IsNullOrEmpty(amount) && int.TryParse(amount, NumberStyles.Integer, CultureInfo.InvariantCulture, out int fa) && fa <= 0) b.Fog = false;
        return b;
    }

    internal const string Section = "SEST_MissionWeather";
    internal const int Format = 1;

    private static string N(double v) => v.ToString("R", CultureInfo.InvariantCulture);
    private static string B(bool? v) => v.HasValue ? (v.Value ? "1" : "0") : "";

    internal static string Sets(ScriptedWeather c) =>
        "sea=" + (c.SeaState.HasValue ? c.SeaState.Value.ToString(CultureInfo.InvariantCulture) : "") + ";wind=" + (c.Wind ?? "") + ";rain=" + B(c.Rain) +
        ";thunder=" + B(c.Thunder) + ";snow=" + B(c.Snow) + ";fog=" + B(c.Fog);

    private static string Line(ScriptedWeather c, double at) => (c.Name ?? "").Replace("|", "/") + "|" + N(at) + "|" + Sets(c);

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
        if (s.Backdrop != null && !string.IsNullOrEmpty(s.Backdrop.Grid.Path))
            Add("Grid", System.IO.Path.GetFileName(s.Backdrop.Grid.Path).Replace("|", "/") + "|" + N(s.Backdrop.StepAtZero));
        // The storm the day sent (an author's is read from the mission's own symbols again).
        var own = s.Storms.Where(x => !x.Placed).ToList();
        if (own.Count > 0) Add("Storms", own.Count.ToString(CultureInfo.InvariantCulture));
        for (int i = 0; i < own.Count; i++) Add("Storm" + (i + 1).ToString(CultureInfo.InvariantCulture), own[i].Write());
        Add("Fronts", f.Fronts.Count.ToString(CultureInfo.InvariantCulture));
        for (int i = 0; i < f.Fronts.Count; i++)
            Add("Front" + (i + 1).ToString(CultureInfo.InvariantCulture), Line(f.Fronts[i].Change, f.Fronts[i].AtSeconds));
        Add("Instants", f.Instants.Count.ToString(CultureInfo.InvariantCulture));
        for (int i = 0; i < f.Instants.Count; i++)
            Add("Instant" + (i + 1).ToString(CultureInfo.InvariantCulture), Line(f.Instants[i], f.Instants[i].AtSeconds));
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

    // Front1..FrontN (or Instant1..), N in "Fronts" ("Instants").
    private static bool Changes(Func<string, string> value, string key, List<ScriptedWeather> into, out string error)
    {
        error = null;
        if (!int.TryParse(value(key + "s"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) || n < 0 || n > 500) { error = key + "s does not read"; return false; }
        for (int i = 1; i <= n; i++)
        {
            var parts = (value(key + i.ToString(CultureInfo.InvariantCulture)) ?? "").Split(new[] { '|' }, 3);
            double at = parts.Length == 3 ? D(parts[1]) : double.NaN;
            if (double.IsNaN(at)) { error = key + i + " does not read"; return false; }
            var f = Fields(parts[2]);
            var c = new ScriptedWeather { Name = parts[0].Length == 0 ? null : parts[0], AtSeconds = at };
            if (f.TryGetValue("sea", out var fs) && int.TryParse(fs, NumberStyles.Integer, CultureInfo.InvariantCulture, out int fss)) c.SeaState = fss;
            if (f.TryGetValue("wind", out var fw) && Array.IndexOf(LocalWeatherPolicy.WindPoints, fw) >= 0) c.Wind = fw;
            c.Rain = Flag(f, "rain"); c.Thunder = Flag(f, "thunder"); c.Snow = Flag(f, "snow"); c.Fog = Flag(f, "fog");
            into.Add(c);
        }
        return true;
    }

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
        string grid = value("Grid");
        if (!string.IsNullOrEmpty(grid))
        {
            int bar = grid.LastIndexOf('|');
            double at = bar > 0 ? D(grid.Substring(bar + 1)) : double.NaN;
            if (!double.IsNaN(at)) { spec.GridFile = grid.Substring(0, bar); spec.GridStepAtZero = at; }
        }
        // Saves from before 1.2.15 hold none.
        if (int.TryParse(value("Storms"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int storms))
            for (int i = 1; i <= Math.Min(storms, 8); i++)
                if (MissionStorm.Read(value("Storm" + i.ToString(CultureInfo.InvariantCulture))) is MissionStorm storm) spec.Storms.Add(storm);
        if (!Changes(value, "Front", spec.Changes, out error)) return null;
        // Instants is optional: none when absent.
        if (!string.IsNullOrEmpty(value("Instants")) && !Changes(value, "Instant", spec.Instants, out error)) return null;
        return spec;
    }
}
