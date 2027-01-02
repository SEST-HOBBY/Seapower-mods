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
sys.path[:0] = [str(HERE), str(ROOT / "integration/campaign"), str(ROOT / "integration"), str(ROOT / "tools"),
                str(ROOT / "integration/modern-aircraft")]
import build_dynamic_campaign as b  # noqa: E402
import check_weapon_employment  # noqa: E402
import own_aircraft  # noqa: E402
import pallet_carriers  # noqa: E402
import preflight  # noqa: E402
from common.effective_ini import effective  # noqa: E402

FAMM = ROOT / "mods-source/3849836588"
import review_data  # noqa: E402

UNPATCHED = {"usaf_c-17a_rd", "wp_il-76md", "usn_p-3c", "civ_b777_300er_ana"}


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
        self.assertEqual(without, set())

    def test_each_is_an_alias_sold_to_its_nation_at_its_base_unit_s_price(self):
        for uid, a in own_aircraft.OWN.items():
            text = (PACK / f"aircraft/{uid}.ini").read_text(encoding="utf-8")
            self.assertEqual(text, own_aircraft.unit_text(a))
            self.assertTrue(text.startswith(f"#!alias aircraft/{a['base']}.ini\n"))
            # An airliner has no loadouts.
            fits = (re.search(r"^AvailableLoadouts=([^\n#/]*)", b.text_of(a["base"]), re.M) or ["", ""])[1].strip().split(",")
            keys = a.get("keys", {})
            ours = keys.get("WeaponSystems", {}).get("AvailableLoadouts", fits[0])
            added = {s.removeprefix("WeaponSystem1") for s in keys if re.fullmatch(r"WeaponSystem1[A-Z]\w+", s)}
            # The fits MNO's review adds to the base unit come with its patch.
            added |= {r["key"] for r in review_data.LOADOUTS if r["aircraft"] == a["base"]}
            # The author's own Empty fit need not be on the author's list.
            self.assertLessEqual(set(ours.split(",")), set(fits) | added | {"Empty"})
            rows = [r for r in self.world["catalogue"] if r["unit"] == uid]
            self.assertEqual([r["nation"] for r in rows], [a["nation"]] if a.get("for_sale", True) else [])
            if "Role" not in keys.get("AI", {}):
                self.assertEqual(self.world["values"][uid], self.world["values"][a["base"]])
            self.assertIn(f"[{uid}]", (PACK / "language_en/aircraft_names.ini").read_text(encoding="utf-8"))

    def test_the_777_freighter_wears_our_paint_and_has_no_windows(self):
        a = own_aircraft.OWN["civ_b777_300ersf_kalitta"]
        folder, picture = a["livery"]
        self.assertEqual((PACK / folder / picture).read_bytes(), (HERE / "liveries" / picture).read_bytes())
        base = b.text_of(a["base"])
        # The game repaints the parts that have the unit's main material, so the cabin's glass must have it too.
        hull = re.search(r"^ResourcesMaterial=(\S+)", base, re.M)[1]
        self.assertEqual(a["keys"]["CabinPanes"], {"Material": hull})
        self.assertIn("\nMesh=CabinPanes\n", re.search(r"(?ms)^\[CabinPanes\].*?(?=^\[)", base)[0])

    def test_mno_s_patches_to_the_base_reach_the_alias(self):
        # The game reads an alias target as shipped, so each patch is needed under our id too.
        for uid, a in own_aircraft.OWN.items():
            patches = own_aircraft.base_patches(a["base"])
            # MNO patches every base today but these four, whose figures it leaves alone.
            if a["base"] not in UNPATCHED:
                self.assertTrue(patches, a["base"])
            ours = {p.name: p for p in (PACK / "aircraft_overwrite").glob(f"{uid}_SEST_*.ini")}
            self.assertEqual(set(ours), {p.name.replace(a["base"], uid, 1) for p in patches})
            for p in patches:
                mine = ours[p.name.replace(a["base"], uid, 1)].read_text(encoding="utf-8").split("\n")
                self.assertEqual(mine[0], f"#!extend aircraft/{uid}.ini")
                rest = p.read_text(encoding="utf-8").split("\n", 1)[1]
                self.assertEqual("\n".join(mine[2:]), own_aircraft.without_our_keys(rest, a.get("keys", {})))

    def test_a_copied_patch_does_not_undo_our_own_keys(self):
        # The game reads the patch first, and the first value of a key wins.
        patch = "# note\n\n[WeaponSystems]\nAvailableLoadouts=A,B\nLoadoutDate_B=2026\n[Performance]\nMaxG=2.5\n"
        ours = {"WeaponSystems": {"AvailableLoadouts": "A"}, "Performance": {"MaxG": "2.5"}}
        self.assertEqual(own_aircraft.without_our_keys(patch, ours),
                         patch.replace("AvailableLoadouts=A,B\n", ""))
        self.assertEqual(own_aircraft.without_our_keys(patch, {}), patch)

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

    def carriers(self):
        """Every carrier: (id, its keys, the author's text underneath)."""
        for uid, a in own_aircraft.OWN.items():
            if uid.endswith("_rd"):
                yield uid, a["keys"], b.text_of(a["base"])
        for uid, a in pallet_carriers.EXTENDED.items():
            yield uid, {**a["keys"], "WeaponSystems": {"AvailableLoadouts": ",".join(a["loadouts"])}}, \
                (FAMM / f"aircraft/{uid}.ini").read_text(encoding="utf-8-sig", errors="replace")

    def test_the_missile_carriers_drop_boxes_that_exist_at_places_that_exist(self):
        named = "".join(p.read_text(encoding="utf-8", errors="replace")
                        for p in (FAMM / "language_en/loadout_names.ini", PACK / "language_en/loadout_names.ini"))
        seen = set()
        for uid, keys, base in self.carriers():
            bay = keys.get("WeaponSystem1", {})
            system = re.search(r"(?ms)^\[WeaponSystem1\].*?(?=^\[)", base)[0]
            stations = int(bay.get("NumberOfStations") or re.search(r"^NumberOfStations=(\d+)", system, re.M)[1])
            for load in keys["WeaponSystems"]["AvailableLoadouts"].split(","):
                if load == "Empty":
                    continue
                with self.subTest(uid=uid, load=load):
                    # Exactly one name each: two mods naming one key would hide one of them.
                    self.assertEqual(len(re.findall(rf"^{load}=", named, re.M)), 1)
                    self.assertNotRegex(load, "Empty|Ferry")
                    fit = keys.get(f"WeaponSystem1{load}")
                    if fit is None:    # the author's own, unchanged
                        self.assertIn(f"\n[WeaponSystem1{load}]", base)
                        continue
                    for key, value in fit.items():
                        if not key.startswith("Station"):
                            continue
                        self.assertLessEqual(int(key[7:]), stations)
                        box, places = value.split("|")
                        self.assertTrue(f"{places}Positions" in bay or f"\n{places}Positions=" in system, places)
                        self.assertTrue((PACK / f"ammunition/{box}.ini").is_file()
                                        or (FAMM / f"ammunition/{box}.ini").is_file(), box)
                seen.add(uid)
            if uid in self.world["values"]:
                # The same class of aircraft as the FAMM mod's MC-130J, and priced like it.
                self.assertEqual(self.world["values"][uid], self.world["values"]["usaf_mc-130j_rd"], uid)
        self.assertEqual(len(seen), 9)

    def test_every_a400m_carrier_has_the_german_one_s_hold(self):
        bay = own_aircraft.OWN["ger_a400m_rd"]["keys"]["WeaponSystem1"]
        for uid in ("spa_a400m_rd", "fr_a400m_rd", "uk_a400m_rd"):
            for key in ("RD158Positions", "RD158HPositions"):
                self.assertEqual(own_aircraft.OWN[uid]["keys"]["WeaponSystem1"][key], bay[key])

    def test_the_mixed_pallets_stand_where_the_author_s_front_boxes_stand(self):
        for uid, key, count in (("usaf_c-17a_rd", "RD158x4", 2), ("usaf_mc-130j_rd", "RD158H", 1)):
            text = (FAMM / f"aircraft/{uid}.ini").read_text(encoding="utf-8-sig", errors="replace")
            places = re.search(rf"^{key}Positions=(\S+)", text, re.M)[1].split("|")
            ours = pallet_carriers.EXTENDED[uid]["keys"]["WeaponSystem1"]["RD158FrontPositions"]
            self.assertEqual(ours.split("|"), places[-count:])

    def test_the_author_s_carriers_keep_their_loadouts_and_squadrons(self):
        for uid, a in pallet_carriers.EXTENDED.items():
            text = (FAMM / f"aircraft/{uid}.ini").read_text(encoding="utf-8-sig", errors="replace")
            theirs = re.search(r"^AvailableLoadouts=(\S+)", text, re.M)[1].split(",")
            patch = (PACK / f"aircraft_overwrite/{uid}_pallets_SEST.ini").read_text(encoding="utf-8")
            self.assertEqual(re.search(r"^AvailableLoadouts=(\S+)", patch, re.M)[1].split(","),
                             theirs + a["loadouts"])
            squadrons = (FAMM / f"aircraft/{uid}_squadrons.ini").read_text(encoding="utf-8-sig", errors="replace")
            have = int(re.search(r"^NumberOfSquadrons=(\d+)", squadrons, re.M)[1])
            patch = (PACK / f"aircraft_overwrite/{uid}_squadrons_SEST.ini").read_text(encoding="utf-8")
            self.assertEqual([int(n) for n in re.findall(r"^\[Squadron(\d+)\]", patch, re.M)],
                             [*range(have + 1, have + 1 + len(a["squadrons"]))])

    def test_every_squadron_is_named_and_counted(self):
        names = (PACK / "language_en/aircraft_names.ini").read_text(encoding="utf-8")
        for uid, a in own_aircraft.OWN.items():
            text = (PACK / f"aircraft/{uid}_squadrons.ini").read_text(encoding="utf-8")
            count = 1 + len(a.get("squadrons", []))
            self.assertIn(f"\nNumberOfSquadrons={count}\n", text)
            self.assertEqual(len(re.findall(r"^\[Squadron\d+\]", text, re.M)), count)
            section = re.search(rf"(?ms)^\[{re.escape(uid)}\]\n.*?(?=^\[|\Z)", names)[0]
            self.assertEqual(len(re.findall(r"^Squadron\d+=", section, re.M)), count)

    def test_each_box_carries_what_its_missile_does(self):
        for uid, a in own_aircraft.OWN_ROUNDS.items():
            if "round" not in a:
                continue
            text = next((ROOT / "mods-source").glob(f"*/ammunition/{a['round']}.ini")).read_text(encoding="utf-8")
            keys = {k: v for section in a["keys"].values() for k, v in section.items()}

            def of(key):
                found = re.search(rf"^{key}=([^\s/]+)", text, re.M)
                return found and found[1]
            for key in ("MinLaunchRange", "MaxLaunchRange", "LandAttackCapability"):
                self.assertEqual(of(key), keys.get(key), f"{uid} {key}")
            # Ships only: then the box under it may not say otherwise.
            if of("LandAttackCapability") is None:
                self.assertEqual(a["base"], pallet_carriers.SHIP_BOX)
            count = 2 * int(keys.get("Submunition1Count", 3))
            self.assertEqual(float(keys["Mass"]), count * float(of("Mass")) + 612, uid)
            self.assertEqual(int(keys["AmmoPoints"]), count * int(of("AmmoPoints")) + 500, uid)
            # A box still above its descent distance would never start down.
            self.assertGreaterEqual(float(keys.get("SeaSkimmingStartDistToTarget", 600)), float(of("MaxLaunchRange")))

    def test_what_the_game_reads_offers_the_european_fits(self):
        """Every European fit, as the game assembles the aircraft: on the list, named, and
        made of rounds, racks and stations that exist. The game reads patches first, so a
        list in one of them would hide ours."""
        names = (PACK / "language_en/loadout_names.ini").read_text(encoding="utf-8")
        seen = set()
        for uid, a in own_aircraft.OWN.items():
            eff = effective(f"aircraft/{uid}.ini")
            listed = (eff.get("WeaponSystems", "AvailableLoadouts") or "").split(",")
            wanted = a.get("keys", {}).get("WeaponSystems", {}).get("AvailableLoadouts")
            if wanted:
                self.assertEqual(listed, wanted.split(","), uid)
            for fit in (f for f in listed if f.startswith("MNO_EU_")):
                seen.add(fit)
                self.assertIn(f"\n{fit}=", names)
                for n in (1, 2):
                    table = eff.data[f"WeaponSystem{n}"]
                    for key, value in eff.data.get(f"WeaponSystem{n}{fit}", {}).items():
                        if not re.fullmatch(r"Station\d+", key):
                            continue
                        store, _, rack = value.partition("|")
                        self.assertIn(key, table, f"{uid} {fit}")
                        if rack:
                            self.assertIn(f"{rack}Positions", table, f"{uid} {fit}")
                        if not store.startswith("DateBased_"):
                            self.assertIsNotNone(effective(f"ammunition/{store}.ini"), store)
        self.assertEqual(seen, set(own_aircraft.LOADOUTS_EUROPE))

    def test_the_german_tornado_keeps_clear_of_cluster_munitions(self):
        fits = effective("aircraft/ger_tornado_ids.ini").get("WeaponSystems", "AvailableLoadouts").split(",")
        self.assertIn("MNO_EU_TornadoTaurus", fits)
        self.assertFalse({"AntiArmor", "AntiRunway"} & set(fits))

    def test_the_checkers_read_an_alias_with_its_base(self):
        """The base of the German Tornado ends without a newline, which hid our first section
        from the weapon check; the F-35B's by-year AMRAAM is declared in the base file only."""
        text = check_weapon_employment.unit_txt(PACK / "aircraft/ger_tornado_ids.ini")
        self.assertIn("1MNO_EU_TornadoTaurus", dict(check_weapon_employment.weapon_blocks(text)))
        text = (PACK / "aircraft/raf_f-35b.ini").read_text(encoding="utf-8")
        self.assertIn("DateBased_AMRAAM=", preflight.alias_bases(text))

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
            p.stem.lower() for p in (ROOT / "mods-source/_vanilla/original/ammunition").glob("*.ini")} | {
            p.stem.lower() for p in (ROOT / "integration/f-35c-jatm/SEST_F-35C_JATM/ammunition").glob("*.ini")} | set(
            own_aircraft.OWN_ROUNDS)
        for uid, a in own_aircraft.OWN.items():
            keys = a.get("keys", {})
            for name, fit in keys.items():
                m = re.fullmatch(r"WeaponSystem(\d)([A-Z]\w+)", name)
                if not m:
                    continue
                base = re.search(rf"^\[WeaponSystem{m[1]}\].*?(?=^\[)", b.text_of(a["base"]), re.M | re.S)
                table = (base[0] if base else "") + "".join(
                    f"\n{k}=" for k in {**review_data.UNIT_KEYS.get(a["base"], {"keys": {}})["keys"].get(
                        f"WeaponSystem{m[1]}", {}), **keys.get(f"WeaponSystem{m[1]}", {})})
                for key, value in fit.items():
                    if key.startswith("Station"):
                        if not value:               # a station emptied (the Wildcat's sonobuoys)
                            self.assertIn(f"\n{key}=", table, f"{uid} {name}")
                            continue
                        store, _, rack = value.partition("|")
                        stores = [store]
                        if store.startswith("DateBased_"):    # the author's rounds by year, listed in the base file
                            by_year = re.search(rf"^{store}=(\S+)", b.text_of(a["base"]), re.M)
                            self.assertIsNotNone(by_year, f"{uid} {name}: {store}")
                            stores = [part.split(",")[1] for part in by_year[1].split("|")]
                        for one in stores:
                            self.assertIn(one.lower(), rounds, f"{uid} {name}")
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

    def test_bandar_abbas(self):
        units = [u for f in self.world["forces"] if f["base"] == "ops_irn_bandar_abbas_air" for u in f["units"]]
        self.assertEqual(units, ["ir_p-3f x2"])
        # No source gives the P-3F an anti-ship missile, so none is on offer.
        self.assertEqual(own_aircraft.OWN["ir_p-3f"]["keys"]["WeaponSystems"]["AvailableLoadouts"], "Empty,Ferry,ASW")


if __name__ == "__main__":
    unittest.main()
