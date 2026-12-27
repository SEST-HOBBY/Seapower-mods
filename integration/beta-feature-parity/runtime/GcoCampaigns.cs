using System;

namespace Sest.RuntimeFixes;

// Global Command Operations and the regional campaigns cut from it each time
// it is built (integration/world-sandbox/build_regions.py,
// build_northern_flank.py and build_northern_sea_route.py). They share GCO's
// sides, buy list and pack, so
// SEST's GCO presentation (the side choice, the opening brief, the shipyard
// rows and the battle photo cards) applies to each of them; every other
// campaign is left as its author wrote it. tools/tests/test_gco_campaigns.py
// holds these ids and titles to the pack's campaign.json files.
internal static class GcoCampaigns
{
    internal const string World = "sest.world_sandbox_2028.regional";
    internal const string NorthernFlank = "sest.world_sandbox_2028.northern_flank";
    internal const string NorthernSeaRoute = "sest.world_sandbox_2028.northern_sea_route";
    internal const string WorldTitle = "Global Command Operations (GCO)";
    internal const string NorthernFlankTitle = "GCO: Northern Flank 2028";
    internal const string NorthernSeaRouteTitle = "GCO: Northern Sea Route 2028";

    // GCO with the player's own Red and Blue (WorldSidesRules.cs): this and the
    // line-up's code. Made from GCO's campaign.json in memory, never a file.
    internal const string LineupPrefix = "sest.world_sandbox_2028.sides.";

    // GCO's lessons (WorldTutorial.cs), made from GCO's campaign.json in memory too.
    internal const string Tutorial = "sest.world_sandbox_2028.tutorial";
    internal const string TutorialTitle = "Global Command Operations: Tutorial";

    private static readonly string[] Ids = { World, NorthernFlank, NorthernSeaRoute, Tutorial };
    private static readonly string[] Titles = { WorldTitle, NorthernFlankTitle, NorthernSeaRouteTitle, TutorialTitle };

    internal static bool Is(string id) => id != null && (Array.IndexOf(Ids, id) >= 0 || IsLineup(id));

    internal static bool IsLineup(string id) => id != null && id.StartsWith(LineupPrefix, StringComparison.Ordinal);

    // GCO's whole world, with its own sides or the player's, and as a tutorial.
    internal static bool IsWorld(string id) => id == World || id == Tutorial || IsLineup(id);

    // The campaign a line-up or the tutorial is made from, whose files beside campaign.json they use.
    internal static string MadeFrom(string id) => IsWorld(id) ? World : id;

    // The campaign's menu name; GCO's for any id that is not one of these.
    internal static string Title(string id)
    {
        int i = id == null ? -1 : Array.IndexOf(Ids, id);
        return i < 0 ? WorldTitle : Titles[i];
    }
}
