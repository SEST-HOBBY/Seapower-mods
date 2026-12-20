"""tools/check_campaign_helicopters.py: the release gate for helicopters in
Dynamic Campaign Mod Air forces (P0 battle_1506, 19 Dec 2026)."""
import importlib.util
import json
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SPEC = importlib.util.spec_from_file_location("check_campaign_helicopters",
                                              ROOT / "tools/check_campaign_helicopters.py")
gate = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(gate)


class RepositoryCampaigns(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.helicopters = gate.helicopter_ids(ROOT)

    def test_known_helicopters_include_the_crash_unit_and_aliases(self):
        for uid in ("usn_hh-60h", "usn_mh-60r", "dk_mh-60r", "wp_mi-8tv", "fr_as_332m"):
            self.assertIn(uid, self.helicopters)
        for uid in ("usn_mv-22b", "usn_fa-18f", "usn_e-2d"):
            self.assertNotIn(uid, self.helicopters)

    def test_no_mno_campaign_places_a_helicopter_in_an_air_force(self):
        files = gate.campaigns(ROOT, gate.MNO_CAMPAIGNS)
        self.assertGreaterEqual(len(files), 11)
        for c in files:
            with self.subTest(campaign=str(c.relative_to(ROOT))):
                self.assertEqual(gate.findings(c, self.helicopters), [])
        self.assertEqual(gate.main([]), 0)

    def test_ships_and_catalogue_keep_their_helicopters(self):
        world = ROOT / "integration/world-sandbox/SEST_World_Campaign/dynamic_campaigns/sest-world-regions-2028/campaign.json"
        data = json.loads(world.read_text(encoding="utf-8"))
        bought = {e["unit"].lower() for e in data["catalogue"]}
        self.assertTrue({"usn_hh-60h", "usn_mh-60r"} <= bought)
        self.assertIn("usn_hh-60h", data["values"])


class Fixture(unittest.TestCase):
    def campaign(self, forces):
        d = tempfile.TemporaryDirectory()
        self.addCleanup(d.cleanup)
        p = Path(d.name) / "campaign.json"
        p.write_text(json.dumps({"forces": forces}, indent=2) + "\n", encoding="utf-8")
        return p

    def test_helicopter_in_air_force_fails_with_its_line(self):
        p = self.campaign([
            {"name": "Fighters", "side": "blue", "base": "b", "type": "Air", "units": ["usn_fa-18f x4"]},
            {"name": "Camp Lemonnier HH-60H", "side": "blue", "base": "hoa", "type": "Air",
             "units": ["usn_hh-60h x2"]}])
        hits = gate.findings(p, {"usn_hh-60h"})
        self.assertEqual([(h[1], h[2], h[3]) for h in hits], [("Camp Lemonnier HH-60H", "hoa", "usn_hh-60h x2")])
        self.assertEqual(p.read_text().splitlines()[hits[0][0] - 1].strip(), '"usn_hh-60h x2"')
        self.assertEqual(gate.main([str(p)]), 1)

    def test_case_and_mixed_wing(self):
        p = self.campaign([{"name": "Pskov", "base": "p", "type": "Air",
                            "units": ["wp_il-76md x2", "WP_MI-8TV x4"]}])
        self.assertEqual(len(gate.findings(p, {"wp_mi-8tv"})), 1)

    def test_surface_force_is_not_an_air_wing(self):
        p = self.campaign([{"name": "Group", "base": "n", "type": "Surface", "units": ["usn_ddg_arleigh_burke"]}])
        self.assertEqual(gate.findings(p, {"usn_ddg_arleigh_burke"}), [])

    def test_alias_follows_to_helicopter(self):
        with tempfile.TemporaryDirectory() as d:
            root = Path(d)
            (root / "mods-source/1/aircraft").mkdir(parents=True)
            (root / "mods-source/1/aircraft/heli.ini").write_text("[General]\nUnitType=Helicopter\n")
            (root / "mods-source/1/aircraft/heli_alias.ini").write_text("#!alias aircraft/heli.ini\n")
            (root / "mods-source/1/aircraft/jet.ini").write_text("[General]\nUnitType=Aircraft\nMachLimit=1.6\n")
            (root / "mods-source/1/aircraft/heli_squadrons.ini").write_text("[Squadron1]\n")
            self.assertEqual(gate.helicopter_ids(root), {"heli", "heli_alias"})


if __name__ == "__main__":
    unittest.main()
