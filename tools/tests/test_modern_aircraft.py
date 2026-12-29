"""SEST Modern Aircraft: what the game assembles must carry the review.

integration/modern-aircraft/build_pack.py answers two things the collection
gets wrong on its own (another mod's `#!extend` list hiding a unit's loadouts,
altitude steps above the cruise altitude) and adds the reviewed flight data and
loadouts. These read every aircraft the way the game assembles it, every layer
INCLUDING the committed pack output, so they fail when a capture brings a new
patch the pack has not been rebuilt for, or when the build drifts from the
review data.
"""
import importlib.util
import re
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
PACK = ROOT / "integration" / "modern-aircraft"
sys.path.insert(0, str(ROOT / "integration"))
sys.path.insert(0, str(PACK))

from common.effective_ini import _ci_files, effective, layer_roots, parse, provider_of  # noqa: E402

# Several packs name their builder build_pack.py; load this one under its own
# name so test discovery never hands us another pack's cached module.
_spec = importlib.util.spec_from_file_location("modern_aircraft_build_pack", PACK / "build_pack.py")
build_pack = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(build_pack)
FLIGHT_DATA, LOADOUTS = build_pack.FLIGHT_DATA, build_pack.LOADOUTS

_CACHE = {}


def assembled(kind="aircraft"):
    """{relpath: Effective} for every unit of `kind`, all layers."""
    if kind not in _CACHE:
        rels = set()
        for r in layer_roots():
            for rel in _ci_files(str(r)):
                if rel.startswith(kind + "/") and rel.count("/") == 1 and \
                        not rel[:-4].endswith(build_pack.SKIP_SUFFIXES):
                    rels.add(rel)
        _CACHE[kind] = {rel: effective(rel) for rel in sorted(rels)}
    return _CACHE[kind]


class HiddenLoadouts(unittest.TestCase):
    def test_no_unit_loses_a_loadout_its_own_file_lists(self):
        hidden = []
        for kind in ("aircraft", "vessels"):
            for rel, eff in assembled(kind).items():
                if eff is None:
                    continue
                current = build_pack.split_list(eff.get("WeaponSystems", "AvailableLoadouts"))
                gone = [x for x in build_pack.own_list(eff) if x not in current]
                if gone:
                    by = provider_of(eff.set_by("WeaponSystems", "AvailableLoadouts"))
                    hidden.append(f"{rel}: {by} hides {gone}")
        self.assertEqual(hidden, [], "rebuild integration/modern-aircraft (build_all)")


class AltitudeSteps(unittest.TestCase):
    def test_no_mod_step_sits_above_cruise_or_ceiling(self):
        bad = []
        for rel, eff in assembled().items():
            if eff is None:
                continue
            alts = eff.get("Performance", "Altitudes")
            if not alts or provider_of(eff.set_by("Performance", "Altitudes")) == "_vanilla":
                continue
            cruise = build_pack.number(eff.get("Performance", "CruiseAltitude"), 37000.0)
            ceiling = build_pack.number(eff.get("Performance", "Ceiling"), 42000.0)
            steps = [int(float(x)) for x in build_pack.split_list(alts)]
            if any(s > cruise or s > ceiling for s in steps):
                bad.append(f"{rel}: {alts} (cruise {cruise:.0f}, ceiling {ceiling:.0f})")
        self.assertEqual(bad, [], "rebuild integration/modern-aircraft (build_all)")


class SupersonicCruise(unittest.TestCase):
    """The game works out an aircraft's drag from its cruise and top speeds. A
    supersonic cruise on dry thrust leaves so little drag that the aircraft
    cannot slow down behind a tanker: the B-21 overshot TEXACO for 45 minutes
    in the 25 December 2026 play test and held up everyone behind it."""

    def test_no_receiver_without_reheat_cruises_supersonic(self):
        num = lambda eff, key: build_pack.number(  # noqa: E731
            (eff.get("Performance", key) or "").split(",")[0], 0.0)
        bad = []
        for rel, eff in assembled().items():
            if eff is None or (eff.get("AerialRefueling", "ReceiverSystems") or "None") == "None":
                continue
            dry, wet = num(eff, "PerEngineMaxThrust"), num(eff, "PerEngineMaxAfterburnerThrust")
            cruise = num(eff, "SpeedAndRange_Cruise")
            # above 5 the key is in knots, not a Mach number
            if dry > 0 and wet <= 1.01 * dry and 1.0 < cruise < 5.0:
                bad.append(f"{rel}: cruise Mach {cruise} on {dry:.0f} N dry")
        self.assertEqual(bad, [], "correct it in review_data.FLIGHT_DATA")


class ReviewInEffect(unittest.TestCase):
    def test_flight_data_is_what_the_game_reads(self):
        for aid, spec in FLIGHT_DATA.items():
            eff = assembled().get(f"aircraft/{aid}.ini".lower())
            self.assertIsNotNone(eff, aid)
            for k, v in spec["set"].items():
                self.assertEqual(eff.get("Performance", k), v, f"{aid} {k}")
            if "ferry" in spec:
                self.assertTrue(eff.has_section("WeaponSystem1SEST_RatedRange")
                                or eff.has_section("WeaponSystem2SEST_RatedRange"), aid)

    def test_new_loadouts_are_listed_named_and_dated(self):
        names = {}
        lang = PACK / "SEST_Modern_Aircraft" / "language_en" / "loadout_names.ini"
        for sec, pairs in parse(lang):
            if sec == "LoadoutNames":
                names.update(pairs)
        for r in LOADOUTS:
            eff = assembled().get(f"aircraft/{r['aircraft']}.ini".lower())
            listed = build_pack.split_list(eff.get("WeaponSystems", "AvailableLoadouts"))
            self.assertIn(r["key"], listed, r["key"])
            self.assertTrue(any(eff.has_section(f"WeaponSystem{i}{r['key']}") for i in range(1, 9)),
                            r["key"])
            self.assertEqual(names.get(r["key"]), r["name"], r["key"])
            if r.get("year"):
                self.assertEqual(eff.get("WeaponSystems", f"LoadoutDate_{r['key']}"),
                                 str(r["year"]), r["key"])

    def test_no_section_name_adds_a_phantom_empty_or_ferry(self):
        for p in (PACK / "SEST_Modern_Aircraft").rglob("*.ini"):
            for sec, _ in parse(p):
                if sec.startswith("WeaponSystem"):
                    self.assertFalse(re.search(r"Empty|Ferry", sec), f"{p.name} [{sec}]")

    def test_every_source_is_a_link(self):
        for spec in list(FLIGHT_DATA.values()) + LOADOUTS:
            self.assertTrue(spec.get("sources"), spec.get("key") or spec.get("why", "")[:40])
            for what, url in spec["sources"]:
                self.assertTrue(url.startswith("https://"), what)


if __name__ == "__main__":
    unittest.main()
