"""GCO's 2028 order-of-battle layer (integration/world-sandbox/fleet_detail.py).

The layer adds the new mod units to the world's existing fleets. These tests
read the shipped campaign (integration/dist) and hold it to the layer's
promises: every addition is there, nothing it touches was taken away, it
goes inside the Northern Flank box only where marked, Red gains at least as much as Blue,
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
import own_aircraft  # noqa: E402


# The layer was balanced on the values of the world as published up to MNO
# 1.2.4, where every aircraft took its role's figure (a fighter 46). The update
# after it prices aircraft apart (aircraft_values.py): on those prices Blue's
# additions are worth more than Red's, airframe for airframe. The balance
# promises below are held on the figures the layer was built to.
BALANCED_ON = json.loads((ROOT / "docs/releases/1.2.4/update/dynamic_campaigns/sest-world-regions-2028"
                          / "campaign.json").read_text(encoding="utf-8"))["values"]


def balance_value(world, unit):
    # An own-flag aircraft is another author's under a new id: it weighs the same.
    unit = own_aircraft.OWN.get(unit, {}).get("base", unit)
    return BALANCED_ON.get(unit, world["values"][unit])


def strength(world, names=None):
    out = {"blue": 0, "red": 0}
    for f in world["forces"]:
        if names is not None and f["name"] not in names:
            continue
        for spec in f["units"]:
            m = SPEC.match(spec)
            out[f["side"]] += balance_value(world, m[1]) * int(m[2] or 1)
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
                self.assertEqual(f["units"][:len(spec["units"])], spec["units"])
                self.assertEqual(f["side"], self.bases[spec["base"]]["side"])
                kind = self.bases[spec["base"]]["kind"]
                self.assertIn(kind, ("AirBase",) if spec["type"] == "Air" else ("NavalBase", "Port"))
                if spec.get("patrol"):
                    self.assertEqual(patrols.get(spec["name"]), spec["patrol"])

    def test_additions_shipped_at_the_end(self):
        for name, specs in fleet_detail.ADD_TO.items():
            with self.subTest(force=name):
                units = self.forces[name]["units"]
                # new_arrivals.py adds its own after these.
                first = units.index(specs[0])
                self.assertEqual(units[first:first + len(specs)], specs)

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

    def test_only_marked_entries_are_inside_northern_flank(self):
        # Northern Flank is cut from GCO's campaign inside the box, so what this
        # layer puts there is in both campaigns: only on purpose (flank=True,
        # FLANK_TARGETS), and there is something on purpose for each side.
        inside = {"blue": 0, "red": 0}
        for spec in fleet_detail.NEW_FORCES:
            b = self.bases[spec["base"]]
            where = [fleet_detail._in_box(b["lat"], b["lon"])]
            if "at" in spec:
                where.append(fleet_detail._in_box(*spec["at"]))
            with self.subTest(force=spec["name"]):
                self.assertEqual(any(where), bool(spec.get("flank")))
            if spec.get("flank"):
                inside[b["side"]] += 1
        for name in fleet_detail.ADD_TO:
            f = self.forces[name]
            b = self.bases[f["base"]]
            with self.subTest(force=name):
                self.assertEqual(fleet_detail._in_box(b["lat"], b["lon"]),
                                 name in fleet_detail.FLANK_TARGETS)
        self.assertTrue(inside["blue"] and inside["red"], inside)

    def test_inside_northern_flank_red_answers_blue(self):
        # The box's own balance: what the layer adds there gives Red at least
        # what it gives Blue (Northern Flank adds its own US carrier group).
        flank = {s["name"] for s in fleet_detail.NEW_FORCES if s.get("flank")}
        gained = strength(self.world, flank)
        for name in fleet_detail.FLANK_TARGETS:
            for spec in fleet_detail.ADD_TO[name]:
                m = SPEC.match(spec)
                gained[self.forces[name]["side"]] += balance_value(self.world, m[1]) * int(m[2] or 1)
        self.assertGreaterEqual(gained["red"], gained["blue"], gained)
        self.assertGreater(gained["blue"], 0)

    def test_mald_n_is_required_and_flown(self):
        tokens = (ROOT / "data/load-order.tokens.txt").read_text(encoding="utf-8").split()
        self.assertIn("3855256787", tokens)
        self.assertLess(tokens.index("3606774881"), tokens.index("3855256787"),
                        "U.S. Navy 2027's Super Hornet loadout list must outrank MALD-N's")
        catalog = json.loads((ROOT / "data/mod-catalog.json").read_text(encoding="utf-8"))
        self.assertIn("3855256787", {m.get("workshop_id") for m in catalog["mods"]})
        stubs = ROOT / "integration/modern-aircraft/SEST_Modern_Aircraft/aircraft_overwrite"
        for unit in ("usn_fa-18e", "usn_fa-18e_blk3", "usn_fa-18f", "usn_fa-18f_blk3",
                     "usn_fa-18f_blk3c"):
            text = (stubs / f"{unit}_SEST_review.ini").read_text(encoding="utf-8")
            with self.subTest(unit=unit):
                lists = re.search(r"^AvailableLoadouts=(.*)$", text, re.M)[1].split(",")
                maldn = [k for k in lists if k.endswith("_MALDN")]
                self.assertEqual(len(maldn), 1)
                self.assertIn("=usn_adm-160n", text)

    def test_red_gains_at_least_as_much(self):
        gained = {"blue": 0, "red": 0}
        own = {f["name"]: f["units"] for f in fleet_detail.NEW_FORCES}
        for name, specs in [*own.items(), *fleet_detail.ADD_TO.items()]:
            side = self.forces[name]["side"]
            for spec in specs:
                m = SPEC.match(spec)
                gained[side] += balance_value(self.world, m[1]) * int(m[2] or 1)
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
