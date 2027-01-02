"""The trade routes, airways, merchants and fishing boats sea_traffic.py adds to GCO."""
import json
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
for folder in ("integration/world-sandbox", "integration/campaign"):
    sys.path.insert(0, str(ROOT / folder))
import build_pack as bp  # noqa: E402
import sea_traffic as layer  # noqa: E402

WORLD = ROOT / ("integration/world-sandbox/SEST_World_Campaign/dynamic_campaigns/"
                "sest-world-regions-2028/campaign.json")


class SeaTraffic(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.world = json.loads(WORLD.read_text(encoding="utf-8"))
        cls.traffic = cls.world["traffic"]

    def test_world_holds_the_layer(self):
        self.assertEqual(layer.apply(layer.take_out(self.world)), self.world)
        names = [w["name"] for key in ("lanes", "airways") for w in self.traffic[key]]
        self.assertEqual(len(names), len(set(names)))

    def test_lanes_stay_on_water(self):
        import build_dynamic_campaign as b
        if b.globe is None:
            self.skipTest("global_land_mask not installed")
        for name, _weight, points in layer.LANES:
            for a, c in zip(points, points[1:]):
                self.assertTrue(all(b.segment_wet(a, c, step_nm=s) for s in (0.2, 0.3, 0.5, 1, 2, 3)), f"{name}: {a} to {c}")

    def test_points_are_on_the_map_and_never_jump(self):
        box = self.world["bounds"]
        for name, _weight, points, *_ in layer.LANES + layer.AIRWAYS:
            for lat, lon in points:
                self.assertTrue(box["latMin"] <= lat <= box["latMax"] and box["lonMin"] <= lon <= box["lonMax"], name)
            for a, c in zip(points, points[1:]):
                self.assertLess(abs(a[1] - c[1]), 180, name)

    def test_units_exist(self):
        boats = [u for boats in layer.FISHING.values() for u in boats]
        for uid in layer.MERCHANTS + boats:
            self.assertIsNotNone(bp.unit_file(uid)[1], uid)
        for _name, _weight, _points, airliners in layer.AIRWAYS:
            for uid in airliners:
                self.assertIn("Squadron1", bp.squadrons(uid), uid)

    def test_fishing_nations_have_a_base(self):
        """A list is used by the nation of the nearest base, so any other is never read."""
        self.assertLessEqual(set(layer.FISHING), {b["nation"] for b in self.world["bases"]})


if __name__ == "__main__":
    unittest.main()
