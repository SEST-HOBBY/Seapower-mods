"""Generated forces: the rules that sort units into force groups, the lists a
generation slot may draw from, and the scenarios built on them.

    python3 -m pytest tools/tests/test_generated_forces.py
"""
import importlib.util
import json
import re
import sys
import unittest
from collections import OrderedDict
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
HOME = ROOT / "integration" / "generated-forces"
MISSIONS = HOME / "missions"


def load(name):
    if name in sys.modules:
        return sys.modules[name]
    if str(HOME) not in sys.path:
        sys.path.insert(0, str(HOME))
    spec = importlib.util.spec_from_file_location(name, HOME / f"{name}.py")
    module = importlib.util.module_from_spec(spec)
    sys.modules[name] = module
    spec.loader.exec_module(module)
    return module


F = load("forces")
B = load("build_scenarios")
RULES = F.load_rules()


def unit(name, kind="Vessel", roles=("AAW",), variants=(("Variant1", "US", 2000, 0),), **more):
    return F.Unit(name, kind, roles=roles, variants=[F.Variant(*v) for v in variants], **more)


class Groups(unittest.TestCase):
    def test_every_group_names_roles_the_game_knows(self):
        self.assertEqual(len(RULES["groups"]), len({g["name"].lower() for g in RULES["groups"]}))
        for group in RULES["groups"]:
            for role in group["any"] + group.get("none", []):
                self.assertIn(role, F.ROLES, group["name"])

    def test_a_role_puts_a_unit_in_its_group(self):
        self.assertEqual(F.groups_of(RULES, unit("ddg", roles=("AAW", "ASuW")))[0], "AirDefenceShip")
        self.assertIn("Escort", F.groups_of(RULES, unit("ff", roles=("ASW",))))
        self.assertEqual(F.groups_of(RULES, unit("cvn", roles=("Carrier", "AAW")))[0], "Carrier")
        self.assertIn("AttackSubmarine", F.groups_of(RULES, unit("ssn", "Submarine", roles=("SSN",))))

    def test_scenery_and_targets_are_in_no_group(self):
        for role in RULES["never"]:
            self.assertEqual(F.groups_of(RULES, unit("x", roles=(role, "AAW"))), [], role)

    def test_a_unit_hidden_in_the_editor_is_never_drawn(self):
        self.assertEqual(F.groups_of(RULES, unit("ddg", hidden=True)), [])

    def test_merchants_by_size_and_never_the_armed_ones(self):
        big = unit("civ_ms_bulk", roles=("Merchant",), civilian=True, displacement=30000)
        small = unit("civ_fv_dhow", roles=("SmallCivilian",), civilian=True, displacement=80)
        armed = unit("civ_ms_roro_b_armed", roles=("Merchant",), civilian=True, displacement=6000)
        self.assertIn("Merchant", F.groups_of(RULES, big))
        self.assertNotIn("Merchant", F.groups_of(RULES, small))
        self.assertNotIn("Merchant", F.groups_of(RULES, armed))

    def test_a_role_the_game_does_not_know_counts_for_nothing(self):
        self.assertEqual(set(F.roles_of("AAW, StrategicBomber , asw")), {"AAW", "ASW"})


class Era(unittest.TestCase):
    def test_in_service_between_its_years(self):
        u = unit("a", variants=(("Variant1", "US", 1991, 2020),))
        self.assertFalse(F.in_service(RULES, u, u.variants[0], 1990))
        self.assertTrue(F.in_service(RULES, u, u.variants[0], 2020))
        self.assertFalse(F.in_service(RULES, u, u.variants[0], 2021))

    def test_no_last_year_means_an_assumed_service_life(self):
        life = RULES["era"]["assumed_service_years"]["Vessel"]
        u = unit("a", variants=(("Variant1", "US", 1960, 0),))
        self.assertTrue(F.in_service(RULES, u, u.variants[0], 1960 + life))
        self.assertFalse(F.in_service(RULES, u, u.variants[0], 1961 + life))

    def test_no_years_at_all_means_a_present_day_unit(self):
        u = unit("mod_new_ship", variants=(("Variant1", "US", 0, 0),))
        start = RULES["era"]["undated_from"]
        self.assertTrue(F.in_service(RULES, u, u.variants[0], start))
        self.assertFalse(F.in_service(RULES, u, u.variants[0], start - 1))

    def test_a_hint_fills_only_what_the_author_left_out(self):
        pattern, first, last = next(h for h in RULES["era"]["hints"] if h[1] and h[2] and "*" not in h[0])
        bare = unit(pattern, variants=(("Variant1", "US", 0, 0),))
        self.assertEqual(F.years_of(RULES, bare, bare.variants[0]), (first, last))
        dated = unit(pattern, variants=(("Variant1", "US", first + 3, last - 3),))
        self.assertEqual(F.years_of(RULES, dated, dated.variants[0]), (first + 3, last - 3))

    def test_an_undated_name_in_a_dated_class_takes_the_class_years(self):
        u = unit("old_cruiser", variants=(("Variant1", "Soviet", 1952, 1989), ("Variant2", "Soviet", 1954, 1991),
                                           ("Variant3", "Soviet", 0, 0)))
        self.assertEqual(F.years_of(RULES, u, u.variants[2]), (1952, 1991))
        self.assertFalse(F.in_service(RULES, u, u.variants[2], 2028))
        u = unit("serving", variants=(("Variant1", "US", 2012, 0), ("Variant2", "US", 0, 0)))
        self.assertEqual(F.years_of(RULES, u, u.variants[1]), (2012, 0))


class StandIns(unittest.TestCase):
    """A class two mods model is drawn as the better model only (owner,
    1 Jan 2027, on the Kang Ding class in a generated mission)."""

    def test_the_better_kang_ding_is_drawn_for_every_year_of_the_class(self):
        units = F.census()
        taiwan = F.side(RULES, "Taiwan")
        for year in (1998, 2010, 2028, 2035):
            names = {u.name for u, _ in F.eligible(RULES, units, "Vessel", ["Escort"], taiwan, year) if "kangding" in u.name}
            self.assertEqual(names, {"roc_ffg_kangding_2016"}, year)

    def test_the_others_come_back_without_it(self):
        units = [u for u in F.census() if u.name != "roc_ffg_kangding_2016"]
        names = {u.name for u, _ in F.eligible(RULES, units, "Vessel", ["Escort"], F.side(RULES, "Taiwan"), 2028) if "kangding" in u.name}
        self.assertEqual(names, {"roc_ffg_kangding_1996", "roc_ffg_kangding_2026"})

    def test_every_name_is_a_captured_unit(self):
        names = {u.name for u in F.census()}
        for row in RULES["stand_ins"]:
            self.assertLessEqual({row["use"], *row["instead_of"]}, names)


class WhatIf(unittest.TestCase):
    """A present-day force leaves out the units of an alternate-history mod
    and designs that were never built, whatever years their files give
    (seen on the PC, 24 Dec 2026: Arkansas CGN-41, Thomas S. Gates CG-51 and
    an Alaska-class cruiser drawn for 2028)."""

    MOD = RULES["what_if"]["mods"][0]["id"]

    def test_the_rules_name_the_mod_by_id_and_name(self):
        for mod in RULES["what_if"]["mods"]:
            self.assertTrue(str(mod["id"]).isdigit() and mod["name"].strip(), mod)

    def test_a_unit_of_that_mod_is_set_aside_and_its_real_ones_are_not(self):
        self.assertTrue(F.what_if(RULES, unit("usn_cgn_alaska_vls", origin=self.MOD)))
        self.assertFalse(F.what_if(RULES, unit("usn_cgn_alaska_vls", origin="3390330875")))
        self.assertFalse(F.what_if(RULES, unit("ir_ptg_peykaap_2", origin=self.MOD)))        # real, by the rules

    def test_an_mno_copy_is_still_the_mods_unit(self):
        copy = unit("usn_cg_kansas_late", source="SEST_Replenishment", origin=self.MOD)
        self.assertTrue(F.what_if(RULES, copy))

    def test_a_design_that_was_never_built_is_set_aside_by_name(self):
        self.assertTrue(F.what_if(RULES, unit("wp_cv_orel_1991", origin="3417446309")))
        self.assertFalse(F.what_if(RULES, unit("wp_cv_kuznetsov", origin="_vanilla")))

    def test_a_draw_leaves_them_out_unless_asked(self):
        units = [unit("usn_ddg_real", origin="3390330875"), unit("usn_cgn_alaska_vls", origin=self.MOD),
                 unit("usn_ddg_arleigh_concept", origin="3390330875")]
        us = F.side(RULES, "United States")
        self.assertEqual({u.name for u, _ in F.eligible(RULES, units, "Vessel", ["Escort"], us, 2028)}, {"usn_ddg_real"})
        self.assertEqual(len(F.eligible(RULES, units, "Vessel", ["Escort"], us, 2028, with_what_if=True)), 3)

    def test_a_slot_can_ask_for_them(self):
        units = [unit("usn_ddg_real", origin="3390330875"), unit("usn_cgn_alaska_vls", origin=self.MOD)]
        keys = {"Type": "usn_ddg_real", "DynamicGenerationMnoForce": "Escort"}
        req, _ = F.request(RULES, units, "Taskforce1Vessel1", keys, 2028)
        self.assertFalse(req.what_if)
        self.assertEqual({u.name for u, _ in F.resolve(RULES, units, req)}, {"usn_ddg_real"})
        req, _ = F.request(RULES, units, "Taskforce1Vessel1", dict(keys, DynamicGenerationMnoWhatIf="Yes"), 2028)
        self.assertTrue(req.what_if)
        self.assertEqual(len(F.resolve(RULES, units, req)), 2)

    def test_same_placed_as_one_of_them_draws_them(self):
        units = [unit("usn_ddg_real", origin="3390330875"), unit("usn_cgn_alaska_vls", origin=self.MOD)]
        req, _ = F.request(RULES, units, "Taskforce1Vessel1",
                           {"Type": "usn_cgn_alaska_vls", "DynamicGenerationMnoForce": "Same"}, 2028)
        self.assertTrue(req.what_if)
        self.assertIn("usn_cgn_alaska_vls", {u.name for u, _ in F.resolve(RULES, units, req)})


class Sides(unittest.TestCase):
    def test_russia_takes_in_units_still_registered_as_soviet(self):
        self.assertIn("Soviet", F.side(RULES, "Russia"))
        self.assertIn("Russia", F.side(RULES, "Soviet"))

    def test_a_nation_in_no_list_is_its_own_side(self):
        self.assertEqual(F.side(RULES, "Atlantis"), ["Atlantis"])

    def test_several_names_join(self):
        got = F.side(RULES, "Taiwan, United States")
        self.assertIn("US", got)
        self.assertIn("RoC", got)


class Lists(unittest.TestCase):
    def setUp(self):
        self.units = [
            unit("us_ddg_new", variants=(("Variant1", "US", 2010, 0), ("Variant2", "US", 2015, 0))),
            unit("us_ddg_old", variants=(("Variant1", "US", 1960, 1990),)),
            unit("ru_ddg", variants=(("Variant1", "Soviet", 1985, 0), ("Variant2", "Russia", 2012, 0))),
            unit("roc_ffg", roles=("ASW",), variants=(("Variant1", "RoC", 1996, 0),)),
            unit("us_f18", "Aircraft", roles=("Fighter", "Bomber"), loadouts=("AirToAir", "AntiShip"),
                 variants=(("Squadron1", "US", 1999, 0),)),
            unit("us_f22", "Aircraft", roles=("Fighter",), loadouts=("AirToAir",), variants=(("Squadron1", "US", 2005, 0),)),
            unit("big", displacement=9000), unit("small", displacement=500, roles=("AAW",)),
        ]

    def test_group_side_and_year(self):
        got = F.eligible(RULES, self.units, "Vessel", ["Escort"], F.side(RULES, "United States"), 2028)
        self.assertEqual(F.selectors(got)[:40], "big,Variant1|small,Variant1|us_ddg_new,V")
        self.assertNotIn("us_ddg_old", F.selectors(got))
        got = F.eligible(RULES, self.units, "Vessel", ["Escort"], F.side(RULES, "Russia"), 2028)
        self.assertEqual(F.selectors(got), "ru_ddg,Variant2")       # the 1985 Soviet name is past its service life
        got = F.eligible(RULES, self.units, "Vessel", ["Escort"], F.side(RULES, "Russia"), 2020)
        self.assertEqual(F.selectors(got), "ru_ddg,Variant1|ru_ddg,Variant2")

    def test_an_aircraft_needs_the_slots_loadout(self):
        got = F.eligible(RULES, self.units, "Aircraft", ["Fighter"], [], 2028, "AntiShip")
        self.assertEqual(F.selectors(got), "us_f18,Squadron1")

    def test_same_keeps_to_ships_of_like_size(self):
        req, why = F.request(RULES, self.units, "Taskforce2Vessel3",
                             {"Type": "big", "VariantReference": "Variant1", "DynamicGenerationMnoForce": "Same"}, 2028)
        self.assertIsNone(why)
        names = {u.name for u, _ in F.resolve(RULES, self.units, req)}
        self.assertIn("big", names)
        self.assertIn("us_ddg_new", names)      # no displacement given: not ruled out
        self.assertNotIn("small", names)
        self.assertNotIn("ru_ddg", names)       # the placed unit's own side

    def test_a_request_reads_the_keys_typed_in_the_editor(self):
        req, why = F.request(RULES, self.units, "Taskforce1Aircraft1", {
            "type": "us_f22", "LoadoutVariant": "AirToAir", "dynamicgenerationmnoforce": "Fighter | StrikeAircraft",
            "DynamicGenerationMnoNations": "Any", "DynamicGenerationMnoYear": "2010"}, 2028)
        self.assertIsNone(why)
        self.assertEqual((req.kind, req.groups, req.nations, req.year, req.loadout),
                         ("Aircraft", ["Fighter", "StrikeAircraft"], [], 2010, "AirToAir"))

    def test_a_request_says_why_it_cannot_be_met(self):
        for section, keys, word in (
                ("Taskforce1Vessel1", {"Type": "big"}, "no DynamicGenerationMnoForce"),
                ("Taskforce1LandUnit1", {"DynamicGenerationMnoForce": "Escort"}, "not a ship"),
                ("Taskforce1Vessel1", {"Type": "big", "DynamicGenerationMnoForce": "Battleship"}, "unknown force group"),
                ("Taskforce1Vessel1", {"Type": "gone", "DynamicGenerationMnoForce": "Same"}, "not installed")):
            req, why = F.request(RULES, self.units, section, keys, 2028)
            self.assertIsNone(req)
            self.assertIn(word, why)

    def test_a_capped_list_is_bounded_and_the_same_every_time(self):
        many = [unit(f"ship{i:02d}", variants=tuple((f"Variant{j}", "US", 2000 + j, 0) for j in range(1, 6)))
                for i in range(40)]
        pairs = F.eligible(RULES, many, "Vessel", ["Escort"], [], 2028)
        got = F.capped(pairs, 10, 2, "a")
        self.assertEqual(len({u.name for u, _ in got}), 10)
        self.assertEqual(len(got), 20)
        self.assertTrue(all(v.key in ("Variant4", "Variant5") for _, v in got))
        self.assertEqual(F.selectors(got), F.selectors(F.capped(pairs, 10, 2, "a")))
        self.assertNotEqual(F.selectors(got), F.selectors(F.capped(pairs, 10, 2, "b")))
        self.assertEqual(len(F.capped(pairs, 0, 0)), len(pairs))

    def test_a_small_navy_keeps_its_share_beside_a_large_ally(self):
        fleet = [unit(f"us{i:02d}") for i in range(30)] + \
                [unit(f"roc{i}", variants=(("Variant1", "RoC", 2000, 0),)) for i in range(3)]
        pairs = F.eligible(RULES, fleet, "Vessel", ["Escort"], F.side(RULES, "Taiwan, United States"), 2028)
        got = {u.name for u, _ in F.shared(RULES, pairs, ["Taiwan", "United States"], 8, 1, "s")}
        self.assertEqual(len(got), 8)
        self.assertEqual({n for n in got if n.startswith("roc")}, {"roc0", "roc1", "roc2"})


class Layout(unittest.TestCase):
    data = B.load()

    def test_along_is_toward_the_enemy(self):
        north = {"axis": 0, "scale": 1.0, "centre": [10.0, 20.0]}
        east = {"axis": 90, "scale": 0.5, "centre": [10.0, 20.0]}
        self.assertEqual([round(v, 6) for v in B.plane(north, 60, 30)], [30.0, 60.0])
        self.assertEqual([round(v, 6) for v in B.plane(east, 60, 30)], [30.0, -15.0])
        self.assertEqual([round(v, 6) for v in B.geo(north, (30.0, 60.0))], [11.0, 20.5])
        self.assertEqual(B.heading((0, 0), (10, 10)), 45)
        self.assertEqual(B.heading((0, 0), (-10, 0)), 270)

    def test_every_theatre_has_sea_room(self):
        sys.path.append(str(ROOT / "integration" / "campaign"))
        import coast
        for theatre in self.data["theatres"]:
            found = B.layout_problems(self.data, theatre, coast.Coast(B.GEO / (theatre["coast"] + ".json")))
            self.assertEqual(found, [], theatre["name"])

    def test_a_theatre_on_the_beach_is_refused(self):
        sys.path.append(str(ROOT / "integration" / "campaign"))
        import coast
        theatre = dict(self.data["theatres"][0], centre=[16.0, 121.0])      # Luzon
        self.assertTrue(B.layout_problems(self.data, theatre, coast.Coast(B.GEO / (theatre["coast"] + ".json"))))

    def test_sides_and_groups_are_ones_the_rules_know(self):
        names = {g["name"] for g in RULES["groups"]}
        for kind in self.data["types"]:
            for slot in kind["slots"]:
                self.assertLessEqual(set(slot["force"]), names, slot["id"])
        for theatre in self.data["theatres"]:
            for name in theatre["blue"] + theatre["red"]:
                self.assertIn(name, RULES["nations"], theatre["name"])
            for groups in theatre.get("force", {}).values():
                self.assertLessEqual(set(groups), names)


def sections(text):
    out, name = OrderedDict(), None
    for line in text.splitlines():
        head = re.match(r"^\[([^\]]+)\]", line)
        if head:
            name = head.group(1)
            out[name] = OrderedDict()
        elif name and "=" in line and not line.startswith("#"):
            key, value = line.split("=", 1)
            out[name][key] = value
    return out


class BuiltMissions(unittest.TestCase):
    """The mission files as committed, read the way the game's generator reads them."""
    files = sorted(MISSIONS.rglob("*.ini"))
    slot = re.compile(r"^(Taskforce[0-9]+|Neutral)(Vessel|Submarine|Aircraft|Helicopter)([0-9]+)$")

    def missions(self):
        for path in self.files:
            if path.name != "_info.ini":
                yield path, sections(path.read_text(encoding="utf-8"))

    def test_there_are_missions_and_a_folder_entry(self):
        report = json.loads((HOME / "build-report.json").read_text(encoding="utf-8"))
        self.assertGreaterEqual(len(report["built"]), 20)
        self.assertEqual(len(list(self.missions())), len(report["built"]))
        info = sections((MISSIONS / B.load()["folder"] / "_info.ini").read_text(encoding="utf-8"))
        self.assertEqual(info["General"]["Type"], "Scenario")

    def test_every_unit_is_a_slot_with_a_list_and_a_request(self):
        groups = {g["name"] for g in RULES["groups"]}
        for path, ini in self.missions():
            units = [s for s in ini if self.slot.match(s)]
            self.assertTrue(units, path.name)
            for name in units:
                keys = ini[name]
                self.assertEqual(keys["DynamicGenerationSlot"], "True", f"{path.name} {name}")
                picks = keys["DynamicGenerationAllowedTypes"].split("|")
                self.assertTrue(all(re.match(r"^[^,|]+,(Variant|Squadron)\d+$", p) for p in picks), f"{path.name} {name}")
                self.assertIn(f"{keys['Type']},{keys.get('VariantReference') or keys.get('SquadronReference')}", picks)
                self.assertLessEqual(set(keys["DynamicGenerationMnoForce"].split("|")), groups)
                self.assertTrue(keys["DynamicGenerationMnoNations"])
                low, high = int(keys.get("DynamicGenerationMinUnits", 1)), int(keys.get("DynamicGenerationMaxUnits", 1))
                self.assertTrue(1 <= low <= high <= 12)
                if keys.get("DynamicGenerationDisallowDuplicateType") == "True":
                    self.assertGreaterEqual(len({p.split(",")[0] for p in picks}), 2 * high)

    def test_counts_zones_and_triggers_agree(self):
        for path, ini in self.missions():
            mission = ini["Mission"]
            for side in ("Taskforce1", "Taskforce2", "Neutral"):
                for kind, plural in B.PLURAL.items():
                    have = sum(1 for s in ini if re.match(rf"^{side}{kind}\d+$", s))
                    self.assertEqual(int(mission.get(f"NumberOf{side}{plural}", 0)), have, f"{path.name} {side}{kind}")
            triggers = [s for s in ini if re.match(r"^Trigger\d+$", s)]
            self.assertEqual(int(mission["NumberOfTriggers"]), len(triggers), path.name)
            self.assertEqual(ini["Trigger1"]["Disabled"], "True")
            zones = [v for k, v in ini["Zones"].items() if re.match(r"^Zone\d+$", k)]
            self.assertEqual(int(ini["Zones"]["NumberOfZones"]), len(zones))
            for zone in zones:
                self.assertIn(zone, ini, path.name)
            for name, keys in ini.items():
                zone = keys.get("DynamicGenerationSpawnZone")
                if zone:
                    self.assertEqual(ini[zone]["Type"], "Spawn", f"{path.name} {name}")
                    self.assertGreaterEqual(int(ini[zone]["NumberOfGeoPoints"]), 3)
            self.assertEqual(ini["Language_en"]["Name"], path.stem)

    def test_every_group_a_trigger_names_is_drawn_and_every_message_is_written(self):
        for path, ini in self.missions():
            drawn = {keys.get("DynamicGenerationGroupIdentifier") for keys in ini.values()} - {None}
            won = lost = 0
            for name, keys in ini.items():
                if not name.startswith("Trigger"):
                    continue
                for key, value in keys.items():
                    if key.endswith("DynamicGenerationGroupIdentifiers"):
                        self.assertIn(value, drawn, f"{path.name} {name}")
                    if key.endswith("_Message"):
                        self.assertIn(value, ini["Language_en"], f"{path.name} {name}")
                    if key in ("Action_ObjectivesCompleted", "Action_ObjectivesFailed"):
                        for objective in value.split(","):
                            self.assertIn(objective, ini["Taskforce1_Objectives"])
                            self.assertIn(f"Objective_{objective}", ini["Language_en"])
                won += keys.get("Action_Victory") == "Taskforce1"
                lost += keys.get("Action_Victory") == "Taskforce2"
            self.assertTrue(won and lost, path.name)

    def test_an_attack_order_names_a_slot_of_the_other_side(self):
        for path, ini in self.missions():
            for name, keys in ini.items():
                for target in re.findall(r"AttackAtWaypoint,Auto,([^,|]+),", keys.get("Waypoints", "")):
                    self.assertIn(target, ini, f"{path.name} {name}")
                    self.assertNotEqual(target[:10], name[:10])


@unittest.skipUnless((ROOT / "mods-source" / "_vanilla" / "original").is_dir(), "needs the captured mods")
class WhatIfInTheCapture(unittest.TestCase):
    """The rule over the captured mods and the scenarios as built."""

    @classmethod
    def setUpClass(cls):
        cls.units = F.census()
        cls.by_name = {u.name.lower(): u for u in cls.units}

    def test_the_ships_seen_on_the_pc_are_set_aside(self):
        for name in ("usn_cgn_virginia_vls_refit", "usn_cgn_alaska_vls", "usn_cg_ticonderogaVLS_early"):
            self.assertTrue(F.what_if(RULES, self.by_name[name.lower()]), name)

    def test_a_unit_another_mod_also_ships_stays_real(self):
        """The mod holds a file of that name, but the game reads another mod's."""
        mod = RULES["what_if"]["mods"][0]["id"]
        for name in ("usn_ffg_constellation", "usn_ssbn_columbia"):
            self.assertTrue((ROOT / "mods-source" / mod / "vessels" / f"{name}.ini").is_file(), name)
            self.assertFalse(F.what_if(RULES, self.by_name[name]), name)

    def test_every_real_pattern_and_unit_pattern_still_names_a_unit(self):
        import fnmatch
        names = [u.name.lower() for u in self.units]
        patterns = list(RULES["what_if"]["units"]) + [p for m in RULES["what_if"]["mods"] for p in m.get("real", ())]
        for pattern in patterns:
            self.assertTrue(fnmatch.filter(names, pattern.lower()), f"{pattern} matches no captured unit")

    def test_no_built_scenario_lists_one(self):
        listed = set()
        for path in MISSIONS.rglob("*.ini"):
            for row in re.findall(r"^DynamicGenerationAllowedTypes=(.*)$", path.read_text(encoding="utf-8"), re.M):
                listed.update(entry.split(",")[0].lower() for entry in row.split("|") if entry)
        self.assertGreater(len(listed), 100)
        odd = sorted(n for n in listed if n in self.by_name and F.what_if(RULES, self.by_name[n]))
        self.assertEqual(odd, [])

    def test_the_rule_costs_no_scenario(self):
        """The same 22 missions are built with the rule as without it."""
        report = json.loads((HOME / "build-report.json").read_text(encoding="utf-8"))
        self.assertEqual(len(report["built"]), 22)
        self.assertEqual(sorted(report["left_out"]), ["Persian Gulf - Air raid", "Persian Gulf - Submarine barrier"])

    def test_units_of_fiction_are_set_aside(self):
        for name in ("wp_mig-28", "usaf_f-2a", "ace_f-2a"):
            self.assertTrue(F.what_if(RULES, self.by_name[name]), name)
        self.assertFalse(F.what_if(RULES, self.by_name["jp_f-2a"]), "Japan's own F-2A is real")

    def test_retired_aircraft_dated_from_public_records(self):
        """Viggen left service in 2007, the Greek Mirage 2000EG/BG in 2022; the
        Greek Mirage 2000-5 flies on."""
        def serving(name, year):
            unit = self.by_name[name]
            return any(F.in_service(RULES, unit, v, year) for v in unit.variants)
        for name in ("mr_viggen_aj37", "mr_viggen_ajs37", "mr_viggen_ja37", "gre_m2keg", "gre_m2kbg"):
            self.assertFalse(serving(name, 2028), name)
        self.assertTrue(serving("mr_viggen_ja37", 2000))
        self.assertTrue(serving("gre_m2keg", 2020))
        self.assertTrue(serving("gre_m2k-5_mk2", 2028))


@unittest.skipUnless((ROOT / "mods-source" / "_vanilla" / "original").is_dir(), "needs the captured mods")
class Current(unittest.TestCase):
    def test_the_committed_missions_are_what_the_builder_makes(self):
        self.assertEqual(B.main(["--check"]), 0)

    def test_the_runtime_copy_of_the_rules_is_current(self):
        self.assertEqual(F.main(["csharp", "--check"]), 0)


if __name__ == "__main__":
    unittest.main()
