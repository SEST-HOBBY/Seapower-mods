"""MNO 1.2 retires Pog Frog's two [DEPRECATED] items (owner, 19 Dec 2026:
"Swap both in 1.2") and keeps the units MNO's missions name.

- S-70B-2 Seahawk (3403661005): SEST Allied Fixes builds S-70B-2_Seahawk from
  the item's kept last export on Royal Australian Defence Forces' copy of the
  same model, and ships its agm-114 round on the shared Hellfire model.
- E-7A Wedgetail (3499239964): E7A_Wedgetail is Euromod - Modern RAN's
  raaf_e-7a (#!alias) with MNO's squadrons in Modern RAN's liveries; SEST
  Collection Fixes supplies the [SPQ-9B] only the old item defined.
"""
import json
import re
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
RETIRED = ("3403661005", "3499239964")
ALLIED = ROOT / "integration/allied-fixes/SEST_Allied_Fixes"
WEDGETAIL = ROOT / "integration/raaf-wedgetail/SEST_RAAF_Wedgetail"
FIXES = ROOT / "integration/collection-fixes/SEST_Collection_Fixes"
DIST = ROOT / "integration/dist/SEST_Integration"


def read(p):
    return Path(p).read_text(encoding="utf-8-sig", errors="replace")


def section(text, name):
    m = re.search(rf"^\[{re.escape(name)}\][^\n]*\n(.*?)(?=^\[|\Z)", text, re.M | re.S)
    return m.group(1) if m else None


class RetiredFromTheLoadOrder(unittest.TestCase):
    def test_out_of_tokens_sources_and_required_mods(self):
        tokens = read(ROOT / "data/load-order.tokens.txt").split()
        retired = json.loads(read(ROOT / "data/workshop-retired.json"))["items"]
        since = {str(r["id"]): r["since"] for r in retired}
        for wid in RETIRED:
            with self.subTest(wid=wid):
                self.assertNotIn(wid, tokens)
                self.assertFalse((ROOT / "mods-source" / wid).exists())
                self.assertEqual(since.get(wid), "1.2")
                self.assertNotIn(wid, read(DIST / "REQUIRED-MODS.txt"))
                self.assertNotIn(wid, read(DIST / "LOAD-ORDER.txt"))

    def test_no_builder_reads_their_sources(self):
        for py in sorted(ROOT.glob("integration/**/*.py")):
            text = read(py)
            for wid in RETIRED:
                with self.subTest(py=str(py.relative_to(ROOT)), wid=wid):
                    self.assertNotRegex(text, rf"mods-source[\"']?\s*/\s*[\"']{wid}[\"']|mods-source/{wid}")


class Seahawk(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.unit = read(ALLIED / "aircraft/S-70B-2_Seahawk.ini")

    def test_model_is_radf_copy(self):
        self.assertNotIn("aircraft/S-70B-2_Seahawk/", self.unit)
        folders = re.findall(r"^Resources\w*Folder=aircraft/ran_S-70B-2_Seahawk/", self.unit, re.M)
        self.assertGreaterEqual(len(folders), 3)
        radf = ROOT / "mods-source/3455404959/aircraft/ran_S-70B-2_Seahawk"
        for mat in set(re.findall(r"^Material=(S-70B-2_Seahawk_[\w-]+\.ini)", self.unit, re.M)):
            with self.subTest(mat=mat):
                self.assertTrue((radf / mat).is_file())

    def test_hellfire_ships_on_the_shared_model(self):
        self.assertRegex(self.unit, r"(?m)^Station\d=agm-114\s*$")
        rnd = read(ALLIED / "ammunition/agm-114.ini")
        self.assertRegex(rnd, r"(?m)^ResourcesFolder=assets/models/ammunition/agm-114/$")
        self.assertRegex(rnd, r"(?m)^ResourcesMaterial=agm-114b_mat\.ini$")
        self.assertTrue((ROOT / "mods-source/3737267013/assets/models/ammunition/agm-114/agm-114b_mat.ini").is_file())
        self.assertRegex(read(ALLIED / "language_en/ammunition_names.ini"), r"(?m)^agm-114=AGM-114,Hellfire,")

    def test_names_and_squadrons(self):
        names = section(read(ALLIED / "language_en/aircraft_names.ini"), "S-70B-2_Seahawk")
        self.assertRegex(names, r"(?m)^Default=S-70B-2,S-70B-2$")
        sq = read(FIXES / "aircraft/S-70B-2_Seahawk_squadrons.ini")
        self.assertEqual(re.findall(r"(?m)^Nation=(\S+)", sq), ["Australia", "Australia"])

    def test_kept_copy_is_credited(self):
        readme = read(ROOT / "integration/allied-fixes/retired-upstream/3403661005/README.txt")
        for who in ("Pog Frog", "Jason Simpson", "Royal Australian Defence Forces"):
            self.assertIn(who, readme)


class Wedgetail(unittest.TestCase):
    def test_alias_to_modern_ran(self):
        self.assertEqual(read(WEDGETAIL / "aircraft/E7A_Wedgetail.ini").strip(), "#!alias aircraft/raaf_e-7a.ini")
        base = read(ROOT / "mods-source/3820759806/aircraft/raaf_e-7a.ini")
        self.assertRegex(base, r"(?m)^AvailableLoadouts=AEW\b")

    def test_squadrons_wear_modern_ran_liveries(self):
        sq = read(WEDGETAIL / "aircraft/E7A_Wedgetail_squadrons.ini")
        upstream = read(ROOT / "mods-source/3820759806/aircraft/raaf_e-7a_squadrons.ini")
        known = set(re.findall(r"(?m)^LiveryTexture=(\S+)", upstream))
        self.assertIn("NumberOfSquadrons=5", sq)
        for i in range(1, 6):
            body = section(sq, f"Squadron{i}")
            with self.subTest(squadron=i):
                self.assertRegex(body, r"(?m)^ResourcesLiveryFolder=aircraft/E7A_Wedgetail/Upgrade/Liveries/$")
                self.assertIn(re.search(r"(?m)^LiveryTexture=(\S+)", body).group(1), known)
        self.assertRegex(section(sq, "Squadron1"), r"(?m)^Nation=Australia$")

    def test_names(self):
        names = section(read(WEDGETAIL / "language_en/aircraft_names.ini"), "E7A_Wedgetail")
        for key in ("Type", "Default", "DefaultDescription", "Squadron1", "Squadron5"):
            self.assertRegex(names, rf"(?m)^{key}=\S")

    def test_spq9b_still_defined(self):
        sensors = read(FIXES / "systems/sensors.ini")
        self.assertRegex(section(sensors, "SPQ-9B"), r"(?m)^Kind=Radar")
        burkes = [p for p in (ROOT / "mods-source/3390330875/vessels").glob("*.ini")
                  if re.search(r"(?m)^SystemName=SPQ-9B\s*$", read(p))]
        self.assertTrue(burkes)


if __name__ == "__main__":
    unittest.main()
