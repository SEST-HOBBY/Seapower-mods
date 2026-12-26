#!/usr/bin/env python3
"""The platform record (integration/platform-record) stays usable outside Sea Power.

The owner, 25 Dec 2026: MNO's work should line up with future MicroProse
games. The record holds MNO's sourced figures under ids of MNO's own, so these
checks pin what makes it worth carrying over:

  * it matches the reference sheets, so a corrected figure reaches it;
  * nothing in platforms.json names a Sea Power file or a mod;
  * every platform has a figure and the exact article revision it came from;
  * ids are well formed and unique, and every mapped file points at one.

Run from the repository root:
    python3 -m unittest discover -s tools/tests -p 'test_platform_record.py' -v
"""
import json
import re
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "integration/platform-record"))
import build_record  # noqa: E402

FOLDERS = {"aircraft": {"aircraft"}, "vessels": {"vessel"}, "ammunition": {"missile", "torpedo"}}


class PlatformRecord(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.text = build_record.PLATFORMS.read_text(encoding="utf-8")
        cls.record = json.loads(cls.text)
        cls.host = json.loads(build_record.HOST_MAP.read_text(encoding="utf-8"))
        cls.platforms = {p["id"]: p for p in cls.record["platforms"]}

    def test_up_to_date(self):
        self.assertEqual([], build_record.problems(),
                         "run: python3 integration/platform-record/build_record.py")

    def test_ids(self):
        ids = build_record.read_ids()
        self.assertEqual(len(self.platforms), len(self.record["platforms"]))
        for i in ids.values():
            self.assertRegex(i, r"^mno-platform-\d{4}$")
        self.assertLessEqual(set(self.platforms), set(ids.values()))

    def test_no_game_or_mod_name_in_the_record(self):
        for m in self.host["units"]:
            self.assertNotIn(m["file"], self.text)
        self.assertIsNone(re.search(r"Sea ?Power|Workshop|\.ini|mods-source|SEST", self.text))

    def test_every_platform_has_figures_and_a_fixed_source(self):
        known = set(self.record["figures"])
        for p in self.platforms.values():
            self.assertTrue(p["figures"], p["id"])
            self.assertLessEqual(set(p["figures"]), known, p["id"])
            self.assertLessEqual(set(p.get("estimates", [])), set(p["figures"]), p["id"])
            self.assertTrue(all(v >= 0 for v in p["figures"].values()), p["id"])
            self.assertRegex(p["source"], r"^https://en\.wikipedia\.org/w/index\.php\?title=.+&oldid=\d+$")

    def test_map(self):
        files = [m["file"] for m in self.host["units"]]
        self.assertEqual(len(files), len(set(files)))
        for m in self.host["units"]:
            platform = self.platforms[m["platform"]]
            self.assertIn(platform["kind"], FOLDERS[m["file"].split("/")[0]], m["file"])
            self.assertLessEqual(set(m.get("does_not_fit", {})), set(platform["figures"]), m["file"])

    def test_wrong_matches_stay_out(self):
        mapped = {m["file"] for m in self.host["units"]}
        for (folder, unit), _ in build_record.wrong_matches():
            self.assertNotIn(f"{folder}/{unit}.ini", mapped)


if __name__ == "__main__":
    unittest.main()
