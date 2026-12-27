"""GCO's own-flag aircraft (integration/world-sandbox/own_aircraft.py) and the
air base starts that need them.

An air base start's first order covers a lane, and Dynamic Campaign Mod counts
only fixed-wing aircraft with the MPA or ASW role for it: a nation whose
catalogue has none begins without an order.
"""
import json
import re
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
HERE = ROOT / "integration/world-sandbox"
PACK = HERE / "SEST_World_Campaign"
sys.path[:0] = [str(HERE), str(ROOT / "integration/campaign")]
import build_dynamic_campaign as b  # noqa: E402
import own_aircraft  # noqa: E402

# No Iranian patrol aircraft in the collection's catalogue yet (found 27 Dec 2026).
KNOWN_WITHOUT = {"gco_ir_bandar_abbas"}


def patrols(uid):
    return b.bp.unit_type(uid) != "Helicopter" and bool({"MPA", "ASW"} & set(re.split(
        r"\s*,\s*", (re.search(r"^\s*Role\s*=\s*([^\n/]+)", b.text_of(uid), re.M) or ["", ""])[1].strip())))


class OwnAircraftTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.world = json.loads((PACK / "dynamic_campaigns/sest-world-regions-2028/campaign.json")
                               .read_text(encoding="utf-8"))

    def test_every_air_start_can_do_its_first_order(self):
        without = set()
        for s in self.world["careerStarts"]["starts"]:
            if s["kind"] == "air" and not any(
                    r.get("aircraft") and r["nation"] in s["nations"] and patrols(r["unit"])
                    for r in self.world["catalogue"]):
                without.add(s["id"])
        self.assertEqual(without, KNOWN_WITHOUT)

    def test_each_is_an_alias_sold_to_its_nation_at_its_base_unit_s_price(self):
        for uid, a in own_aircraft.OWN.items():
            text = (PACK / f"aircraft/{uid}.ini").read_text(encoding="utf-8")
            self.assertEqual(text, own_aircraft.unit_text(a))
            self.assertTrue(text.startswith(f"#!alias aircraft/{a['base']}.ini\n"))
            fits = re.search(r"^AvailableLoadouts=([^\n#/]*)", b.text_of(a["base"]), re.M)[1].strip().split(",")
            keys = a.get("keys", {})
            ours = keys.get("WeaponSystems", {}).get("AvailableLoadouts", fits[0])
            added = {s.removeprefix("WeaponSystem1") for s in keys if re.fullmatch(r"WeaponSystem1[A-Z]\w+", s)}
            # The author's own Empty fit need not be on the author's list.
            self.assertLessEqual(set(ours.split(",")), set(fits) | added | {"Empty"})
            rows = [r for r in self.world["catalogue"] if r["unit"] == uid]
            self.assertEqual([r["nation"] for r in rows], [a["nation"]])
            if "Role" not in keys.get("AI", {}):
                self.assertEqual(self.world["values"][uid], self.world["values"][a["base"]])
            self.assertIn(f"[{uid}]", (PACK / "language_en/aircraft_names.ini").read_text(encoding="utf-8"))

    def test_mno_s_patches_to_the_base_reach_the_alias(self):
        # The game reads an alias target as shipped, so each patch is needed under our id too.
        for uid, a in own_aircraft.OWN.items():
            patches = own_aircraft.base_patches(a["base"])
            self.assertTrue(patches, a["base"])
            ours = {p.name: p for p in (PACK / "aircraft_overwrite").glob(f"{uid}_SEST_*.ini")}
            self.assertEqual(set(ours), {p.name.replace(a["base"], uid, 1) for p in patches})
            for p in patches:
                mine = ours[p.name.replace(a["base"], uid, 1)].read_text(encoding="utf-8").split("\n")
                self.assertEqual(mine[0], f"#!extend aircraft/{uid}.ini")
                self.assertEqual(mine[2:], p.read_text(encoding="utf-8").split("\n")[1:])

    def test_the_poseidon_takes_off_within_its_maximum_weight(self):
        patch = (PACK / "aircraft_overwrite/ger_p-8a_SEST_stat.ini").read_text(encoding="utf-8")
        empty = float(re.search(r"^EmptyMass=(\S+)", patch, re.M)[1])
        text = (PACK / "aircraft/ger_p-8a.ini").read_text(encoding="utf-8")
        fuel = float(re.search(r"^MaxFuel=(\S+)", text, re.M)[1])
        # Full tanks and weapons cannot be carried together on the real one either.
        self.assertLess(empty + fuel, 85820 * 1.15)
        self.assertIn("\nMaxG=2.5\n", text)

    def test_the_luftwaffe_s_strike_aircraft_are_for_sale_and_for_the_start(self):
        mine = {r["unit"] for r in self.world["catalogue"] if r["nation"] == "Germany" and r.get("aircraft")}
        self.assertLessEqual({"ger_p-8a", "ger_f-35a", "ger_tornado_ids", "ger_tornado_ecr",
                              "eu_ef2000_fgr4_late"}, mine)

    def test_the_missile_carrier_drops_boxes_that_exist_at_places_that_exist(self):
        a = own_aircraft.OWN["ger_a400m_rd"]
        bay = a["keys"]["WeaponSystem1"]
        loads = a["keys"]["WeaponSystems"]["AvailableLoadouts"].split(",")
        named = "".join(p.read_text(encoding="utf-8", errors="replace")
                        for p in [*(ROOT / "mods-source/3849836588/language_en").glob("loadout_names.ini"),
                                  PACK / "language_en/loadout_names.ini"])
        for load in loads[:-1]:
            box, places = a["keys"][f"WeaponSystem1{load}"]["Station1"].split("|")
            self.assertIn(f"{places}Positions", bay)
            self.assertIn(f"\n{load}=", named)
            self.assertTrue((PACK / f"ammunition/{box}.ini").is_file()
                            or (ROOT / f"mods-source/3849836588/ammunition/{box}.ini").is_file(), box)
        # The same class of aircraft as the FAMM mod's MC-130J, and priced like it.
        self.assertEqual(self.world["values"]["ger_a400m_rd"], self.world["values"]["usaf_mc-130j_rd"])

    def test_the_taurus_box_fires_no_farther_than_its_missile(self):
        for a in own_aircraft.OWN_ROUNDS.values():
            if "round" not in a:
                continue
            text = next((ROOT / "mods-source").glob(f"*/ammunition/{a['round']}.ini")).read_text(encoding="utf-8")
            for key in ("MinLaunchRange", "MaxLaunchRange", "LandAttackCapability"):
                ours = next(k[key] for k in a["keys"].values() if key in k)
                self.assertEqual(re.search(rf"^{key}=([^\s/]+)", text, re.M)[1], ours, key)

    def test_the_indian_missiles_reach_as_far_as_the_rounds_they_follow(self):
        def reach(rid):
            path = next((ROOT / "mods-source").glob(f"*/ammunition/{rid}.ini"))
            return float(re.search(r"^MaxLaunchRange=([\d.]+)", path.read_text(encoding="utf-8"), re.M)[1])
        for uid, a in own_aircraft.OWN_ROUNDS.items():
            if "same_range_as" in a:
                ours = a["keys"].get("Guidance", {}).get("MaxLaunchRange") or reach(a["base"])
                self.assertEqual(float(ours), reach(a["same_range_as"]), uid)
        # Iran's published 200 km, not the C-802AK's.
        self.assertEqual(own_aircraft.OWN_ROUNDS["mno_qader"]["keys"]["Guidance"]["MaxLaunchRange"], "108")

    def test_each_fit_of_ours_hangs_known_rounds_on_racks_and_stations_that_exist(self):
        rounds = {p.stem.lower() for p in (ROOT / "mods-source").glob("*/ammunition/*.ini")} | {
            p.stem.lower() for p in (ROOT / "mods-source/_vanilla/original/ammunition").glob("*.ini")} | set(
            own_aircraft.OWN_ROUNDS)
        for uid, a in own_aircraft.OWN.items():
            keys = a.get("keys", {})
            for name, fit in keys.items():
                m = re.fullmatch(r"WeaponSystem(\d)([A-Z]\w+)", name)
                if not m:
                    continue
                base = re.search(rf"^\[WeaponSystem{m[1]}\].*?(?=^\[)", b.text_of(a["base"]), re.M | re.S)
                table = (base[0] if base else "") + "".join(
                    f"\n{k}=" for k in keys.get(f"WeaponSystem{m[1]}", {}))
                for key, value in fit.items():
                    if key.startswith("Station"):
                        store, _, rack = value.partition("|")
                        self.assertIn(store.lower(), rounds, f"{uid} {name}")
                        self.assertIn(f"\n{key}=", table, f"{uid} {name}")
                        if rack:
                            self.assertIn(f"\n{rack}Positions=", table, f"{uid} {name}")

    def test_the_brahmos_is_carried_singly_and_leaves_the_aircraft_within_its_maximum_weight(self):
        keys = own_aircraft.OWN["ind_su-30mki"]["keys"]
        fit = [v.split("|")[0] for n in ("WeaponSystem1AntiShipBrahMos", "WeaponSystem2AntiShipBrahMos")
               for k, v in keys[n].items() if k.startswith("Station")]
        self.assertEqual(fit.count("mno_brahmos_a"), 1)
        mass = {"mno_brahmos_a": 2500, "su_aa-12_1": 190, "wp_aa-11": 105}
        fuel = float(re.search(r"^MaxFuel=([\d.]+)", b.text_of("wp_su-30sm"), re.M)[1])
        # The lower of the two published maximum take-off weights (milavia.net; 38,800 kg elsewhere).
        self.assertLess(float(keys["Performance"]["EmptyMass"]) + fuel + sum(mass[s] for s in fit), 34000)

    def test_the_tactics_school_is_a_second_squadron(self):
        text = (PACK / "aircraft/ind_su-30mki_squadrons.ini").read_text(encoding="utf-8")
        self.assertIn("NumberOfSquadrons=2\n", text)
        self.assertIn("[Squadron2]\n", text)
        names = (PACK / "language_en/aircraft_names.ini").read_text(encoding="utf-8")
        self.assertIn("\nSquadron2=Su-30MKI TACDE", names)

    def test_nations_that_had_no_modern_fighter_can_buy_one(self):
        for nation, uids in {"India": {"ind_su-30mki", "ind_mig-29upg", "ind_mig-29k"}, "Vietnam": {"vn_su-30mk2"},
                             "Indonesia": {"idn_su-30mk2"}, "Algeria": {"alg_su-35"}, "Iran": {"ir_su-35"},
                             "China": {"plaaf_su-30mkk_blue"}}.items():
            self.assertLessEqual(uids, {r["unit"] for r in self.world["catalogue"] if r["nation"] == nation})

    def test_nordholz(self):
        units = [u for f in self.world["forces"] if f["base"] == "ops_deu_nordholz" for u in f["units"]]
        self.assertEqual(units, ["ger_p-8a x6", "de_nh90 x4"])


if __name__ == "__main__":
    unittest.main()
