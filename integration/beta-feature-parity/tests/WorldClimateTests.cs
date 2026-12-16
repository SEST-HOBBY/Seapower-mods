using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;

// World weather (runtime/WorldClimate.cs, runtime/ClimateSidecar.cs) against
// the reviewed Dynamic Campaign Mod image, under Mono without Unity: the
// shipped GCO sest-climate.json through ClimateSidecar.Parse, every edge case
// in tools/tests/sest_climate_cases.json (test_world_climate.py runs the same
// file through world_climate.check), every DCM member bound, the postfix on
// WeatherTheatre.Of installed with Harmony, and then DCM's own code run on the
// world theatre: CampaignDefinition.Load of GCO, WeatherModel.For, the climate
// field's region names and values, cyclone seasons in the new basins, DCM's
// Pacific and Atlantic theatres left unchanged, a campaign without the file
// and one with a broken file left on DCM's theatre, another frame, and the
// cost of a snapshot and a map grid.
//   mono WorldClimateTests.exe <flat refs> SEST.RuntimeFixes.dll DynamicCampaignMod.dll <GCO campaign.json> <sest_climate_cases.json>
static class WorldClimateTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static TextWriter console;
    static StringWriter log;
    static Type wc, side, json, defType, boundsType, modelType, geoType, theatreType, fieldType, regionType;
    static void Check(bool ok, string why)
    {
        checks++;
        if (!ok)
        {
            Console.SetOut(console);
            Console.WriteLine(log.ToString());
            throw new Exception("FAILED: " + why);
        }
    }
    static object Get(object value, string field)
    {
        Type t = value as Type ?? value.GetType();
        var f = t.GetField(field, All) ?? throw new MissingFieldException(t.FullName, field);
        return f.GetValue(value is Type ? null : value);
    }
    static void Set(object value, string field, object data) => value.GetType().GetField(field, All).SetValue(value, data);
    static object Call(object target, string name, Type[] types, params object[] args)
    {
        Type t = target as Type ?? target.GetType();
        var m = t.GetMethod(name, All, null, types, null) ?? throw new MissingMethodException(t.FullName, name);
        try { return m.Invoke(target is Type ? null : target, args); }
        catch (TargetInvocationException e) { throw e.InnerException; }
    }
    static object Parse(string text, out string error)
    {
        var args = new object[] { text, null };
        var spec = side.GetMethod("Parse", All).Invoke(null, args);
        error = (string)args[1];
        return spec;
    }
    static object Bounds(double latMin, double latMax, double lonMin, double lonMax)
    {
        object b = Activator.CreateInstance(boundsType);
        Set(b, "latMin", latMin); Set(b, "latMax", latMax); Set(b, "lonMin", lonMin); Set(b, "lonMax", lonMax);
        return b;
    }
    // A CampaignDefinition as CampaignDefinition.Load leaves it.
    static object Definition(string folder, string sidecarText, object bounds)
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "campaign.json"), "{}");
        string file = Path.Combine(folder, "sest-climate.json");
        if (sidecarText != null) File.WriteAllText(file, sidecarText); else if (File.Exists(file)) File.Delete(file);
        object d = Activator.CreateInstance(defType, true);
        Set(d, "FilePath", Path.Combine(folder, "campaign.json"));
        Set(d, "bounds", bounds);
        return d;
    }
    static object Of(object definition) => Call(theatreType, "Of", new[] { defType }, definition);
    static object Field(object theatre, DateTime utc) => Activator.CreateInstance(fieldType, All, null, new object[] { theatre, utc }, null);
    static string NameAt(object field, double lat, double lon) => (string)Call(field, "NameAt", new[] { typeof(double), typeof(double) }, lat, lon);
    static object Row(object field, double lat, double lon) => Call(field, "At", new[] { typeof(double), typeof(double) }, lat, lon);
    static double Continuous(object model, double lon) => (double)Call(Get(model, "Bounds"), "Continuous", new[] { typeof(double) }, lon);
    static object Geo(double lat, double lon) => Activator.CreateInstance(geoType, lat, lon);
    static DateTime Utc(int y, int m, int d) => new DateTime(y, m, d, 0, 0, 0, DateTimeKind.Utc);
    static int Lines(string text) => log.ToString().Split('\n').Count(l => l.Contains(text));

    // Mean wind over 30 samples 18 h apart: (knots of the vector mean, from degrees, mean of the speeds).
    static (double kn, double from, double speed) MeanWind(object model, double lat, double lon, DateTime start)
    {
        double u = 0, v = 0, s = 0;
        for (int i = 0; i < 30; i++)
        {
            var w = Call(model, "At", new[] { geoType, typeof(DateTime) }, Geo(lat, lon), start.AddHours(18 * i));
            u += (double)Get(w, "WindU"); v += (double)Get(w, "WindV"); s += (double)Get(w, "WindKnots");
        }
        u /= 30; v /= 30;
        return (Math.Sqrt(u * u + v * v), (Math.Atan2(-u, -v) * 180 / Math.PI + 360) % 360, s / 30);
    }

    static string Fingerprint(object theatre)
    {
        var sb = new StringBuilder((string)Get(theatre, "Id"));
        foreach (var r in (Array)Get(theatre, "Regions"))
        {
            sb.Append('|').Append(Get(r, "Name")).Append(' ').Append(Get(r, "LonMin")).Append(' ').Append(Get(r, "LonMax"));
            foreach (var f in new[] { "From", "Kn", "Rain", "Lows", "Gales" }) sb.Append(' ').Append(string.Join(",", (double[])Get(r, f)));
        }
        foreach (var b in (Array)Get(theatre, "Basins"))
        {
            sb.Append("|basin ").Append(Get(b, "Id"));
            foreach (var box in (Array)Get(b, "Boxes")) sb.Append(' ').Append(box);
        }
        sb.Append("|land ").Append(((Array)Get(theatre, "Land")).Length).Append("|ridge ").Append(string.Join(",", (double[])Get(theatre, "RidgeN")));
        return sb.ToString();
    }

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        var rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        var dcm = Assembly.LoadFrom(Path.GetFullPath(args[2]));
        console = Console.Out;
        log = new StringWriter();
        Console.SetOut(log);
        string dir = Path.Combine(Path.GetTempPath(), "SEST-WorldClimate-" + Guid.NewGuid().ToString("N"));
        try
        {
            Run(rt, dcm, Path.GetFullPath(args[3]), Path.GetFullPath(args[4]), dir);
            // Arguments after the cases file: GCO's regional cuts, each with a sidecar of its own.
            foreach (string cut in args.Skip(5)) Regional(Path.GetFullPath(cut));
        }
        finally { try { Directory.Delete(dir, true); } catch { } Console.SetOut(console); }
        // SEST_CLIMATE_LOG=1 prints the runtime's log lines, as the PC log would show them.
        if (Environment.GetEnvironmentVariable("SEST_CLIMATE_LOG") == "1") Console.Write(log.ToString());
        Console.WriteLine(report);
        Console.WriteLine("World climate: " + checks + " checks passed against Dynamic Campaign Mod " + dcm.GetName().Version.ToString(3) + "; no Unity, no PC gameplay claim.");
    }
    static string report = "";

    static void Run(Assembly rt, Assembly dcm, string gcoCampaign, string casesPath, string dir)
    {
        wc = rt.GetType("Sest.RuntimeFixes.WorldClimate", true);
        side = rt.GetType("Sest.RuntimeFixes.ClimateSidecar", true);
        json = rt.GetType("Sest.RuntimeFixes.StormSidecar", true);
        const string sim = "DynamicCampaignMod.Core.Sim.";
        defType = dcm.GetType("DynamicCampaignMod.Core.Data.CampaignDefinition", true);
        boundsType = dcm.GetType("DynamicCampaignMod.Core.Data.GeoBounds", true);
        modelType = dcm.GetType(sim + "WeatherModel", true);
        theatreType = dcm.GetType(sim + "WeatherTheatre", true);
        fieldType = dcm.GetType(sim + "ClimateField", true);
        regionType = dcm.GetType(sim + "ClimateRegion", true);
        geoType = dcm.GetType("DynamicCampaignMod.Core.Geo.GeoPoint", true);
        string sidecarPath = Path.Combine(Path.GetDirectoryName(gcoCampaign), "sest-climate.json");
        string shipped = File.ReadAllText(sidecarPath);

        // 1. The shipped file and every edge case, as the builder's check decides them.
        var spec = Parse(shipped, out string error);
        Check(spec != null, "the shipped sest-climate.json parses (" + error + ")");
        Check(((IList)Get(spec, "Regions")).Count >= 40 && ((IList)Get(spec, "Basins")).Count == 3 && (bool)Get(spec, "Pacific") && (bool)Get(spec, "Atlantic"),
            "the shipped file holds 40+ regions, 3 basins and both DCM theatres");
        var cases = (List<object>)((Dictionary<string, object>)Call(json, "ParseJson", new[] { typeof(string) }, File.ReadAllText(casesPath)))["cases"];
        Check(cases.Count >= 40, "40+ edge cases");
        foreach (Dictionary<string, object> c in cases)
        {
            var doc = Call(json, "ParseJson", new[] { typeof(string) }, shipped);
            if (c.TryGetValue("path", out var p))
            {
                var path = (List<object>)p;
                object node = doc;
                for (int i = 0; i < path.Count - 1; i++) node = path[i] is string k ? ((Dictionary<string, object>)node)[k] : ((List<object>)node)[(int)(double)path[i]];
                object last = path[path.Count - 1];
                bool delete = c.TryGetValue("delete", out var del) && (bool)del;
                if (last is string key)
                {
                    var o = (Dictionary<string, object>)node;
                    if (delete) o.Remove(key); else o[key] = c["value"];
                }
                else
                {
                    var l = (List<object>)node;
                    int i = (int)(double)last;
                    if (delete) l.RemoveAt(i); else l[i] = c["value"];
                }
            }
            bool accepted = Parse(Write(doc), out string why) != null;
            Check(accepted == (bool)c["accept"], "edge case \"" + c["name"] + "\": " + (accepted ? "accepted" : "rejected (" + why + ")"));
        }

        // 2. Bind and install against the reviewed image; DCM's own theatres
        //    are fingerprinted first and must not change.
        object pacific = Get(theatreType, "Pacific"), atlantic = Get(theatreType, "Atlantic");
        string pacificBefore = Fingerprint(pacific), atlanticBefore = Fingerprint(atlantic);
        wc.GetField("Diagnostics", All).SetValue(null, true);
        Check((bool)Call(wc, "Bind", new[] { typeof(Assembly) }, dcm), "WorldClimate binds the reviewed DCM image:\n" + log);
        Check(Lines("world climate bind:") >= 50 && Lines(" MISSING") == 0, "every member bound and logged");
        Call(wc, "Install", Type.EmptyTypes);
        Check(Lines("world climate installed") == 1, "one install line");

        // 3. GCO through DCM's own loader.
        var load = defType.GetMethod("Load", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(string) }, null);
        object gco = load.Invoke(null, new object[] { gcoCampaign });
        object theatre = Of(gco);
        Check((string)Get(theatre, "Id") == "sest-world" && (string)Get(theatre, "Name") == "World weather", "GCO gets the world theatre (" + Get(theatre, "Id") + ")");
        Check(ReferenceEquals(Of(gco), theatre), "one theatre per definition");
        object gco2 = load.Invoke(null, new object[] { gcoCampaign });
        Check(ReferenceEquals(Of(gco2), theatre), "a second load of GCO shares the theatre (one weather model per seed)");
        Check(Lines("gives the campaign the \"World weather\" theatre") == 1, "one line per campaign file:\n" + log);
        var regions = ((Array)Get(theatre, "Regions")).Cast<object>().ToList();
        foreach (var r in (Array)Get(pacific, "Regions")) Check(regions.Any(x => ReferenceEquals(x, r)), "DCM's Pacific region " + Get(r, "Name") + " used by reference");
        foreach (var r in (Array)Get(atlantic, "Regions")) Check(regions.Any(x => ReferenceEquals(x, r)), "DCM's Atlantic region " + Get(r, "Name") + " used by reference");
        var basins = ((Array)Get(theatre, "Basins")).Cast<object>().Select(b => (string)Get(b, "Id")).ToList();
        Check(basins.SequenceEqual(new[] { "wpac", "south", "atlantic", "nio", "swio", "epac" }), "six cyclone basins: " + string.Join(", ", basins));
        Check(Fingerprint(pacific) == pacificBefore && Fingerprint(atlantic) == atlanticBefore, "DCM's own Pacific and Atlantic theatres are unchanged");
        Check(((Array)Get(theatre, "Land")).Length > ((Array)Get(pacific, "Land")).Length + ((Array)Get(atlantic, "Land")).Length, "land boxes: DCM's plus the file's");
        object frame = Get(gco, "bounds");
        double centre = ((double)Get(frame, "lonMin") + (double)Get(frame, "lonMax")) / 2;
        foreach (var r in regions)
            Check((double)Get(r, "LonMax") + (double)Get(r, "Feather") / 2 > centre - 210 && (double)Get(r, "LonMin") - (double)Get(r, "Feather") / 2 < centre + 210,
                "region " + Get(r, "Name") + " reaches the frame");
        foreach (var b in (Array)Get(theatre, "Basins"))
            foreach (var box in (Array)Get(b, "Boxes"))
            {
                var v = (ValueTuple<double, double, double, double, double[]>)box;
                Check(v.Item3 >= centre - 180 && v.Item4 <= centre + 180 && v.Item4 > v.Item3, "basin " + Get(b, "Id") + " box inside the frame: " + v.Item3 + ".." + v.Item4);
            }

        // 4. The climate field DCM builds from it: names and values by place and month.
        var model = Call(modelType, "For", new[] { defType, typeof(int) }, gco, 2028);
        Check(ReferenceEquals(Get(model, "Theatre"), theatre), "WeatherModel.For gives GCO a model on the world theatre");
        var untouched = Activator.CreateInstance(modelType, All, null, new[] { pacific, 2028, frame }, null);
        var named = new (double lat, double lon, int month, string name)[] {
            (15, 65, 7, "Arabian Sea"), (27, 51, 6, "The Persian Gulf"), (26.3, 56.7, 1, "Gulf of Oman and the Strait of Hormuz"),
            (12.5, 48, 7, "Gulf of Aden and the Somali coast"), (15, 88, 10, "Bay of Bengal and the Andaman Sea"), (-20, 40, 2, "Mozambique Channel and Madagascar"),
            (67, 5, 1, "Norwegian Sea"), (63, -15, 1, "Iceland and the GIUK gap"), (15, 115, 8, "South China Sea"), (-60, -65, 7, "Drake Passage and the Scotia Sea"),
            (-52, -58, 6, "Patagonian shelf and the Falklands"), (58, -175, 1, "Bering Sea"), (20, -108, 7, "California Current"), (88, 0, 7, "Central Arctic Ocean"),
            (88, -150, 7, "Central Arctic Ocean"), (-70, 200, 7, "Antarctic coast and the sea-ice zone"), (-70, -90, 7, "Antarctic coast and the sea-ice zone"),
            (-34, 128, 1, "Subtropical South Indian Ocean and the Bight"), (15, -75, 9, "Caribbean Sea"), (50, -7, 1, "Celtic Sea, the Irish Sea and the Channel"),
            (43, 15, 1, "Adriatic and Tyrrhenian Seas"), (-34, -160, 7, "Subtropical South Pacific and the Kermadecs"), (5, -80, 3, "Eastern tropical Pacific") };
        foreach (var n in named)
        {
            var f = Field(theatre, Utc(2028, n.month, 15));
            string got = NameAt(f, n.lat, Continuous(model, n.lon));
            Check(got.StartsWith(n.name, StringComparison.Ordinal), n.lat + "," + n.lon + " in month " + n.month + " is " + n.name + " (got " + got + ")");
        }
        var dcmField = Field(pacific, Utc(2028, 7, 15));
        Check(NameAt(dcmField, 15, 65) == "Western Pacific", "without the world theatre the Arabian Sea was DCM's flat Western Pacific default");

        // Monthly normals as DCM reads them (vector-mean wind from U and V).
        (double kn, double from) Normal(object f, double lat, double lon)
        {
            var row = Row(f, lat, Continuous(model, lon));
            double u = (double)Get(row, "U"), v = (double)Get(row, "V");
            return (Math.Sqrt(u * u + v * v), (Math.Atan2(-u, -v) * 180 / Math.PI + 360) % 360);
        }
        var jul = Field(theatre, Utc(2028, 7, 15)); var jan = Field(theatre, Utc(2028, 1, 15));
        var a7 = Normal(jul, 15, 65); var a1 = Normal(jan, 15, 65);
        Check(a7.kn > 15 && a7.from > 200 && a7.from < 260, "Arabian Sea in July: SW monsoon (" + a7.kn.ToString("0.0") + " kn from " + a7.from.ToString("0") + ")");
        Check(a1.kn < 12 && (a1.from < 70 || a1.from > 340), "Arabian Sea in January: NE monsoon (" + a1.kn.ToString("0.0") + " kn from " + a1.from.ToString("0") + ")");
        var d7 = Normal(jul, -60, -65);
        Check(d7.kn > 14 && d7.from > 250 && d7.from < 320, "Drake Passage in July: strong westerlies (" + d7.kn.ToString("0.0") + " kn from " + d7.from.ToString("0") + ")");
        double gulfRain = (double)Get(Row(jul, 27, 51), "Rain"), arcticFog = (double)Get(Row(jul, 88, 0), "Fog"), arcticSnow = (double)Get(Row(jan, 88, 0), "Snow");
        Check(gulfRain < 0.03 && arcticFog > 0.3 && arcticSnow > 0.95, "dry Gulf summer, Arctic summer fog, Arctic winter snow");

        // 5. DCM's own sampling and storms on the world theatre.
        var w = MeanWind(model, 15, 65, Utc(2028, 7, 1));
        var u0 = MeanWind(untouched, 15, 65, Utc(2028, 7, 1));
        Check(w.speed > u0.speed + 4 && w.from > 190 && w.from < 280, "DCM samples a July monsoon in the Arabian Sea (" + w.speed.ToString("0.0") + " kn mean from " + w.from.ToString("0") +
            "; DCM alone " + u0.speed.ToString("0.0") + " kn)");
        var counts = new Dictionary<string, int>();
        foreach (string basin in new[] { "nio", "swio", "epac", "atlantic", "wpac" })
        {
            int n = 0;
            for (int year = 2027; year <= 2030; year++)
                foreach (var s in (IEnumerable)Call(model, "TropicalSeason", new[] { typeof(string), typeof(int) }, basin, year))
                {
                    n++;
                    var track = (Array)Get(s, "Track");
                    double lat0 = (double)Get(track.GetValue(0), "Lat"), lon0 = (double)Get(track.GetValue(0), "Lon");
                    Check(lon0 >= centre - 180 && lon0 <= centre + 180 && Math.Abs(lat0) < 41, basin + " storm born in the frame at " + lat0.ToString("0.0") + "," + lon0.ToString("0.0"));
                }
            counts[basin] = n;
        }
        Check(counts["nio"] >= 4 && counts["swio"] >= 16 && counts["epac"] >= 30 && counts["atlantic"] >= 16 && counts["wpac"] >= 60,
            "four seasons of cyclones in every basin: " + string.Join(", ", counts.Select(kv => kv.Key + " " + kv.Value)));
        Check(((IEnumerable)Call(untouched, "TropicalSeason", new[] { typeof(string), typeof(int) }, "nio", 2028)).Cast<object>().Count() == 0,
            "DCM alone has no North Indian basin");
        for (int m = 1; m <= 12; m++)
        {
            var snap = Call(model, "SnapshotAt", new[] { typeof(DateTime) }, Utc(2028, m, 10));
            Check(snap != null, "snapshot for month " + m);
        }

        // 6. Cost: a snapshot (lows, gales, cyclones for the hour) and a map grid.
        var sw = Stopwatch.StartNew();
        for (int h = 0; h < 24; h++) Call(model, "Build", new[] { typeof(DateTime) }, Utc(2029, 3, 1).AddHours(h));
        double worldBuild = sw.Elapsed.TotalMilliseconds / 24;
        sw.Restart();
        for (int h = 0; h < 24; h++) Call(untouched, "Build", new[] { typeof(DateTime) }, Utc(2029, 3, 1).AddHours(h));
        double dcmBuild = sw.Elapsed.TotalMilliseconds / 24;
        sw.Restart();
        Call(model, "Grid", new[] { boundsType, typeof(double), typeof(DateTime) }, frame, 2.0, Utc(2029, 3, 2));
        double worldGrid = sw.Elapsed.TotalMilliseconds;
        sw.Restart();
        Call(untouched, "Grid", new[] { boundsType, typeof(double), typeof(DateTime) }, frame, 2.0, Utc(2029, 3, 2));
        double dcmGrid = sw.Elapsed.TotalMilliseconds;
        report = "cost per campaign hour on this machine: snapshot " + worldBuild.ToString("0.0") + " ms (DCM's Pacific theatre " + dcmBuild.ToString("0.0") +
                 " ms); world grid at 2 degrees " + worldGrid.ToString("0") + " ms (DCM " + dcmGrid.ToString("0") + " ms)";
        Check(worldBuild < 250 && worldGrid < 4000, report);

        // 7. Other campaigns: no file, a broken file, another frame.
        object plain = Definition(Path.Combine(dir, "plain"), null, Bounds(20, 31, 47, 65));
        Check(ReferenceEquals(Of(plain), atlantic), "a campaign without the file keeps DCM's theatre (Atlantic by its bounds)");
        object pacificPlain = Definition(Path.Combine(dir, "pacific"), null, Bounds(0, 40, 110, 160));
        Check(ReferenceEquals(Of(pacificPlain), pacific), "and a Pacific campaign keeps DCM's Pacific");
        object broken = Definition(Path.Combine(dir, "broken"), shipped.Replace("\"climatological\"", "\"forecast\""), Bounds(20, 31, 47, 65));
        Check(ReferenceEquals(Of(broken), atlantic) && ReferenceEquals(Of(broken), atlantic), "a broken file leaves DCM's theatre");
        Check(Lines("not used (kind must be") == 1, "one line for the broken file:\n" + log);
        object atlanticFrame = Definition(Path.Combine(dir, "atlantic-frame"), shipped, Bounds(-60, 85, -200, 160));
        object other = Of(atlanticFrame);
        Check(!ReferenceEquals(other, theatre) && (string)Get(other, "Id") == "sest-world", "another frame gets its own world theatre");
        var otherModel = Activator.CreateInstance(modelType, All, null, new[] { other, 7, Get(atlanticFrame, "bounds") }, null);
        var otherField = Field(other, Utc(2028, 1, 15));
        Check(NameAt(otherField, 58, Continuous(otherModel, -175)).StartsWith("Bering Sea", StringComparison.Ordinal) &&
              NameAt(otherField, 15, Continuous(otherModel, 65)).StartsWith("Arabian Sea", StringComparison.Ordinal), "the Bering and Arabian Seas in a frame of -200..160");
        Check(((Array)Get(other, "Regions")).Cast<object>().Any(r => (double)Get(r, "LonMin") < -180), "regions copied west across that frame's edge");
    }

    // A regional cut of GCO (Northern Flank, Northern Sea Route) through DCM's own
    // loader: its sidecar's id and name, one theatre per id (not GCO's), the
    // model on it, and the climate regions the cut's waters fall in.
    static readonly Dictionary<string, (double lat, double lon, int month, string name)[]> regionalPlaces =
        new Dictionary<string, (double, double, int, string)[]> {
            ["sest.world_sandbox_2028.northern_flank"] = new[] { (75.0, 70.0, 10, "Kara Sea"), (52.0, -5.0, 1, "Celtic Sea") },
            ["sest.world_sandbox_2028.northern_sea_route"] = new[] { (75.0, 70.0, 10, "Kara Sea"), (76.0, 125.0, 10, "Laptev and East Siberian Seas"),
                (71.0, 185.0, 11, "Chukchi and Beaufort Seas"), (62.0, 185.0, 11, "Bering Sea") } };
    static void Regional(string campaign)
    {
        var file = (Dictionary<string, object>)Call(json, "ParseJson", new[] { typeof(string) },
            File.ReadAllText(Path.Combine(Path.GetDirectoryName(campaign), "sest-climate.json")));
        string id = (string)file["id"], name = (string)file["name"];
        var load = defType.GetMethod("Load", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(string) }, null);
        object cut = load.Invoke(null, new object[] { campaign });
        string cutId = (string)Get(cut, "id");
        object theatre = Of(cut);
        Check((string)Get(theatre, "Id") == id && (string)Get(theatre, "Name") == name && id != "sest-world",
            cutId + " gets its own world theatre (" + Get(theatre, "Id") + ", " + Get(theatre, "Name") + ")");
        Check(ReferenceEquals(Of(load.Invoke(null, new object[] { campaign })), theatre), cutId + ": a second load shares the theatre");
        Check(Lines("gives the campaign the \"" + name + "\" theatre") == 1, cutId + ": one line for its file:\n" + log);
        var model = Call(modelType, "For", new[] { defType, typeof(int) }, cut, 2028);
        Check(ReferenceEquals(Get(model, "Theatre"), theatre), cutId + ": WeatherModel.For gives a model on its theatre");
        Check(regionalPlaces.TryGetValue(cutId, out var places), cutId + " has places to check");
        foreach (var n in places)
        {
            string got = NameAt(Field(theatre, Utc(2028, n.month, 15)), n.lat, Continuous(model, n.lon));
            Check(got.StartsWith(n.name, StringComparison.Ordinal), cutId + ": " + n.lat + "," + n.lon + " in month " + n.month + " is " + n.name + " (got " + got + ")");
        }
        Call(model, "Build", new[] { typeof(DateTime) }, Utc(2028, 10, 20));
        report += "; " + cutId + " on " + id;
    }

    // JSON for the edge cases (Dictionary, List, double, string, bool, null).
    static string Write(object v)
    {
        switch (v)
        {
            case null: return "null";
            case bool b: return b ? "true" : "false";
            case double d: return d.ToString("R", CultureInfo.InvariantCulture);
            case string s:
                var sb = new StringBuilder("\"");
                foreach (char c in s)
                {
                    if (c == '"' || c == '\\') sb.Append('\\').Append(c);
                    else if (c < ' ' || c > '~') sb.Append("\\u").Append(((int)c).ToString("x4"));
                    else sb.Append(c);
                }
                return sb.Append('"').ToString();
            case Dictionary<string, object> o: return "{" + string.Join(",", o.Select(kv => Write(kv.Key) + ":" + Write(kv.Value))) + "}";
            case List<object> l: return "[" + string.Join(",", l.Select(Write)) + "]";
            default: throw new ArgumentException(v.GetType().Name);
        }
    }
}
