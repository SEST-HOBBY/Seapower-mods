using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Sest.RuntimeFixes;

// Weather a mission's author places in the game's mission editor, the pure
// part: no game or Unity types (tests/PlacedWeatherTests.cs runs all of it).
// MissionWeather.cs hands the result to the mission's moving weather
// (MissionWeatherRules.cs), so the view, the sensors, the tactical map's
// weather layer and the forecast all read it. Owner's ask 25 Dec 2026: bring
// MNO's weather into the scenario editor; his choice the same day: zones drawn
// in the editor, a simple switch for detailed random weather, and historical
// data by region.
//
// THE AUTHOR'S TOOL is the editor's own map symbols (Map Symbols: Circle,
// Oval, Rectangle, Polygon, Line, Label), on both game builds. A symbol whose
// label starts with "WX" is weather; every other symbol is left alone. The
// game keeps the symbol through the editor's saves and in saved games, a
// mission opens the same without MNO (the symbol is then only a drawing), and
// nothing here writes to the mission.
//
//   WX thunderstorm                       one storm the size of the shape
//   WX rain, moving 090 at 15 kn          a rain area that tracks east
//   WX heavy rain 20 mm, sea 6            its rain rate and sea state inside
//   WX fog, stays                         fog that does not drift (a strait)
//   WX squall line, 8 nm wide, moving SE at 25 kn     on a Line symbol
//   WX showers                            scattered showers inside the shape
//   WX thunderstorms, numerous, from 0:30 to 3:00     only for those hours
//   WX snow, wind NW                      snow, the wind inside from the NW
//   WX typhoon, 95 kn, moving 320 at 14 kn      a whole storm on its own track
//   WX deep low, moving NE at 25 kn       (MissionStormRules.cs): the shape's
//                                         radius is how far out its gales reach
//
// A shape is where the weather is when it begins (the mission start, or its
// "from" time); it then moves on its own course and speed ("moving 090 at 15
// kn", "moving NE", "at 20 kn"), with the mission's steering flow when none is
// written, or not at all ("stays"). It grows in and dies out over up to 15
// minutes at each end of its hours.
//
// SWITCHES are a symbol of any kind (a Label is the natural one) with one of:
//   WX detailed      the day's random showers, thunderstorms and fog banks
//                    stay on beside the drawn zones (with no WX symbol in a
//                    mission they are on anyway; with drawn zones and no
//                    switch, only the author's zones play). "isolated" or
//                    "numerous" thins or thickens them.
//   WX historical    a loaded weather data set that covers the mission plays
//                    even when the mission has timed weather of its own; with
//                    no data set, the day's weather from the world climate for
//                    the mission's region and date (the same as detailed).
//   WX single        the mission keeps the game's one weather for the whole
//                    map: no zones, no cells, no fronts.
//
// Both mission formats are read from the mission's own text: [MapContent]
// Data (base64url JSON, format 2, game 0.9.3-261216 and later) and the older
// [MapSymbols] sections (default build 0.9.3-261116 and missions not saved
// since). Labels come from [Language_xx] <LabelKey>_<xx>, English first.
internal enum PlacedShape { Circle, Oval, Box, Polygon, Band }

// Solid kinds first (Cyclone and DeepLow become a storm of the mission's, MissionStormRules.cs); from Showers on, the shape is an area the field's drifting cells live in.
internal enum PlacedKind { None, Rain, Thunderstorm, Snow, Fog, Cyclone, DeepLow, Showers, Thunderstorms, Mixed, FogPatches }

internal enum PlacedMode { None, Detailed, Historical, Single }

// What a label says.
internal sealed class PlacedSettings
{
    internal PlacedKind Kind;
    internal PlacedMode Mode;
    internal double RainMmH = double.NaN;      // written rate; NaN: by Intensity and depth
    internal int Intensity;                    // -1 light, 0, 1 heavy
    internal int? SeaState;
    internal string Wind;                      // one of LocalWeatherPolicy.WindPoints
    internal double TowardDeg = double.NaN, SpeedKn = double.NaN;
    internal double WindKn = double.NaN;       // a cyclone's or low's strongest wind
    internal string Title;                     // and what the author calls it ("Typhoon Mina"); null: by its kind
    internal bool Stays;
    internal double FromSeconds, ToSeconds = double.PositiveInfinity;
    internal double Density = PlacedWeatherText.Scattered;
    internal bool DensityWritten;
    internal double WidthNm = double.NaN, RadiusNm = double.NaN;
    internal bool Any => Kind != PlacedKind.None || SeaState.HasValue || Wind != null;
}

internal static class PlacedWeatherText
{
    internal const double Isolated = 0.35, Scattered = 0.7, Numerous = 1.0;
    internal const double MaxSpeedKn = 60;

    private const RegexOptions Opt = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
    private static readonly Regex Prefix = new Regex(@"^\s*(?:wx|weather|metoc)(?![a-z])[\s:;,.\-]*", Opt);
    private const string Num = @"(\d+(?:\.\d+)?)";
    private const string Dir = @"(\d{1,3}|north[\s-]?east|north[\s-]?west|south[\s-]?east|south[\s-]?west|north|east|south|west|nne|ene|ese|sse|ssw|wsw|wnw|nnw|ne|nw|se|sw|n|e|s|w)";
    private const string Knots = @"\s*(?:kn|kt|kts|knots?)\b";
    private const string Time = @"(?:(\d{1,3}):(\d{2})|" + Num + @"\s*(hours?|hrs?|h|minutes?|mins?|m)\b)";
    private static readonly Regex Move = new Regex(@"\b(?:moving|moves|move|heading|headed|tracking|tracks|drifting|drifts|course|towards?)\s+(?:to\s+|towards?\s+)?(?:the\s+)?" + Dir +
                                                   @"(?![a-z0-9])\s*(?:deg(?:rees)?\b|°)?(?:\s*(?:,|at|@)?\s*" + Num + Knots + ")?", Opt);
    private static readonly Regex Slash = new Regex(@"(?<![\d.:])(\d{3})\s*/\s*" + Num + @"(?:" + Knots + @")?(?![\d:])", Opt);
    private static readonly Regex Speed = new Regex(@"(?<![\d.])" + Num + Knots, Opt);
    private static readonly Regex StaysWord = new Regex(@"\b(?:stays|stay|static|stationary|fixed|anchored|holds|hold)\b", Opt);
    private static readonly Regex From = new Regex(@"\b(?:from|after|at|appears|starts?)\s+(?:at\s+)?" + Time, Opt);
    private static readonly Regex To = new Regex(@"\b(?:to|until|till|ends?|ending|gone by)\s+(?:at\s+)?" + Time, Opt);
    private static readonly Regex For = new Regex(@"\b(?:for|lasts?|lasting)\s+" + Time, Opt);
    private static readonly Regex Sea = new Regex(@"\b(?:sea(?:\s*state)?|ss)\s*(\d)\b", Opt);
    private static readonly Regex WindWord = new Regex(@"\bwind\s+(?:from\s+)?(?:the\s+)?" + Dir + @"(?![a-z0-9])", Opt);
    private static readonly Regex Mm = new Regex(@"(?<![\d.])" + Num + @"\s*mm\b", Opt);
    private static readonly Regex Wide = new Regex(@"(?<![\d.])" + Num + @"\s*nm\s*wide\b|\bwidth\s*" + Num, Opt);
    private static readonly Regex Radius = new Regex(@"\bradius\s*" + Num + @"|(?<![\d.])" + Num + @"\s*nm\s*radius\b", Opt);

    private static readonly Regex CycloneWord = new Regex(@"\b(super\s*typhoon|typhoon|hurricane|tropical\s+(?:storm|cyclone|depression)|cyclone)\b", Opt);
    private static readonly Regex LowWord = new Regex(@"\b(deep\s+low|storm\s+low|gale\s+low|winter\s+storm|polar\s+low|depression|gale|low)\b", Opt);
    private static readonly Regex Named = new Regex(@"\b(?:named|called)\s+([a-z][a-z'\-]{1,19})", Opt);
    private static readonly Regex Winds = new Regex(@"\bwinds?\s+(?:to\s+|of\s+|up\s+to\s+)?" + Num + Knots + @"|(?<![\d.])" + Num + Knots + @"(?:\s+winds?\b)?", Opt);
    private static readonly Regex Category = new Regex(@"\bcat(?:egory)?\.?\s*([1-5])\b", Opt);
    private static readonly double[] CategoryKn = { 70, 90, 105, 125, 145 };

    private static bool Leads(string s, string words) => Regex.IsMatch(s, @"^(?:" + words + @")\b", Opt);
    private static bool Has(string s, string words) => Regex.IsMatch(s, @"\b(?:" + words + @")\b", Opt);
    private static double D(string v) => double.Parse(v, CultureInfo.InvariantCulture);

    // A compass word or a number as degrees; NaN when neither.
    internal static double Degrees(string word)
    {
        string w = (word ?? "").Trim().ToLowerInvariant().Replace("-", "").Replace(" ", "");
        if (w.Length == 0) return double.NaN;
        if (char.IsDigit(w[0])) return double.TryParse(w, NumberStyles.Float, CultureInfo.InvariantCulture, out double d) && d <= 360 ? d % 360 : double.NaN;
        switch (w)
        {
            case "n": case "north": return 0;
            case "nne": return 22.5;
            case "ne": case "northeast": return 45;
            case "ene": return 67.5;
            case "e": case "east": return 90;
            case "ese": return 112.5;
            case "se": case "southeast": return 135;
            case "sse": return 157.5;
            case "s": case "south": return 180;
            case "ssw": return 202.5;
            case "sw": case "southwest": return 225;
            case "wsw": return 247.5;
            case "w": case "west": return 270;
            case "wnw": return 292.5;
            case "nw": case "northwest": return 315;
            case "nnw": return 337.5;
        }
        return double.NaN;
    }

    private static double Seconds(Match m, int g)
    {
        if (m.Groups[g].Success) return int.Parse(m.Groups[g].Value, CultureInfo.InvariantCulture) * 3600.0 + int.Parse(m.Groups[g + 1].Value, CultureInfo.InvariantCulture) * 60.0;
        double v = D(m.Groups[g + 2].Value);
        return m.Groups[g + 3].Value.StartsWith("h", StringComparison.OrdinalIgnoreCase) ? v * 3600 : v * 60;
    }

    // Whether a label is weather at all ("WX ...").
    internal static bool IsWeather(string label) => label != null && Prefix.IsMatch(Clean(label));

    private static string Clean(string label) => (label ?? "").Replace("\\n", " ").Replace('\n', ' ').Replace('\r', ' ').Replace('\t', ' ');

    // What a label says; null when it is not a WX label. notes: what was not
    // understood (for the log; the rest of the label still counts).
    internal static PlacedSettings Parse(string label, List<string> notes = null)
    {
        string s = Clean(label);
        var p = Prefix.Match(s);
        if (!p.Success) return null;
        s = s.Substring(p.Length).Trim();
        var r = new PlacedSettings();

        // Switches.
        // Switches: the first word after WX (a zone's own words never switch the mission).
        if (Leads(s, "single|uniform|one weather|off|plain|simple")) { r.Mode = PlacedMode.Single; return r; }
        if (Leads(s, "historical|historic|history|data ?set|data|reanalysis|observed")) r.Mode = PlacedMode.Historical;
        else if (Leads(s, "detailed|detail|auto|automatic|random|randomi[sz]ed|dynamic|climate|climatology")) r.Mode = PlacedMode.Detailed;

        if (Has(s, "isolated|few|sparse")) { r.Density = Isolated; r.DensityWritten = true; }
        else if (Has(s, "numerous|widespread|many|frequent")) { r.Density = Numerous; r.DensityWritten = true; }
        else if (Has(s, "scattered|occasional")) { r.Density = Scattered; r.DensityWritten = true; }
        if (r.Mode != PlacedMode.None) return r;

        // Movement and hours first: their numbers are then out of the way.
        var m = Move.Match(s);
        if (m.Success)
        {
            r.TowardDeg = Degrees(m.Groups[1].Value);
            if (m.Groups[2].Success) r.SpeedKn = D(m.Groups[2].Value);
            s = s.Remove(m.Index, m.Length).Insert(m.Index, " ");
        }
        else if ((m = Slash.Match(s)).Success && D(m.Groups[1].Value) <= 360)
        {
            r.TowardDeg = D(m.Groups[1].Value) % 360; r.SpeedKn = D(m.Groups[2].Value);
            s = s.Remove(m.Index, m.Length).Insert(m.Index, " ");
        }
        // A whole storm: what is left in knots is its wind, not its speed.
        bool cyclone = CycloneWord.IsMatch(s);
        if (cyclone || (LowWord.IsMatch(s) && !Has(s, "fog|mist|haze|snow|rain|showers?|thunder|thunderstorms?|squalls?")))
        {
            r.Kind = cyclone ? PlacedKind.Cyclone : PlacedKind.DeepLow;
            var word = (cyclone ? CycloneWord : LowWord).Match(s).Value.Trim();
            word = char.ToUpperInvariant(word[0]) + word.Substring(1).ToLowerInvariant();
            if ((m = Named.Match(s)).Success) r.Title = word + " " + char.ToUpperInvariant(m.Groups[1].Value[0]) + m.Groups[1].Value.Substring(1).ToLowerInvariant();
            else if (word != "Cyclone" && word != "Low") r.Title = word;
            if ((m = Winds.Match(s)).Success) { r.WindKn = D(m.Groups[m.Groups[1].Success ? 1 : 2].Value); s = s.Remove(m.Index, m.Length).Insert(m.Index, " "); }
            else if ((m = Category.Match(s)).Success) r.WindKn = CategoryKn[int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) - 1];
            if (r.WindKn < 40) { notes?.Add("a storm of " + r.WindKn.ToString("0", CultureInfo.InvariantCulture) + " kn read as 40 kn"); r.WindKn = 40; }
        }
        if (double.IsNaN(r.SpeedKn) && (m = Speed.Match(s)).Success) { r.SpeedKn = D(m.Groups[1].Value); s = s.Remove(m.Index, m.Length).Insert(m.Index, " "); }
        if (!double.IsNaN(r.SpeedKn) && r.SpeedKn > MaxSpeedKn) { notes?.Add("speed " + r.SpeedKn.ToString("0.#", CultureInfo.InvariantCulture) + " kn read as " + MaxSpeedKn + " kn"); r.SpeedKn = MaxSpeedKn; }
        if (StaysWord.IsMatch(s) || r.SpeedKn == 0) { r.Stays = true; r.SpeedKn = 0; }

        if ((m = From.Match(s)).Success) r.FromSeconds = Seconds(m, 1);
        if ((m = To.Match(s)).Success) r.ToSeconds = Seconds(m, 1);
        else if ((m = For.Match(s)).Success) r.ToSeconds = r.FromSeconds + Seconds(m, 1);
        if (r.ToSeconds <= r.FromSeconds) { notes?.Add("its hours end before they begin: read as the whole mission"); r.FromSeconds = 0; r.ToSeconds = double.PositiveInfinity; }

        if ((m = Sea.Match(s)).Success) r.SeaState = Math.Max(0, Math.Min(9, int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)));
        if ((m = WindWord.Match(s)).Success)
        {
            double deg = Degrees(m.Groups[1].Value);
            if (!double.IsNaN(deg)) r.Wind = LocalWeatherPolicy.WindPoints[(int)Math.Round(deg / 45) % 8];
            s = s.Remove(m.Index, m.Length).Insert(m.Index, " ");
        }
        if ((m = Mm.Match(s)).Success) r.RainMmH = Math.Max(0.1, Math.Min(150, D(m.Groups[1].Value)));
        if ((m = Wide.Match(s)).Success) r.WidthNm = D(m.Groups[m.Groups[1].Success ? 1 : 2].Value);
        if ((m = Radius.Match(s)).Success) r.RadiusNm = D(m.Groups[m.Groups[1].Success ? 1 : 2].Value);
        if (r.Kind != PlacedKind.None) return r;
        r.Intensity = Has(s, "heavy|torrential|downpour|intense|violent") ? 1 : Has(s, "light|drizzle|weak") ? -1 : 0;

        // The kind: the first that fits, most telling first.
        bool storms = Has(s, "thunderstorms|storms|cells|tstorms"), showers = Has(s, "showers");
        if (Has(s, "snow|blizzard|sleet|snowfall")) r.Kind = PlacedKind.Snow;
        else if (storms && showers) r.Kind = PlacedKind.Mixed;
        else if (storms) r.Kind = PlacedKind.Thunderstorms;
        else if (showers) r.Kind = PlacedKind.Showers;
        else if (Has(s, "fog patches|fog banks|patchy fog|fog patch")) r.Kind = PlacedKind.FogPatches;
        else if (Has(s, "thunderstorm|storm|squall|squalls|thunder|cb|cumulonimbus|tstorm")) r.Kind = PlacedKind.Thunderstorm;
        else if (Has(s, "rain|shower|drizzle|downpour|rainband")) r.Kind = PlacedKind.Rain;
        else if (Has(s, "fog|mist|haze")) r.Kind = PlacedKind.Fog;
        if (!r.Any) notes?.Add("no weather word in it (rain, thunderstorm, showers, snow, fog, sea, wind)");
        return r;
    }
}

// One placed weather: a solid area (rain, a storm, snow, fog, or only its sea
// state and wind) or an area of scattered cells. Geometry in the field's frame
// (nm east and north of the map centre), as it stands when it begins.
internal sealed class PlacedWeather
{
    internal string Id, Label;
    internal PlacedKind Kind;
    internal PlacedShape Shape;
    internal double East, North;         // its centre when it begins
    internal double Rx, Ry;              // half extents across and along BearingDeg (a circle: its radius twice; a band: Rx its half width)
    internal double BearingDeg;          // the way its long axis (Ry) points, 0 = north
    internal double[] Px, Py;            // a polygon's ring or a band's line, from the centre
    internal double Reach;               // every point of it lies within this of the centre
    internal double Inner;               // a polygon's depth scale: how far inside counts as its middle
    internal double RainMmH = double.NaN;
    internal int Intensity;
    internal int? SeaState;
    internal string Wind;
    internal double TowardDeg = double.NaN, SpeedKn = double.NaN;   // NaN: the mission's steering flow
    internal double FromSeconds, ToSeconds = double.PositiveInfinity;
    internal double Density = PlacedWeatherText.Scattered;
    internal double WindKn = double.NaN;                            // a whole storm's strongest wind
    internal string Title;
    internal bool South;                                            // it lies south of the equator
    internal bool WholeStorm => Kind == PlacedKind.Cyclone || Kind == PlacedKind.DeepLow;
    internal bool Scatter => Kind >= PlacedKind.Showers;
    // Set by the field (MissionWeatherField): its drift, nm a second.
    internal double Vx, Vy;

    internal const double RampSeconds = 900;

    // 0 outside its hours, growing to 1 over the ramp at each end (none at a
    // start with the mission, none at an end that never comes).
    internal double Life(double t)
    {
        if (t < FromSeconds || t > ToSeconds) return 0;
        double ramp = double.IsInfinity(ToSeconds) ? RampSeconds : Math.Min(RampSeconds, (ToSeconds - FromSeconds) / 4);
        if (ramp <= 0) return 1;
        double a = FromSeconds > 0 ? (t - FromSeconds) / ramp : 1, b = double.IsInfinity(ToSeconds) ? 1 : (ToSeconds - t) / ramp;
        return Math.Max(0, Math.Min(1, Math.Min(a, b)));
    }

    internal void CentreAt(double t, out double e, out double n)
    {
        double dt = t - FromSeconds;
        e = East + Vx * dt; n = North + Vy * dt;
    }

    // How deep a point lies in it at t: 0 at its edge to 1 in its middle; -1 outside.
    internal double Depth(double eastNm, double northNm, double t)
    {
        double g = Life(t);
        if (g <= 0) return -1;
        double scale = Math.Sqrt(g);
        CentreAt(t, out double ce, out double cn);
        double dx = (eastNm - ce) / scale, dy = (northNm - cn) / scale;
        if (dx * dx + dy * dy > Reach * Reach) return -1;
        switch (Shape)
        {
            case PlacedShape.Circle:
            {
                double q = Math.Sqrt(dx * dx + dy * dy) / Rx;
                return q >= 1 ? -1 : 1 - q;
            }
            case PlacedShape.Oval:
            case PlacedShape.Box:
            {
                double b = BearingDeg * Math.PI / 180, sin = Math.Sin(b), cos = Math.Cos(b);
                double along = dx * sin + dy * cos, across = dx * cos - dy * sin;
                if (Shape == PlacedShape.Oval)
                {
                    double q = Math.Sqrt(across * across / (Rx * Rx) + along * along / (Ry * Ry));
                    return q >= 1 ? -1 : 1 - q;
                }
                double qx = Math.Abs(across) / Rx, qy = Math.Abs(along) / Ry;
                if (qx >= 1 || qy >= 1) return -1;
                return Math.Min((1 - qx) * Rx, (1 - qy) * Ry) / Math.Min(Rx, Ry);
            }
            case PlacedShape.Polygon:
            {
                if (!PlacedGeometry.Inside(Px, Py, dx, dy)) return -1;
                return Math.Min(1, PlacedGeometry.EdgeDistance(Px, Py, dx, dy, true) / Inner);
            }
            default:
            {
                double d = PlacedGeometry.EdgeDistance(Px, Py, dx, dy, false);
                return d >= Rx ? -1 : 1 - d / Rx;
            }
        }
    }

    // Its outline at t (field nm), closed; empty outside its hours. shrink: 1
    // the edge, less for an inner line (a storm's core).
    internal List<double[]> Outline(double t, double shrink = 1, int segments = 24)
    {
        var pts = new List<double[]>();
        double g = Life(t);
        if (g <= 0) return pts;
        double scale = Math.Sqrt(g);
        CentreAt(t, out double ce, out double cn);
        double b = BearingDeg * Math.PI / 180, sin = Math.Sin(b), cos = Math.Cos(b);
        void Add(double across, double along) => pts.Add(new[] { ce + scale * (across * cos + along * sin), cn + scale * (-across * sin + along * cos) });
        switch (Shape)
        {
            case PlacedShape.Circle:
            case PlacedShape.Oval:
                for (int i = 0; i < segments; i++) { double a = 2 * Math.PI * i / segments; Add(Rx * shrink * Math.Sin(a), Ry * shrink * Math.Cos(a)); }
                break;
            case PlacedShape.Box:
            {
                double inset = (1 - shrink) * Math.Min(Rx, Ry), x = Rx - inset, y = Ry - inset;
                Add(-x, -y); Add(-x, y); Add(x, y); Add(x, -y);
                break;
            }
            case PlacedShape.Polygon:
                // Toward the centre by the same share (exact for a convex shape, near enough for a drawing).
                for (int i = 0; i < Px.Length; i++) pts.Add(new[] { ce + scale * Px[i] * shrink, cn + scale * Py[i] * shrink });
                break;
            default:
            {
                // Down one side of the line and back up the other.
                double w = Rx * shrink;
                var left = new List<double[]>(); var right = new List<double[]>();
                for (int i = 0; i < Px.Length; i++)
                {
                    int a = Math.Max(0, i - 1), c = Math.Min(Px.Length - 1, i + 1);
                    double tx = Px[c] - Px[a], ty = Py[c] - Py[a], l = Math.Sqrt(tx * tx + ty * ty);
                    if (l < 1e-9) continue;
                    double nx = -ty / l, ny = tx / l;
                    left.Add(new[] { ce + scale * (Px[i] + nx * w), cn + scale * (Py[i] + ny * w) });
                    right.Add(new[] { ce + scale * (Px[i] - nx * w), cn + scale * (Py[i] - ny * w) });
                }
                right.Reverse();
                pts.AddRange(left); pts.AddRange(right);
                break;
            }
        }
        return pts;
    }

    // "Thunderstorm", "Rain area", "Scattered showers" ... for the map and the log.
    internal string Words()
    {
        switch (Kind)
        {
            case PlacedKind.Rain: return Intensity > 0 ? "Heavy rain" : Intensity < 0 ? "Light rain" : "Rain";
            case PlacedKind.Thunderstorm: return Shape == PlacedShape.Band ? "Squall line" : "Thunderstorm";
            case PlacedKind.Snow: return Intensity > 0 ? "Heavy snow" : "Snow";
            case PlacedKind.Fog: return "Fog";
            case PlacedKind.Cyclone: return Title ?? "Tropical cyclone";
            case PlacedKind.DeepLow: return Title ?? "Deep low";
            case PlacedKind.Showers: return Amount() + " showers";
            case PlacedKind.Thunderstorms: return Amount() + " thunderstorms";
            case PlacedKind.Mixed: return Amount() + " showers and thunderstorms";
            case PlacedKind.FogPatches: return "Fog patches";
        }
        return SeaState.HasValue ? "Sea state " + SeaState.Value.ToString(CultureInfo.InvariantCulture) + " area" : "Wind " + Wind + " area";
    }

    private string Amount() => Density <= 0.5 ? "Isolated" : Density >= 0.95 ? "Numerous" : "Scattered";
}

internal static class PlacedGeometry
{
    // Even-odd rule; the ring need not repeat its first point.
    internal static bool Inside(double[] px, double[] py, double x, double y)
    {
        bool inside = false;
        for (int i = 0, j = px.Length - 1; i < px.Length; j = i++)
            if ((py[i] > y) != (py[j] > y) && x < (px[j] - px[i]) * (y - py[i]) / (py[j] - py[i]) + px[i]) inside = !inside;
        return inside;
    }

    // The distance from a point to the nearest edge of a ring (closed) or line.
    internal static double EdgeDistance(double[] px, double[] py, double x, double y, bool closed)
    {
        double best = double.PositiveInfinity;
        int n = px.Length;
        for (int i = closed ? 0 : 1; i < n; i++)
        {
            int j = (i + n - 1) % n;
            double ax = px[j], ay = py[j], bx = px[i] - ax, by = py[i] - ay;
            double l2 = bx * bx + by * by, u = l2 < 1e-12 ? 0 : Math.Max(0, Math.Min(1, ((x - ax) * bx + (y - ay) * by) / l2));
            double ex = ax + u * bx - x, ey = ay + u * by - y;
            best = Math.Min(best, ex * ex + ey * ey);
        }
        return Math.Sqrt(best);
    }
}

// A map symbol as the mission holds it (either format).
internal sealed class PlacedSymbol
{
    internal string Id, Kind, Label;
    internal double Lat = double.NaN, Lon = double.NaN;
    internal double RadiusNm = double.NaN, RadiusXNm = double.NaN, RadiusYNm = double.NaN, WidthNm = double.NaN, HeightNm = double.NaN, BearingDeg;
    internal readonly List<double[]> Points = new List<double[]>();   // { lat, lon }
}

internal sealed class PlacedWeatherPlan
{
    internal PlacedMode Mode;
    internal double DetailedDensity = PlacedWeatherText.Scattered;
    internal bool DetailedDensityWritten;
    internal readonly List<PlacedWeather> Areas = new List<PlacedWeather>();
    internal readonly List<string> Notes = new List<string>();
    internal int Symbols, WeatherSymbols;
    internal bool Any => Mode != PlacedMode.None || Areas.Count > 0;
    internal const double MaxFieldRadiusNm = 400;

    // Into a mission's weather: the areas, whether the day's own cells stay
    // (the detailed and historical switches) and how many, and a field wide
    // enough to sow cells over every area of scattered cells.
    internal void ApplyTo(MissionWeatherSpec spec)
    {
        spec.Placed.Clear();
        spec.Placed.AddRange(Areas.Where(a => !a.WholeStorm));
        // A cyclone or a deep low is a storm of the mission's own, moving by itself (MissionStormRules.cs).
        spec.Storms.RemoveAll(s => s.Placed);
        foreach (var a in Areas.Where(a => a.WholeStorm))
        {
            var s = MissionStorm.Shape(a.Words(), a.Kind == PlacedKind.Cyclone, a.South, a.WindKn, Math.Sqrt(a.Rx * a.Ry), true);
            s.Placed = true;
            s.East = a.East; s.North = a.North; s.FromSeconds = a.FromSeconds; s.ToSeconds = a.ToSeconds;
            s.TowardDeg = a.TowardDeg; s.SpeedKn = a.SpeedKn;    // NaN: with the mission's flow (MissionWeatherField)
            s.Snow = spec.Baseline.Snow && !s.Tropical;
            spec.Storms.Add(s);
        }
        spec.KeepDay = Mode == PlacedMode.Detailed || Mode == PlacedMode.Historical;
        spec.DayAmount = !DetailedDensityWritten ? 1 : DetailedDensity <= 0.5 ? 0.5 : DetailedDensity >= 0.95 ? 1.6 : 1;
        foreach (var a in Areas.Where(a => a.Scatter))
            spec.RadiusNm = Math.Max(spec.RadiusNm, Math.Min(MaxFieldRadiusNm, Math.Sqrt(a.East * a.East + a.North * a.North) + a.Reach + 10));
    }

    // One line for the log.
    internal string Summary() =>
        WeatherSymbols + " WX map symbol" + (WeatherSymbols == 1 ? "" : "s") + " of " + Symbols + ": " + Areas.Count + " weather area" + (Areas.Count == 1 ? "" : "s") +
        (Areas.Count == 0 ? "" : " (" + string.Join("; ", Areas.Take(8).Select(a => a.Words() + " " + a.East.ToString("+0;-0", CultureInfo.InvariantCulture) + " E " + a.North.ToString("+0;-0", CultureInfo.InvariantCulture) + " N")) + (Areas.Count > 8 ? "; ..." : "") + ")") +
        (Mode == PlacedMode.None ? "" : ", switch: " + Mode.ToString().ToLowerInvariant());
}

internal static class PlacedWeatherReader
{
    internal const int MaxAreas = 64, MaxPoints = 200;
    // A lone thunderstorm wider than this either way reads as an area of thunderstorms.
    internal const double LoneStormHalfNm = 20;
    internal const double DefaultRadiusNm = 10, DefaultBandWidthNm = 8, DefaultStormRadiusNm = 100;
    private static readonly string[] Languages = { "en", "de", "fr", "es", "it", "pl", "ru", "cn", "jp", "ko", "pt", "tr", "cz", "uk" };

    private static double D(object o) => o is double d ? d : double.NaN;
    private static double Dt(string s) => double.TryParse((s ?? "").Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double d) ? d : double.NaN;

    // Every map symbol of a mission: ini(section, key) gives "" for a missing key.
    internal static List<PlacedSymbol> Symbols(Func<string, string, string> ini, List<string> notes)
    {
        var list = new List<PlacedSymbol>();
        string data = (ini("MapContent", "Data") ?? "").Trim();
        if (data.Length > 0)
        {
            try { FromJson(Decode(data), list); }
            catch (Exception e) { notes?.Add("the mission's [MapContent] does not read (" + e.Message + ")"); }
        }
        if (int.TryParse((ini("MapSymbols", "NumberOfSymbols") ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) && n > 0)
            for (int i = 1; i <= Math.Min(n, 2000); i++)
            {
                string section = (ini("MapSymbols", "Symbol" + i.ToString(CultureInfo.InvariantCulture)) ?? "").Trim();
                if (section.Length == 0 || list.Any(x => x.Id == section)) continue;
                var s = new PlacedSymbol { Id = section, Kind = (ini(section, "Kind") ?? "").Trim(), Label = (ini(section, "LabelKey") ?? "").Trim() };
                if (s.Label.Length == 0) s.Label = section + "Label";
                var c = GeoPoint(ini(section, "GeoPoint"));
                if (c != null) { s.Lat = c[0]; s.Lon = c[1]; }
                s.RadiusNm = Dt(ini(section, "RadiusNm")); s.RadiusXNm = Dt(ini(section, "RadiusXNm")); s.RadiusYNm = Dt(ini(section, "RadiusZNm"));
                s.WidthNm = Dt(ini(section, "WidthNm")); s.HeightNm = Dt(ini(section, "HeightNm"));
                double b = Dt(ini(section, "Bearing"));
                s.BearingDeg = double.IsNaN(b) ? 0 : b;
                for (int k = 1; k <= MaxPoints; k++)
                {
                    var p = GeoPoint(ini(section, "GeoPoint" + k.ToString(CultureInfo.InvariantCulture)));
                    if (p == null) break;
                    s.Points.Add(p);
                }
                list.Add(s);
            }
        // LabelKey to its text.
        foreach (var s in list)
        {
            string key = s.Label, text = null;
            if (!string.IsNullOrEmpty(key))
                foreach (string code in Languages)
                {
                    string v = ini("Language_" + code, key + "_" + code);
                    if (string.IsNullOrWhiteSpace(v)) v = ini("Language_" + code, key);
                    if (string.IsNullOrWhiteSpace(v)) continue;
                    text ??= v;
                    if (PlacedWeatherText.IsWeather(v)) { text = v; break; }
                }
            s.Label = text ?? "";
        }
        return list;
    }

    private static double[] GeoPoint(string raw)
    {
        var parts = (raw ?? "").Split(',');
        int skip = parts.Length > 0 && parts[0].Trim().Equals("geo", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
        if (parts.Length < skip + 2) return null;
        double lat = Dt(parts[skip]), lon = Dt(parts[skip + 1]);
        return double.IsNaN(lat) || double.IsNaN(lon) || Math.Abs(lat) > 90 || Math.Abs(lon) > 180 ? null : new[] { lat, lon };
    }

    // The game's Base64Url: '-' and '_' for '+' and '/', no padding.
    internal static string Decode(string data)
    {
        string b = data.Replace('-', '+').Replace('_', '/');
        b = b.PadRight((b.Length + 3) / 4 * 4, '=');
        return new UTF8Encoding(false, true).GetString(Convert.FromBase64String(b));
    }

    internal static string Encode(string json) => Convert.ToBase64String(Encoding.UTF8.GetBytes(json)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static void FromJson(string json, List<PlacedSymbol> into)
    {
        if (!(StormSidecar.ParseJson(json) is Dictionary<string, object> root) || !root.TryGetValue("symbols", out var sy) || !(sy is List<object> symbols)) return;
        foreach (var o in symbols)
        {
            if (!(o is Dictionary<string, object> d)) continue;
            var s = new PlacedSymbol
            {
                Id = d.TryGetValue("id", out var id) ? id as string : null,
                Kind = d.TryGetValue("kind", out var k) ? k as string ?? "" : "",
                Label = d.TryGetValue("labelKey", out var l) ? l as string ?? "" : "",
            };
            if (d.TryGetValue("geometry", out var go) && go is Dictionary<string, object> g)
            {
                if (g.TryGetValue("centre", out var c) && c is List<object> cl && cl.Count >= 2) { s.Lat = D(cl[0]); s.Lon = D(cl[1]); }
                double V(string key) => g.TryGetValue(key, out var v) ? D(v) : double.NaN;
                s.RadiusNm = V("radiusNm"); s.RadiusXNm = V("radiusXNm"); s.RadiusYNm = V("radiusYNm"); s.WidthNm = V("widthNm"); s.HeightNm = V("heightNm");
                double b = V("bearingDeg");
                s.BearingDeg = double.IsNaN(b) ? 0 : b;
                if (g.TryGetValue("points", out var po) && po is List<object> pts)
                    foreach (var p in pts.Take(MaxPoints))
                        if (p is List<object> pair && pair.Count >= 2 && !double.IsNaN(D(pair[0])) && !double.IsNaN(D(pair[1]))) s.Points.Add(new[] { D(pair[0]), D(pair[1]) });
            }
            into.Add(s);
        }
    }

    // Only the switch (METOC needs it before the field exists).
    internal static PlacedMode Mode(Func<string, string, string> ini)
    {
        var mode = PlacedMode.None;
        foreach (var s in Symbols(ini, null))
        {
            var set = PlacedWeatherText.Parse(s.Label);
            if (set == null || set.Mode == PlacedMode.None) continue;
            if (set.Mode == PlacedMode.Single) return PlacedMode.Single;
            if (set.Mode == PlacedMode.Historical || mode == PlacedMode.None) mode = set.Mode;
        }
        return mode;
    }

    // The mission's placed weather. toField(lat, lon) gives { nm east, nm
    // north } of the map centre in the field's frame, or null.
    internal static PlacedWeatherPlan Read(Func<string, string, string> ini, Func<double, double, double[]> toField)
    {
        var notes = new List<string>();
        var plan = Plan(Symbols(ini, notes), toField);
        plan.Notes.InsertRange(0, notes);
        return plan;
    }

    // The same from symbols in hand (the mission editor's own, before a save).
    internal static PlacedWeatherPlan Plan(List<PlacedSymbol> symbols, Func<double, double, double[]> toField)
    {
        var plan = new PlacedWeatherPlan();
        plan.Symbols = symbols.Count;
        foreach (var s in symbols)
        {
            var notes = new List<string>();
            var set = PlacedWeatherText.Parse(s.Label, notes);
            if (set == null) continue;
            plan.WeatherSymbols++;
            string name = "\"" + s.Label.Replace("\\n", " ").Trim() + "\"";
            foreach (string note in notes) plan.Notes.Add(name + ": " + note);
            if (set.Mode != PlacedMode.None)
            {
                if (set.Mode == PlacedMode.Single || plan.Mode == PlacedMode.None || (set.Mode == PlacedMode.Historical && plan.Mode == PlacedMode.Detailed)) plan.Mode = set.Mode;
                if (set.DensityWritten) { plan.DetailedDensity = set.Density; plan.DetailedDensityWritten = true; }
                continue;
            }
            if (!set.Any) continue;
            if (plan.Areas.Count >= MaxAreas) { plan.Notes.Add(name + ": more than " + MaxAreas + " weather symbols; left out"); continue; }
            var area = Build(s, set, toField, out string why);
            if (area == null) { plan.Notes.Add(name + ": " + why); continue; }
            if (area.Kind == PlacedKind.Thunderstorm && area.Shape != PlacedShape.Band && Math.Min(area.Rx, area.Ry) > LoneStormHalfNm)
            {
                // No single storm is that wide: an area of them.
                area.Kind = PlacedKind.Thunderstorms;
                if (!set.DensityWritten) area.Density = PlacedWeatherText.Numerous;
                plan.Notes.Add(name + ": wider than " + (2 * LoneStormHalfNm).ToString("0", CultureInfo.InvariantCulture) + " nm, read as an area of thunderstorms (draw a smaller shape for one storm)");
            }
            plan.Areas.Add(area);
        }
        return plan;
    }

    private static PlacedWeather Build(PlacedSymbol s, PlacedSettings set, Func<double, double, double[]> toField, out string why)
    {
        why = null;
        var a = new PlacedWeather
        {
            Id = s.Id, Label = s.Label, Kind = set.Kind, RainMmH = set.RainMmH, Intensity = set.Intensity, SeaState = set.SeaState, Wind = set.Wind,
            TowardDeg = set.TowardDeg, SpeedKn = set.SpeedKn, FromSeconds = set.FromSeconds, ToSeconds = set.ToSeconds, Density = set.Density,
            WindKn = set.WindKn, Title = set.Title, South = (s.Points.Count > 0 && double.IsNaN(s.Lat) ? s.Points[0][0] : s.Lat) < 0,
        };
        string kind = (s.Kind ?? "").Trim().ToLowerInvariant();
        bool line = kind == "line", polygon = kind == "polygon";
        if (line || polygon)
        {
            var pts = new List<double[]>();
            foreach (var p in s.Points)
            {
                var f = toField(p[0], p[1]);
                if (f != null && (pts.Count == 0 || Math.Abs(f[0] - pts[pts.Count - 1][0]) + Math.Abs(f[1] - pts[pts.Count - 1][1]) > 1e-6)) pts.Add(f);
            }
            if (polygon && pts.Count > 1 && Math.Abs(pts[0][0] - pts[pts.Count - 1][0]) + Math.Abs(pts[0][1] - pts[pts.Count - 1][1]) < 1e-6) pts.RemoveAt(pts.Count - 1);
            if (pts.Count < (polygon ? 3 : 2)) { why = "its " + (polygon ? "polygon" : "line") + " has too few points"; return null; }
            a.East = pts.Average(p => p[0]); a.North = pts.Average(p => p[1]);
            a.Px = pts.Select(p => p[0] - a.East).ToArray(); a.Py = pts.Select(p => p[1] - a.North).ToArray();
            double far = 0;
            for (int i = 0; i < a.Px.Length; i++) far = Math.Max(far, Math.Sqrt(a.Px[i] * a.Px[i] + a.Py[i] * a.Py[i]));
            if (polygon)
            {
                a.Shape = PlacedShape.Polygon;
                a.Reach = far;
                double area = 0;
                for (int i = 0, j = a.Px.Length - 1; i < a.Px.Length; j = i++) area += a.Px[j] * a.Py[i] - a.Px[i] * a.Py[j];
                area = Math.Abs(area) / 2;
                if (area < 1) { why = "its polygon encloses less than 1 square nm"; return null; }
                double inner = PlacedGeometry.Inside(a.Px, a.Py, 0, 0) ? PlacedGeometry.EdgeDistance(a.Px, a.Py, 0, 0, true) : 0;
                a.Inner = Math.Max(inner, Math.Sqrt(area / Math.PI) / 2);
                a.Rx = a.Ry = Math.Sqrt(area / Math.PI);
            }
            else
            {
                a.Shape = PlacedShape.Band;
                double w = double.IsNaN(set.WidthNm) || set.WidthNm <= 0 ? DefaultBandWidthNm : set.WidthNm;
                a.Rx = a.Ry = Math.Max(0.5, Math.Min(100, w / 2));
                a.Reach = far + a.Rx;
            }
            return a;
        }

        if (double.IsNaN(s.Lat) || double.IsNaN(s.Lon)) { why = "it has no place on the map"; return null; }
        var c = toField(s.Lat, s.Lon);
        if (c == null) { why = "its place does not convert to the mission's map"; return null; }
        a.East = c[0]; a.North = c[1];
        double rx, ry, bearing = s.BearingDeg;
        if (kind == "oval")
        {
            rx = double.IsNaN(s.RadiusXNm) ? (double.IsNaN(s.RadiusNm) ? 10 : s.RadiusNm) : s.RadiusXNm;
            ry = double.IsNaN(s.RadiusYNm) ? (double.IsNaN(s.RadiusNm) ? 5 : s.RadiusNm) : s.RadiusYNm;
            a.Shape = PlacedShape.Oval;
        }
        else if (kind == "rectangle")
        {
            rx = (double.IsNaN(s.WidthNm) ? 10 : s.WidthNm) / 2; ry = (double.IsNaN(s.HeightNm) ? 10 : s.HeightNm) / 2;
            a.Shape = PlacedShape.Box;
        }
        else
        {
            // A circle, or a label, marker or icon with "radius 15 nm" in its words.
            rx = ry = kind == "circle" && !double.IsNaN(s.RadiusNm) ? s.RadiusNm : double.IsNaN(set.RadiusNm) ? (a.WholeStorm ? DefaultStormRadiusNm : DefaultRadiusNm) : set.RadiusNm;
            if (kind != "circle" && !double.IsNaN(set.RadiusNm)) rx = ry = set.RadiusNm;
            bearing = 0;
            a.Shape = PlacedShape.Circle;
        }
        if (!(rx > 0) || !(ry > 0)) { why = "its size is not above zero"; return null; }
        rx = Math.Min(rx, 600); ry = Math.Min(ry, 600);
        // The axes through the map's own conversion: true nm on the ground
        // to the field's nm (the same wherever the map is conformal).
        double cosLat = Math.Max(0.05, Math.Cos(s.Lat * Math.PI / 180));
        double[] Off(double nm, double headingDeg)
        {
            double h = headingDeg * Math.PI / 180;
            var p = toField(s.Lat + nm * Math.Cos(h) / 60, s.Lon + nm * Math.Sin(h) / (60 * cosLat));
            return p == null ? null : new[] { p[0] - c[0], p[1] - c[1] };
        }
        var along = Off(ry, bearing); var across = Off(rx, bearing + 90);
        if (along == null || across == null) { why = "its size does not convert to the mission's map"; return null; }
        a.Ry = Math.Sqrt(along[0] * along[0] + along[1] * along[1]);
        a.Rx = Math.Sqrt(across[0] * across[0] + across[1] * across[1]);
        if (a.Shape == PlacedShape.Circle) a.Rx = a.Ry = Math.Sqrt(a.Rx * a.Ry);
        else a.BearingDeg = MissionWeatherField.Norm(Math.Atan2(along[0], along[1]) * 180 / Math.PI);
        a.Reach = a.Shape == PlacedShape.Box ? Math.Sqrt(a.Rx * a.Rx + a.Ry * a.Ry) : Math.Max(a.Rx, a.Ry);
        return a;
    }
}
