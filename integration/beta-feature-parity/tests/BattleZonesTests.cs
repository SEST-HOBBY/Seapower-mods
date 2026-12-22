using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;

// Zoned weather for the sensors in Dynamic Campaign Mod battles
// (runtime/BattleZones.cs) against the real Dynamic Campaign Mod weather
// model, under Mono, no Unity: the lattice made from the Hormuz test
// campaign's model with Cyclone DARYA placed gives each place the weather
// LocalWeatherView.Sample gives it (what the battle's view shows there), so a
// group inside the storm and one outside it read different weather at the
// same minute; and what making a lattice costs on that model and on GCO's
// world model. Nothing here runs a game method (that needs Unity).
//   mono BattleZonesTests.exe <flat refs> SEST.RuntimeFixes.dll DynamicCampaignMod.dll <sest-test-hormuz-weather folder> [GCO campaign.json]
static class BattleZonesTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception("FAILED: " + why); }
    static object Get(object value, string field)
    {
        Type t = value as Type ?? value.GetType();
        var f = t.GetField(field, All) ?? throw new MissingFieldException(t.FullName, field);
        return f.GetValue(value is Type ? null : value);
    }
    static object Call(object target, string name, Type[] types, params object[] args)
    {
        Type t = target as Type ?? target.GetType();
        var m = (types == null ? t.GetMethod(name, All) : t.GetMethod(name, All, null, types, null)) ?? throw new MissingMethodException(t.FullName, name);
        try { return m.Invoke(target is Type ? null : target, args); }
        catch (TargetInvocationException e) { throw e.InnerException; }
    }
    static string N(double v, string f = "0.0") => v.ToString(f, CultureInfo.InvariantCulture);

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        var rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        var dcm = Assembly.LoadFrom(Path.GetFullPath(args[2]));
        string folder = Path.GetFullPath(args[3]);
        string gco = args.Length > 4 ? Path.GetFullPath(args[4]) : null;
        var game = Assembly.LoadFrom(Path.Combine(refs, "Seapower-Scripts.dll"));
        var console = Console.Out;
        Console.SetOut(new StringWriter());

        Type T(string n) => rt.GetType("Sest.RuntimeFixes." + n, true);
        var ws = T("WorldStorms"); var lv = T("LocalWeatherView"); var bz = T("BattleZones"); var vwType = T("ViewWeather");
        Call(ws, "Start", new[] { typeof(Assembly), typeof(bool), typeof(bool) }, null, false, false);
        Check((bool)Call(lv, "Bind", new[] { typeof(Assembly) }, game), "LocalWeatherView binds the game and Dynamic Campaign Mod");
        foreach (var name in new[] { "SampleLean", "BattleSampling" }) Check(lv.GetMethod(name, All) != null, "LocalWeatherView." + name + " is there for BattleZones");

        var defType = dcm.GetType("DynamicCampaignMod.Core.Data.CampaignDefinition", true);
        var modelType = dcm.GetType("DynamicCampaignMod.Core.Sim.WeatherModel", true);
        object Load(string file) => Call(defType, "Load", new[] { typeof(string) }, file);
        object def = Load(Path.Combine(folder, "campaign.json"));
        object model = Call(modelType, "For", new[] { defType, typeof(int) }, def, 4242);
        var forces = ((IEnumerable)Get(def, "forces")).Cast<object>().ToDictionary(f => (string)Get(f, "name"), f => (double[])Get(f, "at"));
        double[] gd = forces["Group D - inside DARYA"], ge = forces["Group E - outside DARYA"];
        var at = new DateTime(2028, 1, 15, 8, 0, 0, DateTimeKind.Utc);
        object baseline = Activator.CreateInstance(vwType);
        vwType.GetField("SeaState", All).SetValue(baseline, 4); vwType.GetField("Wind", All).SetValue(baseline, "S");

        // The lattice around a battle between the two groups.
        double cLat = (gd[0] + ge[0]) / 2, cLon = (gd[1] + ge[1]) / 2;
        var build = bz.GetMethod("BuildNow", All);
        object[] a = { model, cLat, cLon, at, "overcast", baseline, 0.0 };
        build.Invoke(null, a);                 // the model's first use of this time builds its day
        a[6] = 0.0;
        object grid = build.Invoke(null, a);
        double ms = (double)a[6];
        int count = (int)grid.GetType().GetProperty("Count", All).GetValue(grid);
        Check(count == 51 * 51, "the lattice is 51 x 51 points");
        var sampleGrid = grid.GetType().GetMethod("Sample", All);
        var gsWeather = sampleGrid.ReturnType.GetField("Weather", All);
        object At(double lat, double lon) => gsWeather.GetValue(sampleGrid.Invoke(grid, new object[] { lat, lon, 0.0 }));
        object Direct(double lat, double lon) => Call(lv, "SampleLean", null, model, lat, lon, at, "overcast", baseline);
        string S(object w) => w.ToString();
        int Sea(object w) => (int)Get(w, "SeaState");
        bool Rain(object w) => (bool)Get(w, "Rain");

        object d = At(gd[0], gd[1]), e = At(ge[0], ge[1]);
        Check(Rain(d) && Sea(d) >= 7 && !Rain(e) && Sea(e) <= 5, "at the same minute the lattice gives Group D the cyclone (" + S(d) + ") and Group E, outside it, fair weather (" + S(e) + ")");
        Check(Math.Abs(Sea(d) - Sea(Direct(gd[0], gd[1]))) <= 1 && Rain(Direct(gd[0], gd[1])) && Math.Abs(Sea(e) - Sea(Direct(ge[0], ge[1]))) <= 1 && !Rain(Direct(ge[0], ge[1])),
              "as Dynamic Campaign Mod's model itself gives them (" + S(Direct(gd[0], gd[1])) + " / " + S(Direct(ge[0], ge[1])) + ")");
        // Every lattice point holds the model's own weather there; between points it stays within a sea state.
        double lat0 = (double)Get(grid, "Lat0"), lon0 = (double)Get(grid, "Lon0"), dLat = (double)Get(grid, "DLat"), dLon = (double)Get(grid, "DLon");
        int same = 0, n = 0, close = 0, m = 0, rainSame = 0;
        for (int r = 0; r < 51; r += 5)
            for (int c = 0; c < 51; c += 5, n++)
            {
                object w = At(lat0 + r * dLat, lon0 + c * dLon), x = Direct(lat0 + r * dLat, lon0 + c * dLon);
                if (Sea(w) == Sea(x) && Rain(w) == Rain(x) && (bool)Get(w, "Fog") == (bool)Get(x, "Fog") && (bool)Get(w, "Lightning") == (bool)Get(x, "Lightning") && (string)Get(w, "Wind") == (string)Get(x, "Wind")) same++;
            }
        for (int r = 0; r < 50; r += 3)
            for (int c = 0; c < 50; c += 3, m++)
            {
                object w = At(lat0 + (r + 0.5) * dLat, lon0 + (c + 0.5) * dLon), x = Direct(lat0 + (r + 0.5) * dLat, lon0 + (c + 0.5) * dLon);
                if (Math.Abs(Sea(w) - Sea(x)) <= 1) close++;
                if (Rain(w) == Rain(x)) rainSame++;
            }
        Check(same == n, "every lattice point holds the model's own weather there (" + same + "/" + n + ")");
        Check(close == m && rainSame >= m * 0.97, "half-way between points the sea state is within one of the model's and the rain agrees (" + close + "/" + m + ", rain " + rainSame + "/" + m + ")");
        Console.SetOut(console);
        Console.WriteLine("cost: a battle lattice (2,601 points) from the Hormuz model with Cyclone DARYA: " + N(ms) + " ms of work, spread over frames at " +
                          N((double)bz.GetField("BudgetMs", All).GetRawConstantValue(), "0.0#") + " ms a frame");
        Check(ms < 2000, "a lattice in under 2 s of work in all on this machine (" + N(ms) + " ms)");

        if (gco != null)
        {
            object gdef = Load(gco);
            object gmodel = Call(modelType, "For", new[] { defType, typeof(int) }, gdef, 4242);
            var t0 = new DateTime(2028, 9, 10, 12, 0, 0, DateTimeKind.Utc);
            double sum = 0, max = 0;
            foreach (var p in new[] { new[] { 60.0, -20.0 }, new[] { 15.0, 135.0 }, new[] { -35.0, 150.0 }, new[] { 74.0, 40.0 } })
                for (int k = 0; k < 3; k++)
                {
                    object[] b = { gmodel, p[0], p[1], t0.AddMinutes(10 * k), "overcast", baseline, 0.0 };
                    build.Invoke(null, b);
                    sum += (double)b[6]; max = Math.Max(max, (double)b[6]);
                }
            Console.WriteLine("cost: on GCO's world model, a battle lattice " + N(sum / 12) + " ms of work on average, " + N(max) + " ms at worst (12 lattices at four places, new 10-minute steps included)");
            Check(sum / 12 < 2000, "a GCO lattice in under 2 s of work on average (" + N(sum / 12) + " ms)");
        }
        else Check(true, "GCO campaign.json not given");
        Console.WriteLine("Battle zone sensors: " + checks + " checks passed against Dynamic Campaign Mod " + dcm.GetName().Version.ToString(3) +
                          " (the lattice from the real model: a group inside Cyclone DARYA and one outside it read different weather at the same minute; lattice points and mid-points against the model; cost); no Unity, no PC gameplay claim.");
    }
}
