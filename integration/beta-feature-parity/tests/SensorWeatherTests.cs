using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Sest.RuntimeFixes;

// Weather for infrared missile seekers and for sonars (runtime/SensorWeather.cs;
// the rules in runtime/ZoneSensorRules.cs and the line through a zoned weather
// in runtime/MissionWeatherRules.cs are compiled in), under Mono, no Unity:
//  - the infrared rules: rain, snow and fog loss by band, the lock range a
//    loss leaves, lines above and through the weather, the cloud deck rule;
//  - an infrared line through a thunderstorm, a shower and a fog bank of a
//    zoned weather, and around them;
//  - the sonar rules: rain's noise against the wind's by frequency and sea
//    state;
//  - the cost of one check;
//  - the game binding: both plans resolve on the captured Seapower-Scripts,
//    every callback's parameters match its target, and each hook that can
//    load outside Unity is applied with the real Harmony.
// Nothing here runs a game method (that needs Unity).
//   mono SensorWeatherTests.exe <flat references folder> <SEST.RuntimeFixes.dll>
static class SensorWeatherTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception("FAILED: " + why); }
    static bool Near(double a, double b, double tol) => Math.Abs(a - b) <= tol;
    static string F(double v, string f = "0.0") => v.ToString(f, CultureInfo.InvariantCulture);

    static ViewWeather W(int ss, string wind, string clouds, bool rain = false, bool thunder = false, bool snow = false, bool fog = false) =>
        new ViewWeather { SeaState = ss, Wind = wind, Clouds = clouds, Rain = rain, Lightning = thunder, Snow = snow, Fog = fog };

    static MissionWeatherField Field(ViewWeather b, MissionCellKind kind, double east, double north, double radius)
    {
        var g = new MissionWeatherField(new MissionWeatherSpec { CentreLat = 0, CentreLon = 0, Baseline = b, Seed = 5, ShowerCover = 0, FogCover = 0, TowardDeg = 90, SpeedKn = 12 });
        g.Cells.Add(new MissionCell { Kind = kind, BornSeconds = 0, LifeSeconds = 7200, EastNm = east, NorthNm = north, RadiusNm = radius, SpeedFactor = 1 });
        g.Rebuild();
        return g;
    }

    static void Main(string[] args)
    {
        InfraredRules();
        InfraredLines();
        SonarRules();
        Cost();
        int applied = Binding(Path.GetFullPath(args[0]), Path.GetFullPath(args[1]), out int signatureOnly);
        Console.WriteLine("Sensor weather: " + checks + " checks passed (infrared loss in rain, snow and fog by band and the lock range it leaves, lines over, through " +
                          "and around a thunderstorm, a shower and a fog bank, the cloud deck rule, rain's noise against the wind's for low, mid and high frequency sonars, " +
                          "cost; 6 hooks resolve on Seapower-Scripts and every callback matches its target, " + applied + " applied with real Harmony, " + signatureOnly +
                          " by signature only); no Unity, no PC gameplay claim.");
    }

    // 1. Infrared: the loss each weather costs and the range it leaves.
    static void InfraredRules()
    {
        Check(Near(ZoneSensorRules.InfraredRainDbPerKm(3), 2.25, 0.01) && Near(ZoneSensorRules.InfraredRainDbPerKm(12), 5.69, 0.01) && Near(ZoneSensorRules.InfraredRainDbPerKm(55), 15.77, 0.01),
              "rain 1.076 R^0.67: 3 mm/h 2.25 dB/km, 12 mm/h 5.69, 55 mm/h 15.77");
        Check(ZoneSensorRules.InfraredRainDbPerKm(0) == 0 && ZoneSensorRules.InfraredRainDbPerKm(double.NaN) == 0, "dry: no loss");
        Check(ZoneSensorRules.Micron(0) == 4 && ZoneSensorRules.Micron(1) == 2 && ZoneSensorRules.Micron(2) == 4 && ZoneSensorRules.Micron(3) == 10, "the game's seeker bands: near 2 um, mid 4, long 10; unspecified reads as mid");
        Check(ZoneSensorRules.KimQ(0.3) == 0 && Near(ZoneSensorRules.KimQ(0.8), 0.3, 1e-12) && Near(ZoneSensorRules.KimQ(2), 0.66, 1e-12) && ZoneSensorRules.KimQ(10) == 1.3 && ZoneSensorRules.KimQ(60) == 1.6, "Kim's q by visibility");
        double near = ZoneSensorRules.FogDbPerKm(2), mid = ZoneSensorRules.FogDbPerKm(4), far = ZoneSensorRules.FogDbPerKm(10);
        Check(Near(near, 14.43, 0.02) && Near(mid, 11.72, 0.02) && Near(far, 8.90, 0.02), "fog (0.8 km visibility): near IR " + F(near) + ", mid " + F(mid) + ", long " + F(far) + " dB/km");
        Check(Near(ZoneSensorRules.FogDbPerKm(4, 0.3), 17 / 0.3, 1e-9) && Near(ZoneSensorRules.FogDbPerKm(10, 0.3), 17 / 0.3, 1e-9), "dense fog is as dense in every band");
        Check(ZoneSensorRules.FogDbPerKm(10, 3) < ZoneSensorRules.FogDbPerKm(4, 3) / 2, "haze lets the long waves through");
        double snow = ZoneSensorRules.InfraredSnowDbPerKm(4);
        Check(Near(snow, 6.91, 0.02) && snow > ZoneSensorRules.InfraredRainDbPerKm(ZoneSensorRules.SnowMmH) * 3, "wet snow at 2 mm/h: " + F(snow, "0.00") + " dB/km at 4 um, several times the same water as rain");
        Check(ZoneSensorRules.InfraredFactor(20) == 0.1 && ZoneSensorRules.InfraredFactor(0) == 1 && Near(ZoneSensorRules.InfraredFactor(6.02), 0.5, 0.001), "20 dB one way: a tenth of the range; 6 dB: half");

        // What a clear-air range becomes looking through one weather all the way.
        double nm = 1.852;
        double r3 = ZoneSensorRules.InfraredRangeKm(10 * nm, ZoneSensorRules.InfraredRainDbPerKm(3)) / nm;
        double r12 = ZoneSensorRules.InfraredRangeKm(10 * nm, ZoneSensorRules.InfraredRainDbPerKm(12)) / nm;
        double r55 = ZoneSensorRules.InfraredRangeKm(10 * nm, ZoneSensorRules.InfraredRainDbPerKm(55)) / nm;
        double rf = ZoneSensorRules.InfraredRangeKm(10 * nm, mid) / nm;
        Console.WriteLine("infrared: a 10 nm seeker locks at " + F(r3) + " nm in steady rain, " + F(r12) + " nm in a thunderstorm's rain, " + F(r55) + " nm in its core, " + F(rf) + " nm in fog");
        Check(Near(r3, 2.7, 0.06) && Near(r12, 1.5, 0.06) && Near(r55, 0.8, 0.06) && Near(rf, 0.9, 0.06), "10 nm in clear air: 2.7, 1.5, 0.8 nm in rain of 3, 12, 55 mm/h, 0.9 nm in fog");
        double lrasm = ZoneSensorRules.InfraredRangeKm(25 * nm, ZoneSensorRules.InfraredRainDbPerKm(3)) / nm;
        Check(Near(lrasm, 3.9, 0.06), "a 25 nm seeker (the widened AGM-158C) in steady rain: " + F(lrasm) + " nm");
        Check(ZoneSensorRules.InfraredRangeKm(18.52, 0) == 18.52, "clear air leaves the range alone");
        // The check the game makes is one distance at a time: inside that range it locks, outside it does not.
        foreach (double d in new[] { 0.9, 0.99, 1.01, 1.1 })
        {
            double km = r3 * nm * d;
            bool locks = km < 10 * nm * ZoneSensorRules.InfraredFactor(ZoneSensorRules.InfraredRainDbPerKm(3) * km);
            Check(locks == (d < 1), "at " + F(d, "0.00") + " of that range the per-distance check " + (d < 1 ? "locks" : "does not lock"));
        }

        Check(ZoneSensorRules.ShareBelow(100, 200, 3000) == 1 && ZoneSensorRules.ShareBelow(4000, 9000, 3000) == 0 && Near(ZoneSensorRules.ShareBelow(6000, 0, 3000), 0.5, 1e-12) &&
              Near(ZoneSensorRules.ShareBelow(0, 1200, 300), 0.25, 1e-12), "the share of a line below a height");
        double sea = ZoneSensorRules.InfraredLossUniform(10, 15, 15, 3, false, false, 4, 3000);
        Check(Near(sea, 22.5, 0.05), "10 km at sea level in 3 mm/h: " + F(sea) + " dB");
        Check(ZoneSensorRules.InfraredLossUniform(10, 5000, 8000, 12, false, true, 4, 3000) == 0, "two aircraft above the rain and the fog: no loss");
        Check(Near(ZoneSensorRules.InfraredLossUniform(10, 6000, 0, 3, false, false, 4, 3000), sea / 2, 0.05), "a missile diving from 6,000 m: half the line in the rain");
        double fogLine = ZoneSensorRules.InfraredLossUniform(10, 1200, 0, 0, false, true, 4, 3000);
        Check(Near(fogLine, mid * 10 * 0.25, 0.01), "a dive from 1,200 m into fog: only the last 300 m of height are in it (" + F(fogLine) + " dB)");
        Check(Near(ZoneSensorRules.InfraredLossUniform(5, 10, 10, 3, true, false, 4, 3000), snow * 5, 1e-9), "snow in place of rain when it snows");

        // The game's cloud deck rule (scattered: 15.87 to 43.09 Unity units).
        double lo = 15.874985, hi = 43.089245;
        Check(!ZoneSensorRules.DeckOnLine(1, 2, lo, hi) && !ZoneSensorRules.DeckOnLine(50, 60, lo, hi), "both ends under the deck, or both over it: clear");
        Check(ZoneSensorRules.DeckOnLine(1, 50, lo, hi) && ZoneSensorRules.DeckOnLine(50, 1, lo, hi) && ZoneSensorRules.DeckOnLine(20, 1, lo, hi) && ZoneSensorRules.DeckOnLine(60, 30, lo, hi),
              "across the deck either way, or one end inside it: on the line");
    }

    // 2. Infrared lines through a zoned weather.
    static void InfraredLines()
    {
        var b = W(3, "W", "Broken");
        // The cell drifts east at 12 kn: at 1,800 s it is centred 6 nm east, on 0 to 12 nm.
        var g = Field(b, MissionCellKind.Thunder, 0, 10, 6);
        double through = g.InfraredLossDb(-8, 10, 15, 8, 10, 15, 1800, b, 4, out double cloud);
        Check(through > 150 && cloud == 1, "a sea-skimmer looking through the storm at a ship 16 nm away: " + F(through, "0") + " dB, blind (no cloud at sea level)");
        Check(ZoneSensorRules.InfraredFactor(through) < 0.001, "the range factor through it is under a thousandth");
        double beside = g.InfraredLossDb(-8, -10, 15, 8, -10, 15, 1800, b, 4, out cloud);
        Check(beside == 0 && cloud == 1, "20 nm to the side the same shot is clear");
        double edge = g.InfraredLossDb(-2, 10, 15, 1, 10, 15, 1800, b, 4, out _);
        Check(edge > 0 && edge < through / 10, "a ship just inside the storm's edge, seen from just outside: " + F(edge) + " dB");
        double f = ZoneSensorRules.InfraredFactor(edge);
        Console.WriteLine("infrared: a ship 1 nm inside a thunderstorm's edge seen from 2 nm outside it: " + F(edge) + " dB, range x" + F(f, "0.00"));
        g.InfraredLossDb(-8, 10, 6000, 8, 10, 6000, 1800, b, 4, out cloud);
        Check(cloud == 0.001, "two aircraft at 6,000 m with the storm between them: its cloud blocks the seeker");
        double above = g.InfraredLossDb(-8, 10, 13000, 8, 10, 13000, 1800, b, 4, out cloud);
        Check(above == 0 && cloud == 1, "above its top: clear");
        double dive = g.InfraredLossDb(6, 10, 9000, 6.5, 10, 15, 1800, b, 4, out cloud);
        Check(dive > 20 && cloud == 0.001, "a missile diving through the storm onto a ship under it: cloud and rain both");

        var s = Field(b, MissionCellKind.Shower, 0, 10, 6);
        double shower = s.InfraredLossDb(-8, 10, 15, 8, 10, 15, 1800, b, 4, out cloud);
        Check(shower > 20 && shower < through / 2 && cloud == 1, "a shower on the line: " + F(shower, "0") + " dB, far less than the storm");
        s.InfraredLossDb(-8, 10, 3000, 8, 10, 3000, 1800, b, 4, out cloud);
        Check(cloud == 0.25, "through a shower's cloud: x0.25, as the game's broken cover");

        var fog = Field(b, MissionCellKind.Fog, 0, 10, 6);
        double bank = fog.InfraredLossDb(-8, 10, 15, 8, 10, 15, 1800, b, 4, out _);
        double bankLong = fog.InfraredLossDb(-8, 10, 15, 8, 10, 15, 1800, b, 10, out _);
        Check(bank > 120 && bankLong < bank && bankLong > bank * 0.7, "8 nm of a fog bank on the line: " + F(bank, "0") + " dB at 4 um, " + F(bankLong, "0") + " dB at 10 um");
        Check(fog.InfraredLossDb(-8, 10, 500, 8, 10, 500, 1800, b, 4, out _) == 0, "over the fog (500 m): clear");

        // Whole-map rain (the baseline rains): every sea-level line loses 2.25 dB/km.
        var wet = W(4, "W", "Overcast", rain: true);
        var w = new MissionWeatherField(new MissionWeatherSpec { CentreLat = 0, CentreLon = 0, Baseline = wet, Seed = 5, ShowerCover = 0, FogCover = 0, TowardDeg = 90, SpeedKn = 12 });
        double all = w.InfraredLossDb(0, 0, 15, 5, 0, 15, 600, wet, 4, out _);
        Check(Near(all, ZoneSensorRules.InfraredRainDbPerKm(3) * 5 * 1.852, 0.01), "5 nm in whole-map rain: " + F(all) + " dB, the same as the one-weather rule");
        Check(Near(all, ZoneSensorRules.InfraredLossUniform(5 * 1.852, 15, 15, 3, false, false, 4, MissionWeatherField.FrontRainTopM), 0.01), "zoned and one-weather rules agree where the weather is the same everywhere");
        Check(w.InfraredLossDb(0, 0, 5000, 5, 0, 5000, 600, wet, 4, out _) == 0, "over the rain (5,000 m): clear");
    }

    // 3. Sonar: rain's noise against the wind's.
    static void SonarRules()
    {
        Check(Near(ZoneSensorRules.WindNoiseDb(1, 0), 44.5, 0.01) && Near(ZoneSensorRules.WindNoiseDb(1, 3), 62.56, 0.01) && Near(ZoneSensorRules.WindNoiseDb(1, 6), 69.85, 0.01),
              "wind noise at 1 kHz: 44.5 dB in a calm, 62.6 at sea state 3, 69.9 at 6");
        Check(Near(ZoneSensorRules.WindNoiseDb(1, 3) - ZoneSensorRules.WindNoiseDb(10, 3), 16.67, 0.01), "16.7 dB less each decade");
        Check(Near(ZoneSensorRules.RainNoiseDb(5, 1), 42.4, 1e-9) && Near(ZoneSensorRules.RainNoiseDb(5, 10), 57.8, 1e-9) && Near(ZoneSensorRules.RainNoiseDb(5, 100), 73.2, 1e-9),
              "rain at 5 kHz: 42.4 + 15.4 log R (1, 10, 100 mm/h)");
        Check(ZoneSensorRules.RainNoiseDb(2, 10) == ZoneSensorRules.RainNoiseDb(8, 10) && ZoneSensorRules.RainNoiseDb(20, 10) < ZoneSensorRules.RainNoiseDb(8, 10) &&
              Near(ZoneSensorRules.RainNoiseDb(0.1, 10), 37.8, 1e-9), "level from 1 to 10 kHz, falling above and below");
        Check(double.IsNegativeInfinity(ZoneSensorRules.RainNoiseDb(5, 0)) && ZoneSensorRules.SonarRainRiseDb(3.5, 3, 0) == 0, "dry: no rise");
        Check(ZoneSensorRules.SonarKHz(1, 0) == 0.3 && ZoneSensorRules.SonarKHz(2, 0) == 3.5 && ZoneSensorRules.SonarKHz(3, 0) == 20 && ZoneSensorRules.SonarKHz(2, 7.5) == 7.5,
              "a sonar's own frequency, or the middle of its band");
        double m3 = ZoneSensorRules.SonarRainRiseDb(3.5, 3, 3), m12 = ZoneSensorRules.SonarRainRiseDb(3.5, 3, 12), m55 = ZoneSensorRules.SonarRainRiseDb(3.5, 3, 55);
        Console.WriteLine("sonar: sea state 3, 3.5 kHz: +" + F(m3) + " dB in steady rain, +" + F(m12) + " under a thunderstorm, +" + F(m55) + " under its core; 300 Hz under the core +" +
                          F(ZoneSensorRules.SonarRainRiseDb(0.3, 3, 55)) + "; 20 kHz in steady rain +" + F(ZoneSensorRules.SonarRainRiseDb(20, 3, 3)));
        Check(Near(m3, 1.5, 0.06) && Near(m12, 6.6, 0.06) && Near(m55, 15.8, 0.06), "sea state 3, mid frequency: +1.5, +6.6, +15.8 dB for 3, 12, 55 mm/h");
        Check(ZoneSensorRules.SonarRainRiseDb(0.3, 3, 55) < 0.3, "a low frequency array hardly hears even a downpour");
        Check(ZoneSensorRules.SonarRainRiseDb(20, 3, 12) > m12, "a high frequency sonar hears rain more than a mid frequency one");
        Check(ZoneSensorRules.SonarRainRiseDb(3.5, 6, 12) < m12 / 2 && ZoneSensorRules.SonarRainRiseDb(3.5, 1, 12) > m12 * 2, "the same rain matters less on a rough sea and more on a calm one");
        double prev = 0; bool rising = true;
        foreach (double r in new[] { 0.5, 1, 2, 3, 6, 12, 25, 55, 100 }) { double y = ZoneSensorRules.SonarRainRiseDb(3.5, 3, r); rising &= y > prev; prev = y; }
        Check(rising, "the rise grows with the rain");
    }

    // 4. Cost of one check on a busy zoned weather.
    static void Cost()
    {
        var s = new MissionWeatherSpec { CentreLat = -10.0, CentreLon = 132.4, Baseline = W(1, "SE", "Overcast"), Seed = 31, Regime = new MissionWeatherRegime { Rain = 0.45, Thunder = 0.2, Fog = 0.1, Source = "test" } };
        s.Changes.Add(new ScriptedWeather { AtSeconds = 1080, Name = "Event Squall", Rain = true, Clouds = "Broken_2", SeaState = 3 });
        var f = new MissionWeatherField(s);
        f.Prepare(6 * 3600);
        var sw = Stopwatch.StartNew();
        int lines = 40000;
        double sum = 0;
        for (int i = 0; i < lines; i++)
            sum += f.InfraredLossDb((i % 40 - 20) * 3, (i / 400 - 50) * 1.5, 15, (i % 40 - 20) * 3 + 8, (i / 400 - 50) * 1.5 + 6, 15, (i % 600) * 30, s.Baseline, 4, out _);
        double line = sw.Elapsed.TotalMilliseconds * 1000 / lines;
        sw.Restart();
        int points = 200000;
        for (int i = 0; i < points; i++)
        {
            var p = f.Probe((i % 40 - 20) * 3, (i / 400 - 250) * 0.3, (i % 600) * 30, s.Baseline);
            sum += ZoneSensorRules.SonarRainRiseDb(3.5, p.Weather.SeaState, p.RainMmH);
        }
        double point = sw.Elapsed.TotalMilliseconds * 1000 / points;
        Console.WriteLine("cost: " + f.Cells.Count + " cells; an infrared lock range through 10 nm of weather " + F(line) + " us; a sonar's sea noise " + F(point, "0.00") + " us");
        Check(line < 30 && point < 10 && sum > 0, "an infrared line under 30 us and a sonar read under 10 us (" + F(line) + ", " + F(point, "0.00") + ")");
    }

    // 5. The game binding.
    static readonly string[] NeedsUnity =
    {
        "SeaPower.Environment.getOceanNoise", "SeaPower.Sonar.SchedulePassiveBatch", "SeaPower.Sonar.ScheduleActiveBatch",
        "SeaPower.ActivePassiveSonarSeeker.searchForTarget", "SeaPower.IRSeeker.isInRange", "SeaPower.SensorUtils.IRSeekerLockRange",
    };

    static string Name(MethodBase m) => m.DeclaringType.FullName + "." + m.Name;
    static Type Plain(Type t) => t.IsByRef ? t.GetElementType() : t;

    static void Callback(MethodBase target, Type owner, string name, string kind)
    {
        if (name == null) return;
        string where = Name(target) + " " + kind + " " + owner.Name + "." + name;
        var m = owner.GetMethod(name, All);
        Check(m != null && m.IsStatic, where + " exists and is static");
        Type returns = (target as MethodInfo)?.ReturnType ?? typeof(void);
        if (kind == "finalizer") Check(m.ReturnType == typeof(Exception), where + " returns Exception");
        else Check(m.ReturnType == typeof(void), where + " returns void (a prefix never skips the game's method)");
        var tps = target.GetParameters();
        foreach (var p in m.GetParameters())
        {
            var pt = Plain(p.ParameterType);
            switch (p.Name)
            {
                case "__result":
                    Check(kind == "postfix" && pt == returns, where + ": __result is the target's " + returns.Name);
                    break;
                case "__instance":
                    Check(!target.IsStatic && pt.IsAssignableFrom(target.DeclaringType), where + ": __instance is a " + target.DeclaringType.Name);
                    break;
                case "__exception":
                    Check(kind == "finalizer" && pt == typeof(Exception) && !p.ParameterType.IsByRef, where + ": __exception");
                    break;
                default:
                    var tp = tps.FirstOrDefault(x => x.Name == p.Name);
                    Check(tp != null, where + ": the target still has a parameter " + p.Name);
                    Check(pt.IsAssignableFrom(Plain(tp.ParameterType)), where + ": " + p.Name + " is a " + Plain(tp.ParameterType).Name);
                    Check(!p.ParameterType.IsByRef, where + ": " + p.Name + " is only read");
                    break;
            }
        }
    }

    static int Binding(string refs, string runtime, out int signatureOnly)
    {
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        var rt = Assembly.LoadFrom(runtime);
        var game = Assembly.LoadFrom(Path.Combine(refs, "Seapower-Scripts.dll"));
        var console = Console.Out;
        var log = new StringWriter();
        Console.SetOut(log);
        int applied = 0; signatureOnly = 0;
        const string id = "sest.review.sensor-weather";
        var patched = new List<MethodBase>();
        try
        {
            var sw = rt.GetType("Sest.RuntimeFixes.SensorWeather", true);
            var planType = rt.GetType("Sest.RuntimeFixes.HookPlan", true);
            object Field(object o, string n) => planType.GetField(n, All).GetValue(o);
            var ir = ((Array)sw.GetMethod("InfraredPlan", All).Invoke(null, null)).Cast<object>().ToList();
            var sonar = ((Array)sw.GetMethod("SonarPlan", All).Invoke(null, null)).Cast<object>().ToList();
            var all = ir.Concat(sonar).ToList();
            var names = all.Select(h => Name((MethodBase)Field(h, "Target"))).ToList();
            Check(names.SequenceEqual(new[]
            {
                "SeaPower.IRSeeker.isInRange", "SeaPower.SensorUtils.IRSeekerLockRange",
                "SeaPower.Environment.getOceanNoise", "SeaPower.Sonar.SchedulePassiveBatch", "SeaPower.Sonar.ScheduleActiveBatch", "SeaPower.ActivePassiveSonarSeeker.searchForTarget",
            }), "the hooked methods: " + string.Join(", ", names));
            Check(sw.GetField("seekerWeapon", All).GetValue(null) != null, "the seeker's own weapon (SeekerBase._ammoObject) is reachable");

            // What the callbacks read is still where the game keeps it.
            Type G(string n) => game.GetType("SeaPower." + n, true);
            var lockRange = (MethodInfo)Field(ir[1], "Target");
            Check(lockRange.IsStatic && lockRange.GetParameters().Select(p => p.Name).SequenceEqual(new[] { "ap", "target", "fromPos" }), "IRSeekerLockRange(ap, target, fromPos)");
            var band = G("SeekerBand");
            Check(Enum.GetNames(band).SequenceEqual(new[] { "Unspecified", "NearIR", "MidIR", "LongIR" }), "SeekerBand: Unspecified, NearIR, MidIR, LongIR (0 to 3)");
            var freq = G("SonarParameters").GetNestedType("SonarFrequency", All);
            Check(Enum.GetNames(freq).SequenceEqual(new[] { "Undefined", "LF", "MF", "HF" }), "SonarFrequency: Undefined, LF, MF, HF (0 to 3)");
            foreach (var n in new[] { "_frequency", "_frequencyKHz", "_secondaryActiveFrequency", "_secondaryActiveFrequencyKHz" })
                Check(G("SonarParameters").GetField(n, All) != null, "SonarParameters." + n);
            foreach (var n in new[] { "_rainNoise", "_perSeaStateNoise", "_baseAmbientOceanNoise" })
                Check(G("SonarEnvironmentParameters").GetField(n, All)?.FieldType == typeof(float), "SonarEnvironmentParameters." + n);
            var bandFactor = G("SonarAcoustics").GetMethod("RainNoiseBandFactor", All);
            Check(bandFactor != null && bandFactor.IsStatic && bandFactor.ReturnType == typeof(float), "SonarAcoustics.RainNoiseBandFactor");
            Check((float)bandFactor.Invoke(null, new[] { Enum.ToObject(freq, 1) }) == 0.25f && (float)bandFactor.Invoke(null, new[] { Enum.ToObject(freq, 2) }) == 1f &&
                  (float)bandFactor.Invoke(null, new[] { Enum.ToObject(freq, 3) }) == 1.5f, "the game's rain cap by band: x0.25 low, x1 mid, x1.5 high frequency");
            // The game's own power sum drops a level 20 dB under the other: why its 20 dB rain noise is silent.
            var logAdd = G("SonarAcoustics").GetMethod("LogAddDB", All);
            Check((float)logAdd.Invoke(null, new object[] { 77f, 20f }) == 77f && (float)logAdd.Invoke(null, new object[] { 77f, 30f }) == 77f, "the game's rain noise (20 dB, 30 for high frequency) adds nothing to a 77 dB sea");
            foreach (var n in new[] { "IsRaining", "IsSnowing", "IsFog", "IsLightning", "SeaState", "CloudsCoverage" })
                Check(G("Environment").GetProperty(n, All) != null, "Environment." + n);
            foreach (var n in new[] { "_cloudLayerBlendStartHeight", "_cloudLayerBlendEndHeight" })
                Check(G("CloudParameters").GetField(n, All)?.FieldType == typeof(float), "CloudParameters." + n);

            var harmony = new Harmony(id);
            foreach (var h in all)
            {
                var target = (MethodBase)Field(h, "Target");
                var owner = (Type)Field(h, "Owner");
                string before = (string)Field(h, "Before"), after = (string)Field(h, "After"), fin = (string)Field(h, "Finalizer");
                Check(Field(h, "Transpiler") == null, Name(target) + ": no transpiler (the game's own code runs unchanged)");
                Callback(target, owner, before, "prefix");
                Callback(target, owner, after, "postfix");
                Callback(target, owner, fin, "finalizer");
                try
                {
                    planType.GetMethod("Apply", All).Invoke(h, new object[] { id });
                    applied++;
                    patched.Add(target);
                    var info = Harmony.GetPatchInfo(target);
                    bool Has(IEnumerable<Patch> ps, string n) => n == null || ps.Any(p => p.PatchMethod.Name == n && p.PatchMethod.DeclaringType == owner);
                    Check(Has(info.Prefixes, before) && Has(info.Postfixes, after) && Has(info.Finalizers, fin), Name(target) + " carries every callback of its plan");
                }
                catch (TargetInvocationException ex)
                {
                    string chain = "";
                    for (var e = ex.InnerException; e != null; e = e.InnerException) chain += " | " + e.GetType().Name + ": " + e.Message.Split('\n')[0];
                    Check(NeedsUnity.Contains(Name(target)), Name(target) + " should patch outside Unity:" + chain);
                    signatureOnly++;
                }
            }
            Check(applied + signatureOnly == 6, "6 hooks");
            Check((bool)sw.GetProperty("InfraredLive", All).GetValue(null) == false && (bool)sw.GetProperty("SonarLive", All).GetValue(null) == false, "nothing is live until the Runtime installs it");
            string report = (string)sw.GetMethod("Report", All).Invoke(null, null);
            Check(report == "infrared seeker weather off; sonar weather noise off", "the report says so: " + report);
            foreach (var m in patched) harmony.Unpatch(m, HarmonyPatchType.All, id);
        }
        catch
        {
            Console.SetOut(console);
            Console.WriteLine(log.ToString());
            throw;
        }
        finally { Console.SetOut(console); }
        return applied;
    }
}
