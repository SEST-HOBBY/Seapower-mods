using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Sest.RuntimeFixes;

// The land-based intercontinental missiles of Global Command Operations: where
// they stand, how many, and the order page (F11, Nuclear). Pure C#;
// LandMissiles.cs feeds it, NuclearRules.cs says when they may be used and
// keeps how many are gone.
//
// Places and types follow published accounts (Wikipedia's articles on the
// units and bases; Federation of American Scientists' notebooks behind them).
// The numbers are MNO's own: one ready unit each, not a country's whole force,
// so that the war stays a naval one. France and Britain have no such missiles:
// theirs are aboard submarines.
internal sealed class MissileSite
{
    internal readonly string Id, Nation, Name, Round;
    internal readonly int Missiles;
    internal readonly double Lat, Lon;

    private MissileSite(string id, string nation, string name, string round, int missiles, double lat, double lon)
    {
        Id = id; Nation = nation; Name = name; Round = round; Missiles = missiles; Lat = lat; Lon = lon;
    }

    // Saves keep the ids: never rename one.
    internal static readonly MissileSite[] All =
    {
        new MissileSite("us_malmstrom", "US", "Malmstrom silos", "mno_lgm-30g", 10, 47.50, -111.19),      // 341st Missile Wing; a flight is ten silos
        new MissileSite("us_minot", "US", "Minot silos", "mno_lgm-30g", 10, 48.42, -101.36),              // 91st Missile Wing
        new MissileSite("us_warren", "US", "F.E. Warren silos", "mno_lgm-30g", 10, 41.13, -104.87),       // 90th Missile Wing
        new MissileSite("ru_uzhur", "Russia", "Uzhur silos", "ru_rs28_sarmat", 6, 55.31, 89.83),          // 62nd Rocket Division, first to convert to the RS-28
        new MissileSite("ru_tatishchevo", "Russia", "Tatishchevo silos", "wp_ss-27", 10, 51.67, 45.60),   // 60th Rocket Division
        new MissileSite("ru_teykovo", "Russia", "Teykovo mobile launchers", "wp_ss-27", 9, 56.85, 40.54), // 54th Guards Rocket Division
        new MissileSite("cn_hanzhong", "China", "Hanzhong mobile launchers", "pla_df-41", 12, 33.07, 107.02), // 644 Brigade
        new MissileSite("cn_chifeng", "China", "Chifeng mobile launchers", "pla_df-41", 12, 42.26, 118.89),   // 651 Brigade
        new MissileSite("cn_yumen", "China", "Yumen silos", "pla_df-41", 10, 39.83, 97.57)                // the silo field; which missile fills it is not settled
    };

    internal static MissileSite Of(string id) => All.FirstOrDefault(s => s.Id == id);

    // The campaign's map runs over more than one turn of the globe (a base may
    // stand at 243 degrees east) and flies missiles straight across it: the
    // launch is put on the turn nearest the target.
    internal double LonFor(double target) => Lon + 360 * Math.Round((target - Lon) / 360);
}

// The strike the player is putting together on the page. Not saved.
internal sealed class MissileOrder
{
    internal sealed class Target { internal string Id, Name, Country; internal double Nm; }
    internal sealed class Silo { internal MissileSite Site; internal string Missile; internal int Left; internal double From, To; }

    internal sealed class Picture
    {
        internal bool Open, EnemyOpen;
        internal string Closed;                                       // why the player cannot give this order, or null
        internal List<string> Rules = new List<string>();
        internal List<Silo> Ours = new List<Silo>(), Theirs = new List<Silo>();
        internal Func<MissileSite, List<Target>> Reach;                // enemy bases a site reaches, by country and name
    }

    internal string Site, Country, Base, Said;
    internal int Missiles = 1;
    internal bool Armed;

    internal static string Step(IList<string> all, string now, int step)
    {
        if (all.Count == 0) return null;
        int at = all.IndexOf(now);
        return at < 0 ? all[0] : all[((at + step) % all.Count + all.Count) % all.Count];
    }

    private static string N(double nm) => nm.ToString("#,0", CultureInfo.InvariantCulture);

    internal static string Line(Silo s) => s.Site.Name + " | " + WorldSidesRules.Name(s.Site.Nation) + " | " + s.Missile + " | " +
        (s.Left == 0 ? "all fired" : s.Left + " of " + s.Site.Missiles + " left") + " | reach " + (s.From >= 500 ? N(s.From) + " to " : "") + N(s.To) + " nm";

    // The page, line by line, as LandWarRules.Page. changed: draw it again.
    // fire: launches, and answers with what to tell the player.
    internal void Page(Picture p, Action<CostLineKind, string> summary, Action<CostLineKind, string> detail,
        Action<string, string, Action<int>> choose, Action changed, Func<MissileSite, string, int, string> fire)
    {
        int left = p.Ours.Sum(s => s.Left);
        summary(CostLineKind.PlayerTotal, "Our nuclear missiles are " + (p.Open ? "released" : "locked") + ", the enemy's are " + (p.EnemyOpen ? "released" : "locked"));
        foreach (string line in p.Rules) detail(CostLineKind.Body, line);

        detail(CostLineKind.Section, "OUR LAND-BASED MISSILES");
        foreach (var s in p.Ours) detail(CostLineKind.Item, Line(s));
        if (p.Ours.Count == 0) detail(CostLineKind.Item, "No country on our side has any. Ours are aboard ballistic missile submarines, fired from the submarine's own orders menu.");

        if (p.Ours.Count > 0)
        {
            detail(CostLineKind.Section, "ORDER A STRIKE");
            string no = p.Closed ?? (!p.Open ? "Locked. " : left == 0 ? "All our land-based missiles are fired." : null);
            if (p.Closed == null && !p.Open) no += "The order is given here once they are released.";
            if (no != null) { Armed = false; detail(CostLineKind.Time, no); }
            else Order(p, detail, choose, changed, fire);
            if (Said != null) detail(CostLineKind.Amount, Said);
        }

        detail(CostLineKind.Section, "THE ENEMY'S LAND-BASED MISSILES");
        foreach (var s in p.Theirs) detail(CostLineKind.Item, s.Site.Name + " | " + WorldSidesRules.Name(s.Site.Nation) + " | " + s.Missile);
        if (p.Theirs.Count == 0) detail(CostLineKind.Item, "None that we know of.");
        detail(CostLineKind.Time, "Missile sites cannot be struck in this campaign, on either side. Missiles that are fired are not replaced.");
    }

    private void Order(Picture p, Action<CostLineKind, string> detail, Action<string, string, Action<int>> choose, Action changed, Func<MissileSite, string, int, string> fire)
    {
        // What was chosen before may be gone by now; then nothing stays armed.
        void Keep(ref string now, IList<string> all) { if (now == null || !all.Contains(now)) { now = all.FirstOrDefault(); Armed = false; } }
        void Changed(Action change) { change(); Armed = false; Said = null; changed(); }

        var ready = p.Ours.Where(s => s.Left > 0).ToList();
        var sites = ready.Select(s => s.Site.Id).ToList();
        Keep(ref Site, sites);
        var from = ready.First(s => s.Site.Id == Site);
        choose("From", from.Site.Name + " (" + from.Left + " " + from.Missile + ")", step => Changed(() => Site = Step(sites, Site, step)));

        var reach = p.Reach(from.Site);
        if (reach.Count == 0) { Armed = false; detail(CostLineKind.Time, "No enemy base is in their reach."); return; }
        var countries = reach.Select(t => t.Country).Distinct().ToList();
        Keep(ref Country, countries);
        choose("Country", WorldSidesRules.Name(Country), step => Changed(() => Country = Step(countries, Country, step)));
        var there = reach.Where(t => t.Country == Country).ToList();
        var ids = there.Select(t => t.Id).ToList();
        Keep(ref Base, ids);
        var at = there.First(t => t.Id == Base);
        choose("Base", at.Name + ", " + N(at.Nm) + " nm", step => Changed(() => Base = Step(ids, Base, step)));
        if (Missiles > from.Left) { Missiles = from.Left; Armed = false; }
        choose("Missiles", Missiles.ToString(CultureInfo.InvariantCulture), step => Changed(() => Missiles = Math.Max(1, Math.Min(from.Left, Missiles + step))));

        // Two presses, so that no single click starts a nuclear war.
        choose("Launch", Armed ? "ARMED: right arrow again to fire, left to stand down" : "Safe: right arrow to arm", step =>
        {
            Said = null;
            if (step < 0) Armed = false;
            else if (!Armed) Armed = true;
            else { Armed = false; Said = fire(from.Site, Base, Missiles); }
            changed();
        });
    }
}
