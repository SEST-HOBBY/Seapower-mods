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
    def test_ids_and_titles_are_the_shipped_campaign(self):
        world = campaign("sest-world-regions-2028")
        self.assertEqual((constant("World"), constant("WorldTitle")), (world["id"], world["name"]))

    def test_gco_is_the_only_dynamic_gco_campaign_in_the_menu(self):
        # GCO: Northern Flank 2028 and Northern Sea Route 2028 left the pack in
        # the update after 1.2.3 (owner, 22 Dec 2026). The runtime still lists
        # their ids until its next version; the menu must not offer them.
        menu = {}
        for path in sorted((DIST / "dynamic_campaigns").glob("*/campaign.json")):
            menu[path.parent.name] = json.loads(path.read_text(encoding="utf-8-sig"))["id"]
        gco = {i for i in menu.values() if i.startswith("sest.world_sandbox_2028")}
        self.assertEqual(gco, {constant("World")}, menu)
        self.assertNotIn(constant("NorthernFlank"), menu.values())
        self.assertNotIn(constant("NorthernSeaRoute"), menu.values())
        # The original draft shares the id stem and stays outside the list.
        self.assertEqual(campaign("sest-world-sandbox", "legacy_campaigns")["id"], "sest.world_sandbox_2028")
        self.assertNotIn("sest.world_sandbox_2028", gco)

    def test_the_ids_live_in_one_file(self):
        for path in sorted(RUNTIME.glob("*.cs")):
            if path != LIST:
                with self.subTest(source=path.name):
                    self.assertNotIn("sest.world_sandbox_2028", path.read_text(encoding="utf-8"))
        uses = {p.name for p in RUNTIME.glob("*.cs") if "GcoCampaigns." in p.read_text(encoding="utf-8")}
        # DcmAttach.IsGco serves the Career start chart and Fly Out; WorldCommanderName
        # draws new names only in GCO's commander picker; World Operations shows the
        # regional dispatches and regional-watch tasks only in the global campaign;
        # the movable start map and trait lines belong to GCO's start window; the cable
        # tap follows the nations of a player's own line-up, and so do the land grid
        # and the Construction Extension's starting sites; the airlift fields and the
        # classes of the computer's landings follow GCO's own bases and navies; the
        # start page's unit lists sort by a heading in GCO only; the dates of
        # reinforcements, the player's next division and its port are GCO's own rules;
        # neutral countries join only wars with the player's own line-up;
        # the hull prices and the points of a ship start are for its ships alone.
        # the tutorial's row stands on GCO's first page only;
        # a fixed fleet is a choice of GCO's world alone, never of its tutorial.
        # so is base access, for the Careers begun in it;
        # the main menu's button opens GCO; its medals and its newspapers are its own;
        # the types its airlift flies and its divisions sail in follow its nations.
        self.assertEqual(uses, {"DcmAttach.cs", "GcoMenu.cs", "Medals.cs", "WorldAirlifters.cs", "WorldBaseAccess.cs", "WorldBattleBriefing.cs", "WorldCableTap.cs", "WorldCommanderName.cs", "WorldFixedFleet.cs", "WorldHullPrices.cs",
                                "WorldLand.cs", "WorldLandWar.cs", "WorldLift.cs", "WorldNeutrals.cs", "WorldNuclear.cs", "WorldOpeningBriefing.cs", "WorldOperations.cs", "WorldPress.cs", "WorldScore.cs", "WorldSideChoice.cs",
                                "WorldSealift.cs", "WorldSites.cs", "WorldStartPages.cs", "WorldTutorial.cs", "WorldUnitLists.cs"})
        # The shipyard rows follow the opening brief's test of the loaded campaign.
        self.assertIn("WorldOpeningBriefing.IsWorldCampaign()", (RUNTIME / "WorldShipyard.cs").read_text(encoding="utf-8"))


if __name__ == "__main__":
    unittest.main()
