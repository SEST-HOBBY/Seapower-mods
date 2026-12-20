"""Preserve the old watch registry independently from the playable DCM lanes."""
import json
import unittest
from pathlib import Path
import numpy as np
from global_land_mask import globe

ROOT = Path(__file__).resolve().parents[2]
SPEC = json.loads((ROOT / "integration/world-sandbox/regional-traffic.json").read_text())
REG = json.loads((ROOT / SPEC["source"]).read_text())
PATH = "dynamic_campaigns/sest-world-regions-2028/campaign.json"
WORLD = json.loads((ROOT / "integration/world-sandbox/SEST_World_Campaign" / PATH).read_text())


class RegionalWatch(unittest.TestCase):
    def test_preserve_anchors(self):
        self.assertEqual(WORLD["id"], REG["campaign_id"])
        objects = REG["objects"]
        refs = {ref for z in objects["zones"] for ref in z["native_base_ids_existing"]}
        self.assertEqual(len(refs), 26)
        self.assertFalse(refs - {b["id"] for b in WORLD["bases"]})
        self.assertEqual([len(objects[k]) for k in ("zones","gates","corridor_families")], [26,12,6])
        self.assertEqual(WORLD, json.loads((ROOT / "integration/dist/SEST_Integration" / PATH).read_text()))

    def test_scenario_lanes(self):
        families = {f["id"]:f for f in REG["objects"]["corridor_families"]}
        zones = {z["id"] for z in REG["objects"]["zones"]}
        for route in SPEC["routes"]:
            self.assertIsNone(families[route["family"]]["route_waypoints"])
            self.assertTrue(set(route["zones"]) <= zones)
            lane = route["lane"]
            self.assertEqual(WORLD["traffic"]["lanes"].count(lane),1)
            pts = lane["points"]
            for a,b in zip(pts,pts[1:]):
                lat, lon = np.linspace(a,b,5001).T
                self.assertFalse(globe.is_land(lat,lon).any(),(a,b))
                self.assertGreater(lat.min(),-60)

    def test_polar_labels_only(self):
        for label in SPEC["labels"]:
            self.assertEqual(WORLD["labels"].count(label),1)
            self.assertTrue(globe.is_ocean(label["lat"],label["lon"]))
        for station in SPEC["research"]:
            self.assertIn({k: station[k] for k in ("text","lat","lon")},WORLD["labels"])
            self.assertLessEqual(WORLD["bounds"]["latMin"],station["lat"])
        self.assertFalse(any(b["lat"] < -60 for b in WORLD["bases"]))
