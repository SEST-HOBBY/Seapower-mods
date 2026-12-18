#!/usr/bin/env python3
"""In-mission events (mission_events.py) as the builder writes them.

    python3 -m unittest integration/campaign/test_mission_events.py

Each test builds the smallest mission that shows a rule and reads the
triggers the builder emits, through the pack checker's own trigger-integrity
pass (test_build_pack.rendered). Nothing is written into the tree.
"""
import copy
import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import build_pack as bp  # noqa: E402
import mission_events as me  # noqa: E402
from campaign_data import S, U  # noqa: E402
from test_build_pack import _keys, rendered, small_mission  # noqa: E402

QUIET = bp.OPENING_QUIET_MIN


def mission(events, units=None, **over):
    """small_mission() with a red relief group held at 'relief' and a
    neutral trawler at 'trawler'."""
    stations = dict(small_mission()["stations"],
                    relief=S(-3.60, 129.80, "Relief group"),
                    trawler=S(-4.40, 128.95, "Trawler"))
    base = small_mission()
    over.setdefault("objectives", base["objectives"] + [
        ("Neutrals", "Harm no neutral shipping", "0,-30,Complete")])
    over.setdefault("neutral_objective", "Neutrals")
    over.setdefault("resolve", dict(base["resolve"], Neutrals="neutral"))
    m = small_mission(stations=stations, events=events, units=units or [
        U("blue", "x", "plan_type_054a_p5", "escort"),
        U("blue", "x", "plan_cv16_liaoning", "group"),
        U("red", "x", "ran_ms_super_p", "spoiler"),
        U("red", "x", "usn_p8", "red_air"),
        U("red", "x", "ran_anzac", "relief", held="Relief"),
        U("red", "x", "ran_anzac", "relief", held="Relief"),
        U("neutral", "x", "civ_trawler", "trawler"),
    ], **over)
    return m


def placement():
    placed = {
        "Taskforce1Vessel": [
            ("Taskforce1Vessel1", _keys("plan_type_054a_p5", 0, 9), None, False),
            ("Taskforce1Vessel2", _keys("plan_cv16_liaoning", -12, 6), "Liaoning", False)],
        "Taskforce2Vessel": [
            ("Taskforce2Vessel1", _keys("ran_ms_super_p", 0, -1), None, False),
            ("Taskforce2Vessel2", _keys("ran_anzac", 54, 60), None, False),
            ("Taskforce2Vessel3", _keys("ran_anzac", 55, 60), None, False)],
        "Taskforce2Aircraft": [
            ("Taskforce2Aircraft1", _keys("usn_p8", 30, 36), None, False)],
        "NeutralVessel": [
            ("NeutralVessel1", _keys("civ_trawler", 3, 12), None, False)],
    }
    members = {"escort": ["Taskforce1Vessel1"], "group": ["Taskforce1Vessel2"],
               "spoiler": ["Taskforce2Vessel1"], "red_air": ["Taskforce2Aircraft1"],
               "relief": ["Taskforce2Vessel2", "Taskforce2Vessel3"],
               "trawler": ["NeutralVessel1"]}
    return placed, members


def built(m):
    """check + the placement hook + render, as place() and main() run them."""
    me.check(m, QUIET)
    placed, members = placement()
    me.place(m, placed, members)
    return rendered(m, placed, members), placed


def keys_of(placed, tag):
    return next(k for entries in placed.values() for t, k, *_ in entries if t == tag)


class Tripwire(unittest.TestCase):
    def test_entering_a_hidden_circle_releases_the_held_group(self):
        m = mission([me.E("Relief", me.area("escort", (-3.9, 129.6), 10),
                          release="relief", intel="A relief group has sailed.")])
        triggers, placed = built(m)
        lines = triggers["Event Relief"]
        self.assertIn("Condition_Condition1_Type=UnitsInTheArea", lines)
        self.assertIn("Condition_Condition1_AreaDisplaySide=None", lines)
        self.assertIn("Condition_Condition1_Units=Taskforce1Vessel1", lines)
        # A tripwire waits out the player's preparation time.
        self.assertIn(f"Condition_Condition2_Time={QUIET * 60}", lines)
        self.assertIn("ConditionsCompleted=<Condition1> AND <Condition2>", lines)
        self.assertIn("Action_SetEnabledStatus=True", lines)
        self.assertIn("Action_Units=Taskforce2Vessel2,Taskforce2Vessel3", lines)
        self.assertIn("Action_Taskforce1_Intel=EventReliefIntel", lines)
        for tag in ("Taskforce2Vessel2", "Taskforce2Vessel3"):
            self.assertEqual(keys_of(placed, tag)["Disabled"], "True")
            self.assertNotIn("SpawnChance", keys_of(placed, tag))
        self.assertEqual(m["_held_joins"]["Taskforce2Vessel2"], QUIET)

    def test_a_minute_release_inside_the_quiet_is_refused(self):
        m = mission([me.E("Relief", me.minute(QUIET - 1), release="relief", intel="x")])
        with self.assertRaisesRegex(SystemExit, "preparation time"):
            me.check(m, QUIET)

    def test_held_group_released_by_nothing_is_refused(self):
        m = mission([me.E("Storm", me.minute(30), weather=dict(sea=5))])
        with self.assertRaisesRegex(SystemExit, "no event has that name"):
            me.check(m, QUIET)

    def test_held_station_cannot_count_towards_a_result(self):
        m = mission([me.E("Relief", me.minute(30), release="relief", intel="x")],
                    resolve={"Withdrawal": "victory", "Spoiler": ("destroy", "relief", 1),
                             "Neutrals": "neutral"})
        with self.assertRaisesRegex(SystemExit, "named outside events"):
            me.check(m, QUIET)

    def test_a_station_is_held_whole(self):
        units = mission([])["units"]
        units[5] = U("red", "x", "ran_anzac", "relief")       # one of two not held
        m = mission([me.E("Relief", me.minute(30), release="relief", intel="x")], units=units)
        with self.assertRaisesRegex(SystemExit, "held whole"):
            me.check(m, QUIET)


class ChanceGroup(unittest.TestCase):
    def test_chance_sets_spawn_chance_and_reports_only_when_found(self):
        m = mission([me.E("Relief", me.minute(25), release="relief", chance=0.5,
                          intel="Second group located.")])
        triggers, placed = built(m)
        self.assertEqual(keys_of(placed, "Taskforce2Vessel2")["SpawnChance"], "0.5")
        main = triggers["Event Relief"]
        self.assertNotIn("Action_Taskforce1_Intel=EventReliefIntel", main)
        found = triggers["Event Relief found"]
        self.assertIn("Disabled=True", found)
        self.assertIn("Condition_Type=UnitDetected", found)
        self.assertIn("Condition_Taskforce=Taskforce1", found)
        self.assertIn("Action_Taskforce1_Intel=EventReliefIntel", found)
        self.assertTrue(any(l.startswith("Action_EnableTriggers=Trigger") for l in main), main)

    def test_chance_is_for_enemy_groups(self):
        units = mission([])["units"]
        units[4] = U("blue", "x", "ran_anzac", "relief", held="Relief")
        units[5] = U("blue", "x", "ran_anzac", "relief", held="Relief")
        m = mission([me.E("Relief", me.minute(25), release="relief", chance=0.5, intel="x")],
                    units=units)
        with self.assertRaisesRegex(SystemExit, "chance group is an enemy"):
            me.check(m, QUIET)

    def test_chance_needs_a_report(self):
        m = mission([me.E("Relief", me.minute(25), release="relief", chance=0.5)])
        with self.assertRaisesRegex(SystemExit, "reported when found"):
            me.check(m, QUIET)


class SideWeatherAndWithdrawal(unittest.TestCase):
    def test_one_event_with_three_unit_actions_writes_follow_up_triggers(self):
        m = mission([
            me.E("Relief", me.minute(30), release="relief", intel="x"),
            me.E("Turn", me.destroyed("red_air"),
                 transfer=dict(units="trawler", to="red"),
                 retreat=dict(units="spoiler", to=[(-3.0, 130.0)]),
                 reveal=dict(units="relief", level="Classify", seconds=120),
                 weather=dict(sea=5, clouds="Overcast", rain=True),
                 sets="T01TrawlerTurned", intel="The trawler is reporting to them.")])
        triggers, _placed = built(m)
        main = triggers["Event Turn"]
        self.assertIn("Condition_Condition1_Type=UnitDestroyed", main)
        self.assertIn("Action_UnitTransferToTaskforce=Taskforce2", main)
        self.assertIn("Action_Units=NeutralVessel1", main)
        for line in ("Action_SetSeaState=5", "Action_SetClouds=Overcast",
                     "Action_SetRain=True", "Action_VariableSet=T01TrawlerTurned,True"):
            self.assertIn(line, main)
        # No release, so no preparation wait is added.
        self.assertNotIn("Condition_Condition2_Type=Time", main)
        withdraw = triggers["Event Turn, withdraws"]
        self.assertEqual(withdraw[:3], ["Disabled=True", "Condition_Type=Time",
                                        "Condition_Time=1"])
        self.assertIn("Action_UnitDisbandFormation=True", withdraw)
        self.assertIn("Action_Units=Taskforce2Vessel1", withdraw)
        reveal = triggers["Event Turn, revealed"]
        self.assertIn("Action_UnitRevealToTaskforce=Taskforce1|Classify", reveal)
        self.assertIn("Action_UnitRevealTime=120", reveal)
        self.assertIn("T01TrawlerTurned", m["declares"])

    def test_an_aircraft_retreat_keeps_its_altitude(self):
        # Waypoints are x, alt, z: an aircraft sent home at altitude 0 flies
        # into the sea, and a ship's route carries no altitude.
        m = mission([me.E("Relief", me.minute(30), release="relief", intel="x"),
                     me.E("Home", me.minute(40),
                          retreat=dict(units="red_air", to=[(-3.0, 130.0)]))])
        with self.assertRaisesRegex(SystemExit, "aircraft retreat point needs"):
            built(m)
        m = mission([me.E("Relief", me.minute(30), release="relief", intel="x"),
                     me.E("Home", me.minute(40),
                          retreat=dict(units="red_air", to=[(-3.0, 130.0, 30000)]))])
        triggers, _placed = built(m)
        self.assertIn("Action_UnitWaypoints=66.00,30000,96.00", triggers["Event Home"])
        m = mission([me.E("Relief", me.minute(30), release="relief", intel="x"),
                     me.E("Home", me.minute(40),
                          retreat=dict(units="spoiler", to=[(-3.0, 130.0, 30000)]))])
        with self.assertRaisesRegex(SystemExit, "ship's retreat point"):
            built(m)

    def test_bad_weather_is_refused(self):
        for bad in (dict(sea=13), dict(clouds="Grey"), dict(rain="yes"), dict(hail=True)):
            m = mission([me.E("Relief", me.minute(30), release="relief", intel="x"),
                         me.E("Front", me.minute(40), weather=bad)])
            with self.assertRaises(SystemExit, msg=bad):
                me.check(m, QUIET)


class OpeningGate(unittest.TestCase):
    """Through the real place() and check_opening(): a held group joins no
    earlier than its event can fire and is measured as a raid from where it
    joins, as enter= is (test_build_pack.QuietOpening's standoff bomber)."""

    def opening(self, bomber, events):
        from test_build_pack import QuietOpening
        for lst in (bp.PLACEMENT_PROBLEMS, bp.COAST_CHECKED, bp.OPENING_PROBLEMS):
            del lst[:]
        m = dict(key="Test Quiet Side", num="06", group="core", centre=(-47.5, 140.5),
                 minutes=80, role="escort", stations=QuietOpening.STATIONS,
                 units=[dict(QuietOpening.TENDER), bomber], events=events,
                 victory=dict(kind="arrive", station="tender", at=(-47.30, 140.20),
                              radius=6, objective="Rendezvous"),
                 objectives=[("Rendezvous", "Meet", "35,-35,Fail,Main")],
                 resolve={"Rendezvous": "victory"}, fatal=[])
        placed, _members, _c, _f = bp.place(m, bp.CoastPlacer(bp.coast_data(), m))
        bp.check_opening(m, placed)
        return m, placed, list(bp.OPENING_PROBLEMS)

    def test_the_standoff_bomber_held_for_an_event_is_a_raid(self):
        from test_build_pack import QuietOpening
        bomber = dict(QuietOpening.BOMBER, held="Raid")
        m, placed, problems = self.opening(bomber, [
            me.E("Raid", me.destroyed("tender"), release="bomber", intel="Raid inbound.")])
        self.assertEqual(problems, [])
        (tag, keys, _n, _x), = placed["Taskforce2Aircraft"]
        self.assertEqual(keys["Disabled"], "True")
        self.assertEqual(m["_held_joins"], {tag: QUIET})
        # The same bomber at the start is the fight in progress.
        _m, _p, problems = self.opening(dict(QuietOpening.BOMBER), [])
        self.assertEqual(len(problems), 1)


class NoEventsNoChange(unittest.TestCase):
    def test_a_mission_without_events_renders_as_before(self):
        from test_build_pack import small_placement
        m = small_mission()
        placed, members = small_placement()
        _n, before = bp.render(copy.deepcopy(m), copy.deepcopy(placed), members)
        me.check(m, QUIET)
        me.place(m, placed, members)
        _n, after = bp.render(m, placed, members)
        self.assertEqual(before, after)


if __name__ == "__main__":
    unittest.main()


class WeatherAtTheStart(unittest.TestCase):
    """precip= writes the stock [Environment] Weather= key (PLAN 02 Battle of
    the South China Sea: Weather=Rain), which the game ignores under a clear
    sky; the built pack is read as it stands."""

    def test_the_built_pack_rains_where_asked_and_never_under_a_clear_sky(self):
        pack = bp.ROOT / "integration" / "campaign" / "SEST_Campaign" / "campaigns"
        if not pack.is_dir():
            self.skipTest("pack not built")
        import re
        asked = {m["key"]: m["precip"] for spec in bp.campaign_specs()
                 for m in spec["MISSIONS"] if m.get("precip")}
        self.assertTrue(asked)
        found = {}
        for ini in pack.glob("*/missions/*.ini"):
            env = re.search(r"^\[Environment\]\n(.*?)\n\n", ini.read_text(encoding="utf-8"),
                            re.M | re.S).group(1)
            weather = re.search(r"^Weather=(.*)$", env, re.M)
            if weather:
                self.assertNotIn("Clouds=Clear", env, ini.name)
                self.assertIn(weather.group(1), ("Rain", "Thunderstorm,Rain", "Fog",
                                                  "Rain,Fog", "Thunderstorm,Rain,Fog"), ini.name)
                found[ini.stem.split(" - ", 1)[1]] = weather.group(1)
        self.assertEqual(sorted(found), sorted(asked))


class Like(unittest.TestCase):
    """like(): a held unit copied from one the mission already places."""

    def test_the_copy_keeps_the_unit_and_leaves_its_place_in_the_plan(self):
        m = small_mission(units=[
            U("red", "armed-merchantmen", "civ_fv_okean_armed", "raiders", name="Escort 21",
              nation="Meridian", loadout="Bofors", variant="Variant4", weapons="Tight",
              route=[(24.5, 66.4, 0)], telegraph=4, enter=12, spawn_if=("X", "IsTrue"),
              attacks=[(10, "round", "escort", 1)], contact="why")])
        twin = me.like(m, "raiders#1", "raiders_two", name="Escort 23", held="Third")
        self.assertEqual(twin["station"], "raiders_two")
        for k in ("mod", "type", "nation", "loadout", "variant", "weapons", "route",
                  "telegraph"):
            self.assertEqual(twin[k], m["units"][0][k], k)
        for k in ("enter", "spawn_if", "attacks", "contact"):
            self.assertNotIn(k, twin)
        self.assertEqual((twin["name"], twin["held"]), ("Escort 23", "Third"))
        self.assertEqual(m["units"][0]["station"], "raiders")    # the original is untouched

    def test_a_unit_that_is_not_there_is_refused(self):
        m = small_mission()
        with self.assertRaises(SystemExit):
            me.like(m, "nowhere#1", "x")
        with self.assertRaises(SystemExit):
            me.like(m, "escort#9", "x")


class EveryCampaign(unittest.TestCase):
    """The owner's ask of 16 Dec 2026 was for the campaigns, not one of them:
    most of each campaign's core missions change under the player, and every
    report says who is speaking."""

    def test_each_campaign_has_events_and_every_report_names_its_sender(self):
        import re
        for spec in bp.campaign_specs():
            core = [m for m in spec["MISSIONS"] if m["group"] == "core"]
            self.assertGreaterEqual(sum(1 for m in core if m.get("events")),
                                    len(core) * 3 // 4, spec["TITLE"])
            for m in (m for m in spec["MISSIONS"] if m.get("events")):
                for ev in m["events"]:
                    if ev.get("intel"):
                        self.assertRegex(ev["intel"], r"^[A-Z][A-Z0-9 ()'/.,-]+: \S",
                                         f"{m['key']} {ev['name']}")
                    if ev.get("chance") is not None:
                        held = [u for u in m["units"] if u.get("held") == ev["name"]]
                        self.assertTrue(held and all(u["side"] == "red" for u in held),
                                        f"{m['key']} {ev['name']}")
