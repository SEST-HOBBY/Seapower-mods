"""The Australian, Japanese and South Korean fits (27 Dec 2026) and the partner fits
added after them (SLAM-ER, GBU-54, HACM, Rudram-1, Algeria), read the way the
game assembles each aircraft: the unit file or alias with every patch to it."""
import re
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ROOT / "integration"), str(ROOT / "integration/modern-aircraft"),
                str(ROOT / "integration/world-sandbox")]
import own_aircraft  # noqa: E402
import own_pacific  # noqa: E402
import review_europe  # noqa: E402
import review_pacific  # noqa: E402
from common.effective_ini import effective, parse  # noqa: E402

# Maximum take-off weights in kg, from each type's Wikipedia article.
MTOW = {"raaf_fa-18f": 29937, "raaf_ea-18g_2026": 29937, "raaf_f-35a": 31751, "raaf_f-35a_blk4": 31751,
        "raaf_p8": 85820, "jasdf_f-35a": 31751, "jasdf_f-15jsi": 30844, "jp_f-2a_adtw": 22100,
        "jasdf_f-15j_peaceeagle": 30844, "tuaf_f-16c": 19187, "ger_tornado_ids": 28000, "ind_su-30mki": 38800,
        "alg_su-30mka": 38800, "alg_su-57e": 35000,
        "rok_f15k": 36741, "rok_f15k_plus": 36741, "rok_kf21": 25600, "rok_kf21_blk2": 25600}
# Fits outside own_pacific.py and review_pacific.py, and the rounds that came with them.
LATER = [("ger_tornado_ids", "MNO_EU_TornadoLJDAM"), ("ind_su-30mki", "SEADRudram"), ("alg_su-57e", "AirToAir"),
         ("alg_su-57e", "StrikeKh69"), *[("alg_su-30mka", k) for k in ("AirToAir", "SEAD", "Strike", "AntiShipHeavy")],
         *[(r["aircraft"], r["key"]) for r in review_europe.LOADOUTS_EUROPE if r["aircraft"] == "tuaf_f-16c"]]
LATER_ROUNDS = ("mno_rudram_1", "mno_kh-69")
STORE = re.compile(r"Station(\d+)$")


def number(text):
    return float(re.match(r"[\d.]+", (text or "0").strip() or "0")[0])


def fits():
    """(aircraft, loadout) for each fit of ours."""
    out = [(r["aircraft"], r["key"]) for r in review_pacific.LOADOUTS]
    for uid, a in own_pacific.OWN.items():
        out += [(uid, key) for key in a["keys"]["WeaponSystems"]["AvailableLoadouts"].split(",")]
    return out + LATER


def sections(unit, loadout):
    for i in range(1, 9):
        if unit.has_section(f"WeaponSystem{i}{loadout}"):
            yield f"WeaponSystem{i}", unit.data[f"WeaponSystem{i}{loadout}"]


def mass(store):
    """A store's mass, a container's with what it holds."""
    round_ = effective(f"ammunition/{store}.ini")
    held = round_.get("Ammunition", "Ammunition")
    return number(round_.get("General", "Mass")) + (
        number(round_.get("Ammunition", "NumberOfAttachments")) * mass(held) if held else 0)


class PacificLoadoutTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.units = {uid: effective(f"aircraft/{uid}.ini") for uid in {uid for uid, _ in fits()}}

    def stores(self, uid, loadout):
        """(hardpoint section, station, store, rack), a dated store at its 2028 choice."""
        unit = self.units[uid]
        for system, table in sections(unit, loadout):
            for key, value in table.items():
                station = STORE.match(key)
                if not station or not value.strip():
                    continue
                store, _, rack = (part.strip() for part in value.partition("|"))
                if store.startswith("DateBased_"):
                    choices = [c.split(",") for c in unit.get("WeaponSystems", store).split("|")]
                    store = [name.strip() for year, name in choices if int(year) <= 2028][-1]
                yield system, int(station[1]), store, rack

    def test_the_game_offers_every_fit(self):
        for uid, loadout in fits():
            listed = self.units[uid].get("WeaponSystems", "AvailableLoadouts").split(",")
            self.assertIn(loadout, [x.strip() for x in listed], uid)
            self.assertTrue([*sections(self.units[uid], loadout)], f"{uid} {loadout}")

    def test_an_own_flag_aircraft_offers_only_its_own_list(self):
        # Japan has not ordered the LRASM or the AIM-260 that its F-35A's Australian base carries.
        for uid, a in own_pacific.OWN.items():
            self.assertEqual(self.units[uid].get("WeaponSystems", "AvailableLoadouts"),
                             a["keys"]["WeaponSystems"]["AvailableLoadouts"], uid)

    def test_every_store_exists_and_hangs_somewhere(self):
        for uid, loadout in fits():
            unit = self.units[uid]
            for system, station, store, rack in self.stores(uid, loadout):
                where = f"{uid} {loadout} {system} Station{station}={store}|{rack}"
                self.assertIsNotNone(effective(f"ammunition/{store}.ini"), where)
                self.assertLessEqual(station, number(unit.get(system, "NumberOfStations")), where)
                self.assertTrue(unit.get(system, f"Station{station}"), where)
                if rack:
                    self.assertTrue(unit.get(system, f"{rack}Positions"), where)

    def test_the_guidance_sensors_exist(self):
        for uid, unit in self.units.items():
            fitted = number(unit.get("SensorSystems", "NumberOfSensorSystems"))
            for system in [s for s in unit.data if re.fullmatch(r"WeaponSystem\d+", s)]:
                for sensor in re.findall(r"SensorSystem(\d+)", unit.get(system, "AssociatedSensors") or ""):
                    self.assertLessEqual(int(sensor), fitted, f"{uid} {system}")
                    self.assertTrue(unit.get(f"SensorSystem{sensor}", "SystemName"), f"{uid} SensorSystem{sensor}")

    def test_a_cruise_missile_is_guided_beyond_the_radar(self):
        for uid, loadout in fits():
            for system, _, store, _ in self.stores(uid, loadout):
                if number(effective(f"ammunition/{store}.ini").get("Guidance", "MaxLaunchRange")) < 250:
                    continue
                sensors = re.findall(r"SensorSystem\d+", self.units[uid].get(system, "AssociatedSensors") or "")
                self.assertTrue({"GPS_Receiver", "GPS_Link"} & {self.units[uid].get(s, "SystemName") for s in sensors},
                                f"{uid} {loadout} {store}")

    def test_a_laser_guided_bomb_has_a_designator(self):
        # In a sensor of the aircraft tied to the hardpoint, or in a pod hung on it.
        for uid, loadout in fits():
            stores = [*self.stores(uid, loadout)]
            for system, _, store, _ in stores:
                if effective(f"ammunition/{store}.ini").get("Guidance", "GuidanceType") != "5":
                    continue
                unit = self.units[uid]
                marks = {unit.get(s, "Type") for s in
                         re.findall(r"SensorSystem\d+", unit.get(system, "AssociatedSensors") or "")}
                marks |= {effective(f"ammunition/{s}.ini").get("SensorSystem1", "Type") for _, _, s, _ in stores}
                self.assertIn("LaserDesignator", marks, f"{uid} {loadout} {store}")

    def test_the_rounds_of_ours_need_no_guidance_channel_their_carriers_lack(self):
        # Only midcourse modes 1 to 3 ask the launching aircraft for a channel.
        for ours in ("mno_agm-84h", "mno_hacm", "mno_kh-69", "mno_rudram_1", "mno_jp_aam5"):
            mode = effective(f"ammunition/{ours}.ini").get("Guidance", "MidCourseCorrection") or "0"
            self.assertIn(mode, ("0", "4"), ours)

    def test_no_fit_is_over_the_maximum_take_off_weight_with_half_fuel(self):
        for uid, loadout in fits():
            unit = self.units[uid]
            weight = number(unit.get("Performance", "EmptyMass")) + number(unit.get("Performance", "MaxFuel")) / 2 + sum(
                mass(store) for _, _, store, _ in self.stores(uid, loadout))
            self.assertLessEqual(weight, MTOW[uid], f"{uid} {loadout}")

    def test_every_fit_and_round_has_a_name(self):
        packs = ROOT / "integration"
        names = {k for f in (packs / "world-sandbox/SEST_World_Campaign/language_en/loadout_names.ini",
                             packs / "modern-aircraft/SEST_Modern_Aircraft/language_en/loadout_names.ini")
                 for _, pairs in parse(f) for k, _ in pairs}
        self.assertLessEqual({k for _, k in fits() if k.startswith("MNO_")} | {"SEADRudram", "StrikeKh69"}, names)
        rounds = (packs / "world-sandbox/SEST_World_Campaign/language_en/ammunition_names.ini").read_text(encoding="utf-8")
        for ours in (*own_pacific.OWN_ROUNDS, *LATER_ROUNDS):
            self.assertIn(f"\n{ours}=", rounds)


if __name__ == "__main__":
    unittest.main()
