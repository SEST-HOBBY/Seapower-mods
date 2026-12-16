"""GCO's 2028 order-of-battle layer (integration/world-sandbox/fleet_detail.py).

The layer adds the new mod units to the world's existing fleets. These tests
read the shipped campaign (integration/dist) and hold it to the layer's
promises: every addition is there, nothing it touches was taken away, it
stays out of the Northern Flank box, Red gains at least as much as Blue,
and MQ-28 Ghost Bat (a required mod since 16 Dec 2026) is in the load order
that its squadrons need.
"""
import json
import re
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
HERE = ROOT / "integration/world-sandbox"
DIST = ROOT / "integration/dist/SEST_Integration/dynamic_campaigns/sest-world-regions-2028/campaign.json"
PACK = HERE / "SEST_World_Campaign/dynamic_campaigns/sest-world-regions-2028/campaign.json"
SPEC = re.compile(r"^(\S+)(?: x(\d+))?(?: named (.+))?$")

sys.path.insert(0, str(HERE))
import fleet_detail  # noqa: E402


def strength(world, names=None):
    out = {"blue": 0, "red": 0}
    for f in world["forces"]:
        if names is not None and f["name"] not in names:
            continue
        for spec in f["units"]:
            m = SPEC.match(spec)
            out[f["side"]] += world["values"][m[1]] * int(m[2] or 1)
    return out


class FleetDetail(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.world = json.loads(DIST.read_text(encoding="utf-8"))
        cls.forces = {f["name"]: f for f in cls.world["forces"]}
        cls.bases = {b["id"]: b for b in cls.world["bases"]}

    def test_dist_is_the_pack(self):
        self.assertEqual(DIST.read_bytes(), PACK.read_bytes())

    def test_new_forces_shipped(self):
        patrols = {p["force"]: p["points"] for p in self.world["patrols"]}
        for spec in fleet_detail.NEW_FORCES:
            with self.subTest(force=spec["name"]):
                f = self.forces.get(spec["name"])
                self.assertIsNotNone(f)
                self.assertEqual(f["base"], spec["base"])
                self.assertEqual(f["type"], spec["type"])
                self.assertEqual(f["units"], spec["units"])
                self.assertEqual(f["side"], self.bases[spec["base"]]["side"])
                kind = self.bases[spec["base"]]["kind"]
                self.assertIn(kind, ("AirBase",) if spec["type"] == "Air" else ("NavalBase", "Port"))
                if spec.get("patrol"):
                    self.assertEqual(patrols.get(spec["name"]), spec["patrol"])

    def test_additions_shipped_at_the_end(self):
        for name, specs in fleet_detail.ADD_TO.items():
            with self.subTest(force=name):
                units = self.forces[name]["units"]
                self.assertEqual(units[-len(specs):], specs)

    def test_named_ships_fit(self):
        names = []
        for spec in [s for f in fleet_detail.NEW_FORCES for s in f["units"]] + \
                [s for specs in fleet_detail.ADD_TO.values() for s in specs]:
            m = SPEC.match(spec)
            if m[3]:
                listed = m[3].split("; ")
                self.assertLessEqual(len(listed), int(m[2] or 1), spec)
                names += listed
        self.assertEqual(len(names), len(set(names)), "a hull is named twice")
        everywhere = [n for f in self.world["forces"] for s in f["units"]
                      for n in ((SPEC.match(s)[3] or "").split("; ")) if n]
        for n in names:
            with self.subTest(hull=n):
                self.assertEqual(everywhere.count(n), 1, "named twice in the world")

    def test_outside_northern_flank(self):
        for spec in fleet_detail.NEW_FORCES:
            b = self.bases[spec["base"]]
            self.assertFalse(fleet_detail._in_box(b["lat"], b["lon"]), spec["name"])
            if "at" in spec:
                self.assertFalse(fleet_detail._in_box(*spec["at"]), spec["name"])

    def test_red_gains_at_least_as_much(self):
        new = {f["name"] for f in fleet_detail.NEW_FORCES}
        gained = strength(self.world, new)
        for name, specs in fleet_detail.ADD_TO.items():
            side = self.forces[name]["side"]
            for spec in specs:
                m = SPEC.match(spec)
                gained[side] += self.world["values"][m[1]] * int(m[2] or 1)
        self.assertGreaterEqual(gained["red"], gained["blue"], gained)
        total = strength(self.world)
        before = {s: total[s] - gained[s] for s in total}
        self.assertLess(total["blue"] / total["red"], before["blue"] / before["red"])

    def test_ghost_bat_is_required(self):
        tokens = (ROOT / "data/load-order.tokens.txt").read_text(encoding="utf-8").split()
        self.assertIn("3855033344", tokens)
        catalog = json.loads((ROOT / "data/mod-catalog.json").read_text(encoding="utf-8"))
        self.assertIn("3855033344", {m.get("workshop_id") for m in catalog["mods"]})
        buy = {(r["unit"], r["side"]) for r in self.world["catalogue"]}
        self.assertIn(("raaf_mq-28a", "blue"), buy)
        self.assertIn(("usn_mq-28n", "blue"), buy)
        placed = {SPEC.match(s)[1] for f in self.world["forces"] for s in f["units"]}
        self.assertTrue({"raaf_mq-28a", "usn_mq-28n"} <= placed)

    def test_apply_refuses_a_missing_force(self):
        saved = dict(fleet_detail.ADD_TO)
        try:
            fleet_detail.ADD_TO["No such force"] = ["usn_ssn_virginia_block4"]
            with self.assertRaises(ValueError):
                fleet_detail.apply({"bases": [], "forces": [], "patrols": [], "catalogue": [],
                                    "values": {}})
        finally:
            fleet_detail.ADD_TO.clear()
            fleet_detail.ADD_TO.update(saved)


if __name__ == "__main__":
    unittest.main()
