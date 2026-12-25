#!/usr/bin/env python3
"""Starting fuel, counting on a tanker, and a name on the arrival circle.

Game 0.9.3 (beta 261216) reads an aircraft's starting fuel and its fuel-range
rule from the mission file, and draws a name on a trigger area that carries
one. The owner's play test of Long Way Home on 23 Dec 2026 found what their
absence costs: three flights briefed as short of fuel started full, nobody
needed the tanker, and the recovery circle was an unnamed ring off the track
home. The first class reads the builder's rules on the smallest mission that
shows each; the second reads Long Way Home as the pack ships it.

    python3 integration/campaign/test_tanker_fuel.py
"""
import copy
import math
import re
import sys
import unittest
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
sys.path.insert(0, str(HERE.parents[1] / "tools"))
sys.path.insert(0, str(HERE.parent / "mission-seeds"))
import briefing_maps  # noqa: E402
import build_pack as bp  # noqa: E402
from campaign_data import MISSIONS, S, U  # noqa: E402

PACK = HERE / "SEST_Campaign"
DIST = HERE.parent / "dist" / "SEST_Integration"
NAME = "Southern Watch 07 - Long Way Home"
COPIES = (PACK / "campaigns" / "sest-southern-watch" / "missions" / f"{NAME}.ini",
          PACK / "missions" / "Southern Watch" / f"{NAME}.ini",
          DIST / "campaigns" / "sest-southern-watch" / "missions" / f"{NAME}.ini",
          DIST / "missions" / "Southern Watch" / f"{NAME}.ini")


def long_way_home():
    return copy.deepcopy(next(m for m in MISSIONS if m["num"] == "07"))


def placed_mission(mission):
    return bp.place(mission, bp.CoastPlacer(bp.coast_data(mission), mission))


def built(mission):
    """The mission file's text, by the steps the pack build takes."""
    placed, members, _credits, _far = placed_mission(mission)
    bp.solve_arrival(mission, placed, members)
    return bp.render(mission, placed, members)[1]


def sections(text):
    """{section: {key: value}} of a mission file."""
    out, cur = {}, None
    for line in text.replace("\r", "").split("\n"):
        head = re.match(r"\[([^\]]+)\]", line)
        if head:
            cur = out.setdefault(head.group(1), {})
        elif cur is not None and "=" in line:
            k, _, v = line.partition("=")
            cur.setdefault(k, v)
    return out


def bearing_and_range(a, b):
    """True bearing (degrees) and distance (NM) from a to b, both (lat, lon),
    on the flat grid the mission file uses: 60 NM a degree both ways."""
    north, east = (b[0] - a[0]) * 60, (b[1] - a[1]) * 60
    return math.degrees(math.atan2(east, north)) % 360, math.hypot(north, east)


class BuilderRules(unittest.TestCase):
    def edited(self, name, **over):
        m = long_way_home()
        unit = next(u for u in m["units"] if m["stations"][u["station"]]["label"] == name)
        for k, v in over.items():
            if v is None:
                unit.pop(k, None)
            else:
                unit[k] = v
        return m

    def row(self, mission, name):
        placed, _members, _credits, _far = placed_mission(mission)
        return next(keys for family, rows in placed.items() if family.endswith("Aircraft")
                    for _tag, keys, label, _x in rows if label == name)

    def test_fuel_is_written_as_the_games_own_key(self):
        keys = self.row(long_way_home(), "Raider 21")
        self.assertEqual(keys["OnboardFuelState"], 14)
        self.assertLess(bp.BLOCK_ORDER.index("UnlimitedFuel"),
                        bp.BLOCK_ORDER.index("OnboardFuelState"))

    def test_an_aircraft_without_fuel_set_carries_no_key(self):
        keys = self.row(long_way_home(), "Raptor 11")
        self.assertNotIn("OnboardFuelState", keys)
        self.assertNotIn(bp.TANKER_RELIANCE[0], keys)

    def test_fuel_must_be_a_whole_per_cent(self):
        for bad in (0, 101, 12.5, "40", True):
            with self.assertRaises(SystemExit, msg=repr(bad)) as stop:
                placed_mission(self.edited("Raider 21", fuel=bad))
            self.assertIn("whole per cent", str(stop.exception))

    def test_reliance_is_the_games_fuel_range_rule_on_the_unit(self):
        keys = self.row(long_way_home(), "Raider 21")
        self.assertEqual(keys["TacticalDoctrine_AircraftFuelRange"], "AllowTankerReliance")

    def test_reliance_needs_an_aircraft_that_can_take_fuel(self):
        self.assertEqual(bp.receiver_systems("usaf_b-21_raider"), {"Boom"})
        self.assertFalse(bp.receiver_systems("usmc_kc-130j"))
        m = long_way_home()
        m["units"].append(U("blue", "us-naval-aviation", "usmc_kc-130j", "tanker",
                            relies_on_tanker=True))
        with self.assertRaises(SystemExit) as stop:
            placed_mission(m)
        self.assertIn("cannot take fuel in the air", str(stop.exception))

    def test_reliance_needs_a_tanker_of_its_side_that_gives_fuel_its_way(self):
        # the KC-30A gives by boom and by hose; a Super Hornet gives by hose
        # only in its Tanker fit, and the B-21 takes by boom
        self.assertEqual(bp.tanker_systems("aus_a330_mrtt"), {"Boom", "ProbeAndDrogue"})
        self.assertEqual(bp.tanker_systems("usn_fa-18f_blk3", "Tanker"), {"ProbeAndDrogue"})
        self.assertFalse(bp.tanker_systems("usn_fa-18f_blk3", "MurderHornetCAP"))
        m = long_way_home()
        m["units"] = [u for u in m["units"] if u["type"] != "aus_a330_mrtt"]
        with self.assertRaises(SystemExit) as stop:
            placed_mission(m)
        self.assertIn("no aircraft of its side gives fuel by", str(stop.exception))

    def test_a_named_arrival_circle_carries_the_label_and_its_text(self):
        m = long_way_home()
        text = built(m)
        self.assertIn(f"_AreaLabel={bp.ARRIVAL_LABEL_KEY}\n", text)
        self.assertIn(f"\n{bp.ARRIVAL_LABEL_KEY}={m['victory']['label']}\n", text)
        # one name, on the circle the objective's own unit has to reach
        self.assertEqual(text.count("_AreaLabel="), 1)
        m = long_way_home()
        del m["victory"]["label"]
        self.assertNotIn("AreaLabel", built(m))

    def test_a_label_on_a_win_with_no_circle_stops_the_build(self):
        m = long_way_home()
        m["victory"] = dict(kind="survive", objective=m["victory"]["objective"], label="X")
        with self.assertRaises(SystemExit) as stop:
            built(m)
        self.assertIn("'label'", str(stop.exception))


class LongWayHomeAsBuilt(unittest.TestCase):
    """The mission file the pack ships, read the way the game reads it."""

    @classmethod
    def setUpClass(cls):
        cls.text = COPIES[0].read_text(encoding="utf-8-sig")
        cls.ini = sections(cls.text)
        lang = cls.ini["Language_en"]
        cls.names = {lang.get(f"{tag}NameOverride", tag): keys for tag, keys in cls.ini.items()
                     if re.fullmatch(r"Taskforce1Aircraft\d+", tag)}

    def unit(self, callsign):
        hits = [k for name, k in self.names.items() if name.startswith(callsign)]
        self.assertTrue(hits, f"no blue aircraft named {callsign}: {sorted(self.names)}")
        return hits[0]

    def test_the_four_copies_differ_only_in_the_campaign_flag(self):
        def body(p):
            return p.read_text(encoding="utf-8-sig").replace("CampaignMission=True", "CampaignMission=False")
        for p in COPIES[1:]:
            self.assertEqual(body(p), body(COPIES[0]), p)

    def test_the_tanker_holds_the_height_every_receiver_can_keep(self):
        # 18,000 ft: the lowest the heavy F-15EX intercept fits need, and the
        # F-22, Growler, Super Hornets and B-21 hold it too (game flight code,
        # AerialRefuelingEnvelope.At, run on the installed files 23 Dec 2026)
        tanker = self.unit("Texaco 41")
        self.assertEqual(tanker["Type"], "aus_a330_mrtt")
        self.assertEqual(tanker["RelativePositionInNM"].split(",")[1], "18000")
        for point in tanker["Waypoints"].split("|"):
            self.assertEqual(point.split(",")[1], "18000")

    def test_the_tanker_meets_the_package_then_flies_straight_to_the_circle(self):
        """With no route she flies the game's anchor and turns for nearly half
        of the time; the bomber never got from her wing to the boom in it (PC
        run, 25 Dec 2026)."""
        tanker = self.unit("Texaco 41")
        points = [(float(p.split(",")[2]), float(p.split(",")[0]))
                  for p in [tanker["RelativePositionInNM"], *tanker["Waypoints"].split("|")]]
        self.assertEqual(len(points), 3)
        start, north, last = [(z / 60, x / 60) for z, x in points]
        out, miles = bearing_and_range(start, north)
        self.assertAlmostEqual(out, 22, delta=1.5)
        self.assertAlmostEqual(miles, 12, delta=1)
        self.assertAlmostEqual(int(tanker["Heading"]), out, delta=1.5)  # no turn to begin with
        back, leg = bearing_and_range(north, last)
        self.assertAlmostEqual(back, 202, delta=1.5)
        self.assertGreater(leg, 170)              # half an hour with no turn in it
        x, _height, z = map(float, self.win()["Condition_Condition1_PositionNM"].split(","))
        self.assertLess(math.hypot(last[1] * 60 - x, last[0] * 60 - z), 1)  # the circle's centre

    def test_the_jets_fly_on_to_the_circle_after_their_fuel(self):
        """A receiver goes back to its route after the tanker. With none the
        Navy jets stopped 105 NM short of the circle (PC run, 25 Dec 2026)."""
        x, _height, z = map(float, self.win()["Condition_Condition1_PositionNM"].split(","))
        for callsign in ("Grizzly 31", "Rhino 21", "Rhino 22"):
            last = self.unit(callsign)["Waypoints"].split("|")[-1].split(",")
            self.assertLess(math.hypot(float(last[0]) - x, float(last[2]) - z), 1, callsign)

    def test_the_bomber_does_not_turn_back_north_after_the_boom(self):
        points = self.unit("Raider 21")["Waypoints"].split("|")
        self.assertEqual(len(points), 1)
        self.assertLess(float(points[0].split(",")[2]), -400)      # Tindal

    def test_the_bomber_asks_last(self):
        """The tanker serves receivers in the order they ask, boom or hoses but
        never both: a bomber that asked first held three jets off the hoses."""
        tag = next(t for t, k in self.ini.items() if k is self.unit("Raider 21"))
        self.assertEqual(self.ini[tag]["Disabled"], "True")
        joins = [k for t, k in self.ini.items() if t.startswith("Trigger")
                 and k.get("Action_SetEnabledStatus") == "True" and k.get("Action_Units") == tag]
        self.assertEqual([k["Condition_Condition1_Time"] for k in joins], ["180"])
        for callsign in ("Grizzly 31", "Rhino 21", "Rhino 22", "Texaco 41"):
            self.assertNotIn("Disabled", self.unit(callsign), callsign)

    def test_the_tanker_has_fuel_to_give_and_not_enough_for_everyone(self):
        self.assertEqual(self.unit("Texaco 41")["OnboardFuelState"], "40")

    def test_the_returning_aircraft_start_short_and_count_on_the_tanker(self):
        for callsign, fuel in (("Raider 21", "14"), ("Grizzly 31", "25"),
                               ("Rhino 21", "40"), ("Rhino 22", "40")):
            keys = self.unit(callsign)
            self.assertEqual(keys.get("OnboardFuelState"), fuel, callsign)
            self.assertEqual(keys.get("TacticalDoctrine_AircraftFuelRange"),
                             "AllowTankerReliance", callsign)
            self.assertEqual(keys.get("UnlimitedFuel"), "False", callsign)

    def test_the_bomber_starts_at_the_height_it_can_join_from(self):
        """30,000 ft: from 38,000 it needs about 20 minutes to settle beside the
        tanker."""
        self.assertIn(",30000,", self.unit("Raider 21")["RelativePositionInNM"])

    def test_the_brief_says_the_boom_and_the_hoses_take_turns(self):
        brief = long_way_home()["brief"]
        self.assertIn("never both at once", brief)
        self.assertIn("The Navy jets call first and go first", brief)

    def test_the_escort_and_the_picture_start_full(self):
        for callsign in ("Raptor 11", "Raptor 12", "Wedgetail"):
            self.assertNotIn("OnboardFuelState", self.unit(callsign), callsign)

    def win(self):
        tag = next(t for t, k in self.ini.items()
                   if t.startswith("Trigger") and k.get("Name") == "Objective met")
        return self.ini[tag]

    def test_the_recovery_circle_is_named_on_the_map(self):
        win = self.win()
        self.assertEqual(win["Condition_Condition1_AreaLabel"], "ArrivalAreaLabel")
        self.assertEqual(win["Condition_Condition1_AreaDisplaySide"], "Blue")
        self.assertEqual(self.ini["Language_en"]["ArrivalAreaLabel"],
                         "RECOVERY LINE - TEXACO 41")

    def test_the_recovery_circle_is_on_the_track_home_where_the_brief_says(self):
        # measured as the game's own map measures: the file's positions are
        # nautical miles east and north of the mission's centre
        m = long_way_home()
        win = self.win()

        def at(value):
            x, _height, z = value.split(",")
            return (float(z) / 60, float(x) / 60)
        circle = at(win["Condition_Condition1_PositionNM"])
        tanker = at(self.unit("Texaco 41")["RelativePositionInNM"])
        base = self.ini[self.unit("Texaco 41")["HomeBase"]]
        self.assertEqual(base["Type"], "airbase_raaf_darwin")
        bearing, miles = bearing_and_range(tanker, circle)
        home, all_the_way = bearing_and_range(tanker, at(base["RelativePositionInNM"]))
        self.assertAlmostEqual(bearing, 202, delta=1.5)
        self.assertAlmostEqual(bearing, home, delta=1.5)      # on the track to Darwin
        self.assertAlmostEqual(miles, 170, delta=3)
        self.assertLess(miles + 20, all_the_way)              # and short of it
        self.assertEqual(win["Condition_Condition1_AreaRadiusNM"], "20")
        self.assertEqual(win["Condition_Condition2_PositionNM"],
                         win["Condition_Condition1_PositionNM"])
        for text in (m["brief"], dict((o[0], o[1]) for o in m["objectives"])["Tanker"],
                     m["reports"][0]["intel"]):
            self.assertIn("170 miles", text)
        self.assertIn("forty miles across", m["brief"])
        self.assertIn("bearing 202", m["reports"][0]["intel"])

    def test_the_briefing_chart_shows_the_same_circle_under_the_same_name(self):
        win = self.win()
        x, _y, z = map(float, win["Condition_Condition1_PositionNM"].split(","))
        m = long_way_home()
        areas = briefing_maps.parse(COPIES[0])["areas"]
        self.assertEqual([a["label"] for a in areas], ["RECOVERY LINE - TEXACO 41"])
        self.assertEqual(areas[0]["radius_nm"], 20)
        self.assertAlmostEqual(areas[0]["lat"], m["centre"][0] + z / 60, places=4)
        self.assertAlmostEqual(areas[0]["lon"], m["centre"][1] + x / 60, places=4)

    def test_a_circle_the_player_is_not_shown_stays_off_the_briefing_chart(self):
        text = COPIES[0].read_text(encoding="utf-8-sig")
        lang = re.search(r"^\[Language_en\]\n(.*?)(?=^\[)", text, re.M | re.S).group(1)
        hidden = text.replace("Condition_Condition1_AreaDisplaySide=Blue",
                              "Condition_Condition1_AreaDisplaySide=Red")
        self.assertNotEqual(hidden, text)
        self.assertEqual(briefing_maps.named_areas(hidden, lang, -7.0, 133.0, "1"), [])
        self.assertEqual(len(briefing_maps.named_areas(text, lang, -7.0, 133.0, "1")), 1)

    def test_the_words_name_the_circle_as_the_map_does(self):
        m = long_way_home()
        self.assertIn("RECOVERY LINE", m["brief"])
        self.assertIn("RECOVERY LINE", dict((o[0], o[1]) for o in m["objectives"])["Tanker"])
        self.assertIn("RECOVERY LINE", m["victory"]["label"])


if __name__ == "__main__":
    unittest.main(verbosity=2)
