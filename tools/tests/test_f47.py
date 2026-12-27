"""The F-47 (27 Dec 2026): the F-47 Aurora is fit for 2028 and is the only F-47
a player is offered, with MNO's F/A-47, the same aircraft for carriers. The
F-47A Talon and the F/A-38A Specter are out of sight, while careers and missions
that have one still work."""
import json
import re
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ROOT / "integration"), str(ROOT / "integration/modern-aircraft"),
                str(ROOT / "integration/world-sandbox")]
import own_us_navy  # noqa: E402
import review_f47  # noqa: E402
from common.effective_ini import effective  # noqa: E402

NEW, OLD, NAVY = review_f47.UNIT, "usaf_f_47", "usn_fa_47"
# Each hidden jet, what flies in its place, and the air groups that carried it.
HIDDEN = {OLD: NEW, "usn_fa_xx": NAVY}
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
    UNIT, NAMES = NEW, ROOT / "integration/modern-aircraft/SEST_Modern_Aircraft/language_en/aircraft_names.ini"

    @classmethod
    def setUpClass(cls):
        cls.unit = effective(f"aircraft/{cls.UNIT}.ini")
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
        names = re.search(rf"(?ms)^\[{self.UNIT}\]\n(.*?)(?=^\[|\Z)", self.NAMES.read_text(encoding="utf-8-sig"))[1]
        self.assertIn("DefaultDescription=", names)
        squadrons = effective(f"aircraft/{self.UNIT}_squadrons.ini")
        for section in squadrons.data:
            if re.fullmatch(r"Squadron\d+", section):
                # The author's squadrons have a text each, which would hide a new default one.
                self.assertRegex(names, rf"(?m)^{section}{'Description' if self.UNIT == NEW else ''}=")


class CarrierAuroraTests(AuroraTests):
    """The F/A-47: the tests above, and what a carrier asks for."""
    UNIT, NAMES = NAVY, WORLD / "language_en/aircraft_names.ini"

    def test_it_is_the_same_model(self):
        self.assertEqual(own_us_navy.OWN[NAVY]["base"], NEW)
        changed = {key for keys in own_us_navy.OWN[NAVY]["keys"].values() for key in keys}
        self.assertFalse([key for key in changed if re.search(r"Resources|Mesh|Material|Animation|Scale", key)])

    def test_it_works_from_a_carrier_and_the_air_force_s_does_not(self):
        land = effective(f"aircraft/{NEW}.ini")
        self.assertEqual((self.unit.get("General", "CarrierCapable"), land.get("General", "CarrierCapable")),
                         ("True", "False"))
        # The point brought down on the wires: under the tail, level with the wheels, inside the 21.7 m of the model.
        wheels, hook = (place(self.unit.get("General", key)) for key in ("GroundPivot", "LandingPivot"))
        self.assertAlmostEqual(hook[1], wheels[1], places=2)
        self.assertTrue(3 < wheels[2] - hook[2] < 6, wheels[2] - hook[2])
        self.assertGreater(hook[2], -0.1369 * METRES)
        # The game folds only wings the model can fold: it has to fit unfolded, as an F-14 with its wings spread does.
        tomcat = effective("aircraft/usn_f-14a.ini")
        for key in ("WingSpan", "StallSpeed"):
            self.assertLessEqual(float(self.unit.get("Performance", key)), float(tomcat.get("Performance", key)), key)

    def test_a_carrier_costs_weight_and_range(self):
        land = effective(f"aircraft/{NEW}.ini")
        self.assertGreater(float(self.unit.get("Performance", "EmptyMass")),
                           float(land.get("Performance", "EmptyMass")))
        ours, theirs = (float(u.get("Performance", "SpeedAndRange_Cruise").split(",")[1]) for u in (self.unit, land))
        self.assertLess(ours, theirs)

    def test_the_navy_s_tankers_can_fuel_it(self):
        self.assertIn("ProbeAndDrogue", self.unit.get("AerialRefueling", "ReceiverSystems").split(","))
        self.assertTrue(self.unit.get("AerialRefueling", "ProbeTip"))

    def test_it_carries_the_navy_s_weapons(self):
        carried = {store for loadout in self.loadouts for _, _, store, _ in self.stores(loadout)}
        self.assertFalse(carried & {"usn_siaw", "usn_gbu-31v1"})     # the Air Force's
        self.assertLessEqual({"usn_agm-158c-3", "usn_agm-88g", "usn_gbu-31v2", "usn_aim-260", "usn_aim-9x"}, carried)
        named = (WORLD / "language_en/loadout_names.ini").read_text(encoding="utf-8")
        self.assertIn("\nMNO_FA47_AARGM=", named)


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

    def test_the_editor_s_hangar_menu_leaves_the_hidden_jets_out(self):
        # That menu does not ask HideIn; MNO Runtime does (EditorHangarList.cs).
        for ini in ("runtime-fixes", "campaign/SEST_Campaign/plugins"):
            lines = (ROOT / "integration" / ini / "sest_runtime.ini").read_text(encoding="utf-8").splitlines()
            self.assertEqual(lines.count("EditorHangarList=1"), 1, ini)
        mod = (ROOT / "integration/beta-feature-parity/runtime/RuntimeFixesMod.cs").read_text(encoding="utf-8")
        self.assertEqual(mod.count('EditorHangarList.Start(assembly, Policy.TextOption(lines, "EditorHangarList", "1") == "1");'), 1)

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
