"""The candidate for the first hour of a GCO career (integration/world-sandbox/career_first_hour.py).

It is a candidate: nothing published calls it. These tests hold it to what its
text says, against the GCO definition as published in 1.2.3.
"""
import copy
import importlib.util
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
HERE = ROOT / "integration/world-sandbox"
sys.path.insert(0, str(HERE))
import career_first_hour as first_hour  # noqa: E402
sys.path.pop(0)

RELEASE = ROOT / "docs/releases/1.2.3"
sys.path.insert(0, str(RELEASE))
_spec = importlib.util.spec_from_file_location("rebuild_123", RELEASE / "rebuild.py")
rebuild = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(rebuild)
sys.path.pop(0)


class Candidate(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.published = rebuild.gco()
        cls.before = copy.deepcopy(cls.published)
        cls.world, cls.report = first_hour.apply(cls.published)
        cls.points = first_hour.game_points()
        cls.ships = [e["unit"] for e in cls.published["catalogue"] if not e.get("aircraft") and not e.get("ground")]
        cls.aircraft = [e["unit"] for e in cls.published["catalogue"] if e.get("aircraft")]

    def test_the_published_definition_is_not_touched(self):
        self.assertEqual(self.published, self.before)
        self.assertEqual(self.published["careerStarts"]["budget"], 3500)

    def test_the_game_price_list_covers_the_catalogue(self):
        self.assertEqual(set(self.points), {e["unit"] for e in self.published["catalogue"]})
        self.assertTrue(all(cost > 0 for _type, cost, _weapons in self.points.values()))

    def test_no_value_is_lowered(self):
        for unit, value in self.published["values"].items():
            self.assertGreaterEqual(self.world["values"][unit], value, unit)
        self.assertEqual(set(self.world["values"]), set(self.published["values"]))

    def test_a_raised_ship_is_at_the_games_price(self):
        raised = self.report["raised"]
        self.assertEqual(len(raised), 640)
        for unit, (old, new) in raised.items():
            self.assertIn(unit, self.ships)
            self.assertEqual(old, self.published["values"][unit])
            self.assertEqual(new, self.points[unit][1])
            self.assertEqual(self.world["values"][unit], new)
        for unit in self.ships:
            if unit not in raised:
                self.assertEqual(self.world["values"][unit], self.published["values"][unit], unit)

    def test_every_other_ship_is_already_at_or_above_it(self):
        for unit in self.ships:
            if not first_hour.keeps_own_value(unit):
                self.assertGreaterEqual(self.world["values"][unit], self.points[unit][1], unit)

    def test_aircraft_and_ballistic_missile_submarines_keep_their_value(self):
        boats = [unit for unit in self.ships if first_hour.keeps_own_value(unit)]
        self.assertEqual(len(boats), 22)
        for unit in self.aircraft + boats:
            self.assertEqual(self.world["values"][unit], self.published["values"][unit], unit)
        # Why the boats are left: the game's price for them runs from 73 to 1.6 million.
        costs = sorted(self.points[unit][1] for unit in boats)
        self.assertLess(costs[0], 100)
        self.assertGreater(costs[-1], 1_000_000)

    def test_the_named_examples(self):
        values, old = self.world["values"], self.published["values"]
        self.assertEqual((old["usn_ddg_arleigh_burke_flight1_1991"], values["usn_ddg_arleigh_burke_flight1_1991"]),
                         (233, 992))
        self.assertEqual((old["usn_ddg_arleigh_flt2A_079_2027"], values["usn_ddg_arleigh_flt2A_079_2027"]),
                         (241, 3282))
        self.assertEqual((old["usn_cg_ticonderoga"], values["usn_cg_ticonderoga"]), (243, 652))
        # A carrier is priced by the game without her air wing: MNO's value stays.
        self.assertEqual(values["usn_cvn_nimitz"], old["usn_cvn_nimitz"])
        self.assertLess(self.points["usn_cvn_nimitz"][1], old["usn_cvn_nimitz"])
        # The Ohio SSGN stays below what the screen charges for her weapons (2,224): see the module text.
        self.assertEqual(values["usn_ssgn_ohio"], 1499)

    def test_the_start_points_buy_the_forces_that_were_played(self):
        budget = self.world["careerStarts"]["budget"]
        self.assertEqual(budget, first_hour.START_POINTS)
        self.assertEqual(self.report["startPoints"], (3500, budget))
        costs = {name: sum(self.world["values"][unit] for unit in units)
                 for name, units in first_hour.PLAYED_FORCES.items()}
        self.assertEqual(sorted(costs.values()), [4928, 5277])
        for name, cost in costs.items():
            self.assertLessEqual(cost, budget, name)
        self.assertLess(budget - max(costs.values()), 100)

    def test_no_post_is_lost_or_rewritten(self):
        old = {s["id"]: s for s in self.published["careerStarts"]["starts"]}
        new = {s["id"]: s for s in self.world["careerStarts"]["starts"]}
        self.assertEqual(len(self.world["careerStarts"]["starts"]), 59)
        self.assertEqual(set(new), set(old))
        for post, start in new.items():
            self.assertEqual(dict(start, difficulty=old[post]["difficulty"]), old[post], post)
        self.assertEqual(self.report["relabelled"], {"gco_us_luzon_strait": ("medium", "hard")})
        self.assertEqual(self.world["careerStarts"]["subsMost"], self.published["careerStarts"]["subsMost"])

    def test_each_navy_opens_on_its_quietest_task_force_post(self):
        starts = self.world["careerStarts"]["starts"]
        for nation in {s["nations"][0] for s in starts}:
            own = [s for s in starts if s["nations"][0] == nation]
            posts = [s for s in own if s["kind"] == "tf"]
            self.assertTrue(posts, nation)
            best = min(first_hour.quiet_rank(self.world, s) for s in posts)
            self.assertEqual(own[0]["kind"], "tf", nation)
            self.assertEqual(first_hour.quiet_rank(self.world, own[0]), best, nation)

    def test_the_order_within_a_navy_is_otherwise_kept(self):
        for nation in {s["nations"][0] for s in self.published["careerStarts"]["starts"]}:
            old = [s["id"] for s in self.published["careerStarts"]["starts"] if s["nations"][0] == nation]
            new = [s["id"] for s in self.world["careerStarts"]["starts"] if s["nations"][0] == nation]
            self.assertEqual([post for post in new if post != new[0]], [post for post in old if post != new[0]], nation)

    def test_the_seven_navies_that_move(self):
        self.assertEqual(self.report["moved"], {
            "China": ("gco_cn_scarborough", "gco_cn_qingdao"),
            "India": ("gco_in_arabian", "gco_in_nicobars"),
            "Iran": ("gco_ir_hormuz", "gco_ir_bushehr"),
            "Russia": ("gco_ru_bear_gap", "gco_ru_vladivostok"),
            "South_Korea": ("gco_kr_yellow_sea", "gco_kr_east_sea"),
            "UK": ("gco_uk_giuk", "gco_uk_falklands"),
            "US": ("gco_us_luzon_strait", "gco_us_hatteras"),
        })

    def test_the_us_navy_opens_with_no_enemy_sea_force_in_reach(self):
        first = next(s for s in self.world["careerStarts"]["starts"] if s["nations"] == ["US"])
        self.assertEqual(first["id"], "gco_us_hatteras")
        self.assertGreater(first_hour.enemy_sea_forces(self.world, first)[0], 1000)
        luzon = next(s for s in self.world["careerStarts"]["starts"] if s["id"] == "gco_us_luzon_strait")
        distances = first_hour.enemy_sea_forces(self.world, luzon)
        self.assertEqual(sum(1 for d in distances if d <= first_hour.SEA_FORCE_NM), 2)

    def test_each_half_can_be_taken_alone(self):
        posts_only, _ = first_hour.apply(self.published, prices=False)
        self.assertEqual(posts_only["values"], self.published["values"])
        self.assertEqual(posts_only["careerStarts"]["budget"], 3500)
        self.assertEqual(posts_only["careerStarts"]["starts"], self.world["careerStarts"]["starts"])
        prices_only, _ = first_hour.apply(self.published, posts=False)
        self.assertEqual(prices_only["careerStarts"]["starts"], self.published["careerStarts"]["starts"])
        self.assertEqual(prices_only["values"], self.world["values"])

    def test_nothing_else_in_the_definition_changes(self):
        for key, value in self.published.items():
            if key not in ("values", "careerStarts"):
                self.assertEqual(self.world[key], value, key)


if __name__ == "__main__":
    unittest.main()
