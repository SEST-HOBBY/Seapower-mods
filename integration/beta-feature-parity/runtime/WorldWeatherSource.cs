using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;

namespace Sest.RuntimeFixes;

// Dynamic Campaign Mod's weather, read into the lattice MNO's world weather
// picture is painted from (WeatherPictureRules.cs). The weather itself is
// DCM's model with MNO's world climate and placed storms (WorldClimate.cs,
// WorldStorms.cs): this only reads it, so the picture, DCM's own layers, the
// battles and the readouts all tell of the same weather.
//
// One hour over the world is a quarter of a million samples, each a struct of
// a type this mod cannot name; a small compiled loop copies the nine fields
// the picture needs, where field-by-field reflection would take seconds.
// Every member is checked at Bind. No Unity and no Noesis: called from worker
// threads and from the review tests.
internal static class WorldWeatherSource
{
    private static readonly string[] Wanted = { "WindU", "WindV", "Cloud", "CloudIndex", "Rain", "Snow", "Thunderstorm", "HeavyRain", "Fog", "SeaState" };

    private static Assembly boundTo;
    private static Type modelType, boundsType, sampleType;
    private static MethodInfo grid, storms;
    private static FieldInfo gSamples, gRows, gCols, gLat, gLon, gStep, gUtc, mSeed;
    private static FieldInfo sNow, sKind, sId, pPoint, pWind, pGale, pLabel, oLat, oLon;
    private static FieldInfo[] box, one;
    private static Action<Array, float[][]> copy;

    internal static bool Bound => boundTo != null;

    // Throws on the first member that is not as reviewed.
    internal static void Bind(Assembly dcm)
    {
        if (ReferenceEquals(boundTo, dcm)) return;
        const string sim = "DynamicCampaignMod.Core.Sim.";
        modelType = dcm.GetType(sim + "WeatherModel", true);
        boundsType = dcm.GetType("DynamicCampaignMod.Core.Data.GeoBounds", true);
        sampleType = dcm.GetType(sim + "WeatherSample", true);
        var gridType = dcm.GetType(sim + "WeatherGrid", true);
        var point = dcm.GetType("DynamicCampaignMod.Core.Geo.GeoPoint", true);
        var report = dcm.GetType(sim + "StormReport", true);
        var stormPoint = dcm.GetType(sim + "StormPoint", true);
        grid = Api.Method(modelType, "Grid", gridType, boundsType, typeof(double), typeof(DateTime));
        storms = modelType.GetMethod("Storms", Api.All, null, new[] { typeof(DateTime), typeof(int) }, null) ?? throw new MissingMethodException(modelType.FullName, "Storms");
        if (!typeof(IEnumerable).IsAssignableFrom(storms.ReturnType)) throw new MissingMethodException(modelType.FullName, "Storms : a list");
        mSeed = F(modelType, "Seed", typeof(int));
        gSamples = F(gridType, "Samples", sampleType.MakeArrayType());
        gRows = F(gridType, "Rows", typeof(int)); gCols = F(gridType, "Cols", typeof(int));
        gLat = F(gridType, "LatMin", typeof(double)); gLon = F(gridType, "LonMin", typeof(double)); gStep = F(gridType, "StepDeg", typeof(double));
        gUtc = F(gridType, "Utc", typeof(DateTime));
        box = new[] { "latMin", "latMax", "lonMin", "lonMax" }.Select(n => F(boundsType, n, typeof(double))).ToArray();
        sId = F(report, "Id", typeof(string)); pLabel = F(stormPoint, "Label", typeof(string));
        sNow = F(report, "Now", stormPoint); sKind = F(report, "Kind", dcm.GetType(sim + "StormKind", true));
        pPoint = F(stormPoint, "Point", point); pWind = F(stormPoint, "WindKn", typeof(double)); pGale = F(stormPoint, "GaleRadiusNm", typeof(double));
        oLat = F(point, "Lat", typeof(double)); oLon = F(point, "Lon", typeof(double));
        copy = Compile(dcm);
        one = Wanted.Select(n => sampleType.GetField(n, Api.All)).ToArray();
        boundTo = dcm;
    }

    private static FieldInfo F(Type type, string name, Type shape)
    {
        var f = type.GetField(name, Api.All);
        if (f == null || f.IsStatic || f.FieldType != shape) throw new MissingFieldException(type.FullName, name);
        return f;
    }

    // for (i...) { ref sample = ref samples[i]; into[k][i] = (float)sample.<Wanted[k]>; }
    private static Action<Array, float[][]> Compile(Assembly dcm)
    {
        var dm = new DynamicMethod("sest_weather_samples", typeof(void), new[] { typeof(Array), typeof(float[][]) }, dcm.ManifestModule, true);
        var il = dm.GetILGenerator();
        var samples = il.DeclareLocal(sampleType.MakeArrayType());
        var at = il.DeclareLocal(sampleType.MakeByRefType());
        var i = il.DeclareLocal(typeof(int));
        var into = Wanted.Select(_ => il.DeclareLocal(typeof(float[]))).ToArray();
        il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Castclass, sampleType.MakeArrayType()); il.Emit(OpCodes.Stloc, samples);
        for (int k = 0; k < into.Length; k++) { il.Emit(OpCodes.Ldarg_1); il.Emit(OpCodes.Ldc_I4, k); il.Emit(OpCodes.Ldelem_Ref); il.Emit(OpCodes.Stloc, into[k]); }
        var next = il.DefineLabel(); var test = il.DefineLabel();
        il.Emit(OpCodes.Ldc_I4_0); il.Emit(OpCodes.Stloc, i); il.Emit(OpCodes.Br, test);
        il.MarkLabel(next);
        il.Emit(OpCodes.Ldloc, samples); il.Emit(OpCodes.Ldloc, i); il.Emit(OpCodes.Ldelema, sampleType); il.Emit(OpCodes.Stloc, at);
        for (int k = 0; k < into.Length; k++)
        {
            var f = sampleType.GetField(Wanted[k], Api.All) ?? throw new MissingFieldException(sampleType.FullName, Wanted[k]);
            if (f.FieldType != typeof(double) && f.FieldType != typeof(bool) && f.FieldType != typeof(int)) throw new MissingFieldException(sampleType.FullName, Wanted[k] + " : a number");
            il.Emit(OpCodes.Ldloc, into[k]); il.Emit(OpCodes.Ldloc, i);
            il.Emit(OpCodes.Ldloc, at); il.Emit(OpCodes.Ldfld, f); il.Emit(OpCodes.Conv_R4);
            il.Emit(OpCodes.Stelem_R4);
        }
        il.Emit(OpCodes.Ldloc, i); il.Emit(OpCodes.Ldc_I4_1); il.Emit(OpCodes.Add); il.Emit(OpCodes.Stloc, i);
        il.MarkLabel(test);
        il.Emit(OpCodes.Ldloc, i); il.Emit(OpCodes.Ldloc, samples); il.Emit(OpCodes.Ldlen); il.Emit(OpCodes.Conv_I4); il.Emit(OpCodes.Blt, next);
        il.Emit(OpCodes.Ret);
        return (Action<Array, float[][]>)dm.CreateDelegate(typeof(Action<Array, float[][]>));
    }

    // A WeatherGrid DCM made for this hour, with the storms of its model.
    internal static WeatherLattice Read(object weatherGrid, object model)
    {
        int rows = (int)gRows.GetValue(weatherGrid), cols = (int)gCols.GetValue(weatherGrid);
        var utc = (DateTime)gUtc.GetValue(weatherGrid);
        var g = new WeatherLattice((double)gLat.GetValue(weatherGrid), (double)gLon.GetValue(weatherGrid), (double)gStep.GetValue(weatherGrid), rows, cols, utc, (int)mSeed.GetValue(model));
        int n = rows * cols;
        float[] index = new float[n], rain = new float[n], thunder = new float[n], heavy = new float[n];
        copy((Array)gSamples.GetValue(weatherGrid), new[] { g.U, g.V, g.Cloud, index, rain, g.Snow, thunder, heavy, g.Fog, g.Sea });
        for (int i = 0; i < n; i++)
        {
            // The cover DCM's own cloud layer shows: at least its class.
            g.Cloud[i] = Math.Min(1, Math.Max(g.Cloud[i], (index[i] + 0.5f) / 8));
            bool wet = rain[i] > 0 || g.Snow[i] > 0;
            g.Wet[i] = !wet ? 0 : thunder[i] > 0 ? 3 : heavy[i] > 0 ? 2 : 1;
        }
        foreach (object s in (IEnumerable)storms.Invoke(model, new object[] { utc, 0 }))
        {
            object now = sNow.GetValue(s), at = pPoint.GetValue(now);
            double wind = (double)pWind.GetValue(now), gale = (double)pGale.GetValue(now);
            bool tropical = Convert.ToInt32(sKind.GetValue(s), CultureInfo.InvariantCulture) == 0;
            // DCM's wind falls with the square root of the distance from the core.
            double core = wind > 34 && gale > 0 ? Math.Max(15, Math.Min(90, gale * 34 / wind * 34 / wind)) : 30;
            g.Storms.Add(new PictureStorm
            {
                Lat = (double)oLat.GetValue(at), Lon = (double)oLon.GetValue(at), WindKn = wind, Tropical = tropical,
                CoreNm = core, OuterNm = Math.Max(180, Math.Min(450, core * 10)),
            });
        }
        WeatherPictureRules.JoinSeam(g);
        return g;
    }

    // What DCM says of one place: its cloud class (0..8), 0 dry to 3 thunder, snow, fog.
    internal static void SkyOf(object sample, out int cloudIndex, out int wet, out bool snow, out bool fog)
    {
        bool Is(int k) => Convert.ToDouble(one[k].GetValue(sample), CultureInfo.InvariantCulture) > 0;
        cloudIndex = Convert.ToInt32(one[3].GetValue(sample), CultureInfo.InvariantCulture);
        snow = Is(5); fog = Is(8);
        wet = !Is(4) && !snow ? 0 : Is(6) ? 3 : Is(7) ? 2 : 1;
    }

    // One hour of a model over a box.
    internal static WeatherLattice Sample(object model, double south, double north, double west, double east, double step, DateTime utc)
    {
        var b = Activator.CreateInstance(boundsType);
        box[0].SetValue(b, south); box[1].SetValue(b, north); box[2].SetValue(b, west); box[3].SetValue(b, east);
        return Read(grid.Invoke(model, new object[] { b, step, DateTime.SpecifyKind(utc, DateTimeKind.Utc) }), model);
    }

    // A storm for a mission it may cross (MissionStorm.Draw): the one nearest the
    // place at the mission's time, or in the days about it when none is there
    // that day; null when the season has none of gale force within
    // MissionStorm.NearNm in all of them.
    internal const int StormDays = 5;

    internal static MissionStorm.Found SeasonStorm(object model, double lat, double lon, DateTime utc)
    {
        for (int k = 0; k <= 2 * StormDays; k++)
        {
            int days = (k + 1) / 2 * (k % 2 == 1 ? 1 : -1);
            if (NearestStorm(model, lat, lon, utc.AddDays(days)) is MissionStorm.Found found) { found.DaysOff = days; return found; }
        }
        return null;
    }

    // The nearest at one time, with where it is going (its place six hours on).
    internal static MissionStorm.Found NearestStorm(object model, double lat, double lon, DateTime utc)
    {
        utc = DateTime.SpecifyKind(utc, DateTimeKind.Utc);
        const double hours = 6;
        var later = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (object s in (IEnumerable)storms.Invoke(model, new object[] { utc.AddHours(hours), 0 })) if (sId.GetValue(s) is string id) later[id] = sNow.GetValue(s);
        MissionStorm.Found best = null;
        foreach (object s in (IEnumerable)storms.Invoke(model, new object[] { utc, 0 }))
        {
            object now = sNow.GetValue(s), at = pPoint.GetValue(now);
            double wind = (double)pWind.GetValue(now), la = (double)oLat.GetValue(at), lo = (double)oLon.GetValue(at);
            double far = StormMapGeometry.DistanceNm(lat, lon, la, lo);
            if (!(wind >= 34) || far > MissionStorm.NearNm || best != null && far >= best.DistanceNm) continue;
            if (!(sId.GetValue(s) is string id) || !later.TryGetValue(id, out object then)) continue;   // it will not last the mission
            object to = pPoint.GetValue(then);
            double north = ((double)oLat.GetValue(to) - la) * 60, east = StormSidecar.LonStep(lo, (double)oLon.GetValue(to)) * 60 * Math.Cos(la * Math.PI / 180);
            bool tropical = Convert.ToInt32(sKind.GetValue(s), CultureInfo.InvariantCulture) == 0;
            string label = pLabel.GetValue(now) as string ?? "";
            int hpa = label.IndexOf(" hPa", StringComparison.Ordinal);
            if (hpa > 0) label = label.Substring(0, Math.Max(0, label.LastIndexOf(' ', hpa - 1)));   // "Gale 978 hPa": a low has no name
            best = new MissionStorm.Found
            {
                Name = label.Length == 0 ? null : label, Tropical = tropical, South = la < 0, WindKn = wind, GaleNm = (double)pGale.GetValue(now), DistanceNm = far,
                TowardDeg = MissionWeatherField.Norm(Math.Atan2(east, north) * 180 / Math.PI), SpeedKn = Math.Sqrt(east * east + north * north) / hours,
                Snow = !tropical && Cold(model, lat, lon, la, lo, utc),
            };
        }
        return best;
    }

    // Whether what falls between a storm and the mission falls as snow.
    private static bool Cold(object model, double lat, double lon, double stormLat, double stormLon, DateTime utc)
    {
        int snow = 0, rain = 0;
        double step = StormSidecar.LonStep(lon, stormLon);
        double c = Math.Cos(lat * Math.PI / 180);
        var b = Activator.CreateInstance(boundsType);
        box[0].SetValue(b, Math.Max(-89, Math.Min(lat, stormLat) - 1)); box[1].SetValue(b, Math.Min(89, Math.Max(lat, stormLat) + 1));
        box[2].SetValue(b, Math.Min(lon, lon + step) - 1 / Math.Max(0.1, c)); box[3].SetValue(b, Math.Max(lon, lon + step) + 1 / Math.Max(0.1, c));
        foreach (object s in (Array)gSamples.GetValue(grid.Invoke(model, new object[] { b, 1.0, utc })))
        {
            if ((bool)one[5].GetValue(s)) snow++; else if ((bool)one[4].GetValue(s)) rain++;
        }
        return snow > rain;
    }

    // DCM's model for a theatre over the whole world, date line to date line.
    internal static object WorldModel(object theatre, int seed)
    {
        var b = Activator.CreateInstance(boundsType);
        box[0].SetValue(b, -85.0); box[1].SetValue(b, 85.0); box[2].SetValue(b, -180.0); box[3].SetValue(b, 180.0);
        var ctor = modelType.GetConstructor(new[] { theatre.GetType(), typeof(int), boundsType }) ?? throw new MissingMethodException("WeatherModel(WeatherTheatre, int, GeoBounds)");
        return ctor.Invoke(new[] { theatre, (object)seed, b });
    }
}
