"""Ship groups of borrowed hulls carry their own navy's nation (force_nations.py)."""
import json
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "integration" / "world-sandbox"))
import force_nations  # noqa: E402

GCO = ROOT / ("integration/world-sandbox/SEST_World_Campaign/dynamic_campaigns/"
              "sest-world-regions-2028/campaign.json")


class ForceNations(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.gco = json.loads(GCO.read_text(encoding="utf-8"))
        cls.bases = {b["id"]: b for b in cls.gco["bases"]}
        cls.surface = {f["name"]: f for f in cls.gco["forces"] if f["type"] == "Surface"}

    def test_reported_groups(self):
        for name, nation in {
            "Casablanca Naval Base harbour": "Morocco",
            "Haifa Naval Base submarines": "Israel",
            "Haakonsvern Naval Base (Bergen) submarines": "Norway",
            "Bandar Abbas Naval Base submarines": "Iran",
            "Visakhapatnam (Eastern Naval Command) submarines": "India",
        }.items():
            self.assertEqual(self.surface[name].get("nation"), nation, name)

    def test_no_group_is_left_with_the_donor_of_its_hulls(self):
        left = {f["name"] for f in self.surface.values()
                if not f.get("nation")
                and force_nations.foreign(f, self.bases[f["base"]]["nation"])}
        self.assertEqual(left, force_nations.VISITORS)

    def test_a_given_nation_is_the_bases_and_of_its_side(self):
        # The nation choice moves a force with its base's nation (WorldSidesRules.Apply),
        # and DCM refuses a campaign whose force has a nation its side does not list.
        sides = {s["id"]: s["nations"] for s in self.gco["sides"]}
        for f in self.surface.values():
            if f.get("nation"):
                self.assertEqual(f["nation"], self.bases[f["base"]]["nation"], f["name"])
                self.assertIn(f["nation"], sides[f["side"]], f["name"])

    def test_russian_groups_keep_their_own_ships_names(self):
        for f in self.surface.values():
            if self.bases[f["base"]]["nation"] == "Russia":
                self.assertNotIn("nation", f, f["name"])


if __name__ == "__main__":
    unittest.main()
