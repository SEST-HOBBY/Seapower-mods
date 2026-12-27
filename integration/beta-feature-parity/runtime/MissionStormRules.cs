using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Sest.RuntimeFixes;

// A storm that crosses the map while a mission is played: a tropical cyclone
// or a deep low with its winds, seas, rain and cloud, on a course of its own.
// Pure: no game, Unity or Dynamic Campaign Mod types (tests/MissionStormTests.cs
// runs all of it). MissionWeatherField (MissionWeatherRules.cs) lays it over
// the mission's weather, so the view, every sensor, the tactical map and
// METOC's forecast read the same storm.
//
// WHERE IT COMES FROM. The day's weather a mission already has from Dynamic
// Campaign Mod's model and MNO's world climate (MissionWeather.DayRegime):
// when that model has a storm within NearNm of the mission in the days about
// its date (WorldWeatherSource.SeasonStorm), that Share of the plays gets it.
// So typhoons come to the Philippine Sea in September and gales to the
// Norwegian Sea in winter, and nothing comes to the Red Sea in May. The storm keeps its name, wind, kind and course; its place is drawn
// for the play: it starts beyond the map centre's horizon (the mission opens
// as it was written) and its centre passes within PassNm of it. Its gale
// radius is held to what a mission's map can show, its speed to at least
// MinSpeedKn, so that a scenario of a few hours sees it come and go.
// An author can place one in the mission editor instead (PlacedWeatherRules.cs:
// "WX typhoon, 95 kn, moving 320 at 14 kn").
//
// Left alone: missions whose author timed the weather, placed weather, wrote
// a clear sky or asked for one weather; missions under a weather data set; and
// saves made before (they hold no storm and get none).
//
// ITS SHAPE. Distances from its centre in nm. Wind: up from the centre to its
// most at CoreNm, then falling to 34 kn at GaleNm and to nothing much EdgeNm
// further out; anticlockwise round the centre north of the equator, clockwise
// south of it, blowing inward by InflowDeg. The sea follows the wind on the
// game's own table (Metoc.GameKnots).
//   A cyclone: a dry eye when it is of hurricane force, the eye wall (30 to 55
//   mm/h, lightning), a rain shield (8 to 20 mm/h), and spiral bands of rain
//   out to the gale radius with dry lanes between them.
//   A low: rain ahead of it and round its centre (2 to 8 mm/h, snow in a cold
//   winter), and a cold front trailing from it toward the equator, a line of
//   heavy showers and thunder (10 to 30 mm/h).
internal enum MissionStormPart { Outside, Edge, Band, Shield, Front, EyeWall, Eye }

internal struct MissionStormPoint
{
    internal MissionStorm Storm;
    internal MissionStormPart Part;
    internal double WindKn, FromDeg, RainMmH;
    internal bool Thunder;
    internal double DistanceNm, CentreBearingDeg;   // to its centre
    internal string Clouds;                          // the sky there; null: the mission's own
    internal bool Inside => Part != MissionStormPart.Outside;
    internal int SeaState => MissionStorm.SeaOf(WindKn);
    internal string Wind => MissionWeatherField.Compass(FromDeg);
}

internal sealed class MissionStorm
{
    internal const double NearNm = 900, Share = 0.8, PassNm = 90, MinSpeedKn = 14, MaxSpeedKn = 32;
    internal const double InflowDeg = 20, TurnHours = 8, RampSeconds = 3600;
    // Its sea on the game's one sea, at most: more would hold every ship in the mission, near the storm or not.
    internal const int ViewSeaMax = 8;

    internal string Name;                 // "Typhoon Mina", "Gale"
    internal bool Tropical, South, Snow, Placed;
    internal double WindKn, CoreNm, GaleNm;
    internal double East, North;          // its centre at FromSeconds, nm from the map centre
    internal double TowardDeg, SpeedKn;
    internal double FromSeconds, ToSeconds = double.PositiveInfinity;
    internal double Spin;                 // 0..1, where its bands begin

    internal double EdgeNm => Math.Max(30, Math.Min(60, GaleNm * 0.4));
    internal double ReachNm => GaleNm + EdgeNm;
    internal bool HasEye => Tropical && WindKn >= 64;

    internal void CentreAt(double t, out double e, out double n)
    {
        double nm = SpeedKn * (t - FromSeconds) / 3600, a = TowardDeg * Math.PI / 180;
        e = East + Math.Sin(a) * nm; n = North + Math.Cos(a) * nm;
    }

    // 1 for the storm a play draws; an author's hours fade in and out over an hour.
    internal double Life(double t)
    {
        if (t > ToSeconds || (FromSeconds > 0 && t < FromSeconds)) return 0;
        double a = FromSeconds > 0 ? (t - FromSeconds) / RampSeconds : 1, b = double.IsInfinity(ToSeconds) ? 1 : (ToSeconds - t) / RampSeconds;
        return Math.Max(0, Math.Min(1, Math.Min(a, b)));
    }

    internal double WindAt(double r)
    {
        if (r < CoreNm) return WindKn * (Tropical ? r / CoreNm : 0.35 + 0.65 * r / CoreNm);
        if (r <= GaleNm) return WindKn * Math.Pow(CoreNm / r, Math.Log(WindKn / 34) / Math.Log(GaleNm / CoreNm));
        return r >= ReachNm ? 0 : 34 - 24 * (r - GaleNm) / EdgeNm;
    }

    internal static int SeaOf(double kn)
    {
        int best = 0;
        for (int i = 1; i < MetocState.GameKnots.Length; i++)
            if (Math.Abs(MetocState.GameKnots[i] - kn) < Math.Abs(MetocState.GameKnots[best] - kn)) best = i;
        return best;
    }

    private static double Smooth(double x) { x = Math.Max(0, Math.Min(1, x)); return x * x * (3 - 2 * x); }

    internal MissionStormPoint At(double eastNm, double northNm, double t)
    {
        var p = new MissionStormPoint { Storm = this, DistanceNm = double.PositiveInfinity };
        double life = Life(t);
        if (life <= 0) return p;
        CentreAt(t, out double ce, out double cn);
        double dx = eastNm - ce, dy = northNm - cn, r = Math.Sqrt(dx * dx + dy * dy);
        p.DistanceNm = r;
        p.CentreBearingDeg = MissionWeatherField.Norm(Math.Atan2(-dx, -dy) * 180 / Math.PI);
        if (r >= ReachNm) return p;
        double from = Math.Atan2(dx, dy) * 180 / Math.PI;     // the point's bearing from the centre
        int hand = South ? -1 : 1;
        p.WindKn = WindAt(r) * life;
        p.FromDeg = MissionWeatherField.Norm(from + hand * (90 - InflowDeg));
        p.Part = MissionStormPart.Edge;
        p.Clouds = r <= GaleNm ? "Broken_2" : null;
        if (Tropical) Cyclone(ref p, r, from * Math.PI / 180 * hand, t); else Low(ref p, r, dx, dy, hand);
        p.RainMmH *= life;
        if (p.RainMmH < 0.2) { p.RainMmH = 0; p.Thunder = false; if (p.Part != MissionStormPart.Eye) p.Part = MissionStormPart.Edge; }
        return p;
    }

    // Radii of a cyclone's parts, for the map too.
    internal double EyeNm => HasEye ? CoreNm * 0.5 : 0;
    internal double WallNm => CoreNm * 1.6;
    internal double ShieldNm => Math.Max(CoreNm * 2.4, GaleNm * 0.45);

    private void Cyclone(ref MissionStormPoint p, double r, double angle, double t)
    {
        if (r < EyeNm) { p.Part = MissionStormPart.Eye; p.Clouds = "Scattered_1"; return; }
        if (r < WallNm)
        {
            double at = 1 - Math.Abs(r - CoreNm) / (0.6 * CoreNm);
            p.Part = MissionStormPart.EyeWall; p.Clouds = "Overcast"; p.Thunder = true;
            p.RainMmH = 30 + 25 * Smooth(at);
            return;
        }
        if (r < ShieldNm)
        {
            p.Part = MissionStormPart.Shield; p.Clouds = "Overcast";
            p.RainMmH = 20 - 12 * (r - WallNm) / (ShieldNm - WallNm);
            return;
        }
        if (r > GaleNm) return;
        // Two arms winding in toward the centre, turning with the wind.
        double turn = 2 * Math.PI * ((t - FromSeconds) / 3600 / TurnHours + Spin);
        double arm = Math.Cos(2 * (angle + 1.4 * Math.Log(r / CoreNm) + turn));
        double thin = 1 - 0.6 * (r - ShieldNm) / Math.Max(1, GaleNm - ShieldNm);
        if (arm < 0.35) return;
        p.Part = MissionStormPart.Band; p.Clouds = "Overcast";
        p.RainMmH = (4 + 16 * Smooth((arm - 0.35) / 0.5)) * thin;
        p.Thunder = arm > 0.9 && r < 0.75 * GaleNm;
    }

    // The cold front: from the centre toward the equator, bending back behind the low as it goes out.
    internal double FrontBearing(double r) => (South ? 0 : 180) + (South ? -1 : 1) * 50 * Math.Min(1, r / Math.Max(1, GaleNm));

    private void Low(ref MissionStormPoint p, double r, double dx, double dy, int hand)
    {
        double bearing = Math.Atan2(dx, dy) * 180 / Math.PI;
        double off = Math.Abs(Diff(bearing, FrontBearing(r))) * Math.PI / 180 * r;
        if (r > 0.15 * GaleNm && r < 1.1 * GaleNm && off < 9)
        {
            p.Part = MissionStormPart.Front; p.Clouds = "Overcast";
            p.RainMmH = 10 + 20 * Smooth(1 - off / 9);
            p.Thunder = off < 4;
            return;
        }
        // Ahead of the low and on its cold side: far out there, only close in behind it.
        double pole = South ? 180 : 0, ahead = Math.Min(Math.Abs(Diff(bearing, TowardDeg)), Math.Abs(Diff(bearing, pole)));
        double edge = GaleNm * (0.28 + 0.5 * Smooth(1 - (ahead - 30) / 80));
        if (r >= edge) return;
        p.Part = MissionStormPart.Shield; p.Clouds = "Overcast";
        p.RainMmH = 2 + 6 * Smooth(1 - r / edge);
    }

    internal static double Diff(double a, double b)
    {
        double d = MissionWeatherField.Norm(a - b);
        return d > 180 ? d - 360 : d;
    }

    // Closed rings and lines for the map, nm east and north of its centre.
    internal List<double[]> RainOutline(int points = 48)
    {
        var ring = new List<double[]>();
        double pole = South ? 180 : 0;
        for (int i = 0; i < points; i++)
        {
            double b = 360.0 * i / points, r = ShieldNm;
            if (!Tropical) r = GaleNm * (0.28 + 0.5 * Smooth(1 - (Math.Min(Math.Abs(Diff(b, TowardDeg)), Math.Abs(Diff(b, pole))) - 30) / 80));
            ring.Add(new[] { r * Math.Sin(b * Math.PI / 180), r * Math.Cos(b * Math.PI / 180) });
        }
        return ring;
    }

    internal List<double[]> FrontLine(int points = 14)
    {
        var line = new List<double[]>();
        for (int i = 0; i <= points && !Tropical; i++)
        {
            double r = GaleNm * (0.15 + 0.95 * i / points), b = FrontBearing(r) * Math.PI / 180;
            line.Add(new[] { r * Math.Sin(b), r * Math.Cos(b) });
        }
        return line;
    }

    // ---- words -------------------------------------------------------------------

    private static string N(double v) => Math.Round(v).ToString("0", CultureInfo.InvariantCulture);

    internal string Title() => string.IsNullOrEmpty(Name) ? (Tropical ? (WindKn >= 64 ? "Tropical cyclone" : "Tropical storm") : WindKn >= 48 ? "Storm" : "Gale") : Name;

    internal static string PartWords(MissionStormPart part) => part switch
    {
        MissionStormPart.Eye => "the eye",
        MissionStormPart.EyeWall => "the eye wall",
        MissionStormPart.Shield => "its rain",
        MissionStormPart.Band => "a rain band",
        MissionStormPart.Front => "its cold front",
        _ => "its winds",
    };

    // "Typhoon Mina, 95 kn, 210 nm SE of here, moving NW at 14 kn. Closest here in about 9 h, 40 nm off."
    internal string Outlook(double eastNm, double northNm, double t)
    {
        if (Life(t) <= 0 && t > FromSeconds) return "";
        CentreAt(Math.Max(t, FromSeconds), out double ce, out double cn);
        double dx = eastNm - ce, dy = northNm - cn, r = Math.Sqrt(dx * dx + dy * dy);
        string s = Title() + ", winds to " + N(Math.Round(WindKn / 5) * 5) + " kn, " + (r < 10 ? "overhead" : N(Math.Round(r / 5) * 5) + " nm " + MissionWeatherField.Compass(Math.Atan2(-dx, -dy) * 180 / Math.PI) + " of here") +
            (SpeedKn < 1 ? ", not moving." : ", moving " + MissionWeatherField.Compass(TowardDeg) + " at " + N(SpeedKn) + " kn.");
        double at = ClosestSeconds(eastNm, northNm);
        if (SpeedKn >= 1 && at > t + 900 && at < ToSeconds)
        {
            double off = At(eastNm, northNm, at).DistanceNm;
            if (off < ReachNm)
                s += " Closest here in about " + Metoc.Minutes((at - t) / 60) + ", " + (off < 5 ? "right over it." : N(Math.Round(off / 5) * 5) + " nm off.");
            else s += " It passes clear of here.";
        }
        else if (SpeedKn >= 1 && r < ReachNm) s += " Moving away.";
        return s;
    }

    // When its centre is nearest a point (mission seconds).
    internal double ClosestSeconds(double eastNm, double northNm)
    {
        if (SpeedKn < 1e-6) return FromSeconds;
        double a = TowardDeg * Math.PI / 180;
        return FromSeconds + ((eastNm - East) * Math.Sin(a) + (northNm - North) * Math.Cos(a)) / SpeedKn * 3600;
    }

    // ---- a play's own storm from one of the day's ------------------------------------

    // The season's storm nearest the mission, as the model has it.
    internal sealed class Found
    {
        internal string Name;
        internal bool Tropical, South, Snow;
        internal double WindKn, GaleNm, TowardDeg, SpeedKn, DistanceNm;
        internal int DaysOff;    // from the mission's date, in the model
    }

    // Null when this play gets none.
    internal static MissionStorm Draw(Found f, int seed)
    {
        if (f == null || !(f.WindKn >= 34) || !(f.DistanceNm <= NearNm)) return null;
        var rng = new MissionWeatherField.Rng((ulong)(uint)seed ^ 0x5B2F1E8D3C4A7961UL);
        if (rng.Next() >= Share) return null;
        var s = Shape(f.Name, f.Tropical, f.South, f.WindKn, f.GaleNm, false);
        s.Snow = f.Snow && !f.Tropical;
        s.TowardDeg = MissionWeatherField.Norm(f.TowardDeg);
        s.SpeedKn = Math.Max(MinSpeedKn, Math.Min(MaxSpeedKn, f.SpeedKn));
        s.Spin = rng.Next();
        // Its centre passes this far to one side of the map centre, and it begins just beyond reach of it.
        double pass = rng.Range(-PassNm, PassNm), begin = s.ReachNm + rng.Range(5, 40), along = Math.Sqrt(begin * begin - pass * pass);
        double a = s.TowardDeg * Math.PI / 180, ux = Math.Sin(a), uy = Math.Cos(a);
        s.East = -ux * along + uy * pass; s.North = -uy * along - ux * pass;
        return s;
    }

    // Sizes a mission's map can show: gales out to 60 to 130 nm for a cyclone,
    // 90 to 170 for a low. An author's own size and wind stand.
    internal static MissionStorm Shape(string name, bool tropical, bool south, double windKn, double galeNm, bool authored)
    {
        double wind = double.IsNaN(windKn) ? (tropical ? 90 : 50) : Math.Max(40, Math.Min(tropical ? 180 : authored ? 90 : 70, windKn));
        double gale = double.IsNaN(galeNm) || galeNm <= 0 ? (tropical ? 90 : 130) : galeNm;
        gale = authored ? Math.Max(30, Math.Min(400, gale)) : tropical ? Math.Max(60, Math.Min(130, gale)) : Math.Max(90, Math.Min(170, gale));
        return new MissionStorm
        {
            Name = name, Tropical = tropical, South = south, WindKn = wind, GaleNm = gale,
            CoreNm = tropical ? Math.Max(Math.Min(10, gale / 4), Math.Min(25, gale * 34 / wind * 34 / wind * 1.3)) : gale * 0.35,
        };
    }

    // ---- saves -------------------------------------------------------------------------

    private static string R(double v) => v.ToString("R", CultureInfo.InvariantCulture);

    internal string Write() =>
        (Name ?? "").Replace("|", "/") + "|" + (Tropical ? "1" : "0") + (South ? "1" : "0") + (Snow ? "1" : "0") + "|" +
        string.Join("|", new[] { WindKn, CoreNm, GaleNm, East, North, TowardDeg, SpeedKn, Spin }.Select(R));

    // Null when it does not read: the mission then goes on without it.
    internal static MissionStorm Read(string text)
    {
        var p = (text ?? "").Split('|');
        if (p.Length != 10 || p[1].Length != 3) return null;
        var v = new double[8];
        for (int i = 0; i < 8; i++)
            if (!double.TryParse(p[i + 2], NumberStyles.Float, CultureInfo.InvariantCulture, out v[i]) || double.IsNaN(v[i]) || double.IsInfinity(v[i])) return null;
        if (!(v[0] >= 34.5 && v[0] <= 200) || !(v[1] >= 1) || !(v[2] > v[1] && v[2] <= 600) || !(v[6] >= 0 && v[6] <= 80)) return null;
        return new MissionStorm
        {
            Name = p[0].Length == 0 ? null : p[0], Tropical = p[1][0] == '1', South = p[1][1] == '1', Snow = p[1][2] == '1',
            WindKn = v[0], CoreNm = v[1], GaleNm = v[2], East = v[3], North = v[4], TowardDeg = v[5], SpeedKn = v[6], Spin = v[7],
        };
    }
}
