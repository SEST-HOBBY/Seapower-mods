"""tools/build_all.py runs what reads every pack only once every pack is built.

The unit rules reach every unit of every SEST pack, and SEST_Replenishment's
builder writes their patches. SEST_World_Campaign has to build after
SEST_Replenishment and ships hulls of its own (five names old saves use), so
on `build_all.py --from-scratch`, where pack output is deleted first, those
hulls did not exist when the patches were worked out: the gates job of
22 Dec 2026 built 502 reload patches where the committed pack had 507, and
stopped at "Pack fidelity". build_all.py now runs that builder a second time
once every pack is built (AFTER_EVERY_PACK). These tests hold the order in
place; the from-scratch build itself is the gates job's first step.
"""
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools"))

import build_all  # noqa: E402

RULE_WRITER = "SEST_Replenishment"
SPEC_SHEET = "tools/build_encyclopedia_specs.py"
CONSOLIDATE = "tools/consolidate_packs.py"


def after_every_pack():
    return [step[1] for step in build_all.AFTER_EVERY_PACK]


class AfterEveryPack(unittest.TestCase):
    def setUp(self):
        self.packs = build_all.ordered_packs()
        self.by_folder = {p["folder"]: p for p in self.packs}
        writer = self.by_folder[RULE_WRITER]
        self.rule_builder = f"{writer['source']}/{writer['builder']}"

    def test_every_step_names_a_script_that_exists(self):
        for label, script, *arguments in build_all.AFTER_EVERY_PACK:
            self.assertTrue((ROOT / script).is_file(), f"{label}: {script} is not a file")
            self.assertTrue(label.strip(), script)

    def test_the_unit_rules_run_again_once_every_pack_is_built(self):
        self.assertIn(self.rule_builder, after_every_pack(),
                      "build_all.py must run the unit rules' builder a second time after every pack: "
                      "packs that build after it ship units the rules reach")

    def test_they_run_before_what_reads_their_patches(self):
        steps = after_every_pack()
        rules = steps.index(self.rule_builder)
        self.assertLess(rules, steps.index(SPEC_SHEET),
                        "the Gallery spec sheet reads the reload patches (reloadable_at_sea)")
        self.assertLess(rules, steps.index(CONSOLIDATE))
        self.assertEqual(steps[-1], CONSOLIDATE, "the dist is put together last, from finished packs")

    def test_a_pack_built_later_does_ship_hulls(self):
        """Why the second run exists. If this ever comes back empty the step is
        harmless; if a new pack joins the list, it is covered without a change."""
        names = [p["folder"] for p in self.packs]
        later = self.packs[names.index(RULE_WRITER) + 1:]
        ships_units = [p["folder"] for p in later
                       if any((ROOT / p["source"] / p["folder"]).glob("vessels/*.ini"))
                       or any((ROOT / p["source"] / p["folder"]).glob("vessels_overwrite/*.ini"))]
        self.assertIn("SEST_World_Campaign", ships_units)
        self.assertIn(RULE_WRITER, self.by_folder["SEST_World_Campaign"].get("build_after", []),
                      "SEST_World_Campaign names units of every other pack, so it cannot build first")

    def test_the_hulls_of_later_packs_have_their_patches(self):
        """The hull names SEST_World_Campaign adds for old saves are each an
        #!alias of a current hull. The game reads an alias target as shipped,
        without the target's patches, so where the target is patched the old
        name needs the same patch under its own name."""
        pack = ROOT / "integration/world-sandbox/SEST_World_Campaign/vessels"
        patches = ROOT / self.by_folder[RULE_WRITER]["source"] / RULE_WRITER / "vessels_overwrite"
        hulls = sorted(f for f in pack.glob("*.ini") if not f.stem.endswith("_variants"))
        self.assertTrue(hulls)
        checked = 0
        for hull in hulls:
            first = hull.read_text(encoding="utf-8").splitlines()[0]
            self.assertTrue(first.startswith("#!alias vessels/"), f"{hull.name}: {first}")
            target = patches / f"{Path(first.split('/', 1)[1]).stem}_Reload_SEST.ini"
            if not target.is_file():
                continue
            own = patches / f"{hull.stem}_Reload_SEST.ini"
            self.assertTrue(own.is_file(), f"{hull.stem}: its target {target.name} is patched and it is not; "
                                           "run python3 tools/build_all.py")
            body = [f.read_text(encoding="utf-8").split("\n", 1)[1] for f in (own, target)]
            self.assertEqual(body[0], body[1], f"{own.name} and {target.name} set different launchers")
            checked += 1
        self.assertTrue(checked, "no old hull name has a patched target any more: is this test still needed?")


if __name__ == "__main__":
    unittest.main()
