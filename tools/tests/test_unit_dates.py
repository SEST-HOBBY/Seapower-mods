"""Every GCO catalogue unit has a year, from its author or from a named source.

Dynamic Campaign Mod shows the first year of an author's ServiceDate and
nothing without one. integration/world-sandbox/service-dates.tsv gives those
units a year with its source, unit_dates.py writes them to
runtime/UnitYearsTable.cs, and WorldUnitLists.cs asks that only where the
author says nothing.

The last test fails when a unit new to the catalogue has no ServiceDate: look
its year up, add a row to service-dates.tsv (or a "none" row with the reason)
and run integration/world-sandbox/unit_dates.py.
"""
import json
import re
import subprocess
import sys
import unittest
from collections import Counter
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
HERE = ROOT / "integration/world-sandbox"
CAMPAIGN = HERE / "SEST_World_Campaign/dynamic_campaigns/sest-world-regions-2028/campaign.json"
TABLE = ROOT / "integration/beta-feature-parity/runtime/UnitYearsTable.cs"

# Runs in its own interpreter, as in test_world_shipyard_years.py.
SCRIPT = r"""
import json, sys
from pathlib import Path
sys.path.insert(0, sys.argv[1])
import unit_dates as u
missing = u.undated(json.loads(Path(sys.argv[2]).read_text(encoding="utf-8"))) if sys.argv[3] == "1" else None
print(json.dumps({"rows": u.rows(), "table": u.render(), "undated": missing}))
"""


class UnitDatesTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.collection = (ROOT / "mods-source").is_dir()
        run = subprocess.run([sys.executable, "-c", SCRIPT, str(HERE), str(CAMPAIGN), "1" if cls.collection else "0"],
                             cwd=ROOT, capture_output=True, text=True)
        if run.returncode:
            raise AssertionError(run.stderr)
        got = json.loads(run.stdout)
        cls.rows, cls.table, cls.undated = got["rows"], got["table"], got["undated"]
        campaign = json.loads(CAMPAIGN.read_text(encoding="utf-8"))
        cls.units = {r["unit"] for r in campaign["catalogue"] if not r.get("ground")}

    def test_table_is_the_one_the_sources_make(self):
        committed = TABLE.read_bytes()
        self.assertEqual(committed.decode("ascii"), self.table,
                         "UnitYearsTable.cs is stale: run integration/world-sandbox/unit_dates.py")
        self.assertNotIn(b"\r", committed)

    def test_each_unit_stands_once_and_is_in_the_catalogue(self):
        named = Counter(unit for _, _, units, _, _ in self.rows for unit in units)
        self.assertEqual([u for u, n in named.items() if n > 1], [])
        self.assertEqual(sorted(set(named) - self.units), [], "no longer in the GCO catalogue: take them out of service-dates.tsv")

    def test_each_year_has_its_source_and_the_words(self):
        for year, what, units, source, words in self.rows:
            with self.subTest(units=units):
                self.assertTrue(words.strip())
                if year == 0:
                    self.assertEqual(what, "none")
                    continue
                self.assertTrue(1900 <= year <= 2060, year)
                self.assertRegex(source, r"^https://\S+$")
                if "wikipedia.org" in source:
                    self.assertIn("oldid=", source, "a fixed version of the article")
                # A span ("1979-1981") or "about" carries a year read from the words, not the figure itself.
                if what != "about" and str(year) not in words:
                    self.assertTrue(re.search(r"\b(19|20)\d\d\b|\b(19|20)\d0s\b", words), words)

    def test_no_unit_is_left_without_a_word(self):
        if not self.collection:
            self.skipTest("mods-source not present: the authors' ServiceDate keys cannot be read")
        named = {unit for _, _, units, _, _ in self.rows for unit in units}
        self.assertEqual(sorted(set(self.undated) - named), [],
                         "GCO units without a year: add a sourced row to integration/world-sandbox/service-dates.tsv")


if __name__ == "__main__":
    unittest.main()
