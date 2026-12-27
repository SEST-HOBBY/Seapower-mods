"""The F-47 (27 Dec 2026): the F-47 Aurora is fit for 2028 and is the only F-47
a player is offered. The F-47A Talon and the F/A-38A Specter are out of sight,
while careers and missions that have one still work."""
import json
import re
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ROOT / "integration"), str(ROOT / "integration/modern-aircraft")]
import review_f47  # noqa: E402
from common.effective_ini import effective  # noqa: E402

NEW, OLD = review_f47.UNIT, "usaf_f_47"
# Each hidden jet, what flies in its place, and the air groups that carried it.
HIDDEN = {OLD: NEW, "usn_fa_xx": "usn_f-35c"}
AIR_GROUPS = ("land_units/usa_airbase_6thGEN_variants.ini", "vessels/usn_cvn_united_states_late_variants.ini")
WORLD = ROOT / "integration/world-sandbox/SEST_World_Campaign"
CAMPAIGNS = (WORLD / "dynamic_campaigns/sest-world-regions-2028/campaign.json",
             WORLD / "legacy_campaigns/sest-world-sandbox/campaign.json")
BAYS = ("WeaponSystem1", "WeaponSystem3", "WeaponSystem4")
METRES = 67.2
# Half the room of the main bay in metres: the author's model, y at the doors and the roof.
HALF_WIDTH, HALF_LENGTH, DOORS, ROOF = 1.21, 2.9, -0.70, 0.13


def place(text):
    return [float(v) * METRES for v in text.split(",")]


class AuroraTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.unit = effective(f"aircraft/{NEW}.ini")
        cls.loadouts = [x.strip() for x in cls.unit.get("WeaponSystems", "AvailableLoadouts").split(",")
                        if x.strip() != "Empty"]

    def stores(self, loadout):
        """(bay, station, store, rack) of a loadout; a loadout has nothing outside the bays but fuel."""
        for bay in BAYS:
            for key, value in (self.unit.data.get(f"{bay}{loadout}") or {}).items():
                station = re.fullmatch(r"Station(\d+)", key)
                if station and value.strip():
                    store, _, rack = (part.strip() for part in value.partition("|"))
                    yield bay, int(station[1]), store, rack

    def test_every_loadout_carries_weapons_of_its_time(self):
        old = re.compile(r"aim-54|aim-7|aim-9m|agm-84|agm-88a|gbu-10|mk-82", re.I)
        self.assertGreaterEqual(len(self.loadouts), 9)
        for loadout in self.loadouts:
            carried = [store for _, _, store, _ in self.stores(loadout)]
            self.assertTrue(carried, loadout)
            self.assertFalse([store for store in carried if old.search(store)], loadout)
            for store in set(carried):
                self.assertTrue(effective(f"ammunition/{store}.ini").data, f"{loadout}: no mod ships {store}")

    def test_every_store_hangs_on_a_station_inside_its_bay(self):
        for loadout in self.loadouts:
            used = set()
            for bay, station, store, rack in self.stores(loadout):
                with self.subTest(loadout=loadout, bay=bay, station=station):
                    self.assertLessEqual(station, int(self.unit.get(bay, "NumberOfStations")))
                    self.assertNotIn((bay, station), used)
                    used.add((bay, station))
                    x, y, z = place(self.unit.get(bay, f"Station{station}"))
                    if bay == "WeaponSystem1":
                        half = float(effective(f"ammunition/{store}.ini").get("General", "Length", "0") or 0) / 2
                        self.assertLess(abs(x), HALF_WIDTH)
                        self.assertTrue(DOORS < y < ROOF, y)
                        self.assertLess(abs(z), HALF_LENGTH)
                        self.assertLessEqual(half, HALF_LENGTH, store)

    def test_left_and_right_carry_the_same(self):
        for loadout in self.loadouts:
            main = {s: store for bay, s, store, _ in self.stores(loadout) if bay == "WeaponSystem1"}
            for station, store in main.items():
                self.assertEqual(main.get(station + 1 if station % 2 else station - 1), store, f"{loadout} {station}")
            left, right = ([store for bay, _, store, _ in self.stores(loadout) if bay == b] for b in BAYS[1:])
            self.assertEqual(left, right, loadout)

    def test_the_figures_a_player_reads(self):
        get = self.unit.get
        self.assertGreater(float(get("General", "Length")), 0)
        # One step more stealth than the F-22 (Air Force chart, 13 May 2025).
        self.assertLess(float(get("SensorData", "RCS")), 0.0008)
        self.assertGreaterEqual(float(get("Performance", "MachLimit", "2")), 2)
        text = (ROOT / "integration/modern-aircraft/SEST_Modern_Aircraft/language_en/aircraft_names.ini"
                ).read_text(encoding="utf-8-sig")
        self.assertIn(f"[{NEW}]", text)
        squadrons = effective(f"aircraft/{NEW}_squadrons.ini")
        for section in squadrons.data:
            if re.fullmatch(r"Squadron\d+", section):
                self.assertIn(f"{section}Description=", text)


class HiddenJetTests(unittest.TestCase):
    def test_the_talon_is_the_only_other_f47(self):
        # A new F-47 in a Workshop update needs the owner's look as well.
        found = {p.stem for p in (ROOT / "mods-source").glob("*/aircraft/*f*47*.ini")
                 if re.search(r"f[-_]?47", p.stem) and not re.search(r"_(squadrons|variants|loadouts)$", p.stem)}
        self.assertEqual(found, {NEW, OLD})

    def test_a_hidden_jet_still_loads(self):
        for old, new in HIDDEN.items():
            with self.subTest(unit=old):
                unit = effective(f"aircraft/{old}.ini")
                hidden = {x.strip() for x in unit.get("General", "HideIn").split(",")}
                self.assertEqual(hidden, {"Encyclopedia", "MissionEditor"})   # still recognised as a contact
                self.assertTrue(unit.get("WeaponSystems", "AvailableLoadouts"))
                self.assertIsNone(effective(f"aircraft/{new}.ini").get("General", "HideIn"))

    def test_the_air_groups_fly_the_replacement(self):
        seen = set()
        for path in sorted((ROOT / "mods-source").glob("*/*/*_variants.ini")):
            if re.search("|".join(HIDDEN), path.read_text(encoding="utf-8-sig", errors="replace")):
                self.assertIn(f"{path.parent.name}/{path.name}", AIR_GROUPS, "another air group carries a hidden jet")
        for group in AIR_GROUPS:
            for section, keys in effective(group).data.items():
                for old, new in HIDDEN.items():
                    if old not in keys:
                        continue
                    with self.subTest(group=group, section=section):
                        seen.add(old)
                        self.assertEqual(keys[old], "Squadron1,0")
                        squadron, count = keys[new].split(",")
                        self.assertEqual(count, "14")
                        self.assertTrue(effective(f"aircraft/{new}_squadrons.ini").has_section(squadron))
                        # The game counts the aircraft written after CustomAirGroup only.
                        self.assertLess(list(keys).index("CustomAirGroup"), list(keys).index(new))
        self.assertEqual(seen, set(HIDDEN))

    def test_the_campaigns_do_not_sell_a_hidden_jet_and_still_price_it(self):
        for path in CAMPAIGNS:
            world = json.loads(path.read_text(encoding="utf-8"))
            sold = [e["unit"] for e in world["catalogue"]]
            for old, new in HIDDEN.items():
                with self.subTest(campaign=path.parent.name, unit=old):
                    self.assertEqual((sold.count(new), sold.count(old)), (1, 0))
                    self.assertFalse([f["name"] for f in world["forces"]
                                      if any(u.split(" ")[0] == old for u in f["units"])])
                    self.assertGreater(world["values"][old], 0)
            self.assertEqual(world["values"][OLD], world["values"][NEW])


if __name__ == "__main__":
    unittest.main()
