using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Sest.RuntimeFixes;

// The land-based intercontinental missiles of Global Command Operations: where
// they stand, how many, and the order page (F11, Orders). Pure C#;
// LandMissiles.cs feeds it, NuclearRules.cs says when they may be used and
// keeps how many are gone.
//
// Places and types follow published accounts (Wikipedia's articles on the
// units and bases; Federation of American Scientists' notebooks behind them).
// The numbers are MNO's own: one ready unit each, not a country's whole force,
// so that the war stays a naval one. France and Britain have no such missiles:
// theirs are aboard submarines.
internal sealed class MissileSite : StrikeSite
{
    internal readonly string Round;
    internal readonly int Missiles;
    internal readonly bool Mobile;

    private MissileSite(int number, string id, string nation, string name, bool mobile, string round, int missiles, double lat, double lon) : base(-9000 - number, id, nation, name, lat, lon)
    {
        Mobile = mobile; Round = round; Missiles = missiles;
    }

    // Saves keep the ids, and a strike under way the number: never change one.
    internal static readonly MissileSite[] All =
    {
        new MissileSite(1, "us_malmstrom", "US", "Malmstrom silos", false, "mno_lgm-30g", 10, 47.50, -111.19),      // 341st Missile Wing; a flight is ten silos
        new MissileSite(2, "us_minot", "US", "Minot silos", false, "mno_lgm-30g", 10, 48.42, -101.36),              // 91st Missile Wing
        new MissileSite(3, "us_warren", "US", "F.E. Warren silos", false, "mno_lgm-30g", 10, 41.13, -104.87),       // 90th Missile Wing
        new MissileSite(4, "ru_uzhur", "Russia", "Uzhur silos", false, "ru_rs28_sarmat", 6, 55.31, 89.83),          // 62nd Rocket Division, first to convert to the RS-28
        new MissileSite(5, "ru_tatishchevo", "Russia", "Tatishchevo silos", false, "wp_ss-27", 10, 51.67, 45.60),   // 60th Rocket Division
        new MissileSite(6, "ru_teykovo", "Russia", "Teykovo mobile launchers", true, "wp_ss-27", 9, 56.85, 40.54), // 54th Guards Rocket Division
        new MissileSite(7, "cn_hanzhong", "China", "Hanzhong mobile launchers", true, "pla_df-41", 12, 33.07, 107.02), // 644 Brigade
        new MissileSite(8, "cn_chifeng", "China", "Chifeng mobile launchers", true, "pla_df-41", 12, 42.26, 118.89),   // 651 Brigade
        new MissileSite(9, "cn_yumen", "China", "Yumen silos", false, "pla_df-41", 10, 39.83, 97.57)                // the silo field; which missile fills it is not settled
    };

    internal static MissileSite Of(string id) => All.FirstOrDefault(s => s.Id == id);
    internal static MissileSite Of(int order) => order < 0 ? All.FirstOrDefault(s => s.Order == order) : null;

    // ---- Under attack: MNO's own judgement ------------------------------------
    // A silo is a hardened hole that takes direct hits, a launcher on wheels a
    // soft target. Weight is DCM's, the Power of the warheads that get through:
    // 64 for a Tomahawk, so about five for a silo and three for a launcher.
    internal const double SiloWeight = 300, LauncherWeight = 180;
    internal const int NuclearSilos = 4, NuclearLaunchers = 6; // for each nuclear missile that arrives

    internal double Each => Mobile ? LauncherWeight : SiloWeight;
    internal string Things(int n) => Mobile ? (n == 1 ? "launcher" : "launchers") : n == 1 ? "silo" : "silos";

    internal override string Label => "missile site";
    internal override string Kind => "nuclear missile site, " + WorldSidesRules.Name(Nation);
    internal override string Done => "missiles destroyed";
    internal override string Effect => "Every " + Things(1) + " destroyed is one nuclear missile the enemy cannot fire.";

    // Of what is left there. roll, 0 to 1, settles the part of a missile over.
    internal int Destroyed(double weight, double roll, int left)
    {
        double n = Math.Max(0, weight) / Each;
        return Math.Min(left, (int)n + (roll < n - (int)n ? 1 : 0));
    }

    internal int DestroyedNuclear(int landed, int left) => Math.Min(left, Math.Max(0, landed) * (Mobile ? NuclearLaunchers : NuclearSilos));

    // A struck site fires nothing for as long as the same weight closes a
    // runway in Dynamic Campaign Mod: 48 hours at most, from a weight of 1,000.
    internal const double ShutMost = 48, ShutWeight = 1000;
    internal static double ShutHours(double weight) => ShutMost * Math.Min(1, Math.Max(0, weight) / ShutWeight);

    internal static string At(DateTime t) => t.ToString("d MMM HH:mm", CultureInfo.InvariantCulture) + "Z";

    // What a strike did, for the message and the report, which keeps only this
    // sentence; Read has the figures back for the report's stamp and boxes.
    internal string Did(int gone, int left, double hours)
    {
        string what = left == 0 ? "nothing was left there to destroy" : gone == 0 ? "no " + Things(1) + " was destroyed" : gone + " " + Things(gone) + (gone == 1 ? " was" : " were") + " destroyed" + (gone == left ? ", the last of them" : "");
        return gone < left && hours >= 0.5 ? what + ", no launch from there for " + hours.ToString("0", CultureInfo.InvariantCulture) + " h" : what;
    }

    private static readonly Regex ended = new Regex(@"^(?:(?<gone>\d+) (?<what>silos?|launchers?) (?:was|were) destroyed|no (?:silo|launcher) was destroyed)(?:, the last of them)?(?:, no launch from there for (?<hours>\d+) h)?$", RegexOptions.CultureInvariant);

    internal static bool Read(string done, out int gone, out int hours)
    {
        gone = hours = 0;
        var m = ended.Match(done ?? "");
        if (!m.Success) return false;
        if (m.Groups["gone"].Success) gone = int.Parse(m.Groups["gone"].Value, CultureInfo.InvariantCulture);
        if (m.Groups["hours"].Success) hours = int.Parse(m.Groups["hours"].Value, CultureInfo.InvariantCulture);
        return true;
    }

    // The report's stamp, as "RUNWAY OUT 48 H" after a strike on an airfield.
    internal string Stamp(int gone, int hours) => gone > 0 ? gone + " " + Things(gone).ToUpperInvariant() + " DESTROYED" : hours > 0 ? "SITE OUT " + hours + " H" : "LITTLE DAMAGE";

    // The campaign's map runs over more than one turn of the globe (a base may
    // stand at 243 degrees east) and flies missiles straight across it: the
    // launch is put on the turn nearest the target.
    internal double LonFor(double target) => Lon + 360 * Math.Round((target - Lon) / 360);
}

// The strike the player is putting together on the page. Not saved.
internal sealed class MissileOrder
{
    internal sealed class Target { internal string Id, Name, Country; internal double Nm; }
    internal sealed class Silo { internal MissileSite Site; internal string Missile; internal int Left, Lost; internal double From, To; internal DateTime? Shut; }

    internal sealed class Picture
    {
        internal bool Open, EnemyOpen;
        internal string Closed;                                       // why the player cannot give this order, or null
        internal List<string> Rules = new List<string>();
        internal List<Silo> Ours = new List<Silo>(), Theirs = new List<Silo>();
        internal Func<MissileSite, List<Target>> Reach;                // enemy bases and missile sites a site reaches, by country
        internal Func<string> Release;                                 // orders the release, and answers with what to tell; null where he may not
        internal bool Struck;                                          // whether missile sites can be struck
    }

    internal string Site, Base, Said;
    internal int Missiles = 1;
    internal bool Armed, Releasing;


    private static string N(double nm) => nm.ToString("#,0", CultureInfo.InvariantCulture);

    private static string Out(Silo s) => s.Left > 0 && s.Shut is DateTime until ? ", out of action until " + MissileSite.At(until) : "";

    internal static string Line(Silo s) => s.Site.Name + " | " + WorldSidesRules.Name(s.Site.Nation) + " | " + s.Missile + " | " +
        (s.Left == 0 ? (s.Lost == 0 ? "all fired" : "none left") : s.Left + " of " + s.Site.Missiles + " left") + (s.Lost > 0 ? ", " + s.Lost + " destroyed" : "") + Out(s) + " | reach " + (s.From >= 500 ? N(s.From) + " to " : "") + N(s.To) + " nm";

    // The page of this order. fire: launches, and answers with what to tell the player.
    internal void Page(Picture p, CampaignCosts.CostView v, Func<MissileSite, string, int, string> fire)
    {
        void Detail(CostLineKind kind, string text) => v.AddDetail(kind, text);
        int left = p.Ours.Sum(s => s.Left);
        foreach (string line in p.Rules) Detail(CostLineKind.Body, line);
        if (Said != null) Detail(CostLineKind.Amount, Said);

        if (p.Release == null || p.Open) Releasing = false;
        else
        {
            v.AddHeading("ORDER THE FIRST USE");
            Detail(CostLineKind.Item, "Your rank lets you release our nuclear missiles before the enemy uses his. A release cannot be taken back.");
            Two(v, "Release", Releasing, "Locked", on => Releasing = on, p.Release);
        }

        if (p.Ours.Count > 0)
        {
            v.AddHeading("ORDER A STRIKE");
            string no = p.Closed ?? (!p.Open ? "Locked. " : left == 0 ? "We have no land-based missiles left." : p.Ours.All(s => s.Left == 0 || s.Shut != null) ? "Every site with missiles left is out of action." : null);
            if (p.Closed == null && !p.Open) no += "The order is given here once they are released.";
            if (no != null) { Armed = false; Detail(CostLineKind.Time, no); }
            else Order(p, v, fire);
        }

        v.AddHeading("OUR LAND-BASED MISSILES", left == 0 ? null : left + " left");
        foreach (var s in p.Ours) Detail(CostLineKind.Item, Line(s));
        if (p.Ours.Count == 0) Detail(CostLineKind.Item, "No country on our side has any. Ours are aboard ballistic missile submarines, fired from the submarine's own orders menu.");

        v.AddHeading("THE ENEMY'S LAND-BASED MISSILES", null, true);
        foreach (var s in p.Theirs) Detail(CostLineKind.Item, s.Site.Name + " | " + WorldSidesRules.Name(s.Site.Nation) + " | " + s.Missile + (s.Lost > 0 ? " | " + s.Lost + " destroyed by us" + (s.Left == 0 ? ", none left" : "") : "") + Out(s).Replace(", out", " | out"));
        if (p.Theirs.Count == 0) Detail(CostLineKind.Item, "None that we know of.");
        Detail(CostLineKind.Time, (p.Struck
            ? "Destroy them before they are fired: aircraft with a strike loadout, land-attack missiles and our own nuclear missiles can strike a site in their reach, from the same menus as a base. A silo takes about " +
              MissileSite.SiloWeight.ToString("0", CultureInfo.InvariantCulture) + " of warhead weight, a mobile launcher " + MissileSite.LauncherWeight.ToString("0", CultureInfo.InvariantCulture) + ". What is left there cannot be fired for up to " + MissileSite.ShutMost.ToString("0", CultureInfo.InvariantCulture) + " hours after a strike, as a struck runway. Submarines keep theirs. "
            : "Missile sites cannot be struck in this campaign, on either side. ") + "Missiles that are fired or destroyed are not replaced.");
    }

    // Two presses, so that no single click starts a nuclear war.
    private void Two(CampaignCosts.CostView v, string what, bool armed, string rest, Action<bool> arm, Func<string> order)
    {
        var c = new PageChoice { Label = what, Value = armed ? "ARMED" : rest, Form = true, Note = armed ? "Press again to give the order. It cannot be taken back." : null };
        c.Button(armed ? what + " now" : "Arm", () =>
        {
            Said = null;
            if (!armed) arm(true);
            else { arm(false); Said = order(); }
            v.Changed();
        }, armed);
        if (armed) c.Button("Stand down", () => { Said = null; arm(false); v.Changed(); });
        v.AddChoice(c);
    }

    private void Order(Picture p, CampaignCosts.CostView v, Func<MissileSite, string, int, string> fire)
    {
        // What was chosen before may be gone by now; then nothing stays armed.
        void Keep(ref string now, IList<string> all) { if (now == null || !all.Contains(now)) { now = all.FirstOrDefault(); Armed = false; } }
        void Pick(string label, IList<string> names, int now, Action<int> set, IList<string> more = null, bool list = true) => v.AddChoice(new PageChoice { Label = label, Value = names[now] + (more == null ? "" : ", " + more[now]), Names = names, More = more, Now = now, Form = true, Long = list, Set = i => { set(i); Armed = false; Said = null; v.Changed(); } });

        var ready = p.Ours.Where(s => s.Left > 0 && s.Shut == null).ToList();
        Keep(ref Site, ready.Select(s => s.Site.Id).ToList());
        int at = ready.FindIndex(s => s.Site.Id == Site); var from = ready[at];
        Pick("From", ready.Select(s => s.Site.Name).ToList(), at, i => Site = ready[i].Site.Id, ready.Select(s => s.Left + " " + s.Missile).ToList());

        var reach = p.Reach(from.Site);
        if (reach.Count == 0) { Armed = false; v.AddDetail(CostLineKind.Time, "No enemy target is in their reach."); return; }
        Keep(ref Base, reach.Select(t => t.Id).ToList());
        at = reach.FindIndex(t => t.Id == Base);
        Pick("Target", reach.Select(t => t.Name).ToList(), at, i => Base = reach[i].Id, reach.Select(t => WorldSidesRules.Name(t.Country) + ", " + N(t.Nm) + " nm").ToList());
        if (Missiles > from.Left) { Missiles = from.Left; Armed = false; }
        Pick("Missiles", Enumerable.Range(1, from.Left).Select(n => n.ToString(CultureInfo.InvariantCulture)).ToList(), Missiles - 1, i => Missiles = i + 1, null, false);
        Two(v, "Launch", Armed, "Safe", on => Armed = on, () => fire(from.Site, Base, Missiles));
    }
}
