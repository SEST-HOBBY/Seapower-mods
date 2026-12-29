using System;
using System.Diagnostics;
using System.Globalization;

namespace Sest.RuntimeFixes;

// Zoned weather for the sensors in Dynamic Campaign Mod battles (GCO's
// included). The game holds one weather, and in a DCM battle
// LocalWeatherView.cs makes it the weather where the player looks, so until
// now every sensor in the battle read the weather under the camera. Here
// each sensor check reads DCM's own weather where it happens, as in MNO's
// own missions (ZoneSensors.cs): a ship inside a storm's rain is hard to see
// and to hold on radar from outside it, wherever the camera is.
//
// DCM's model is not asked from the sensors (it is reached by reflection and
// only from the main thread). Instead the model is sampled onto a lattice
// around the battle's map centre (LatticeRadiusNm each way, a point every
// 6 nm: 51 x 51 points) for the 10-minute step the view itself samples
// (LocalWeatherPolicy.SampleTime), a few points each frame inside a time
// budget (BudgetMs), and the finished lattice is handed to the sensors
// whole. A sensor check is then a few array reads (WeatherGrid.Sample
// through a MissionWeatherField with the lattice as its backdrop). When the
// battle clock reaches the next step, the next lattice is made the same way
// and replaces the first; until one is ready the sensors read the game's one
// weather, as before.
//
// Runs only while the battle's own view weather runs (LocalWeatherView: the
// battle's written weather is the model's own) and the zoned sensor hooks
// are installed. The view, saves and the battle's weather are untouched:
// this class only sets ZoneSensors.Provider. BattleZoneSensors=0 under
// [Runtime] leaves it out. Any failure stops it for the session with one log
// line. Main thread only.
internal static class BattleZones
{
    internal const double LatticeRadiusNm = BattleLattice.RadiusNm, SpacingNm = BattleLattice.SpacingNm, BudgetMs = 0.5;
    internal const int Side = BattleLattice.Side;

    private static bool enabled, stopped, diagnostics;
    private static object mission;
    private static int battleId = int.MinValue;
    private static double centreLat, centreLon;
    private static bool framed;
    private static MissionWeather.Zones zones;
    private static DateTime servedAt;
    private static Job job;
    private static double nextReport;
    private static int lattices;
    private static double lastBuildMs, lastBuildSeconds;

    private sealed class Job
    {
        internal object Model;
        internal DateTime At;
        internal string Held;
        internal ViewWeather Baseline;
        internal WeatherGrid Grid;
        internal int Next;
        internal double SpentMs, StartedAt;
    }

    internal static void Configure(bool on, bool diag) { enabled = on; diagnostics = diag; }

    private static double Now => (double)Stopwatch.GetTimestamp() / Stopwatch.Frequency;

    private static void Stop(string label, Exception ex)
    {
        bool first = !stopped;
        stopped = true;
        try { End("the feature stopped"); } catch { }
        if (first) Api.LogFailure(label, ex);
    }

    // The sensors' provider over a finished lattice (pure apart from the
    // provider's own position conversion).
    internal static MissionWeather.Zones Provider(WeatherGrid g, double lat, double lon, ViewWeather baseline)
    {
        var spec = new MissionWeatherSpec { CentreLat = lat, CentreLon = lon, Baseline = baseline, Seed = 1, RadiusNm = LatticeRadiusNm };
        spec.Backdrop = new GridBackdrop(g, lat, lon, 0, 0);
        return new MissionWeather.Zones { Field = new MissionWeatherField(spec), Baseline = baseline, Time = () => 0 };
    }

    // A whole lattice at once, with the time it took (the review test's
    // measure of what Work spreads over frames).
    internal static WeatherGrid BuildNow(object model, double lat, double lon, DateTime at, string held, ViewWeather baseline, out double ms)
    {
        long start = Stopwatch.GetTimestamp();
        var g = BattleLattice.Make(lat, lon, at);
        for (int i = 0; i < g.Count; i++)
            BattleLattice.Put(g, i, LocalWeatherView.SampleLean(model, g.Lat0 + i / g.Cols * g.DLat, g.Lon0 + i % g.Cols * g.DLon, at, held, baseline));
        ms = (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;
        return g;
    }

    // Every 2 s of real time while a DCM battle's mission is loaded (MissionWeather.Step).
    internal static void Step(object ini, double now)
    {
        if (!enabled || stopped || !ZoneSensors.Live) return;
        try
        {
            if (!LocalWeatherView.BattleSampling(out object model, out DateTime at, out ViewWeather baseline, out string held, out int id))
            {
                End("the battle's view weather is not running");
                return;
            }
            if (!ReferenceEquals(ini, mission) || id != battleId)
            {
                End("another battle");
                double lat = double.TryParse(MetocService.IniValue(ini, "Environment", "MapCenterLatitude"), NumberStyles.Float, CultureInfo.InvariantCulture, out var a) ? a : double.NaN;
                double lon = double.TryParse(MetocService.IniValue(ini, "Environment", "MapCenterLongitude"), NumberStyles.Float, CultureInfo.InvariantCulture, out var o) ? o : double.NaN;
                if (double.IsNaN(lat) || double.IsNaN(lon)) return;
                mission = ini; battleId = id; centreLat = lat; centreLon = lon;
                nextReport = now + (diagnostics ? 30 : 300);
            }
            MissionWeather.Frame(centreLat, centreLon);
            framed = true;
            bool served = zones != null && servedAt == at;
            if (!served && (job == null || job.At != at))
                job = new Job { Model = model, At = at, Held = held, Baseline = baseline, Grid = BattleLattice.Make(centreLat, centreLon, at), StartedAt = now };
            if (zones != null && now >= nextReport)
            {
                nextReport = now + (diagnostics ? 30 : 300);
                Api.Log("battle zone sensors: " + ZoneSensors.Report() + "; " + SensorWeather.Report() + "; " + lattices + " lattice" + (lattices == 1 ? "" : "s") + " so far, the last made in " +
                        lastBuildMs.ToString("0.0", CultureInfo.InvariantCulture) + " ms of work over " + lastBuildSeconds.ToString("0.0", CultureInfo.InvariantCulture) + " s");
            }
        }
        catch (Exception ex) { Stop("battle zone sensors stopped; every sensor in a Dynamic Campaign Mod battle reads the game's one weather", ex); }
    }

    // Every frame (MissionWeather.Tick): a few lattice points inside the budget.
    internal static void Work()
    {
        var j = job;
        if (j == null || stopped) return;
        try
        {
            long start = Stopwatch.GetTimestamp();
            double budget = BudgetMs / 1000 * Stopwatch.Frequency;
            var g = j.Grid;
            int n = g.Count;
            while (j.Next < n)
            {
                int row = j.Next / g.Cols, col = j.Next % g.Cols;
                BattleLattice.Put(g, j.Next, LocalWeatherView.SampleLean(j.Model, g.Lat0 + row * g.DLat, g.Lon0 + col * g.DLon, j.At, j.Held, j.Baseline));
                j.Next++;
                // The clock is read every fourth point.
                if ((j.Next & 3) == 0 && Stopwatch.GetTimestamp() - start >= budget) break;
            }
            j.SpentMs += (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;
            if (j.Next < n) return;
            job = null;
            bool first = zones == null;
            zones = Provider(g, centreLat, centreLon, j.Baseline);
            servedAt = j.At;
            lattices++;
            lastBuildMs = j.SpentMs; lastBuildSeconds = Now - j.StartedAt;
            ZoneSensors.Provider = zones;
            if (first || diagnostics)
                Api.Log("battle zone sensors: battle " + battleId + ": sensors now read Dynamic Campaign Mod's weather where each check happens (" + Side + " x " + Side +
                        " points every " + SpacingNm.ToString("0", CultureInfo.InvariantCulture) + " nm around the map centre, for " + j.At.ToString("HH:mm'Z'", CultureInfo.InvariantCulture) +
                        "; made in " + j.SpentMs.ToString("0.0", CultureInfo.InvariantCulture) + " ms of work)");
        }
        catch (Exception ex) { Stop("battle zone sensors stopped; every sensor in a Dynamic Campaign Mod battle reads the game's one weather", ex); }
    }

    // Cheap when nothing runs (called every 2 s outside battles too).
    internal static void End(string why)
    {
        if (mission == null && zones == null && job == null && !framed) return;
        bool served = zones != null;
        if (served && ReferenceEquals(ZoneSensors.Provider, zones)) ZoneSensors.Provider = null;
        zones = null; job = null; mission = null; battleId = int.MinValue;
        if (framed) { MissionWeather.DropFrame(); framed = false; }
        if (served) Api.Log("battle zone sensors: closed (" + why + "); sensors read the game's one weather again");
    }
}
