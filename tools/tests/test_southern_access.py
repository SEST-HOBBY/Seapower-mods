import json
import unittest
from pathlib import Path
from global_land_mask import globe

ROOT = Path(__file__).resolve().parents[2] / "integration"
SPEC = json.loads((ROOT / "world-sandbox/southern-access.json").read_text())
WORLD = json.loads((ROOT / "dist/SEST_Integration/dynamic_campaigns/sest-world-regions-2028/campaign.json").read_text())


class SouthernAccess(unittest.TestCase):
    def test_geography_and_supply(self):
        bases = {b["id"]: b for b in WORLD["bases"]}
        self.assertEqual(len(bases), len(WORLD["bases"]))
        for site in SPEC["sites"]:
            b = bases[site["id"]]
            self.assertTrue(site["source"].startswith("https://"))
            self.assertEqual(b["income"], 0)
            self.assertFalse(b.get("depot") or b.get("shipyard"))
            self.assertTrue(bases[b["supplyFrom"]]["depot"])
            self.assertEqual(bases[b["supplyFrom"]]["side"], b["side"])
            self.assertFalse(any(f["base"] == b["id"] for f in WORLD["forces"]))
            point = [b["lat"], b["lon"]]
            if "airport" in site:
                self.assertTrue(globe.is_land(*point))
                self.assertEqual(point, site["reference"])
                self.assertEqual(b["field"]["heading"], site["heading"])
                self.assertEqual([b["field"]["lat"], b["field"]["lon"]], point)
            else:
                self.assertTrue(globe.is_ocean(*point))
                self.assertEqual(point, site["anchor"])
                self.assertLess(sum((x-y)**2 for x,y in zip(point,site["reference"])), (0.035 if site["id"] == "south_port_said" else 0.025)**2)

    def test_tasman_route(self):
        lane = SPEC["lane"]
        self.assertEqual(WORLD["traffic"]["lanes"].count(lane), 1)
        points = lane["points"]
        for a, b in zip(points, points[1:]):
            for i in range(501):
                self.assertTrue(globe.is_ocean(*(x+(y-x)*i/500 for x,y in zip(a,b))))
