"""SEST's GCO presentation knows exactly the GCO campaigns the pack ships.

integration/beta-feature-parity/runtime/GcoCampaigns.cs lists the campaign ids
the side choice, the opening brief, the shipyard rows and the battle photo
cards apply to (Global Command Operations, GCO: Northern Flank 2028 and GCO:
Northern Sea Route 2028) and the names the opening brief shows. A campaign renamed or re-identified in the
builders, or a new cut of GCO, must be listed there too, or it silently loses
those features; the original World Sandbox draft must never be.
"""
import json
import re
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
RUNTIME = ROOT / "integration/beta-feature-parity/runtime"
LIST = RUNTIME / "GcoCampaigns.cs"
DIST = ROOT / "integration/dist/SEST_Integration"


def constant(name):
    found = re.findall(r'internal const string ' + name + r' = "([^"]+)";', LIST.read_text(encoding="utf-8"))
    assert len(found) == 1, name
    return found[0]


def campaign(folder, kind="dynamic_campaigns"):
    return json.loads((DIST / kind / folder / "campaign.json").read_text(encoding="utf-8-sig"))


class GcoCampaignList(unittest.TestCase):
    def test_ids_and_titles_are_the_shipped_campaigns(self):
        world, flank = campaign("sest-world-regions-2028"), campaign("sest-gco-northern-flank-2028")
        route = campaign("sest-gco-northern-sea-route-2028")
        self.assertEqual((constant("World"), constant("WorldTitle")), (world["id"], world["name"]))
        self.assertEqual((constant("NorthernFlank"), constant("NorthernFlankTitle")), (flank["id"], flank["name"]))
        self.assertEqual((constant("NorthernSeaRoute"), constant("NorthernSeaRouteTitle")), (route["id"], route["name"]))

    def test_the_builders_write_those_ids(self):
        sys.path.insert(0, str(ROOT / "integration/world-sandbox"))
        try:
            import build_northern_flank
            import build_northern_sea_route
        finally:
            sys.path.pop(0)
        self.assertEqual(build_northern_flank.CAMPAIGN_ID, constant("NorthernFlank"))
        self.assertEqual(build_northern_flank.NAME, constant("NorthernFlankTitle"))
        self.assertEqual(build_northern_sea_route.CAMPAIGN_ID, constant("NorthernSeaRoute"))
        self.assertEqual(build_northern_sea_route.NAME, constant("NorthernSeaRouteTitle"))
        self.assertEqual(build_northern_sea_route.GCO_ID, constant("World"))

    def test_every_gco_campaign_in_the_menu_is_listed_and_nothing_else(self):
        listed = {constant("World"), constant("NorthernFlank"), constant("NorthernSeaRoute")}
        menu = {}
        for path in sorted((DIST / "dynamic_campaigns").glob("*/campaign.json")):
            menu[path.parent.name] = json.loads(path.read_text(encoding="utf-8-sig"))["id"]
        gco = {i for i in menu.values() if i.startswith("sest.world_sandbox_2028")}
        self.assertEqual(gco, listed, menu)
        # The original draft shares the id stem and stays outside the list.
        self.assertEqual(campaign("sest-world-sandbox", "legacy_campaigns")["id"], "sest.world_sandbox_2028")
        self.assertNotIn("sest.world_sandbox_2028", listed)

    def test_the_ids_live_in_one_file(self):
        for path in sorted(RUNTIME.glob("*.cs")):
            if path != LIST:
                with self.subTest(source=path.name):
                    self.assertNotIn("sest.world_sandbox_2028", path.read_text(encoding="utf-8"))
        uses = {p.name for p in RUNTIME.glob("*.cs") if "GcoCampaigns." in p.read_text(encoding="utf-8")}
        # DcmAttach.IsGco serves the Career start chart and Fly Out; WorldCommanderName
        # draws new names only in GCO's commander picker; World Operations shows the
        # regional dispatches and regional-watch tasks only in the global campaign.
        self.assertEqual(uses, {"DcmAttach.cs", "WorldBattleBriefing.cs", "WorldCommanderName.cs",
                                "WorldOpeningBriefing.cs", "WorldOperations.cs", "WorldSideChoice.cs"})
        # The shipyard rows follow the opening brief's test of the loaded campaign.
        self.assertIn("WorldOpeningBriefing.IsWorldCampaign()", (RUNTIME / "WorldShipyard.cs").read_text(encoding="utf-8"))


if __name__ == "__main__":
    unittest.main()
