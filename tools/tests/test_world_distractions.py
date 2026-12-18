"""GCO's enemy feints and demonstrations and its cable-tap order (16 Dec 2026).

world_distractions.py and world_cable_taps.py hold DCM's own load and
runtime rules; this holds the shipped campaign to them, and the rules to the
cases DCM refuses. WorldCableTapTests.cs runs the same campaign through DCM's
own loader and the runtime's postfix.
"""
import copy
import json
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
HERE = ROOT / "integration/world-sandbox"
FOLDER = HERE / "SEST_World_Campaign/dynamic_campaigns/sest-world-regions-2028"
DIST = ROOT / "integration/dist/SEST_Integration/dynamic_campaigns/sest-world-regions-2028"
sys.path.insert(0, str(HERE))
import world_cable_taps as taps  # noqa: E402
import world_distractions as wd  # noqa: E402


class WorldDistractionsTest(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.campaign = json.loads((FOLDER / "campaign.json").read_text(encoding="utf-8"))
        cls.sidecar = json.loads((FOLDER / taps.FILE_NAME).read_text(encoding="utf-8"))

    def test_the_shipped_campaign_carries_the_list_and_passes_every_rule(self):
        self.assertEqual(self.campaign["enemyDistractions"], wd.entries())
        self.assertEqual(wd.check(self.campaign), [])
        for side in ("blue", "red"):
            for kind in wd.KINDS:
                with self.subTest(side=side, kind=kind):
                    self.assertTrue(any(e["side"] == side and e["kind"] == kind for e in wd.entries()))

    def test_entries_carry_dcm_fields_only(self):
        allowed = {"side", "kind", "name", "target", "point", "from"}
        for e in wd.entries():
            with self.subTest(name=e["name"]):
                self.assertLessEqual(set(e), allowed)
                self.assertEqual("target" in e, e["kind"] == "feint")
                self.assertEqual("point" in e, e["kind"] == "demonstration")

    def broken(self, **change):
        rows = copy.deepcopy(wd.DISTRACTIONS)
        rows[0] = dict(rows[0], **change)
        return wd.check(self.campaign, rows)

    def test_refusals(self):
        demo = next(i for i, e in enumerate(wd.DISTRACTIONS) if e["kind"] == "demonstration" and e["nation"] == "China")
        cases = {
            "own base": dict(target="chn_zhejiang_ningbo_naval_base"),
            "no base": dict(target="nowhere"),
            "air base as port": {"from": ["home_chn_longtian"]},
            "unknown side": dict(side="green"),
            "unknown kind": dict(kind="landing"),
            "homeland": dict(homeland=True),
            "nation not of side": dict(nation="US"),
        }
        for why, change in cases.items():
            with self.subTest(why=why):
                self.assertTrue(self.broken(**change), why)
        rows = copy.deepcopy(wd.DISTRACTIONS)
        for point, why in (([32.0, 110.0], "on land"), ([10.0, 160.0], "beyond 200 NM of a base and China's home waters"),
                           ([0.0, 300.0], "outside the bounds")):
            rows[demo] = dict(wd.DISTRACTIONS[demo], point=point)
            with self.subTest(why=why):
                self.assertTrue(wd.check(self.campaign, rows), why)

    def test_the_cable_tap_sidecar_matches_the_builder_and_the_campaign(self):
        self.assertEqual(self.sidecar, taps.document(self.campaign))
        self.assertEqual(self.sidecar["campaign"], self.campaign["id"])
        self.assertEqual(self.campaign["cableTap"], taps.TAPS[taps.DEFAULT_SIDE])
        self.assertEqual(sorted(self.sidecar["taps"]), sorted(s["id"] for s in self.campaign["sides"]))
        self.assertEqual(taps.check(self.campaign), [])

    def test_a_cable_is_always_the_enemys(self):
        swapped = {"blue": taps.TAPS["red"], "red": taps.TAPS["blue"]}
        self.assertTrue(any("nearer the player's own" in e for e in taps.check(self.campaign, swapped)))
        self.assertTrue(taps.check(self.campaign, {"blue": taps.TAPS["blue"]}))  # no cable for a red player
        on_land = dict(taps.TAPS["blue"], lat=19.2, lon=109.7)  # Hainan
        self.assertTrue(taps.check(self.campaign, dict(taps.TAPS, blue=on_land)))

    def test_the_dist_copy_is_the_built_one(self):
        for name in ("campaign.json", taps.FILE_NAME):
            with self.subTest(file=name):
                self.assertEqual((DIST / name).read_bytes(), (FOLDER / name).read_bytes())


if __name__ == "__main__":
    unittest.main()
