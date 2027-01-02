"""MNO's land units at GCO's bases and in its ground battles (2 January 2027)."""
import json
import re
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
for folder in ("integration/world-sandbox", "integration/land-warfare", "integration/ground-war/data", "tools"):
    sys.path.insert(0, str(ROOT / folder))
import coastal_batteries as batteries  # noqa: E402
import land_warfare as land  # noqa: E402

CAMPAIGN = json.loads(land.CAMPAIGN.read_text(encoding="utf-8"))
BATTALIONS = json.loads((ROOT / "integration/ground-war/data/battalions.json").read_text(encoding="utf-8"))
GAME, MODS = land.seapower(), land.standard_mods() | {"game", "MNO"}
# The least distance at which a rocket launcher fires, in nautical miles, that still
# leaves it something to do in a battle for a place.
NEAR = 2.0


class LandUnits(unittest.TestCase):
    def info(self, unit):
        info = GAME.unit_info(unit)
        self.assertIsNotNone(info, unit)
        self.assertIn(land.provider_id(info), MODS, unit)
        return info

    def test_every_unit_at_a_base_is_in_the_standard_list(self):
        # One unknown id and Dynamic Campaign Mod refuses the whole campaign.
        for section in land.SECTIONS:
            for nation, units in CAMPAIGN["ground"][section].items():
                for unit in units:
                    self.info(unit.split(" ")[0])

    def test_every_battery_for_sale_works_by_itself(self):
        for nation, offers in batteries.OFFERS.items():
            for unit, name, _ in offers:
                info = self.info(unit)
                self.assertTrue(not info["guidance"] or info["guidance"] & set(info["radars"]),
                                f"{nation}: {name} needs a radar that is not sold with it")

    def test_a_base_has_a_gun_or_battery_first(self):
        # Garrisons are filled from the front of the list, one for each quarter of a base's supplies.
        for nation, units in CAMPAIGN["ground"]["garrisons"].items():
            self.assertEqual(batteries.dcm_kind(units[0].split(" ")[0]), "coastal", nation)

    def test_battalion_artillery_can_fire_in_the_battle(self):
        for nation, kinds in BATTALIONS["nations"].items():
            for kind, battalion in kinds.items():
                for category, round_ in self.info(battalion["support"]["unit"])["weapons"]:
                    if category != "Missile":
                        continue
                    files = sorted(ROOT.glob(f"mods-source/*/ammunition/{round_}.ini"))
                    least = [float(m) for f in files for m in re.findall(
                        r"^MinLaunchRange\s*=\s*([\d.]+)", f.read_text(encoding="utf-8-sig", errors="replace"), re.M)]
                    self.assertLessEqual(min(least, default=0), NEAR, f"{nation} {kind}: {round_}")

    def test_the_audit_counts_battalions_and_scenarios(self):
        import audit_unit_use
        _, rows = audit_unit_use.audit()
        used = {r["unit"]: r for r in rows}
        self.assertTrue(used["jp_type10_705"]["gco_placed"])
        self.assertTrue(used["skr_k136_705"]["gco_placed"])
        self.assertTrue(used["wp_sejjil_tel"]["tf_placed"])


if __name__ == "__main__":
    unittest.main()
