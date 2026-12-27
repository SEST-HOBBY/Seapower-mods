"""GCO's own-flag aircraft (integration/world-sandbox/own_aircraft.py) and the
air base starts that need them.

An air base start's first order covers a lane, and Dynamic Campaign Mod counts
only fixed-wing aircraft with the MPA or ASW role for it: a nation whose
catalogue has none begins without an order.
"""
import json
import re
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
HERE = ROOT / "integration/world-sandbox"
PACK = HERE / "SEST_World_Campaign"
sys.path[:0] = [str(HERE), str(ROOT / "integration/campaign")]
import build_dynamic_campaign as b  # noqa: E402
import own_aircraft  # noqa: E402

# No Iranian patrol aircraft in the collection's catalogue yet (found 27 Dec 2026).
KNOWN_WITHOUT = {"gco_ir_bandar_abbas"}


def patrols(uid):
    return b.bp.unit_type(uid) != "Helicopter" and bool({"MPA", "ASW"} & set(re.split(
        r"\s*,\s*", (re.search(r"^\s*Role\s*=\s*([^\n/]+)", b.text_of(uid), re.M) or ["", ""])[1].strip())))


class OwnAircraftTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.world = json.loads((PACK / "dynamic_campaigns/sest-world-regions-2028/campaign.json")
                               .read_text(encoding="utf-8"))

    def test_every_air_start_can_do_its_first_order(self):
        without = set()
        for s in self.world["careerStarts"]["starts"]:
            if s["kind"] == "air" and not any(
                    r.get("aircraft") and r["nation"] in s["nations"] and patrols(r["unit"])
                    for r in self.world["catalogue"]):
                without.add(s["id"])
        self.assertEqual(without, KNOWN_WITHOUT)

    def test_each_is_an_alias_sold_to_its_nation_at_its_base_unit_s_price(self):
        for uid, a in own_aircraft.OWN.items():
            self.assertEqual((PACK / f"aircraft/{uid}.ini").read_text(encoding="utf-8"),
                             f"#!alias aircraft/{a['base']}.ini\n")
            rows = [r for r in self.world["catalogue"] if r["unit"] == uid]
            self.assertEqual([r["nation"] for r in rows], [a["nation"]])
            self.assertEqual(self.world["values"][uid], self.world["values"][a["base"]])
            self.assertIn(f"[{uid}]", (PACK / "language_en/aircraft_names.ini").read_text(encoding="utf-8"))

    def test_nordholz(self):
        units = [u for f in self.world["forces"] if f["base"] == "ops_deu_nordholz" for u in f["units"]]
        self.assertEqual(units, ["ger_p-8a x6", "de_nh90 x4"])


if __name__ == "__main__":
    unittest.main()
