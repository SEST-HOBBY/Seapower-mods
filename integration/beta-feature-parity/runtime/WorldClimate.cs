using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using AnchorChain;

namespace Sest.RuntimeFixes;

// World weather for Dynamic Campaign Mod (the reviewed images in
// data/dcm-images.json; 1.0.4 and 1.0.5 have the same weather code). DCM has
// two weather theatres, Western Pacific and North Atlantic, and gives each
// campaign one (WeatherTheatre.Of: campaign.json "weather", else the centre
// of its bounds). A campaign that spans the world, Global Command Operations,
// gets the Pacific one, so outside 75E-135W every sea had DCM's flat default
// (4 kn from the west, 60 % cloud) and only Pacific cyclones existed.
//
// A campaign folder that holds sest-climate.json beside campaign.json
// (ClimateSidecar.cs) now gets a world theatre instead: one postfix on
// WeatherTheatre.Of(CampaignDefinition) returns, for that definition, a
// WeatherTheatre built once from
//   - DCM's own Pacific and Atlantic regions, basins and land boxes (the
//     file's "include"), used by reference, never changed;
//   - the file's regions, cyclone basins, land boxes, steering and fallback;
// every region and land box placed in the campaign's longitude frame
// (DCM's GeoBounds.Continuous: within 180 degrees of the bounds' centre),
// with copies 360 degrees apart where a region reaches across the frame's
// edge, and every cyclone box moved into the frame and clipped to it.
// Everything downstream is DCM's own code: WeatherModel.For keys its model
// cache by the theatre's Id (the file's "id"), so the world theatre gets its
// own model, seed and storms; the climate field, lows, gales, cyclones,
// battle [Environment], deck and route rules, the weather layer and the
// storm list all read it. Placed storms (WorldStorms) and the local battle
// weather (LocalWeatherView) work on top unchanged.
//
// campaign.json is not changed (DCM rejects an unknown "weather" value), and
// a campaign without the sidecar is untouched. WorldClimate=0 in [Runtime]
// turns it off: the campaign's weather is then DCM's own again (a new model,
// so the hour-to-hour weather differs, as it would with another seed).
// Fail-safe: hash-locked to the reviewed DCM images, every member checked at
// bind, a rejected file logged once and ignored, and any fault while building
// a theatre stops the feature with one log line, after which every campaign
// gets DCM's own theatre.
internal static class WorldClimate
{
    private const string HarmonyId = "io.github.sest-hobby.world-climate";
    private const string Retained = "Dynamic Campaign Mod's own weather theatres retained";

    private sealed class Holder { internal object Theatre; }

    internal static bool Diagnostics;
    private static bool waiting, bound, installed, stopped;
    // Bound to DCM and not stopped: Build works (MissionWeather.cs uses it).
    internal static bool Ready => bound && !stopped;
    private static double nextBind;
    private static double Now => (double)Stopwatch.GetTimestamp() / Stopwatch.Frequency;
    private static readonly object gate = new object();
    // Per definition object: the world theatre, or null for DCM's own.
    private static readonly ConditionalWeakTable<object, Holder> definitions = new ConditionalWeakTable<object, Holder>();
    // Built theatres by sidecar path, file time and frame; one instance each,
    // so every definition of the same campaign shares one model.
    private static readonly Dictionary<string, object> theatres = new Dictionary<string, object>(StringComparer.Ordinal);
    private static readonly HashSet<string> logged = new HashSet<string>(StringComparer.Ordinal);

    private static Type theatreType, regionType, basinType, definitionType, boundsType, regimeType, boxType, landType;
    private static MethodInfo of, check;
    private static ConstructorInfo regionNew, theatreNew, basinNew;
    private static FieldInfo filePath, defBounds, lonMin, lonMax;
    private static FieldInfo tId, tName, tRegions, tFallback, tRidgeN, tWesterlyN, tRidgeS, tWesterlyS, tBasins, tLand, tDefault, tPacific, tAtlantic;
    private static FieldInfo rName, rLatMin, rLatMax, rLonMin, rLonMax, rFeather, rPriority, rRegimes;
    private static FieldInfo[] rFields;
    private static FieldInfo bId, bWord, bSouth, bSeasonStart, bCount, bBoxes, bCoolLat, bRecurve, bShare, bNames;

    // DCM's ClimateRegion field for each ClimateSidecar.Fields entry.
    private static readonly string[] RegionFields = { "From", "Kn", "Var", "Rain", "Thunder", "Snow", "Fog", "Cloud", "Slp", "Lows", "Gales" };

    // From RuntimeFixesMod, after the native image check. Never throws.
    // Binding is lazy, as WorldStorms: now if DCM is loaded, else when its
    // assembly loads, with a poll from GameMain.Update every 2 s as fallback.
    internal static void Start(Assembly native, bool diagnostics)
    {
        Diagnostics = diagnostics;
        try
        {
            if (TryBind()) return;
            waiting = true;
            AppDomain.CurrentDomain.AssemblyLoad += Loaded;
            Api.Postfix(Api.Method(Api.Type(native, "SeaPower.GameMain"), "Update", typeof(void)), typeof(WorldClimate), nameof(Poll), HarmonyId + ".bootstrap");
            Api.Log("world climate awaiting Dynamic Campaign Mod");
        }
        catch (Exception ex) { Stop("world climate unavailable; " + Retained, ex); }
    }

    private static void Loaded(object sender, AssemblyLoadEventArgs args)
    {
        try
        {
            if (waiting && args.LoadedAssembly.GetType("DynamicCampaignMod.Game.Session.CampaignSession", false) != null) { nextBind = 0; Poll(); }
        }
        catch (Exception ex) { Stop("world climate unavailable; " + Retained, ex); }
    }

    internal static void Poll()
    {
        if (!waiting || stopped || Now < nextBind) return;
        nextBind = Now + 2;
        try { TryBind(); }
        catch (Exception ex) { Stop("world climate unavailable; " + Retained, ex); }
    }

    private static bool TryBind()
    {
        var a = DcmAttach.Find("DynamicCampaignMod.Game.Session.CampaignSession");
        if (a == null) return false;
        waiting = false;
        AppDomain.CurrentDomain.AssemblyLoad -= Loaded;
        if (Bind(a)) Install();
        return true;
    }

    // Never throws. Built theatres stay with the models DCM already made from
    // them; every later WeatherTheatre.Of returns DCM's own theatre, so a
    // campaign loaded after this point gets DCM's model for it.
    private static void Stop(string label, Exception ex)
    {
        bool first;
        lock (gate) { first = !stopped; stopped = true; waiting = false; }
        if (first) Api.LogFailure(label, ex);
    }

    private static void Member(string name, bool ok)
    {
        if (Diagnostics) Api.Log("world climate bind: " + name + (ok ? " ok" : " MISSING"));
        if (!ok) throw new MissingMemberException("captured " + name);
    }
    private static FieldInfo F(Type t, string name, Type expected, bool isStatic = false)
    {
        var f = t.GetField(name, Api.All);
        Member(t.Name + "." + name + " : " + expected.Name, f != null && f.IsStatic == isStatic && f.FieldType == expected);
        return f;
    }

    // Hash-locked, all members checked; false (one log line) on any mismatch.
    internal static bool Bind(Assembly a)
    {
        try
        {
            using (var sha = SHA256.Create())
            using (var stream = File.OpenRead(BetaAssemblyPolicy.OriginalLocation(a)))
                if (DcmImages.Refusal(BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant(), "world climate") is string refused)
                    throw new InvalidOperationException(refused);
            const string sim = "DynamicCampaignMod.Core.Sim.";
            theatreType = a.GetType(sim + "WeatherTheatre", true);
            regionType = a.GetType(sim + "ClimateRegion", true);
            basinType = a.GetType(sim + "TropicalBasin", true);
            definitionType = a.GetType("DynamicCampaignMod.Core.Data.CampaignDefinition", true);
            boundsType = a.GetType("DynamicCampaignMod.Core.Data.GeoBounds", true);
            regimeType = typeof(ValueTuple<int, int, string>);
            boxType = typeof(ValueTuple<double, double, double, double, double[]>);
            landType = typeof(ValueTuple<double, double, double, double>);

            of = theatreType.GetMethod("Of", Api.All, null, new[] { definitionType }, null);
            Member("WeatherTheatre.Of(CampaignDefinition) : WeatherTheatre", of != null && of.IsStatic && of.ReturnType == theatreType);
            check = regionType.GetMethod("Check", Api.All, null, Type.EmptyTypes, null);
            Member("ClimateRegion.Check() : Void", check != null && !check.IsStatic && check.ReturnType == typeof(void));
            // Instance constructors only: WeatherTheatre also has a static one.
            const BindingFlags instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            regionNew = regionType.GetConstructor(instance, null, new[] { typeof(string), typeof(double), typeof(double), typeof(double), typeof(double), typeof(double), typeof(double) }, null);
            Member("ClimateRegion(string, 6 x double)", regionNew != null);
            theatreNew = theatreType.GetConstructor(instance, null, Type.EmptyTypes, null);
            basinNew = basinType.GetConstructor(instance, null, Type.EmptyTypes, null);
            Member("WeatherTheatre() and TropicalBasin() constructors", theatreNew != null && basinNew != null);

            filePath = F(definitionType, "FilePath", typeof(string));
            defBounds = F(definitionType, "bounds", boundsType);
            lonMin = F(boundsType, "lonMin", typeof(double)); lonMax = F(boundsType, "lonMax", typeof(double));

            tId = F(theatreType, "Id", typeof(string)); tName = F(theatreType, "Name", typeof(string));
            tRegions = F(theatreType, "Regions", regionType.MakeArrayType()); tFallback = F(theatreType, "Fallback", regionType);
            tRidgeN = F(theatreType, "RidgeN", typeof(double[])); tWesterlyN = F(theatreType, "WesterlyN", typeof(double[]));
            tRidgeS = F(theatreType, "RidgeS", typeof(double[])); tWesterlyS = F(theatreType, "WesterlyS", typeof(double[]));
            tBasins = F(theatreType, "Basins", basinType.MakeArrayType()); tLand = F(theatreType, "Land", landType.MakeArrayType());
            tDefault = F(theatreType, "DefaultBounds", boundsType);
            tPacific = F(theatreType, "Pacific", theatreType, true); tAtlantic = F(theatreType, "Atlantic", theatreType, true);

            rName = F(regionType, "Name", typeof(string));
            rLatMin = F(regionType, "LatMin", typeof(double)); rLatMax = F(regionType, "LatMax", typeof(double));
            rLonMin = F(regionType, "LonMin", typeof(double)); rLonMax = F(regionType, "LonMax", typeof(double));
            rFeather = F(regionType, "Feather", typeof(double)); rPriority = F(regionType, "Priority", typeof(double));
            rRegimes = F(regionType, "Regimes", regimeType.MakeArrayType());
            rFields = RegionFields.Select(n => F(regionType, n, typeof(double[]))).ToArray();

            bId = F(basinType, "Id", typeof(string)); bWord = F(basinType, "Word", typeof(string));
            bSouth = F(basinType, "South", typeof(bool)); bSeasonStart = F(basinType, "SeasonStart", typeof(int));
            bCount = F(basinType, "Count", typeof(double[])); bBoxes = F(basinType, "Boxes", boxType.MakeArrayType());
            bCoolLat = F(basinType, "CoolLat", typeof(double[])); bRecurve = F(basinType, "Recurve", typeof(double[]));
            bShare = F(basinType, "TyphoonShare", typeof(double)); bNames = F(basinType, "Names", typeof(string[]));

            // DCM's own theatres must read as reviewed: two theatres, every
            // region with 12 months of every field.
            foreach (var t in new[] { tPacific.GetValue(null), tAtlantic.GetValue(null) })
                Member("WeatherTheatre." + tId.GetValue(t) + " regions", ((Array)tRegions.GetValue(t)).Cast<object>().All(r => rFields.All(f => (f.GetValue(r) as double[])?.Length == 12)));
            bound = true;
            if (Diagnostics) Api.Log("world climate bind: all members of the reviewed Dynamic Campaign Mod bound");
            return true;
        }
        catch (Exception ex)
        {
            bound = false;
            Stop("world climate unavailable; " + Retained, ex);
            return false;
        }
    }

    internal static void Install()
    {
        if (!bound || installed || stopped) return;
        try
        {
            Api.Postfix(of, typeof(WorldClimate), nameof(AfterOf), HarmonyId);
            installed = true;
            Api.Log("world climate installed: campaigns with " + ClimateSidecar.FileName + " beside campaign.json get a world weather theatre " +
                    "(Dynamic Campaign Mod's Pacific and Atlantic regions plus the file's); other campaigns unchanged" + (Diagnostics ? "; diagnostics on" : ""));
        }
        catch (Exception ex) { Stop("world climate unavailable; " + Retained, ex); }
    }

    // Postfix on WeatherTheatre.Of(CampaignDefinition definition).
    internal static void AfterOf(object __0, ref object __result)
    {
        if (stopped || !installed || __0 == null) return;
        try
        {
            var theatre = TheatreFor(__0);
            if (theatre != null) __result = theatre;
        }
        catch (Exception ex) { Stop("world climate stopped; " + Retained, ex); }
    }

    // The definition's world theatre, decided once per definition object;
    // null when its folder has no sidecar or the sidecar is rejected (logged
    // once per file). A definition without a FilePath is not remembered.
    internal static object TheatreFor(object definition)
    {
        lock (gate) if (definitions.TryGetValue(definition, out var held)) return held.Theatre;
        string path = filePath.GetValue(definition) as string;
        if (string.IsNullOrEmpty(path)) return null;
        object theatre = null;
        string file = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path)) ?? "", ClimateSidecar.FileName);
        var bounds = defBounds.GetValue(definition);
        if (bounds != null && File.Exists(file))
        {
            double lo = (double)lonMin.GetValue(bounds), hi = (double)lonMax.GetValue(bounds);
            string key = file + "|" + File.GetLastWriteTimeUtc(file).Ticks.ToString(CultureInfo.InvariantCulture) + "|" +
                         lo.ToString("R", CultureInfo.InvariantCulture) + "|" + hi.ToString("R", CultureInfo.InvariantCulture);
            lock (gate) theatres.TryGetValue(key, out theatre);
            if (theatre == null)
            {
                string text = null, error = null;
                try { text = File.ReadAllText(file); }
                catch (Exception ex) { error = ex.GetType().Name + ": " + ex.Message; }
                var spec = text == null ? null : ClimateSidecar.Parse(text, out error);
                if (spec == null)
                {
                    bool first;
                    lock (gate) first = logged.Add(key);
                    if (first) Api.Log("world climate: " + file + " not used (" + error + "); the campaign keeps Dynamic Campaign Mod's own weather");
                }
                else
                {
                    var built = Build(spec, ClimateSidecar.Centre(lo, hi), out string summary);
                    bool first;
                    lock (gate)
                    {
                        if (!theatres.TryGetValue(key, out theatre)) { theatres[key] = built; theatre = built; }
                        first = logged.Add(key);
                    }
                    if (first) Api.Log("world climate: " + file + " gives the campaign " + summary);
                }
            }
        }
        lock (gate)
        {
            if (definitions.TryGetValue(definition, out var held)) return held.Theatre;
            definitions.Add(definition, new Holder { Theatre = theatre });
        }
        return theatre;
    }

    // A new WeatherTheatre for the frame around centre. Throws on any fault
    // (the caller stops the feature); never changes DCM's own objects.
    internal static object Build(ClimateSpec spec, double centre, out string summary)
    {
        var included = new List<object>();
        if (spec.Pacific) included.Add(tPacific.GetValue(null));
        if (spec.Atlantic) included.Add(tAtlantic.GetValue(null));
        var regions = new List<object>();
        int dcmRegions = 0, copies = 0;
        foreach (var t in included)
            foreach (var r in (Array)tRegions.GetValue(t))
            {
                dcmRegions++;
                foreach (double s in ClimateSidecar.Shifts((double)rLonMin.GetValue(r), (double)rLonMax.GetValue(r), (double)rFeather.GetValue(r), centre))
                {
                    if (s == 0) { regions.Add(r); continue; }
                    regions.Add(Region((string)rName.GetValue(r), (double)rLatMin.GetValue(r), (double)rLatMax.GetValue(r),
                        (double)rLonMin.GetValue(r) + s, (double)rLonMax.GetValue(r) + s, (double)rFeather.GetValue(r), (double)rPriority.GetValue(r),
                        rFields.Select(f => (double[])f.GetValue(r)).ToArray(), (Array)rRegimes.GetValue(r)));
                    copies++;
                }
            }
        foreach (var r in spec.Regions)
        {
            var shifts = ClimateSidecar.Shifts(r.LonMin, r.LonMax, r.Feather, centre);
            foreach (double s in shifts)
                regions.Add(Region(r.Name, r.LatMin, r.LatMax, r.LonMin + s, r.LonMax + s, r.Feather, r.Priority,
                    r.Fields.Select(a => (double[])a.Clone()).ToArray(), Regimes(r)));
            copies += Math.Max(0, shifts.Count - 1);
        }

        var basins = new List<object>();
        foreach (var t in included)
            foreach (var b in (Array)tBasins.GetValue(t))
            {
                var boxes = new List<object>();
                foreach (var box in (Array)bBoxes.GetValue(b))
                {
                    var v = (ValueTuple<double, double, double, double, double[]>)box;
                    if (ClimateSidecar.Place(v.Item3, v.Item4, centre, out double a0, out double a1))
                        boxes.Add((v.Item1, v.Item2, a0, a1, v.Item5));
                }
                if (boxes.Count > 0)
                    basins.Add(Basin((string)bId.GetValue(b), (string)bWord.GetValue(b), (bool)bSouth.GetValue(b), (int)bSeasonStart.GetValue(b),
                        (double[])bCount.GetValue(b), boxes, (double[])bCoolLat.GetValue(b), (double[])bRecurve.GetValue(b),
                        (double)bShare.GetValue(b), (string[])bNames.GetValue(b)));
            }
        foreach (var b in spec.Basins)
        {
            var boxes = new List<object>();
            for (int i = 0; i < b.Boxes.Count; i++)
                if (ClimateSidecar.Place(b.Boxes[i][2], b.Boxes[i][3], centre, out double a0, out double a1))
                    boxes.Add((b.Boxes[i][0], b.Boxes[i][1], a0, a1, (double[])b.Weights[i].Clone()));
            if (boxes.Count > 0)
                basins.Add(Basin(b.Id, b.Word, b.South, b.SeasonStart, (double[])b.Count.Clone(), boxes, (double[])b.CoolLat.Clone(),
                    (double[])b.Recurve.Clone(), b.TyphoonShare, (string[])b.Names.Clone()));
        }

        var land = new List<ValueTuple<double, double, double, double>>();
        foreach (var t in included)
            foreach (var box in (Array)tLand.GetValue(t))
            {
                var v = (ValueTuple<double, double, double, double>)box;
                foreach (double s in ClimateSidecar.Shifts(v.Item3, v.Item4, 0, centre)) land.Add((v.Item1, v.Item2, v.Item3 + s, v.Item4 + s));
            }
        foreach (var v in spec.Land)
            foreach (double s in ClimateSidecar.Shifts(v[2], v[3], 0, centre)) land.Add((v[0], v[1], v[2] + s, v[3] + s));

        var first = included.Count > 0 ? included[0] : tPacific.GetValue(null);
        var theatre = theatreNew.Invoke(null);
        tId.SetValue(theatre, spec.Id);
        tName.SetValue(theatre, spec.Name);
        var regionArray = Array.CreateInstance(regionType, regions.Count);
        for (int i = 0; i < regions.Count; i++) regionArray.SetValue(regions[i], i);
        tRegions.SetValue(theatre, regionArray);
        tFallback.SetValue(theatre, spec.Fallback == null ? tFallback.GetValue(first)
            : Region(spec.Name, -90, 90, centre - 180, centre + 180, 0, 1, spec.Fallback.Select(a => (double[])a.Clone()).ToArray(), Array.CreateInstance(regimeType, 0)));
        var steering = new[] { tRidgeN, tWesterlyN, tRidgeS, tWesterlyS };
        for (int k = 0; k < 4; k++)
            steering[k].SetValue(theatre, spec.Steering != null ? (double[])spec.Steering[k].Clone()
                : Enumerable.Range(0, 12).Select(m => (included.Count > 0 ? included : new List<object> { first }).Average(t => ((double[])steering[k].GetValue(t))[m])).ToArray());
        var basinArray = Array.CreateInstance(basinType, basins.Count);
        for (int i = 0; i < basins.Count; i++) basinArray.SetValue(basins[i], i);
        tBasins.SetValue(theatre, basinArray);
        tLand.SetValue(theatre, land.ToArray());
        tDefault.SetValue(theatre, tDefault.GetValue(first));
        summary = "the \"" + spec.Name + "\" theatre (" + spec.Id + "): " + dcmRegions + " Dynamic Campaign Mod and " + spec.Regions.Count +
                  " SEST climate regions (" + copies + " copies across the frame's edge), " + basins.Count + " cyclone basins (" +
                  string.Join(", ", basins.Select(b => (string)bId.GetValue(b))) + "), " + land.Count + " land boxes; frame " +
                  (centre - 180).ToString("0.#", CultureInfo.InvariantCulture) + ".." + (centre + 180).ToString("0.#", CultureInfo.InvariantCulture);
        return theatre;
    }

    private static Array Regimes(ClimateRegionSpec r)
    {
        var a = Array.CreateInstance(regimeType, r.RegimeName.Count);
        for (int i = 0; i < r.RegimeName.Count; i++) a.SetValue((r.RegimeFirst[i], r.RegimeLast[i], r.RegimeName[i]), i);
        return a;
    }

    // A checked ClimateRegion (Check() fills its wind components).
    private static object Region(string name, double latMin, double latMax, double lonMin, double lonMax, double feather, double priority, double[][] fields, Array regimes)
    {
        var r = regionNew.Invoke(new object[] { name, latMin, latMax, lonMin, lonMax, feather, priority });
        for (int f = 0; f < rFields.Length; f++) rFields[f].SetValue(r, fields[f]);
        rRegimes.SetValue(r, regimes);
        check.Invoke(r, null);
        return r;
    }

    private static object Basin(string id, string word, bool south, int seasonStart, double[] count, List<object> boxes, double[] coolLat, double[] recurve, double share, string[] names)
    {
        var b = basinNew.Invoke(null);
        bId.SetValue(b, id); bWord.SetValue(b, word); bSouth.SetValue(b, south); bSeasonStart.SetValue(b, seasonStart);
        bCount.SetValue(b, count);
        var a = Array.CreateInstance(boxType, boxes.Count);
        for (int i = 0; i < boxes.Count; i++) a.SetValue(boxes[i], i);
        bBoxes.SetValue(b, a);
        bCoolLat.SetValue(b, coolLat); bRecurve.SetValue(b, recurve); bShare.SetValue(b, share); bNames.SetValue(b, names);
        return b;
    }
}
