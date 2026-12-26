import json
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "integration/world-sandbox"))
import coastal_batteries as cb  # noqa: E402

GCO = ROOT / "integration/world-sandbox/SEST_World_Campaign/dynamic_campaigns/sest-world-regions-2028/campaign.json"


class CoastalBatteries(unittest.TestCase):
    def test_dynamic_campaign_mod_reads_every_offer_as_its_tier(self):
        self.assertEqual(cb.problems(), [])

    def test_the_authors_own_ids_need_the_alias(self):
        for theirs in ("usa_typhon_battery", "usa_dark_eagle_battery", "pla_yj-12_tel", "wp_k300p_tel"):
            self.assertEqual(cb.dcm_kind(theirs), "aa", theirs)

    def test_the_campaign_sells_them(self):
        world = json.loads(GCO.read_text(encoding="utf-8"))
        self.assertEqual({n: [(o["unit"], o["name"], o["tier"]) for o in offers]
                          for n, offers in world["ground"]["defences"].items()}, cb.OFFERS)

    def test_every_offer_has_a_unit_file(self):
        for offers in cb.OFFERS.values():
            for unit, _, _ in offers:
                found = list(ROOT.glob(f"mods-source/*/land_units/{unit}.ini")) + \
                    list(ROOT.glob(f"mods-source/_vanilla/*/land_units/{unit}.ini")) + \
                    list(cb.PACK.glob(f"land_units/{unit}.ini"))
                self.assertTrue(found, unit)

    def test_the_committed_alias_files_are_the_built_ones(self):
        with tempfile.TemporaryDirectory() as folder:
            cb.write(Path(folder))
            for made in Path(folder).rglob("*.ini"):
                self.assertEqual(made.read_bytes(), (cb.PACK / made.relative_to(folder)).read_bytes(), made.name)


if __name__ == "__main__":
    unittest.main()
