"""SEST Nuclear Weapons: every nuclear round reads one rule from its yield.

integration/nuclear-weapons/build_pack.py writes one `#!extend` stub per round
of weapons.tsv. These read each round the way the game assembles it, every
layer included, so they fail when an author removes a round, another mod or
SEST pack sets one of the keys first, or the committed pack or the Runtime's
table drifts from weapons.tsv.
"""
import importlib.util
import re
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
PACK = ROOT / "integration" / "nuclear-weapons"
sys.path.insert(0, str(ROOT / "integration"))

from common.effective_ini import effective  # noqa: E402

_spec = importlib.util.spec_from_file_location("nuclear_weapons_build_pack", PACK / "build_pack.py")
build_pack = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(build_pack)

EFFECT_KEYS = build_pack.LAND + build_pack.SEA + tuple(build_pack.FAST)


class NuclearWeapons(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.rows = build_pack.read_weapons()
        cls.read = {r["id"]: effective(f"ammunition/{r['id']}.ini") for r in cls.rows}

    def test_every_round_still_loads(self):
        self.assertEqual([i for i, e in self.read.items() if e is None], [], "take it out of weapons.tsv")

    def test_the_game_reads_every_value_the_pack_sets(self):
        lost = []
        for row in self.rows:
            for sec, key, value in build_pack.values(row):
                got = self.read[row["id"]].get(sec, key)
                if (got or "").strip() != value:
                    lost.append(f"{row['id']} [{sec}] {key}: {got!r}, not {value!r}")
        self.assertEqual(lost, [])

    def test_the_committed_files_are_what_weapons_tsv_says(self):
        want = {r["id"] + build_pack.SUFFIX + ".ini" for r in self.rows if r["set"] != "none"}
        self.assertEqual({p.name for p in build_pack.OUT.glob("ammunition_overwrite/*")}, want)
        self.assertEqual(build_pack.DATA.read_text(encoding="utf-8"), build_pack.data_text(self.rows))

    def test_one_rule(self):
        # The Trident's W88 as Euromod has it, which the rule was taken from, within a tenth.
        w88 = self.read["usn_w88_mk5"]
        self.assertAlmostEqual(float(w88.get("WarheadData", "ImpactSize")), build_pack.radius(475), delta=600)
        self.assertAlmostEqual(float(w88.get("WarheadData", "Power")), build_pack.power(475), delta=40)
        sizes = [build_pack.radius(r["kt"]) for r in sorted(self.rows, key=lambda r: r["kt"])]
        self.assertEqual(sizes, sorted(sizes), "a larger warhead never has the smaller blast")

    def test_explosions_exist_in_a_required_mod(self):
        mod = ROOT / "mods-source" / "3784474738"
        named = {v for r in self.rows for _, k, v in build_pack.values(r) if k in EFFECT_KEYS}
        self.assertTrue(named)
        self.assertEqual([v for v in sorted(named) if not (mod / v).is_file()], [])

    def test_a_round_with_fast_impact_explosions_has_them_set(self):
        # Anchorchain shows HighSpeedHit* instead of Hit* above a speed; a round
        # that keeps its author's would skip the explosion set here.
        left = [f"{r['id']} {key}" for r in self.rows if r["set"] == "all" for key in build_pack.FAST
                if (self.read[r["id"]].get("Particles", key) or "").strip()]
        self.assertEqual(left, [], 'give it "fast" in weapons.tsv')

    def test_the_game_lists_the_sarmat_silo_under_russia(self):
        # The game counts variants by [General] NumberOfVariants and shows
        # MISSING TEXT in the after action report for a unit with none.
        e = effective("land_units/ru_rs28_sarmat_silo_variants.ini")
        self.assertEqual(e.get("General", "NumberOfVariants"), "1")
        self.assertEqual([e.get(s, "Nation") for s in ("Default", "Variant1")], ["Russia", "Russia"])

    def test_every_figure_has_a_source_line(self):
        for r in self.rows:
            self.assertTrue(re.search(r"kt|Mt", r["basis"]), r["id"])
        self.assertTrue(all(r["kt"] > 0 and r["warheads"] > 0 for r in self.rows))


if __name__ == "__main__":
    unittest.main()
