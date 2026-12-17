"""SEST's own unit and weapon values must not bring in new implausible numbers.

integration/references/stat_guard.py lists every flag of the unit audit (pass 1) and the weapon
audit (pass 3a) whose value an SEST pack sets, and STAT-GUARD-BASELINE.tsv records the reviewed
ones with a status. A new flag means a pack change or a newly forked author file brought in a
value that contradicts itself, the base game's own range, or another SEST copy of the same weapon:
check it against a published source, then fix it or add it to the baseline with a reason.
"""
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "integration" / "references"))

import stat_guard  # noqa: E402


class UnitStatGuard(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.current = stat_guard.flags()
        cls.base = stat_guard.baseline()

    def test_no_new_implausible_values(self):
        new, _ = stat_guard.compare(self.current, self.base)
        self.assertEqual([], [f"{s} | {c} | {self.current[(s, c)]['detail']}" for s, c in new],
                         "new implausible values in SEST packs (see integration/references/stat_guard.py)")

    def test_baseline_has_no_fixed_rows(self):
        _, stale = stat_guard.compare(self.current, self.base)
        self.assertEqual([], [f"{s} | {c}" for s, c in stale],
                         "fixed values still listed in STAT-GUARD-BASELINE.tsv: remove the rows")

    def test_every_row_has_a_status(self):
        bad = [f"{k[0]} | {k[1]}: {r['status']!r}" for k, r in self.base.items()
               if r["status"] not in stat_guard.STATUSES or (r["status"] == "deliberate" and not r["note"])]
        self.assertEqual([], bad, f"statuses are {stat_guard.STATUSES}; a deliberate row needs a note")


if __name__ == "__main__":
    unittest.main()
