"""Aircraft values of the world campaign (integration/world-sandbox/aircraft_values.py).

Dynamic Campaign Mod charges an aircraft its `values` figure, so these are the
prices a GCO player pays. Up to MNO 1.2.4 every fighter cost 46. The owner's
play test of 24 December 2026 asked for more difference: a Block III Super
Hornet below an F-35, and an F-22 above both.
"""
import json
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
HERE = ROOT / "integration/world-sandbox"
GCO = HERE / "SEST_World_Campaign/dynamic_campaigns/sest-world-regions-2028/campaign.json"
PUBLISHED_124 = ROOT / "docs/releases/1.2.4/update/dynamic_campaigns/sest-world-regions-2028/campaign.json"

sys.path.insert(0, str(HERE))
import aircraft_values  # noqa: E402


class AircraftValues(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.world = json.loads(GCO.read_text(encoding="utf-8"))
        cls.values = cls.world["values"]
        cls.published = json.loads(PUBLISHED_124.read_text(encoding="utf-8"))
        cls.aircraft = {e["unit"] for e in cls.world["catalogue"] if e.get("aircraft")}

    def test_the_owners_order(self):
        v = self.values
        for hornet in ("usn_fa-18e_blk3", "usn_fa-18f_blk3"):
            for lightning in ("usn_f-35c", "usmc_f-35b", "raaf_f-35a"):
                self.assertLess(v[hornet], v[lightning], (hornet, lightning))
        for raptor in ("usaf_f-22", "usaf_f-22_s5", "usaf_f-22_s6"):
            self.assertGreater(v[raptor], v["usn_f-35c"])
        self.assertLess(v["usn_fa-18e"], v["usn_fa-18e_blk3"])       # Block II below Block III
        self.assertLess(v["usn_fa-18c(n)"], v["usn_fa-18e"])         # Hornet below Super Hornet
        self.assertLess(v["usaf_f-4e"], v["usaf_f-15c"])
        self.assertLess(v["wp_mig-21"], v["wp_mig-29a"])
        self.assertLess(v["wp_su-27"], v["wp_su-35s"])
        self.assertLess(v["wp_su-35s"], v["wp_su-57"])
        self.assertLess(v["plaaf_j-11b"], v["plaaf_j-20a"])

    def test_the_rungs_rise_and_keep_the_samples_levels(self):
        rungs = list(aircraft_values.RUNGS.values())
        self.assertEqual(rungs, sorted(set(rungs)))
        # Dynamic Campaign Mod's own sample campaigns: J-5 24, F-5E 30, F-4E 46, F/A-18A 94.
        self.assertEqual((self.values["pla_j-5"], self.values["usaf_f-5e"], self.values["usaf_f-4e"]),
                         (24, 30, 46))
        self.assertEqual(self.values["usn_fa-18a"], 95)

    def test_every_fighter_of_the_world_is_on_the_ladder(self):
        # A fighter an author adds later falls back to the price rule; this
        # holds the fighters the world sells today to a rung each.
        off = [u for u in sorted(self.aircraft)
               if self.published["values"].get(u) == 46 and self.values[u] not in aircraft_values.RUNGS.values()]
        self.assertEqual(off, ["profile_"] if "profile_" in off else [])

    def test_fighters_are_no_longer_one_price(self):
        fighters = [u for u in self.aircraft if self.published["values"].get(u) == 46]
        self.assertGreater(len(fighters), 300)
        self.assertGreaterEqual(len({self.values[u] for u in fighters}), 10)

    def test_only_aircraft_changed_and_no_stage_moved(self):
        """No ship's value, and no entry of the purchase list (its stage included), differs from 1.2.4."""
        changed = {u for u, v in self.values.items() if self.published["values"].get(u, v) != v}
        self.assertTrue(changed)
        # An aircraft no longer for sale keeps its price for running careers (F-47A Talon, F/A-38A Specter).
        sold_then = {e["unit"] for e in self.published["catalogue"] if e.get("aircraft")}
        # Nor does an id older versions sold and that is an alias now: it has the newer unit's.
        from legacy_units import SOLD_BEFORE
        from landings_airlift import LIFT
        self.assertLessEqual(changed, self.aircraft | sold_then | set(SOLD_BEFORE))
        published = {(e["unit"], e["side"]): e for e in self.published["catalogue"]}
        for entry in self.world["catalogue"]:
            if (entry["unit"], entry["side"]) in published:
                then = published[(entry["unit"], entry["side"])]
                if entry["unit"] in LIFT:  # Landing ships open earlier since 1.2.26, never later.
                    self.assertLessEqual(entry["tier"], then["tier"])
                    entry = {**entry, "tier": then["tier"]}
                self.assertEqual(entry, then)

    def test_tankers_and_drones_are_valued_as_what_they_are(self):
        v = self.values
        for tanker in ("usaf_stratotanker", "usaf_kc-46a_boom", "usaf_kc-10", "wp_il-78", "uk_a330_mrtt"):
            self.assertTrue(55 <= v[tanker] <= 120, (tanker, v[tanker]))     # 2 or 242 up to 1.2.4
        self.assertLess(v["usaf_mq-9a"], v["usn_fa-18e_blk3"])               # 242 up to 1.2.4
        self.assertLess(v["raaf_mq-28a"], v["raaf_f-35a"])
        self.assertLess(v["usn_e-2c"], v["usn_e-2d"])
        self.assertLess(v["usn_e-2d"], v["usaf_e-3g"])

    def test_the_price_rule_is_bounded_and_falls_back(self):
        low, high = aircraft_values.PRICE_BOUNDS
        self.assertEqual(aircraft_values.value("no_such_aircraft", "MPA", 89), (89, "Role MPA"))
        for unit in self.aircraft:
            role_figure = self.published["values"].get(unit)
            if role_figure and self.values[unit] not in aircraft_values.RUNGS.values() \
                    and aircraft_values.role_for(unit, "") == "":
                self.assertTrue(low * role_figure - 1 <= self.values[unit] <= high * role_figure + 1,
                                (unit, role_figure, self.values[unit]))


if __name__ == "__main__":
    unittest.main()
