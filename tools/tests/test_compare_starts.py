"""tools/compare_starts.py on made-up starts, in the words Keel and MNO write."""
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import compare_starts  # noqa: E402

GOOD = """\
Keel log
10:00:00.000 +100.000s [Info    : Keel] TestRange.dll (AC Pack (Workshop 3784474738)) changed by MNO Loader: locations=2; image SHA-256 65
10:00:01.000 +101.000s [Info    : Keel] RUNNING: SEST Runtime Fixes Beta 1.17.1 (Modern Naval Operations (Workshop 3849057685))
10:00:01.000 +101.000s [Info    : Keel] RUNNING: Test Range 0.2.4 (AC Pack (Workshop 3784474738))
10:00:01.000 +101.000s [Error   : Keel] FAILED: UNREP 0.2.20 ([CT] UNREP (Workshop 3817593145)) - InvalidOperationException
10:00:02.000 +102.000s [Info    : Unity Log] [SEST Runtime] game build 0.9.3-261216 (reviewed)
10:00:02.000 +102.000s [Info    : Unity Log] [SEST Runtime] GCO side choice installed: Blue or Red on the start pages
10:00:02.000 +102.000s [Info    : Unity Log] [SEST TileGuard] not installed: no SeapowerTileMap in this game build
10:00:09.000 +109.000s [Info    : Keel] Done: 2 running, 1 failed. Report: C:\\x\\Keel-report.txt
"""


class CompareStarts(unittest.TestCase):
    def run_on(self, old, new, *more):
        with tempfile.TemporaryDirectory() as folder:
            a, b = Path(folder) / "old.txt", Path(folder) / "new.txt"
            a.write_text(old, encoding="utf-8")
            b.write_text(new, encoding="utf-8")
            code = compare_starts.main([str(a), str(b), *more])
            return code, *compare_starts.compare(compare_starts.read(a), compare_starts.read(b))

    def test_same_start(self):
        self.assertEqual(self.run_on(GOOD, GOOD), (0, [], []))

    def test_new_version_of_a_mod_is_the_same_mod(self):
        self.assertEqual(self.run_on(GOOD, GOOD.replace("Beta 1.17.1", "Beta 1.18.0"))[0], 0)

    def test_feature_lost_while_every_mod_runs(self):
        # MNO 1.2.6 on Dynamic Campaign Mod 1.0.7: no Keel row changed.
        new = GOOD.replace("GCO side choice installed: Blue or Red on the start pages",
                           "GCO side choice unavailable; Dynamic Campaign Mod's own start page retained")
        code, lost, _ = self.run_on(GOOD, new)
        self.assertEqual(code, 1)
        self.assertEqual(len(lost), 1)
        self.assertIn("'GCO side choice' was installed, now off", lost[0])
        self.assertEqual(self.run_on(GOOD, new, "--allow", "GCO side choice")[0], 0)

    def test_loader_did_not_finish(self):
        # 25 Dec 2026: one late answer, every mod as published.
        new = GOOD.replace("changed by MNO Loader: locations=2; image SHA-256 65",
                           ": MNO Loader did not run (Prepare did not answer within 30 s for X.dll): loaded as published.").replace(
                           "[Info    : Keel] RUNNING: Test Range", "[Error   : Keel] ERRORS: Test Range")
        code, lost, _ = self.run_on(GOOD, new)
        self.assertEqual(code, 1)
        self.assertEqual(len(lost), 2)
        self.assertIn("mod: Test Range was RUNNING, now ERRORS", lost[0])
        self.assertIn("TestRange.dll (3784474738) was changed", lost[1])

    def test_mod_gone_and_mod_repaired(self):
        new = "\n".join(l for l in GOOD.splitlines() if "Test Range" not in l).replace("[Error   : Keel] FAILED: UNREP", "[Info    : Keel] RUNNING: UNREP")
        code, lost, won = self.run_on(GOOD, new)
        self.assertEqual((code, lost, won), (1, ["mod: Test Range was RUNNING, now gone"], ["mod: UNREP was FAILED, now RUNNING"]))

    def test_not_comparable(self):
        self.assertEqual(self.run_on(GOOD, GOOD.replace("Done: ", "Busy: "))[0], 2)
        self.assertEqual(self.run_on(GOOD, GOOD.replace("261216", "261116"))[0], 2)


if __name__ == "__main__":
    unittest.main()
