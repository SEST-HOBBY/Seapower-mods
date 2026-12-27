"""The F-47 (27 Dec 2026): the F-47 Aurora is fit for 2028 and is the only F-47
a player is offered, while careers and missions with the F-47A Talon still work."""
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
WORLD = ROOT / "integration/world-sandbox/SEST_World_Campaign"
CAMPAIGNS = (WORLD / "dynamic_campaigns/sest-world-regions-2028/campaign.json",
             WORLD / "legacy_campaigns/sest-world-sandbox/campaign.json")
AIR_BASE = "land_units/usa_airbase_6thGEN_variants.ini"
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


class OtherF47Tests(unittest.TestCase):
    def test_the_talon_is_the_only_other_f47(self):
        # A new F-47 in a Workshop update needs the owner's look as well.
        found = {p.stem for p in (ROOT / "mods-source").glob("*/aircraft/*f*47*.ini")
                 if re.search(r"f[-_]?47", p.stem) and not re.search(r"_(squadrons|variants|loadouts)$", p.stem)}
        self.assertEqual(found, {NEW, OLD})

    def test_the_talon_is_hidden_and_still_loads(self):
        talon = effective(f"aircraft/{OLD}.ini")
        hidden = {x.strip() for x in talon.get("General", "HideIn").split(",")}
        self.assertEqual(hidden, {"Encyclopedia", "MissionEditor"})   # still recognised as a contact
        self.assertTrue(talon.get("WeaponSystems", "AvailableLoadouts"))
        self.assertIsNone(effective(f"aircraft/{NEW}.ini").get("General", "HideIn"))

    def test_the_air_base_flies_the_aurora(self):
        base = effective(AIR_BASE)
        for name, keys in base.data.items():
            if OLD in keys:
                order = list(keys)
                self.assertEqual((keys[OLD], keys[NEW]), ("Squadron1,0", "Squadron1,14"), name)
                # The game counts the aircraft written after CustomAirGroup only.
                self.assertLess(order.index("CustomAirGroup"), order.index(NEW), name)

    def test_the_campaigns_sell_the_aurora_and_still_price_the_talon(self):
        for path in CAMPAIGNS:
            world = json.loads(path.read_text(encoding="utf-8"))
            with self.subTest(campaign=path.parent.name):
                sold = [e["unit"] for e in world["catalogue"]]
                self.assertEqual((sold.count(NEW), sold.count(OLD)), (1, 0))
                self.assertFalse([f["name"] for f in world["forces"]
                                  if any(u.split(" ")[0] == OLD for u in f["units"])])
                self.assertEqual(world["values"][OLD], world["values"][NEW])


if __name__ == "__main__":
    unittest.main()
