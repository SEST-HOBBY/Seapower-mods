"""GCO's ship prices: the plugin, the report and the switch say the same.

WorldHullPrices.cs works the prices out in the game;
integration/world-sandbox/hull_prices.py shows what the rule makes of ships
whose prices were read on the screen. tests/WorldHullPricesTests.cs runs the
plugin on Dynamic Campaign Mod's own price code.
"""
import json
import re
import subprocess
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
HERE = ROOT / "integration/world-sandbox"
PLUGIN = ROOT / "integration/beta-feature-parity/runtime/WorldHullPrices.cs"
SCRIPT = r"""
import json, sys
sys.path.insert(0, sys.argv[1])
import hull_prices as h
campaign = json.loads(h.CAMPAIGN.read_text(encoding="utf-8"))
print(json.dumps({"figures": [h.HULL_SHARE, h.VALUE_LIMIT, h.START_NUMERATOR], "rows": h.rows(campaign),
                  "points": campaign["careerStarts"]["budget"], "now": h.start_points(campaign["careerStarts"]["budget"])}))
"""


class HullPriceTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        run = subprocess.run([sys.executable, "-c", SCRIPT, str(HERE)], cwd=ROOT, capture_output=True, text=True)
        if run.returncode:
            raise AssertionError(run.stderr)
        cls.got = json.loads(run.stdout)

    def test_the_report_uses_the_plugins_figures(self):
        found = re.search(r"HullShare = (\d+), ValueLimit = (\d+), StartNumerator = HullShare \+ (\d+);", PLUGIN.read_text(encoding="utf-8"))
        share, limit, more = map(int, found.groups())
        self.assertEqual(self.got["figures"], [share, limit, share + more])

    def test_no_hull_stands_at_one_point_and_none_gets_cheaper(self):
        self.assertGreater(len(self.got["rows"]), 10)
        for ship, price, was, now, hull in self.got["rows"]:
            with self.subTest(ship=ship):
                self.assertGreater(hull, 100)
                self.assertGreaterEqual(hull, was)
                self.assertEqual(now - price, hull - was)

    def test_the_start_buys_what_it_did(self):
        # The owner's figure of 23 December 2026: four modern destroyers.
        for ship, price, _, now, _ in self.got["rows"]:
            with self.subTest(ship=ship):
                self.assertGreaterEqual(self.got["now"] // now, self.got["points"] // price)
        flight2a = next(r for r in self.got["rows"] if r[0].endswith("IIA, 2000"))
        self.assertEqual(self.got["now"] // flight2a[3], 4)

    def test_the_switch_is_on_in_both_copies(self):
        for path in ("integration/runtime-fixes/sest_runtime.ini", "integration/campaign/SEST_Campaign/plugins/sest_runtime.ini"):
            self.assertIn("\nWorldHullPrices=1\n", (ROOT / path).read_text(encoding="utf-8").replace("\r\n", "\n"))
        self.assertIn('Policy.TextOption(lines, "WorldHullPrices", "1") == "1"',
                      (PLUGIN.parent / "RuntimeFixesMod.cs").read_text(encoding="utf-8"))


@unittest.skipUnless((ROOT / "mods-source").is_dir(), "needs the collection")
class FitDateTests(unittest.TestCase):
    """No fit of a modern ship is dated years before the ship herself."""

    def test_every_fit_is_as_old_as_its_ship_or_patched(self):
        patches = ROOT / "integration/collection-fixes/SEST_Collection_Fixes/vessels_overwrite"

        def dates(text, key):
            return re.findall(rf"^\s*{key}\s*=\s*(\d{{4}})", text, re.M)

        def read(path):
            return path.read_text(encoding="utf-8-sig", errors="replace")

        early = {}
        for path in sorted((ROOT / "mods-source").glob("*/vessels/*.ini")):
            variants = path.with_name(path.stem + "_variants.ini")
            if path.stem.endswith("_variants") or not variants.is_file():
                continue
            service = [int(y) for y in dates(read(variants), "ServiceDate")]
            fits = re.findall(r"^\s*LoadoutDate_(\w+)\s*=\s*(\d{4})", read(path), re.M)
            for fit, year in fits:
                # A year or two is an author's reading of launch and commissioning.
                if service and int(year) < min(service) - 5:
                    early[path.stem, fit] = min(service)
        self.assertTrue(all((patches / f"{unit}_fit_dates_SEST.ini").is_file() for unit, _ in early), early)
        for (unit, fit), year in early.items():
            text = (patches / f"{unit}_fit_dates_SEST.ini").read_text(encoding="utf-8")
            self.assertTrue(text.startswith(f"#!extend vessels/{unit}.ini\n"))
            self.assertIn(f"\n[WeaponSystems]\nLoadoutDate_{fit}={year}\n", text)
        # One key each: nothing else of the author's file is touched.
        for path in patches.glob("*_fit_dates_SEST.ini"):
            keys = [line for line in path.read_text(encoding="utf-8").splitlines()[1:] if line and not line.startswith("#")]
            self.assertEqual(len(keys), 2, path.name)


if __name__ == "__main__":
    unittest.main()
