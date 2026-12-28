"""SEST Own Units: MNO's own airbases and S-500 battery on the game's own models.

Each unit is read the way the game assembles it, every layer included, so these
fail when the game renames a base unit, an aircraft or squadron goes away, or
another pack starts to ship the same unit.
"""
import importlib.util
import re
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
PACK = ROOT / "integration" / "own-units"
MODS = ROOT / "mods-source"
sys.path.insert(0, str(ROOT / "integration"))

from common.effective_ini import effective  # noqa: E402

_spec = importlib.util.spec_from_file_location("own_units_build_pack", PACK / "build_pack.py")
build_pack = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(build_pack)

LINE = re.compile(r"^([^\s=#;/\[][^=\n]*?)=(\S.*)$", re.M)


class OwnUnits(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.units = [*build_pack.BASES, *build_pack.LAUNCHERS]
        cls.read = {u: effective(f"land_units/{u}.ini") for u in cls.units}

    def test_every_replaced_unit_is_carried(self):
        self.assertEqual(sorted(u for units in build_pack.REPLACES.values() for u in units), sorted(self.units))

    def test_only_this_pack_ships_them(self):
        for uid in self.units:
            packs = [p.parents[1].name for p in (ROOT / "integration").glob(f"*/SEST_*/land_units/{uid}.ini")
                     if "dist" not in p.parts]
            self.assertEqual(packs, ["SEST_Own_Units"], uid)

    def test_each_stands_on_a_unit_of_the_game(self):
        for uid in self.units:
            text = (build_pack.OUT / "land_units" / f"{uid}.ini").read_text(encoding="utf-8")
            base = re.match(r"#!alias (land_units/\S+)", text).group(1)
            self.assertTrue((build_pack.GAME / base).is_file(), base)
            self.assertEqual(self.read[uid].get("General", "UnitType"), "LandUnit", uid)

    def test_air_groups_fit_and_fly(self):
        for uid, base in build_pack.BASES.items():
            total = 0
            for aircraft, squadrons in base["airgroup"]:
                self.assertIsNotNone(effective(f"aircraft/{aircraft}.ini"), aircraft)
                have = build_pack.squadron_count(aircraft)
                written = self.read[uid].get("AirGroup", aircraft)
                for part in written.split("|"):
                    name, count = part.split(",")
                    total += int(count)
                    if name != "Default":
                        self.assertLessEqual(int(name[len("Squadron"):]), have, f"{uid} {aircraft}")
                self.assertEqual(sum(int(p.split(",")[1]) for p in squadrons.split("|")),
                                 sum(int(p.split(",")[1]) for p in written.split("|")))
            self.assertLessEqual(total, int(self.read[uid].get("FlightDeck", "AircraftCapacity")), uid)

    def test_the_game_works_out_the_weapon_stock(self):
        # Both 0: FlightDeck then counts every weapon of the aircraft present.
        for uid in build_pack.BASES:
            for key in ("FlightDeck_AmmoCapacity", "FlightDeck_NumberOfAccountableAmmunitionCategories"):
                self.assertEqual(self.read[uid].get("FlightDeck", key), "0", uid)

    def test_launchers_have_their_round_and_their_radar(self):
        sensors = (build_pack.OUT / "systems" / "sensors.ini").read_text(encoding="utf-8")
        radars = {self.read[u].get("SensorSystem2", "SystemName") for u in ("wp_91n6_bigbird", "wp_96l6")}
        self.assertEqual(radars, set(build_pack.SENSORS))
        for name in radars:
            self.assertIn(f"[{name}]", sensors)
        for uid in ("wp_S-500_40n6_tel", "wp_S-500_77n6_tel"):
            unit = self.read[uid]
            self.assertIsNotNone(effective(f"ammunition/{unit.get('WeaponSystem1', 'Ammunition')}.ini"), uid)
            self.assertIn("mno_91n6e", unit.get("WeaponSystem1", "ExternalGuidingSystems").split(","))
            self.assertEqual(unit.get("WeaponSystem1", "NumberOfContainers"), "2")

    def test_the_j16_bomb_hangs_where_its_file_says(self):
        # The waiver in tools/check_weapon_employment.py counts on this patch.
        jet = effective("aircraft/plaaf_j-16.ini")
        group = jet.get("WeaponSystem1StrikePrecisionHeavy", "Station11").split("|")[1]
        text = (MODS / "3812111085" / "aircraft" / "plaaf_j-16.ini").read_text(encoding="utf-8-sig")
        self.assertRegex(text, rf"(?m)^{group}Positions=")

    def test_nothing_comes_from_the_replaced_files_alone(self):
        """A value both files set is one the game's own unit has, or a plain fact.

        Compared: every key this pack writes with the same value as the Workshop
        file, unless the game's base unit has it too. What is left has to be on
        the short list of facts: a squadron count, a round's id, the capacity
        (kept, so that a mission's or a career's aircraft still fit) and the
        launch delay every large base gets (integration/common/airbase.py)."""
        facts = {"Ammunition", "NumberOfContainers", "AircraftCapacity", "LaunchDelay"}
        for token, units in build_pack.REPLACES.items():
            for uid in units:
                theirs_file = MODS / token / "land_units" / f"{uid}.ini"
                if not theirs_file.is_file():
                    continue  # the item is no longer captured
                ours = (build_pack.OUT / "land_units" / f"{uid}.ini").read_text(encoding="utf-8")
                base = re.match(r"#!alias (land_units/\S+)", ours).group(1)
                game = set(LINE.findall((build_pack.GAME / base).read_text(encoding="utf-8-sig")))
                theirs = set(LINE.findall(theirs_file.read_text(encoding="utf-8-sig", errors="replace")))
                aircraft = {a for a, _ in build_pack.BASES.get(uid, {}).get("airgroup", ())}
                same = {(k, v) for k, v in set(LINE.findall(ours)) & theirs - game
                        if k not in facts and k not in aircraft}
                self.assertEqual(same, set(), uid)


if __name__ == "__main__":
    unittest.main()
