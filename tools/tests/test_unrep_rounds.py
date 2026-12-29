"""Which [CT] UNREP pool a mod's round comes from (common/unrep_rounds.py).

Read on the pack as shipped, the way the game merges it: every mod round a
ship carries has a pool one of the supply ships holds, and a ballistic
missile has one none of them does.
"""
import importlib.util
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "integration"))

from common import unrep_rounds as ur  # noqa: E402
from common.unrep_fittings import POOLS  # noqa: E402

_spec = importlib.util.spec_from_file_location("mno_unit_rules_rounds", ROOT / "integration/unit-rules/unit_rules.py")
U = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(U)
DIST = ROOT / "integration/dist/SEST_Integration"


class RoundPools(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.shipped = U.Layers(tops=[DIST])
        cls.bare = U.Layers()
        game = U.MODS / U.VANILLA / "original/ammunition"
        cls.game = {f"ammunition/{f.name}".lower() for f in game.glob("*.ini")}
        cls.carried = [r for r in sorted(ur.ship_rounds(cls.shipped))
                       if f"ammunition/{r}.ini" not in cls.game and cls.shipped.whole(f"ammunition/{r}.ini")]

    def pool(self, rid, layers=None):
        return ur.field((layers or self.shipped).merged(f"ammunition/{rid}.ini"), "General", "UNREPAmmoPool")

    def test_every_mod_round_a_ship_carries_has_a_pool(self):
        self.assertGreater(len(self.carried), 450)
        none = {r for r in self.carried if not self.pool(r)}
        self.assertLessEqual(none, ur.LEFT_ALONE)

    def test_a_pool_is_one_unrep_has_or_the_one_no_ship_carries(self):
        for r in self.carried:
            if r not in ur.LEFT_ALONE:
                self.assertIn(self.pool(r), (*POOLS, ur.NO_POOL), r)

    def test_known_rounds(self):
        for rid, pool in {"usn_rim-174b": ur.AREA, "usn_rim-162b": ur.POINT, "usn_rim-116c": ur.POINT,
                          "fr_aster_15": ur.AREA, "fr_canto": ur.DECOY, "plan_yu-7c_ship": ur.LWT,
                          "plan_yu-6": ur.HWT, "usn_mk48_7": ur.HWT, "fr_cal_20mm": ur.CIWS,
                          "leo_cal_127mm_vulcano": ur.GUN, "usn_rgm-109e": ur.LAND, "usn_rgm-109j": ur.HEAVY,
                          "knm_nsm_1a": ur.ASHM, "usn_rgm-84l": ur.ASHM, "usn_rum-139c": ur.ASW}.items():
            self.assertEqual(self.pool(rid), pool, rid)

    def test_no_ballistic_missile_is_handed_over(self):
        for rid in ur.STRATEGIC:
            self.assertEqual(self.pool(rid), ur.NO_POOL, rid)
        self.assertNotIn(ur.NO_POOL, POOLS)

    def test_ballistic_missile_launchers_do_not_reload_at_sea(self):
        rule = next(r for r in U.load_rules() if r["id"] == "reload-at-sea")
        for rel, (sections, _what) in ur.NO_RELOAD.items():
            view = self.shipped.merged(rel)
            for sec in sections:
                self.assertEqual(ur.field(view, sec, "ReloadableWithoutMagazine").lower(), "false", rel)
                # MNO Runtime applies the same rule as the unit loads.
                self.assertFalse(U.evaluate(rule, {sec: view[sec]}), rel)

    def test_only_the_pool_key_is_added(self):
        for f in (DIST / "ammunition_overwrite").glob("*_UNREPPool_SEST.ini"):
            parsed = U.parse(U.read(f))
            self.assertEqual([(s, list(kv)) for s, kv in parsed.items()], [("General", ["UNREPAmmoPool"])], f.name)
        for rid in ("usn_rim-174b", "usn_rgm-109e", "fr_canto"):
            with_mno = self.shipped.merged(f"ammunition/{rid}.ini")
            for f in self.shipped.patches_on(f"ammunition/{rid}.ini"):
                if f.name.endswith("_UNREPPool_SEST.ini"):
                    break
            else:
                self.fail(rid)
            self.assertTrue(ur.field(with_mno, "General", "Type"), rid)


if __name__ == "__main__":
    unittest.main()
