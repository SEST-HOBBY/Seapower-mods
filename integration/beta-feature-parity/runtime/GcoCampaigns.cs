using System;

namespace Sest.RuntimeFixes;

// Global Command Operations and the regional campaign cut from it each time
// it is built (integration/world-sandbox/build_regions.py and
// build_northern_flank.py). They share GCO's sides, buy list and pack, so
// SEST's GCO presentation (the side choice, the opening brief, the shipyard
// rows and the battle photo cards) applies to each of them; every other
// campaign is left as its author wrote it. tools/tests/test_gco_campaigns.py
// holds these ids and titles to the pack's campaign.json files.
internal static class GcoCampaigns
{
    internal const string World = "sest.world_sandbox_2028.regional";
    internal const string NorthernFlank = "sest.world_sandbox_2028.northern_flank";
    internal const string WorldTitle = "Global Command Operations (GCO)";
    internal const string NorthernFlankTitle = "GCO: Northern Flank 2028";

    private static readonly string[] Ids = { World, NorthernFlank };
    private static readonly string[] Titles = { WorldTitle, NorthernFlankTitle };

    internal static bool Is(string id) => id != null && Array.IndexOf(Ids, id) >= 0;

    // The campaign's menu name; GCO's for any id that is not one of these.
    internal static string Title(string id)
    {
        int i = id == null ? -1 : Array.IndexOf(Ids, id);
        return i < 0 ? WorldTitle : Titles[i];
    }
}
