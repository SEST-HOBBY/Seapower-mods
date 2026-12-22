using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Sest.RuntimeFixes;

// MNO METOC: one weather picture and forecast for a battle, whatever drives
// the weather, for every consumer (the in-mission forecast in the Intel
// screen, the Tacview recording, other mods through MnoMetoc). Pure C#: no
// game or DCM types here, so every rule is tested without Unity
// (tests/MetocTests.cs); MetocService.cs binds the game.
//
// Each forecast says what it comes from, by kind (the GSCO rule: data is
// labelled by kind and never passed off as another):
//   dcm-model       Dynamic Campaign Mod's weather model at the view point
//                   (Global Command Operations and every DCM battle), the
//                   same model the local battle weather follows;
//   mission-script  the mission's own timed weather changes (its time
//                   triggers' Set Weather), read from the loaded mission;
//   live-cached     a real-world forecast or reanalysis for the area, fetched
//                   beforehand by tools/fetch_live_weather.py into a
//                   cache file (the game itself never goes online);
//   persistence     none of the above: the present weather, held.
internal enum MetocKind { Persistence, MissionScript, DcmModel, LiveCached, MissionModel, DataSet }

// The weather at one time, in the game's own terms (Environment's sea state
// 0-12, CloudsManager's eight wind points, the four weather flags, a cloud
// cover name) plus the numbers a source may know beyond them.
internal struct MetocState : IEquatable<MetocState>
{
    internal int SeaState;
    internal string Wind;          // N NE E SE S SW W NW
    internal double WindKnots;     // NaN: the game's own figure for the sea state
    internal double GustKnots;     // NaN when unknown
    internal double WaveMetres;    // NaN when unknown
    internal double VisibilityKm;  // NaN when unknown
    internal bool Rain, Snow, Thunder, Fog;
    internal string Clouds;        // DCM/clouds.ini cover name, or null when unknown

    internal static MetocState Of(ViewWeather w) => new MetocState
    {
        SeaState = w.SeaState, Wind = w.Wind, Rain = w.Rain, Snow = w.Snow, Thunder = w.Lightning, Fog = w.Fog, Clouds = w.Clouds,
        WindKnots = double.NaN, GustKnots = double.NaN, WaveMetres = double.NaN, VisibilityKm = double.NaN,
    };

    internal ViewWeather ToView() => new ViewWeather { SeaState = SeaState, Wind = Wind, Rain = Rain, Snow = Snow, Lightning = Thunder, Fog = Fog, Clouds = Clouds };

    // The knots the game itself gives a sea state (CloudsManager.GetWindSpeedInKnots, 0.9.3-261216).
    internal static readonly double[] GameKnots = { 0, 2, 5, 8.5, 13.5, 19, 24.5, 30.5, 37, 44, 51.5, 59.5, 64 };
    internal double Knots => !double.IsNaN(WindKnots) ? WindKnots : GameKnots[Math.Max(0, Math.Min(12, SeaState))];

    public bool Equals(MetocState o) => SeaState == o.SeaState && string.Equals(Wind, o.Wind, StringComparison.Ordinal) && Rain == o.Rain && Snow == o.Snow &&
                                        Thunder == o.Thunder && Fog == o.Fog && string.Equals(Clouds, o.Clouds, StringComparison.OrdinalIgnoreCase);
    public override bool Equals(object obj) => obj is MetocState o && Equals(o);
    public override int GetHashCode() => SeaState * 397 ^ (Wind?.GetHashCode() ?? 0) ^ (Rain ? 1 : 0) ^ (Snow ? 2 : 0) ^ (Thunder ? 4 : 0) ^ (Fog ? 8 : 0);
}

internal struct MetocStep
{
    internal double LeadHours;
    internal MetocState State;
}

internal sealed class MetocForecast
{
    internal MetocKind Kind;
    internal string Source = "";   // e.g. "Open-Meteo forecast retrieved 2026-12-17 22:00Z"
    internal DateTime Issued;      // game clock
    internal double Lat = double.NaN, Lon = double.NaN;
    internal readonly List<MetocStep> Steps = new List<MetocStep>();
    // A mission timetable's pending changes, each as a forecast window
    // (Metoc.Window); the Intel entry gives these instead of the steps.
    internal readonly List<MetocWindow> Windows = new List<MetocWindow>();
    // MissionModel: the showers and fog banks about, in words ("" when none).
    internal string Outlook = "";
    internal MetocState Now => Steps.Count > 0 ? Steps[0].State : default;
}

// One timed change as a forecaster would give it: a window on the game clock
// that holds the change's real time somewhere inside it (not at its centre,
// so the window does not give the minute away), narrower as it draws near.
internal struct MetocWindow
{
    internal DateTime From, To;    // game clock, on five-minute marks
    internal double LeadHours;     // the real lead (issue rules, log and tests; never shown)
    internal string Key;           // the change's ScriptedWeather.Key
    internal MetocState Before, After;
}

// One timed weather change from a mission: what its trigger sets (null: not set).
internal sealed class ScriptedWeather
{
    internal double AtSeconds;     // mission elapsed time (Condition_Time)
    internal string Name;          // trigger name, for the log only
    internal int? SeaState;
    internal string Wind;
    internal bool? Rain, Snow, Thunder, Fog;
    internal string Clouds;
    // Set when the change is forecast at a moving time (a front's arrival
    // where the player looks): its key stays the same wherever it is forecast.
    internal string Id;
    internal bool Any => SeaState.HasValue || Wind != null || Rain.HasValue || Snow.HasValue || Thunder.HasValue || Fog.HasValue || Clouds != null;
    // Stable for one change in one mission (the warning list and the window's seed).
    internal string Key => Id ?? (Name ?? "") + "@" + AtSeconds.ToString("0.###", CultureInfo.InvariantCulture);

    internal MetocState ApplyTo(MetocState s)
    {
        if (SeaState.HasValue) { s.SeaState = SeaState.Value; s.WindKnots = double.NaN; }
        if (Wind != null) s.Wind = Wind;
        if (Rain.HasValue) s.Rain = Rain.Value;
        if (Snow.HasValue) s.Snow = Snow.Value;
        if (Thunder.HasValue) s.Thunder = Thunder.Value;
        if (Fog.HasValue) s.Fog = Fog.Value;
        if (Clouds != null) s.Clouds = Clouds;
        return s;
    }
}

internal static class Metoc
{
    // Forecast leads, hours. The Intel entry and the public API both use these.
    // MNO's own campaign missions run 45 to 90 minutes, so the first hour has
    // quarter-hour steps (a squall at minute 30 reads "+30 min", not "+1 h").
    internal static readonly double[] Leads = { 0, 0.25, 0.5, 0.75, 1, 2, 3, 6, 12, 24 };
    internal static readonly string[] Points = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };

    // ---- builders -------------------------------------------------------------

    // The mission's own timetable: the present weather, then each pending
    // timed change folded in at its time. Changes already due are the
    // present (the game applies them on the next trigger check).
    internal static MetocForecast FromScript(MetocState now, DateTime clock, double elapsedSeconds, IEnumerable<ScriptedWeather> changes, double[] leads = null)
    {
        leads = leads ?? Leads;
        var f = new MetocForecast { Kind = MetocKind.MissionScript, Issued = clock, Source = "the mission's timetable" };
        var pending = changes.Where(c => c != null && c.Any && c.AtSeconds > elapsedSeconds).OrderBy(c => c.AtSeconds).ToList();
        foreach (double lead in leads)
        {
            double until = elapsedSeconds + lead * 3600;
            var s = now;
            foreach (var c in pending)
                if (c.AtSeconds <= until) s = c.ApplyTo(s);
            f.Steps.Add(new MetocStep { LeadHours = lead, State = s });
        }
        // The same changes as windows, out to the last lead; a change that
        // alters nothing the player would read (it sets what already holds)
        // gets none.
        double horizon = elapsedSeconds + leads[leads.Length - 1] * 3600;
        var before = now;
        foreach (var c in pending.Where(c => c.AtSeconds <= horizon))
        {
            var after = c.ApplyTo(before);
            if (Change(before, after).Length > 0)
            {
                var w = Window(clock, (c.AtSeconds - elapsedSeconds) / 3600, before, after, Seed(c.Key));
                w.Key = c.Key;
                f.Windows.Add(w);
            }
            before = after;
        }
        if (pending.Count == 0) f.Kind = MetocKind.Persistence;
        return f;
    }

    // Moving mission weather (MissionWeather.cs): the fronts as they will
    // reach the point the player looks at, given as a timetable is (windows,
    // warnings), with the showers and fog banks about in words. `fronts` is
    // the weather the fronts alone give there now (a passing shower is not
    // what a front changes); `present` is what the game holds.
    internal static MetocForecast FromModel(MetocState present, MetocState fronts, DateTime clock, double elapsedSeconds, IEnumerable<ScriptedWeather> arrivals,
        string outlook, string where, double[] leads = null)
    {
        var f = FromScript(fronts, clock, elapsedSeconds, arrivals, leads);
        f.Kind = MetocKind.MissionModel;
        f.Source = where ?? "";
        f.Outlook = outlook ?? "";
        if (f.Steps.Count > 0) f.Steps[0] = new MetocStep { LeadHours = 0, State = present };
        return f;
    }

    // Kinds given as windows on the clock with warnings (a timetable).
    internal static bool Timetabled(MetocKind k) => k == MetocKind.MissionScript || k == MetocKind.MissionModel;

    // ---- forecast windows and warnings (mission timetable) --------------------

    // A window's width, minutes: half the lead, at least 10 and at most 60,
    // on five-minute steps (a change 30 minutes off gets a 15-minute window).
    internal static int WindowMinutes(double leadHours)
    {
        double m = Math.Round(leadHours * 60 / 2 / 5) * 5;
        return (int)Math.Max(10, Math.Min(60, m));
    }

    // 0.25..0.75 from a change's key (FNV-1a, the same in every runtime and
    // every play): where the real time falls inside its window.
    internal static double Seed(string key)
    {
        uint h = 2166136261;
        foreach (char ch in key ?? "") { h ^= ch; h *= 16777619; }
        return 0.25 + (h % 1001) / 1000.0 * 0.5;
    }

    private static DateTime Floor5(DateTime t) => new DateTime(t.Year, t.Month, t.Day, t.Hour, t.Minute / 5 * 5, 0, t.Kind);
    private static DateTime Ceil5(DateTime t) { var f = Floor5(t); return f == t ? f : f.AddMinutes(5); }

    // The window for a change `leadHours` after `clock`: `seed` of the width
    // before the real time, the rest after, out to five-minute marks; never
    // starting before the present.
    internal static MetocWindow Window(DateTime clock, double leadHours, MetocState before, MetocState after, double seed)
    {
        double width = WindowMinutes(leadHours);
        var at = clock.AddHours(leadHours);
        var from = Floor5(at.AddMinutes(-seed * width));
        var to = Ceil5(at.AddMinutes((1 - seed) * width));
        if (from < clock) from = Floor5(clock);
        if (to <= at) to = Ceil5(at.AddMinutes(1));
        return new MetocWindow { From = from, To = to, LeadHours = leadHours, Before = before, After = after };
    }

    // Minutes before a change that its warning goes out: 8 to 14, from the
    // same key, so "within 15 min" always holds.
    internal static double WarningMinutes(string key) => 8 + (Seed(key) - 0.25) * 12;

    // The next pending change whose warning is due at `elapsedSeconds` and has
    // not gone out (`warned` holds keys); null when none is. Changes that set
    // nothing new from `now` are skipped (and marked, so they are not asked again).
    internal static ScriptedWeather DueWarning(MetocState now, double elapsedSeconds, IEnumerable<ScriptedWeather> changes, ISet<string> warned, out MetocState before, out MetocState after)
    {
        before = after = now;
        var s = now;
        foreach (var c in changes.Where(c => c != null && c.Any && c.AtSeconds > elapsedSeconds).OrderBy(c => c.AtSeconds))
        {
            var next = c.ApplyTo(s);
            bool due = c.AtSeconds - elapsedSeconds <= WarningMinutes(c.Key) * 60;
            if (!due) return null;
            if (!warned.Contains(c.Key))
            {
                if (Change(s, next).Length == 0) { warned.Add(c.Key); s = next; continue; }
                before = s; after = next;
                return c;
            }
            s = next;
        }
        return null;
    }

    // A compact bulletin shows only its first window. A second imminent
    // hazard must remain eligible for its own warning.
    internal static void MarkBriefCovered(MetocForecast forecast, ISet<string> warned)
    {
        if (forecast.Windows.Count == 0) return;
        var first = forecast.Windows[0];
        if (first.Key != null && first.LeadHours * 60 <= WarningMinutes(first.Key))
            warned.Add(first.Key);
    }

    // Marks every change whose warning time has already come at the first
    // forecast: that forecast gives them, so no warning follows straight after.
    internal static void MarkCovered(double elapsedSeconds, IEnumerable<ScriptedWeather> changes, ISet<string> warned)
    {
        foreach (var c in changes.Where(c => c != null && c.Any && c.AtSeconds > elapsedSeconds))
            if (c.AtSeconds - elapsedSeconds <= WarningMinutes(c.Key) * 60) warned.Add(c.Key);
    }

    // "METOC WARNING 1422 (mission timetable): within 15 min: thunder begins, rain begins."
    internal static string WarningText(DateTime clock, MetocState before, MetocState after, string place = null, MetocKind kind = MetocKind.MissionScript)
    {
        var sb = new StringBuilder("METOC WARNING ").Append(clock.ToString("HHmm", CultureInfo.InvariantCulture));
        if (!string.IsNullOrEmpty(place)) sb.Append(" ").Append(place);
        sb.Append(" (").Append(KindWord(kind)).Append("): expected within 15 min: ").Append(Change(before, after)).Append(".");
        return sb.ToString();
    }

    // A model or a series sampled at each lead (sample returns false where it has no value).
    internal static MetocForecast FromSampler(MetocKind kind, string source, DateTime clock, Func<double, (bool ok, MetocState state)> sample, double[] leads = null)
    {
        leads = leads ?? Leads;
        var f = new MetocForecast { Kind = kind, Issued = clock, Source = source };
        foreach (double lead in leads)
        {
            var (ok, s) = sample(lead);
            if (!ok) break;
            f.Steps.Add(new MetocStep { LeadHours = lead, State = s });
        }
        return f;
    }

    // Gate only the default Intel feed. Never slow simulation, Tacview or API updates.
    internal static bool BriefDue(DateTime? previous, DateTime clock) =>
        !previous.HasValue || clock < previous.Value || (clock - previous.Value).TotalMinutes >= 60;

    // A significant forecast that comes inside the hour is held, not dropped:
    // the picture as it stands then goes out once the hour is up, so the
    // Intel screen never keeps a forecast the weather has moved past.
    // ready: the Intel log exists to take it (a held brief waits for it).
    internal static bool BriefNow(bool significant, ref bool held, DateTime? previous, DateTime clock, bool ready = true)
    {
        if (significant) held = true;
        if (!held || !ready || !BriefDue(previous, clock)) return false;
        held = false;
        return true;
    }

    internal static bool NewHazard(MetocState before, MetocState after) =>
        (after.Thunder && !before.Thunder) || (after.Fog && !before.Fog) ||
        (after.SeaState >= 6 && before.SeaState < 6);

    internal static string Brief(MetocForecast forecast, string place)
    {
        string line = "METOC " + forecast.Issued.ToString("HHmm", CultureInfo.InvariantCulture)
            + (string.IsNullOrEmpty(place) ? "" : " " + place) + ": " + Describe(forecast.Now) + ".";
        if (forecast.Windows.Count > 0)
        {
            var w = forecast.Windows[0];
            return line + " Next " + w.From.ToString("HHmm", CultureInfo.InvariantCulture)
                + "-" + w.To.ToString("HHmm", CultureInfo.InvariantCulture) + ": " + Change(w.Before, w.After) + ".";
        }
        foreach (var step in forecast.Steps.Skip(1))
            if (NewHazard(forecast.Now, step.State))
                return line + " By " + forecast.Issued.AddHours(step.LeadHours).ToString("HHmm", CultureInfo.InvariantCulture)
                    + ": " + Change(forecast.Now, step.State) + ".";
        return line;
    }

    // ---- when to issue a new Intel entry ------------------------------------

    // A forecast is worth a new entry when, over the next 12 hours, the sea
    // state differs by 2 or more at any step, or precipitation, thunder or fog
    // starts or stops at a different step, or the wind backs or veers by two
    // points or more; or when the last one is older than `routineHours`.
    internal static bool Significant(MetocForecast last, MetocForecast next, double routineHours = 6)
    {
        if (next == null || next.Steps.Count == 0) return false;
        if (last == null || last.Steps.Count == 0 || last.Kind != next.Kind) return true;
        if ((next.Issued - last.Issued).TotalHours >= routineHours) return true;
        double shift = (next.Issued - last.Issued).TotalHours;
        if (next.Kind == MetocKind.MissionScript) return ScriptSignificant(last, next, shift);
        if (next.Kind == MetocKind.MissionModel) return ModelSignificant(last, next);
        foreach (var step in next.Steps.Where(s => s.LeadHours <= 12))
        {
            // the last forecast's view of the same moment
            double lead = step.LeadHours + shift;
            if (!TryAt(last, lead, out var then)) continue;
            var s = step.State;
            if (Math.Abs(s.SeaState - then.SeaState) >= 2) return true;
            if (s.Rain != then.Rain || s.Snow != then.Snow || s.Thunder != then.Thunder || s.Fog != then.Fog) return true;
            if (PointsApart(s.Wind, then.Wind) >= 2) return true;
        }
        return false;
    }

    // Two timetable forecasts: a new entry only when the timetable itself
    // changed (a change the last one did not give, as when a trigger is
    // enabled), or the present is not what the last one said it would be by
    // now (weather set by something other than a timed trigger). A change
    // arriving as forecast is not news: the next warning covers what is left.
    private static bool ScriptSignificant(MetocForecast last, MetocForecast next, double shift)
    {
        var keys = new HashSet<string>(last.Windows.Select(w => w.Key ?? ""), StringComparer.Ordinal);
        if (next.Windows.Any(w => !keys.Contains(w.Key ?? ""))) return true;
        var expected = last.Now;
        foreach (var w in last.Windows)
            if (w.LeadHours <= shift + 1e-9) expected = w.After;
        var s = next.Now;
        return Math.Abs(s.SeaState - expected.SeaState) >= 2 || s.Rain != expected.Rain || s.Snow != expected.Snow || s.Thunder != expected.Thunder ||
               s.Fog != expected.Fog || PointsApart(s.Wind, expected.Wind) >= 2;
    }

    // Two moving-weather forecasts: a new entry only for a front the last one
    // did not give, or one whose arrival moved by more than an hour (the
    // player now looks at a place far up or down the flow). Showers and fog
    // banks passing over are the outlook's, never news on their own.
    private static bool ModelSignificant(MetocForecast last, MetocForecast next)
    {
        var then = new Dictionary<string, MetocWindow>(StringComparer.Ordinal);
        foreach (var w in last.Windows) then[w.Key ?? ""] = w;
        foreach (var w in next.Windows)
        {
            if (!then.TryGetValue(w.Key ?? "", out var was)) return true;
            if (Math.Abs((w.From - was.From).TotalMinutes) > 60 && Math.Abs((w.To - was.To).TotalMinutes) > 60) return true;
        }
        return false;
    }

    // The state a forecast gives at a lead (step function: the last step at or before it).
    internal static bool TryAt(MetocForecast f, double lead, out MetocState state)
    {
        state = default;
        if (f == null || f.Steps.Count == 0 || lead < 0) return false;
        if (lead > f.Steps[f.Steps.Count - 1].LeadHours + 1e-9) return false;
        foreach (var s in f.Steps)
            if (s.LeadHours <= lead + 1e-9) state = s.State;
        return true;
    }

    internal static int PointsApart(string a, string b)
    {
        int i = Array.IndexOf(Points, a), j = Array.IndexOf(Points, b);
        if (i < 0 || j < 0) return 0;
        int d = Math.Abs(i - j) % 8;
        return Math.Min(d, 8 - d);
    }

    // ---- words ----------------------------------------------------------------

    internal static string KindWord(MetocKind k) => k switch
    {
        MetocKind.DcmModel => "campaign weather model",
        MetocKind.MissionScript => "mission timetable",
        MetocKind.MissionModel => "mission weather",
        MetocKind.LiveCached => "real-world data",
        MetocKind.DataSet => "weather data set",
        _ => "persistence",
    };

    internal static string KindId(MetocKind k) => k switch
    {
        MetocKind.DcmModel => "dcm-model",
        MetocKind.MissionScript => "mission-script",
        MetocKind.MissionModel => "mission-model",
        MetocKind.LiveCached => "live-cached",
        MetocKind.DataSet => "data-set",
        _ => "persistence",
    };

    private static string N(double v, string f = "0") => v.ToString(f, CultureInfo.InvariantCulture);

    internal static string CloudWord(string c)
    {
        if (string.IsNullOrEmpty(c)) return null;
        string k = c.ToLowerInvariant();
        if (k.StartsWith("clear", StringComparison.Ordinal)) return "clear sky";
        if (k.StartsWith("few", StringComparison.Ordinal)) return "few clouds";
        if (k.StartsWith("scattered", StringComparison.Ordinal)) return "scattered cloud";
        if (k.StartsWith("broken", StringComparison.Ordinal)) return "broken cloud";
        if (k.StartsWith("overcast", StringComparison.Ordinal)) return "overcast";
        return k.Replace('_', ' ');
    }

    // "sea state 4, wind NE 14 kt, rain, broken cloud"
    internal static string Describe(MetocState s)
    {
        var parts = new List<string> { "sea state " + s.SeaState, "wind " + (s.Wind ?? "?") + " " + N(Math.Round(s.Knots)) + " kt" + (!double.IsNaN(s.GustKnots) && s.GustKnots >= s.Knots + 8 ? " gusting " + N(Math.Round(s.GustKnots)) : "") };
        if (!double.IsNaN(s.WaveMetres)) parts.Add("waves " + N(s.WaveMetres, "0.0") + " m");
        var wx = new List<string>();
        if (s.Thunder) wx.Add("thunderstorms");
        if (s.Rain) wx.Add("rain");
        if (s.Snow) wx.Add("snow");
        if (s.Fog) wx.Add(!double.IsNaN(s.VisibilityKm) ? "fog (visibility " + N(s.VisibilityKm, s.VisibilityKm < 1 ? "0.0" : "0") + " km)" : "fog");
        parts.Add(wx.Count == 0 ? "dry" : string.Join(" and ", wx));
        string cw = CloudWord(s.Clouds);
        if (cw != null) parts.Add(cw);
        return string.Join(", ", parts);
    }

    // What changed from a to b, in words ("sea state 3 to 5, rain begins").
    internal static string Change(MetocState a, MetocState b)
    {
        var parts = new List<string>();
        if (a.SeaState != b.SeaState) parts.Add("sea state " + (b.SeaState > a.SeaState ? "rising " : "easing ") + a.SeaState + " to " + b.SeaState);
        if (PointsApart(a.Wind, b.Wind) >= 1) parts.Add("wind " + a.Wind + " to " + b.Wind);
        if (!double.IsNaN(a.WindKnots) && !double.IsNaN(b.WindKnots) && Math.Abs(a.WindKnots - b.WindKnots) >= 8)
            parts.Add("wind " + N(Math.Round(a.WindKnots)) + " to " + N(Math.Round(b.WindKnots)) + " kt");
        void Flag(bool x, bool y, string what) { if (x != y) parts.Add(what + (y ? " begins" : " ends")); }
        Flag(a.Thunder, b.Thunder, "thunder");
        Flag(a.Rain, b.Rain, "rain");
        Flag(a.Snow, b.Snow, "snow");
        Flag(a.Fog, b.Fog, "fog");
        if (!string.Equals(CloudWord(a.Clouds), CloudWord(b.Clouds), StringComparison.Ordinal) && CloudWord(b.Clouds) != null) parts.Add(CloudWord(b.Clouds));
        return string.Join(", ", parts);
    }

    // "45 min", "1 h 10 min", "3 h".
    internal static string Minutes(double m)
    {
        int r = (int)Math.Round(m);
        if (r < 60) return N(r) + " min";
        return N(r / 60) + " h" + (r % 60 == 0 ? "" : " " + N(r % 60) + " min");
    }

    // "within 15 min", "in 25 to 40 min", "in 50 min to 1 h 20 min".
    internal static string Span(double fromMin, double toMin)
    {
        if (fromMin < 1) return "within " + Minutes(toMin);
        if (Math.Round(toMin) < 60) return "in " + N(Math.Round(fromMin)) + " to " + Minutes(toMin);
        return "in " + Minutes(fromMin) + " to " + Minutes(toMin);
    }

    internal static string Lead(double h) => h < 1 - 1e-9 ? N(Math.Round(h * 60)) + " min" : N(h, "0.#") + " h";

    // The Intel entry: a headline, the present, then only the leads where
    // something changes ("No significant change" when nothing does).
    internal static string IntelText(MetocForecast f, string place = null)
    {
        var sb = new StringBuilder();
        sb.Append("METOC FORECAST ").Append(f.Issued.ToString("HHmm", CultureInfo.InvariantCulture));
        if (!string.IsNullOrEmpty(place)) sb.Append(" ").Append(place);
        sb.Append(" (").Append(KindWord(f.Kind)).Append(")");
        sb.Append(": now ").Append(Describe(f.Now)).Append(".");
        if (Timetabled(f.Kind))
        {
            // A timetable is given as a forecaster would: each change in a
            // window on the clock, "expected", never the exact minute.
            foreach (var w in f.Windows)
            {
                double a = Math.Max(0, (w.From - f.Issued).TotalMinutes), b = (w.To - f.Issued).TotalMinutes;
                sb.Append(" Expected ").Append(w.From.ToString("HHmm", CultureInfo.InvariantCulture)).Append("-").Append(w.To.ToString("HHmm", CultureInfo.InvariantCulture))
                  .Append(" (").Append(Span(a, b)).Append("): ").Append(Change(w.Before, w.After)).Append(".");
            }
            bool outlook = f.Kind == MetocKind.MissionModel && !string.IsNullOrEmpty(f.Outlook);
            if (f.Windows.Count == 0 && !outlook) sb.Append(f.Kind == MetocKind.MissionModel ? " No front expected." : " No change expected.");
            if (outlook) sb.Append(" ").Append(f.Outlook);
            // Moving weather reaches each place at its own time: say where these are for.
            if (f.Kind == MetocKind.MissionModel && f.Windows.Count > 0 && !string.IsNullOrEmpty(f.Source)) sb.Append(" Times for ").Append(f.Source).Append(".");
            return sb.ToString();
        }
        var last = f.Now;
        bool any = false;
        foreach (var step in f.Steps.Skip(1))
        {
            string c = Change(last, step.State);
            if (c.Length == 0) continue;
            sb.Append(" By +").Append(Lead(step.LeadHours)).Append(": ").Append(c).Append(".");
            last = step.State;
            any = true;
        }
        if (!any && f.Steps.Count > 1)
            sb.Append(" No significant change through +").Append(Lead(f.Steps[f.Steps.Count - 1].LeadHours)).Append(".");
        if ((f.Kind == MetocKind.LiveCached || f.Kind == MetocKind.DataSet) && !string.IsNullOrEmpty(f.Source)) sb.Append(" Source: ").Append(f.Source).Append(".");
        if (f.Kind == MetocKind.Persistence) sb.Append(" No forecast source for this mission: present conditions held.");
        return sb.ToString();
    }

    // One line for a Tacview bookmark.
    internal static string BookmarkText(MetocState s) => "Weather: " + Describe(s);

    // ---- JSON for other mods (MnoMetoc.ForecastJson) -------------------------

    internal static string Json(MetocForecast f)
    {
        var sb = new StringBuilder();
        sb.Append("{\"format\":\"mno-metoc/1\",\"kind\":\"").Append(KindId(f.Kind)).Append("\",\"source\":").Append(Q(f.Source));
        sb.Append(",\"issued\":").Append(Q(f.Issued.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture)));
        if (!double.IsNaN(f.Lat)) sb.Append(",\"lat\":").Append(N(f.Lat, "0.####")).Append(",\"lon\":").Append(N(f.Lon, "0.####"));
        sb.Append(",\"steps\":[");
        for (int i = 0; i < f.Steps.Count; i++)
        {
            var s = f.Steps[i].State;
            if (i > 0) sb.Append(',');
            sb.Append("{\"lead_h\":").Append(N(f.Steps[i].LeadHours, "0.##"))
              .Append(",\"sea_state\":").Append(s.SeaState)
              .Append(",\"wind_from\":").Append(Q(s.Wind))
              .Append(",\"wind_kt\":").Append(N(s.Knots, "0.#"))
              .Append(",\"rain\":").Append(s.Rain ? "true" : "false")
              .Append(",\"snow\":").Append(s.Snow ? "true" : "false")
              .Append(",\"thunder\":").Append(s.Thunder ? "true" : "false")
              .Append(",\"fog\":").Append(s.Fog ? "true" : "false")
              .Append(",\"clouds\":").Append(s.Clouds == null ? "null" : Q(s.Clouds));
            if (!double.IsNaN(s.WaveMetres)) sb.Append(",\"wave_m\":").Append(N(s.WaveMetres, "0.##"));
            if (!double.IsNaN(s.GustKnots)) sb.Append(",\"gust_kt\":").Append(N(s.GustKnots, "0.#"));
            if (!double.IsNaN(s.VisibilityKm)) sb.Append(",\"vis_km\":").Append(N(s.VisibilityKm, "0.##"));
            sb.Append('}');
        }
        sb.Append("]}");
        return sb.ToString();
    }

    internal static string Q(string s)
    {
        if (s == null) return "null";
        var sb = new StringBuilder("\"");
        foreach (char c in s)
        {
            if (c == '"' || c == '\\') sb.Append('\\').Append(c);
            else if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
            else sb.Append(c);
        }
        return sb.Append('"').ToString();
    }
}
