"""The Workshop updates of 29 December 2026, taken in for MNO 1.2.18.

U.S. Navy 2027 Capabilities turned its Super Hornets round: the Block III is
now the whole file and the older E and F are aliases of it. MNO's fits used to
reach the Block III F/A-18E through MNO's own usn_fa-18e; without a file of its
own the Block III lists five MNO fits it does not have.
"""
import importlib.util
import re
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
DIST = ROOT / "integration/dist/SEST_Integration"
# Under a name of its own: several packs have a build_patch.py, and other tests import theirs by that name.
SPEC = importlib.util.spec_from_file_location("growler_build_patch", ROOT / "integration/growler-ngj-malice/build_patch.py")
build_patch = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(build_patch)


def lines(text, key):
    return re.findall(rf"(?m)^{re.escape(key)}=([^\r\n]*)$", text)


class SuperHornets(unittest.TestCase):
    def test_every_listed_fit_is_on_the_aircraft(self):
        for unit in ("usn_fa-18e", "usn_fa-18e_blk3", "usn_fa-18f", "usn_fa-18f_blk3", "usn_ea-18g"):
            text = (DIST / f"aircraft/{unit}.ini").read_text(encoding="utf-8")
            review = DIST / f"aircraft_overwrite/{unit}_SEST_review.ini"
            extra = review.read_text(encoding="utf-8") if review.exists() else ""
            fits = (lines(extra, "AvailableLoadouts") or lines(text, "AvailableLoadouts"))[0].split(",")
            missing = [f for f in fits if f"[WeaponSystem1{f}]" not in text + extra]
            with self.subTest(unit=unit):
                self.assertEqual(missing, [])

    def test_an_alias_chain_is_followed_and_dashed_names_are_kept(self):
        source = build_patch.NAVY_2027 / "aircraft/usn_fa-18f.ini"
        text = build_patch.resolve_alias(source.read_text(encoding="utf-8-sig"), source.name)
        self.assertNotIn("#!alias", text)
        self.assertIn("NumberOfStations=", text)              # from the end of the chain
        self.assertIn("usn_aim-120d3_w", text)                # the F's own rounds
        self.assertIn("ResourcesRoot=fa-18f.obj", text)

    def test_the_block_two_jets_carry_the_authors_older_rounds(self):
        for unit in ("usn_fa-18e", "usn_fa-18f"):
            text = (DIST / f"aircraft/{unit}.ini").read_text(encoding="utf-8")
            cap = re.search(r"(?ms)^\[WeaponSystem1MurderHornetCAP\]\n(.*?)(?=^\[)", text)[1]
            self.assertIn("Station11=usn_aim-120d3", cap)


class Growler(unittest.TestCase):
    def setUp(self):
        self.text = (DIST / "aircraft/usn_ea-18g.ini").read_text(encoding="utf-8")

    def test_the_one_jammer_stays_on_in_every_armed_fit(self):
        jammer = re.search(r"(?m)^\[SensorSystem(\d+)\][^\n]*\nType=ECM\nSystemName=AN/ALQ-249$", self.text)[1]
        off = {name for name, nums in re.findall(r"(?m)^(\w+)_SensorsToRemove=([\d,]+)", self.text)
               if jammer in nums.split(",")}
        self.assertLessEqual(off, {"Ferry", "Empty", "SEAD"})   # SEAD: the author's line for a fit it does not have
        fits = lines(self.text, "AvailableLoadouts")[0].split(",")
        self.assertNotIn("SEAD", fits)

    def test_the_jammers_numbers_are_the_authors(self):
        sensors = (DIST / "systems/sensors.ini").read_text(encoding="utf-8")
        self.assertNotIn("[AN/ALQ-249]", sensors)


if __name__ == "__main__":
    unittest.main()
