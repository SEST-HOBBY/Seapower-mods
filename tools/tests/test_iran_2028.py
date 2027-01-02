"""GCO starts in October 2028: Iran has no frigate left (looked up 2 Jan 2027).

en.wikipedia.org/wiki/Alvand-class_frigate: "All the remaining vessels were sunk
during the 2026 Iran war". See docs/campaigns/gulf/GULF-DOSSIER-CHECKED.md.
"""
import json
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
WORLD = ROOT / ("integration/world-sandbox/SEST_World_Campaign/dynamic_campaigns/"
                "sest-world-regions-2028/campaign.json")
LOST = ("ir_ffg_alvand", "irgcn_fsg_shahid_soleimani", "ir_pf_bayandor")


class Iran2028(unittest.TestCase):
    def test_no_lost_ship_stands_in_the_world(self):
        world = json.loads(WORLD.read_text(encoding="utf-8"))
        found = [(force["name"], unit) for force in world["forces"] for unit in force.get("units", [])
                 if unit.startswith(LOST)]
        self.assertEqual([], found)

    def test_iran_still_has_boats_at_its_three_bases_and_off_makran(self):
        world = json.loads(WORLD.read_text(encoding="utf-8"))
        names = {f["name"] for f in world["forces"] if any("ir_ptg" in u for u in f.get("units", []))}
        for name in ("Bandar Abbas Naval Base harbour", "Bushehr Naval Base harbour", "Jask Naval Base harbour",
                     "Iranian Makran coastal patrol"):
            self.assertIn(name, names)


if __name__ == "__main__":
    unittest.main()
