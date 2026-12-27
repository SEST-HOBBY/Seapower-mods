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
sys.path[:0] = [str(HERE), str(ROOT / "integration/campaign"), str(ROOT / "integration"), str(ROOT / "tools")]
import build_dynamic_campaign as b  # noqa: E402
import check_weapon_employment  # noqa: E402
import own_aircraft  # noqa: E402
import preflight  # noqa: E402
from common.effective_ini import effective  # noqa: E402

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
            text = next((ROOT / "mods-source").glob(f"*/ammunition/{a['round']}.ini")).read_text(encoding="utf-8")
            for key in ("MinLaunchRange", "MaxLaunchRange", "LandAttackCapability"):
                ours = next(k[key] for k in a["keys"].values() if key in k)
                self.assertEqual(re.search(rf"^{key}=([^\s/]+)", text, re.M)[1], ours, key)

    def test_what_the_game_reads_offers_the_european_fits(self):
        """Every European fit, as the game assembles the aircraft: on the list, named, and
        made of rounds, racks and stations that exist. The game reads patches first, so a
        list in one of them would hide ours."""
        names = (PACK / "language_en/loadout_names.ini").read_text(encoding="utf-8")
        seen = set()
        for uid, a in own_aircraft.OWN.items():
            eff = effective(f"aircraft/{uid}.ini")
            listed = eff.get("WeaponSystems", "AvailableLoadouts").split(",")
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

    def test_nordholz(self):
        units = [u for f in self.world["forces"] if f["base"] == "ops_deu_nordholz" for u in f["units"]]
        self.assertEqual(units, ["ger_p-8a x6", "de_nh90 x4"])


if __name__ == "__main__":
    unittest.main()
