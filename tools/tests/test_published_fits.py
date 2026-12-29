"""The aircraft's loadouts as a player of the published MNO gets them.

The published MNO is not integration/dist: the edition (integration/edition)
leaves out the retired RAAF F-35A component and carries its own weapon names.
The other tests read the packs with that component in place, so seven partner
F-35As and Australia's own passed here and flew empty in the game (a player's
report, 28 December 2026).
"""
import json
import re
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ROOT / "integration/world-sandbox"), str(ROOT / "integration/edition"), str(ROOT / "integration")]
import own_aircraft  # noqa: E402
import refresh_names  # noqa: E402
from common.effective_ini import effective, layer_roots, parse  # noqa: E402

RETIRED = (ROOT / "integration/raaf-f-35a-jatm/SEST_RAAF_F-35A_JATM",)
OMITTED = {f["path"] for f in json.loads((ROOT / "integration/edition/gpt-20261130/content-audit.json")
                                         .read_text(encoding="utf-8"))["files"] if f["action"] == "omit"}
F35A = sorted(uid for uid in own_aircraft.OWN if uid.endswith("_f-35a")) + ["raaf_f-35a", "raaf_f-35a_blk4"]
# Drawn on the wing or in the bay; the authors give these racks no name.
NAMELESS = {"usn_gbu-39_quad"}


def published(relpath):
    return effective(relpath, exclude=RETIRED)


def names():
    out = {}
    for root in layer_roots(RETIRED):
        if root.is_relative_to(ROOT / "integration"):
            continue
        for path in (root / "language_en").glob("ammunition_names*.ini"):
            for section, pairs in parse(path):
                if section == "AmmunitionNames":
                    out.update({k.lower(): v for k, v in pairs})
    for section, pairs in parse(refresh_names.OVERRIDE):
        out.update({k.lower(): v for k, v in pairs})
    return out


class PublishedFitsTests(unittest.TestCase):
    def fits(self, uid):
        """(fit, system, station, value) of every store on the aircraft's list; fails on an empty fit."""
        eff = published(f"aircraft/{uid}.ini")
        for fit in (f.strip() for f in eff.get("WeaponSystems", "AvailableLoadouts").split(",")):
            if fit in ("Empty", "Ferry"):
                continue
            stores = [(fit, n, key, value) for n in range(1, int(eff.get("WeaponSystems", "NumberOfWeaponSystems")) + 1)
                      for key, value in eff.data.get(f"WeaponSystem{n}{fit}", {}).items()
                      if re.fullmatch(r"Station\d+", key) and value]
            self.assertTrue(stores, f"{uid} {fit} loads empty")
            yield from ((eff, *s) for s in stores)

    def test_every_f_35a_fit_hangs_named_rounds_on_places_that_exist(self):
        self.assertEqual(len(F35A), 9)
        named = names()
        for uid in F35A:
            for eff, fit, n, key, value in self.fits(uid):
                with self.subTest(uid=uid, fit=fit, system=n, station=key):
                    system = f"WeaponSystem{n}"
                    self.assertEqual(eff.get(system, "Type"), "Hardpoint")
                    self.assertTrue(eff.get(system, key))
                    self.assertLessEqual(int(key[7:]), int(eff.get(system, "NumberOfStations")))
                    store, _, place = value.partition("|")
                    if place:
                        self.assertTrue(eff.get(system, f"{place}Positions"), place)
                    rounds = [store]
                    if store.startswith("DateBased_"):
                        rounds = [part.split(",")[1] for part in eff.get("WeaponSystems", store).split("|")]
                    for one in rounds:
                        self.assertIsNotNone(published(f"ammunition/{one}.ini"), one)
                        self.assertTrue(one.lower() in named or one in NAMELESS, f"{one} has no name")

    def test_the_pylons_that_carry_a_store_are_shown(self):
        pylon = {"Station1": "pyl_l", "Station2": "pyl_r", "Station3": "middel_wing_pylon_left",
                 "Station4": "middel_wing_pylon_right", "Station5": "inner_wing_pylon_left",
                 "Station6": "inner_wing_pylon_right"}
        for uid in F35A[:7]:
            for eff, fit, n, key, _ in self.fits(uid):
                if n == 4:
                    hidden = eff.get(f"WeaponSystem1{fit}", "SubModelsToHide", "").split(",")
                    self.assertNotIn(pylon[key], hidden, f"{uid} {fit}")

    def test_no_aircraft_of_ours_stands_on_a_file_the_edition_leaves_out(self):
        for uid, a in own_aircraft.OWN.items():
            self.assertNotIn(f"aircraft/{a['base']}.ini", OMITTED, uid)
            if "livery" in a:
                self.assertNotIn("".join(a["livery"]), OMITTED, uid)

    def test_the_edition_names_every_round_mno_adds(self):
        self.assertFalse(refresh_names.stale(), "run integration/edition/refresh_names.py")
        named = names()
        for one in own_aircraft.OWN_ROUNDS:
            self.assertIn(one.lower(), named)


if __name__ == "__main__":
    unittest.main()
