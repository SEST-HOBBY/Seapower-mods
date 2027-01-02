using System;

namespace Sest.RuntimeFixes;

// Which medal a deed earns in MNO's campaigns, and how soon the same one may come
// again (Medals.cs). Award ids are Dynamic Campaign Mod's own.
internal static class MedalRules
{
    internal const string Cross = "navy_cross", Service = "distinguished_service", Silver = "silver_star", Bronze = "bronze_star",
        Commendation = "commendation", Achievement = "achievement", Sea = "sea_service", Merit = "meritorious_service";
    internal const int SeaWeeks = 4;

    internal struct Battle
    {
        // Settled: fought by the campaign, not by the player. Scale: 1 for a task force, up to 6 for the theatre.
        internal bool Won, Settled;
        internal int Scale, CapitalsNeeded, Capitals, Warships, EnemyLost;
        internal double Ours, Theirs;
        internal double Odds => Ours > 0 ? Theirs / Ours : 0;
    }

    // The medal for a battle DCM would give `id` for.
    internal static string ForBattle(string id, Battle b)
    {
        int scale = Math.Max(1, b.Scale), need = Math.Max(1, b.CapitalsNeeded);
        if (id == Cross && b.Won && !b.Settled)
        {
            if (b.Capitals >= 2 * need || b.Odds >= 3 && b.EnemyLost >= 3 * scale) return Cross;
            if (b.Capitals >= need || b.EnemyLost >= 2 * scale) return Silver;
        }
        if (id == Service) return b.Settled ? Commendation : Service;
        // A crippled ship brought through; a win at odds of 1.25 alone is no longer a Silver Star.
        if (id == Silver && !b.Settled && !(b.Won && b.EnemyLost >= scale && b.Odds >= 1.25)) return Silver;
        if (b.Warships >= 3 * scale && !b.Settled) return Bronze;
        if (b.EnemyLost >= 4 * scale && b.Won || b.Capitals >= need) return Commendation;
        return Achievement;
    }

    // An air strike is settled on the map.
    internal static string ForStrike(string id, int scale, int warships) =>
        id == Cross ? Bronze : warships >= 2 * Math.Max(1, scale) ? Commendation : Achievement;

    // Campaign days before the same award may be given again.
    internal static int DaysApart(string id)
    {
        switch (id)
        {
            case Cross: case "unit_presidential": return 60;
            case Service: case Silver: case Merit: case "unit_navy": return 30;
            case Bronze: case Commendation: case Achievement: case "unit_meritorious": return 14;
            default: return id != null && id.StartsWith("allied_", StringComparison.Ordinal) ? 30 : 0;
        }
    }
}
