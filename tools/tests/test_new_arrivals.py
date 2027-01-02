"""GCO's layer of January 2027 (integration/world-sandbox/new_arrivals.py), read
from the shipped campaign: everything is there, each hull is in one place and in
service, Red gains at least as much as Blue, and the civil traffic resolves."""
import json
import re
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ROOT / "integration/world-sandbox"), str(ROOT / "integration/campaign")]
import build_pack as bp  # noqa: E402
import hull_name_match  # noqa: E402
import new_arrivals as layer  # noqa: E402

DIST = ROOT / "integration/dist/SEST_Integration/dynamic_campaigns/sest-world-regions-2028/campaign.json"
SPEC = re.compile(r"^(\S+)(?: x(\d+))?(?: named (.+))?$")
SPECS = [s for f in layer.NEW_FORCES + layer.AFTER_LAND for s in f["units"]] + \
        [s for specs in layer.ADD_TO.values() for s in specs] + \
        [s for swaps in layer.SWAPS.values() for s in swaps.values()]


class NewArrivals(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.world = json.loads(DIST.read_text(encoding="utf-8"))
        cls.forces = {f["name"]: f for f in cls.world["forces"]}

    def test_everything_shipped(self):
        for spec in layer.NEW_FORCES + layer.AFTER_LAND:
            f = self.forces[spec["name"]]
            for key in ("base", "type", "units", "at", "cargo"):
                self.assertEqual(f.get(key), spec.get(key), (spec["name"], key))
        for name, specs in layer.ADD_TO.items():
            self.assertEqual(self.forces[name]["units"][-len(specs):], specs)
        for name, swaps in layer.SWAPS.items():
            for old, new in swaps.items():
                self.assertNotIn(old, self.forces[name]["units"])
                self.assertIn(new, self.forces[name]["units"])

    def test_named_hulls_are_real_in_service_and_placed_once(self):
        placed = [n for f in self.world["forces"] for s in f["units"]
                  for n in (SPEC.match(s)[3] or "").split("; ") if n]
        for spec in SPECS:
            uid, count, names = SPEC.match(spec).groups()
            if not names:
                continue
            listed = {v[1]: v for v in hull_name_match.variants(uid)[0]}
            self.assertEqual(len(names.split("; ")), int(count or 1), spec)
            for name in names.split("; "):
                with self.subTest(hull=name):
                    self.assertIn(name, listed)
                    first, last = (int(y or 0) for y in listed[name][4:6])
                    self.assertTrue(first <= 2028 and (not last or last >= 2028), (first, last))
                    self.assertEqual(placed.count(name), 1)

    def test_red_gains_at_least_as_much_as_blue(self):
        value = self.world["values"]

        def worth(specs):
            return sum(value[m[1]] * int(m[2] or 1) for m in map(SPEC.match, specs))
        gain = {"blue": 0, "red": 0}
        for spec in layer.NEW_FORCES + layer.AFTER_LAND:
            gain[self.forces[spec["name"]]["side"]] += worth(spec["units"])
        for name, specs in layer.ADD_TO.items():
            gain[self.forces[name]["side"]] += worth(specs)
        for name, swaps in layer.SWAPS.items():
            gain[self.forces[name]["side"]] += worth(swaps.values()) - worth(swaps)
        # The same day's additions that stand in their own layers' tables.
        gain["red"] += worth(["wp_ssgn_belgorod", "san_drakensberg", "san_ipv_warrior x2"])
        self.assertGreaterEqual(gain["red"], gain["blue"], gain)

    def test_civil_traffic_resolves(self):
        t = self.world["traffic"]
        self.assertEqual(list(t["fishing"])[-1], "default")
        boats = [u for lst in t["fishing"].values() for u in lst]
        for uid in t["merchants"] + t["marineLife"] + boats:
            self.assertIsNotNone(bp.unit_file(uid)[1], uid)
        for w in t["airways"]:
            self.assertLessEqual(set(w["airliners"]), set(t["airliners"]))
            for a in w["airliners"]:
                uid, squadron = a.split("/")
                self.assertIn(squadron, bp.squadrons(uid), a)


if __name__ == "__main__":
    unittest.main()
