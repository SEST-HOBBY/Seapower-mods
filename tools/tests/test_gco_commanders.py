"""GCO's look for Dynamic Campaign Mod's commanders (build_gco_commanders.py).

The source (integration/world-sandbox/gco_commanders/commanders.json) hides
DCM portraits, adds SEST's own and rewords DCM's traits and navies for Global
Command Operations; the SEST runtime (WorldCommanders.cs) applies it in
memory. These check the source against DCM's book as taken in
(mods-source/3813157776), that the builder refuses what the runtime could not
apply, and that the shipped manifest is what the builder writes now.
"""
import copy
import importlib.util
import json
import re
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
BUILDER = ROOT / "integration/world-sandbox/build_gco_commanders.py"
SHIPPED = ROOT / "integration/world-sandbox/SEST_World_Campaign/gco_commanders"
DCM = ROOT / "mods-source/3813157776"
RUNTIME = ROOT / "integration/beta-feature-parity/runtime"

spec_ = importlib.util.spec_from_file_location("build_gco_commanders", BUILDER)
build = importlib.util.module_from_spec(spec_)
spec_.loader.exec_module(build)


def source():
    return json.loads((build.SOURCE / "commanders.json").read_text(encoding="utf-8"))


class GcoCommanders(unittest.TestCase):
    def test_source_checks_clean(self):
        self.assertEqual(build.check(source()), [])

    def test_shipped_manifest_is_current(self):
        spec = source()
        self.assertEqual((SHIPPED / "manifest.json").read_text(encoding="utf-8"), build.manifest_text(spec))
        self.assertEqual((SHIPPED / "GCO-COMMANDERS-READ-ME.txt").read_text(encoding="utf-8"), build.readme_text(spec))
        own = sorted(p.name for p in SHIPPED.glob("mno_*.png"))
        self.assertEqual(own, sorted(p["file"] for p in spec["portraits"]))

    def test_owner_examples_are_hidden(self):
        hidden = {h["file"] for h in source()["dcmPortraits"]["hide"]}
        # The owner's Portrait 13 (flight suit) and Portrait 17 (ball cap): the
        # Career page numbers a navy's pictures in manifest order.
        usn = [p["file"] for p in json.loads((DCM / "portraits/manifest.json").read_text(encoding="utf-8"))["portraits"] if p.get("navy") == "usn"]
        self.assertIn(usn[12], hidden)
        self.assertIn(usn[16], hidden)

    def test_every_navy_keeps_a_picture(self):
        spec = source()
        dcm = json.loads((DCM / "portraits/manifest.json").read_text(encoding="utf-8"))["portraits"]
        hidden = {h["file"] for h in spec["dcmPortraits"]["hide"] if not h.get("fallback")}
        for navy in {p["navy"] for p in dcm}:
            left = [p for p in dcm if p["navy"] == navy and p["file"] not in hidden]
            self.assertTrue(left, navy)

    def test_traits_keep_what_they_do(self):
        # Words only: the runtime copies a trait and sets name, text and enemyText.
        traits = {t["id"]: t for t in json.loads((DCM / "commanders/traits.json").read_text(encoding="utf-8"))["traits"]}
        for tid, words in source()["traits"].items():
            self.assertLessEqual(set(words), {"name", "text", "enemyText"}, tid)
            if "enemyText" in words:
                self.assertNotRegex(words["enemyText"], r"\b(he|his|him)\b", tid)
                # The enemy line keeps DCM's style prefix (Bold/Careful) or the trait's own name.
                self.assertTrue(words["enemyText"].startswith((words.get("name", traits[tid]["name"]) + ":", "Sends boats:")), tid)
        for numbers in ("50 nm", "one combat air patrol pair"):
            self.assertIn(numbers, source()["traits"]["missile_adherent"]["text"])

    def test_refusals(self):
        bad = copy.deepcopy(source())
        bad["dcmPortraits"]["hide"].append({"file": "usn_99.png", "sha256": "0" * 64, "why": "x"})
        bad["traits"]["laser_ace"] = {"name": "Laser ace"}
        bad["traits"]["aggressive"] = {"weight": 2}
        bad["navies"]["indian"] = {"name": "Indian Navy"}
        for h in bad["dcmPortraits"]["hide"]:
            h.pop("fallback", None)
        bad["portraits"].append({"navy": "rn", "file": "rn_06.png"})
        problems = "\n".join(build.check(bad))
        for expected in ("usn_99.png is not in DCM's", "laser_ace is not a DCM trait", "aggressive gives ['weight']",
                         "indian is not a DCM navy id", "navy rcn would have no portrait left",
                         "rn_06.png': name it mno_", "rn_06.png: no credit", "kind is not photograph"):
            self.assertIn(expected, problems)

    def test_runtime_is_wired(self):
        mod = (RUNTIME / "RuntimeFixesMod.cs").read_text(encoding="utf-8")
        self.assertRegex(mod, r'WorldCommanders\.Start\(assembly, Policy\.TextOption\(lines, "WorldCommanders", "1"\) == "1", fullName\);')
        ini = (ROOT / "integration/runtime-fixes/sest_runtime.ini").read_text(encoding="utf-8")
        self.assertIn("\nWorldCommanders=1\n", ini)
        hook = (RUNTIME / "WorldCommanders.cs").read_text(encoding="utf-8")
        self.assertIn('internal const string Folder = "gco_commanders";', hook)
        self.assertEqual(build.OUT.name, "gco_commanders")


if __name__ == "__main__":
    unittest.main()
