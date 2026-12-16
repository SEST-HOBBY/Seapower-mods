#!/usr/bin/env python3
"""integration/world-sandbox/world_climate.py: GCO's world weather sidecar.

The shipped sest-climate.json is what world_climate.document() renders, its
check passes, and every edge case in sest_climate_cases.json gets the verdict
the runtime's ClimateSidecar.Parse gives it (WorldClimateTests.cs runs the
same file). The regional values are spot-checked against well-known seasonal
facts, and no ocean inside GCO's bounds is left to the flat fallback.
    python3 -m unittest discover -s tools/tests -p 'test_world_climate.py' -v
"""
import copy
import json
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "integration" / "world-sandbox"))
import world_climate as wc  # noqa: E402

CASES = Path(__file__).resolve().parent / "sest_climate_cases.json"
FOLDER = "dynamic_campaigns/sest-world-regions-2028"
SHIPPED = [ROOT / "integration" / "world-sandbox" / "SEST_World_Campaign" / FOLDER / wc.FILE_NAME,
           ROOT / "integration" / "dist" / "SEST_Integration" / FOLDER / wc.FILE_NAME]


def mutate(doc, case):
    doc = copy.deepcopy(doc)
    path = case.get("path")
    if path is None:
        return doc
    node = doc
    for key in path[:-1]:
        node = node[key]
    if case.get("delete"):
        del node[path[-1]]
    else:
        node[path[-1]] = case["value"]
    return doc


def region(doc, name):
    return next(r for r in doc["regions"] if r["name"] == name)


class WorldClimateTests(unittest.TestCase):
    def test_shipped_files_are_the_builder_output(self):
        text = wc.render(wc.document())
        for path in SHIPPED:
            self.assertEqual(path.read_text(encoding="utf-8"), text, f"{path} is stale; run build_dynamic_campaign.py")

    def test_document_passes_its_own_check(self):
        self.assertEqual(wc.check(wc.document()), [])

    def test_edge_cases(self):
        doc = json.loads(SHIPPED[0].read_text(encoding="utf-8"))
        cases = json.loads(CASES.read_text(encoding="utf-8"))["cases"]
        self.assertGreaterEqual(len(cases), 40)
        for case in cases:
            with self.subTest(case["name"]):
                errors = wc.check(mutate(doc, case))
                self.assertEqual(not errors, case["accept"], errors)

    def test_labelled_and_sourced(self):
        doc = wc.document()
        self.assertEqual(doc["kind"], "climatological")
        self.assertIn("CC BY-NC-ND 4.0", doc["licence"])
        for s in doc["sources"]:
            self.assertTrue(s["licence"] and s["url"].startswith("https://") and s["use"], s["id"])

    def test_seasons_where_navies_fight(self):
        doc = wc.document()
        jan, jul = 0, 6
        arabian = region(doc, "Arabian Sea")
        self.assertTrue(200 <= arabian["from"][jul] <= 250 and arabian["kn"][jul] >= 15, "SW monsoon")
        self.assertTrue(arabian["from"][jan] <= 60 and arabian["kn"][jan] <= 12, "NE monsoon")
        gulf = region(doc, "The Persian Gulf")
        self.assertTrue(300 <= gulf["from"][5] <= 340 and gulf["rain"][jul] < 0.02, "summer shamal, dry")
        drake = region(doc, "Drake Passage and the Scotia Sea")
        self.assertTrue(drake["kn"][jul] >= 15 and drake["gales"][jul] >= 0.04, "Drake gales")
        arctic = region(doc, "Central Arctic Ocean")
        self.assertTrue(arctic["snow"][jan] == 1 and arctic["fog"][jul] >= 0.3, "polar night snow, summer fog")
        basins = {b["id"]: b for b in doc["basins"]}
        nio = basins["nio"]["count"]
        self.assertTrue(nio[4] > nio[6] and nio[10] > nio[7], "North Indian cyclones peak around the monsoon, not in it")
        self.assertGreater(sum(basins["epac"]["count"]), 12)
        swio = basins["swio"]["count"]
        self.assertTrue(swio[0] > 1 and swio[6] < 0.1, "South-West Indian season is the austral summer")

    def test_no_ocean_left_to_the_fallback(self):
        """Every sea in GCO's bounds is reached by a region of this file or
        of DCM (whose region boxes are listed here by bounds only)."""
        doc = wc.document()
        dcm = [(35, 65, 140, 225), (25, 38, 145, 225), (38, 46.5, 127, 142), (43, 62, 135, 165), (24, 38, 115, 145),
               (33, 41, 118, 127), (3, 23, 88, 121), (5, 25, 121, 175), (8, 32, 175, 225), (-10, 5, 88, 225),
               (-32, -10, 88, 225), (-18, -6, 105, 145), (-62, -36, 75, 225), (40, 62, -70, -10), (58, 68, -45, 0),
               (40, 52, -70, -44), (30, 60, -95, -66), (20, 40, -80, -10), (62, 72, -10, 20), (66, 82, -35, 15),
               (68, 82, 15, 60), (51, 61, -4, 10), (53.5, 66, 9, 30), (36, 48, -18, -1), (36, 44.5, -5, 10),
               (30, 40, 10, 36), (35, 41, 22, 28.5), (40.5, 47, 27.5, 42)]
        boxes = dcm + [(r["lat"][0], r["lat"][1], r["lon"][0], r["lon"][1]) for r in doc["regions"]]

        def covered(lat, lon):
            for la0, la1, lo0, lo1 in boxes:
                if la0 - 1 <= lat <= la1 + 1 and any(lo0 - 1 <= lon + k <= lo1 + 1 for k in (-360, 0, 360)):
                    return True
            return False

        # Open-ocean probes; land points are not asked.
        probes = [(15, 65), (12, 88), (-20, 70), (-35, 80), (-34, 128), (-34, -160), (0, -30), (-30, -20), (25, -40),
                  (15, -75), (25, -90), (50, -7), (43, 15), (60, -55), (75, -100), (85, 0), (-70, 0), (-60, -65),
                  (5, -80), (20, -107), (55, -150), (40, -135), (0, -110), (-20, -100), (-50, -120), (22, 38), (12, 48)]
        missing = [p for p in probes if not covered(*p)]
        self.assertEqual(missing, [])


if __name__ == "__main__":
    unittest.main()
