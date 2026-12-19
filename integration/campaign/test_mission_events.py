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


class PacingTools(unittest.TestCase):
    """The stock keys MNO's paced missions use (19 Dec 2026), each written
    key for key as a Triassic mission writes it."""

    def number_of(self, triggers, name):
        """The [TriggerN] a trigger name was written as, from the file order."""
        return f"Trigger{list(triggers).index(name) + 1}"

    def test_radar_bait_shuts_the_site_down_at_start_and_lights_it_on_the_tripwire(self):
        m = mission([
            me.E("Relief", me.minute(30), release="relief", intel="x"),
            me.E("SiteDark", me.start(), sensors=dict(units="spoiler", on=False)),
            me.E("SiteLit", me.area("escort", (-3.9, 129.6), 20),
                 sensors=dict(units="spoiler", on=True),
                 reveal=dict(units="spoiler", level="Classify", seconds=240),
                 intel="WARD: Their search radar is up. Bearing on the plot.",
                 voice="NewIntelReceived")])
        triggers, _placed = built(m)
        dark = triggers["Event SiteDark"]
        self.assertIn("Condition_Condition1_Type=OnMissionStart", dark)
        self.assertIn("Action_EnableDisableSensorSystems=Disable", dark)
        self.assertIn("Action_Units=Taskforce2Vessel1", dark)
        lit = triggers["Event SiteLit"]
        self.assertIn("Action_UnitRevealToTaskforce=Taskforce1|Classify", lit)
        self.assertIn("Action_Taskforce1_VoiceMessage=NewIntelReceived", lit)
        # A tripwire that releases nothing adds no preparation wait.
        self.assertNotIn("Condition_Condition2_Type=Time", lit)
        on = triggers["Event SiteLit, sensors"]
        self.assertIn("Action_EnableDisableSensorSystems=Enable", on)
        self.assertIn(f"Action_EnableTriggers={self.number_of(triggers, 'Event SiteLit, sensors')}", lit)
        # Not a repeat: its follow-up is enabled, never reactivated.
        self.assertFalse(any(l.startswith("Action_ReactivateTriggers") for l in lit), lit)

    def test_a_launch_names_shooters_targets_round_and_salvo(self):
        m = mission([
            me.E("Relief", me.minute(30), release="relief", intel="x"),
            me.E("Styx", me.area("escort", (-3.9, 129.6), 25),
                 launch=dict(shooters="spoiler", targets=["escort", "group"],
                             ammunition="wp_ss-n-2", salvo=2))])
        triggers, _placed = built(m)
        lines = triggers["Event Styx"]
        self.assertIn("Action_Units=Taskforce2Vessel1", lines)
        self.assertIn("Action_TargetUnits=Taskforce1Vessel1,Taskforce1Vessel2", lines)
        self.assertIn("Action_AttackAmmunition=wp_ss-n-2", lines)
        self.assertIn("Action_AttackSalvo=2", lines)

    def test_a_launch_of_a_round_the_shooter_does_not_carry_is_refused(self):
        m = mission([
            me.E("Relief", me.minute(30), release="relief", intel="x"),
            me.E("Styx", me.minute(40),
                 launch=dict(shooters="spoiler", targets="escort", ammunition="plan_yj-83a"))])
        with self.assertRaisesRegex(SystemExit, "do not carry it"):
            built(m)

    def test_a_launch_is_one_side_at_the_other(self):
        for shooters, targets in (("spoiler", "relief"), ("spoiler", "trawler"),
                                  (["spoiler", "escort"], "group")):
            m = mission([me.E("Relief", me.minute(30), release="relief", intel="x"),
                         me.E("Shot", me.minute(40),
                              launch=dict(shooters=shooters, targets=targets))])
            with self.assertRaisesRegex(SystemExit, "one side's shooters"):
                me.check(m, QUIET)

    def test_a_repeating_launch_runs_its_follow_ups_again_and_is_stopped_by_a_kill(self):
        m = mission([
            me.E("Relief", me.minute(30), release="relief", intel="x"),
            me.E("Salvo", me.minute(10), repeat=True,
                 launch=dict(shooters="spoiler", targets="escort"),
                 reveal=dict(units="spoiler", seconds=180),
                 intel="WARD: Launch flash. The shooter is on the plot for three minutes."),
            me.E("RailGone", me.destroyed("spoiler"), stops="Salvo",
                 intel="WARD: The rail is destroyed. No more launches from there.")])
        triggers, _placed = built(m)
        salvo = triggers["Event Salvo"]
        self.assertIn("Repeatable=True", salvo)
        self.assertIn("Condition_Condition1_Time=600", salvo)
        self.assertIn("Action_UnitRevealToTaskforce=Taskforce1|Classify", salvo)
        self.assertIn("Action_TargetUnits=Taskforce1Vessel1", triggers["Event Salvo, fires"])
        follow = self.number_of(triggers, "Event Salvo, fires")
        self.assertIn(f"Action_EnableTriggers={follow}", salvo)
        self.assertIn(f"Action_ReactivateTriggers={follow}", salvo)
        gone = triggers["Event RailGone"]
        self.assertIn(f"Action_DisableTriggers={self.number_of(triggers, 'Event Salvo')}", gone)

    def test_a_repeat_does_only_what_can_happen_again(self):
        for extra in (dict(transfer=dict(units="trawler", to="red")),
                      dict(sets="T01Again"), dict(stops="Relief")):
            m = mission([me.E("Relief", me.minute(30), release="relief", intel="x"),
                         me.E("Again", me.minute(10), repeat=True, intel="ELLIS: x", **extra)])
            with self.assertRaisesRegex(SystemExit, "happen once"):
                me.check(m, QUIET)
        m = mission([me.E("Relief", me.minute(30), release="relief", intel="x"),
                     me.E("Again", me.destroyed("spoiler"), repeat=True, intel="ELLIS: x")])
        with self.assertRaisesRegex(SystemExit, "only a minute event repeats"):
            me.check(m, QUIET)

    def test_a_follow_on_event_waits_and_counts_its_minutes_from_the_first(self):
        m = mission([
            me.E("Relief", me.minute(30), release="relief", intel="x"),
            me.E("Lit", me.area("escort", (-3.9, 129.6), 20),
                 sensors=dict(units="spoiler", on=True)),
            me.E("Dark", me.minute(6), after="Lit",
                 sensors=dict(units="spoiler", on=False),
                 intel="WARD: Their radar has gone quiet again.")])
        triggers, _placed = built(m)
        dark = triggers["Event Dark"]
        self.assertIn("Disabled=True", dark)
        self.assertIn("Condition_Condition1_Time=360", dark)
        lit = triggers["Event Lit"]
        self.assertIn("Action_EnableDisableSensorSystems=Enable", lit)
        n_dark = self.number_of(triggers, "Event Dark")
        self.assertIn(f"Action_EnableTriggers={n_dark}", lit)
        self.assertIn(f"Action_ReactivateTriggers={n_dark}", lit)

    def test_follow_on_events_are_checked(self):
        cases = [
            ([me.E("A", me.minute(20), after="A", intel="ELLIS: x")], "names no other event"),
            ([me.E("A", me.minute(20), after="B", intel="ELLIS: x"),
              me.E("B", me.minute(20), after="A", intel="ELLIS: x")], "circle"),
            ([me.E("A", me.minute(20), intel="ELLIS: x"),
              me.E("B", me.area("escort", (-3.9, 129.6), 20), after="A", not_before=30,
                   intel="ELLIS: x")], "not_before means nothing"),
            ([me.E("A", me.minute(20), intel="ELLIS: x"),
              me.E("Relief", me.minute(30), after="A", release="relief", intel="x")],
             "releases nothing"),
        ]
        for events, error in cases:
            if not any(e.get("release") for e in events):
                events = events + [me.E("Relief", me.minute(30), release="relief", intel="x")]
            with self.assertRaisesRegex(SystemExit, error):
                me.check(mission(events), QUIET)

    def test_a_countdown_runs_to_a_minute_event_and_is_hidden_by_name(self):
        m = mission([
            me.E("Relief", me.minute(30), release="relief", intel="x"),
            me.E("Window", me.minute(5), timer=dict(show="NextLaunch", to="Launch",
                                                  label="Next launch window")),
            me.E("Launch", me.minute(45), launch=dict(shooters="spoiler", targets="escort"),
                 timer=dict(hide="NextLaunch"))])
        triggers, _placed = built(m)
        window = triggers["Event Window"]
        for line in ("Action_MissionTimer=Show", "Action_MissionTimerId=NextLaunch",
                     "Action_MissionTimerSide=Taskforce1", "Action_MissionTimerCountUp=False",
                     f"Action_MissionTimerSourceTrigger={self.number_of(triggers, 'Event Launch')}",
                     "Action_MissionTimerSourceCondition=Condition1",
                     "Action_MissionTimerLabel=EventWindowTimerLabel"):
            self.assertIn(line, window)
        self.assertIn("Action_MissionTimer=Hide", triggers["Event Launch"])
        self.assertIn("EventWindowTimerLabel=Next launch window",
                      me.language(m, lambda t: t))

    def test_bad_timers_and_voices_are_refused(self):
        cases = [
            (me.E("W", me.minute(5), timer=dict(show="T", to="Relief2", label="x")),
             "counts down to a minute event"),
            (me.E("W", me.minute(5), timer=dict(hide="T")), "which no event shows"),
            (me.E("W", me.minute(5), timer=dict(show="T", to="Relief", label="")),
             "short words"),
            (me.E("W", me.minute(5), voice="Hello", intel="ELLIS: x"), "game's cues"),
        ]
        for ev, error in cases:
            m = mission([me.E("Relief", me.minute(30), release="relief", intel="x"),
                         me.E("Relief2", me.destroyed("spoiler"), intel="ELLIS: x"), ev])
            with self.assertRaisesRegex(SystemExit, error):
                me.check(m, QUIET)

    def test_nothing_is_released_at_the_start(self):
        m = mission([me.E("Relief", me.start(), release="relief", intel="x")])
        with self.assertRaisesRegex(SystemExit, "nothing is released at the start"):
            me.check(m, QUIET)


class RevealToTheEnemy(unittest.TestCase):
    """A satellite pass or a seabed array gives the player's ships away: the
    same stock reveal, to Taskforce2 (Trigger.cs reads any taskforce)."""

    def test_a_bare_contact_goes_to_the_enemy_plot_for_a_while(self):
        m = mission([me.E("Relief", me.minute(30), release="relief", intel="x"),
                     me.E("Pass", me.minute(20),
                          reveal=dict(units="escort", level="", seconds=180, to="red"),
                          intel="WARD: Satellite pass overhead now.")])
        triggers, _placed = built(m)
        lines = triggers["Event Pass"]
        self.assertIn("Action_UnitRevealToTaskforce=Taskforce2", lines)
        self.assertIn("Action_UnitRevealTime=180", lines)
        self.assertIn("Action_Units=Taskforce1Vessel1", lines)

    def test_the_default_is_still_the_player_plot(self):
        m = mission([me.E("Relief", me.minute(30), release="relief", intel="x"),
                     me.E("Seen", me.minute(20), reveal=dict(units="spoiler"))])
        triggers, _placed = built(m)
        self.assertIn("Action_UnitRevealToTaskforce=Taskforce1|Classify", triggers["Event Seen"])
        self.assertIn("Action_UnitRevealTime=-1", triggers["Event Seen"])

    def test_the_enemy_is_shown_only_the_player_side(self):
        m = mission([me.E("Relief", me.minute(30), release="relief", intel="x"),
                     me.E("Pass", me.minute(20), reveal=dict(units="spoiler", to="red"))])
        with self.assertRaisesRegex(SystemExit, "not its own units"):
            me.check(m, QUIET)
        m = mission([me.E("Relief", me.minute(30), release="relief", intel="x"),
                     me.E("Pass", me.minute(20), reveal=dict(units="escort", to="green"))])
        with self.assertRaisesRegex(SystemExit, "to=blue|red"):
            me.check(m, QUIET)


class ByDifficulty(unittest.TestCase):
    """difficulty= writes the stock SpawnDifficulty: an extra enemy only a
    harder campaign meets (Pacific Strike Task Force 03's third HY-1)."""

    PRESETS = ["Supported", "Standard", "Veteran"]

    def units(self, **extra):
        return mission([])["units"] + [
            U("red", "x", "ran_ms_super_p", "trawler2", **extra)]

    def with_pair(self, events=(), **extra):
        m = mission([me.E("Relief", me.minute(30), release="relief", intel="x"), *events],
                    units=self.units(**extra))
        m["stations"]["trawler2"] = S(-4.20, 128.70, "Second spoiler")
        return m

    def test_a_veteran_only_boat_is_checked_and_keyed_where_stock_puts_it(self):
        m = self.with_pair(difficulty=("Veteran",))
        me.check(m, QUIET)
        self.assertEqual(me.check_difficulty(m, self.PRESETS), {"trawler2": ("Veteran",)})
        # Where the stock files put it: straight after VariantReference.
        self.assertEqual(bp.BLOCK_ORDER.index("SpawnDifficulty"),
                         bp.BLOCK_ORDER.index("VariantReference") + 1)

    def test_names_come_in_the_campaign_order_and_must_be_its_presets(self):
        m = self.with_pair(difficulty=("Veteran", "Standard"))
        me.check(m, QUIET)
        self.assertEqual(me.check_difficulty(m, self.PRESETS)["trawler2"], ("Standard", "Veteran"))
        for bad, why in ((("Hard",), "presets of"), (tuple(self.PRESETS), "every play"),
                         ((), "presets of")):
            m = self.with_pair(difficulty=bad)
            with self.assertRaisesRegex(SystemExit, why):
                me.check_difficulty(m, self.PRESETS)

    def test_only_enemy_extras_and_never_with_another_spawn_rule(self):
        m = mission([me.E("Relief", me.minute(30), release="relief", intel="x")],
                    units=mission([])["units"] + [
                        U("blue", "x", "ran_anzac", "trawler2", difficulty=("Veteran",))])
        with self.assertRaisesRegex(SystemExit, "only enemy units"):
            me.check_difficulty(m, self.PRESETS)
        m = self.with_pair(difficulty=("Veteran",), spawn_if=("X", "IsFalse"))
        with self.assertRaisesRegex(SystemExit, "cannot combine"):
            me.check_difficulty(m, self.PRESETS)
        # A timed entry is fine: the switch-on moves only what exists.
        m = self.with_pair(difficulty=("Veteran",), enter=20)
        self.assertIn("trawler2", me.check_difficulty(m, self.PRESETS))

    def test_a_station_is_one_difficulty_whole(self):
        m = self.with_pair(difficulty=("Veteran",))
        m["units"].append(U("red", "x", "ran_ms_super_p", "trawler2"))
        with self.assertRaisesRegex(SystemExit, "by difficulty whole"):
            me.check_difficulty(m, self.PRESETS)

    def test_the_mission_is_whole_without_it(self):
        m = self.with_pair(difficulty=("Veteran",))
        m["resolve"] = dict(m["resolve"], Spoiler=("destroy", "trawler2", 1))
        with self.assertRaisesRegex(SystemExit, "named outside events"):
            me.check_difficulty(m, self.PRESETS)
        m = self.with_pair([me.E("Gone", me.destroyed("trawler2"), intel="WARD: x")],
                           difficulty=("Veteran",))
        with self.assertRaisesRegex(SystemExit, "detected or classified"):
            me.check_difficulty(m, self.PRESETS)
        # An action may name it (on an easier play it moves nothing).
        m = self.with_pair([me.E("Lit", me.minute(20),
                                 reveal=dict(units="trawler2"))], difficulty=("Veteran",))
        self.assertIn("trawler2", me.check_difficulty(m, self.PRESETS))

    def test_found_on_the_plot_is_the_one_way_to_announce_it(self):
        m = self.with_pair([me.E("SecondBoat", me.detected("trawler2"),
                                 intel="WARD: A second boat on the scope.")],
                           difficulty=("Standard", "Veteran"))
        me.check(m, QUIET)
        self.assertIn("trawler2", me.check_difficulty(m, self.PRESETS))


class Counterattack(unittest.TestCase):
    """The "counterattack" role (19 Dec 2026) is a campaign's mid-point peak:
    up to ten red combat units, no more than six from the first minute, the
    rest arriving as the mission unfolds. A peak only reads as one if there is
    one of it, after the player has learned the campaign and before its
    ending."""

    def test_one_per_campaign_never_first_or_last(self):
        for spec in bp.campaign_specs():
            core = [m for m in spec["MISSIONS"] if m["group"] == "core"]
            peaks = [i for i, m in enumerate(core) if m.get("role") == "counterattack"]
            self.assertLessEqual(len(peaks), 1, spec["TITLE"])
            for i in peaks:
                self.assertNotIn(i, (0, len(core) - 1),
                                 f"{spec['TITLE']}: {core[i]['key']}")
            for m in spec["MISSIONS"]:
                if m["group"] != "core":
                    self.assertNotEqual(m.get("role"), "counterattack", m["key"])

    def test_the_first_minute_is_capped(self):
        boat = "ir_ptg_peykaap_3"
        self.assertTrue(bp.is_combat(boat))

        def placed(present, held):
            rows = [(f"Taskforce2Vessel{i + 1}", {"Type": boat}, 0, 0)
                    for i in range(present)]
            rows += [(f"Taskforce2Vessel{present + i + 1}",
                      {"Type": boat, "Disabled": "True"}, 0, 0)
                     for i in range(held)]
            return {"Taskforce2Vessel": rows}

        m = {"key": "TEST", "role": "counterattack"}
        self.assertEqual(bp.check_pacing(m, placed(6, 4)), 10)
        with self.assertRaisesRegex(SystemExit, "arrives in waves"):
            bp.check_pacing(m, placed(7, 3))
        with self.assertRaisesRegex(SystemExit, "at most 10"):
            bp.check_pacing(m, placed(6, 5))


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
