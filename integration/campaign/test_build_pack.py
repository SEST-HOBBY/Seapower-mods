#!/usr/bin/env python3
"""Tests for the builder rules no shipped mission exercises.

The pack build and tools/check_campaign_coverage.py prove Southern Watch and
Southern Reach as built. They cannot prove a rule neither campaign uses, and
every case here is one of those: a spec key a third campaign must set, a
victory term that used to compile silently into a different condition, a
predicate or a gate a mission played from the other side needs. Each test
builds the smallest mission that shows the rule and reads the lines the
builder emits. Nothing is written into the tree.

    python3 integration/campaign/test_build_pack.py
"""
import collections
import contextlib
import copy
import importlib.abc
import importlib.util
import io
import json
import math
import re
import shutil
import subprocess
import sys
import tempfile
import types
import unittest
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
sys.path.insert(0, str(HERE.parents[1] / "tools"))
import build_pack as bp  # noqa: E402
import check_campaign_coverage as coverage_check  # noqa: E402
from campaign_data import MISSIONS, F, S, U  # noqa: E402
try:
    import make_art  # noqa: E402
except ImportError:          # Pillow missing: the art tests are skipped
    make_art = None

_ABSENT = object()
PACK = Path(bp.__file__).resolve().parent / "SEST_Campaign"
_STORY = {}


def story_windows():
    """{slug: {mission code: dict(buy, allow, situation)}} - every
    campaign's windows as its story writes them, before the reserve
    (mission_depth.apply_reserve) touches one. Read in a fresh interpreter
    with apply_reserve switched off, because the first campaign_specs() in
    this one has already opened the windows the campaign modules share."""
    if not _STORY:
        code = "\n".join([
            "import json, sys",
            f"sys.path.insert(0, {str(HERE)!r})",
            "import mission_depth",
            "mission_depth.apply_reserve = lambda specs: None",
            "import build_pack",
            "out = {s['SLUG']: {mission_depth.code_of(m): dict(",
            "    buy=bool(m.get('window', {}).get('buy')),",
            "    allow=m.get('window', {}).get('allow'),",
            "    situation=m.get('window', {}).get('situation', ''))",
            "    for m in s['MISSIONS']} for s in build_pack.campaign_specs()}",
            "print('STORY ' + json.dumps(out))"])
        run = subprocess.run([sys.executable, "-B", "-c", code], cwd=HERE,
                             capture_output=True, text=True)
        if run.returncode:
            raise AssertionError(run.stderr)
        _STORY.update(json.loads(next(x for x in run.stdout.splitlines()
                                      if x.startswith("STORY "))[6:]))
    return _STORY


def built_twin(slug, tmp):
    """`slug`'s Open Allocation twin, built into tmp/campaigns/<slug>-open
    from the built base campaign (copied beside it) the way main() builds
    one for a spec with OPEN_ALLOCATION. No campaign in the pack opts in
    since 21 Oct 2026, so this is what keeps open_allocation_twin(),
    write_open_twin(), OPEN_HOLD and the gate's open_twin() checked against
    the shipped campaigns. None when the pack is not built.

    No placements are passed: usable_allied keeps an allied aircraft only
    where a placed mission's row takes it, and the two campaigns built here
    leave their twins no fleet at all - Red Line's PLAN support ships are on
    its roster through the reserve since 21 Oct 2026, and Sulu Line's
    commander calls on none - so the spine, rules page, rosters and
    commander settings are the ones main() would write. REQUIRED-MODS.txt is not: no
    play credits or coverage rows are passed, so it lists only the mods the
    twin's roster reaches, and no test reads it.
    """
    base = PACK / "campaigns" / slug
    if not (base / "campaign.ini").is_file():
        return None
    spec = next(s for s in bp.campaign_specs() if s["SLUG"] == slug)
    bp.set_campaign(spec)
    shutil.copytree(base, tmp / "campaigns" / slug)
    missions = spec["MISSIONS"]
    rows = [r for m in missions for r in m.get("window", {}).get("flights", [])]
    authored = {u["type"] for m in missions for u in m["units"] if u.get("slot")}
    twin = bp.open_allocation_twin(spec, (base / "campaign.ini").read_text(encoding="utf-8"),
                                   missions, {}, rows, authored)
    bp.write_open_twin(tmp, spec, twin)
    return twin


def scenario_copy(campaign_bytes, name):
    """A campaign mission's bytes as its mission-browser copy has them: the
    same but for the one line Sea Power 0.9.0 added, the Mission Editor's
    Campaign Mission flag, True under campaigns/ and False under missions/."""
    flag = b"[Mission]\nCampaignMission=True\n"
    if campaign_bytes.count(flag) != 1 or b"CampaignMission=False" in campaign_bytes:
        raise AssertionError(f"{name}: a campaign mission says CampaignMission=True once, under [Mission]")
    return campaign_bytes.replace(flag, b"[Mission]\nCampaignMission=False\n")


SCENARIO_PLAY_XML = re.compile(
    rb'<TextBlock FontSize="20" Margin="0,14,0,6" Text="SCENARIO PLAY"/>'
    rb'<TextBlock FontSize="16" TextWrapping="Wrap" Margin="0,0,0,10" Text="[^"]*"/>')


def without_scenario_play(page):
    """A briefing page without the Scenarios-menu copy's SCENARIO PLAY
    section (bp.scenario_note), the one block the two copies' pages may
    differ by."""
    return SCENARIO_PLAY_XML.sub(b"", page)


def browser_copy_problems(campaign_bytes, browser_bytes, name):
    """What is wrong with a mission-browser copy: [] when it is the campaign
    copy but for the CampaignMission flag and, in a Generated or Replaced
    mission, the standalone task group appended past the campaign's vessels
    (bp.STANDALONE_ESCORTS, bp.standalone_extra)."""
    flagged = scenario_copy(campaign_bytes, name)
    if b"[Mission]\nCampaignMission=False\n" not in browser_bytes:
        return ["[Mission] CampaignMission=False"]
    if flagged == browser_bytes:
        return []
    return bp.standalone_extra(campaign_bytes.decode("utf-8"), browser_bytes.decode("utf-8"))


class StockFormOf090(unittest.TestCase):
    """What Sea Power 0.9.0 (11 Nov 2026) added to its own Task Force campaigns
    and this builder now writes as the game does: the campaign map UI and the
    single task force in the header, the staging airfield of every mission
    that offers Prepare Airbase, the Campaign Mission flag, and the game's own
    insignia on the British rank ladder."""

    PACK = HERE / "SEST_Campaign"
    GAME = HERE.parents[1] / "mods-source" / "_vanilla" / "original"
    STOCK = GAME / "campaigns" / "pacific-strike-task-force"

    @classmethod
    def setUpClass(cls):
        cls.campaigns = sorted(p for p in (cls.PACK / "campaigns").iterdir() if p.is_dir())

    def setUp(self):
        if len(self.campaigns) != 5 or not all((c / "campaign.ini").is_file() for c in self.campaigns):
            self.skipTest("pack not built")

    @staticmethod
    def sections(text, prefix):
        return re.findall(rf"(?ms)^\[({prefix}\d*)\][^\n]*\n(.*?)(?=^\[|\Z)", text)

    def test_the_header_says_what_pacific_strike_says(self):
        stock = (self.STOCK / "campaign.ini").read_text(encoding="utf-8-sig")
        self.assertRegex(stock, r"(?m)^DisplayFormat=MapView\r?\nCampaignMapUI=Standard\r?$")
        # 0.9.2 (13 Nov 2026) put the three acquisition-rule keys between the
        # two; 0.9.3 Build 261204 (4 Dec 2026) added a second rule, waves, and
        # the FormationsFile its force presets come from. These campaigns offer
        # points alone, so they leave both out and keep the stock order.
        stock_rules = re.search(r"(?ms)^Enabled=True\n(.*?)^EnableMultipleTaskForces=False\n",
                                stock.replace("\r", "")).group(1)
        self.assertEqual(stock_rules, "UnitAcquisitionRules=points|waves\n"
                                      "DefaultUnitAcquisitionRule=points\n"
                                      "FormationsFile=campaign_formations.ini\n"
                                      "CampaignLocalizationFile=campaign_localizations.ini\n")
        rules = ("UnitAcquisitionRules=points\nDefaultUnitAcquisitionRule=points\n"
                 "CampaignLocalizationFile=campaign_localizations.ini\n")
        for camp in self.campaigns:
            text = (camp / "campaign.ini").read_text(encoding="utf-8")
            with self.subTest(campaign=camp.name):
                self.assertIn("DisplayFormat=MapView\nCampaignMapUI=Standard\n\n[TaskForceMode]\n"
                              "Enabled=True\n" + rules + "EnableMultipleTaskForces=False\n", text)
                for key in ("CampaignMapUI=", "EnableMultipleTaskForces=", "UnitAcquisitionRules=",
                            "DefaultUnitAcquisitionRule=", "CampaignLocalizationFile="):
                    self.assertEqual(text.count(key), 1, key)

    def test_the_acquisition_rule_is_named_by_the_file_the_header_names(self):
        # The file is Pacific Strike's own, in this pack's line endings: the one
        # rule the header offers, with the name and the description the game
        # shows. Since Build 261204 the stock file also names its force presets
        # and the waves rule, which these campaigns do not offer.
        stock = (self.STOCK / "campaign_localizations.ini").read_text(encoding="utf-8-sig")
        lines = stock.replace("\r\n", "\n").split("\n")
        points = [line for line in lines if line.startswith("CampaignMode_points_")]
        self.assertEqual(lines[0], "[Language_en]")
        self.assertEqual(len(points), 2)
        for camp in self.campaigns:
            with self.subTest(campaign=camp.name):
                mine = (camp / "campaign_localizations.ini").read_bytes()
                self.assertEqual(mine, "\n".join([lines[0]] + points + [""]).encode("utf-8"))
                header = (camp / "campaign.ini").read_text(encoding="utf-8")
                offered = re.search(r"(?m)^UnitAcquisitionRules=(.*)$", header).group(1).split("|")
                for rule in offered:
                    self.assertIn(f"CampaignMode_{rule}_Name=".encode(), mine)
                    self.assertIn(f"CampaignMode_{rule}_Description=".encode(), mine)

    def test_an_open_allocation_file_says_what_the_twin_sells(self):
        base = bp.campaign_localizations()
        for held in (False, True):
            twin = bp.campaign_localizations(open_allocation=True, held=held)
            with self.subTest(held=held):
                self.assertEqual(twin.splitlines()[:2], base.splitlines()[:2])
                self.assertEqual(len(twin.splitlines()), 3)
                self.assertNotIn("expand as the campaign progresses", twin)
                self.assertIn("from the first force allocation", twin)
                self.assertEqual("except the few" in twin, held)

    def test_every_prepare_airbase_mission_names_a_player_airfield_as_its_host(self):
        # Stock: the key sits directly above the prep keys in all five of its missions.
        stock = (self.STOCK / "campaign.ini").read_text(encoding="utf-8-sig").replace("\r", "")
        self.assertEqual(len(re.findall(r"(?m)^TaskForceModeAirbaseSection=Taskforce1LandUnit\d+\n"
                                        r"TaskForceModeAirbasePrepAvailable=True$", stock)), 5)
        hosts, several = 0, []
        for camp in self.campaigns:
            text = (camp / "campaign.ini").read_text(encoding="utf-8")
            for name, body in self.sections(text, "Mission"):
                host = re.findall(r"(?m)^TaskForceModeAirbaseSection=(.*)$", body)
                prep = "TaskForceModeAirbasePrepAvailable=True" in body
                with self.subTest(campaign=camp.name, mission=name):
                    self.assertEqual(len(host), int(prep))
                    if not prep:
                        continue
                    self.assertIn(f"TaskForceModeAirbaseSection={host[0]}\nTaskForceModeAirbasePrepAvailable=True\n", body)
                    path = self.PACK / re.search(r"(?m)^MissionFile=(.*)$", body).group(1)
                    fields = [tag for tag, unit in self.sections(path.read_text(encoding="utf-8"), "Taskforce1LandUnit")
                              if re.search(r"(?mi)^Type=.*(airbase|airfield)", unit)]
                    self.assertEqual(host[0], fields[0])        # the first player airfield in the file
                    hosts += 1
                    if len(fields) > 1:
                        several.append(path.name)
        self.assertEqual(hosts, 42)
        self.assertEqual(sorted(several), ["Southern Reach 08 - The Gateway.ini",
                                           "Southern Watch 10 - Common Sea.ini",
                                           "Tasman Shield 11 - Approaches.ini",
                                           "Tasman Shield 12 - Southern Cross.ini"])

    def test_a_campaign_mission_is_flagged_and_its_browser_copy_is_not(self):
        stock = list((self.STOCK / "missions").glob("*.ini"))
        self.assertTrue(stock)
        for path in stock:
            self.assertRegex(path.read_text(encoding="utf-8-sig", errors="replace"),
                             r"(?m)^\[Mission\]\r?\nCampaignMission=True\r?$", path.name)
        scenario = self.GAME / "missions" / "NATO" / "Armilla Patrol 1980.ini"
        self.assertRegex(scenario.read_text(encoding="utf-8-sig", errors="replace"), r"(?m)^CampaignMission=False\r?$")
        under_campaigns = sorted((self.PACK / "campaigns").glob("*/missions/*.ini"))
        browsed = sorted(p for p in (self.PACK / "missions").glob("*/*.ini") if p.name != "_info.ini")
        self.assertEqual((len(under_campaigns), len(browsed)), (73, 84))
        for path in under_campaigns:
            self.assertIn("[Mission]\nCampaignMission=True\nDifficulty=", path.read_text(encoding="utf-8"), path.name)
        for path in browsed:
            self.assertIn("[Mission]\nCampaignMission=False\nDifficulty=", path.read_text(encoding="utf-8"), path.name)

    def test_the_british_ladder_carries_the_games_insignia_from_lieutenant_up(self):
        import service_awards
        native = (self.STOCK / "commander_settings.ini").read_text(encoding="utf-8-sig")
        stock = {row.split(",")[3]: row.split(",") for row in
                 re.search(r"(?m)^UK=(.*?)\r?$", native).group(1).split("|")}
        ours = [row.split(",") for row in service_awards.UK_RANKS.split("|")]
        self.assertEqual([r[3] for r in ours], [str(n) for n in range(1, 11)])
        self.assertEqual(sorted(stock, key=int), [str(n) for n in range(3, 11)])
        for title, _abbr, grade, level, image in ours:
            with self.subTest(rank=title):
                if level in stock:
                    self.assertEqual((title, grade, image), (stock[level][0], stock[level][2], stock[level][4]))
                    self.assertTrue(image.startswith("ui/campaign/officer_ranks/uk/insignia_"))
                else:
                    self.assertEqual(image, "")       # the game draws none for the two junior ranks
        for slug in ("sest-southern-watch", "sest-southern-reach"):
            text = (self.PACK / "campaigns" / slug / "commander_settings.ini").read_text(encoding="utf-8")
            self.assertIn("UK=" + service_awards.UK_RANKS + "\n", text)
            start = int(re.search(r"(?m)^CommanderStartingRankLevel=(\d+)$", text).group(1))
            self.assertGreaterEqual(start, 3)       # no British commander starts below the first insignia


class ProvenPositionForms(unittest.TestCase):
    """The pool reads a unit's spawn point in the stable and the beta form."""

    # Lines from PLAN 01 Clash in the Paracels: the stable copy, and the
    # Build 261026 beta's re-save of it (commit 16deca0f).
    STABLE = """[Environment]
MapCenterLatitude=16.5
MapCenterLongitude=111.71
[Taskforce1Vessel1]
Type=plan_msc_type_010
RelativePositionInNM=8.36,0,-1.17
Waypoints=-2.763574,220.4727,-1.151733
[Taskforce1Aircraft1]
Type=pla_q-5
RelativePositionInNM=-102.5,3000,114.85
"""
    BETA = """[Environment]
MapCenterLatitude=16.5
MapCenterLongitude=111.71
LambertExtent=0.137271937856346
[Taskforce1Vessel1]
Type=plan_msc_type_010
GeoPosition=16.4805,111.849333,0
Waypoints=geo,16.480804,111.66394,220
[Taskforce1Aircraft1]
Type=pla_q-5
GeoPosition=18.414167,110.001667,3000
[Taskforce1LandUnit1]
Type=airfield_small_1
GeoPosition=18.436299,109.960331,grounded
[Taskforce2LandUnit5]
Type=wp_large_pvo_airbase
#RelativePositionInNM=38.47,low,86.34
GeoPosition=27.2172,56.3826,low
"""

    def test_relative_position_is_arcminutes_from_the_centre(self):
        got = bp.mission_positions(self.STABLE)
        self.assertEqual([g[0] for g in got], ["Taskforce1Vessel1", "Taskforce1Aircraft1"])
        self.assertAlmostEqual(got[0][1], 16.5 - 1.17 / 60)
        self.assertAlmostEqual(got[0][2], 111.71 + 8.36 / 60)

    def test_geo_position_is_read_and_waypoints_are_not(self):
        got = bp.mission_positions(self.BETA)
        self.assertEqual(got, [("Taskforce1Vessel1", 16.4805, 111.849333),
                               ("Taskforce1Aircraft1", 18.414167, 110.001667),
                               ("Taskforce1LandUnit1", 18.436299, 109.960331),
                               ("Taskforce2LandUnit5", 27.2172, 56.3826)])
        kinds = [bp.pool_kind(g[0]) for g in got]
        self.assertEqual(kinds, ["sea", None, "land", "land"])

    def test_geo_position_needs_no_centre_but_relative_does(self):
        text = "[A Vessel1]\nRelativePositionInNM=1,0,1\n[B Vessel2]\nGeoPosition=1.5,2.5,0\n"
        self.assertEqual(bp.mission_positions(text), [("B Vessel2", 1.5, 2.5)])
        self.assertEqual(bp.mission_positions("[A]\nGeoPosition=95,2,0\n"), [])


class SailedLegs(unittest.TestCase):
    """Wet endpoints must not let a ship cross an island between them."""

    def setUp(self):
        self.before = bp.PLACEMENT_PROBLEMS[:]
        bp.PLACEMENT_PROBLEMS.clear()
        self.placer = bp.CoastPlacer(bp.coast_data({"centre": (-5.8, 132.7)}), {})

    def tearDown(self):
        bp.PLACEMENT_PROBLEMS[:] = self.before

    def test_the_reported_kai_crossing_is_rejected_with_wet_endpoints(self):
        start, end = (-5.7, 133.1), (-6.05, 132.65)
        self.assertFalse(self.placer.coast.on_land(*start))
        self.assertFalse(self.placer.coast.on_land(*end))
        self.placer.route(start, [end], "Weather Alternate raider")
        self.assertTrue(bp.PLACEMENT_PROBLEMS)
        self.assertIn("leg 1 crosses", bp.PLACEMENT_PROBLEMS[0])

    def test_a_bend_through_the_passage_is_accepted(self):
        self.placer.route((-5.90, 132.82),
                          [(-5.80, 132.84), (-5.72, 132.86), (-5.66, 132.84)],
                          "Weather Alternate fuel coaster")
        self.assertEqual(bp.PLACEMENT_PROBLEMS, [])

    def test_the_spawn_to_first_waypoint_is_checked(self):
        self.placer.route((-5.8, 132.7), [(-5.8, 132.84)], "Beached start")
        self.assertIn("leg 1 crosses land", bp.PLACEMENT_PROBLEMS[0])

    def test_a_route_outside_the_extract_is_not_silently_approved(self):
        self.placer.route((-5.8, 144), [(-5.8, 145)], "Outside chart")
        self.assertIn("outside the coastline extract", bp.PLACEMENT_PROBLEMS[0])

    def test_wider_clearance_rejects_the_in_game_reported_eastern_passage(self):
        self.placer.route((-5.90, 132.82),
                          [(-5.80, 132.84), (-5.72, 132.86), (-5.66, 132.84)],
                          "Weather Alternate old passage", least=4)
        self.assertTrue(bp.PLACEMENT_PROBLEMS)
        self.assertIn("4 NM shore margin", bp.PLACEMENT_PROBLEMS[0])

    def test_route_clearance_cannot_disable_validation(self):
        for least in (0, -1, float("nan"), float("inf")):
            with self.assertRaisesRegex(SystemExit, "finite and positive"):
                self.placer.route((-5.96, 132.48), [(-5.72, 132.50)],
                                  "Weather Alternate", least=least)


class SouthernWatchFollowup(unittest.TestCase):
    """Exercise the real mission placements behind the reported regressions."""

    @classmethod
    def setUpClass(cls):
        from campaign_data import MISSIONS
        cls.missions = {}
        cls.placements = {}
        for num in ("08", "O4"):
            mission = copy.deepcopy(next(m for m in MISSIONS if m["num"] == num))
            placed, members, _credits, _worst = bp.place(
                mission, bp.CoastPlacer(bp.coast_data(mission), mission))
            cls.missions[num] = mission
            cls.placements[num] = placed

    def test_carrier_is_south_of_papua_with_open_water_clearance(self):
        mission = self.missions["08"]
        keys = self.placements["08"]["Taskforce1Vessel"][0][1]
        x, _y, z = map(float, keys["RelativePositionInNM"].split(","))
        at = (mission["centre"][0] + z / 60, mission["centre"][1] + x / 60)
        self.assertLess(at[0], -6)
        self.assertFalse(bp.coast_data(mission).on_land(*at))
        self.assertGreater(bp.coast_data(mission).nm_to_coast(*at), 20)

    def test_langgur_has_a_modern_wing_with_room_for_recoveries(self):
        keys = self.placements["08"]["Taskforce1LandUnit"][0][1]
        self.assertEqual(keys["CustomAirGroup"], "True")
        self.assertIn("usaf_f-16cm-bl52d", keys)
        self.assertIn("dts_saab_ge", keys)
        self.assertNotIn("usaf_f-4e", keys)
        self.assertNotIn("usn_ea-6b", keys)
        from campaign_data import LANGGUR_AIR_GROUP
        self.assertLess(sum(n for _t, _s, n in LANGGUR_AIR_GROUP) + 7,
                        bp.deck_size(keys["Type"]))

    def test_texaco_is_available_without_a_campaign_flag_and_bonus_remains_gated(self):
        rows = {name: keys for _tag, keys, name, _x
                in self.placements["08"]["Taskforce1Aircraft"]}
        self.assertNotIn("SpawnByVariableAND", rows["Texaco 52"])
        self.assertIn("HomeBase", rows["Texaco 52"])
        self.assertTrue(rows["Texaco 52"]["Waypoints"].endswith("|Loop"))
        self.assertEqual(rows["Texaco 53"]["SpawnByVariableAND"],
                         "O4LanggurStocked,IsTrue")

    def test_emitted_coaster_tracks_stay_well_offshore_and_stop_in_the_goal(self):
        mission = self.missions["O4"]
        coast = bp.coast_data(mission)
        centre = mission["centre"]
        for _tag, keys, name, _x in self.placements["O4"]["Taskforce1Vessel"]:
            if name not in ("MV Langgur Provider", "MV Kei Star"):
                continue
            def geo(point):
                x, _y, z = map(float, point.split("/")[0].split(","))
                return (centre[0] + z / 60, centre[1] + x / 60)
            route = [geo(keys["RelativePositionInNM"])]
            route.extend(geo(w) for w in keys["Waypoints"].split("|"))
            for a, b in zip(route, route[1:]):
                for i in range(101):
                    at = (a[0] + (b[0] - a[0]) * i / 100,
                          a[1] + (b[1] - a[1]) * i / 100)
                    self.assertFalse(coast.on_land(*at), name)
                    self.assertGreater(coast.nm_to_coast(*at), 8, name)
            self.assertIn("/SetTelegraph,0", keys["Waypoints"].split("|")[-1])
            self.assertLess(bp.nm_between(route[-1], mission["victory"]["at"]),
                            mission["victory"]["radius"])
            self.assertLess(sum(bp.nm_between(a, b) for a, b in zip(route, route[1:])),
                            13 * mission["minutes"] / 60)



# --- a small mission, rendered ----------------------------------------------
# The ceasefire-morning shape from the Red Line design: a frigate, a carrier
# withdrawing, an armed coaster in company that has turned for the convoy
# lane, a Poseidon overhead. Positions are in the mission's NM frame and are
# written straight into `placed`, so render() runs without the proven-point
# pool or the coastline.

def _keys(uid, x, z, **extra):
    return dict(Type=uid, RelativePositionInNM=f"{x},0,{z}", **extra)


def small_mission(**over):
    m = dict(
        key="Test Withdrawal", code="T01", num="01", group="core",
        brief="Brief.", win="Won.", lose="Lost.", timeout="Out of time.",
        date=(2028, 11, 28), time=(5, 10), sea=2, clouds="Clear", wind="E",
        centre=(-4.6, 128.9), blue_nation="China", red_nation="Australia",
        minutes=80, role="escort",
        stations={"escort": S(-4.45, 128.85, "Escort"),
                  "group": S(-4.50, 128.70, "Carrier group"),
                  "spoiler": S(-4.62, 128.90, "Armed coaster"),
                  "red_air": S(-4.00, 129.40, "Poseidon", alt=14000)},
        objectives=[("Withdrawal", "Withdraw north-west", "35,-35,Fail,Main"),
                    ("Spoiler", "Stop the coaster", "20,-40,Fail")],
        victory=dict(kind="arrive", station="group", at=(-4.30, 128.60),
                     radius=12, objective="Withdrawal"),
        resolve={"Withdrawal": "victory", "Spoiler": ("destroy", "spoiler", 1)},
        units=[])
    m.update(over)
    return m


def small_placement():
    placed = {
        "Taskforce1Vessel": [
            ("Taskforce1Vessel1", _keys("plan_type_054a_p5", 0, 9), None, False),
            ("Taskforce1Vessel2", _keys("plan_cv16_liaoning", -12, 6), "Liaoning", False)],
        "Taskforce2Vessel": [
            ("Taskforce2Vessel1", _keys("ran_ms_super_p", 0, -1), "MV Meridian Harmony", False)],
        "Taskforce2Aircraft": [
            ("Taskforce2Aircraft1", _keys("usn_p8", 30, 36), None, False)],
    }
    members = {"escort": ["Taskforce1Vessel1"], "group": ["Taskforce1Vessel2"],
               "spoiler": ["Taskforce2Vessel1"], "red_air": ["Taskforce2Aircraft1"]}
    return placed, members


def rendered(mission, placed=None, members=None):
    """render() -> {trigger name: [lines]}, after the pack checker's own
    trigger-integrity pass has read the whole file."""
    if placed is None:
        placed, members = small_placement()
    _name, text = bp.render(mission, placed, members)
    parsed = coverage_check.blocks(text)
    problems = coverage_check.trigger_integrity(HERE / "test.ini", text, parsed)
    if problems:
        raise AssertionError("\n".join(problems))
    triggers = {}
    for line in text.split("\n\n"):
        rows = line.strip().splitlines()
        if rows and rows[0].startswith("[Trigger"):
            triggers[rows[1].partition("=")[2]] = rows[2:]
    return triggers


class _BrokenRedLine(importlib.abc.MetaPathFinder):
    """A red_line package whose own import fails on a missing dependency."""

    def find_spec(self, name, path, target=None):
        if name == "red_line":
            raise ModuleNotFoundError("No module named 'red_line_dependency'",
                                      name="red_line_dependency")
        return None


class CampaignRegistry(unittest.TestCase):
    """A third campaign is registered by its package being in the tree."""

    def setUp(self):
        self.saved = sys.modules.get("red_line", _ABSENT)
        # Sulu Line registers the same way, after Red Line, and Makran Line
        # after Sulu Line. These tests are about the red_line slot, so the
        # fourth and fifth packages are held absent unless a test puts them
        # back.
        self.saved_sl = sys.modules.get("sulu_line", _ABSENT)
        self.saved_ml = sys.modules.get("makran_line", _ABSENT)
        self.saved_nw = sys.modules.get("northern_watch", _ABSENT)
        sys.modules["sulu_line"] = None
        sys.modules["makran_line"] = None
        sys.modules["northern_watch"] = None

    def tearDown(self):
        for name, saved in (("red_line", self.saved), ("sulu_line", self.saved_sl),
                            ("makran_line", self.saved_ml), ("northern_watch", self.saved_nw)):
            if saved is _ABSENT:
                sys.modules.pop(name, None)
            else:
                sys.modules[name] = saved

    def restore(self, name, saved):
        if saved is _ABSENT:
            sys.modules.pop(name, None)
        else:
            sys.modules[name] = saved

    def test_sulu_line_is_appended_after_red_line(self):
        self.restore("sulu_line", self.saved_sl)
        sys.modules["red_line"] = self.fake_red_line()
        self.assertEqual([s["SLUG"] for s in bp.campaign_specs()],
                         ["sest-southern-watch", "sest-southern-reach", "sest-red-line",
                          "sest-sulu-line"])

    def test_makran_line_is_appended_after_sulu_line(self):
        self.restore("sulu_line", self.saved_sl)
        self.restore("makran_line", self.saved_ml)
        sys.modules["red_line"] = self.fake_red_line()
        self.assertEqual([s["SLUG"] for s in bp.campaign_specs()],
                         ["sest-southern-watch", "sest-southern-reach", "sest-red-line",
                          "sest-sulu-line", "sest-makran-line"])

    def test_northern_watch_is_appended_after_makran_line_and_is_optional(self):
        self.restore("sulu_line", self.saved_sl)
        self.restore("makran_line", self.saved_ml)
        sys.modules["red_line"] = self.fake_red_line()
        five = ["sest-southern-watch", "sest-southern-reach", "sest-red-line", "sest-sulu-line",
                "sest-makran-line"]
        self.assertEqual([s["SLUG"] for s in bp.campaign_specs()], five)
        sys.modules["northern_watch"] = types.ModuleType("northern_watch")      # no __file__
        self.assertEqual([s["SLUG"] for s in bp.campaign_specs()], five)
        self.restore("northern_watch", self.saved_nw)
        self.assertEqual([s["SLUG"] for s in bp.campaign_specs()], five + ["sest-northern-watch"])

    def test_makran_line_is_optional(self):
        # Absent (the import raises, named makran_line), the four build as
        # they did; a folder left holding only __pycache__ counts as absent.
        self.restore("sulu_line", self.saved_sl)
        sys.modules["red_line"] = self.fake_red_line()
        four = ["sest-southern-watch", "sest-southern-reach", "sest-red-line", "sest-sulu-line"]
        self.assertEqual([s["SLUG"] for s in bp.campaign_specs()], four)
        sys.modules["makran_line"] = types.ModuleType("makran_line")      # no __file__
        self.assertEqual([s["SLUG"] for s in bp.campaign_specs()], four)

    @staticmethod
    def fake_red_line(**spec):
        mod = types.ModuleType("red_line")
        mod.__file__ = str(HERE / "red_line" / "__init__.py")
        mod.CAMPAIGN = dict(dict(
            SLUG="sest-red-line", TITLE="Red Line",
            DOCS_DIR=bp.ROOT / "docs" / "campaigns" / "red-line",
            COVERAGE_DOC=bp.ROOT / "docs" / "campaigns" / "red-line" / "coverage.md",
            INFO_DESC="", EXCUSES={}), **spec)
        return mod

    def test_absent_package_builds_the_two_campaigns(self):
        sys.modules["red_line"] = None          # import raises, named red_line
        self.assertEqual([s["SLUG"] for s in bp.campaign_specs()],
                         ["sest-southern-watch", "sest-southern-reach"])

    def test_present_package_is_appended_last(self):
        sys.modules["red_line"] = self.fake_red_line()
        self.assertEqual([s["SLUG"] for s in bp.campaign_specs()],
                         ["sest-southern-watch", "sest-southern-reach", "sest-red-line"])

    def test_a_folder_holding_only_pycache_counts_as_absent(self):
        sys.modules["red_line"] = types.ModuleType("red_line")   # no __file__
        self.assertEqual(len(bp.campaign_specs()), 2)

    def test_a_package_that_fails_to_import_stops_the_build(self):
        sys.modules.pop("red_line", None)
        finder = _BrokenRedLine()
        sys.meta_path.insert(0, finder)
        try:
            with self.assertRaises(ModuleNotFoundError) as caught:
                bp.campaign_specs()
            self.assertEqual(caught.exception.name, "red_line_dependency")
        finally:
            sys.meta_path.remove(finder)

    def test_every_campaigns_excuses_count_for_the_pack(self):
        sys.modules["red_line"] = self.fake_red_line(
            EXCUSES={"red-line-only-mod": ("library", "a reason")})
        merged = bp.pack_excuses(bp.campaign_specs())
        self.assertIn("red-line-only-mod", merged)
        self.assertIn("automatic-sar", merged)     # Southern Watch's own

    def test_two_campaigns_may_not_share_a_report(self):
        reach = bp.ROOT / "docs" / "campaigns" / "southern-reach" / "coverage.md"
        sys.modules["red_line"] = self.fake_red_line(COVERAGE_DOC=reach)
        with self.assertRaisesRegex(SystemExit, "Southern Reach and Red Line both set COVERAGE_DOC"):
            bp.campaign_specs()


class CampaignFiles(unittest.TestCase):
    """Only Southern Watch may leave out the paths main() writes into docs/."""

    def tearDown(self):
        bp.set_campaign(bp.campaign_specs()[0])

    def test_southern_watch_may_rely_on_its_defaults(self):
        bp.set_campaign(dict(SLUG="sest-southern-watch", INFO_DESC=""))
        self.assertEqual(bp.COVERAGE_DOC, bp.ROOT / "docs" / "campaign-coverage.md")

    def test_the_shipped_specs_pass(self):
        for spec in bp.campaign_specs():
            bp.set_campaign(spec)
            self.assertEqual(bp.COVERAGE_DOC, spec["COVERAGE_DOC"])

    def test_a_new_campaign_must_name_its_own(self):
        for key in ("DOCS_DIR", "COVERAGE_DOC"):
            spec = dict(CampaignRegistry.fake_red_line().CAMPAIGN)
            del spec[key]
            with self.assertRaisesRegex(SystemExit, f"Red Line: the spec sets no {key}"):
                bp.set_campaign(spec)

    def test_a_new_campaign_may_not_borrow_southern_watchs(self):
        spec = dict(CampaignRegistry.fake_red_line().CAMPAIGN,
                    COVERAGE_DOC=bp.ROOT / "docs" / "campaign-coverage.md")
        with self.assertRaisesRegex(SystemExit, "COVERAGE_DOC is Southern Watch's"):
            bp.set_campaign(spec)


class VictoryAlsoTerms(unittest.TestCase):
    """An `also` term compiles to the condition its kind names, or stops the
    build. kind='destroyed' used to come out as an area test on the same
    units - the spoiler inside the arrival box - and the mission it was
    written for could not be won."""

    def win(self, also, **victory):
        v = dict(small_mission()["victory"], also=also, **victory)
        # A win that waits for the coaster sunk needs her objective, so it
        # is flagged Main (check_required_objectives).
        objectives = [small_mission()["objectives"][0],
                      ("Spoiler", "Stop the coaster", "20,-40,Fail,Main")]
        return rendered(small_mission(victory=v, objectives=objectives))

    def test_destroyed_term_is_a_kill(self):
        lines = self.win([dict(kind="destroyed", units=["spoiler"])])["Objective met"]
        self.assertIn("Condition_Condition2_Type=UnitDestroyed", lines)
        self.assertIn("Condition_Condition2_Units=Taskforce2Vessel1", lines)
        self.assertIn("Condition_Condition2_MinimumUnits=1", lines)
        self.assertIn("ConditionsCompleted=<Condition1> AND <Condition2>", lines)
        self.assertNotIn("Condition_Condition2_Type=UnitsInTheArea", lines)

    def test_area_and_time_terms_read_as_before(self):
        lines = self.win([dict(units=["escort"], min_units=1),
                          dict(after_minutes=70)])["Objective met"]
        self.assertIn("Condition_Condition2_Type=UnitsInTheArea", lines)
        self.assertIn("Condition_Condition2_AreaRadiusNM=12", lines)
        self.assertIn("Condition_Condition3_Type=Time", lines)
        self.assertIn("Condition_Condition3_Time=4200", lines)
        self.assertIn("ConditionsCompleted=<Condition1> AND <Condition2> AND <Condition3>",
                      lines)

    def test_unknown_kind_stops_the_build(self):
        with self.assertRaisesRegex(SystemExit, "kind 'sunk'"):
            self.win([dict(kind="sunk", units=["spoiler"])])

    def test_unknown_key_stops_the_build(self):
        with self.assertRaisesRegex(SystemExit, "'minimum'"):
            self.win([dict(units=["spoiler"], minimum=1)])

    def test_a_key_the_kind_does_not_read_stops_the_build(self):
        with self.assertRaisesRegex(SystemExit, "'radius'"):
            self.win([dict(kind="destroyed", units=["spoiler"], radius=5)])

    def test_a_term_no_win_can_meet_stops_the_build(self):
        for term, why in ((dict(kind="destroyed", units=[]), r"\[\]"),
                          (dict(units=[]), r"\[\]"),
                          (dict(kind="destroyed", units=["spoiler"], min_units=5), "5 of"),
                          (dict(units=["escort"], min_units=0), "0 of"),
                          (dict(after_minutes=80), "minute 80"),
                          (dict(after_minutes=0), "minute 0"),
                          (dict(kind="time", after_minutes=70.5), "minute 70.5"),
                          (("destroyed", "spoiler"), "is a dict")):
            with self.assertRaisesRegex(SystemExit, why, msg=repr(term)):
                self.win([term])

    def test_a_destroyed_term_on_the_players_own_units_stops_the_build(self):
        with self.assertRaisesRegex(SystemExit, "player's own Taskforce1Vessel1"):
            self.win([dict(kind="destroyed", units=["escort"])])

    def test_the_per_unit_chain_reads_the_same_terms(self):
        stage = dict(kind="area", units="escort", at=(-4.45, 128.85), radius=3,
                     per_unit=True)
        triggers = self.win([dict(kind="destroyed", units=["spoiler"])], after=stage)
        lines = triggers["Objective met by Taskforce1Vessel1"]
        self.assertIn("Condition_Condition2_Type=UnitDestroyed", lines)
        with self.assertRaisesRegex(SystemExit, "kind 'sunk'"):
            self.win([dict(kind="sunk", units=["spoiler"])], after=stage)


class BuilderFoundations(unittest.TestCase):
    """Step 2 of the builder-grammar design: victory and stage keys are
    whitelisted, trigger marks resolve or stop the build, and an objective
    every way to win needs is flagged Main and not called optional."""

    def test_a_misspelt_victory_or_stage_key_stops_the_build(self):
        v = dict(small_mission()["victory"], any_off=[])
        with self.assertRaisesRegex(SystemExit, "'any_off'"):
            rendered(small_mission(victory=v))
        v = dict(small_mission()["victory"],
                 after=dict(kind="area", units="group", at=(-4.40, 128.70), hold_minute=3))
        with self.assertRaisesRegex(SystemExit, "'hold_minute'"):
            rendered(small_mission(victory=v))

    def test_a_key_the_kind_does_not_read_stops_the_build(self):
        base = small_mission()["victory"]
        area = dict(kind="area", units="group", at=(-4.40, 128.70))
        cases = [
            # a classify stage has no clock and no circle
            (dict(base, after=dict(kind="classify", units="spoiler", after_minutes=25)),
             "'after_minutes'"),
            (dict(base, after=dict(kind="classify", units="spoiler", radius=3)), "'radius'"),
            # one chain per unit has no hold, and only it reads `lost`
            (dict(base, after=dict(area, per_unit=True, hold_minutes=4,
                                   held=("Held", "Held."))), "'held', 'hold_minutes'"),
            (dict(base, after=dict(area, lost="Lost.")), "'lost'"),
            # bearing, transit and the arrival's units belong to an arrival
            (dict(kind="destroy", stations=["spoiler"], objective="Withdrawal", bearing=315),
             "'bearing'"),
            (dict(kind="destroy", stations=["spoiler"], objective="Withdrawal",
                  units=["spoiler"]), "'units'"),
            (dict(base, stations=["group"]), "'stations'"),
        ]
        for v, why in cases:
            with self.subTest(why=why), self.assertRaisesRegex(SystemExit, why + ".*kind does not read"):
                rendered(small_mission(victory=v))
        # A destroy victory keeps `at` and `radius`: its area terms read them.
        keys, _stage = bp.victory_keys_read(dict(kind="destroy"))
        self.assertTrue({"at", "radius"} <= keys)

    def test_marks_resolve_to_numbers_or_stop_the_build(self):
        T = [("Alpha", ["Action_EnableTriggers=" + bp.trigger_marks("Bravo", "Alpha")]),
             ("Bravo", ["Condition_Type=Time"])]
        bp.resolve_trigger_marks("T", T)
        self.assertEqual(T[0][1], ["Action_EnableTriggers=Trigger2,Trigger1"])
        with self.assertRaisesRegex(SystemExit, "'Charlie', which no trigger is called"):
            bp.resolve_trigger_marks("T", [("Alpha", [bp.trigger_marks("Charlie")])])
        with self.assertRaisesRegex(SystemExit, "2 triggers are called"):
            bp.resolve_trigger_marks("T", [("Alpha", [bp.trigger_marks("Bravo")]),
                                           ("Bravo", []), ("Bravo", [])])

    def required(self, spec, text="Stop the coaster"):
        v = dict(small_mission()["victory"],
                 also=[dict(kind="destroyed", units=["spoiler"], min_units=1)])
        return rendered(small_mission(
            victory=v, objectives=[small_mission()["objectives"][0],
                                   ("Spoiler", text, spec)]))

    def test_a_required_objective_is_flagged_main(self):
        with self.assertRaisesRegex(SystemExit, "Spoiler is required.*not flagged Main"):
            self.required("20,-40,Fail")
        self.assertIn("Objective met", self.required("20,-40,Fail,Main"))
        with self.assertRaisesRegex(SystemExit, "'if practicable'"):
            self.required("20,-40,Fail,Main", text="Stop the coaster if practicable")

    def test_a_term_the_objective_does_not_decide_requires_nothing(self):
        # Two coasters to sink for the objective, one for the win: the win
        # can come without the objective, so it is not required.
        m = small_mission(victory=dict(small_mission()["victory"],
                                       also=[dict(kind="destroyed", units=["spoiler"])]),
                          resolve={"Withdrawal": "victory",
                                   "Spoiler": ("destroy", ["spoiler", "red_air"], 2)})
        self.assertEqual(bp.required_objectives(m, small_placement()[1]), {})
        self.assertIn("Objective met", rendered(m))

    def test_every_shipped_required_objective_is_main(self):
        for spec in bp.campaign_specs():
            for m in spec["MISSIONS"]:
                if m.get("victory"):
                    # stations only: refs() needs the placed tags, and a
                    # station's own name stands in for its units here
                    members = {s: [f"{s}/{i}" for i in range(1, 10)]
                               for s in m["stations"]}
                    for oid in bp.required_objectives(m, members):
                        line = next(s for o, _t, s in m["objectives"] if o == oid)
                        self.assertIn("Main", line.split(",")[3:], (m["key"], oid))


class VictoryAlternatives(unittest.TestCase):
    """victory any_of (step 3 of the builder-grammar design): one victory
    trigger per path, sharing the exit. A path that waits for units to have
    LEFT a circle is North Borneo's: TriggerCompleted/area AND NOT
    UnitsInTheArea, refreshed every 5 seconds, opened at a minute."""

    def placement(self):
        placed, members = small_placement()
        # An F-35 pair on a racetrack 85-91 NM from the box at -18,0,18:
        # outside its 70 NM AIM-120C7 reach all the way round.
        placed["Taskforce2Aircraft"] += [
            ("Taskforce2Aircraft2", _keys("raaf_f-35a", 60, 60, LoadoutVariant="AirToAir",
                                          Waypoints="40,25000,80|70,25000,40|Loop"), None, False),
            ("Taskforce2Aircraft3", _keys("raaf_f-35a", 61, 60, LoadoutVariant="AirToAir",
                                          Waypoints="40,25000,80|70,25000,40|Loop"), None, False)]
        members["fighters"] = ["Taskforce2Aircraft2", "Taskforce2Aircraft3"]
        return placed, members

    def mission(self, paths=None, **victory):
        objectives = small_mission()["objectives"] + [("Kill", "Down a fighter", "10,0,None")]
        if paths is None:
            paths = [dict(name="Kill", bonus=["Kill"],
                          also=[dict(kind="destroyed", units=["fighters"], min_units=1)]),
                     dict(name="Clear", after_minutes=30, win="They broke off.",
                          also=[dict(kind="clear_of", units=["fighters"])])]
        v = dict(small_mission()["victory"], also=[dict(kind="no_incoming")],
                 any_of=paths, **victory)
        stations = dict(small_mission()["stations"],
                        fighters=S(-3.6, 129.9, "Fighters", alt=25000))
        return small_mission(victory=v, objectives=objectives, stations=stations,
                             resolve=dict(small_mission()["resolve"],
                                          Kill=("destroy", "fighters", 1)))

    def render(self, m):
        placed, members = self.placement()
        _name, text = bp.render(m, placed, members)
        return rendered(m, placed, members), _trigger_numbers(text), text

    def test_each_path_is_a_victory_sharing_the_exit(self):
        triggers, n, text = self.render(self.mission())
        kill, clear = triggers["Objective met"], triggers["Objective met: Clear"]
        for lines in (kill, clear):
            self.assertIn("Action_Victory=Taskforce1", lines)
            self.assertIn("Action_EnableTriggers=Trigger1", lines)
        self.assertIn("Action_DisableTriggers=" + ",".join(
            f"Trigger{n[c]}" for c in ("Objective met: Clear", "Opens at minute 30: Clear",
                                       "Refresh: Clear")), kill)
        self.assertIn(f"Action_DisableTriggers=Trigger{n['Objective met']},"
                      f"Trigger{n['Refresh: Clear']}", clear)
        # The bonus is the path's own.
        self.assertIn("Action_ObjectivesCompleted=Withdrawal,Kill", kill)
        self.assertIn("Action_ObjectivesCompleted=Withdrawal", clear)
        self.assertIn("Action_Taskforce1_Message=Taskforce1VictoryMessage", kill)
        self.assertIn("Action_Taskforce1_Message=PathClearVictoryMessage", clear)
        self.assertIn("PathClearVictoryMessage=<color=lime>Operation complete.</color>|"
                      "They broke off.", text)
        # The other side's text is the path's own too, not the first path's.
        self.assertIn("Action_Taskforce2_Message=Taskforce2DefeatMessage", kill)
        self.assertIn("Action_Taskforce2_Message=PathClearTaskforce2DefeatMessage", clear)
        self.assertIn("PathClearTaskforce2DefeatMessage=<color=red>Opposing force "
                      "defeated.</color>|They broke off.", text)

    def test_the_clear_path_is_north_borneos(self):
        triggers, n, _text = self.render(self.mission())
        clear = triggers["Objective met: Clear"]
        self.assertEqual(clear[0], "Disabled=True")
        for line in ("Condition_Condition3_Type=UnitsInTheArea",
                     "Condition_Condition3_PositionNM=-18.00,0,18.00",
                     "Condition_Condition3_AreaRadiusNM=70",
                     "Condition_Condition3_AreaDisplaySide=None",
                     "Condition_Condition3_Taskforce=Taskforce2",
                     "Condition_Condition3_Units=Taskforce2Aircraft2,Taskforce2Aircraft3",
                     "Condition_Condition3_MinimumUnits=1",
                     "Condition_Condition3_UnitType=Aircraft",
                     "ConditionsCompleted=<Condition1> AND <Condition2> AND NOT <Condition3>"):
            self.assertIn(line, clear)
        self.assertFalse(any(l.endswith("_Type=Time") for l in clear))
        self.assertEqual(triggers["Opens at minute 30: Clear"], [
            "Condition_Condition1_Type=Time", "Condition_Condition1_Time=1800",
            "ConditionsCompleted=<Condition1>",
            f"Action_EnableTriggers=Trigger{n['Objective met: Clear']},Trigger{n['Refresh: Clear']}"])
        self.assertEqual(triggers["Refresh: Clear"], [
            "Disabled=True", "Condition_Condition1_Type=Time", "Condition_Condition1_Time=5",
            "ConditionsCompleted=<Condition1>",
            f"Action_ReactivateTriggers=Trigger{n['Objective met: Clear']},"
            f"Trigger{n['Refresh: Clear']}"])

    def test_the_refresh_is_stocks(self):
        borneo = (bp.ROOT / "mods-source" / "_vanilla" / "original" / "campaigns"
                  / "pacific-strike-task-force" / "missions" / "08 Defense of North Borneo.ini"
                  ).read_text(encoding="utf-8", errors="replace")
        victory = re.search(r"^\[Trigger3\]\n(.*?)(?=^\[)", borneo, re.M | re.S).group(1)
        self.assertIn("ConditionsCompleted=<Condition1> AND NOT <Condition2>", victory)
        self.assertIn("Condition_Condition2_AreaDisplaySide=None\n"
                      "Condition_Condition2_Taskforce=Taskforce2\n", victory)
        refresh = re.search(r"^\[Trigger10\]\n(.*?)(?=^\[)", borneo, re.M | re.S).group(1)
        self.assertIn("Condition_Condition1_Time=5\n", refresh)
        self.assertIn("Action_ReactivateTriggers=Trigger3,Trigger10", refresh)

    def test_a_win_ends_the_progress_reports(self):
        # A report met in the tick of the win would post with it: every
        # victory trigger switches the reports off, and is written first.
        m = self.mission()
        m["progress"] = [dict(name="Near", units=["group"],
                              intel="GROUP STAFF: The carrier is in the box.")]
        triggers, n, _text = self.render(m)
        report = f"Trigger{n['Progress: Near']}"
        for path in ("Objective met", "Objective met: Clear"):
            off = next(l for l in triggers[path] if l.startswith("Action_DisableTriggers="))
            self.assertIn(report, off.split("=")[1].split(","), path)
            self.assertLess(n[path], n["Progress: Near"])
        def near():
            return small_mission(progress=[dict(name="Near", units=["group"],
                                                intel="GROUP STAFF: The carrier is in the box.")])
        n = _trigger_numbers(bp.render(near(), *small_placement())[1])
        self.assertIn(f"Action_DisableTriggers=Trigger{n['Progress: Near']}",
                      rendered(near())["Objective met"])

    def test_without_any_of_the_win_is_as_before(self):
        triggers = rendered(small_mission())
        self.assertNotIn("Action_DisableTriggers", " ".join(triggers["Objective met"]))
        self.assertFalse([k for k in triggers if k.startswith(("Refresh:", "Opens at"))])

    def test_paths_that_cannot_work_stop_the_build(self):
        kill = dict(name="Kill", also=[dict(kind="destroyed", units=["fighters"], min_units=1)])

        def clear(**over):
            return dict(dict(name="Clear", after_minutes=30, win="Gone.",
                             also=[dict(kind="clear_of", units=["fighters"])]), **over)
        cases = [
            ([kill, clear(also=[dict(kind="clear_of", units=["fighters"]),
                                dict(kind="time", after_minutes=40)])], "time term"),
            ([kill, clear(also=[dict(kind="clear_of", units=["group"])])], "Taskforce1Vessel2"),
            ([kill, clear(also=[dict(kind="clear_of", units=["fighters"], radius=40)])],
             "anti-air reach is 70"),
            ([kill, clear(also=[dict(kind="clear_of", units=["fighters"], radius=200)])],
             "never be clear"),
            ([kill], "two or more"),
            ([kill, clear(name="Kill")], "unique"),
            ([kill, clear(name="clear way")], "unique"),
            ([kill, clear(win=None)], "its own win"),
            ([kill, clear(bonus=["Nothing"])], "not objectives"),
            ([kill, clear(after_minutes=80)], "inside the window"),
            ([kill, clear(also=[])], "at least one"),
            ([kill, clear(sets="Var")], "'sets'"),
        ]
        for paths, why in cases:
            with self.subTest(why=why), self.assertRaisesRegex(SystemExit, why):
                self.render(self.mission(paths))
        for other in (dict(after=dict(kind="classify", units="spoiler")),
                      dict(or_destroyed="Sunk.")):
            with self.assertRaisesRegex(SystemExit, "any_of with"):
                self.render(self.mission(**other))
        m = self.mission()
        m["victory"]["also"].append(dict(kind="clear_of", units=["fighters"]))
        with self.assertRaisesRegex(SystemExit, "belongs to an any_of path"):
            self.render(m)
        # A time term in the common also is copied into the refreshed path,
        # whose refresh would restart it every 5 seconds.
        m = self.mission()
        m["victory"]["also"].append(dict(kind="time", after_minutes=9))
        with self.assertRaisesRegex(SystemExit, "time term in the victory's common also"):
            self.render(m)
        # ...where a mission without a refreshed path keeps it.
        m = self.mission([kill, dict(name="Late", win="Late.",
                                     also=[dict(kind="afloat", units=["fighters"])])])
        m["victory"]["also"].append(dict(kind="time", after_minutes=9))
        self.assertIn("Objective met: Late", self.render(m)[0])
        # Units held back to a minute are not in the mission before it, so
        # the circle is clear of them: the path opens after they join.
        m = self.mission([kill, clear(after_minutes=30)])
        m["units"] = [dict(station="fighters", enter=30)]
        with self.assertRaisesRegex(SystemExit, "join at minute 30"):
            self.render(m)
        m["victory"]["any_of"][1].pop("after_minutes")
        with self.assertRaisesRegex(SystemExit, "join at minute 30"):
            self.render(m)
        m["victory"]["any_of"][1]["after_minutes"] = 31
        self.assertIn("Objective met: Clear", self.render(m)[0])
        # Attack= orders are unconditional: the path waits them out.
        m = self.mission([kill, clear(after_minutes=11)])
        m["units"] = [dict(station="fighters", attacks=[(10, "usaf_aim-120c7", "group", 1)])]
        with self.assertRaisesRegex(SystemExit, "no earlier than minute 12"):
            self.render(m)
        m["victory"]["any_of"][1]["after_minutes"] = 12
        self.assertIn("Objective met: Clear", self.render(m)[0])


class TurnBack(unittest.TestCase):
    """turn_back (step 4 of the builder-grammar design): the coaster heaves to
    when the escort closes her on her own track, built from Caron at
    Grenada 1983's checkout trigger (a Disabled Generic trigger enabled by
    another, transfer to Neutral, new waypoints) and the telegraph of
    Strike Group Molniya's 01 Wolves of the South Atlantic (Trigger7)."""

    DENIED = dict(units=["spoiler"], at=(-4.80, 128.90), radius=3, objective="Spoiler",
                  message="She is through.")

    def placement(self, waypoints="0,0,-12|0,0,-30"):
        placed, members = small_placement()
        keys = placed["Taskforce2Vessel"][0][1]
        if waypoints:
            keys["Waypoints"] = waypoints
        return placed, members

    def mission(self, **over):
        tb = dict(dict(name="HeaveTo", units=["spoiler"], by=["escort"], radius=3,
                       to=(-4.45, 128.60), telegraph=2, transfer="Neutral",
                       objective="Spoiler", intel="BRIDGE: She has hove to.",
                       protected=dict(objective="Restraint", message="She was sunk.")), **over)
        tb = {k: v for k, v in tb.items() if v is not None}
        objectives = [small_mission()["objectives"][0],
                      ("Spoiler", "Stop the coaster", "20,-40,Fail,Main"),
                      ("Restraint", "Leave her once she stops", "15,-40,Complete")]
        v = dict(small_mission()["victory"], also=[dict(kind="no_incoming")], any_of=[
            dict(name="Sunk", also=[dict(kind="destroyed", units=["spoiler"])]),
            dict(name="HoveTo", win="She stopped.",
                 also=[dict(kind="event", event="HeaveTo"), dict(kind="afloat", units=["spoiler"])])])
        return small_mission(victory=v, objectives=objectives, turn_back=[tb],
                             denied=[dict(self.DENIED)],
                             resolve=dict(small_mission()["resolve"],
                                          Restraint=("spare", "red_air")))

    def render(self, m, placed=None):
        placed, members = placed or self.placement()
        _name, text = bp.render(m, placed, members)
        return rendered(m, placed, members), _trigger_numbers(text), text

    def test_the_challenges_follow_her_track(self):
        triggers, n, _text = self.render(self.mission())
        challenges = [k for k in triggers if k.startswith("Challenge HeaveTo ")]
        # every mile from her start (0,-1) until she is inside the 3 NM
        # denied circle round 0,-12: z=-1 ... -9
        self.assertEqual(len(challenges), 9)
        for k, name in enumerate(challenges):
            lines = triggers[name]
            at = f"0.00,0,{-1 - k:.2f}"
            self.assertEqual([l for l in lines if l.endswith("_PositionNM=" + at)],
                             [f"Condition_Condition1_PositionNM={at}",
                              f"Condition_Condition2_PositionNM={at}"])
            for line in ("Condition_Condition1_AreaRadiusNM=0.75",
                         "Condition_Condition1_Units=Taskforce2Vessel1",
                         "Condition_Condition2_AreaRadiusNM=3",
                         "Condition_Condition2_Units=Taskforce1Vessel1",
                         "Condition_Condition1_AreaDisplaySide=None",
                         "Condition_Condition2_AreaDisplaySide=None",
                         "ConditionsCompleted=<Condition1> AND <Condition2>",
                         f"Action_EnableTriggers=Trigger{n['Turns back: HeaveTo']}"):
                self.assertIn(line, lines)

    def test_she_turns_neutral_and_her_loss_ends_it(self):
        triggers, n, text = self.render(self.mission())
        turn = triggers["Turns back: HeaveTo"]
        for line in ("Disabled=True", "Condition_Condition1_Type=Generic",
                     "Action_Units=Taskforce2Vessel1",
                     "Action_UnitTransferToTaskforce=Neutral",
                     "Action_UnitWaypoints=-18.00,0,9.00", "Action_UnitTelegraph=2",
                     "Action_Taskforce1_Intel=TurnBackHeaveToIntel",
                     "Action_ObjectivesCompleted=Spoiler",
                     f"Action_EnableTriggers=Trigger{n['HeaveTo sunk after turning']}"):
            self.assertIn(line, turn)
        off = next(l for l in turn if l.startswith("Action_DisableTriggers=")).split("=")[1]
        want = [k for k in n if k.startswith("Challenge HeaveTo ")] + [
            "Spoiler denied", "Objective met", "Spoiler met"]
        self.assertEqual(off.split(","), [f"Trigger{n[k]}" for k in want])
        lost = triggers["HeaveTo sunk after turning"]
        self.assertEqual(lost[0], "Disabled=True")
        self.assertIn("Action_ObjectivesFailed=Restraint", lost)
        self.assertIn("Action_Victory=Taskforce2", lost)
        self.assertNotIn("Spoiler", next(l for l in lost if l.startswith("Action_ObjectivesCancel")))
        enablers = [k for k, lines in triggers.items()
                    if f"Trigger{n['HeaveTo sunk after turning']}" in " ".join(
                        l for l in lines if l.startswith("Action_EnableTriggers="))]
        self.assertEqual(enablers, ["Turns back: HeaveTo"])
        hove = triggers["Objective met: HoveTo"]
        self.assertIn("Condition_Condition3_Type=TriggerCompleted", hove)
        self.assertIn(f"Condition_Condition3_Triggers=Trigger{n['Turns back: HeaveTo']}", hove)
        self.assertIn("ConditionsCompleted=<Condition1> AND <Condition2> AND <Condition3> "
                      "AND NOT <Condition4>", hove)
        self.assertIn("TurnBackHeaveToLostMessage=<color=red>Operation failed.</color>|"
                      "She was sunk.", text)

    def test_sunk_before_she_turns_the_challenges_stop(self):
        # Her loss switches off every challenge and the turn-back (stock 04
        # Sunda Strait's Trigger8 shape), so a challenge met after she is
        # sunk cannot turn a wreck Neutral, switch off the Sunk win and arm
        # the loss after turning.
        triggers, n, _text = self.render(self.mission())
        challenges = [k for k in n if k.startswith("Challenge HeaveTo ")]
        self.assertEqual(len(challenges), 9)
        sunk = triggers["Spoiler met"]
        self.assertEqual(sunk[:4], ["Condition_Condition1_Type=UnitDestroyed",
                                    "Condition_Condition1_Units=Taskforce2Vessel1",
                                    "Condition_Condition1_MinimumUnits=1",
                                    "ConditionsCompleted=<Condition1>"])
        off = next(l for l in sunk if l.startswith("Action_DisableTriggers=")).split("=")[1]
        for name in challenges + ["Turns back: HeaveTo", "Spoiler denied"]:
            self.assertIn(f"Trigger{n[name]}", off.split(","), name)
        self.assertLess(n["Spoiler met"], min(n[c] for c in challenges))
        self.assertNotIn("HeaveTo sunk before turning", triggers)
        # Her objective scored another way: a trigger of her own does it,
        # written before the challenges.
        m = self.mission()
        m["resolve"]["Spoiler"] = ("destroy", ["spoiler", "red_air"], 2)
        triggers, n, _text = self.render(m)
        own = triggers["HeaveTo sunk before turning"]
        self.assertIn("Condition_Condition1_Units=Taskforce2Vessel1", own)
        off = next(l for l in own if l.startswith("Action_DisableTriggers=")).split("=")[1]
        for name in [k for k in n if k.startswith("Challenge HeaveTo ")] + ["Turns back: HeaveTo"]:
            self.assertIn(f"Trigger{n[name]}", off.split(","), name)
        self.assertNotIn("Action_DisableTriggers", " ".join(triggers["Spoiler met"]))
        self.assertLess(n["HeaveTo sunk before turning"], n["Challenge HeaveTo 1"])

    def test_a_heave_to_switches_off_a_gated_sinking_path(self):
        # A gate would turn the Sunk win back on after she is Neutral.
        m = self.mission()
        m["victory"]["any_of"][0]["after_minutes"] = 30
        triggers, n, _text = self.render(m)
        off = next(l for l in triggers["Turns back: HeaveTo"]
                   if l.startswith("Action_DisableTriggers=")).split("=")[1].split(",")
        for name in ("Objective met", "Opens at minute 30: Sunk"):
            self.assertIn(f"Trigger{n[name]}", off, name)

    def test_the_shapes_are_stocks(self):
        sunda = (bp.ROOT / "mods-source" / "_vanilla" / "original" / "campaigns"
                 / "pacific-strike-task-force" / "missions" / "04 Sunda Strait.ini").read_text(
            encoding="utf-8", errors="replace")
        guard = re.search(r"^\[Trigger8\]\n(.*?)(?=^\[)", sunda, re.M | re.S).group(1)
        self.assertIn("Condition_Condition1_Type=UnitDestroyed\n", guard)
        self.assertIn("ConditionsCompleted=<Condition1>\nAction_DisableTriggers=Trigger7\n", guard)
        caron = (STOCK / "NATO" / "Caron at Grenada 1983.ini").read_text(
            encoding="utf-8", errors="replace")
        checkout = re.search(r"^\[Trigger10\]\n(.*?)(?=^\[)", caron, re.M | re.S).group(1)
        for line in ("Disabled=True", "Action_UnitTransferToTaskforce=Neutral",
                     "Condition_Condition1_Type=Generic", "ConditionsCompleted=<Condition1>"):
            self.assertIn(line + "\n", checkout)
        self.assertRegex(checkout, r"Action_UnitWaypoints=-?[\d.]+,\d+,-?[\d.]+\n")
        self.assertRegex(caron, r"Action_EnableTriggers=Trigger8,Trigger10\n")
        # Units, telegraph and waypoints in one trigger: 05A Operation
        # Blockbuster - Blue's Trigger11 until 261216 dropped its telegraph;
        # 01 Wolves of the South Atlantic's Trigger7 keeps the set (261204b on).
        wolves = (bp.ROOT / "mods-source" / "_vanilla" / "original" / "campaigns"
                  / "strike-group-molniya-1985" / "missions"
                  / "01 Wolves of the South Atlantic.ini").read_text(
            encoding="utf-8", errors="replace")
        scatter = re.search(r"^\[Trigger7\]\n(.*?)(?=^\[)", wolves, re.M | re.S).group(1)
        self.assertRegex(scatter, r"Action_Units=Taskforce2Vessel\d+\nAction_UnitDisbandFormation=True\n"
                                  r"Action_UnitTelegraph=5\nAction_UnitWaypoints=")

    def test_the_escorts_box_keeps_off_the_challenges(self):
        m = self.mission()
        placed, members = self.placement()
        bp.render(m, placed, members)             # check_zone_areas passed
        circles = [a for a in bp.deployment_areas(m, placed, members) if a["r"] == 3.0
                   and a["counted"] == {"Taskforce1Vessel1"}]
        self.assertEqual(len(circles), 9)

    def test_the_coast_check_takes_a_turn_back_without_a_destination(self):
        # check_turn_back() names a missing `to`; the coast check, which
        # runs on its own in main(), must not trip on it first.
        class Placer(bp.CoastPlacer):
            def __init__(self):
                self.points = []

            def point(self, at, where):
                self.points.append(where)
        placer = Placer()
        m = self.mission()
        bp.check_coast_geometry(m, placer)
        self.assertIn("Test Withdrawal turn_back HeaveTo destination", placer.points)
        del m["turn_back"][0]["to"]
        placer.points.clear()
        bp.check_coast_geometry(m, placer)
        self.assertFalse([p for p in placer.points if "turn_back" in p])

    def test_a_turn_back_that_cannot_work_stops_the_build(self):
        cases = [(dict(by=["spoiler"]), "warships"), (dict(by=["red_air"]), "warships"),
                 (dict(units=["escort"]), "one opposing"), (dict(radius=0), "not a distance"),
                 (dict(transfer="Taskforce1"), "only Neutral"),
                 (dict(transfer=None), "protected needs transfer"),
                 (dict(objective="Nothing"), "not one here"),
                 (dict(name="heave to"), "identifier"), (dict(telegraph=7), "0-5"),
                 (dict(or_damaged=dict(mode="propulsion_all")), "P1")]
        for over, why in cases:
            with self.subTest(why=why), self.assertRaisesRegex(SystemExit, why):
                self.render(self.mission(**over))
        m = self.mission()
        m["denied"] = []
        with self.assertRaisesRegex(SystemExit, "no denied race"):
            self.render(m)
        with self.assertRaisesRegex(SystemExit, "no water to challenge"):
            self.render(self.mission(), self.placement(waypoints=None))
        m = self.mission()
        m["victory"]["also"].append(dict(kind="destroyed", units=["spoiler"]))
        with self.assertRaisesRegex(SystemExit, "its own any_of path"):
            self.render(m)
        m = self.mission()
        m["victory"]["any_of"][1]["also"][0]["event"] = "Stops"
        with self.assertRaisesRegex(SystemExit, "no turn_back in this mission is called"):
            self.render(m)

    def test_one_chain_per_ship(self):
        # A second turn_back on the same ship would write a second
        # Action_DisableTriggers line on "Spoiler met"; an INI reader keeps
        # one value of a repeated key, so one chain would stay armed after
        # her loss. check_turn_back refuses it, and render() refuses any
        # trigger that writes a key twice should anything else get that far.
        from unittest import mock
        m = self.mission()
        second = copy.deepcopy(m["turn_back"][0])
        second["name"] = "Halt"
        for key in ("protected", "intel"):
            second.pop(key)
        m["turn_back"].append(second)
        with self.subTest("check_turn_back"), self.assertRaisesRegex(
                SystemExit, "already has turn_back 'HeaveTo' - one challenge chain per ship"):
            self.render(m)
        with self.subTest("render"), mock.patch.object(bp, "check_turn_back", lambda *_a: None), \
                self.assertRaisesRegex(SystemExit, "'Spoiler met' writes Action_DisableTriggers "
                                                   "more than once"):
            self.render(m)
        # More warships go on the one chain: `by` takes a list.
        triggers, _n, _text = self.render(self.mission(by=["escort", "group"]))
        self.assertIn("Condition_Condition2_Units=Taskforce1Vessel1,Taskforce1Vessel2",
                      triggers["Challenge HeaveTo 1"])


class DamageStateFlag(unittest.TestCase):
    """UnitDamageState is in no stock mission, so its INI spelling waits for a
    Mission Editor save (PC check P1); campaign_data.DAMAGE_STATE is None
    until then and anything that needs it stops the build."""

    TABLE = dict(type="UnitDamageState", mode_key="DamageConditionMode",
                 threshold_key="DamageThresholdPercent",
                 modes={"integrity_below": "IntegrityBelow",
                        "propulsion_all": "AllPropulsionInoperable"})

    def win(self, term):
        v = dict(small_mission()["victory"], also=[term])
        return rendered(small_mission(victory=v))

    def test_off_until_p1(self):
        import campaign_data
        self.assertIsNone(campaign_data.DAMAGE_STATE)
        with self.assertRaisesRegex(SystemExit, "P1"):
            self.win(dict(kind="damaged", units=["spoiler"], mode="propulsion_all"))

    def test_the_table_spells_the_condition(self):
        import campaign_data
        from unittest import mock
        with mock.patch.object(campaign_data, "DAMAGE_STATE", self.TABLE):
            lines = self.win(dict(kind="damaged", units=["spoiler"], mode="integrity_below",
                                  threshold=50))["Objective met"]
        self.assertEqual(lines[6:11], [
            "Condition_Condition2_Type=UnitDamageState",
            "Condition_Condition2_Units=Taskforce2Vessel1",
            "Condition_Condition2_MinimumUnits=1",
            "Condition_Condition2_DamageConditionMode=IntegrityBelow",
            "Condition_Condition2_DamageThresholdPercent=50"])

    def test_a_disabled_ship_can_still_be_sunk_for_the_win(self):
        import campaign_data
        from unittest import mock
        m = TurnBack().mission(or_damaged=dict(mode="propulsion_all"))
        with mock.patch.object(campaign_data, "DAMAGE_STATE", self.TABLE):
            triggers, n, _text = TurnBack().render(m)
        off = next(l for l in triggers["Disabled: HeaveTo"]
                   if l.startswith("Action_DisableTriggers=")).split("=")[1].split(",")
        self.assertIn(f"Trigger{n['Turns back: HeaveTo']}", off)
        self.assertNotIn(f"Trigger{n['Objective met']}", off)
        self.assertIn("Condition_Condition1_DamageConditionMode=AllPropulsionInoperable",
                      triggers["Disabled: HeaveTo"])
        # Stopped where she lies, and her race still armed: a coaster whose
        # damage control restores her engines and who reaches the lane still
        # loses the mission.
        for line in ("Action_Units=Taskforce2Vessel1", "Action_UnitTelegraph=0"):
            self.assertIn(line, triggers["Disabled: HeaveTo"])
        self.assertNotIn(f"Trigger{n['Spoiler denied']}", off)
        # Sunk before she turns, the damage trigger goes with the chain.
        sunk = next(l for l in triggers["Spoiler met"]
                    if l.startswith("Action_DisableTriggers=")).split("=")[1].split(",")
        self.assertIn(f"Trigger{n['Disabled: HeaveTo']}", sunk)
        turn = next(l for l in triggers["Turns back: HeaveTo"]
                    if l.startswith("Action_DisableTriggers=")).split("=")[1].split(",")
        self.assertIn(f"Trigger{n['Disabled: HeaveTo']}", turn)
        self.assertIn(f"Trigger{n['Objective met']}", turn)

    def test_the_damage_event_still_requires_the_objective(self):
        # '<name>Disabled' completes the turn_back's objective as the
        # turn-back does, so a path waiting for it needs that objective.
        import campaign_data
        from unittest import mock
        m = TurnBack().mission(or_damaged=dict(mode="propulsion_all"))
        m["victory"]["any_of"].append(dict(
            name="Crippled", win="She is dead in the water.",
            also=[dict(kind="event", event="HeaveToDisabled"), dict(kind="afloat", units=["spoiler"])]))
        _placed, members = TurnBack().placement()
        with mock.patch.object(campaign_data, "DAMAGE_STATE", self.TABLE):
            self.assertEqual(set(bp.required_objectives(m, members)), {"Spoiler"})
            rl04 = importlib.import_module("red_line.rl04_the_order_to_withdraw")
            try:
                on = importlib.reload(rl04).MISSION
                self.assertEqual(set(bp.required_objectives(
                    on, {s: [s] for s in on["stations"]})), {"Spoiler"})
            finally:
                importlib.reload(rl04)

    def test_rl04_offers_no_engines_outcome_while_it_is_off(self):
        rl04 = importlib.import_module("red_line.rl04_the_order_to_withdraw")
        m = rl04.MISSION
        self.assertNotIn("engines", m["brief"])
        self.assertEqual([p["name"] for p in m["victory"]["any_of"]], ["Sunk", "HoveTo"])
        self.assertNotIn("or_damaged", m["turn_back"][0])
        import campaign_data
        from unittest import mock
        try:
            with mock.patch.object(campaign_data, "DAMAGE_STATE", self.TABLE):
                on = importlib.reload(rl04).MISSION
            self.assertIn("stop her engines", on["brief"])
            first_in = next(e for e in on["progress"] if e["name"] == "FirstIn")
            self.assertIn("MERIDIAN HARMONY is sunk, stopped or has hove to", first_in["intel"])
            self.assertEqual([p["name"] for p in on["victory"]["any_of"]],
                             ["Sunk", "HoveTo", "Crippled"])
            self.assertEqual(on["turn_back"][0]["or_damaged"], dict(mode="propulsion_all"))
        finally:
            importlib.reload(rl04)


class ProgressReports(unittest.TestCase):
    """progress (step 5 of the builder-grammar design): "Progress: <name>"
    triggers that report and do nothing else, which the zone check leaves
    alone."""

    def render(self, progress, **over):
        m = small_mission(progress=progress, **over)
        placed, members = small_placement()
        _name, text = bp.render(m, placed, members)
        return rendered(m, placed, members), _trigger_numbers(text), text, m, placed

    NEAR = dict(name="Near", units=["group"], intel="GROUP STAFF: The carrier is in the box.")

    def test_a_report_is_an_unshown_area_and_an_intel_line(self):
        triggers, _n, text, _m, _p = self.render([dict(self.NEAR)])
        lines = triggers["Progress: Near"]
        self.assertEqual(lines, [
            "Condition_Condition1_Type=UnitsInTheArea",
            "Condition_Condition1_PositionNM=-18.00,0,18.00",
            "Condition_Condition1_AreaRadiusNM=12",
            "Condition_Condition1_AreaDisplaySide=None",
            "Condition_Condition1_Units=Taskforce1Vessel2",
            "Condition_Condition1_MinimumUnits=1",
            "ConditionsCompleted=<Condition1>",
            "Action_Taskforce1_Intel=ProgressNearIntel"])
        self.assertIn("ProgressNearIntel=GROUP STAFF: The carrier is in the box.", text)

    def test_before_a_minute_and_after_another_report(self):
        later = dict(name="Later", units=["group"], after="Near", after_minutes=10,
                     intel="GROUP STAFF: Ten minutes in the box.")
        triggers, n, _text, _m, _p = self.render(
            [dict(self.NEAR, before_minutes=20), later])
        near = triggers["Progress: Near"]
        self.assertIn("Condition_Condition2_Type=Time", near)
        self.assertIn("Condition_Condition2_Time=1200", near)
        self.assertIn("ConditionsCompleted=<Condition1> AND NOT <Condition2>", near)
        self.assertIn(f"Action_EnableTriggers=Trigger{n['Progress: Later']}", near)
        self.assertIn(f"Action_ReactivateTriggers=Trigger{n['Progress: Later']}", near)
        self.assertEqual(triggers["Progress: Later"][0], "Disabled=True")
        self.assertIn("ConditionsCompleted=<Condition1> AND <Condition2>",
                      triggers["Progress: Later"])

    def test_a_report_that_cannot_mean_anything_stops_the_build(self):
        start = dict(name="Start", units=["group"], at=(-4.50, 128.70), radius=2,
                     intel="GROUP STAFF: Here.")
        for entries, why in (([start], "start inside"),
                             ([dict(self.NEAR, after="Nowhere")], "not an earlier entry"),
                             ([dict(self.NEAR, intel="STAFF|Close")], "progress\\[Near\\].intel"),
                             ([dict(self.NEAR, before_minutes=80)], "inside the window"),
                             ([dict(self.NEAR), dict(self.NEAR)], "unique"),
                             ([dict(self.NEAR, radius=0)], "radius above 0")):
            with self.subTest(why=why), self.assertRaisesRegex(SystemExit, why):
                self.render(entries)
        # Met at spawn is no report - unless it waits for a minute.
        self.assertIn("Progress: Start", self.render([dict(start, after_minutes=5)])[0])

    def test_the_zone_check_leaves_a_report_alone_and_holds_it_to_reporting(self):
        # Two miles off the escort's start: an objective circle there would
        # have to be kept clear of the escort's box; a report's need not,
        # once it waits for a minute.
        close = dict(name="Close", units=["escort"], at=(-4.383, 128.90), radius=2,
                     after_minutes=5, intel="BRIDGE: On station.")
        _t, _n, text, m, placed = self.render([close])
        with self.assertRaisesRegex(SystemExit, "Progress: Close|'Close'"):
            bp.check_zone_areas(m, placed, m["_zones"],
                                text.replace("Name=Progress: Close", "Name=Close"))
        # A report reports: one intel line, and enabling and reactivating
        # the reports after it. Anything else is refused.
        for extra in ("Action_ObjectivesCompleted=Withdrawal", "Action_Victory=Taskforce1",
                      "Action_EndMission=True", "Action_EnableTriggers=Trigger1",
                      "Action_DisableTriggers=Trigger1", "Action_VariableSet=X,True",
                      "Action_Units=Taskforce1Vessel1"):
            bad = text.replace("Action_Taskforce1_Intel=ProgressCloseIntel",
                               f"Action_Taskforce1_Intel=ProgressCloseIntel\n{extra}")
            with self.subTest(extra=extra), self.assertRaisesRegex(SystemExit, "a report reports"):
                bp.check_zone_areas(m, placed, m["_zones"], bad)
        # Without the minute, the escort set down inside the circle from its
        # box would bring the report at the first second.
        with self.assertRaisesRegex(SystemExit, "first second"):
            self.render([dict(close, after_minutes=None)])
        # The report on a unit no box holds is left alone.
        self.assertIn("Progress: Close", self.render([dict(close, after_minutes=None,
                                                           units=["spoiler"])])[0])

    def test_a_turn_back_silences_the_reports_on_her(self):
        m = TurnBack().mission()
        m["progress"] = [dict(name="Running", units=["spoiler"], at=(-4.70, 128.90), radius=2,
                              intel="GROUP STAFF: She is running.")]
        triggers, n, _text = TurnBack().render(m)
        off = next(l for l in triggers["Turns back: HeaveTo"]
                   if l.startswith("Action_DisableTriggers="))
        self.assertIn(f"Trigger{n['Progress: Running']}", off.split("=")[1].split(","))


class ExpressionIntegrity(unittest.TestCase):
    """trigger_integrity() parses ConditionsCompleted (step 2 (e))."""

    def problems(self, *triggers):
        text = "".join(f"[Trigger{i}]\nName=T{i}\n{body}\n"
                       for i, body in enumerate(triggers, 1))
        return coverage_check.trigger_integrity(HERE / "test.ini", text,
                                                coverage_check.blocks(text))

    AREA = ("Condition_Condition{n}_Type=UnitsInTheArea\n"
            "Condition_Condition{n}_Units=\n")

    def test_a_malformed_expression_is_a_problem(self):
        two = ("Condition_Condition1_Type=Time\nCondition_Condition1_Time=5\n"
               "Condition_Condition2_Type=Time\nCondition_Condition2_Time=6\n")
        three = two + "Condition_Condition3_Type=Time\nCondition_Condition3_Time=7\n"
        self.assertEqual(self.problems(two + "ConditionsCompleted=<Condition1> AND <Condition2>"), [])
        self.assertRegex(" ".join(self.problems(
            two + "ConditionsCompleted=<Condition1> AND (<Condition2>")), "does not parse")
        # Stock's own typo, 01 Red Sea Breakout 1988 line 273.
        self.assertRegex(" ".join(self.problems(
            three + "ConditionsCompleted=<Condition1> OR (<Condition2> AND <Condition>3)")),
            "'<Condition>3\\)' is not")
        self.assertRegex(" ".join(self.problems(
            two + "ConditionsCompleted=<Condition1> AND <Condition3>")),
            "no Condition_Condition3_Type")
        self.assertRegex(" ".join(self.problems(two + "ConditionsCompleted=<Condition1>")),
                         "Condition2 \\(Time\\) is never used")
        # Stock's shapes: Gulf of Sidra's bracketed mix, and AND NOT.
        self.assertEqual(self.problems(three + "ConditionsCompleted=<Condition1> AND "
                                       "(<Condition2> OR <Condition3>)"), [])
        self.assertEqual(self.problems(three + "ConditionsCompleted=(<Condition1> AND "
                                       "<Condition2>) OR <Condition3>"), [])
        self.assertEqual(self.problems(three + "ConditionsCompleted=<Condition1> AND NOT "
                                       "<Condition2> AND NOT <Condition3>"), [])
        # Shapes stock never writes, whose reading in game is unknown.
        for expr, why in (("<Condition1> OR <Condition2> AND <Condition3>", "share a bracket"),
                          ("<Condition1> AND <Condition2> OR <Condition3>", "share a bracket"),
                          ("NOT <Condition1> AND <Condition2> AND <Condition3>", "AND NOT"),
                          ("(<Condition1> AND <Condition2>) OR NOT <Condition3>", "AND NOT"),
                          ("<Condition1> AND NOT (<Condition2> OR <Condition3>)", "AND NOT"),
                          ("<Condition1> AND NOT NOT <Condition2> AND <Condition3>", "AND NOT"),
                          ("<Condition01> AND <Condition2> AND <Condition3>", "'<Condition01>'")):
            with self.subTest(expr=expr):
                self.assertRegex(" ".join(self.problems(three + f"ConditionsCompleted={expr}")), why)
        self.assertRegex(" ".join(self.problems(
            "Condition_Condition01_Type=Time\nCondition_Condition01_Time=5\n"
            "ConditionsCompleted=<Condition1>")), "leading zero")
        # Numbered conditions with nothing to join them.
        self.assertRegex(" ".join(self.problems("Condition_Condition1_Type=Time\n"
                                                "Condition_Condition1_Time=5\n")),
                         "no ConditionsCompleted")

    def test_a_trigger_condition_names_a_trigger_here(self):
        waits = ("Condition_Condition1_Type=TriggerCompleted\n"
                 "Condition_Condition1_Triggers={}\nConditionsCompleted=<Condition1>")
        self.assertRegex(" ".join(self.problems(waits.format("Trigger99"))),
                         "waits for 'Trigger99'")
        self.assertEqual(self.problems(waits.format("Trigger1")), [])
        # A section that is not a trigger never completes.
        text = ("[Mission]\nName=M\n[Taskforce1Vessel1]\nType=x\n[Trigger1]\nName=T1\n"
                + waits.format("{}") + "\n")
        for ref in ("Taskforce1Vessel1", "Mission"):
            body = text.format(ref)
            got = coverage_check.trigger_integrity(HERE / "test.ini", body,
                                                   coverage_check.blocks(body))
            self.assertRegex(" ".join(got), f"waits for '{ref}'", ref)
        body = text.format("Trigger1") + "Action_EnableTriggers=Taskforce1Vessel1\n"
        got = coverage_check.trigger_integrity(HERE / "test.ini", body, coverage_check.blocks(body))
        self.assertRegex(" ".join(got), "EnableTriggers names Taskforce1Vessel1")

    def test_not_in_an_area_needs_the_refresh(self):
        # Time=60 AND NOT an area, never reactivated: stock 05 Shadow of the
        # Enterprise's Trigger6 one-shot, refused on purpose (a SEST rule
        # stricter than stock). SEST has no one-shot NOT-area form: one that
        # must start late is a disabled refresh loop a Time trigger enables
        # (the opener below).
        lone = (self.AREA.format(n=2) + "Condition_Condition1_Type=Time\n"
                "Condition_Condition1_Time=60\n"
                "ConditionsCompleted=<Condition1> AND NOT <Condition2>")
        self.assertRegex(" ".join(self.problems(lone)), "no trigger refreshes")
        refresh = ("Condition_Condition1_Type=Time\nCondition_Condition1_Time=5\n"
                   "ConditionsCompleted=<Condition1>\n"
                   "Action_ReactivateTriggers=Trigger1,Trigger2")
        self.assertEqual(self.problems(lone, refresh), [])
        # A refresh that never runs, never loops or has no clock is none.
        never = "Disabled=True\n" + refresh
        once = refresh.replace("Trigger1,Trigger2", "Trigger1")
        untimed = refresh.replace("Condition_Condition1_Type=Time\nCondition_Condition1_Time=5",
                                  self.AREA.format(n=1).rstrip("\n"))
        for why, other in (("disabled and never enabled", never), ("one-shot", once),
                           ("no Time condition", untimed)):
            with self.subTest(why=why):
                self.assertRegex(" ".join(self.problems(lone, other)), "no trigger refreshes")
        # ...and a disabled refresh another trigger enables is one.
        opener = ("Condition_Condition1_Type=Time\nCondition_Condition1_Time=60\n"
                  "ConditionsCompleted=<Condition1>\nAction_EnableTriggers=Trigger2")
        self.assertEqual(self.problems(lone, never, opener), [])

    def test_not_on_a_time_or_a_loss_needs_nothing(self):
        for kind in ("Time\nCondition_Condition2_Time=60",
                     "UnitDestroyed\nCondition_Condition2_Units="):
            body = (self.AREA.format(n=1) + f"Condition_Condition2_Type={kind}\n"
                    "ConditionsCompleted=<Condition1> AND NOT <Condition2>")
            self.assertEqual(self.problems(body), [], kind)


STOCK = bp.ROOT / "mods-source" / "_vanilla" / "original" / "missions"


class UnseenObjective(unittest.TestCase):
    """('unseen', station): fails when the ENEMY classifies those player
    units, in stock's own shape; F(..., kind="unseen") ends the mission on it."""

    def mission(self, fatal=(), how=("unseen", "escort"), spec="25,-40,Complete"):
        m = small_mission()
        m["objectives"] = m["objectives"] + [("Unseen", "Stay unclassified", spec)]
        m["resolve"] = dict(m["resolve"], Unseen=how)
        m["fatal"] = list(fatal)
        return m

    def test_the_condition_is_stocks_own(self):
        stock = coverage_check.blocks(
            (STOCK / "Warsaw Pact" / "Operation Polar Fury 1985.ini").read_text(
                encoding="utf-8-sig", errors="replace"))["Trigger5"]
        want = [k for k in stock if k.startswith("Condition")]
        lines = rendered(self.mission())["Unseen classified by the enemy"]
        got = [l.partition("=")[0] for l in lines if l.startswith("Condition")]
        self.assertEqual(got, want)
        self.assertEqual(stock["Condition_Condition1_Taskforce"], "Taskforce2")

    def test_the_resolver_fails_the_objective(self):
        lines = rendered(self.mission())["Unseen classified by the enemy"]
        self.assertEqual(lines, [
            "Condition_Condition1_Type=UnitClassified",
            "Condition_Condition1_Taskforce=Taskforce2",
            "Condition_Condition1_Units=Taskforce1Vessel1",
            "Condition_Condition1_MinimumUnits=1",
            "ConditionsCompleted=<Condition1>",
            "Action_ObjectivesFailed=Unseen"])

    def test_the_fatal_ends_the_mission(self):
        triggers = rendered(self.mission(fatal=[F("Unseen", kind="unseen")]))
        lines = triggers["Unseen classified by the enemy - mission over"]
        for want in ("Condition_Condition1_Type=UnitClassified",
                     "Condition_Condition1_Taskforce=Taskforce2",
                     "Condition_Condition1_Units=Taskforce1Vessel1",
                     "Action_Victory=Taskforce2", "Action_ObjectivesFailed=Unseen",
                     "Action_EnableTriggers=Trigger1"):
            self.assertIn(want, lines)
        self.assertEqual(triggers["Mission exit"][-2:],
                         ["Action_EndMission=True", "Action_EndMissionDelay=0"])

    def test_a_fatal_may_name_a_subset_and_nothing_else(self):
        rendered(self.mission(fatal=[F("Unseen", ["escort"], kind="unseen")]))
        with self.assertRaisesRegex(SystemExit, "reporting the wrong ship"):
            rendered(self.mission(fatal=[F("Unseen", ["group"], kind="unseen")]))

    def test_only_the_players_units_can_be_unseen(self):
        with self.assertRaisesRegex(SystemExit, "Taskforce2Vessel1"):
            rendered(self.mission(how=("unseen", "spoiler")))
        with self.assertRaisesRegex(SystemExit, "Taskforce2Vessel1"):
            rendered(self.mission(fatal=[F("Unseen", ["spoiler"], kind="unseen")],
                                  how=("spare", "spoiler")))

    def test_it_only_fails_so_it_cannot_end_fail(self):
        with self.assertRaisesRegex(SystemExit, "ends Fail"):
            rendered(self.mission(spec="25,-40,Fail"))

    def test_the_resolver_names_stations_only(self):
        # protect reads a trailing count; unseen has none, and used to drop it
        for how in (("unseen", "escort", 2), ("unseen", ["escort", "group"])):
            with self.assertRaisesRegex(SystemExit, "names stations", msg=repr(how)):
                rendered(self.mission(how=how))

    def test_a_fatal_minimum_runs_from_one_to_the_count(self):
        two = ("unseen", "escort", "group")
        lines = rendered(self.mission(how=two, fatal=[F("Unseen", kind="unseen", minimum=2)]))[
            "Unseen classified by the enemy - mission over"]
        self.assertIn("Condition_Condition1_Units=Taskforce1Vessel1,Taskforce1Vessel2", lines)
        self.assertIn("Condition_Condition1_MinimumUnits=2", lines)
        for least in (0, 3):     # 0 ends the mission on its first tick; 3 never
            with self.assertRaisesRegex(SystemExit, "minimum= runs from 1"):
                rendered(self.mission(how=two, fatal=[F("Unseen", kind="unseen",
                                                        minimum=least)]))

    def test_an_unknown_fatal_kind_stops_the_build(self):
        with self.assertRaisesRegex(SystemExit, "'sighted'"):
            rendered(self.mission(fatal=[F("Unseen", ["escort"], kind="sighted")]))

    def test_unseen_units_are_not_escorted_hulls(self):
        placed, members = small_placement()
        m = self.mission(fatal=[F("Unseen", kind="unseen")])
        self.assertNotIn("Taskforce1Vessel1", bp.protected_tags(m, members))


class StandoffAndClosure(unittest.TestCase):
    """The standoff gate ignores a red unit that will not shoot and is not
    built to; the closure gate counts an armed boat as an escort and leaves
    a hull marked independent=True alone. Real units, placed by the builder
    on the coastline extract, well south of the Bight."""

    STATIONS = {"tender": S(-47.50, 140.50, "Tender"),
                "boat": S(-47.50, 140.70, "Boat"),          # 8 NM east
                "far_boat": S(-47.50, 141.20, "Far boat"),  # 28 NM east
                "decoy": S(-47.50, 142.00, "Decoy"),        # 61 NM east
                "spoiler": S(-47.53, 140.50, "In company")}  # 1.8 NM south

    TENDER = dict(side="blue", mod="_vanilla", type="civ_ms_kommunist",
                  station="tender", weapons="Hold")
    DECOY = dict(side="blue", mod="modern-plan-systems", type="plan_type_054a_p5",
                 station="decoy", weapons="Hold")
    BOAT = dict(side="blue", mod="plan-submarines", type="plan_ss_type_039c",
                station="boat", depth="belowlayer", weapons="Hold")

    def setUp(self):
        for lst in (bp.PLACEMENT_PROBLEMS, bp.COAST_CHECKED, bp.CLOSURE_PROBLEMS,
                    bp.CLOSURE_NOTES, bp.REACH_PROBLEMS):
            del lst[:]

    def placed(self, units):
        m = dict(key="Test Quiet Side", num="06", group="core", centre=(-47.5, 140.5),
                 minutes=80, role="escort", stations=self.STATIONS,
                 units=[dict(u) for u in units],
                 victory=dict(kind="arrive", station="tender", at=(-47.30, 140.20),
                              radius=6, objective="Rendezvous"),
                 objectives=[("Rendezvous", "Meet", "35,-35,Fail,Main")],
                 resolve={"Rendezvous": "victory"}, fatal=[])
        placed, members, _credits, _far = bp.place(m, bp.CoastPlacer(bp.coast_data(), m))
        self.assertEqual(bp.PLACEMENT_PROBLEMS, [])
        return m, placed, members

    def standoff(self, red):
        m, placed, members = self.placed([self.TENDER, self.DECOY, red])
        bp.check_reach(m, placed, members)
        return [p for p in bp.REACH_PROBLEMS if "opens with red" in p]

    def closure(self, units):
        m, placed, members = self.placed(units)
        bp.check_closure(m, placed, members)
        return bp.CLOSURE_PROBLEMS

    def test_a_passive_spoiler_may_start_in_company(self):
        self.assertEqual(self.standoff(dict(
            side="red", mod="auxilliary-merchant-pack", type="ran_ms_super_p",
            station="spoiler", weapons="Hold")), [])

    def test_the_same_hull_weapons_free_may_not(self):
        self.assertEqual(len(self.standoff(dict(
            side="red", mod="auxilliary-merchant-pack", type="ran_ms_super_p",
            station="spoiler", weapons="Free"))), 1)

    def test_a_warship_at_hold_may_not(self):
        self.assertEqual(len(self.standoff(dict(
            side="red", mod="SEST_RAN_Fleet", type="ran_ffh_anzac",
            station="spoiler", weapons="Hold"))), 1)

    @staticmethod
    def mod_read_for(uid):
        """The catalogue id of the mod whose unit file the game reads for uid.
        The roster check wants the mod a unit is there for; which one that is
        moves with the authors (the 15 Dec 2026 capture: Modern US Navy began
        shipping its own Ohio and outranks the submarine pack)."""
        kind, _path = bp.unit_file(uid)
        token = bp.owner(f"{kind}/{uid}.ini")
        return next(m["id"] for m in bp.catalog()["mods"] if str(m["workshop_id"]) == token)

    def test_a_role_the_builder_does_not_name_is_not_passive(self):
        # Role=SSGN is in neither list, so is_combat() says no; a 1,000 NM
        # Tomahawk boat at Hold must still not start inside the standoff.
        self.assertFalse(bp.is_combat("usn_ssgn_ohio"))
        self.assertFalse(bp.is_passive("usn_ssgn_ohio"))
        self.assertTrue(bp.is_passive("ran_ms_super_p"))
        self.assertEqual(len(self.standoff(dict(
            side="red", mod=self.mod_read_for("usn_ssgn_ohio"), type="usn_ssgn_ohio",
            station="spoiler", depth="periscope", weapons="Hold"))), 1)

    def test_the_decoy_alone_is_too_far_to_escort(self):
        problems = self.closure([self.TENDER, self.DECOY])
        self.assertEqual(len(problems), 1)
        self.assertIn("Taskforce1Vessel1 (civ_ms_kommunist) is protected", problems[0])
        self.assertIn("at 24 kn", problems[0])

    def test_an_armed_boat_escorts_her_tender(self):
        self.assertEqual(self.closure([self.TENDER, self.DECOY, self.BOAT]), [])

    def test_a_boat_is_held_to_a_boats_speed(self):
        problems = self.closure([self.TENDER, dict(self.BOAT, station="far_boat")])
        self.assertEqual(len(problems), 1)
        self.assertIn("at 10 kn", problems[0])

    def test_an_independent_hull_is_not_measured(self):
        self.assertEqual(self.closure([dict(self.TENDER, independent=True),
                                       self.DECOY]), [])

    def test_only_the_players_hulls_can_be_independent(self):
        with self.assertRaises(SystemExit):
            self.placed([self.TENDER, dict(
                side="red", mod="auxilliary-merchant-pack", type="ran_ms_super_p",
                station="spoiler", weapons="Hold", independent=True)])


class OpeningRanges(StandoffAndClosure):
    """check_opening: a red unit weapons free at the start must not already
    be inside the fight - a boat or a ship inside 25 NM of the player's
    nearest hull, a ship in anti-ship reach with a drone over her target.
    A pinned Hold or Tight, a contact= reason and range each clear it, and
    the status counted is the one the game gives the unit."""

    STATIONS = dict(StandoffAndClosure.STATIONS,
                    eye=S(-47.52, 140.52, "Drone", alt=10000))
    SUB = dict(side="red", mod="plan-submarines", type="plan_ss_type_039c",
               station="boat", depth="belowlayer")
    PEYKAAP = dict(side="red", mod="red-storm-arsenal", type="ir_ptg_peykaap_3",
                   station="far_boat")
    DRONE = dict(side="red", mod="small-medium-uav-series", type="usn_ForpostR705",
                 station="eye", alt=10000)

    def setUp(self):
        super().setUp()
        del bp.OPENING_PROBLEMS[:]

    def opening(self, units):
        m, placed, _members = self.placed([self.TENDER] + units)
        bp.check_opening(m, placed)
        return bp.OPENING_PROBLEMS

    def test_a_free_boat_inside_25_nm_is_refused(self):
        problems = self.opening([self.SUB])
        self.assertEqual(len(problems), 1)
        self.assertIn("inside 25 NM", problems[0])

    def test_the_same_boat_tight_is_not(self):
        self.assertEqual(self.opening([dict(self.SUB, weapons="Tight")]), [])

    def test_a_stated_contact_is_not(self):
        self.assertEqual(self.opening([dict(
            self.SUB, contact="the briefing puts her in the box")]), [])

    def test_the_same_boat_28_nm_out_is_not(self):
        self.assertEqual(self.opening([dict(self.SUB, station="far_boat")]), [])

    def test_the_distance_is_the_true_one(self):
        # 33 arcminutes of longitude at 47.5 S are 33 miles in the file and
        # 22 in the game.
        self.STATIONS = dict(self.STATIONS, near=S(-47.50, 141.05, "Near boat"))
        problems = self.opening([dict(self.SUB, station="near")])
        self.assertEqual(len(problems), 1)
        self.assertIn("starts weapons free 22 NM from", problems[0])

    def test_a_status_the_game_does_not_keep_is_free(self):
        # WeaponStatus alone is overwritten as the mission loads; only the
        # pin counts, or weapon systems that are off.
        m, placed, _members = self.placed([self.TENDER, dict(self.SUB, weapons="Hold")])
        (tag, keys, _n, _x), = placed["Taskforce2Submarine"]
        bp.check_opening(m, placed)
        self.assertEqual(bp.OPENING_PROBLEMS, [])
        del keys["OverrideWeaponStatus"]
        bp.check_opening(m, placed)
        self.assertEqual(len(bp.OPENING_PROBLEMS), 1)
        del bp.OPENING_PROBLEMS[:]
        bp.check_opening(dict(m, _armed=[(tag, 20)]), placed)
        self.assertEqual(bp.OPENING_PROBLEMS, [])

    def test_a_tight_boats_missiles_need_a_quiet_track(self):
        # The one thing a pinned Tight boat still does first in the game:
        # fire anti-ship missiles at a ship her side has classified.
        boat = dict(self.SUB, station="far_boat", weapons="Tight")
        self.assertEqual(self.opening([boat]), [])
        del bp.OPENING_PROBLEMS[:]
        problems = self.opening([boat, dict(self.DRONE, weapons="Hold")])
        self.assertEqual(len(problems), 1)
        self.assertIn("a boat on Tight still fires", problems[0])
        del bp.OPENING_PROBLEMS[:]
        self.assertEqual(self.opening([dict(boat, weapons="Hold"),
                                       dict(self.DRONE, weapons="Hold")]), [])

    def test_torpedoes_can_be_left_out_of_the_reach(self):
        # A Kilo has torpedoes only: on Tight she has nothing to fire first.
        self.assertGreater(bp.ship_reach("plan_ss_kilo", None), 0)
        self.assertEqual(bp.ship_reach("plan_ss_kilo", None, torpedoes=False), 0)
        self.assertGreater(bp.ship_reach("plan_ss_type_039c", None, torpedoes=False), 25)

    def test_a_ship_in_reach_with_a_drone_over_her_target_is_refused(self):
        self.assertEqual(self.opening([self.PEYKAAP]), [])
        problems = self.opening([self.PEYKAAP, self.DRONE])
        self.assertEqual(len(problems), 1)
        self.assertIn("giving the track", problems[0])

    def test_only_red_units_take_a_contact_reason(self):
        with self.assertRaises(SystemExit):
            self.placed([dict(self.TENDER, contact="why")])

    def test_ship_reach_reads_the_torpedo_room(self):
        # The Virginia's tubes name no round; her Mk 48s are listed only in
        # the [TorpedoRoom] the tubes feed from. Read as unarmed, RL02's boat
        # passed the gate 21 NM from the escort.
        self.assertGreaterEqual(bp.ship_reach("usn_ssn_virginia_block2", None), 20)

    def test_ship_reach_ignores_sonobuoys(self):
        # The Ka-28's sonobuoys read 100 NM in reach(); its torpedo is what
        # can hit a ship.
        kind_dir, path = bp.unit_file("plan_ka-28")
        fit, _why = bp.pick_loadout("plan_ka-28", path, None)
        self.assertGreaterEqual(bp.reach("plan_ka-28", kind_dir, path, fit), 100)
        self.assertGreater(bp.ship_reach("plan_ka-28", fit), 0)
        self.assertLess(bp.ship_reach("plan_ka-28", fit), 10)

    def test_a_ship_with_dated_fits_sails_the_fit_in_service_by_the_mission_year(self):
        # Euromod's Anzac dates its fits (Default 2011, AMCAP 2019, AMCAP Late
        # 2025). Writing Default sent a 2028 campaign out without NSM.
        kind_dir, path = bp.unit_file("ran_ffh_anzac")
        self.assertEqual(bp.pick_loadout("ran_ffh_anzac", path, None, 2028)[0], "AMCAP Late")
        self.assertEqual(bp.pick_loadout("ran_ffh_anzac", path, None, 2020)[0], "AMCAP")
        self.assertEqual(bp.pick_loadout("ran_ffh_anzac", path, None, 2015)[0], "Default")
        # a declared fit still wins, and no year keeps the old rule
        self.assertEqual(bp.pick_loadout("ran_ffh_anzac", path, "AMCAP", 2028)[0], "AMCAP")
        self.assertEqual(bp.pick_loadout("ran_ffh_anzac", path, None)[0], "Default")
        # ties go to the first offered: the Hobart's five 2025 fits -> Late
        _k, hob = bp.unit_file("ran_ddg_hobart")
        self.assertEqual(bp.pick_loadout("ran_ddg_hobart", hob, None, 2028)[0], "Late")


class QuietOpening(OpeningRanges):
    """The stricter gate of 13 October (Fujian's Shadow): nothing red can fire
    in the first OPENING_QUIET_MIN minutes. A standoff bomber may not start
    inside its own launch range however long it is; a radar aircraft's
    picture is a track for every ship and boat; air-to-air reach counts; a
    unit that joins later (enter=) is held to the raid rule where it joins."""

    STATIONS = dict(OpeningRanges.STATIONS,
                    bomber=S(-47.50, 143.80, "Bomber", alt=30000),   # 134 NM east
                    aew=S(-47.50, 142.20, "AEW", alt=26000),         # 69 NM east
                    cap=S(-47.50, 142.10, "CAP", alt=30000),         # 65 NM east
                    patrol=S(-47.50, 140.40, "Patrol", alt=20000))   # over the tender
    BOMBER = dict(side="red", mod="plaaf-aircraft-pack", type="plaaf_h-6k_late",
                  station="bomber", loadout="AntiShip")
    AEW = dict(side="red", mod="type-003-004-maneuverwarfare", type="pla_kj-600",
               station="aew", weapons="Hold")
    RED_BOAT = dict(side="red", mod="plan-submarines", type="plan_ssn_type_093b",
                station="far_boat", depth="belowlayer")
    J16 = dict(side="red", mod="j-16-multirole", type="plaaf_j16", station="cap")
    # A player aircraft in the air, with the blue 054A (DECOY) as its deck.
    HELO = dict(side="blue", mod="modern-plan-systems", type="plan_z-9c",
                station="patrol", weapons="Hold")

    def opening(self, units):
        del bp.OPENING_PROBLEMS[:]
        return super().opening(units)

    def test_a_standoff_bomber_in_its_own_reach_is_refused(self):
        problems = self.opening([self.BOMBER])
        self.assertEqual(len(problems), 1)
        self.assertIn("so the raid is seen coming", problems[0])

    def test_the_same_bomber_joining_after_the_quiet_minutes_is_a_raid(self):
        self.assertEqual(self.opening([dict(self.BOMBER, enter=10)]), [])

    def test_joining_inside_the_quiet_minutes_is_the_start(self):
        self.assertEqual(len(self.opening([dict(self.BOMBER, enter=3)])), 1)

    def test_a_radar_aircraft_gives_a_boat_her_track(self):
        self.assertEqual(self.opening([self.RED_BOAT]), [])
        problems = self.opening([self.RED_BOAT, self.AEW])
        self.assertEqual(len(problems), 1)
        self.assertIn("radar on her", problems[0])
        self.assertEqual(self.opening([self.RED_BOAT, dict(self.AEW, enter=8)]), [])

    def test_a_fighter_in_air_to_air_reach_of_a_player_aircraft_is_refused(self):
        problems = self.opening([self.DECOY, self.HELO, self.J16])
        self.assertEqual(len(problems), 1)
        self.assertIn("air-to-air reach", problems[0])
        self.assertEqual(self.opening([self.DECOY, self.HELO, dict(self.J16, enter=5)]), [])
        # On Tight she does not close to shoot, but shoots what is in range.
        problems = self.opening([self.DECOY, self.HELO, dict(self.J16, weapons="Tight")])
        self.assertEqual(len(problems), 1)
        self.assertIn("an aircraft on Tight still fires", problems[0])
        self.assertEqual(self.opening([self.DECOY, self.HELO,
                                       dict(self.J16, weapons="Hold")]), [])

    def test_a_ships_missiles_are_measured_against_every_aircraft(self):
        # A helicopter below her horizon is the nearest; the one behind it at
        # 20,000 feet is the one in reach.
        self.STATIONS = dict(self.STATIONS, low=S(-47.50, 140.60, "Low", alt=200))
        ship = dict(side="red", mod="modern-plan-systems", type="plan_type_052d_p3",
                    station="decoy")
        escort = dict(self.DECOY, station="boat")
        low = dict(self.HELO, station="low", alt=200)
        self.assertEqual(self.opening([escort, low, ship]), [])
        problems = self.opening([escort, low, self.HELO, ship])
        self.assertEqual(len(problems), 1)
        self.assertIn("NM SAM reach", problems[0])
        self.assertEqual(self.opening([escort, low, self.HELO, dict(ship, arm=5)]), [])

    def test_a_round_is_what_its_own_section_says(self):
        # The PLA AEP's overlays open with a motor, [Launch_MainMotor]
        # Type=StageExhaust, before the round's own [General] is read.
        self.assertEqual(bp.round_kind("plan_hhq-9c"), ("Missile", "AAW"))
        self.assertEqual(bp.round_kind("plan_hq-16c"), ("Missile", "AAW"))
        self.assertEqual(bp.round_kind("plan_yj-83a"), ("Missile", "ASuW"))
        self.assertEqual(bp.round_kind("plan_yu-7c_ship")[0], "Torpedo")
        self.assertEqual(bp.round_kind("no_such_round"), (None, None))
        self.assertGreater(bp.air_reach("plan_type_052d_p3", None), 200)
        self.assertGreater(bp.air_reach("plan_type_054a_p5", None), 40)

    def test_enter_switches_the_unit_off_until_its_minute(self):
        m, placed, _members = self.placed([self.TENDER, dict(self.BOMBER, enter=7.5)])
        (tag, keys, _n, _x), = placed["Taskforce2Aircraft"]
        self.assertEqual(keys["Disabled"], "True")
        self.assertEqual(m["_enter"], {tag: 7.5})

    def test_enter_is_a_red_minute_inside_the_plan(self):
        for bad in (dict(self.TENDER, enter=5), dict(self.BOMBER, enter=0),
                    dict(self.BOMBER, enter=80), dict(self.BOMBER, enter=True)):
            with self.assertRaises(SystemExit, msg=repr(bad)):
                self.placed([self.TENDER, bad] if bad["side"] == "red" else [bad])

    def test_a_blue_receiver_that_relies_on_a_tanker_may_join_late(self):
        # its minute is its place in the tanker's queue; any other blue
        # aircraft may not (test above, and the small-UAV rule)
        m = next(m for m in MISSIONS if m["num"] == "07" and m["key"] == "Long Way Home")
        for reliant in (True, False):
            mission = copy.deepcopy(m)
            bomber = next(u for u in mission["units"] if u.get("name") == "Raider 21")
            bomber["enter"], bomber["relies_on_tanker"] = 3, reliant
            place = lambda: bp.place(mission, bp.CoastPlacer(bp.coast_data(mission), mission))
            if reliant:
                place()
                self.assertIn(3, mission["_enter"].values())
            else:
                with self.assertRaisesRegex(SystemExit, "rely on a tanker"):
                    place()


class JoiningTrigger(unittest.TestCase):
    """enter= on the page: Disabled=True on the unit and stock's own timed
    Action_SetEnabledStatus trigger (01A Senkaku Run Trigger4), checked by
    the pack checker; and one formation joins together."""

    def test_the_trigger_is_stocks_and_the_checker_reads_it(self):
        placed, members = small_placement()
        placed["Taskforce2Aircraft"][0][1]["Disabled"] = "True"
        m = small_mission(_enter={"Taskforce2Aircraft1": 7})
        triggers = rendered(m, placed, members)
        self.assertEqual(triggers["Joins at minute 7"],
                         ["Condition_Condition1_Type=Time",
                          "Condition_Condition1_Time=420",
                          "ConditionsCompleted=<Condition1>",
                          "Action_SetEnabledStatus=True",
                          "Action_Units=Taskforce2Aircraft1"])
        _name, text = bp.render(small_mission(), placed, members)
        problems = coverage_check.trigger_integrity(HERE / "t.ini", text,
                                                    coverage_check.blocks(text))
        self.assertTrue(any("Disabled=True and no trigger switches it on" in p
                            for p in problems), problems)

    def test_one_formation_joins_at_one_minute(self):
        placed, members = small_placement()
        placed["Taskforce2Aircraft"].append(
            ("Taskforce2Aircraft2", _keys("usn_p8", 30.5, 36), None, False))
        members["red_air"].append("Taskforce2Aircraft2")
        with self.assertRaisesRegex(SystemExit, "join at different minutes"):
            bp.render(small_mission(_enter={"Taskforce2Aircraft1": 7}), placed, members)


class DeckLists(unittest.TestCase):
    """deck_fit reads the deck the way the game does: the `Helicopters`
    wildcard takes every helicopter (29 vanilla hulls, the Burkes among
    them - refused here until 13 Oct), and SEST Cross-Deck's extended list
    replaces the winning file's where a stub is built."""

    def test_the_helicopters_wildcard_takes_a_helicopter_and_not_a_jet(self):
        self.assertEqual(bp.unit_value("usn_ddg_burke_f3_125", "AircraftSupported"),
                         "Helicopters")
        self.assertEqual(bp.deck_fit("usn_mh-60r", "Helicopter", "usn_ddg_burke_f3_125", True), 0)
        self.assertIsNone(bp.deck_fit("usn_f-35c", "Aircraft", "usn_ddg_burke_f3_125", True))

    def test_a_cross_deck_stub_extends_the_deck(self):
        tmp = Path(tempfile.mkdtemp())
        saved = bp.CROSS_DECK
        bp.CROSS_DECK = tmp
        try:
            self.assertIsNone(bp.deck_fit("usn_mh-60r", "Helicopter", "rn_ddg_type45_26", True))
            (tmp / "rn_ddg_type45_26_CrossDeck_SEST.ini").write_text(
                "#!extend vessels/rn_ddg_type45_26.ini\n\n[FlightDeck]\n"
                "AircraftSupported=rn_sea_lynx_mk8,rn_merlin_hm2,rn_aw159,usn_mh-60r\n",
                encoding="utf-8")
            self.assertEqual(bp.deck_fit("usn_mh-60r", "Helicopter", "rn_ddg_type45_26", True), 0)
            self.assertIsNone(bp.deck_fit("fr_nh90", "Helicopter", "rn_ddg_type45_26", True))
        finally:
            bp.CROSS_DECK = saved
            shutil.rmtree(tmp, ignore_errors=True)

    def test_the_built_pack_keeps_every_type_the_hull_listed(self):
        stubs = sorted(bp.CROSS_DECK.glob("*_CrossDeck_SEST.ini"))
        if not stubs:
            self.skipTest("SEST Cross-Deck not built")
        for stub in stubs:
            # The game keys a stub by its #!extend line; the file name is the
            # hull id spelt in ASCII (cross-deck's stub_name).
            text = stub.read_text(encoding="utf-8")
            head = re.match(r"#!extend vessels/([^\n/]+)\.ini\n", text)
            self.assertTrue(head, stub.name)
            uid = head.group(1)
            self.assertEqual(stub.name, cross_deck().stub_name(uid))
            own = bp.unit_value(uid, "AircraftSupported")
            self.assertTrue(own and "Helicopters" not in own, uid)
            # The campaign reads this stub's list for the hull, under either name.
            listed = re.search(r"^AircraftSupported=([^\n/]*)", text, re.M).group(1).strip()
            self.assertEqual(bp.deck_types(uid), listed, uid)
            new = bp.deck_types(uid).split(",")
            self.assertEqual(new[:len(own.split(","))], own.split(","), uid)
            self.assertEqual(len(new), len(set(new)), uid)


class RacetrackLoop(unittest.TestCase):
    """loop=True flies a patrol aircraft's route until the clock runs out,
    in stock's own form; nothing else may loop."""

    STATIONS = {"red_air": S(-47.60, 140.60, "Barrier patrol", alt=15000),
                "ship": S(-47.50, 140.50, "Ship"),
                "airliner": S(-47.40, 140.40, "Airliner", alt=35000)}
    TRACK = [(-47.05, 140.15, 15000), (-47.65, 139.85, 15000)]
    P8 = dict(side="red", mod="p-8-poseidon", type="usn_p8", station="red_air",
              squadron="Squadron3", loadout="ASW", weapons="Hold", route=TRACK)

    def setUp(self):
        del bp.PLACEMENT_PROBLEMS[:]

    def waypoints(self, unit):
        m = dict(key="Test Barrier", num="05", group="core", centre=(-47.5, 140.5),
                 minutes=120, stations=self.STATIONS, units=[unit])
        placed, _members, _credits, _far = bp.place(m, bp.CoastPlacer(bp.coast_data(), m))
        return next(keys for entries in placed.values()
                    for _tag, keys, _n, _x in entries).get("Waypoints")

    def test_a_looped_patrol_ends_on_stocks_token(self):
        self.assertEqual(self.waypoints(dict(self.P8, loop=True)),
                         "-21.00,15000,27.00|-39.00,15000,-9.00|Loop")

    def test_without_loop_the_route_is_as_before(self):
        self.assertEqual(self.waypoints(self.P8),
                         "-21.00,15000,27.00|-39.00,15000,-9.00")

    def test_a_ship_an_unrouted_aircraft_and_an_airliner_may_not(self):
        for unit in (dict(side="blue", mod="modern-plan-systems",
                          type="plan_type_054a_p5", station="ship",
                          route=[(-47.40, 140.80, 0)], loop=True),
                     dict({k: v for k, v in self.P8.items() if k != "route"},
                          loop=True),
                     dict(side="neutral", mod="civil-aircraft-airbus", type="civ_a330",
                          station="airliner", route=[(-40.0, 150.0, 35000)],
                          loop=True)):
            with self.assertRaises(SystemExit) as caught:
                self.waypoints(unit)
            self.assertIn("loop", str(caught.exception.code))


SIGNAL = dict(file="99_test_signal", form="signal",
              header=[("FROM", "FLEET HQ"), ("TO", "COMMANDER CARRIER TASK GROUP")],
              body=["1. THE GROUP IS NOT AT WAR WITH ANY STATE."],
              note="Para 3 is the order.")
LOG = dict(file="99_test_log", form="log", ship="Test Ship", master="A. Test",
           date="28 November 2028", entries=[("0510", "Group turned north-west.")],
           note="Acknowledged.  - A.T.")
INTSUM = dict(file="99_test_intsum", form="intsum", org="Fleet HQ", ref="INTSUM 01",
              date="22 December 2028", subject="Test", body=["The picture."])


@unittest.skipIf(make_art is None, "Pillow is not installed")
class StoryArt(unittest.TestCase):
    """The page labels a campaign played from the other side needs, and only
    the map tiles something stands on."""

    def setUp(self):
        self.tmp = Path(tempfile.mkdtemp(prefix="sest-art-test-"))

    def tearDown(self):
        shutil.rmtree(self.tmp, ignore_errors=True)

    def png(self, draw, *args, **kw):
        out = self.tmp / "page.png"
        with contextlib.redirect_stdout(io.StringIO()):
            draw(out, *args, **kw)
        return out.read_bytes()

    def render_all(self, events, **kw):
        with contextlib.redirect_stdout(io.StringIO()):
            make_art.render_all(self.tmp / "camp", [], events, "sest-test",
                                "Test", "Subtitle", **kw)
        return self.tmp / "camp" / "art"

    def signal(self, **kw):
        return self.png(make_art.signal, SIGNAL["header"], SIGNAL["body"],
                        note=SIGNAL["note"], **kw)

    def log(self, **kw):
        return self.png(make_art.log, LOG["ship"], LOG["master"], LOG["date"],
                        LOG["entries"], note=LOG["note"], **kw)

    def test_the_defaults_draw_what_they_drew(self):
        self.assertEqual(self.signal(), self.signal(note_label="ANALYST NOTE"))
        self.assertEqual(self.log(), self.log(heading="DECK LOG EXTRACT",
                                              master_label="MASTER",
                                              note_label="MASTER'S NOTE"))

    def test_each_label_changes_the_page(self):
        self.assertNotEqual(self.signal(), self.signal(note_label="SENDER'S NOTE"))
        for key, value in (("heading", "LOG EXTRACT"), ("master_label", "CAPTAIN"),
                           ("note_label", "CAPTAIN'S NOTE")):
            self.assertNotEqual(self.log(), self.log(**{key: value}), key)

    def test_render_all_passes_the_event_keys_through(self):
        art = self.render_all([
            dict(SIGNAL, note_label="SENDER'S NOTE"),
            dict(LOG, log_heading="LOG EXTRACT", master_label="CAPTAIN",
                 note_label="CAPTAIN'S NOTE"),
            dict(INTSUM, marking="SECRET  //  FLEET HQ ONLY")])
        self.assertEqual((art / "99_test_signal_image.png").read_bytes(),
                         self.signal(note_label="SENDER'S NOTE"))
        self.assertEqual((art / "99_test_log_image.png").read_bytes(),
                         self.log(heading="LOG EXTRACT", master_label="CAPTAIN",
                                  note_label="CAPTAIN'S NOTE"))
        self.assertEqual((art / "99_test_intsum_image.png").read_bytes(),
                         self.png(make_art.intsum, INTSUM["org"], INTSUM["ref"],
                                  INTSUM["date"], INTSUM["subject"], INTSUM["body"],
                                  marking="SECRET  //  FLEET HQ ONLY"))

    def test_only_the_tiles_the_events_stand_on_are_written(self):
        events = [SIGNAL, LOG]
        art = self.render_all(events, tiles={bp.event_tile(e) for e in events})
        self.assertEqual(sorted(f.name for f in art.glob("bkg_tile_*.png")),
                         ["bkg_tile_message.png"])

    def test_a_tile_that_is_not_one_stops_the_build(self):
        with self.assertRaisesRegex(SystemExit, "no map tile called press"):
            self.render_all([SIGNAL], tiles={"press", "message"})
        self.assertFalse((self.tmp / "camp").exists())

    def test_the_tile_rule(self):
        self.assertEqual(bp.event_tile(dict(file="x")), "newspaper")
        self.assertEqual({bp.event_tile(e) for e in (SIGNAL, LOG, INTSUM)}, {"message"})


@unittest.skipIf(make_art is None, "Pillow is not installed")
class CardFrame(unittest.TestCase):
    """The mission card's chart holds the whole objective ring, not only its
    centre, and the card's title stays off the chart."""

    # The ceasefire-morning card: the group ahead, the box 21 NM up its
    # course, 12 NM across - wider than the margin the marks leave.
    MARKS = [(0.0, 9.0, "ship"), (-12.0, 6.0, "ship"), (-18.0, 12.0, "ship"),
             (-1.2, 7.8, "air")]

    @staticmethod
    def square(afloat, goal):
        x0, z1, span = make_art.plot_extent(afloat, goal)
        return x0, x0 + span, z1 - span, z1

    def assertInside(self, goal, square):
        w, e, s, n = square
        gx, gz, r = goal
        self.assertTrue(w <= gx - r and gx + r <= e and s <= gz - r and gz + r <= n,
                        f"ring {goal} leaves the chart {square}")

    def test_a_wide_ring_is_framed_whole(self):
        goal = (-30.12, 16.74, 12.0)
        self.assertInside(goal, self.square(self.MARKS, goal))

    def test_a_ring_that_fits_is_framed_as_before(self):
        # The old rule: the marks and the ring's centre, with 42% to spare.
        goal = (-6.0, 8.0, 3.0)
        xs = [x for x, _z, _k in self.MARKS] + [goal[0]]
        zs = [z for _x, z, _k in self.MARKS] + [goal[1]]
        span = max(max(xs) - min(xs), max(zs) - min(zs), 20.0) * 1.42
        x0 = (min(xs) + max(xs)) / 2 - span / 2
        z1 = (min(zs) + max(zs)) / 2 + span / 2
        self.assertEqual(make_art.plot_extent(self.MARKS, goal), (x0, z1, span))
        self.assertInside(goal, self.square(self.MARKS, goal))

    def test_no_objective_frames_the_marks(self):
        x0, z1, span = make_art.plot_extent(self.MARKS, None)
        self.assertAlmostEqual(span, 20.0 * 1.42)

    @staticmethod
    def measure(line, px):
        from PIL import Image, ImageDraw
        d = ImageDraw.Draw(Image.new("RGB", (8, 8)))
        return d.textlength(line, font=make_art.font(px, True))

    # The card's own geometry: the chart's frame starts at 1188 px on the
    # 2x canvas and the title at 86, 40 px clear of it.
    ROOM = make_art.SHEET_W * 2 - 1100 - 80 - 40 - 86 if make_art else 0

    def test_a_wide_title_is_set_smaller_to_clear_the_chart(self):
        for title in (["UNDER THE", "CONVERGENCE"], ["BROKEN WAKE"]):
            self.assertGreater(max(self.measure(l, 132) for l in title), self.ROOM)
            size = make_art.title_size(title, self.ROOM, self.measure)
            self.assertLess(size, 132)
            self.assertLessEqual(max(self.measure(l, size) for l in title), self.ROOM)

    def test_a_title_that_fits_keeps_its_size(self):
        self.assertEqual(make_art.title_size(["THE QUIET", "PASSENGER"], self.ROOM,
                                             self.measure), 132)


@unittest.skipIf(make_art is None, "Pillow is not installed")
class BackdropFrame(unittest.TestCase):
    """The campaign backdrop keeps its campaign marks off the chart's top edge
    and clear of the title at the bottom, however tall the theatre."""

    @staticmethod
    def old_rule(marks):
        # 2.2 degrees round the marks, then padded out to the frame's aspect.
        W, H = make_art.W, make_art.H
        lats, lons = [m[1] for m in marks], [m[2] for m in marks]
        la0, la1 = min(lats) - 2.2, max(lats) + 2.2
        lo0, lo1 = min(lons) - 2.2, max(lons) + 2.2
        if (lo1 - lo0) / (la1 - la0) < W / H:
            need, mid = (la1 - la0) * W / H, (lo0 + lo1) / 2
            return la0, la1, mid - need / 2, mid + need / 2
        need, mid = (lo1 - lo0) * H / W, (la0 + la1) / 2
        return mid - need / 2, mid + need / 2, lo0, lo1

    def test_a_tall_theatre_keeps_its_marks_off_the_edges(self):
        # The equator to 47 South: 2.2 degrees left the first and last marks
        # on the frame's edge.
        marks = [("RL01", 1.3, 126.7, True), ("RL02", -0.5, 135.8, True),
                 ("RL03", -5.6, 131.5, True), ("RL04", -4.6, 128.9, True),
                 ("RL05", -47.5, 140.5, True), ("RL06", -46.3, 166.0, True)]
        H, W = make_art.H, make_art.W
        s, n, w, e = self.old_rule(marks)
        self.assertLess((n - 1.3) / (n - s) * H, 100)
        s, n, w, e = make_art.backdrop_frame(marks)
        self.assertGreaterEqual((n - 1.3) / (n - s) * H, 100 - 1e-6)
        self.assertGreaterEqual((-47.5 - s) / (n - s) * H, 150 - 1e-6)
        self.assertTrue(all(w < m[2] < e for m in marks))
        self.assertAlmostEqual((e - w) / (n - s), W / H)

    def test_a_compact_theatre_is_framed_as_before(self):
        # An optional beat near the bottom does not move the frame; only the
        # campaign marks are held to the margins.
        marks = [("01", -10.5, 131.2, True), ("02", -10.0, 145.0, True),
                 ("08", -2.0, 135.0, True), ("03", -11.0, 126.0, True),
                 ("D1", -15.9, 148.8, False)]
        self.assertEqual(make_art.backdrop_frame(marks), self.old_rule(marks))


class RosterAndSeahawk(unittest.TestCase):
    """Generated text that assumed Southern Watch: the roster file's header
    and footer, and a Seahawk's squadron chosen by side instead of flag."""

    GEN = "; Generated by integration/campaign/build_pack.py - edit "

    def tearDown(self):
        bp.set_campaign(bp.campaign_specs()[0])

    def roster(self, spec):
        bp.set_campaign(spec)
        return bp.roster_ini(spec["ROSTER"])[0].splitlines()

    def red(self, *units):
        return dict(CampaignRegistry.fake_red_line().CAMPAIGN,
                    ROSTER=[dict(unit=u, picks=["Variant1"], points=100) for u in units])

    def test_each_roster_names_the_file_to_edit(self):
        watch, reach = bp.campaign_specs()[:2]
        self.assertEqual(self.roster(watch)[1], self.GEN + "campaign_data.py.")
        self.assertEqual(self.roster(reach)[1], self.GEN + "southern_reach/tables.py.")
        red = self.roster(self.red("plan_type_054a_p5"))
        self.assertEqual(red[0], "; SEST Red Line requisition roster.")
        self.assertEqual(red[1], self.GEN + "the Red Line campaign's roster.")
        red = self.roster(dict(self.red("plan_type_054a_p5"),
                               ROSTER_SOURCE="red_line/tables.py"))
        self.assertEqual(red[1], self.GEN + "red_line/tables.py.")

    def test_the_footer_says_what_the_hulls_on_sale_declare(self):
        self.assertEqual(self.roster(self.red("plan_type_054a_p5"))[-1],
                         "; and tested - no hull on this roster declares one.")
        self.assertEqual(self.roster(self.red("plan_type_054a_p5", "plan_type_056a"))[-2:],
                         ["; and tested.",
                          "; plan_type_056a declares Default, AntiShip, ASW; "
                          "none is priced here."])
        self.assertIn("; ran_opv_arafura declares Containers, AntiShip, AntiAir; "
                      "none is priced here.", self.roster(bp.campaign_specs()[0]))

    def squadron(self, side, blue_nation, red_nation, **kw):
        m = dict(key="Test Seahawk", num="01", group="core", centre=(-47.5, 140.5),
                 minutes=60, blue_nation=blue_nation, red_nation=red_nation,
                 stations={"deck": S(-47.50, 140.50, "Deck"),
                           "flight": S(-47.48, 140.50, "Flight", alt=500)},
                 units=[U(side, "SEST_RAN_Fleet", "ran_ffh_anzac", "deck", weapons="Hold"),
                        U(side, "SEST_Allied_Fixes", "usn_mh-60r", "flight", **kw)])
        placed, _members, _credits, _far = bp.place(m, bp.CoastPlacer(bp.coast_data(), m))
        family = "Taskforce1Helicopter" if side == "blue" else "Taskforce2Helicopter"
        return placed[family][0][1]["SquadronReference"]

    def test_an_australian_seahawk_is_816_squadron_on_either_side(self):
        self.assertEqual(self.squadron("blue", "Australia", "China"), "Squadron20")
        self.assertEqual(self.squadron("red", "China", "Australia"), "Squadron20")

    def test_anybody_elses_keeps_the_files_default(self):
        self.assertEqual(self.squadron("red", "Australia", "USA"), "Squadron1")
        self.assertEqual(self.squadron("blue", "China", "Australia"), "Squadron1")

    def test_the_units_own_flag_and_an_explicit_squadron_win(self):
        self.assertEqual(self.squadron("red", "China", "USA", nation="australia"),
                         "Squadron20")
        self.assertEqual(self.squadron("red", "China", "Australia", squadron="Squadron2"),
                         "Squadron2")

    def sulu_credits(self, *entries):
        bp.set_campaign(next(s for s in bp.campaign_specs()
                             if s["SLUG"] == "sest-sulu-line"))
        return bp.roster_ini([dict(unit=u, picks=list(p), points=100)
                              for u, p in entries])[1]

    def test_a_sold_aircraft_credits_the_rounds_its_fits_hang(self):
        # Until 28 Oct 2026 a roster credited only the owner of each unit
        # file, and Sulu Line's REQUIRED-MODS put Modern US Navy under "not
        # used" while the Thai Seahawk it sells hangs that mod's usn_ssq-62.
        credits = self.sulu_credits(("tha_S-70B-7_Seahawk", ["Squadron1"]))
        sonobuoy = bp.chain_owners("ammunition/usn_ssq-62.ini")[0]
        self.assertEqual(credits[sonobuoy][0], "store")
        self.assertIn((sonobuoy, "store", "tha_S-70B-7_Seahawk / usn_ssq-62"),
                      bp.aircraft_credit("tha_S-70B-7_Seahawk"))
        # Several stores now resolve to vanilla, so the per-owner credit
        # retains the first reason rather than one line per sonobuoy.
        # The mod that sells the airframe stays credited for that.
        seller = bp.owner("aircraft/tha_S-70B-7_Seahawk.ini")
        self.assertEqual(credits[seller][0], "roster")

    @staticmethod
    def names(credits, atype):
        """The credits whose detail is about aircraft `atype`."""
        return {t: why for t, why in credits.items()
                if atype in why[1].replace(" / ", " ").split()}

    def test_a_sold_hulls_default_air_group_is_not_credited(self):
        # The builder writes CustomAirGroup=True on every bought ship, with
        # only the roster aircraft the player puts aboard
        # (WriteCustomAirGroup), so the Del Pilar's own SH-2F never flies and
        # its usn_ssq-62 sonobuoys earn their mod nothing. Crediting it put
        # SEST Rafale F5, French Air Force and Tu-95 With AS-15 on hard-
        # required lists on 28 Oct 2026.
        kind, path = bp.unit_file("phl_ff_hamilton")
        self.assertIn("usn_sh-2f",
                      bp.deck_aircraft("phl_ff_hamilton", kind, path, "Variant1", {}))
        credits = self.sulu_credits(("phl_ff_hamilton", ["Variant1"]))
        self.assertEqual(self.names(credits, "usn_sh-2f"), {})
        self.assertFalse([why for why in credits.values() if "usn_ssq-62" in why[1]], credits)
        self.assertFalse([why for why in credits.values() if " deck" in why[1]], credits)

    def test_every_campaigns_roster_credits_all_it_makes_the_game_read(self):
        # The rule, not one campaign's case: everything aircraft_credit finds
        # for a sold airframe is credited by the roster, and nothing an
        # aircraft that is not on sale would read, though a sold hull's
        # default air group names it.
        for spec in bp.campaign_specs():
            bp.set_campaign(spec)
            _text, credits = bp.roster_ini(spec["ROSTER"])
            sold = {e["unit"] for e in spec["ROSTER"]}
            for e in spec["ROSTER"]:
                kind, path = bp.unit_file(e["unit"])
                if bp.unit_type(e["unit"]) in ("Aircraft", "Helicopter", "VTOL"):
                    for token, _how, detail in bp.aircraft_credit(e["unit"]):
                        if token:
                            self.assertIn(token, credits, f"{spec['SLUG']}: {detail}")
                    continue
                for atype in {a for p in e["picks"]
                              for a in bp.deck_aircraft(e["unit"], kind, path, p, {})} - sold:
                    self.assertEqual(self.names(credits, atype), {},
                                     f"{spec['SLUG']}: {e['unit']} deck / {atype}")

    def test_a_sold_hull_credits_its_variants_file(self):
        # Until 28 Oct 2026 a sold hull's own variants file was credited only
        # where a mission placed the hull. The example has to be a hull whose
        # file and variants file have different holders: SEST Replenishment
        # ships the BRP Tarlac whole (its supply system), and Philippines:
        # The Luzon Line writes its variants. Until the update after 1.2.3 the
        # example was the BRP Antonio Luna, whose hull was a copy shipped
        # for the reload flag alone; that is a patch now, the hull is its
        # author's again, and the author is credited for the hull itself.
        uid = "phl_lpd_tarlac"
        holder = bp.owner(f"vessels/{uid}_variants.ini")
        self.assertNotEqual(holder, bp.owner(f"vessels/{uid}.ini"))
        credits = self.sulu_credits((uid, ["Variant1"]))
        self.assertEqual(credits[holder], ("variant", f"{uid} Variant1"))
        uid = "pn_ffg-150"
        holder = bp.owner(f"vessels/{uid}_variants.ini")
        self.assertEqual(holder, bp.owner(f"vessels/{uid}.ini"))
        credits = self.sulu_credits((uid, ["Variant1"]))
        self.assertEqual(credits[holder], ("roster", f"{uid} at 100 points"))

    def test_a_sold_hull_credits_the_rounds_its_fit_hangs(self):
        # Red Storm Arsenal's Burke Flight IIA (2003), forked by SEST
        # Replenishment, reads its Default fit first; Euromod Main ships the
        # Mk 54 it carries. Until the 12 Nov 2026 capture the example was
        # the Ford, whose Red Storm hull read a Default fit and hung Red
        # Storm's RAM; Modern US Navy's Ford, which outranks it since,
        # declares no fit, and its RAM is U.S. Navy 2027's usn_rim-116c.
        # From the 2 Dec 2026 capture Modern US Navy names its Ford
        # usn_cvn_ford, so Red Storm's hull is the one read again: a Default
        # fit hanging Red Storm's own RAM.
        for uid, fit, rid in (("usn_ddg_arleigh_burke_flight2a_2003", "Default", "usn_mk54_ship"),
                              ("usn_cvn_gerald_r_ford", "Default", "usn_rim_116c")):
            with self.subTest(hull=uid):
                kind, path = bp.unit_file(uid)
                self.assertEqual(bp.pick_loadout(uid, path, None)[0], fit)
                credits = self.sulu_credits((uid, ["Variant1"]))
                owner = bp.chain_owners(f"ammunition/{rid}.ini")[0]
                self.assertNotEqual(owner, bp.owner(f"vessels/{uid}.ini"))
                self.assertEqual(credits[owner], ("store", f"{uid} / {rid}"))

    def test_a_sold_hull_credits_its_variants_file_and_not_its_deck(self):
        # Modern German Navy writes the F124, its variants file and the NH90
        # on its default deck: it is credited for the hull the roster sells
        # (for the variant only, while SEST Replenishment shipped a copy of
        # the hull), and the NH90, which no roster sells, is credited nothing.
        uid = "ger_ffg_f124_MLU"
        holder = bp.owner(f"vessels/{uid}_variants.ini")
        self.assertEqual(holder, bp.owner("aircraft/ger_nh90.ini"))
        kind, path = bp.unit_file(uid)
        self.assertIn("ger_nh90", bp.deck_aircraft(uid, kind, path, "Variant1", {}))
        credits = self.sulu_credits((uid, ["Variant1"]))
        self.assertEqual(credits[holder], ("roster", f"{uid} at 100 points"))
        self.assertEqual(self.names(credits, "ger_nh90"), {})

    def test_a_sold_hull_credits_every_fit_it_offers(self):
        # The buyer may pick any unlocked fit, and SEST locks none: three of
        # the Hobart's Late fits hang an SM-6 whose full file SEST Collection
        # Fixes ships (under SEST Replenishment's stub), and its Default does
        # not carry one.
        uid = "ran_ddg_hobart"
        kind, path = bp.unit_file(uid)
        self.assertEqual(bp.pick_loadout(uid, path, None)[0], "Default")
        self.assertNotIn("usn_rim-174b", bp.stores(uid, kind, path, "Default"))
        self.assertIn("usn_rim-174b", bp.stores(uid, kind, path, "Late BMD"))
        self.assertIn("SEST_Collection_Fixes", bp.chain_owners("ammunition/usn_rim-174b.ini"))
        bp.set_campaign(bp.campaign_specs()[0])
        credits = bp.roster_ini([dict(unit=uid, picks=["Variant1"], points=100)])[1]
        self.assertEqual(credits["SEST_Collection_Fixes"], ("store", f"{uid} / usn_rim-174b"))

    def test_every_campaigns_roster_credits_its_hulls_own_files(self):
        # The rule: every hull on sale credits its variants file's holder
        # and every round of every fit it offers.
        for spec in bp.campaign_specs():
            bp.set_campaign(spec)
            _text, credits = bp.roster_ini(spec["ROSTER"])
            for e in spec["ROSTER"]:
                if bp.unit_type(e["unit"]) != "Vessel":
                    continue
                kind, path = bp.unit_file(e["unit"])
                holder = bp.owner(f"{kind}/{e['unit']}_variants.ini")
                self.assertIn(holder, credits, f"{spec['SLUG']}: {e['unit']}")
                for fit in bp.loadouts(path) or [None]:
                    for token, _how, detail in bp.store_credit(e["unit"], kind, path, fit):
                        self.assertIn(token, credits, f"{spec['SLUG']}: {detail}")


    def test_a_sold_unit_credits_the_model_folders_its_file_loads(self):
        # The Mistral, sold in Southern Watch and Southern Reach, loads eight
        # vehicle models from French Army Vehicles (3736147136), which Southern
        # Reach listed as not used until 28 Oct 2026. Credited as resolve()
        # credits a placed unit's model folders.
        uid = "fr_lhd_mistral"
        kind, path = bp.unit_file(uid)
        folder = "assets/models/land_units/caesar"
        self.assertIn(folder, [f.rstrip("/") for f in bp.ASSET_FOLDER.findall(bp.read(path))])
        self.assertEqual(bp.asset_owners(folder), {"3736147136"})
        bp.set_campaign(next(s for s in bp.campaign_specs()
                             if s["SLUG"] == "sest-southern-reach"))
        credits = bp.roster_ini([dict(unit=uid, picks=["Variant1"], points=100)])[1]
        self.assertEqual(credits["3736147136"], ("asset", f"{uid} / {folder}"))

    def test_the_strongest_reason_wins_whatever_the_rosters_order(self):
        # A unit sold first loads a shared model or materials folder from the
        # mod whose variants file a ship sold later reads. The row says the
        # variant, as place() would, in either order. Until the 15 Dec 2026
        # capture the pair was the Hobart and Modern British Navy's Type 45;
        # that mod no longer ships the folder, so the pair is found in the
        # roster rather than named, and an author moving a folder can't
        # retire the test.
        spec = next(s for s in bp.campaign_specs() if s["SLUG"] == "sest-southern-reach")
        bp.set_campaign(spec)
        roster = spec["ROSTER"]

        def variants_holder(e):
            # The mod of a ship's variants file, where it is not also the mod
            # that sells the ship: that one is credited `roster` and keeps it.
            if bp.unit_type(e["unit"]) != "Vessel" or not e.get("picks"):
                return None
            kind, _path = bp.unit_file(e["unit"])
            holder = bp.owner(f"{kind}/{e['unit']}_variants.ini")
            return holder if holder != bp.owner(f"{kind}/{e['unit']}.ini") else None

        def pair():
            for i, first in enumerate(roster):
                found = bp.unit_file(first["unit"])
                if not found:
                    continue
                assets = {t for t, _h, _d in bp.asset_credit(first["unit"], found[1])}
                for later in roster[i + 1:]:
                    holder = variants_holder(later)
                    if not holder or holder not in assets:
                        continue
                    # Only a pair where the first unit alone credits the mod
                    # for less than a variant tests the order.
                    alone = bp.roster_ini([first])[1].get(holder)
                    if alone and alone[0] != "roster" \
                            and bp.STRENGTH[alone[0]] > bp.STRENGTH["variant"]:
                        return first, later, holder
            return None

        found = pair()
        self.assertIsNotNone(found, "no ship in the roster loads a folder from a "
                                    "later ship's variants mod")
        first, later, holder = found
        want = ("variant", f"{later['unit']} {later['picks'][0]}")
        self.assertEqual(bp.roster_ini([first, later])[1][holder], want)
        self.assertEqual(bp.roster_ini([later, first])[1][holder], want)

    def test_every_campaigns_roster_credits_its_units_model_folders(self):
        for spec in bp.campaign_specs():
            bp.set_campaign(spec)
            _text, credits = bp.roster_ini(spec["ROSTER"])
            for e in spec["ROSTER"]:
                for token, _how, detail in bp.asset_credit(e["unit"], bp.unit_file(e["unit"])[1]):
                    self.assertIn(token, credits, f"{spec['SLUG']}: {detail}")

class CreditMerge(unittest.TestCase):
    """Which credit a coverage row shows. The roster's are merged first; a
    mission's replaces one when it is a stronger kind, or as strong and the
    one held came from the roster, so a placed unit stays the example. Until
    28 Oct 2026 only a stronger kind did, and Sulu Line's Euromod Main Pack
    row read ran_mh-60r / usn_mk54_air, requisition roster, instead of
    pn_ffg-150 / fr_cal_76mm in The Island Road."""

    ROSTER = ("store", "ran_mh-60r / usn_mk54_air", bp.ROSTER_ORIGIN)
    PLACED = ("store", "pn_ffg-150 / fr_cal_76mm", "sulu-island-road")

    def test_a_placed_unit_replaces_the_rosters_example_of_the_same_kind(self):
        self.assertTrue(bp.stronger_credit(self.PLACED, self.ROSTER))
        # ... and the roster never takes the row back from it.
        self.assertFalse(bp.stronger_credit(self.ROSTER, self.PLACED))

    def test_the_first_mission_keeps_a_row_of_the_same_kind(self):
        later = ("store", "ran_ffh_anzac / eu_mu_90_ship", "white-water")
        self.assertFalse(bp.stronger_credit(later, self.PLACED))

    def test_the_kind_still_decides_first(self):
        # A weaker kind from a mission leaves the roster's credit, and with
        # it the mod's list, where it was.
        self.assertFalse(bp.stronger_credit(("asset", "x / assets/y", "m"), self.ROSTER))
        self.assertFalse(bp.stronger_credit(("store", "x / y", "m"),
                                            ("roster", "x at 100 points", bp.ROSTER_ORIGIN)))
        self.assertTrue(bp.stronger_credit(("unit", "pn_ffg-150", "m"), self.ROSTER))
        self.assertTrue(bp.stronger_credit(self.ROSTER, None))

    # main() merges with these two, so the rule is tested where it is used.

    def test_a_campaigns_merge_keeps_the_placed_example(self):
        roster = {"euromod-main": self.ROSTER[:2]}
        reached = [(dict(group="core"), {"euromod-main": self.PLACED}),
                   (dict(group="core"), {"euromod-main": ("store", "x / y", "later")})]
        credits, play = bp.merge_credits(roster, reached)
        self.assertEqual(credits["euromod-main"], self.PLACED)
        self.assertEqual(play["euromod-main"], self.PLACED)

    def test_a_dispatch_counts_for_the_pack_but_not_for_play(self):
        reached = [(dict(group="dispatch"), {"euromod-main": self.PLACED})]
        credits, play = bp.merge_credits({"euromod-main": self.ROSTER[:2]}, reached)
        self.assertEqual(credits["euromod-main"], self.PLACED)
        self.assertEqual(play["euromod-main"], self.ROSTER)

    def test_the_pack_merge_takes_a_later_campaigns_placed_unit(self):
        # Campaigns merge in pack order; a later campaign's placed unit
        # replaces an earlier campaign's roster example of the same kind.
        pack = {}
        bp.merge_into(pack, {"euromod-main": self.ROSTER})
        bp.merge_into(pack, {"euromod-main": self.PLACED})
        bp.merge_into(pack, {"euromod-main": ("store", "x / y", bp.ROSTER_ORIGIN)})
        self.assertEqual(pack["euromod-main"], self.PLACED)

    def test_the_built_report_shows_the_placed_unit(self):
        # End to end: Sulu Line's report, as the last build wrote it.
        doc = bp.ROOT / "docs" / "campaigns" / "sulu-line" / "coverage.md"
        if not doc.is_file():
            self.skipTest("pack not built")
        row = next(l for l in doc.read_text(encoding="utf-8").splitlines()
                   if l.startswith("| `euromod-main` |"))
        self.assertIn("| pn_ffg-150 / fr_cal_76mm | The Island Road |", row)


class RosterOnSale(unittest.TestCase):
    """A roster entry no purchase window sells is a price nobody can pay -
    Southern Watch's KC-46 was one until the builder refused it."""

    ROSTER = [dict(unit="ran_ffh_anzac", picks=["Variant3"], points=240),
              dict(unit="usn_p8", picks=["Squadron3"], points=55)]

    @staticmethod
    def missions(*windows):
        return [dict(key=f"M{n}", window=w) for n, w in enumerate(windows, 1)]

    def check(self, roster, missions):
        bp.check_roster_on_sale(roster, missions, "Test")

    def test_an_entry_no_window_sells_stops_the_build(self):
        with self.assertRaises(SystemExit) as caught:
            self.check(self.ROSTER, self.missions(dict(buy=True, allow=["ran_ffh_anzac"])))
        self.assertIn("usn_p8", str(caught.exception))
        self.assertNotIn("ran_ffh_anzac", str(caught.exception))

    def test_an_entry_on_sale_in_any_window_passes(self):
        self.check(self.ROSTER, self.missions(dict(buy=True, allow=["ran_ffh_anzac"]),
                                              dict(), dict(buy=True, allow=["usn_p8"])))

    def test_an_allowlist_on_a_closed_builder_sells_nothing(self):
        with self.assertRaises(SystemExit):
            self.check(self.ROSTER, self.missions(dict(buy=True, allow=["ran_ffh_anzac"]),
                                                  dict(buy=False, allow=["usn_p8"])))

    def test_an_open_builder_without_an_allowlist_sells_the_roster(self):
        self.check(self.ROSTER, self.missions(dict(buy=True, allow=["ran_ffh_anzac"]),
                                              dict(buy=True)))

    def test_the_shipped_campaigns_pass_and_the_kc46_would_not(self):
        for spec in bp.campaign_specs():
            self.check(spec["ROSTER"], spec["MISSIONS"])
        watch = bp.campaign_specs()[0]
        kc46 = dict(unit="usaf_kc-46a_boom", picks=["Squadron1"], points=75)
        with self.assertRaises(SystemExit) as caught:
            self.check(watch["ROSTER"] + [kc46], watch["MISSIONS"])
        self.assertIn("usaf_kc-46a_boom", str(caught.exception))


class CoastExtracts(unittest.TestCase):
    """A "coast" mission is proved on the extract its centre is in. One
    campaign-wide extract leaked between campaigns: after Southern Watch's
    spec, Southern Reach's Southern Ocean positions were "outside the box"."""

    def test_each_theatre_gets_its_own_coast(self):
        def name(mission):
            c = bp.coast_data(mission)
            return [k for k, v in __import__("coast")._COAST.items() if v is c][0]
        self.assertEqual(name(dict(centre=(-47.5, 140.5))), "southern_theatre_coast.json")
        self.assertEqual(name(dict(centre=(5.62, 120.05))), "sulu_theatre_coast.json")
        self.assertEqual(name(dict(centre=(-6.5, 131.5))), "banda_theatre_coast.json")
        self.assertEqual(name(dict(centre=(24.62, 66.65))), "arabian_theatre_coast.json")
        # Nothing holds the North Atlantic: the southern default, whose box
        # check then names the positions.
        self.assertEqual(name(dict(centre=(50.0, -20.0))), "southern_theatre_coast.json")
        self.assertEqual(name(None), "southern_theatre_coast.json")

    def test_land_units_on_one_station_stand_apart(self):
        del bp.PLACEMENT_PROBLEMS[:]
        m = dict(key="Test Yard", centre=(7.30, 118.70),
                 stations={"yard": dict(S(7.005, 118.505, "Yard"), coastal=True)})
        placer = bp.CoastPlacer(bp.coast_data(m), m)
        spots = [placer.take("land", (7.005, 118.505), where="Test Yard yard")[0]
                 for _ in range(3)]
        self.assertEqual(len(set(spots)), 3)
        self.assertEqual(bp.PLACEMENT_PROBLEMS, [])      # all three still on Mapun

    def test_the_sulu_coast_puts_jolo_ashore(self):
        c = bp.coast_data(dict(centre=(6.0, 121.0)))
        self.assertTrue(c.on_land(6.03, 121.05))      # Jolo island
        self.assertFalse(c.on_land(5.70, 120.35))     # the Sulu Sea north of Tawi-Tawi


class MakranLineTheatre(unittest.TestCase):
    """Makran Line's water (design step P1, 11 Nov 2026). The proven-point
    pool has 24 sea points off Karachi, from three files, and none off
    Gwadar, so the campaign is proved against the coastline, as Southern
    Reach is: geo/arabian_theatre_coast.json, Natural Earth 1:10m land and
    minor islands clipped to 56-69E, 20-26.5N and simplified at 0.006
    degrees by tools/make_coast_extract.py - Pakistan's Makran and Sindh
    coasts, Iran's Makran coast, Oman from the Strait of Hormuz to Masirah
    and the western edge of Kutch. Every position the campaign design
    names is checked here with the builder's own CoastPlacer, so a station
    that would stop the build is caught before a mission is written round
    it. The Natural Earth coast against the game's terrain at Karachi and
    Gwadar is a PC check (coast.py)."""

    EXTRACT = "arabian_theatre_coast.json"
    # Offshore stations: at sea with OFFSHORE_MIN (2 NM) of water round them.
    OFFSHORE = {
        "Karachi pilot station": (24.74, 66.93),
        "Karachi outer anchorage": (24.55, 66.70),
        "Port Qasim outer anchorage": (24.55, 67.05),
        "Gwadar anchorage": (25.00, 62.30),
        "off Gwadar": (24.85, 62.30),
        "MK01 convoy start": (24.48, 66.40),
        "MK01 start": (24.45, 66.40),
        "MK01 arrival": (24.70, 66.88),
        "MK01 Meridian escorts": (24.60, 65.95),
        "MK02 armed merchant": (24.88, 62.20),
        "MK02 Meridian raiders": (24.55, 61.95),
        "MK03 trail start": (24.00, 62.20),
        "MK03 mothership": (24.30, 61.40),
        "MK03 trail datum": (24.30, 62.60),
        "MK04 convoy start": (24.35, 66.75),
        "MK04 arrival": (24.60, 67.08),
    }
    # A coastal station (coastal=True: a berth or a channel) need only be
    # at sea: the Port Qasim channel is 1.5 NM off the Natural Earth coast.
    COASTAL = {"Port Qasim channel": (24.70, 67.15)}
    # Land units stand on the fields' own coordinates.
    LAND = {"PAF Base Masroor": (24.894, 66.939), "Gwadar airfield (old airport)": (25.23, 62.33)}
    # Mission centres, which the builder uses as trigger-area centres.
    CENTRES = {"MK01": (24.62, 66.65), "MK02": (25.00, 62.35), "MK04": (24.55, 67.00)}
    # Convoy legs, each sailed leg checked at the 0.5 NM shore margin.
    ROUTES = {"MK01 convoy": ((24.48, 66.40), [(24.70, 66.88)]),
              "MK04 convoy": ((24.35, 66.75), [(24.60, 67.08)])}

    def setUp(self):
        self.saved = list(bp.PLACEMENT_PROBLEMS), list(bp.COAST_CHECKED)
        del bp.PLACEMENT_PROBLEMS[:]

    def tearDown(self):
        bp.PLACEMENT_PROBLEMS[:], bp.COAST_CHECKED[:] = self.saved

    def every_position(self):
        for group in (self.OFFSHORE, self.COASTAL, self.LAND, self.CENTRES):
            yield from group.items()
        for name, (start, legs) in self.ROUTES.items():
            for n, at in enumerate([start] + legs):
                yield f"{name} point {n}", at

    def test_the_extract_is_the_one_its_box_names(self):
        coast = __import__("coast")
        data = json.loads((HERE / "geo" / self.EXTRACT).read_text(encoding="utf-8"))
        self.assertEqual(data["box"], [56.0, 20.0, 69.0, 26.5])
        self.assertEqual(data["tolerance_deg"], 0.006)
        self.assertIn("Natural Earth 1:10m", data["source"])
        # Its box overlaps no other theatre's, so covering() has one answer.
        w, s, e, n = data["box"]
        for f in sorted((HERE / "geo").glob("*.json")):
            if f.name == self.EXTRACT:
                continue
            ow, os_, oe, on = json.loads(f.read_text(encoding="utf-8"))["box"]
            self.assertTrue(oe < w or ow > e or on < s or os_ > n, f.name)
        for where, at in self.every_position():
            with self.subTest(where=where):
                self.assertIs(coast.covering(*at), coast.coast(self.EXTRACT))
                self.assertIs(bp.coast_data(dict(centre=at)), coast.coast(self.EXTRACT))

    def test_every_station_passes_the_builders_checks(self):
        mission = dict(key="Makran Line stations", centre=self.CENTRES["MK01"],
                       stations={})
        placer = bp.CoastPlacer(bp.coast_data(mission), mission)
        for where, at in self.OFFSHORE.items():
            placer.offshore(at, where)
        for where, at in self.COASTAL.items():
            placer.take("sea", at, where=where)
        for where, at in self.LAND.items():
            placer.take("land", at, where=where)
        for where, at in self.CENTRES.items():
            placer.point(at, f"{where} centre")
        for where, (start, legs) in self.ROUTES.items():
            placer.waypoint(legs[-1], where)
            placer.route(start, legs, where)
        self.assertEqual(bp.PLACEMENT_PROBLEMS, [])

    def test_the_checks_have_teeth_here(self):
        # The same checks refuse a ship on the Karachi shore, a channel berth
        # taken for an offshore station, a field at sea and a leg across the
        # Jiwani headland (both ends at sea; the shore margin stops it on the
        # way in).
        mission = dict(key="Makran Line refusals", centre=self.CENTRES["MK02"], stations={})
        placer = bp.CoastPlacer(bp.coast_data(mission), mission)
        placer.offshore((24.86, 67.01), "Karachi city")
        placer.offshore(self.COASTAL["Port Qasim channel"], "channel as offshore")
        placer.take("land", (24.55, 66.70), where="field at sea")
        placer.route((25.00, 61.90), [(25.13, 61.60)], "across Jiwani")
        problems = "\n".join(bp.PLACEMENT_PROBLEMS)
        self.assertEqual(len(bp.PLACEMENT_PROBLEMS), 4, problems)
        self.assertIn("Karachi city: station at (24.86, 67.01) is ashore", problems)
        self.assertIn("channel as offshore: station at (24.7, 67.15) is 1.5 NM off", problems)
        self.assertIn("field at sea: a land unit at (24.55, 66.7) is at sea", problems)
        self.assertIn("across Jiwani: leg 1 crosses", problems)
        self.assertTrue(placer.coast.on_land(25.05, 61.78))    # the headland it crosses

    def test_the_coast_is_where_the_charts_put_it(self):
        c = bp.coast_data(dict(centre=self.CENTRES["MK01"]))
        self.assertTrue(c.on_land(24.86, 67.01))       # Karachi
        self.assertTrue(c.on_land(25.12, 62.33))       # Gwadar town, on its isthmus
        self.assertTrue(c.on_land(26.10, 56.25))       # Musandam
        self.assertTrue(c.on_land(20.40, 58.80))       # Masirah island
        self.assertFalse(c.on_land(26.30, 56.60))      # the Strait of Hormuz
        self.assertFalse(c.on_land(22.00, 64.00))      # the open Arabian Sea
        self.assertFalse(c.on_land(25.00, 58.00))      # the Gulf of Oman


class MakranLineTaskGroup(unittest.TestCase):
    """Makran Line's force and opponent (design steps P3-P5, 11 Nov 2026),
    on the owner's decisions of that day: a Pakistan Navy task group whose
    every bought unit registers Pakistan; Meridian the only opponent, in
    armed merchants and trawlers, with no Peykaap or other Iran-registered
    hull, and no Indian, Iranian, Chinese or Russian unit anywhere; PNS
    Alamgir sold for 2028 as a stated assumption; the J-10CE, every
    submarine and SEST Replenishment's duplicate _rsa Tughrils off the
    roster; the Z-9CE on the Pakistan Navy's decks through Cross-Deck."""

    SLUG = "sest-makran-line"
    CAMP = PACK / "campaigns" / "sest-makran-line"
    BROWSE = PACK / "missions" / "Makran Line"
    BARRED_NATIONS = {"india", "iran", "china", "russia", "soviet", "ussr"}

    @classmethod
    def setUpClass(cls):
        cls.spec = next(s for s in bp.campaign_specs() if s["SLUG"] == cls.SLUG)
        cls.m = {m["code"]: m for m in cls.spec["MISSIONS"]}
        cls.roster = {e["unit"]: e for e in cls.spec["ROSTER"]}

    def tearDown(self):
        bp.set_campaign(bp.campaign_specs()[0])

    def brief(self, code):
        b = self.m[code]["brief"]
        return " ".join(b) if isinstance(b, (tuple, list)) else b

    def built(self, code):
        m = self.m[code]
        ini = self.CAMP / "missions" / f"Makran Line {m['num']} - {m['key']}.ini"
        if not ini.is_file():
            self.skipTest("pack not built")
        return ini.read_text(encoding="utf-8")

    def test_the_roster_is_pakistans_and_takes_the_discount(self):
        # (a) one nation, the commander's, on every class.
        self.assertEqual(set(bp.roster_nations(self.spec["ROSTER"]).values()), {"Pakistan"})
        self.assertEqual(sorted(self.roster),
                         sorted(["pns_type_054a_p", "pns_ffg_oliver_hazard_perry_longhull",
                                 "plan_z-9ce", "pns_sh-3h", "paf_jf-17_blk_ii",
                                 "paf_jf-17_blk_iii", "paf_zdk-03"]))
        self.assertEqual(self.roster["pns_type_054a_p"]["picks"],
                         ["Variant1", "Variant2", "Variant3", "Variant4"])
        self.assertEqual(self.roster["pns_ffg_oliver_hazard_perry_longhull"]["picks"],
                         ["Variant1"])
        self.assertIn("scenario assumption",
                      self.roster["pns_ffg_oliver_hazard_perry_longhull"]["note"])
        for barred in ("paf_j-10ce", "plan_ffg_type_054a_rsa", "plan_ffg_type_054a_late_rsa"):
            self.assertNotIn(barred, self.roster)
        self.assertEqual(bp.same_nation_discount(self.spec["COMMANDER"]), 0.2)

    def test_no_submarine_is_sold_and_hangor_is_authored(self):
        # (b) the boat is placed in Hangor only, with generation None.
        self.assertFalse([u for u in self.roster if bp.unit_type(u) == "Submarine"])
        placed = [(code, u["type"]) for code, m in self.m.items() for u in m["units"]
                  if bp.unit_type(u["type"]) == "Submarine"]
        self.assertEqual(placed, [("MK03", "pns_ss_s-26p")])
        self.assertIsNone(self.m["MK03"]["generation"])
        self.assertEqual(self.m["MK03"]["window"], {})

    def test_every_blue_field_says_what_it_holds(self):
        # (c) the stock airfield_small_1's 1970s U.S. wing is never handed out.
        ml = importlib.import_module("makran_line")
        fields = [(code, u) for code, m in self.m.items() for u in m["units"]
                  if u["side"] == "blue" and "airfield" in u["type"]]
        self.assertEqual(sorted(c for c, _u in fields), ["MK01", "MK02", "MK04"])
        for code, u in fields:
            self.assertEqual(u["air_group"], [], code)
        field = U("blue", "_vanilla", "airfield_small_1", "home", name="Field")
        with self.assertRaisesRegex(SystemExit, "MKX: airfield_small_1 inherits"):
            ml.check_fields(dict(code="MKX", units=[field]))
        if self.CAMP.joinpath("campaign.ini").is_file():
            for code in ("MK01", "MK02", "MK04"):
                text = self.built(code)
                field_blocks = [b for b in re.split(r"\n(?=\[)", text)
                                if b.startswith("[Taskforce1LandUnit")
                                and "\nType=airfield_small_1\n" in b]
                self.assertEqual(len(field_blocks), 1, code)
                self.assertIn("\nCustomAirGroup=True\n", field_blocks[0], code)

    def test_no_state_force_is_placed_and_meridian_is_the_opponent(self):
        # (d) explicit nation, or the one flags.py would fly: never India,
        # Iran, China or Russia. Player units are Pakistan's, every opponent
        # Meridian's, and no Iran-registered hull (the Peykaap) is placed.
        flags = bp.flags
        for code, m in self.m.items():
            self.assertEqual((m["blue_nation"], m["red_nation"]), ("Pakistan", "Meridian"), code)
            for u in m["units"]:
                pick = u.get("variant") or u.get("squadron") or "Default"
                registered = bp.pick_nation(u["type"], pick)
                flown = u.get("nation") or flags.flag_for(registered, u["type"]) or registered
                where = (code, u["type"], u["station"])
                # State navies may sail as neutrals (owner, 26 Nov 2026), never
                # for either side.
                if u["side"] != "neutral":
                    self.assertNotIn(str(flown).lower(), self.BARRED_NATIONS, where)
                self.assertNotEqual(str(registered).lower(), "iran", where)
                self.assertFalse(u["type"].startswith(("ir_", "plan_ptg", "rfn_")), where)
                if u["side"] == "red":
                    self.assertEqual(u.get("nation"), "Meridian", where)
                    # Armed merchants and trawlers only.
                    self.assertTrue(u["type"].endswith("_armed"), where)
                if u["side"] == "blue":
                    self.assertEqual(flown, "Pakistan", where)
        ml = importlib.import_module("makran_line")
        stray = U("red", "armed-merchantmen", "civ_fv_okean_armed", "raiders")
        with self.assertRaisesRegex(SystemExit, "every opponent here is Meridian's"):
            ml.check_opponent(dict(code="MKX", units=[stray]))
        if self.CAMP.joinpath("campaign.ini").is_file():
            for code in self.m:
                text = self.built(code)
                for block in re.split(r"\n(?=\[)", text):
                    if block.startswith("[Taskforce2"):
                        self.assertIn("\nNation=Meridian", block, code)
                self.assertNotRegex(text, r"(?m)^Nation=(Russia|Soviet|Iran|India|China)$", code)

    def test_the_trail_and_the_red_line_are_the_only_variables(self):
        # (e) Hangor writes the trail. The red line (19 Dec 2026) is the
        # second: a merchant or dhow hit in Gwadar's roads (an MK02 event)
        # puts one more boat out of the creeks at Port Qasim, and fleet
        # intelligence says so at the start. Both are read in MK04 only.
        self.assertEqual(self.m["MK03"]["declares"], ["MK03MotherNamed"])
        self.assertEqual(self.m["MK03"]["victory"]["after"]["sets"], "MK03MotherNamed")
        reads = [r["variable"] for m in self.m.values() for r in m.get("reveal_if", [])]
        self.assertEqual(reads, ["MK03MotherNamed", "MKRoadsRedLine"])
        self.assertEqual(self.m["MK04"]["reveal_if"][0]["units"], ["mother"])
        self.assertEqual([c for c, m in self.m.items() if m.get("declares")], ["MK03"])
        sets = {(c, ev["sets"]) for c, m in self.m.items()
                for ev in m.get("events", []) if ev.get("sets")}
        self.assertEqual(sets, {("MK02", "MKRoadsRedLine")})
        gated = {(c, u["spawn_if"][0]) for c, m in self.m.items()
                 for u in m["units"] if u.get("spawn_if")}
        self.assertEqual(gated, {("MK04", "MKRoadsRedLine")})

    def test_the_commander_is_a_pakistan_navy_commodore(self):
        # (f) ten ranks, Commander/Captain/Commodore at OF-4/5/6 on levels
        # 5/6/7, the start at 7; the game's own pool; SEST's emblem.
        text = self.spec["COMMANDER"]
        settings = dict(re.findall(r"^(\w+)=(.*)$", text.split("[OfficerRanks]")[0], re.M))
        self.assertEqual(settings["CommanderNations"], "Pakistan")
        self.assertEqual(settings["CommanderDefaultNation"], "Pakistan")
        self.assertEqual(settings["CommanderStartingRankLevel"], "7")
        self.assertEqual(settings["NavyNamePakistan"], "Pakistan Navy")
        ladder = re.search(r"^Pakistan=(.*)$", text.split("[OfficerRanks]")[1], re.M).group(1)
        ranks = [r.split(",") for r in ladder.split("|")]
        self.assertEqual(len(ranks), 10)
        self.assertTrue(all(len(r) == 5 and r[4] == "" for r in ranks))
        levels = {int(r[3]): (r[0], r[2]) for r in ranks}
        self.assertEqual(sorted(levels), list(range(1, 11)))
        self.assertEqual((levels[5], levels[6], levels[7]),
                         (("Commander", "OF-4"), ("Captain", "OF-5"), ("Commodore", "OF-6")))
        self.assertEqual([levels[n][0] for n in (1, 2, 10)],
                         ["Midshipman", "Sub-Lieutenant", "Admiral"])
        self.assertTrue(ladder.isascii())
        ui = (bp.ROOT / "mods-source" / "_vanilla" / "original" / "language_en" /
              "ui.ini").read_text(encoding="utf-8-sig")
        pool = re.search(r"^\[Names_Pakistan\]\n(.*?)(?=^\[|\Z)", ui, re.M | re.S).group(1)
        lists = dict(re.findall(r"^(\w+Names)=(.*)$", pool, re.M))
        first, middle, last = settings["CommanderNameDefaultPakistan"].split()
        self.assertIn(first, lists["FirstNames"].split(","))
        self.assertIn(middle, lists["MiddleNames"].split(","))
        self.assertIn(last, lists["LastNames"].split(","))
        self.assertEqual(settings["CommanderNamePoolPakistan"], "Names_Pakistan")
        emblem = settings["NavyEmblemPakistan"].rsplit("/", 1)[1]
        self.assertEqual(bp.SEST_EMBLEMS[emblem], bp.EMBLEM_MASTERS + "pakn_jack.png")
        self.assertEqual(bp.SERVICE["Pakistan"], "Pakistan Navy")
        # The prose never uses the default name.
        for m in self.m.values():
            for _where, words in bp.message_texts(m):
                self.assertNotIn("Durrani", words)

    def test_the_pakistan_navy_decks_take_the_z9ce(self):
        # (g) the 054A/P and the Alamgir fly the Z-9CE, not the PLAN Z-9F.
        cd = cross_deck()
        for deck in ("pns_type_054a_p", "pns_ffg_oliver_hazard_perry_longhull"):
            self.assertIn("plan_z-9ce", cd.CAMPAIGN_DECK_TYPES[deck])
        helos = {u["type"] for m in self.m.values() for u in m["units"]
                 if bp.unit_type(u["type"]) == "Helicopter"}
        self.assertEqual(helos, {"plan_z-9ce"})
        if bp.CROSS_DECK.joinpath(cd.stub_name("pns_type_054a_p")).is_file():
            for deck in ("pns_type_054a_p", "pns_ffg_oliver_hazard_perry_longhull"):
                self.assertEqual(bp.deck_fit("plan_z-9ce", "Helicopter", deck, True), 0, deck)
            self.assertEqual(bp.deck_fit("pns_sh-3h", "Helicopter",
                                         "pns_ffg_oliver_hazard_perry_longhull", True), 0)

    def test_every_window_rearms_and_the_air_force_waits_for_gwadar(self):
        windows = {c: m["window"] for c, m in self.m.items()}
        self.assertEqual([c for c, w in windows.items() if w.get("buy")], ["MK01", "MK02", "MK04"])
        for code, w in windows.items():
            if w.get("buy"):
                self.assertTrue(w.get("rearm"), code)
        fixed_wing = {"paf_jf-17_blk_ii", "paf_jf-17_blk_iii", "paf_zdk-03"}
        self.assertFalse(set(windows["MK01"]["allow"]) & fixed_wing)
        self.assertEqual(set(windows["MK02"]["allow"]), set(self.roster))
        self.assertEqual(set(windows["MK04"]["allow"]), set(self.roster))
        self.assertIn("Rearm: free at every force allocation", self.spec["REARM_RULES"][0])

    def test_the_briefs_state_the_release_terms(self):
        # What each victory trigger tests, in the brief's own words: the
        # circle's radius, how many units, and every other term.
        for code, radius, count in (("MK01", "six", "both tankers"),
                                    ("MK03", "three", "HANGOR"),
                                    ("MK04", "four", "two of the three tankers")):
            v, brief = self.m[code]["victory"], self.brief(code)
            with self.subTest(mission=code):
                self.assertEqual(bp.number_words(v["radius"]), radius)
                self.assertIn(f"within {radius} miles", brief)
                self.assertIn(count, brief)
        self.assertEqual(self.m["MK01"]["victory"]["min_units"], 2)
        self.assertEqual(self.m["MK04"]["victory"]["min_units"], 2)
        self.assertIn("classified", self.brief("MK03"))
        self.assertIn("inside that circle afterwards", self.brief("MK03"))
        mk02 = self.m["MK02"]["victory"]
        self.assertEqual((mk02["kind"], mk02["stations"], mk02["min_units"]),
                         ("destroy", ["raiders"], 3))
        self.assertIn("complete when all four are sunk", self.brief("MK02"))
        mk04 = self.m["MK04"]["victory"]
        self.assertIn({"kind": "no_incoming"}, mk04["also"])
        self.assertEqual([p["name"] for p in mk04["any_of"]], ["Sunk", "HoveTo"])
        for text in (self.brief("MK04"), self.m["MK04"]["timeout"],
                     next(e["intel"] for e in self.m["MK04"]["progress"]
                          if e["name"] == "FirstIn")):
            self.assertIn("sunk", text)
            self.assertIn("hove to", text)
        self.assertIn("no incoming weapon", self.brief("MK04"))
        self.assertIn("within about three miles", self.brief("MK04"))
        self.assertEqual(self.m["MK04"]["turn_back"][0]["radius"], 3)

    def test_required_objectives_are_main_and_say_so(self):
        for code, oid in (("MK02", "Launcher"), ("MK04", "Mothership")):
            m = self.m[code]
            text, spec = next((t, s) for o, t, s in m["objectives"] if o == oid)
            with self.subTest(mission=code, objective=oid):
                self.assertEqual(set(bp.required_objectives(m, {s: [s] for s in m["stations"]})),
                                 {oid})
                self.assertIn("Main", spec.split(",")[3:])
                self.assertTrue(text.startswith("Also required: "), text)
        for code, m in self.m.items():
            victory = next(o for o, how in m["resolve"].items() if how == "victory")
            spec = next(s for o, _t, s in m["objectives"] if o == victory)
            self.assertEqual(spec.split(",")[2:], ["Fail", "Main"], code)
        if self.CAMP.joinpath("campaign.ini").is_file():
            text = self.built("MK04")
            self.assertIn("\nMothership=20,-40,Fail,Main\n", text)
            self.assertIn("\nLauncher=20,-30,Fail,Main\n", self.built("MK02"))

    def test_port_qasim_stops_the_mothership_sunk_or_hove_to(self):
        text = self.built("MK04")
        parsed, n = coverage_check.blocks(text), _trigger_numbers(text)
        turn = parsed[f"Trigger{n['Turns back: HeaveTo']}"]
        self.assertEqual(turn["Action_UnitTransferToTaskforce"], "Neutral")
        self.assertEqual(turn["Action_UnitTelegraph"], "2")
        self.assertEqual(turn["Action_ObjectivesCompleted"], "Mothership")
        lost = parsed[f"Trigger{n['HeaveTo sunk after turning']}"]
        self.assertEqual(lost["Action_ObjectivesFailed"], "Traffic")
        self.assertTrue(any(k.startswith("Challenge HeaveTo ") for k in n))
        for name in ("Objective met", "Objective met: HoveTo"):
            with self.subTest(name=name):
                self.assertEqual(parsed[f"Trigger{n[name]}"]["Condition_Condition2_Type"],
                                 "NoIncomingWeapons")
        reveal = [b for b in parsed.values() if b.get("Condition_Condition1_Variable",
                                                       b.get("Condition_Variable")) == "MK03MotherNamed"]
        self.assertTrue(reveal)

    def test_the_reports_name_no_one_and_keep_the_trail(self):
        import mission_depth
        for code in self.m:
            speaker = mission_depth.REPORTS[code].split(":", 1)[0]
            self.assertFalse(re.search(r"\b[A-Z][a-z]+\b", speaker), code)
        for word in ("datum", "rendezvous", "east", "west", "north", "south"):
            self.assertNotIn(word, mission_depth.REPORTS["MK03"].lower())

    def test_the_campaign_and_browser_copies_differ_only_by_flag_and_standalone_escorts(self):
        if not self.CAMP.joinpath("campaign.ini").is_file():
            self.skipTest("pack not built")
        names = sorted(p.name for p in (self.CAMP / "missions").glob("*.ini"))
        self.assertEqual(len(names), 4)
        for name in names:
            self.assertEqual(browser_copy_problems((self.CAMP / "missions" / name).read_bytes(),
                                                   (self.BROWSE / name).read_bytes(), name),
                             [], name)


class MakranLineReview(unittest.TestCase):
    """The review of 11 Nov 2026: the fits the Meridian hulls sail in, the
    Tughril's own air group, the INTSUM's marking, the briefing banners and
    the required-mods lists."""

    CAMP = MakranLineTaskGroup.CAMP

    @classmethod
    def setUpClass(cls):
        cls.spec = next(s for s in bp.campaign_specs() if s["SLUG"] == "sest-makran-line")
        cls.m = {m["code"]: m for m in cls.spec["MISSIONS"]}

    def built(self, code):
        m = self.m[code]
        ini = self.CAMP / "missions" / f"Makran Line {m['num']} - {m['key']}.ini"
        if not ini.is_file():
            self.skipTest("pack not built")
        return coverage_check.blocks(ini.read_text(encoding="utf-8"))

    def test_the_armed_freighter_sails_in_the_fit_that_carries_the_styx(self):
        poltava = [u for u in self.m["MK02"]["units"] if u["type"] == "wp_ms_poltava_armed"]
        self.assertEqual([u.get("loadout") for u in poltava], ["StyxCarrier"])
        vessel = next(b for k, b in self.built("MK02").items()
                      if b.get("Type") == "wp_ms_poltava_armed")
        self.assertEqual(vessel["LoadoutVariant"], "StyxCarrier")
        self.assertIn("wp_ss-n-2c", vessel["Attack"])

    def test_every_okean_sails_with_its_bofors(self):
        # The MK01 brief's "burst of 40 mm": Variant4 and Variant5 are the
        # Bofors liveries, and the fit is what the mission writes.
        for code in ("MK01", "MK02", "MK03", "MK04"):
            okeans = [b for b in self.built(code).values() if b.get("Type") == "civ_fv_okean_armed"]
            with self.subTest(mission=code):
                self.assertTrue(okeans)
                self.assertEqual({b["LoadoutVariant"] for b in okeans}, {"Bofors"})

    def test_the_tughril_carries_no_plan_helicopter_of_her_own(self):
        # Launched from the browser the authored hull keeps its file's air
        # group: the pack's 054A/P embarks the PLAN's China-registered Z-9F.
        for code in ("MK01", "MK02", "MK04"):
            anchor = self.built(code)["Taskforce1Vessel1"]
            with self.subTest(mission=code):
                self.assertEqual(anchor["Type"], "pns_type_054a_p")
                self.assertEqual(anchor.get("CustomAirGroup"), "True")
                self.assertFalse([k for k in anchor if k.startswith("plan_z-9f")])

    def test_the_texts_say_what_the_build_does(self):
        # Review of 11 Nov 2026. Only Taskforce1Vessel1, the screen's lead
        # ship, makes Sentinel heave to; her fit is two beam-firing machine
        # guns and her radars are on; no ship off Gwadar waits for fuel.
        import makran_line.lore as lore
        import mission_depth
        heave = [l for k, b in self.built("MK04").items() if k.startswith("Trigger")
                 and b.get("Name", "").startswith("Challenge HeaveTo")
                 for l in [b.get("Condition_Condition2_Units")]]
        self.assertEqual(set(heave), {"Taskforce1Vessel1"})
        for text in (self.m["MK04"]["intent"], mission_depth.REPORTS["MK04"]):
            with self.subTest(text=text[:40]):
                self.assertNotIn("a warship close aboard", text)
                self.assertIn("lead ship", text)
        intsum = next(e for e in lore.EVENTS if e.get("form") == "intsum")
        self.assertNotIn("gun forward", " ".join(intsum["body"]))
        self.assertNotIn("does not transmit", " ".join(intsum["body"]))
        gwadar = next(e for e in lore.EVENTS if e["file"] == "01_gwadar")
        self.assertNotIn("fuel", gwadar["sub"])
        self.assertIn("Z-9EC", bp.BANNER_FAMILY["sest-makran-line"]["z9"])

    def test_the_intsum_carries_the_fleets_own_marking(self):
        import makran_line.lore as lore
        intsum = next(e for e in lore.EVENTS if e.get("form") == "intsum")
        self.assertIn("PAKISTAN NAVY", intsum["marking"])
        self.assertNotIn("COALITION", intsum["marking"])

    def test_the_banners_say_family_reference(self):
        self.assertNotIn("seaking", bp.BANNER_POOL["sest-makran-line"])
        captions = {}
        for d in sorted((self.CAMP / "missions").glob("*_briefing")):
            text = (d / "BriefingText_en.xml").read_text(encoding="utf-8")
            stem = re.search(r"sest_banner_([a-z0-9_]+)", text).group(1)
            captions[stem] = text
        if not captions:
            self.skipTest("pack not built")
        self.assertEqual(sorted(captions), ["jf17", "perry", "type054a", "z9"])
        for stem, text in captions.items():
            with self.subTest(banner=stem):
                if stem == "jf17":
                    self.assertNotIn("family reference", text)
                else:
                    self.assertIn(bp.xml_escape(bp.BANNER_FAMILY["sest-makran-line"][stem]), text)
                    self.assertIn("family reference", text)

    def test_the_pakistani_packs_own_requirements_are_required(self):
        # Red Storm Arsenal (the Z-9CE's H/KLC-3B and H/SKD-143) and Type 12
        # SSM-ER (the C-602 launcher's animation), from the catalog's
        # `requires`. Anchor Chain is not the pack's (its one #!alias the game
        # reads itself) but the PLA AEP's, which Hangor's S-26P reaches
        # through its YJ-18E; Keel, its successor, is listed for it. The Y-8/Y-9 family, which alone defined the
        # ZDK-03's RWR, left the Workshop on 12 Nov 2026; SEST Collection
        # Fixes defines [Morden_RWR] since, so nothing requires it.
        self.assertEqual(set(bp.catalog_requires("pakistani-pack")) >=
                         {"3413868677", "3470643173"}, True)
        self.assertNotIn("3380210757", bp.catalog_requires("pakistani-pack"))
        self.assertNotIn("3637954857", bp.catalog_requires("pakistani-pack"))
        text = self.CAMP / "REQUIRED-MODS.txt"
        if not text.is_file():
            self.skipTest("pack not built")
        body = text.read_text(encoding="utf-8")
        hard, _sep, rest = body.partition("\n2. ")
        for title in ("Red Storm Arsenal", "Type 12 SSM-ER Anti-Ship Missile System",
                      "R.A.T.S. Keel"):
            with self.subTest(mod=title):
                self.assertIn(title, hard)
                self.assertNotIn(title, rest.partition("4. NOT USED")[2])
        self.assertNotIn("3637954857", body)
        self.assertNotIn("Y-8/Y-9 Special Mission Aircraft Family", body)


class CatalogRequires(unittest.TestCase):
    """catalog_requires(): what the catalog records a mod as needing, with
    its guesses left out."""

    def test_a_guess_is_not_a_requirement(self):
        # "anchor-chain (presumed - ...)" and "(inferred ...)" are skipped;
        # "anchor-chain (stated: ...)" and a bare slug are kept. Anchor Chain
        # is retired (MNO 1.2.14): Keel, its successor, is asked for instead.
        self.assertEqual(bp.catalog_requires("custom-loadout-editor"), [])
        self.assertEqual(bp.catalog_requires("contact-log"), [])
        self.assertEqual(bp.catalog_requires("mv-22b-osprey"), ["3835527459"])
        self.assertEqual(bp.catalog_requires("euromod-dutch"), ["3629144864"])
        # A slug the catalog does not carry (SeaLifter) is not promoted.
        self.assertEqual(bp.catalog_requires("a-10a"), [])

    def test_a_missing_mod_a_required_one_asks_for_is_promoted(self):
        need = [("pakistani-pack", "Pakistani Pack", "unit", "x", "m", "3812140001")]
        missing = [("mod", "red-storm-arsenal", "3413868677", "Red Storm Arsenal")]
        promoted, _elsewhere = bp.prerequisites(need, [], missing)
        self.assertEqual({row[5]: askers for row, askers in promoted.items()},
                         {"3413868677": ["Pakistani Pack"]})

    def test_a_description_promoted_mod_is_followed_and_a_price_list_is_not_a_need(self):
        # MALD-N's description names the Anchorchain Expansion Pack, whose
        # catalog entry needs Anchor Chain: the pack must still say so, by the
        # name of its successor, Keel. The same description's "Combat Cost Tracker prices included" is not a
        # need (17 Dec 2026).
        if not (bp.MODS / "3855256787" / "_info.ini").is_file():
            self.skipTest("MALD-N not exported")
        need = [("adm-160n-mald-n", "ADM-160-N MALD-N", "unit", "x", "m", "3855256787")]
        rest = [("euromod-anchorchain-expansion", "Euromod - Anchorchain Expansion Pack",
                 "library", "", "-", "3784474738"),
                ("rats-keel", "R.A.T.S. Keel", "library", "", "-", "3835527459")]
        promoted, _elsewhere = bp.prerequisites(need, rest)
        askers = {row[5]: sorted(set(a)) for row, a in promoted.items()}
        self.assertIn("ADM-160-N MALD-N", askers["3784474738"])
        self.assertIn("Euromod - Anchorchain Expansion Pack", askers["3835527459"])
        self.assertNotIn("Combat Cost Tracker", [row[1] for row in promoted])


class IniHeaderComments(unittest.TestCase):
    """A section header with a comment after it is still a header, and a
    loadout list ends at its comment (11 Nov 2026). MK02's armed freighter
    was Default, machine guns only, and its two scripted Styx launches
    passed the fit check because every Poltava weapon header carries a
    comment and the parser read them all as lines of [WeaponSystems]."""

    def test_a_commented_header_opens_its_section(self):
        self.assertEqual(bp.ini_header("[WeaponSystem3StyxCarrier]  #SS-N-2"),
                         "WeaponSystem3StyxCarrier")
        self.assertEqual(bp.ini_header("[WeaponSystem1Late] #MK13"), "WeaponSystem1Late")
        self.assertEqual(bp.ini_header("[Cargo] // holds"), "Cargo")
        self.assertIsNone(bp.ini_header("Ammunition=wp_ss-n-2c"))
        self.assertEqual(bp.mission_positions(
            "MapCenterLatitude=0\nMapCenterLongitude=0\n[A]\n[B] #x\nGeoPosition=1.5,2.5,0\n"),
            [("B", 1.5, 2.5)])

    def test_the_poltava_carries_the_styx_only_in_the_fits_that_have_it(self):
        if bp.unit_file("wp_ms_poltava_armed")[1] is None:
            self.skipTest("Moloti's Armed Merchantmen not exported")
        default = bp.scripted_stores("wp_ms_poltava_armed", {"LoadoutVariant": "Default"})
        self.assertNotIn("wp_ss-n-2c", default)
        self.assertIn("usn_cal_05in", default)
        for fit in ("StyxCarrier", "Everything"):
            with self.subTest(fit=fit):
                self.assertIn("wp_ss-n-2c",
                              bp.scripted_stores("wp_ms_poltava_armed", {"LoadoutVariant": fit}))
        with self.assertRaises(SystemExit):
            bp.timed_attacks(dict(key="t", minutes=60), dict(
                type="wp_ms_poltava_armed", station="s", side="red",
                attacks=[(14, "wp_ss-n-2c", "x#1", 1)]), {"LoadoutVariant": "Default",
                                                          "WeaponStatus": "Hold"}, [], "t")

    def test_a_loadout_list_ends_at_its_comment(self):
        kind, path = bp.unit_file("civ_fv_dhow")
        self.assertEqual(bp.loadouts(path), ["Empty"])
        kind, path = bp.unit_file("raaf_f-35a")
        if path is not None:
            offered = bp.loadouts(path)
            self.assertNotIn("StrikePrecision", offered)
            self.assertFalse([f for f in offered if "#" in f or "/" in f])


class HeldObjectives(unittest.TestCase):
    """held_objectives(): a protect or survive objective the win line may
    complete is one no loss can fail while the mission goes on. MK04 failed
    Ships on the first tanker and ended on the second, so one tanker sunk and
    two in wrote Ships complete on the win; SW07's Package the same."""

    MEMBERS = {"convoy": ["Taskforce1Vessel2", "Taskforce1Vessel3", "Taskforce1Vessel4"],
               "pair": ["Taskforce1Vessel5", "Taskforce1Vessel6"]}

    def held(self, resolve, fatal):
        return bp.held_objectives(dict(resolve=resolve, fatal=fatal), self.MEMBERS)

    def test_a_loss_the_mission_survives_is_not_completed_on_the_win(self):
        three = ("protect", "convoy#1", "convoy#2", "convoy#3")
        self.assertEqual(self.held({"Ships": three},
                                   [F("Ships", ["convoy#1", "convoy#2", "convoy#3"], 2)]), [])
        self.assertEqual(self.held({"Ships": three}, [F("Ships")]), ["Ships"])
        self.assertEqual(self.held({"Ships": three}, []), [])

    def test_a_subset_fatal_holds_only_when_the_rest_cannot_fail_it(self):
        # One hull whose loss alone ends it: held only if the objective
        # tolerates losing the other.
        self.assertEqual(self.held({"Pair": ("protect", "pair#1", "pair#2")},
                                   [F("Pair", ["pair#1"])]), [])
        self.assertEqual(self.held({"Pair": ("protect", "pair#1", "pair#2", 2)},
                                   [F("Pair", ["pair#1"])]), ["Pair"])

    def test_a_survive_objective_fails_only_when_all_are_lost(self):
        self.assertEqual(self.held({"Group": ("survive", "convoy")}, [F("Group")]), ["Group"])

    def test_no_built_win_completes_an_objective_a_loss_already_failed(self):
        # Over every built mission: a Taskforce1 victory may complete an
        # objective a non-terminal trigger fails only if a defeat trigger
        # fails it on any loss that trigger counts.
        files = sorted(set(PACK.glob("campaigns/*/missions/*.ini")) |
                       set(PACK.glob("missions/*/*.ini")))
        if not files:
            self.skipTest("pack not built")

        def split(v):
            return set(filter(None, (v or "").split(",")))

        def loss(b):
            if b.get("Condition_Condition1_Type") != "UnitDestroyed":
                return None
            return (split(b["Condition_Condition1_Units"]),
                    int(b.get("Condition_Condition1_MinimumUnits", "1")))

        bad = []
        for f in files:
            trig = {k: b for k, b in coverage_check.blocks(f.read_text(encoding="utf-8")).items()
                    if re.match(r"Trigger\d+$", k)}
            defeats = [b for b in trig.values() if b.get("Action_Victory") == "Taskforce2"]
            for name, win in trig.items():
                if win.get("Action_Victory") != "Taskforce1":
                    continue
                for oid in split(win.get("Action_ObjectivesCompleted")):
                    for other, b in trig.items():
                        if "Action_Victory" in b or oid not in split(b.get("Action_ObjectivesFailed")):
                            continue
                        c = loss(b)
                        ends = c is not None and any(
                            d is not None and len(c[0] - d[0]) + d[1] - 1 < c[1]
                            for d in (loss(x) for x in defeats
                                      if oid in split(x.get("Action_ObjectivesFailed"))))
                        if not ends:
                            bad.append(f"{f.name}: {name} completes {oid}, which {other} fails")
        self.assertEqual(bad, [])


def _built_missions():
    return sorted(set(PACK.glob("campaigns/*/missions/*.ini")) |
                  set(PACK.glob("missions/*/*.ini")))


class DefeatCancels(unittest.TestCase):
    """A defeat terminal fails, beside its own objective, every protect or
    survive objective its own condition fails as well, and cancels only the
    rest (failed_with()). Action_ObjectivesCancel wins over a failure in the
    game, so Southern Watch O6 cancelled Flagship on the lead ship's loss,
    the loss that had just failed it, and its -15 was never charged (review
    of 11 Nov 2026). Stock 03 Lifeline Trigger2 and HuntersOrHunted
    Trigger4 are the shapes."""

    MEMBERS = {"escort": ["Taskforce1Vessel1"],
               "convoy": ["Taskforce1Vessel2", "Taskforce1Vessel3", "Taskforce1Vessel4"],
               "pair": ["Taskforce1Vessel5", "Taskforce1Vessel6"]}

    def failed(self, resolve, lost, least):
        return bp.failed_with(dict(resolve=resolve), self.MEMBERS, lost, least)

    def test_the_loss_that_ends_it_fails_the_objective_it_is_about(self):
        resolve = {"Convoy": "victory", "Flagship": ("protect", "escort"),
                   "Ships": ("protect", "convoy", 2), "Pair": ("survive", "pair")}
        self.assertEqual(self.failed(resolve, ["Taskforce1Vessel1"], 1), ["Flagship"])
        # one of three tankers lost is not two
        self.assertEqual(self.failed(resolve, self.MEMBERS["convoy"], 1), [])
        self.assertEqual(self.failed(resolve, self.MEMBERS["convoy"], 2), ["Ships"])
        # a survive objective fails only when all of its units are lost
        self.assertEqual(self.failed(resolve, ["Taskforce1Vessel5"], 1), [])
        self.assertEqual(self.failed(resolve, self.MEMBERS["pair"], 2), ["Pair"])
        # every ship lost fails all three
        ships = [t for g in self.MEMBERS.values() for t in g]
        self.assertEqual(self.failed(resolve, ships, len(ships)), ["Flagship", "Ships", "Pair"])

    def test_the_second_convoy_fails_flagship_with_the_mission(self):
        f = PACK / "campaigns" / "sest-southern-watch" / "missions" / \
            "Southern Watch O6 - The Second Convoy.ini"
        if not f.is_file():
            self.skipTest("pack not built")
        trig = {b.get("Name"): b for k, b in coverage_check.blocks(
            f.read_text(encoding="utf-8")).items() if re.match(r"Trigger\d+$", k)}
        for name in ("Convoy lost - mission over", "Player force gone"):
            with self.subTest(trigger=name):
                self.assertEqual(trig[name]["Action_ObjectivesFailed"], "Convoy,Flagship")
                self.assertEqual(trig[name]["Action_ObjectivesCancel"], "Vigilant,Decoy,Traffic")
        # the convoy reaching the Banda Sea is no loss: Flagship is cancelled
        self.assertEqual(trig["Convoy denied"]["Action_ObjectivesCancel"],
                         "Vigilant,Decoy,Flagship,Traffic")

    def test_no_built_defeat_cancels_a_failure_its_own_condition_writes(self):
        files = _built_missions()
        if not files:
            self.skipTest("pack not built")

        def split(v):
            return [x for x in (v or "").split(",") if x]

        def only(b):
            conds = {}
            for k, v in b.items():
                m = re.match(r"Condition_(?:Condition(\d+)_)?(\w+)$", k)
                if m:
                    conds.setdefault(m.group(1) or "1", {})[m.group(2)] = v
            if len(conds) > 1 and all(
                    c.get("Type") == "HasNoUnitsOfType" and c.get("Taskforce") == "Taskforce1"
                    for c in conds.values()) and "OR" not in b.get("ConditionsCompleted", ""):
                # the flying force: Aircraft AND Helicopter, one condition each
                return {"Type": "HasNoUnitsOfType", "Taskforce": "Taskforce1",
                        "UnitType": ",".join(c.get("UnitType", "") for c in conds.values())}
            return next(iter(conds.values())) if len(conds) == 1 else None

        family = {"Vessel": "Taskforce1Vessel", "Submarine": "Taskforce1Submarine",
                  "Aircraft": "Taskforce1Aircraft", "Helicopter": "Taskforce1Helicopter"}
        bad = []
        for f in files:
            trig = {k: b for k, b in coverage_check.blocks(f.read_text(encoding="utf-8")).items()
                    if re.match(r"Trigger\d+$", k)}
            own = []
            for b in trig.values():
                c = only(b)
                if "Action_Victory" in b or not c or c.get("Type") != "UnitDestroyed":
                    continue
                units = split(c.get("Units"))
                own += [(o, set(units), int(c.get("MinimumUnits") or len(units)))
                        for o in split(b.get("Action_ObjectivesFailed"))]
            for name, t in trig.items():
                c = only(t)
                if t.get("Action_Victory") != "Taskforce2" or not c:
                    continue
                cancel = split(t.get("Action_ObjectivesCancel"))
                for o, units, least in own:
                    if o not in cancel:
                        continue
                    if c.get("Type") == "UnitDestroyed":
                        lost = set(split(c.get("Units")))
                        k = int(c.get("MinimumUnits") or len(lost))
                        implied = max(0, k - len(lost - units)) >= least
                    elif c.get("Type") == "HasNoUnitsOfType" and c.get("Taskforce") == "Taskforce1":
                        stems = [family[x] for x in split(c.get("UnitType")) if x in family]
                        gone = {u for u in units
                                if any(re.fullmatch(s + r"\d+", u) for s in stems)}
                        implied = len(gone) >= least
                    else:
                        continue
                    if implied:
                        bad.append(f"{f.name}: {name} ({t.get('Name')}) cancels {o}, "
                                   f"which its own condition fails")
        self.assertEqual(bad, [])

    def test_no_built_trigger_lists_several_unit_types_in_one_condition(self):
        # The game parses Condition_UnitType with Enum.TryParse, which ORs a
        # comma list into one ObjectType: Aircraft,Helicopter (3|4) is
        # Missile, so D8 - The Long Perimeter was lost at its first tick
        # (PC playtest 18 Dec 2026). One type per condition, joined by AND.
        files = _built_missions()
        if not files:
            self.skipTest("pack not built")
        bad = [f"{f.name}: {line.strip()}"
               for f in files for line in f.read_text(encoding="utf-8").splitlines()
               if re.match(r"Condition_(?:Condition\d+_)?UnitType=.*,", line)]
        self.assertEqual(bad, [])

    def test_the_long_perimeter_is_lost_only_when_nothing_flies(self):
        f = PACK / "missions" / "Southern Watch - Dispatches" / \
            "Southern Watch D8 - The Long Perimeter.ini"
        if not f.is_file():
            self.skipTest("pack not built")
        trig = {b.get("Name"): b for k, b in coverage_check.blocks(
            f.read_text(encoding="utf-8")).items() if re.match(r"Trigger\d+$", k)}
        gone = trig["Player force gone"]
        self.assertEqual(gone["ConditionsCompleted"], "<Condition1> AND <Condition2>")
        self.assertEqual([gone[f"Condition_Condition{i}_UnitType"] for i in (1, 2)],
                         ["Aircraft", "Helicopter"])
        self.assertNotIn("Condition_UnitType", gone)


class SouthernReachStrikeRow(unittest.TestCase):
    """check_flights' first rule counts the allied reserve's held aircraft
    until the reserve is settled (12 Nov 2026). On the base roster alone,
    StrikePrecision read as an orphan once the RAAF F-35A's commented-out
    tail stopped counting, and Southern Reach's strike rows dropped it while
    the F-35C, F-15E SE and both FGR4s that TS09 and TS11 sell fly it."""

    def test_a_fit_only_a_reserve_aircraft_defines_passes_rule_one(self):
        kind, base = bp.unit_file("raaf_f-35a")
        _k, other = bp.unit_file("usn_f-35c")
        if base is None or other is None:
            self.skipTest("the F-35s are not exported")
        if "StrikePrecision" in bp.loadouts(base) or "StrikePrecision" not in bp.loadouts(other):
            self.skipTest("the F-35s' fits have changed")
        row = f"Attack|Maritime Strike|Bomber/SEAD|2|{bp.loadouts(base)[0]}/StrikePrecision"
        roster = [dict(unit="raaf_f-35a")]
        with self.assertRaises(SystemExit) as cm:
            bp.check_flights([row], roster)
        self.assertIn("'StrikePrecision', which nothing", str(cm.exception))
        bp.check_flights([row], roster, reserve=["usn_f-35c"])
        with self.assertRaises(SystemExit):
            bp.check_flights([row], roster, reserve=["usn_fa-18f_blk3"])

    def test_the_strike_windows_offer_strikeprecision(self):
        text = PACK / "campaigns" / "sest-southern-reach" / "campaign.ini"
        if not text.is_file():
            self.skipTest("pack not built")
        missions = coverage_check.blocks(text.read_text(encoding="utf-8"))
        for key in ("The Southern Convoy", "Approaches"):
            with self.subTest(mission=key):
                block = next(b for k, b in missions.items() if k.startswith("Mission")
                             and b.get("MissionFile", "").endswith(f" - {key}.ini"))
                attack = [v for k, v in block.items()
                          if k.startswith("TaskForceModeAirTaskingFlight")
                          and v.startswith("Attack|")]
                self.assertEqual(len(attack), 1)
                self.assertIn("StrikePrecision", attack[0].split("|")[4].split("/"))
                sold = {e.split(",")[0] for e in
                        block["TaskForceModeAllowedRosterUnits"].split("|")}
                self.assertLessEqual({"usn_f-35c", "usaf_f-15e_SE", "raf_ef2000_fgr4_late",
                                      "eu_ef2000_fgr4_late"}, sold)


def _required_sections(path):
    """{section label ('1', '1b', '2', '3', '3b', '4'): [Workshop ids]} of a
    built REQUIRED-MODS.txt."""
    out, cur = {}, None
    for line in path.read_text(encoding="utf-8").splitlines():
        head = re.match(r"^(\d+b?)\. ", line)
        if head:
            cur = head.group(1)
            out.setdefault(cur, [])
            continue
        row = re.match(r"^  (\d{6,})\s", line)
        if row and cur:
            out[cur].append(row.group(1))
    return out


class RequiredModsLists(unittest.TestCase):
    """The generated lists agree with each other (review of 11 Nov 2026): a
    mod a required mod asks for is in list 1 only, not again in the
    Dispatches' list, and the url list, REQUIRED-MODS.txt and coverage.md
    name the same mods as needed."""

    SLUG_DOCS = {"sest-southern-watch": "southern-watch", "sest-southern-reach": "southern-reach",
                 "sest-red-line": "red-line", "sest-sulu-line": "sulu-line",
                 "sest-makran-line": "makran-line"}

    def lists(self):
        found = {slug: PACK / "campaigns" / slug / "REQUIRED-MODS.txt" for slug in self.SLUG_DOCS}
        found = {k: v for k, v in found.items() if v.is_file()}
        if not found:
            self.skipTest("pack not built")
        return found

    def test_no_workshop_id_is_in_two_lists(self):
        # List 3 is left out: Anchor Chain is a library a mod in list 1 asks
        # for, and the list says so.
        for slug, path in self.lists().items():
            sections = _required_sections(path)
            seen = collections.Counter(t for s in ("1", "1b", "3b", "4")
                                       for t in set(sections.get(s, [])))
            with self.subTest(campaign=slug):
                self.assertEqual(sorted(t for t, n in seen.items() if n > 1), [])

    def test_the_url_list_counts_lists_1_and_1b(self):
        for slug, path in self.lists().items():
            sections = _required_sections(path)
            urls = (bp.ROOT / "docs" / "campaigns" / self.SLUG_DOCS[slug] /
                    "required-mods-urls.txt").read_text(encoding="utf-8")
            ids = re.findall(r"\?id=(\d+)", urls)
            with self.subTest(campaign=slug):
                self.assertIn(f"\n{len(ids)} items, in canonical load order", "\n" + urls)
                self.assertEqual(sorted(ids), sorted(sections.get("1", []) + sections.get("1b", [])))
                self.assertNotIn("cannot name a mod the campaign does", urls)

    def test_coverage_never_calls_a_needed_mod_not_reached(self):
        by_id = {str(m["workshop_id"]): m["id"] for m in bp.catalog()["mods"]
                 if m.get("workshop_id")}
        for slug in self.lists():
            docs = bp.ROOT / "docs" / "campaigns" / self.SLUG_DOCS[slug]
            urls = (docs / "required-mods-urls.txt").read_text(encoding="utf-8")
            needed = {by_id[i] for i in re.findall(r"\?id=(\d+)", urls)}
            report = (bp.ROOT / "docs" / "campaign-coverage.md" if slug == "sest-southern-watch"
                      else docs / "coverage.md").read_text(encoding="utf-8")
            tail = report.partition("## Enabled, and not reached by this campaign")[2]
            unreached = set(re.findall(r"^\| `([^`]+)` \|", tail, re.M))
            listed = set(re.findall(r"^\| `([^`]+)` \|", report, re.M)) - unreached
            with self.subTest(campaign=slug):
                self.assertEqual(sorted(needed & unreached), [])
                self.assertEqual(sorted(needed - listed), [])

    def test_the_files_dependencies_are_required(self):
        # The US Submarines' Virginia animation and sonars (Approaches'
        # Virginia, once usn_ssn_virginia_2027). Euromod - Anchorchain
        # Expansion Pack was here until it left the Workshop (1.2.23): no list
        # may name it. Red Line's Y-9FQ needed the Y-8/Y-9
        # family's [KQT-8] until that mod left the Workshop on 12 Nov 2026;
        # SEST Collection Fixes defines it since.
        want = {"sest-southern-reach": ["3433957933"]}
        lists = self.lists()
        if "sest-red-line" in lists:
            self.assertNotIn("3637954857", lists["sest-red-line"].read_text(encoding="utf-8"))
        for slug, ids in want.items():
            if slug not in lists:
                continue
            sections = _required_sections(lists[slug])
            for i in ids:
                with self.subTest(campaign=slug, mod=i):
                    self.assertIn(i, sections["1"])
                    self.assertNotIn(i, sections.get("4", []))

    def test_no_list_names_a_mod_removed_from_the_workshop(self):
        # The standalone J-8, J-11 and Y-8/Y-9 family left the Workshop and
        # the owner's subscriptions on 12 Nov 2026: the PLAAF Aircraft Pack
        # carries the J-8 and J-11, the PLAN Pack the Y-8/Y-9 family.
        gone = ("3433577445", "3436170138", "3637954857", "3784474738")
        order = (bp.ROOT / "data" / "load-order.tokens.txt").read_text(encoding="utf-8")
        for i in gone:
            with self.subTest(order=i):
                self.assertNotIn(i, order)
        lists = self.lists()
        for slug, path in lists.items():
            docs = bp.ROOT / "docs" / "campaigns" / self.SLUG_DOCS[slug]
            report = (bp.ROOT / "docs" / "campaign-coverage.md" if slug == "sest-southern-watch"
                      else docs / "coverage.md")
            for text_path in (path, docs / "required-mods-urls.txt", report):
                text = text_path.read_text(encoding="utf-8")
                for i in gone:
                    with self.subTest(campaign=slug, file=text_path.name, mod=i):
                        self.assertNotIn(i, text)
        for name in ("REQUIRED-MODS.txt", "LOAD-ORDER.txt"):
            path = PACK / name
            if path.is_file():
                for i in gone:
                    with self.subTest(file=name, mod=i):
                        self.assertNotIn(i, path.read_text(encoding="utf-8"))

    def test_a_requirement_with_no_source_is_not_promoted(self):
        self.assertEqual(bp.catalog_requires("royal-australian-defence-forces"), ["3491248180"])
        self.assertNotIn("3505420313", bp.catalog_requires("the-royal-navy"))
        self.assertNotIn("3380210757", bp.catalog_requires("pakistani-pack"))
        self.assertEqual(bp.catalog_requires("modern-plan-systems"), [])
        self.assertIn("3784474738", bp.catalog_requires("euromod-ran"))
        self.assertIn("3784474738", bp.catalog_requires("modern-us-navy"))
        self.assertEqual(bp.catalog_requires("us-navy-2027"), ["3433957933"])


class CrossDeckCredit(unittest.TestCase):
    """SEST Cross-Deck is credited where a deck takes an airframe only
    through its stub (cross_deck_credit()): the Tughril's own list has no
    Z-9CE. Until 12 Nov 2026 Makran Line and Sulu Line listed the pack as
    not used (review of 11 Nov 2026)."""

    def test_only_a_stub_only_pair_is_credited(self):
        if bp.unit_file("pns_type_054a_p")[1] is None:
            self.skipTest("the Pakistani Pack is not exported")
        self.assertEqual(bp.cross_deck_credit("pns_type_054a_p", ["plan_z-9ce"]),
                         [("SEST_Cross_Deck", "deck", "pns_type_054a_p / plan_z-9ce")])
        # her own list names the Z-9F: no stub needed
        self.assertEqual(bp.cross_deck_credit("pns_type_054a_p", ["plan_z-9f"]), [])

    def test_makran_and_sulu_list_it_as_a_pack_they_use(self):
        for slug in ("sest-makran-line", "sest-sulu-line"):
            path = PACK / "campaigns" / slug / "REQUIRED-MODS.txt"
            if not path.is_file():
                self.skipTest("pack not built")
            text = path.read_text(encoding="utf-8")
            packs = text.partition("\n2. ")[2].partition("\n3. ")[0]
            with self.subTest(campaign=slug):
                self.assertIn("a deck a flight lands on", packs)
                self.assertIn("SEST Cross-Deck", packs)
                self.assertNotIn("SEST Cross-Deck", text.partition("4. NOT USED")[2])


def _trigger_numbers(text):
    """{trigger name: its number} in a rendered mission."""
    return {m.group(2): int(m.group(1)) for m in
            re.finditer(r"^\[Trigger(\d+)\][^\n]*\nName=([^\n]+)", text, re.M)}


class PlayTest18Oct(unittest.TestCase):
    """The rules the play test of 18 Oct 2026 asked for: a stage held for
    minutes before the win arms (SW03's lifters), a second win by sinking
    (SW04's craft), deck prep before the start, a deck's own air group
    (Canberra's Apaches) and air-tasking rows that offer every fit an
    aircraft can fly for the job."""

    def test_a_held_stage_arms_the_win_after_its_minutes(self):
        v = dict(small_mission()["victory"],
                 after=dict(kind="area", units="group", at=(-4.40, 128.70), radius=3,
                            min_units=1, hold_minutes=3, intel="Over the rig.",
                            held=("Loaded.", "All aboard.")))
        m = small_mission(victory=v)
        triggers = rendered(m)
        _name, text = bp.render(m, *small_placement())
        n = _trigger_numbers(text)
        self.assertIn(f"Action_EnableTriggers=Trigger{n['Stage held']}", triggers["Stage"])
        # Enabled AND reactivated, in that order, as 04 Chagos Gambit arms its
        # rain loop: enabling alone leaves the Time condition counting from
        # mission start (step-3 design, finding 1; 10 Nov 2026).
        stage = triggers["Stage"]
        reactivate = f"Action_ReactivateTriggers=Trigger{n['Stage held']}"
        self.assertIn(reactivate, stage)
        self.assertLess(stage.index(f"Action_EnableTriggers=Trigger{n['Stage held']}"),
                        stage.index(reactivate))
        held = triggers["Stage held"]
        self.assertIn("Disabled=True", held)
        self.assertIn("Condition_Condition2_Time=180", held)
        self.assertIn("ConditionsCompleted=<Condition1> AND <Condition2>", held)
        self.assertIn("Action_Taskforce1_Message=StageHeldMessage", held)
        self.assertIn(f"Action_EnableTriggers=Trigger{n['Objective met']}", held)
        self.assertIn("Disabled=True", triggers["Objective met"])
        self.assertIn("StageHeldMessage=<color=yellow>Loaded.</color>|All aboard.", text)

    def test_a_held_stage_starts_its_clock_at_the_arrival(self):
        # The stock pattern this follows: 04 Chagos Gambit's Trigger3 arms
        # its disabled Time= trigger with both actions, enable then
        # reactivate (lines 510-526 of the stock file).
        chagos = (bp.ROOT / "mods-source" / "_vanilla" / "original" / "campaigns"
                  / "strike-group-molniya-1985" / "missions" / "04 Chagos Gambit.ini"
                  ).read_text(encoding="utf-8", errors="replace")
        rain = re.search(r"^\[Trigger3\]\n(.*?)(?=^\[)", chagos, re.M | re.S).group(1)
        self.assertIn("Condition_Condition1_Type=Time", rain)
        self.assertRegex(rain, r"Action_EnableTriggers=Trigger4\nAction_ReactivateTriggers=Trigger4\n")
        # And every built mission with a held stage (SW03 Rig Seventeen and
        # RLC1 Pilot in the Water, in the campaign and mission-browser
        # copies) arms its held trigger the same way.
        pack = bp.ROOT / "integration" / "campaign" / "SEST_Campaign"
        found = []
        for ini in sorted(pack.rglob("*.ini")):
            text = ini.read_text(encoding="utf-8", errors="replace")
            if "\nName=Stage held\n" not in text:
                continue
            n = _trigger_numbers(text)
            stage = re.search(rf"^\[Trigger{n['Stage']}\][^\n]*\n(.*?)(?=^\[|\Z)", text,
                              re.M | re.S).group(1)
            held = n["Stage held"]
            with self.subTest(mission=ini.name):
                self.assertIn(f"Action_EnableTriggers=Trigger{held}\n"
                              f"Action_ReactivateTriggers=Trigger{held}\n", stage)
            found.append(ini.stem)
        if not found:
            self.skipTest("pack not built")
        self.assertEqual(sorted(set(found)), ["Red Line C1 - Pilot in the Water",
                                              "Southern Watch 03 - Rig Seventeen"])
        self.assertEqual(len(found), 4)

    def test_a_held_stage_needs_its_message(self):
        v = dict(small_mission()["victory"],
                 after=dict(kind="area", units="group", at=(-4.40, 128.70),
                            hold_minutes=3))
        with self.assertRaisesRegex(SystemExit, "held"):
            rendered(small_mission(victory=v))

    def test_sinking_after_the_stage_is_a_win_without_the_bonus(self):
        objectives = small_mission()["objectives"] + [("Taken", "Take her", "15,0,None")]
        v = dict(kind="arrive", station="spoiler", at=(-4.30, 128.60), radius=12,
                 objective="Withdrawal", bonus=["Taken"], or_destroyed="She is sunk.",
                 after=dict(kind="classify", units="spoiler", min_units=1))
        m = small_mission(victory=v, objectives=objectives,
                          resolve={"Withdrawal": "victory", "Taken": "victory",
                                   "Spoiler": ("destroy", "spoiler", 1)})
        triggers = rendered(m)
        _name, text = bp.render(m, *small_placement())
        n = _trigger_numbers(text)
        self.assertIn(f"Action_EnableTriggers=Trigger{n['Objective met']},"
                      f"Trigger{n['Objective met by sinking']}", triggers["Stage"])
        self.assertIn("Action_ObjectivesCompleted=Withdrawal,Taken", triggers["Objective met"])
        sunk = triggers["Objective met by sinking"]
        self.assertIn("Disabled=True", sunk)
        self.assertIn("Condition_Condition1_Type=UnitDestroyed", sunk)
        self.assertIn("Action_ObjectivesCompleted=Withdrawal", sunk)
        self.assertIn("Action_Victory=Taskforce1", sunk)
        self.assertIn("Action_Taskforce1_Message=SunkVictoryMessage", sunk)

    def test_deck_prep_pause_requires_an_explicit_mission_choice(self):
        # A carrier or generated force must not imply the unusable modal.
        for generation in (None, "Generated"):
            self.assertNotIn("Allow initial flight deck prep",
                             rendered(small_mission(generation=generation)))
        self.assertIn("Action_PrepareFlightDeck=True",
                      rendered(small_mission(initial_deck_prep=True))[
                          "Allow initial flight deck prep"])

    def _deck(self, **unit):
        m = dict(key="Test Deck", centre=(-11.6, 126.6), date=(2028, 10, 24),
                 blue_nation="Australia", red_nation="China",
                 stations={"amphib": S(-11.6, 126.6, "Amphibious group", heading=10)},
                 units=[U("blue", "SEST_RAN_Fleet", "ran_lhd_canberra", "amphib", **unit)])
        placed, _m, credits, _f = bp.place(m, bp.CoastPlacer(bp.coast_data(m), m))
        return placed["Taskforce1Vessel"][0][1], credits

    def test_a_deck_carries_its_own_air_group(self):
        keys, credits = self._deck(
            air_group=[("adf_ah-64e", "Squadron1", 2)],
            ready=[("adf_ah-64e", "Squadron1", "AntiShip", 2, 0)])
        self.assertEqual(keys["CustomAirGroup"], "True")
        self.assertEqual(keys["adf_ah-64e"], "Squadron1,2")
        self.assertEqual(keys["FlightDeck_ReadyUpTasks"], "1")
        self.assertEqual(keys["FlightDeck_ReadyUpTask1"], "adf_ah-64e,Squadron1,AntiShip,2,0")
        self.assertIn(bp.owner("aircraft/adf_ah-64e.ini"), credits)

    def test_an_air_group_the_deck_cannot_take_stops_the_build(self):
        with self.assertRaisesRegex(SystemExit, "does not take"):
            self._deck(air_group=[("usn_p8", "Squadron3", 1)])
        with self.assertRaisesRegex(SystemExit, "offers"):
            self._deck(air_group=[("adf_ah-64e", "Squadron1", 2)],
                       ready=[("adf_ah-64e", "Squadron1", "NoSuchFit", 2, 0)])

    def test_tasking_rows_offer_every_fit_for_the_job(self):
        missions = [dict(window=dict(flights=[
            "CAP|Combat Air Patrol|Fighter|2|MurderHornetCAP",
            "Attack|Maritime Strike|Bomber/SEAD|2|MurderHornetAntiShip"]))]
        bp.widen_flights(missions, [dict(unit="usn_fa-18f_blk3")])
        cap, attack = (set(r.split("|")[4].split("/")) for r in missions[0]["window"]["flights"])
        self.assertIn("MurderHornetPenetrator", cap)       # AIM-120D and AIM-174B
        self.assertNotIn("MH_CAP_424", cap)                # AIM-424: barred
        self.assertNotIn("SEST_Intercept260", cap)         # AIM-260: barred
        self.assertNotIn("MurderHornetSEAD", cap)          # carries AGM-88G
        self.assertNotIn("Empty", cap)
        self.assertIn("MH_LRASM", attack)                  # LRASM-ER, an alias of the LRASM
        self.assertIn("MurderHornetSEAD", attack)
        self.assertNotIn("MurderHornetCAP", attack)
        self.assertIn("SEST_REDBACK", attack)              # AGR-30: air first, ASuW second
        self.assertNotIn("SEST_REDBACK", cap)
        self.assertNotIn("MurderHornetPenetrator", attack) # AIM-174B's ASuW secondary is not counted
        self.assertEqual(missions[0]["window"]["flights"][0].split("|")[4].split("/")[0],
                         "MurderHornetCAP")                 # the authored fit stays first


class HomeBases(unittest.TestCase):
    """Where the player's force is generated in, a player-side aircraft
    names no Taskforce1 ship as its HomeBase - stock never does, and Rig
    Seventeen died in ResolvePlacedCampaignAircraft twice when it did."""

    @staticmethod
    def placed():
        return {
            "Taskforce1Vessel": [
                ("Taskforce1Vessel1", _keys("plan_type_054a_p5", 0, 9), None, False),
                ("Taskforce1Vessel2", _keys("plan_cv_type_003", 6, 18), None, False)],
            "Taskforce1Helicopter": [
                ("Taskforce1Helicopter1", _keys("plan_z-18f", 8.4, 19.2), None, False)],
            "Taskforce2Vessel": [
                ("Taskforce2Vessel1", _keys("plan_cv_type_003", 40, 40), None, False)],
            "Taskforce2Helicopter": [
                ("Taskforce2Helicopter1", _keys("plan_z-18f", 41, 41), None, False)],
        }

    def test_a_generated_mission_writes_no_player_ship_home(self):
        placed = self.placed()
        self.assertEqual(bp.assign_home_bases(placed, generated=True), [])
        helo = placed["Taskforce1Helicopter"][0][1]
        self.assertNotIn("HomeBase", helo)
        self.assertEqual(helo["UnlimitedFuel"], "False")      # still charged fuel
        # The other side's deck is not the player's force: it keeps its home.
        self.assertEqual(placed["Taskforce2Helicopter"][0][1]["HomeBase"],
                         "Taskforce2Vessel1")

    def test_a_mission_with_an_airfield_opens_on_the_lead_ship(self):
        # The game selects its first player unit, and land units come first:
        # Northern Watch opened on Banak's runway (play test, 27 Dec 2026).
        placed = self.placed()
        self.assertIsNone(bp.open_on_the_ships(placed))       # no airfield: already on the ships
        self.assertNotIn("SetSelected", placed["Taskforce1Vessel"][0][1])
        placed["Taskforce1LandUnit"] = [
            ("Taskforce1LandUnit1", _keys("airfield_small_1", 70, 20), None, False)]
        self.assertEqual(bp.open_on_the_ships(placed), "Taskforce1Vessel1")
        chosen = [t for entries in placed.values() for t, keys, _n, _x in entries
                  if keys.get("SetSelected") == "True"]
        self.assertEqual(chosen, ["Taskforce1Vessel1"])

    def test_a_mixed_group_is_counted_by_kind_on_the_chart(self):
        import briefing_maps
        # "FF TYPE23 x7" was three warships, three merchantmen and a helicopter.
        unit = lambda kind, name: dict(kind=kind, name=name, type="civ_ms_roro_b", side="friend")
        self.assertEqual(briefing_maps.cluster_label([unit("Vessel", "VIPER")] * 4), "VIPER x4")
        self.assertEqual(briefing_maps.cluster_label([unit("Vessel", "VIPER")]), "VIPER")
        self.assertEqual(briefing_maps.cluster_label(
            [unit("Vessel", "RICHMOND"), unit("Vessel", "LONGSTONE"), unit("Aircraft", "MERLIN")]),
            "2 SHIPS, 1 AIRCRAFT")

        # Each unit is counted by one label only, the closest.
        near = lambda a, b: abs(a["lat"] - b["lat"]) < 0.33
        far, ship, helo = (dict(unit("Vessel", n), lat=lat, lon=0.0)
                           for n, lat in (("FAR", 1.0), ("SHIP", 0.5), ("HELO", 0.7)))
        self.assertEqual([(lead["name"], [u["name"] for u in members]) for lead, members
                          in briefing_maps.clusters_of([ship, far, helo], near)],
                         [("SHIP", ["SHIP", "HELO"]), ("FAR", ["FAR"])])

    def test_a_ship_that_joins_later_is_not_the_one_selected(self):
        placed = self.placed()
        placed["Taskforce1LandUnit"] = [
            ("Taskforce1LandUnit1", _keys("airfield_small_1", 70, 20), None, False)]
        placed["Taskforce1Vessel"][0][1]["Disabled"] = "True"
        self.assertEqual(bp.open_on_the_ships(placed), "Taskforce1Vessel2")

    def test_a_mission_launched_as_authored_keeps_the_deck(self):
        placed = self.placed()
        self.assertEqual(bp.assign_home_bases(placed, generated=False), [])
        self.assertEqual(placed["Taskforce1Helicopter"][0][1]["HomeBase"],
                         "Taskforce1Vessel2")

    def test_no_shipped_generated_mission_names_a_player_ship_home(self):
        for spec in bp.campaign_specs():
            camp = bp.ROOT / "integration" / "campaign" / "SEST_Campaign" / "campaigns" / spec["SLUG"]
            ini = (camp / "campaign.ini").read_text(encoding="utf-8")
            for block in re.split(r"\n(?=\[)", ini):
                gen = re.search(r"^TaskForceModeMissionGenerationType=(\S+)", block, re.M)
                path = re.search(r"^MissionFile=campaigns/[^/]+/(.+)$", block, re.M)
                if not (gen and path):
                    continue
                text = (camp / path.group(1).strip()).read_text(encoding="utf-8")
                self.assertNotRegex(text, r"(?m)^HomeBase=Taskforce1Vessel",
                                    path.group(1))


_CROSS_DECK = []


def cross_deck():
    """integration/cross-deck/build_pack.py, loaded once under its own name:
    it shares build_pack's file name, so a plain import would return this
    one. The sys.path entry it adds for its own import is taken back, so no
    later import here resolves against integration/mission-seeds."""
    if not _CROSS_DECK:
        path = HERE.parent / "cross-deck" / "build_pack.py"
        spec = importlib.util.spec_from_file_location("sest_cross_deck", path)
        mod = importlib.util.module_from_spec(spec)
        saved = list(sys.path)
        try:
            spec.loader.exec_module(mod)
        finally:
            sys.path[:] = saved
        _CROSS_DECK.append(mod)
    return _CROSS_DECK[0]


class SuluLineCoalition(unittest.TestCase):
    """Sulu Line's fields and helicopters, ported into the builders on 27 Oct
    2026 from the corrections made by hand on the owner's PC that day
    (docs/campaigns/sulu-line/test-card.md, section 8). A Philippine field
    written without a CustomAirGroup came with the stock airfield_small_1's
    1970s U.S. wing; the H-76 is sold and placed as the mod's AW109E LAH
    (Squadron2); the RAN MH-60R is sold with the Anzac; and SEST Cross-Deck
    gives the Rizal, Malvar, Naresuan, Tarlac and Anzac decks the coalition
    helicopters their own lists leave out (CAMPAIGN_DECK_TYPES)."""

    SLUG = "sest-sulu-line"
    BROWSE = PACK / "missions" / "Sulu Line"
    AIRFRAMES = ("Aircraft", "Helicopter", "VTOL")

    @classmethod
    def setUpClass(cls):
        cls.spec = next(s for s in bp.campaign_specs() if s["SLUG"] == cls.SLUG)
        cls.roster = {e["unit"]: e for e in cls.spec["ROSTER"]}

    def tearDown(self):
        bp.set_campaign(bp.campaign_specs()[0])

    def built(self):
        camp = PACK / "campaigns" / self.SLUG
        if not (camp / "campaign.ini").is_file():
            self.skipTest("pack not built")
        return camp

    def mission_files(self):
        """Every built Sulu mission, the campaign's copy and the browser's."""
        camp = self.built()
        return (sorted((camp / "missions").glob("*.ini"))
                + sorted(self.BROWSE.glob("Sulu Line *.ini")))

    @staticmethod
    def blocks(text, family):
        return re.finditer(rf"^\[({family}\d+)\][^\n]*\n(.*?)(?=^\[|\Z)", text,
                           re.M | re.S)

    def test_every_blue_field_says_what_it_holds(self):
        # By the unit files, not by name: any player-side land unit whose
        # file carries an [AirGroup] would hand that group out free.
        stocked, fields = [], []
        for m in self.spec["MISSIONS"]:
            for u in m["units"]:
                kind, path = bp.unit_file(u["type"])
                if u["side"] != "blue" or kind != "land_units":
                    continue
                if not bp.deck_aircraft(u["type"], kind, path, None, {}):
                    continue
                stocked.append((m["code"], u["type"]))
                self.assertIsNotNone(u.get("air_group"), (m["code"], u["type"]))
                if "airfield" in u["type"] or "airbase" in u["type"]:
                    fields.append(m["code"])
                    self.assertEqual(u["air_group"], [], m["code"])
        # One field in each of the ten missions. The others found here are
        # Fire Mission Jolo's and The Aborlan Battery's drone sites, which
        # carry their own RQ-7s.
        self.assertEqual(sorted(fields), sorted(m["code"] for m in self.spec["MISSIONS"]))
        self.assertGreater(len(stocked), len(fields))

    def test_a_field_left_to_its_stock_air_group_stops_the_build(self):
        sl = importlib.import_module("sulu_line")
        field = U("blue", "_vanilla", "airfield_small_1", "home", name="Field")
        with self.assertRaisesRegex(SystemExit, "SLX: airfield_small_1 inherits"):
            sl.check_fields(dict(code="SLX", units=[field]))
        with self.assertRaisesRegex(SystemExit, "SLX: nato_small_airbase inherits"):
            sl.check_fields(dict(code="SLX", units=[dict(field, type="nato_small_airbase")]))
        sl.check_fields(dict(code="SLX", units=[dict(field, air_group=[])]))
        sl.check_fields(dict(code="SLX", units=[dict(field, side="red")]))

    def test_every_built_field_carries_an_empty_custom_air_group(self):
        fields = 0
        for ini in self.mission_files():
            text = ini.read_text(encoding="utf-8")
            for m in self.blocks(text, "Taskforce1LandUnit"):
                body = m.group(2)
                if not re.search(r"^Type=\S*(airfield|airbase)", body, re.M):
                    continue
                fields += 1
                where = f"{ini.parent.name}/{ini.name} {m.group(1)}"
                self.assertRegex(body, r"(?m)^CustomAirGroup=True$", where)
                keys = re.findall(r"^([^=\n]+)=", body, re.M)
                self.assertEqual([k for k in keys if bp.unit_type(k) in self.AIRFRAMES],
                                 [], where)
        self.assertEqual(fields, 2 * len(self.spec["MISSIONS"]))   # both copies

    def test_the_mh60r_is_sold_only_where_the_anzac_is(self):
        both = []
        for m in self.spec["MISSIONS"]:
            window = m.get("window", {})
            if not window.get("buy"):
                continue
            sold = set(window.get("allow") or self.roster)
            self.assertEqual("ran_mh-60r" in sold, "ran_ffh_anzac" in sold, m["code"])
            if "ran_mh-60r" in sold:
                both.append(m["code"])
        self.assertEqual(both, ["SL04", "SL06"])
        # And as written: each open builder's allowlist (or, without one,
        # the whole roster) names both or neither.
        camp = self.built()
        rostered = set(re.findall(r"^([^;\[=\n]+)=", (camp / "player_task_force_roster.ini")
                                  .read_text(encoding="utf-8"), re.M))
        self.assertIn("ran_mh-60r", rostered)
        spine = (camp / "campaign.ini").read_text(encoding="utf-8")
        windows = []
        for block in re.split(r"\n(?=\[)", spine):
            if not re.search(r"^TaskForceModeEnableTaskForceBuilder=True$", block, re.M):
                continue
            allow = re.search(r"^TaskForceModeAllowedRosterUnits=(.*)$", block, re.M)
            units = ({e.split(",")[0] for e in allow.group(1).split("|")} if allow
                     else rostered)
            self.assertEqual("ran_mh-60r" in units, "ran_ffh_anzac" in units,
                             block.splitlines()[0])
            if "ran_mh-60r" in units:
                windows.append(block.splitlines()[0])
        self.assertEqual(len(windows), 2, windows)

    def test_the_h76_is_sold_and_placed_as_the_aw109e(self):
        self.assertEqual(self.roster["phl_h-76"]["picks"][0], "Squadron2")
        self.assertEqual(self.roster["phl_h-76"]["picks"], ["Squadron2", "Squadron1"])
        placed = [(m["code"], u.get("squadron")) for m in self.spec["MISSIONS"]
                  for u in m["units"] if u["type"] == "phl_h-76"]
        self.assertEqual(len(placed), 9)              # every mission but The Drone Yard
        self.assertEqual({sq for _code, sq in placed}, {"Squadron2"}, placed)
        # The roster note quotes the mod's own name for Squadron2.
        names = [f for f in bp.all_copies("language_en/aircraft_names.ini")
                 if re.search(r"^\[phl_h-76\]", bp.read(f), re.M)]
        self.assertTrue(names)
        section = re.search(r"^\[phl_h-76\][^\n]*\n(.*?)(?=^\[|\Z)", bp.read(names[0]),
                            re.M | re.S)
        self.assertRegex(section.group(1), r"(?m)^Squadron2=AW109E LAH\b")
        self.assertIn("AW109E LAH", self.roster["phl_h-76"]["note"])
        camp = self.built()
        self.assertIn("\nphl_h-76=Squadron2,Squadron1|25\n",
                      (camp / "player_task_force_roster.ini").read_text(encoding="utf-8"))
        flown = 0
        for ini in self.mission_files():
            for m in self.blocks(ini.read_text(encoding="utf-8"), "Taskforce1Helicopter"):
                if re.search(r"^Type=phl_h-76$", m.group(2), re.M):
                    flown += 1
                    self.assertRegex(m.group(2), r"(?m)^SquadronReference=Squadron2$",
                                     ini.name)
        self.assertEqual(flown, 2 * len(placed))       # both copies

    def test_the_generated_missions_h76_names_no_home(self):
        # Accepted on 27 Oct 2026 (review D2): with the frigates' decks taking
        # the H-76, the placed flight in a Generated mission is nearest a
        # player ship, so assign_home_bases writes it no HomeBase, as every
        # other campaign's player helicopter is written. It is still charged
        # fuel. The side operations, launched as authored, keep the field.
        # Test card: Sulu Line 8.4.
        camp = self.built()
        bp.set_campaign(self.spec)
        seen = collections.Counter()
        for m in self.spec["MISSIONS"]:
            ini = camp / "missions" / f"{bp.mission_name(m)}.ini"
            for b in self.blocks(ini.read_text(encoding="utf-8"), "Taskforce1Helicopter"):
                if not re.search(r"^Type=phl_h-76$", b.group(2), re.M):
                    continue
                self.assertRegex(b.group(2), r"(?m)^UnlimitedFuel=False$", ini.name)
                if m.get("generation") == "Generated":
                    seen["generated"] += 1
                    self.assertNotRegex(b.group(2), r"(?m)^HomeBase=", ini.name)
                else:
                    seen["authored"] += 1
                    self.assertRegex(b.group(2), r"(?m)^HomeBase=Taskforce1LandUnit\d+$",
                                     ini.name)
        self.assertEqual(seen, {"generated": 7, "authored": 2})

    # A campaign fit committed before the roster that sells it is held here
    # until a roster does; the day one does, the test below fails until it
    # leaves the set. Makran Line's two (the Z-9CE on the Tughril and
    # Alamgir decks, design step P2) left it when its roster arrived, and the
    # Jose Rizal's H-76 when her model came back (17 Nov 2026).
    AHEAD_OF_ROSTER = set()

    def test_deck_fit_takes_each_campaign_deck_type(self):
        cd = cross_deck()
        pairs = [(deck, a) for deck, types in cd.CAMPAIGN_DECK_TYPES.items() for a in types]
        self.assertEqual(len(pairs), 10)
        self.assertLessEqual(self.AHEAD_OF_ROSTER, set(pairs))
        rosters = [{e["unit"] for e in s["ROSTER"]} for s in bp.campaign_specs()]
        for deck, a in pairs:
            # Each is a deck and an aircraft one campaign sells together.
            sold = any({deck, a} <= units for units in rosters)
            if (deck, a) in self.AHEAD_OF_ROSTER:
                self.assertFalse(sold, f"{a} on {deck} is sold now: drop it from AHEAD_OF_ROSTER")
            else:
                self.assertTrue(sold, (deck, a))
        if not any(bp.CROSS_DECK.glob("*_CrossDeck_SEST.ini")):
            self.skipTest("SEST Cross-Deck not built")
        for deck, a in pairs:
            if (deck, a) in self.AHEAD_OF_ROSTER and not bp.CROSS_DECK.joinpath(
                    cd.stub_name(deck)).is_file():
                continue          # its stub comes with the next rebuild
            self.assertEqual(bp.deck_fit(a, bp.unit_type(a), deck, True), 0, f"{a} on {deck}")

    def test_a_campaign_fit_is_called_one_in_the_stub(self):
        cd = cross_deck()
        only = cd.stub("pn_ffg-150", "SEST_Replenishment", "philippines", ["rok_mk99_a"],
                       {cd.CAMPAIGN_FITS: ["phl_h-76"]})
        self.assertIn("# takes the campaign fit below, which no family reaches", only)
        self.assertNotIn("one of each family", only)
        self.assertIn(f"#   {cd.CAMPAIGN_FITS}: phl_h-76\n", only)
        self.assertTrue(only.endswith("[FlightDeck]\nAircraftSupported=rok_mk99_a,phl_h-76\n"))
        two = cd.stub("pn_ffg-150", "SEST_Replenishment", "philippines", ["rok_mk99_a"],
                      {cd.CAMPAIGN_FITS: ["phl_h-76", "ran_mh-60r"]})
        self.assertIn("# takes the campaign fits below", two)
        mixed = cd.stub("ran_ffh_anzac", "SEST_RAN_Fleet", "australia", ["ran_mh-60r"],
                        {"Seahawk (S-70B / SH-60 / MH-60)": ["usn_mh-60r"],
                         cd.CAMPAIGN_FITS: ["phl_h-76"]})
        self.assertIn("one of each family", mixed)
        self.assertIn("the campaign fit listed last", mixed)
        plain = cd.stub("ran_ffh_anzac", "SEST_RAN_Fleet", "australia", ["ran_mh-60r"],
                        {"Seahawk (S-70B / SH-60 / MH-60)": ["usn_mh-60r"]})
        self.assertNotIn("campaign", plain.lower())

    def test_the_campaign_and_browser_copies_differ_only_by_flag_and_standalone_escorts(self):
        camp = self.built()
        names = sorted(p.name for p in (camp / "missions").glob("*.ini"))
        self.assertEqual(len(names), len(self.spec["MISSIONS"]))
        for name in names:
            self.assertEqual(browser_copy_problems((camp / "missions" / name).read_bytes(),
                                                   (self.BROWSE / name).read_bytes(), name),
                             [], name)
            brief = camp / "missions" / f"{name[:-4]}_briefing"
            files = [f for f in sorted(brief.rglob("*")) if f.is_file()]
            self.assertTrue(files, brief.name)
            for f in files:
                twin = self.BROWSE / f.relative_to(camp / "missions")
                self.assertEqual(without_scenario_play(f.read_bytes()),
                                 without_scenario_play(twin.read_bytes()), str(twin))


class StandaloneEscorts(unittest.TestCase):
    """A Generated or Replaced mission played from the Scenarios menu: the
    game builds the bought force only inside a running linear campaign
    (SceneCreator._isLinearCampaign), so the mission-browser copy carries a
    small default task group beside the anchor hull. The campaign copy never
    does, and a detached, dispatch or opted-out mission gets none."""

    def tearDown(self):
        bp.set_campaign(bp.campaign_specs()[0])

    @staticmethod
    def vessels(text):
        m = re.search(r"(?m)^NumberOfTaskforce1Vessels=(\d+)", text)
        n = int(m[1]) if m else 0
        tags = {int(t) for t in re.findall(r"(?m)^\[Taskforce1Vessel(\d+)\]", text)}
        return n, tags

    def test_the_rule_is_only_appended_vessels(self):
        camp = ("[Mission]\nCampaignMission=True\nNumberOfTaskforce1Vessels=1\n"
                "[Taskforce1Vessel1]\nType=a\n[Trigger1]\nX=1\n")
        ok = camp.replace("True", "False").replace("Vessels=1", "Vessels=2") \
            + "[Taskforce1Vessel2]\nType=b\n"
        self.assertEqual(bp.standalone_extra(camp, ok), [])
        moved = ok.replace("Type=a", "Type=c")
        self.assertEqual(bp.standalone_extra(camp, moved), ["Taskforce1Vessel1"])
        extra = ok + "[Taskforce2Vessel1]\nType=d\n"
        self.assertEqual(bp.standalone_extra(camp, extra), ["Taskforce2Vessel1"])

    def test_the_clone_station_is_astern_of_the_anchor(self):
        m = dict(anchor="escort", stations={"escort": S(-10.0, 130.0, "Escort", heading=90)})
        st = bp.standalone_station(m)
        self.assertEqual(st["label"], "Task group")
        self.assertAlmostEqual(st["at"][0], -10.0, places=6)
        self.assertAlmostEqual((130.0 - st["at"][1]) * 60 * math.cos(math.radians(10.0)),
                               bp.STANDALONE_ASTERN_NM, places=6)

    def test_opt_outs(self):
        base = dict(generation="Generated", anchor="escort", group="core",
                    units=[U("blue", "SEST_RAN_Fleet", "ran_ffh_anzac", "escort",
                             route=[(-10.0, 131.0, 0)])])
        bp.set_campaign(bp.campaign_specs()[0])
        rows = bp.standalone_escorts(base)
        self.assertTrue(rows)
        self.assertTrue(all(r["station"] == bp.STANDALONE_STATION
                            and r["route"] == [(-10.0, 131.0, 0)] for r in rows))
        for change in (dict(detached=True), dict(group="dispatch"), dict(standalone_escorts=[]),
                       dict(generation=False), dict(anchor=None)):
            self.assertEqual(bp.standalone_escorts(dict(base, **change)), [], change)
        rl06 = importlib.import_module("red_line.rl06_the_quiet_side").MISSION
        self.assertEqual(rl06.get("standalone_escorts"), [])

    def test_only_the_browser_copy_gains_the_task_group(self):
        checked = 0
        for spec in bp.campaign_specs():
            bp.set_campaign(spec)
            camp = PACK / "campaigns" / spec["SLUG"]
            if not (camp / "campaign.ini").is_file():
                self.skipTest("pack not built")
            for m in spec["MISSIONS"]:
                if m["group"] == "dispatch":
                    continue
                name = bp.mission_name(m) + ".ini"
                ours = (camp / "missions" / name).read_text(encoding="utf-8")
                theirs = (PACK / "missions" / bp.browse_folder(m) / name).read_text(
                    encoding="utf-8")
                n, tags = self.vessels(ours)
                self.assertEqual(tags, set(range(1, n + 1)), name)
                bn, btags = self.vessels(theirs)
                want = len(bp.standalone_escorts(m))
                self.assertEqual(bn - n, want, name)
                self.assertEqual(btags, set(range(1, bn + 1)), name)
                for i in range(n + 1, bn + 1):
                    self.assertNotIn("TaskForceModeAnchor=True",
                                     re.search(rf"(?ms)^\[Taskforce1Vessel{i}\].*?(?=^\[|\Z)",
                                               theirs)[0], name)
                checked += bool(want)
        self.assertGreater(checked, 40)

    def test_the_escorts_form_on_the_anchor(self):
        # Formation Manager shows one group: the lead (anchor) ship first,
        # then the escorts. The anchor is in no other formation of the copy,
        # and no unit is in two.
        checked = 0
        for spec in bp.campaign_specs():
            bp.set_campaign(spec)
            if not (PACK / "campaigns" / spec["SLUG"] / "campaign.ini").is_file():
                self.skipTest("pack not built")
            for m in spec["MISSIONS"]:
                want = len(bp.standalone_escorts(m))
                if m["group"] == "dispatch" or not want:
                    continue
                name = bp.mission_name(m) + ".ini"
                ours = (PACK / "campaigns" / spec["SLUG"] / "missions" / name).read_text(
                    encoding="utf-8")
                theirs = (PACK / "missions" / bp.browse_folder(m) / name).read_text(
                    encoding="utf-8")
                anchor = re.search(r"(?ms)^\[(Taskforce1Vessel\d+)\][^\[]*?"
                                   r"^TaskForceModeAnchor=True", theirs)[1]
                n = int(re.search(r"(?m)^NumberOfTaskforce1Vessels=(\d+)", ours)[1])
                escorts = [f"Taskforce1Vessel{i}" for i in range(n + 1, n + want + 1)]
                forms = [f.split("|")[0].split(",") for f in
                         re.findall(r"(?m)^Taskforce1_Formation\d+=(.*)$", theirs)]
                count = re.search(r"(?m)^Taskforce1_NumberOfFormations=(\d+)", theirs)
                self.assertEqual(int(count[1]) if count else 0, len(forms), name)
                led = [f for f in forms if f[0] == anchor]
                self.assertEqual(led, [[anchor] + escorts], name)
                tags = [t for f in forms for t in f]
                self.assertEqual(len(tags), len(set(tags)), name)
                checked += 1
        self.assertGreater(checked, 40)


def ini_sections(text):
    return {k: dict(l.split("=", 1) for l in v.splitlines() if "=" in l)
            for k, v in re.findall(r"(?ms)^\[([^\]]+)\][^\n]*\n(.*?)(?=^\[|\Z)", text)}


class StandalonePlay(unittest.TestCase):
    """The review of 17 Dec 2026: every campaign mission played from the
    Scenarios menu, where no campaign state exists. Four things the campaign
    supplied and the Scenarios copy did not: the campaign's variables (a
    consequence unit vanished), distinct hulls (the escort copied the
    anchor's), the window's force cap (Weapons Free's "one ship") and the
    tasking row's fit (a strike placeholder flew a fighter fit)."""

    BASE = dict(generation="Generated", anchor="escort", group="core", key="Test",
                units=[U("blue", "SEST_RAN_Fleet", "ran_ffh_anzac", "escort",
                         variant="Variant3", route=[(-10.0, 131.0, 0)])])

    def setUp(self):
        bp.set_campaign(next(s for s in bp.campaign_specs()
                             if s["SLUG"] == "sest-southern-watch"))

    def tearDown(self):
        bp.set_campaign(bp.campaign_specs()[0])

    def built(self):
        out = []
        for spec in bp.campaign_specs():
            bp.set_campaign(spec)
            camp = PACK / "campaigns" / spec["SLUG"]
            if not (camp / "campaign.ini").is_file():
                self.skipTest("pack not built")
            for m in spec["MISSIONS"]:
                name = bp.mission_name(m) + ".ini"
                browse = PACK / "missions" / bp.browse_folder(m) / name
                ours = camp / "missions" / name if m["group"] != "dispatch" else None
                out.append((m, name, ours, browse))
        return out

    def test_the_escort_never_copies_a_hull_the_mission_sails(self):
        rows = bp.standalone_escorts(self.BASE)
        self.assertEqual([(r["type"], r["variant"]) for r in rows],
                         [("ran_ffh_anzac", "Variant4")])
        other = dict(self.BASE, units=[dict(self.BASE["units"][0], type="ran_ddg_hobart",
                                            variant="Variant1")])
        self.assertEqual(bp.standalone_escorts(other)[0]["variant"], "Variant3")
        # The Jose Rizal mod names no Variant2: the escort carries its name.
        bp.set_campaign(next(s for s in bp.campaign_specs() if s["SLUG"] == "sest-sulu-line"))
        sulu = dict(self.BASE, units=[U("blue", "euromod-philippines", "pn_ffg-150", "escort",
                                        variant="Variant1", route=[(6.0, 121.0, 0)])])
        first = bp.standalone_escorts(sulu)[0]
        self.assertEqual((first["variant"], first["name"]), ("Variant2", "Antonio Luna FFG-151"))
        # A held ship counts (1.1's SL07 relief corvette is a Pohang, the
        # only Pohang hull): that escort row stays home, the rest sail.
        relief = U("blue", "philippines-luzon-line", "phl_fs_pohang", "relief",
                   variant="Variant1", held="Relief")
        rows = bp.standalone_escorts(dict(sulu, units=sulu["units"] + [relief]))
        self.assertEqual([(r["type"], r["variant"]) for r in rows], [("pn_ffg-150", "Variant2")])

    def test_the_escorts_hold_the_anchors_stance(self):
        # Ayungin's "fire on nothing": an escort at Free beside an anchor at
        # Hold engaged the cutters. Escorts are the sections past the
        # campaign copy's vessel count.
        checked = 0
        for m, name, ours, browse in self.built():
            if ours is None or not bp.standalone_escorts(m):
                continue
            n = int(ini_sections(ours.read_text(encoding="utf-8"))["Mission"]
                    ["NumberOfTaskforce1Vessels"])
            s = ini_sections(browse.read_text(encoding="utf-8"))
            anchor = next(k for t, k in s.items() if k.get("TaskForceModeAnchor") == "True")
            for i in range(n + 1, int(s["Mission"]["NumberOfTaskforce1Vessels"]) + 1):
                escort = s[f"Taskforce1Vessel{i}"]
                for key in ("WeaponStatus", "RadarsActive"):
                    self.assertEqual(escort[key], anchor[key], f"{name}: {key}")
                checked += 1
        self.assertGreater(checked, 50)

    def test_a_capped_window_caps_the_task_group(self):
        self.assertEqual(bp.standalone_escorts(dict(self.BASE, window=dict(max_units=1))), [])
        self.assertEqual(len(bp.standalone_escorts(dict(self.BASE, window=dict(max_units=2)))), 1)

    def test_no_two_player_ships_of_a_scenario_share_a_hull(self):
        checked = 0
        for m, name, _ours, browse in self.built():
            s = ini_sections(browse.read_text(encoding="utf-8"))
            lang = s.get("Language_en", {})
            seen = collections.Counter()
            for tag, keys in s.items():
                if not re.match(r"Taskforce1(Vessel|Submarine)\d+$", tag):
                    continue
                if lang.get(f"{tag}NameOverride"):
                    seen[("name", lang[f"{tag}NameOverride"])] += 1
                else:
                    seen[(keys.get("Type"), keys.get("VariantReference"))] += 1
            twice = [k for k, n in seen.items() if n > 1]
            self.assertEqual(twice, [], name)
            checked += 1
        self.assertGreater(checked, 80)

    def test_weapons_free_sails_one_ship_with_a_strike_fit_in_the_air(self):
        for m, name, ours, browse in self.built():
            if m.get("key") != "Weapons Free":
                continue
            camp, solo = (ini_sections(p.read_text(encoding="utf-8")) for p in (ours, browse))
            self.assertEqual(solo["Mission"]["NumberOfTaskforce1Vessels"],
                             camp["Mission"]["NumberOfTaskforce1Vessels"])
            strike = [t for t, k in solo.items()
                      if k.get("TaskForceModeAirTaskingRole") == "Attack"]
            self.assertEqual(len(strike), 2)
            # On Free the frigate empties her deck launchers by herself in
            # the first seconds, and "with anti-ship rounds left" is lost
            # before the player can act (play test, 25 Dec 2026).
            for ini in (solo, camp):
                self.assertEqual(ini["Taskforce1Vessel1"]["Type"], "ran_ffh_anzac")
                self.assertEqual(ini["Taskforce1Vessel1"]["WeaponStatus"], "Tight")
            for t in strike:
                self.assertEqual(solo[t]["LoadoutVariant"], "AntiShip", t)
                self.assertEqual(camp[t]["LoadoutVariant"], "AirToAirStealth", t)
            return
        self.fail("Weapons Free not built")

    def test_a_placeholder_flies_a_fit_its_row_offers(self):
        checked = 0
        for spec in bp.campaign_specs():
            bp.set_campaign(spec)
            if not (PACK / "campaigns" / spec["SLUG"] / "campaign.ini").is_file():
                self.skipTest("pack not built")
            camp_ini = (PACK / "campaigns" / spec["SLUG"] / "campaign.ini").read_text(
                encoding="utf-8")
            for sec in ini_sections(camp_ini).values():
                if "MissionFile" not in sec or "TaskForceModeAirTaskingFlight1" not in sec:
                    continue
                rows = {v.split("|")[0]: v.split("|")[4].split("/") for k, v in sec.items()
                        if k.startswith("TaskForceModeAirTaskingFlight")}
                name = sec["MissionFile"].rsplit("/", 1)[1]
                m = next(x for x in spec["MISSIONS"] if bp.mission_name(x) + ".ini" == name)
                # A fit the mission declares is its own choice (TS11's MALD-N).
                declared = {(u["type"], u["loadout"]) for u in m["units"]
                            if u.get("slot") and u.get("loadout")}
                browse = PACK / "missions" / bp.browse_folder(m) / name
                for keys in ini_sections(browse.read_text(encoding="utf-8")).values():
                    role, fit = keys.get("TaskForceModeAirTaskingRole"), keys.get("LoadoutVariant")
                    if not role or not fit or (keys["Type"], fit) in declared:
                        continue
                    self.assertIn(fit, rows[role], f"{name}: {keys['Type']}")
                    checked += 1
        self.assertGreater(checked, 60)

    def test_every_variable_a_mission_reads_it_declares_false(self):
        # SceneCreator.CheckVariableCondition: a variable defined nowhere
        # fails IsTrue and IsFalse alike, so an undeclared read removed the
        # unit in every Scenarios copy and after a skipped optional operation.
        readers = 0
        for m, name, ours, browse in self.built():
            for path in (p for p in (ours, browse) if p):
                text = path.read_text(encoding="utf-8")
                reads = {v.split(",")[0] for line in
                         re.findall(r"(?m)^\w*ByVariable(?:AND|OR)=(.*)$", text)
                         for v in line.split("|")}
                declared = ini_sections(text).get("CampaignVariables", {})
                for var in reads:
                    self.assertEqual(declared.get(var), "False", f"{name}: {var}")
                readers += bool(reads)
        self.assertGreaterEqual(readers, 30)

    def test_the_scenario_copy_says_how_it_plays(self):
        notes = 0
        for m, name, ours, browse in self.built():
            text = browse.read_text(encoding="utf-8")
            page = (browse.parent / f"{name[:-4]}_briefing" / "BriefingText_en.xml").read_text(
                encoding="utf-8")
            desc = ini_sections(text)["Language_en"]["Description"]
            if ours is not None:
                self.assertNotIn("SCENARIO PLAY", ours.read_text(encoding="utf-8"), name)
            planned = m.get("generation") and m.get("anchor") and not m.get("detached")
            if "SCENARIO PLAY: " in desc:
                notes += 1
                self.assertIn('Text="SCENARIO PLAY"', page, name)
                if planned:
                    self.assertIn("no force allocation", desc, name)
            else:
                self.assertFalse(planned, name)
                self.assertNotIn('Text="SCENARIO PLAY"', page, name)
        self.assertGreater(notes, 50)


class OpenAllocation(unittest.TestCase):
    """The Open Allocation twin sells the whole roster at every open window
    and is otherwise its base campaign's spine, line for line. Dormant since
    21 Oct 2026 - no campaign in the pack opts in (spec OPEN_ALLOCATION) -
    and kept for a world-wide campaign, so these call it directly."""

    ROSTER = [dict(unit="ran_ffh_anzac", picks=["Variant3", "Variant8"], points=240),
              dict(unit="usn_p8", picks=["Squadron3"], points=55)]
    FULL = "ran_ffh_anzac,Variant3,Variant8|usn_p8,Squadron3"
    SPINE = "\n".join([
        "[File]", "Base=campaigns/sest-test/campaign.ini", "",
        "[TaskForceModeDifficulty_Standard]", "Name=Standard", "",
        "[Language_en]", "Name=Test Watch (Royal Australian Navy)", "Description=Blurb.", "",
        "[Missions]", "NumberOfMissions=3", "",
        "[Mission1]  #01 First", "MissionFile=campaigns/sest-test/missions/One.ini",
        "TaskForceModeEnableTaskForceBuilder=True",
        "TaskForceModeAllowedRosterUnits=ran_ffh_anzac,Variant3,Variant8",
        "TaskForceModeBuilderSituation_en=Frigates only.", "",
        "[Mission2]  #Stop", "TaskForceModeEnableTaskForceBuilder=False",
        "TaskForceModeBuilderSituation_en=Repairs only.", "",
        "[Mission3]  #02 Second", "MissionFile=campaigns/sest-test/missions/Two.ini",
        "TaskForceModeEnableTaskForceBuilder=True", ""])

    def test_the_twin_sells_everything_and_keeps_the_rest(self):
        twin = bp.open_allocation_ini(self.SPINE, "sest-test", self.ROSTER).split("\n")
        base = self.SPINE.split("\n")
        self.assertEqual(len(twin), len(base))
        changed = {b: w for b, w in zip(base, twin) if b != w}
        self.assertEqual(changed, {
            "Base=campaigns/sest-test/campaign.ini":
                "Base=campaigns/sest-test-open/campaign.ini",
            "Name=Test Watch (Royal Australian Navy)":
                "Name=Test Watch - Open Allocation (Royal Australian Navy)",
            "Description=Blurb.": "Description=" + bp.OPEN_BLURB + "Blurb.",
            "TaskForceModeAllowedRosterUnits=ran_ffh_anzac,Variant3,Variant8":
                "TaskForceModeAllowedRosterUnits=" + self.FULL,
            "TaskForceModeBuilderSituation_en=Frigates only.":
                "TaskForceModeBuilderSituation_en=" + bp.OPEN_NOTE + " Frigates only.",
        })
        # The missions are still the base campaign's; the repair-only stop
        # and the preset keep their text.
        self.assertIn("MissionFile=campaigns/sest-test/missions/One.ini", twin)
        self.assertIn("TaskForceModeBuilderSituation_en=Repairs only.", twin)
        self.assertIn("Name=Standard", twin)

    def test_a_spine_it_cannot_read_stops_the_build(self):
        with self.assertRaises(SystemExit):
            bp.open_allocation_ini(self.SPINE.replace("sest-test/campaign.ini", "x.ini"),
                                   "sest-test", self.ROSTER)

    def test_a_held_unit_is_sold_only_where_the_story_sells_it(self):
        # OPEN_HOLD: the P-8 is not in the first window's story allowlist, so
        # the twin's first window leaves it out and says so. The second open
        # window has no allowlist - the story sells everything there - and
        # the twin sells it too.
        twin = bp.open_allocation_ini(self.SPINE, "sest-test", self.ROSTER,
                                      hold=["usn_p8"]).split("\n")
        self.assertIn("TaskForceModeAllowedRosterUnits=ran_ffh_anzac,Variant3,Variant8", twin)
        self.assertIn("TaskForceModeBuilderSituation_en=" + bp.OPEN_NOTE_HELD
                      + " Frigates only.", twin)
        self.assertIn("Description=" + bp.OPEN_BLURB_HELD + "Blurb.", twin)
        held_too = self.SPINE.replace("Variant3,Variant8\n", "Variant3,Variant8|usn_p8,Squadron3\n")
        twin = bp.open_allocation_ini(held_too, "sest-test", self.ROSTER, hold=["usn_p8"])
        self.assertIn("TaskForceModeAllowedRosterUnits=" + self.FULL, twin)
        self.assertIn(bp.OPEN_NOTE + " Frigates only.", twin)
        with self.assertRaisesRegex(SystemExit, "OPEN_HOLD names civ_ms_c8"):
            bp.open_allocation_ini(self.SPINE, "sest-test", self.ROSTER, hold=["civ_ms_c8"])

    def test_the_twins_rules_page_says_so(self):
        spec = bp.campaign_specs()[0]
        page = bp.campaign_rules(spec, open_allocation=True)
        import xml.dom.minidom
        xml.dom.minidom.parseString(page.encode("utf-8"))
        self.assertIn(f'{bp._xml_text(spec["TITLE"])} - Open Allocation - Task Force Mode',
                      page)
        self.assertIn("every force allocation offers the whole campaign roster", page)
        self.assertNotIn("not available for purchase at the start", page)
        self.assertNotIn("Open Allocation", bp.campaign_rules(spec))


class SameNationDiscount(unittest.TestCase):
    """The discount is the game's own rule; the page says what it covers,
    read from the squadron and hull-variant files the game takes nations from."""

    def test_the_enemy_roster_sorts_units_the_way_the_stock_file_does(self):
        # A 22,000 t LPD is a flagship, a frigate with a variant is persistent,
        # a boat with none is reusable, a submarine is persistent, two fighters
        # of one squadron are a flight of two, a helicopter is a helicopter.
        missions = [dict(key="m", group="core", red_nation="China")]
        placed = {
            "Taskforce2Vessel": [
                ("Taskforce2Vessel1", {"Type": "plan_lpd_type_071", "VariantReference": "Variant1"}, None, False),
                ("Taskforce2Vessel2", {"Type": "plan_type_054a_p5", "VariantReference": "Variant1"}, None, False),
                ("Taskforce2Vessel3", {"Type": "ir_ptg_peykaap_3", "Nation": "Iran"}, None, False)],
            "Taskforce2Submarine": [
                ("Taskforce2Submarine1", {"Type": "plan_ss_type_039c", "VariantReference": "Variant1"}, None, False)],
            "Taskforce2Aircraft": [
                ("Taskforce2Aircraft1", {"Type": "plan_j-15d", "SquadronReference": "Squadron1"}, None, False),
                ("Taskforce2Aircraft2", {"Type": "plan_j-15d", "SquadronReference": "Squadron1"}, None, False)],
            "Taskforce2Helicopter": [
                ("Taskforce2Helicopter1", {"Type": "plan_z-9d", "SquadronReference": "Squadron1"}, None, False)],
            "Taskforce1Vessel": [
                ("Taskforce1Vessel1", {"Type": "ran_ffh_anzac", "VariantReference": "Variant1"}, None, False)],
        }
        placed["Taskforce2Vessel"].append(
            ("Taskforce2Vessel4", {"Type": "civ_ms_encounter", "VariantReference": "Variant1"}, None, False))
        text = bp.enemy_roster_ini(missions, {"m": placed})
        self.assertNotIn("civ_ms_encounter", text, "an unarmed merchant is traffic, not ORBAT")
        self.assertIn("[NationalForces_PLAN]\nShowOnlyClassName=True", text)
        self.assertIn("[SurfaceMajorFlagships_PLAN]\nplan_lpd_type_071=Variant1", text)
        self.assertIn("[SurfacePersistent_PLAN]\nplan_type_054a_p5=Variant1", text)
        # the Peykaap registers Iran; the story flies it under the Meridian flag
        # placed with no variant, so Default (which the Situation window skips)
        self.assertIn("[SurfaceReusable_Meridian Maritime Group]\nir_ptg_peykaap_3=Default", text)
        self.assertIn("[SubmarinesPersistent_PLAN]\nplan_ss_type_039c=Variant1", text)
        self.assertIn("[AircraftReusable_PLAN]\nplan_j-15d=Squadron1,2", text)
        self.assertIn("[HelicoptersReusable_PLAN]\nplan_z-9d=Squadron1,1", text)
        self.assertNotIn("ran_ffh_anzac", text, "the player's own ships are not enemy ORBAT")

    def test_a_hull_the_campaign_places_more_than_once_is_reusable(self):
        # Three Peykaaps under one variant are a class, not one named boat:
        # tracked as persistent, the first sunk read "Destroyed" while the next
        # missions still sailed them (16 Oct 2026 test). A hull and variant
        # placed once stays a tracked, named ship.
        missions = [dict(key="m1", group="core", red_nation="China"),
                    dict(key="m2", group="core", red_nation="China")]
        boat = lambda n: ("Taskforce2Vessel%d" % n, {"Type": "plan_type_056a", "VariantReference": "Variant1"}, None, False)
        once = ("Taskforce2Vessel9", {"Type": "plan_type_054a_p5", "VariantReference": "Variant1"}, None, False)
        text = bp.enemy_roster_ini(missions, {"m1": {"Taskforce2Vessel": [boat(1), boat(2), once]},
                                              "m2": {"Taskforce2Vessel": [boat(1)]}})
        # Filed by the variant placed, never Default: the Situation window
        # skips a Default candidate (16 Dec 2026 PC smoke test).
        self.assertIn("[SurfaceReusable_PLAN]\nplan_type_056a=Variant1", text)
        self.assertIn("[SurfacePersistent_PLAN]\nplan_type_054a_p5=Variant1", text)
        self.assertEqual(text.count("plan_type_056a="), 1)
        self.assertNotIn("=Default", text)

    def test_the_narco_submarine_files_under_a_capitalised_pirates_tab(self):
        # The narco-sub mod registers Nation=pirates; the Situation window shows
        # the roster label raw, and the 16 Oct 2026 test read a "pirates" tab.
        missions = [dict(key="m", group="core", red_nation="China")]
        placed = {"Taskforce2Submarine": [
            ("Taskforce2Submarine1", {"Type": "_narco_narcosub_adv", "VariantReference": "Variant1"}, None, False)]}
        text = bp.enemy_roster_ini(missions, {"m": placed})
        self.assertIn("[SubmarinesPersistent_Pirates]\n_narco_narcosub_adv=Variant1", text)
        self.assertNotIn("_pirates]", text)

    def test_a_rostered_squadron_the_unit_does_not_define_stops_the_build(self):
        # The JH-7A filed as Squadron1 when its table defined none, and its row
        # showed the unknown flag. A squadron no winning file defines is refused.
        missions = [dict(key="m", group="core", red_nation="China")]
        placed = {"Taskforce2Aircraft": [
            ("Taskforce2Aircraft1", {"Type": "plan_j-15d", "SquadronReference": "Squadron99"}, None, False)]}
        with self.assertRaisesRegex(SystemExit, "plan_j-15d is rostered as Squadron99"):
            bp.enemy_roster_ini(missions, {"m": placed})

    def test_the_enemy_roster_is_what_the_missions_place(self):
        # The built pack: every Taskforce2 unit a campaign's missions place is
        # in its roster, and the spine names it. Every folder under
        # campaigns/ is a campaign the pack builds - since 21 Oct 2026 no
        # Open Allocation twin, unless a spec opts in to one.
        root = PACK / "campaigns"
        if not root.is_dir():
            self.skipTest("pack not built")
        # orbat=False leaves a unit out on purpose (Red Line's ALPHA, GOLF and
        # HOTEL), by mission file.
        unlisted, known = {}, set()
        for spec in bp.campaign_specs():
            bp.set_campaign(spec)
            known.add(spec["SLUG"])
            if spec.get("OPEN_ALLOCATION"):
                known.add(bp.open_slug(spec["SLUG"]))
            for m in spec["MISSIONS"]:
                unlisted[bp.mission_name(m) + ".ini"] = {
                    u["type"] for u in m["units"] if u.get("orbat") is False}
        self.assertEqual(sorted(p.name for p in root.iterdir() if p.name not in known), [])
        checked = 0
        for camp in sorted(root.iterdir()):
            missions = camp / "missions"
            roster = camp / "enemy_theater_roster.ini"
            self.assertTrue(roster.exists(), camp.name)
            spine = (camp / "campaign.ini").read_text(encoding="utf-8")
            self.assertIn("[DynamicUnitGeneration]\nTaskforce2RosterFile=enemy_theater_roster.ini", spine, camp.name)
            if not missions.exists():
                # An opted-in twin: its campaign's roster, byte for byte.
                twin_of = root / camp.name.removesuffix(bp.OPEN_SUFFIX)
                self.assertEqual(roster.read_bytes(), (twin_of / "enemy_theater_roster.ini").read_bytes(),
                                 f"{camp.name} must carry its campaign's roster")
                continue
            listed = set(re.findall(r"^([A-Za-z0-9_.()'-]+)=", roster.read_text(encoding="utf-8"), re.M))
            for ini in missions.glob("*.ini"):
                text = ini.read_text(encoding="utf-8")
                for m in re.finditer(r"^\[Taskforce2(Vessel|Submarine|Aircraft|Helicopter)\d+\][^\n]*\n(.*?)(?=^\[)",
                                     text, re.M | re.S):
                    uid = re.search(r"^Type=(\S+)", m.group(2), re.M).group(1)
                    if (m.group(1) == "Vessel" and not bp.armed(uid)) \
                            or uid in unlisted.get(ini.name, ()):
                        continue
                    self.assertIn(uid, listed, f"{ini.name}: {uid} is placed but not in the roster")
                    checked += 1
        self.assertGreater(checked, 100)

    def test_the_beacon_reward_is_a_datum_that_ages_off(self):
        ini = (Path(bp.__file__).resolve().parent / "SEST_Campaign" / "campaigns" /
               "sest-southern-watch" / "missions" / "Southern Watch 02 - Steel Highway.ini")
        text = ini.read_text(encoding="utf-8")
        # One minute, stock Sub Duel's initial contact: fifteen left the boat
        # on the plot with nothing seeming to hold it (play test, 18 Oct 2026).
        self.assertIn("Action_UnitRevealToTaskforce=Taskforce1\nAction_UnitRevealTime=60\n", text)
        self.assertNotIn("Taskforce1|Classify", text)

    def test_steel_highway_boat_spawns_at_random_around_the_report(self):
        # The owner's request of 23 Oct 2026: the boat spawns up to 35 NM
        # from the reported contact, outside the quarter facing the convoy;
        # the one-minute record shows a stand-in at the datum, removed at 61 s.
        ini = (Path(bp.__file__).resolve().parent / "SEST_Campaign" / "campaigns" /
               "sest-southern-watch" / "missions" / "Southern Watch 02 - Steel Highway.ini")
        text = ini.read_text(encoding="utf-8")
        boat = re.search(r"^\[Taskforce2Submarine1\]\n(.*?)(?=^\[)", text, re.M | re.S).group(1)
        self.assertIn("Type=plan_ss_type_039b", boat)
        self.assertIn("RandomSpawnRange=0,35\n", boat)
        self.assertIn("RandomSpawnDirection=-70,200\n", boat)
        self.assertNotIn("RelativePositionInNM=", boat)
        stand_in = re.search(r"^\[Taskforce2Submarine2\]\n(.*?)(?=^\[)", text, re.M | re.S).group(1)
        self.assertIn("WeaponStatus=Hold", stand_in)
        self.assertNotIn("Waypoints=", stand_in)
        centre = re.search(r"^RandomSpawnCenter=(-?[\d.]+),[^,]*,(-?[\d.]+)$", boat, re.M)
        at = re.search(r"^RelativePositionInNM=(-?[\d.]+),[^,]*,(-?[\d.]+)$", stand_in, re.M)
        self.assertLess(math.hypot(float(centre[1]) - float(at[1]), float(centre[2]) - float(at[2])), 1.0)
        self.assertIn("Action_UnitRevealTime=60\nAction_Units=Taskforce2Submarine2\n", text)
        self.assertIn("Condition_Condition1_Time=61\nConditionsCompleted=<Condition1>\n"
                      "Action_DespawnUnits=True\nAction_Units=Taskforce2Submarine2\n", text)

    # Sulu Line is the one campaign whose roster is a coalition on purpose:
    # the Thai detachment, one RAN frigate and the MSC charter are sold at
    # their listed price, and the rules page says so. The two RAN campaigns
    # sell an allied reserve beside their own navy (mission_depth.
    # apply_reserve): eleven classes of five navies in Southern Watch and
    # three in Southern Reach on 20 Oct 2026, the whole allied fleet of
    # eleven navies in both since 21 Oct. Red Line's reserve is its own
    # navy's. New Zealand (10 Nov 2026) sells an aircraft only, the RNZAF
    # P-8A, which the build judges before it reaches the roster
    # (AlliedReserve); no class is registered to Canada (the RCAF CC-330, a
    # tanker, was dropped the same day).
    ALLIED_NAVIES = {"us", "uk", "france", "germany", "italy", "spain", "netherlands",
                     "norway", "denmark", "japan", "south_korea"}
    PARTNER_NATIONS = {"sest-sulu-line": {"thailand", "australia", "us"},
                       "sest-southern-watch": ALLIED_NAVIES,
                       "sest-southern-reach": ALLIED_NAVIES,
                       # Task Group 331 is NATO: Danish, Dutch and Norwegian ships from NW02.
                       "sest-northern-watch": {"denmark", "netherlands", "norway"}}

    def test_every_shipped_roster_is_the_commanders_own(self):
        for spec in bp.campaign_specs():
            nation = re.search(r"^CommanderNations=(.+)$", spec["COMMANDER"], re.M).group(1)
            self.assertEqual(bp.same_nation_discount(spec["COMMANDER"]), 0.2, spec["SLUG"])
            found = {n.lower() for n in bp.roster_nations(spec["ROSTER"]).values()}
            self.assertIn(nation.lower(), found, spec["SLUG"])
            self.assertEqual(found - {nation.lower()},
                             self.PARTNER_NATIONS.get(spec["SLUG"], set()), spec["SLUG"])

    def test_sulu_line_never_rearms_for_free(self):
        spec = next(s for s in bp.campaign_specs() if s["SLUG"] == "sest-sulu-line")
        for m in spec["MISSIONS"][1:]:
            self.assertFalse(m["window"].get("rearm"), m["code"])
        page = bp.campaign_rules(spec)
        self.assertNotIn("for free", page)
        self.assertIn("There is no free rearm in this campaign", page)

    def test_the_us_built_airframes_fly_australian_squadrons(self):
        for uid, pick in (("usn_fa-18f_blk3", "Squadron8"), ("usn_ea-18g", "Squadron6"),
                          ("usn_p8", "Squadron3"), ("usn_mh-60r", "Squadron20")):
            self.assertEqual(bp.pick_nation(uid, pick), "Australia", uid)

    def test_the_page_carries_the_games_binding_and_the_cover(self):
        # A campaign with one commander nation (Red Line's PLAN): the page
        # names that nation's cover.
        spec = dict(next(s for s in bp.campaign_specs() if s["SLUG"] == "sest-red-line"))
        nations = bp.roster_nations(spec["ROSTER"])
        spec["ROSTER"] = [e for e in spec["ROSTER"] if nations[e["unit"]] == "China"]
        page = bp.campaign_rules(spec)
        self.assertIn("{Binding SameNationDiscountPercentText}", page)
        self.assertIn("registered to China by its squadron or hull variant, so the "
                      "discount applies to all of it", page)
        self.assertIn("The commander's nation is fixed.", page)
        self.assertIn("Unrestricted mode", page)
        self.assertNotIn("No national purchase discount", page)

    def test_every_offered_commander_nation_is_named_with_its_classes(self):
        # Southern Watch offers an Australian (default) commander or one of
        # thirteen allied navies' (service_awards.NATIONS; ten fewer until
        # 10 Nov 2026). The game's discount follows the committed nation, so
        # the page gives each its classes (review of 7be336cb, TF-1): one
        # class is singular, and a nation with none says so.
        #
        # The spec's ROSTER holds no reserve aircraft: apply_reserve holds
        # them (RESERVE_AIR) until main() judges them on the built missions
        # and admit_aircraft() puts the ones that fly on the roster. New
        # Zealand's one class is an aircraft, the RNZAF P-8A, so the page
        # built here from the spec has none for it. The built pages, below,
        # carry the P-8A and give New Zealand its one class.
        spec = dict(bp.campaign_specs()[0])
        self.assertIn("rnzaf_p8", [e["unit"] for e in spec["RESERVE_AIR"]])
        self.assertNotIn("rnzaf_p8", [e["unit"] for e in spec["ROSTER"]])
        counts = collections.Counter(bp.roster_nations(spec["ROSTER"]).values())
        page = bp.campaign_rules(spec)
        self.assertEqual(counts["Norway"], 1)
        self.assertEqual(counts["NewZealand"], 0)
        self.assertEqual(counts["Canada"], 0)
        self.assertIn(f"It covers the {counts['Australia']} classes registered to Australia for "
                      f"an Australian commander, the {counts['US']} classes registered to the "
                      f"USA for an American commander, the {counts['UK']} classes registered "
                      f"to the United Kingdom for a British commander, the "
                      f"{counts['Japan']} classes registered to Japan for a Japanese "
                      "commander, ", page)
        self.assertIn(f"the {counts['Italy']} classes registered to Italy for an Italian commander", page)
        # A count of one is a word (review of 10 Nov 2026).
        self.assertIn("the one class registered to Norway for a Norwegian commander and the "
                      f"{counts['Denmark']} classes registered to Denmark for a Danish commander. Every other class costs "
                      "its listed price.", page)
        self.assertIn("no class for a New Zealand commander (none is registered to New Zealand)", page)
        self.assertNotRegex(page, r"\b1 classes|\bthe 1 class\b")
        # Which commanders the campaign's national awards go to, and that the
        # others receive the fictional ribbons and the host's unit award only.
        self.assertIn("Australian, American, British, Japanese, New Zealand, French, Canadian, "
                      "South Korean, Spanish, German and Danish commanders receive their own "
                      "nation's awards; Italian, Dutch and Norwegian commanders receive the "
                      "fictional ribbons and the group's Australian Meritorious Unit Citation "
                      "only.", page)
        self.assertIn("The commander is Australian by default; you can instead appoint an "
                      "American, a British, a Japanese, a New Zealand, a French, a Canadian, a "
                      "South Korean, a Spanish, an Italian, a German, a Dutch, a Norwegian or a "
                      "Danish officer", page)
        self.assertNotIn("The commander's nation is fixed.", page)
        self.assertNotIn("without the same-nation discount", page)
        self.assertNotIn("The discount covers the", page)
        # As built, both Australian-led campaigns sell the P-8A, so New
        # Zealand has its one class; no class is registered to Canada (the
        # RCAF CC-330 was dropped on 10 Nov 2026).
        for slug in ("sest-southern-watch", "sest-southern-reach"):
            built = PACK / "campaigns" / slug / "campaign_rules_en.xml"
            if not built.is_file():
                self.skipTest("pack not built")
            text = built.read_text(encoding="utf-8")
            with self.subTest(campaign=slug):
                self.assertIn("the one class registered to New Zealand for a New Zealand commander, ",
                              text)
                self.assertNotIn("no class for a New Zealand commander", text)
                self.assertIn("no class for a Canadian commander (none is registered to Canada)", text)

    def test_sulu_line_offers_its_partners_commanders(self):
        # Sulu Line's page left the one-nation branch on 10 Nov 2026: a Thai
        # or Australian officer may command the Philippine-led group.
        spec = next(s for s in bp.campaign_specs() if s["SLUG"] == "sest-sulu-line")
        counts = collections.Counter(bp.roster_nations(spec["ROSTER"]).values())
        page = bp.campaign_rules(spec)
        self.assertIn("The commander is Philippine by default; you can instead appoint a Thai "
                      "or an Australian officer in command of the group.", page)
        self.assertIn(f"It covers the {counts['Philippines']} classes registered to the Philippines "
                      f"for a Philippine commander, the {counts['Thailand']} classes registered to "
                      f"Thailand for a Thai commander and the {counts['Australia']} classes "
                      "registered to Australia for an Australian commander. Every other class "
                      "costs its listed price; no commander's discount covers the classes "
                      "registered to the USA (1).", page)
        self.assertNotIn("The commander's nation is fixed.", page)
        # Sulu Line's national awards are Philippine, for a Philippine
        # commander only.
        self.assertIn("Philippine awards go to a Philippine commander only; Thai and Australian "
                      "commanders receive the fictional ribbons and the group's Philippine Republic "
                      "Presidential Unit Citation only.", page)

    def test_no_discount_says_so(self):
        spec = dict(bp.campaign_specs()[0])
        spec["COMMANDER"] = spec["COMMANDER"].replace("SameNationUnitDiscount=0.2",
                                                      "SameNationUnitDiscount=0")
        page = bp.campaign_rules(spec)
        self.assertIn("No national purchase discount applies", page)
        self.assertNotIn("SameNationDiscountPercentText", page)

    def test_a_foreign_unit_is_named_at_its_listed_price(self):
        # One commander nation (Red Line's PLAN) and one foreign class.
        spec = dict(next(s for s in bp.campaign_specs() if s["SLUG"] == "sest-red-line"))
        nations = bp.roster_nations(spec["ROSTER"])
        own = [e for e in spec["ROSTER"] if nations[e["unit"]] == "China"]
        spec["ROSTER"] = own + [dict(unit="ran_ffh_anzac", picks=["Variant3"], points=240)]
        page = bp.campaign_rules(spec)
        self.assertIn(f"The discount covers the {len(own)} classes registered to China. The one "
                      "class registered to other nations - from Australia (1) - costs its "
                      "listed price.", page)

    def _squadrons(self, text):
        """pick_nation() over a squadrons file with this text."""
        tmp = Path(tempfile.mkdtemp()) / "u_squadrons.ini"
        tmp.write_text(text, encoding="utf-8")
        saved = bp.unit_file, bp.winning
        bp.unit_file = lambda uid: ("aircraft", tmp)
        bp.winning = lambda rel: tmp
        try:
            return bp.pick_nation("u", "Squadron1")
        finally:
            bp.unit_file, bp.winning = saved
            shutil.rmtree(tmp.parent, ignore_errors=True)

    def test_an_empty_or_commented_nation_falls_through_to_default(self):
        for body in ("Nation=\nName=No. 1 Sqn\n", "Nation=//todo\nName=x\n",
                     "Name=No. 1 Sqn\n", "Nation= \r\nName=x\r\n"):
            self.assertEqual(self._squadrons(f"[Squadron1]\n{body}[Default]\nNation=US\n"),
                             "US", repr(body))
        self.assertEqual(self._squadrons("[Squadron1]  ; RAAF\nNation=Australia  // 77 Sqn\n"
                                         "[Default]\nNation=US\n"), "Australia")
        self.assertIsNone(self._squadrons("[Squadron1]\nNation=\n[Default]\nName=x\n"))

    def test_picks_that_disagree_stop_the_build(self):
        saved = bp.pick_nation
        bp.pick_nation = lambda uid, pick: "Australia" if pick == "Squadron3" else "US"
        try:
            with self.assertRaises(SystemExit) as caught:
                bp.roster_nations([dict(unit="usn_p8", picks=["Squadron3", "Squadron1"],
                                        points=55)])
            self.assertIn("usn_p8", str(caught.exception))
        finally:
            bp.pick_nation = saved

    def test_a_unit_file_nation_that_disagrees_stops_the_build(self):
        saved = bp.unit_value
        bp.unit_value = lambda uid, key, depth=0: "US" if key == "Nation" else saved(uid, key)
        try:
            with self.assertRaises(SystemExit) as caught:
                bp.roster_nations([dict(unit="usn_p8", picks=["Squadron3"], points=55)])
            self.assertIn("Nation=US", str(caught.exception))
        finally:
            bp.unit_value = saved

    def test_a_discount_that_is_not_a_fraction_stops_the_build(self):
        self.assertEqual(bp.same_nation_discount("[CommanderSettings]\n"), 0.0)
        self.assertEqual(bp.same_nation_discount("SameNationUnitDiscount= 0.20\n"), 0.2)
        for bad in ("20", ".", "", "-0.1", "1"):
            with self.assertRaises(SystemExit):
                bp.same_nation_discount(f"SameNationUnitDiscount={bad}\n")

    def test_a_pick_with_no_declared_nation_stops_the_build(self):
        saved = bp.pick_nation
        bp.pick_nation = lambda uid, pick: None if uid == "usn_p8" else "Australia"
        try:
            with self.assertRaises(SystemExit) as caught:
                bp.roster_nations(bp.campaign_specs()[0]["ROSTER"])
            self.assertIn("usn_p8", str(caught.exception))
        finally:
            bp.pick_nation = saved


class AlliedFleet(unittest.TestCase):
    """The allied fleet beside the campaign's roster: ships always, aircraft
    only where a row launches and recovers them (usable_allied). The Open
    Allocation twins sold it so until 21 Oct 2026; since, the allied reserve
    sells it in the standard campaigns from a window each names, and no
    campaign in the pack opts in to a twin."""

    @staticmethod
    def _missions():
        spec = bp.campaign_specs()[0]
        bp.set_campaign(spec)
        return spec, spec["MISSIONS"]

    def test_ships_are_kept_and_an_aircraft_no_row_takes_is_dropped(self):
        spec, missions = self._missions()
        saved = bp.airframe_rows
        bp.airframe_rows = lambda uid, m, placed: []
        try:
            kept, dropped = bp.usable_allied(
                [dict(unit="ran_ddg_hobart", picks=["Variant1"], points=480),
                 dict(unit="usn_p8", picks=["Squadron3"], points=55)],
                missions, {m["key"]: {} for m in missions})
        finally:
            bp.airframe_rows = saved
        self.assertEqual([e["unit"] for e in kept], ["ran_ddg_hobart"])
        self.assertEqual(dropped[0][0]["unit"], "usn_p8")
        self.assertIn("no air-tasking row", dropped[0][1])

    def test_an_aircraft_is_kept_only_where_every_row_recovers_it(self):
        spec, missions = self._missions()
        saved = bp.airframe_rows
        entry = [dict(unit="usn_p8", picks=["Squadron3"], points=55)]
        places = {m["key"]: {} for m in missions}
        try:
            bp.airframe_rows = lambda uid, m, placed: [("Patrol", 400.0, True, 1)]
            kept, _dropped = bp.usable_allied(entry, missions, places)
            self.assertEqual(len(kept), 1)
            bp.airframe_rows = lambda uid, m, placed: [("Patrol", 400.0, m is not missions[0], 1)]
            kept, dropped = bp.usable_allied(entry, missions, places)
            self.assertEqual(kept, [])
            self.assertIn("no field or deck in reach", dropped[0][1])
            # A row with no cockpit is never written, so it takes nothing.
            bp.airframe_rows = lambda uid, m, placed: [("Patrol", 400.0, True, 0)]
            kept, dropped = bp.usable_allied(entry, missions, places)
            self.assertEqual(kept, [])
        finally:
            bp.airframe_rows = saved

    def test_the_reserve_is_sold_from_the_roster_not_the_allied_fleet(self):
        # mission_depth.apply_reserve moves each reserve class from the
        # allied fleet to the roster - a ship at once, an aircraft once the
        # build has judged it (RESERVE_AIR) - so a twin, for a campaign that
        # opts in to one, sells it once; a second campaign_specs() call adds
        # nothing twice.
        for _ in range(2):
            for spec in bp.campaign_specs():
                units = [e["unit"] for e in spec["ROSTER"]]
                self.assertEqual(len(units), len(set(units)), spec["SLUG"])
                held = {e["unit"] for e in spec.get("RESERVE_AIR", [])}
                left = {e["unit"] for e, _why in spec.get("RESERVE_LEFT_OUT", [])}
                for uid in spec.get("RESERVE_OPENS", {}):
                    self.assertEqual([uid in units, uid in held, uid in left].count(True), 1,
                                     (spec["SLUG"], uid))
                    self.assertNotIn(uid, {e["unit"] for e in spec["ALLIED_FLEET"]})
                    # A ship is never held; an aircraft is on no roster until
                    # main() has judged it on the built missions.
                    if bp.unit_type(uid) == "Vessel":
                        self.assertNotIn(uid, held, uid)
                    else:
                        self.assertIn(bp.unit_type(uid), ("Aircraft", "Helicopter", "VTOL"), uid)
                        self.assertNotIn(uid, units, uid)

    def test_every_allied_entry_resolves_and_is_one_nation(self):
        import allied_fleet
        for nation, fleet in allied_fleet.FOR_NATION.items():
            units = [e["unit"] for e in fleet]
            self.assertEqual(len(units), len(set(units)), nation)
            bp.roster_nations(fleet)                    # one declared nation each
            self.assertTrue(all(isinstance(e["points"], int) and e["points"] > 0
                                for e in fleet))

    def test_every_allied_pick_is_still_offered(self):
        # Only roster_ini() checks a pick against the winning variants or
        # squadrons file, and until 21 Oct 2026 only the twins' build ran it
        # on the allied entries the reserve does not sell. Dormant since,
        # the lists are kept for a world-wide campaign, so a mod update that
        # drops a variant fails here rather than on the day one opts in.
        import allied_fleet
        bp.set_campaign(bp.campaign_specs()[0])
        for nation, fleet in allied_fleet.FOR_NATION.items():
            text, _credits = bp.roster_ini(list(fleet))
            for e in fleet:
                self.assertIn(f"\n{e['unit']}=", text, nation)

    def test_no_roster_sells_a_submarine(self):
        # In-game check, 13 Oct: a bought boat never showed in the formation
        # editor and a dismissed one still sailed. The roster and the rules
        # page both refuse one, and the allied fleet carries none.
        import allied_fleet
        for fleet in allied_fleet.FOR_NATION.values():
            self.assertEqual([e["unit"] for e in fleet
                              if bp.unit_type(e["unit"]) == "Submarine"], [])
        boat = dict(unit="plan_ss_type_039c", picks=["Variant1"], points=200)
        bp.set_campaign(bp.campaign_specs()[0])
        with self.assertRaisesRegex(SystemExit, "plan_ss_type_039c is a submarine"):
            bp.roster_ini([boat])
        spec = dict(bp.campaign_specs()[0])
        spec["ROSTER"] = spec["ROSTER"] + [boat]
        with self.assertRaisesRegex(SystemExit, "sells submarines"):
            bp.campaign_rules(spec, open_allocation=True, allied=1)
        page = bp.campaign_rules(bp.campaign_specs()[0], open_allocation=True, allied=1)
        self.assertIn("Submarines cannot be bought in this campaign", page)
        self.assertIn("the allied fleet included", page)


class DeploymentZones(unittest.TestCase):
    """deployment_zones: the blue boxes the player may place units in before
    a mission (user report, 13 Oct: "i cant move my task force around at
    all"; decision of 14 Oct: every playable unit gets one). The first holds
    the hulls, opens away from the enemy and the mission's goals, never
    toward them; every other unit of the player's - a boat on her own, an
    aircraft on station, a battery ashore - is in a box of its own cluster's
    types, and a base gets none. Open Southern Ocean, so no edge meets land
    unless a test says otherwise."""

    CENTRE = (-50.0, 150.0)

    def placement(self, blue, red=()):
        """blue entries are (uid, x, z) hulls - a boat where the uid has
        "_ss" - or (uid, x, z, family) for any Taskforce1 family."""
        placed = collections.defaultdict(list)
        for entry in blue:
            uid, x, z = entry[:3]
            family = (entry[3] if len(entry) > 3
                      else "Submarine" if "_ss" in uid else "Vessel")
            family = "Taskforce1" + family
            n = len(placed[family]) + 1
            placed[family].append((f"{family}{n}", _keys(uid, x, z), None, False))
        for i, (uid, x, z) in enumerate(red, 1):
            placed["Taskforce2Vessel"].append((f"Taskforce2Vessel{i}", _keys(uid, x, z), None, False))
        return dict(placed)

    def mission(self, **over):
        m = dict(key="Test Zones", centre=self.CENTRE, victory=dict(kind="survive"),
                 resolve={}, _anchor_section="Taskforce1Vessel1")
        m.update(over)
        return m

    def zones(self, blue, red=(), **mission):
        return bp.deployment_zones(self.mission(**mission), self.placement(blue, red),
                                   {"goal": ["Taskforce2Vessel1"]})

    def box(self, z):
        """(west, east, south, north) edges in the mission's NM frame."""
        cx = (z["at"][1] - self.CENTRE[1]) * 60
        cz = (z["at"][0] - self.CENTRE[0]) * 60
        return (round(cx - z["width"] / 2, 1), round(cx + z["width"] / 2, 1),
                round(cz - z["height"] / 2, 1), round(cz + z["height"] / 2, 1))

    def holds(self, z, x, zz):
        west, east, south, north = self.box(z)
        return west <= x <= east and south <= zz <= north

    def test_the_box_opens_away_from_the_enemy_and_not_toward_it(self):
        (z,) = self.zones([("plan_type_054a_p5", 0, 0)],
                          red=[("plan_type_054a_p5", 0, 60)])
        self.assertEqual(z["types"], bp.DEPLOY_ALL)
        west, east, south, north = self.box(z)
        self.assertEqual(north, bp.DEPLOY_PAD_NM)            # the pad, no more
        self.assertEqual(south, -bp.DEPLOY_PAD_NM - bp.DEPLOY_OPEN_NM)
        self.assertEqual((west, east), (-28.0, 28.0))         # abeam is free

    def test_a_goal_holds_the_box_back_too(self):
        (z,) = self.zones([("plan_type_054a_p5", 0, 0)],
                          red=[("plan_type_054a_p5", 0, 60)],
                          lift=[dict(at=(self.CENTRE[0] - 40 / 60.0, self.CENTRE[1]))])
        _w, _e, south, north = self.box(z)
        self.assertEqual((south, north), (-3.0, 3.0))

    def test_every_hull_in_the_group_is_inside(self):
        (z,) = self.zones([("plan_type_054a_p5", 0, 0), ("plan_type_054a_p5", 10, -12)])
        west, east, south, north = self.box(z)
        self.assertTrue(west <= -3 and east >= 13 and south <= -15 and north >= 3)

    def test_a_boat_on_her_own_gets_a_submarine_box(self):
        main, boat = self.zones([("plan_type_054a_p5", 0, 0), ("plan_ss_type_039c", 80, 0)])
        self.assertEqual(main["types"], bp.DEPLOY_ALL)
        self.assertEqual((boat["types"], boat["label"]), ("Submarine", "Submarine Patrol Box"))
        self.assertEqual(boat["tags"], ["Taskforce1Submarine1"])

    def test_no_unit_no_zone(self):
        self.assertEqual(self.zones([]), [])

    def test_the_mission_file_carries_the_zone_and_its_label(self):
        # the Liaoning, which the arrival circle counts, starts 1.4 NM off
        # it: her box ends at her, apart from the frigate's (14 October)
        _name, text = bp.render(small_mission(), *small_placement())
        self.assertIn("Zone1Label_en=Deployment Zone\nZone2Label_en=Detachment Zone", text)
        self.assertIn("[Zones]\nNumberOfZones=2\nZone1=Zone1\nZone2=Zone2\n[Zone1]\nType=Deployment", text)
        self.assertIn("Side=Blue", text)

    # --- every playable unit (14 October) ---------------------------------

    def test_an_airborne_aircraft_away_from_the_force_gets_an_air_station(self):
        main, air = self.zones([("plan_type_054a_p5", 0, 0), ("plan_y-9fq", 0, 60, "Aircraft")],
                               red=[("plan_type_054a_p5", 0, 120)])
        self.assertEqual(main["label"], "Deployment Zone")
        self.assertEqual((air["types"], air["label"], air["tags"]),
                         ("Aircraft", "Air Station", ["Taskforce1Aircraft1"]))
        self.assertTrue(self.holds(air, 0, 60))
        west, east, south, north = self.box(air)
        # the same rules as the first box: the pad towards the enemy, open behind
        self.assertEqual(north, 60 + bp.DEPLOY_PAD_NM)
        self.assertEqual(south, 60 - bp.DEPLOY_PAD_NM - bp.DEPLOY_OPEN_NM)

    def test_an_aircraft_the_first_box_already_holds_gets_no_second(self):
        zones = self.zones([("plan_type_054a_p5", 0, 0), ("plan_z-9c", 1, -1, "Helicopter")])
        self.assertEqual([z["label"] for z in zones], ["Deployment Zone"])
        self.assertTrue(self.holds(zones[0], 1, -1))

    def test_a_flight_and_its_helicopter_share_one_air_station(self):
        zones = self.zones([("plan_type_054a_p5", 0, 0), ("plan_j-15", 60, 0, "Aircraft"),
                            ("plan_j-15", 63, 0, "Aircraft"), ("plan_z-9c", 70, 10, "Helicopter")])
        self.assertEqual(len(zones), 2)
        self.assertEqual((zones[1]["types"], zones[1]["label"]), ("Helicopter,Aircraft", "Air Station"))
        self.assertEqual(zones[1]["tags"],
                         ["Taskforce1Aircraft1", "Taskforce1Aircraft2", "Taskforce1Helicopter1"])

    def test_a_mission_of_aircraft_alone_has_air_stations_and_no_deployment_zone(self):
        zones = self.zones([("raaf_mq-4c_triton", 18, 36, "Aircraft"), ("usn_p8", -24, 24, "Aircraft")],
                           _anchor_section=None)
        self.assertEqual([z["label"] for z in zones], ["Air Station 1", "Air Station 2"])
        self.assertEqual([z["types"] for z in zones], ["Aircraft", "Aircraft"])

    def test_a_mobile_land_unit_is_boxed_and_a_base_is_not(self):
        # pla_hy-2_launcher is LandUnitSubType=MissileSite; airfield_small_1 an Airbase
        zones = self.zones([("plan_type_054a_p5", 0, 0), ("pla_hy-2_launcher", 0, 60, "LandUnit"),
                            ("airfield_small_1", 0, -60, "LandUnit")])
        self.assertEqual([(z["types"], z["label"]) for z in zones],
                         [(bp.DEPLOY_ALL, "Deployment Zone"), ("Land", "Detachment Zone")])
        self.assertEqual(zones[1]["tags"], ["Taskforce1LandUnit1"])
        self.assertFalse(any("Taskforce1LandUnit2" in z["tags"] for z in zones))
        self.assertIsNone(bp.deploy_type("Taskforce1LandUnit2", {"Type": "airfield_small_1"}))
        self.assertIsNone(bp.deploy_type("Taskforce1LandUnit3", {"Type": "FOB"}))
        self.assertEqual(bp.deploy_type("Taskforce1LandUnit4", {"Type": "china_hq15_launcher"}), "Land")

    def test_a_sest_base_resolves_without_the_consolidated_pack(self):
        # airbase_raaf_darwin ships only in SEST_RAAF_Bases, and the consolidated
        # pack is written after this builder: read through it, a --from-scratch
        # build found no file, took Darwin for a movable land unit and boxed it.
        f = bp.fix_land_positions.winning_file("land_units/airbase_raaf_darwin.ini")
        self.assertEqual(f.parts[-3], "SEST_RAAF_Bases")
        self.assertIsNone(bp.deploy_type("Taskforce1LandUnit1", {"Type": "airbase_raaf_darwin"}))

    def test_a_far_boat_and_her_tender_share_a_detachment_box(self):
        # Red Line 06's shape: the escort here, the tender and the boat 80 NM off
        main, far = self.zones([("plan_type_054a_p5", 0, 0), ("civ_ms_kommunist", -80, 0),
                                ("plan_ss_type_039c", -75, 4)])
        self.assertEqual((far["types"], far["label"]), ("Vessel,Submarine", "Detachment Zone"))
        self.assertEqual(far["tags"], ["Taskforce1Submarine1", "Taskforce1Vessel2"])
        self.assertTrue(self.holds(far, -80, 0) and self.holds(far, -75, 4))

    def test_duplicate_labels_are_numbered_as_stock_numbers_its_patrol_boxes(self):
        zones = self.zones([("plan_type_054a_p5", 0, 0), ("plan_ss_type_039c", 80, 0),
                            ("plan_ss_type_039c", -80, 0)])
        self.assertEqual([z["label"] for z in zones],
                         ["Deployment Zone", "Submarine Patrol Box 1", "Submarine Patrol Box 2"])

    # --- no box into an objective (14 October) ----------------------------

    HULL = {"hull": ["Taskforce1Vessel1"]}        # the circle counts the player's own hull

    def arrive(self, x, z, radius):
        return dict(kind="arrive", units=["hull"], min_units=1, radius=radius,
                    at=(self.CENTRE[0] + z / 60.0, self.CENTRE[1] + x / 60.0))

    def hull_zones(self, blue, **mission):
        return bp.deployment_zones(self.mission(**mission), self.placement(blue), self.HULL)

    def test_a_box_never_opens_towards_the_arrival_circle(self):
        # the circle's edge 18 NM north of the hull: the pad alone that way
        # (a goal is never approached), the other sides open as before
        (main,) = self.hull_zones([("plan_type_054a_p5", 0, 0)], victory=self.arrive(0, 30, 12))
        west, east, south, north = self.box(main)
        self.assertEqual(north, bp.DEPLOY_PAD_NM)
        self.assertEqual(south, -bp.DEPLOY_PAD_NM - bp.DEPLOY_OPEN_NM)
        self.assertEqual(east, bp.DEPLOY_PAD_NM + bp.DEPLOY_OPEN_NM)

    def test_a_box_that_would_reach_within_the_clearance_loses_its_pad_that_way(self):
        # the edge 5.5 NM north of the hull: 3 NM of pad would leave 2.5
        (main,) = self.hull_zones([("plan_type_054a_p5", 0, 0)], victory=self.arrive(0, 17.5, 12))
        west, east, south, north = self.box(main)
        self.assertEqual(north, bp.DEPLOY_NEAR_PAD_NM)
        self.assertEqual(south, -bp.DEPLOY_PAD_NM - bp.DEPLOY_OPEN_NM)

    def test_a_force_starting_near_the_circle_keeps_its_start_and_no_pad_towards_it(self):
        # the edge 2 NM off the hull: no pad north, the other sides open as before
        (main,) = self.hull_zones([("plan_type_054a_p5", 0, 0)], victory=self.arrive(0, 14, 12))
        west, east, south, north = self.box(main)
        self.assertEqual(north, bp.DEPLOY_NEAR_PAD_NM)
        self.assertEqual((west, east), (-bp.DEPLOY_PAD_NM - bp.DEPLOY_OPEN_NM,
                                        bp.DEPLOY_PAD_NM + bp.DEPLOY_OPEN_NM))

    def test_a_force_starting_inside_a_service_circle_is_left_alone(self):
        stage = dict(kind="area", units="hull", radius=5, after_minutes=30, at=self.CENTRE)
        (main,) = self.hull_zones([("plan_type_054a_p5", 0, 0)],
                                  victory=dict(kind="survive", after=stage))
        west, east, south, north = self.box(main)
        self.assertEqual(north, bp.DEPLOY_PAD_NM + bp.DEPLOY_OPEN_NM)

    def test_an_escort_waiting_inside_the_convoys_circle_has_no_box(self):
        # the freighter must reach the circle 26 NM east; the frigate waits
        # inside it. A box round the frigate would let the freighter in.
        mission = self.mission(victory=dict(kind="arrive", units=["convoy"], min_units=1, radius=12,
                                            at=(self.CENTRE[0], self.CENTRE[1] + 26 / 60.0)))
        placed = self.placement([("civ_ms_freighter_a", 0, 0), ("plan_type_054a_p5", 20, 0)])
        zones = bp.deployment_zones(mission, placed, {"convoy": ["Taskforce1Vessel1"]})
        self.assertEqual([z["tags"] for z in zones], [["Taskforce1Vessel1"]])
        self.assertEqual(list(mission["_parked"]), ["Taskforce1Vessel2"])
        self.assertIn("6.0 NM inside the 12 NM circle", mission["_parked"]["Taskforce1Vessel2"])
        self.assertEqual(self.box(zones[0])[1], bp.DEPLOY_PAD_NM)          # east: no nearer
        bp.check_deployment_cover(mission, placed, zones)                   # the parked one is excused

    def test_a_circle_for_helicopters_is_kept_out_of_the_ships_box(self):
        # the helicopter must reach a circle 10 NM north of the ships, whose
        # box reaches to 7 NM of it: the box no longer admits helicopters
        mission = self.mission(victory=dict(kind="arrive", units=["heli"], min_units=1, radius=5,
                                            at=(self.CENTRE[0] + 10 / 60.0, self.CENTRE[1])))
        placed = self.placement([("plan_type_054a_p5", 0, 0), ("plan_z-9c", 60, 0, "Helicopter")])
        main, air = bp.deployment_zones(mission, placed, {"heli": ["Taskforce1Helicopter1"]})
        self.assertEqual(main["types"], "Vessel,Submarine,Aircraft,Land")
        self.assertEqual((air["types"], air["tags"]), ("Helicopter", ["Taskforce1Helicopter1"]))
        self.assertEqual(mission["_parked"], {})

    def test_a_helicopter_nearer_the_circle_than_its_ships_gets_its_own_box(self):
        # Borrowed Shield's shape: the circle counts the two ships; their
        # helicopter rides 8 NM east, inside the clearance. The ships' box
        # is pulled to the ships, and the helicopter is boxed on its own.
        # The force's own ship (the anchor) is 60 NM east, so the Korean
        # group is a detachment: ships and helicopter chained into one box.
        mission = self.mission(victory=dict(kind="arrive", units=["ships"], min_units=2, radius=12,
                                            at=(self.CENTRE[0], self.CENTRE[1] + 24 / 60.0)))
        placed = self.placement([("ran_ffh_anzac", 60, 0), ("plan_type_054a_p5", 0, 0),
                                 ("plan_type_054a_p5", 0, -1), ("plan_z-9c", 8, 2, "Helicopter")])
        zones = bp.deployment_zones(mission, placed, {"ships": ["Taskforce1Vessel2", "Taskforce1Vessel3"]})
        self.assertEqual([z["label"] for z in zones], ["Deployment Zone", "Detachment Zone", "Air Station"])
        self.assertEqual(zones[1]["tags"], ["Taskforce1Vessel2", "Taskforce1Vessel3"])
        self.assertEqual(self.box(zones[1])[1], bp.DEPLOY_NEAR_PAD_NM)        # east: the ships, no nearer
        self.assertEqual(zones[2]["tags"], ["Taskforce1Helicopter1"])
        self.assertTrue(self.holds(zones[2], 8, 2))
        bp.check_deployment_cover(mission, placed, zones)

    def test_escorts_waiting_near_the_convoys_circle_have_no_box(self):
        # Western Passage's shape: two escorts 1 and 2 NM outside the circle
        # the convoy must reach, the convoy 18 NM beyond it. The game lets a
        # ship be placed in any box that admits ships, so a box round the
        # escorts would let the convoy start 1 NM off its objective: the
        # escorts keep their starts and no box, the convoy's keeps 5 NM.
        mission = self.mission(victory=dict(kind="arrive", units=["convoy"], min_units=2, radius=12,
                                            at=self.CENTRE))
        placed = self.placement([("ran_ffh_anzac", 0, 13), ("ran_ffh_anzac", 0, 14),
                                 ("civ_ms_freighter_a", 0, 30), ("civ_ms_freighter_a", 1, 31)])
        members = {"convoy": ["Taskforce1Vessel3", "Taskforce1Vessel4"]}
        zones = bp.deployment_zones(mission, placed, members)
        self.assertEqual(list(mission["_parked"]), ["Taskforce1Vessel1", "Taskforce1Vessel2"])
        self.assertIn("1.0 NM off the edge of the 12 NM circle", mission["_parked"]["Taskforce1Vessel1"])
        self.assertIn("let them be placed there", mission["_parked"]["Taskforce1Vessel2"])
        self.assertEqual([(z["label"], z["tags"]) for z in zones],
                         [("Deployment Zone", ["Taskforce1Vessel3", "Taskforce1Vessel4"])])
        self.assertGreaterEqual(self.box(zones[0])[2], 12 + bp.DEPLOY_CLEAR_NM)  # the convoy's south edge
        text = ("[Trigger1]\nName=Objective met\nCondition_Condition1_Type=UnitsInTheArea\n"
                "Condition_Condition1_PositionNM=0.00,0,0.00\nCondition_Condition1_AreaRadiusNM=12\n"
                "Condition_Condition1_Units=Taskforce1Vessel3,Taskforce1Vessel4\n")
        bp.check_zone_areas(mission, placed, zones, text)
        bp.check_deployment_cover(mission, placed, zones)

    def test_a_counted_unit_near_the_circle_sets_how_near_boxes_of_its_kind_may_come(self):
        # the designer's start, no nearer: the freighter the circle counts
        # starts 2 NM off it, so her box ends at her less the near pad, and
        # the gate allows every ship box her distance less 1 NM (the pad and
        # a corner) - the other freighter's, 20 NM back, no nearer either
        mission = self.mission(victory=dict(kind="arrive", units=["convoy"], min_units=2, radius=12,
                                            at=self.CENTRE), _anchor_section="Taskforce1Vessel1")
        placed = self.placement([("civ_ms_freighter_a", 0, 14), ("civ_ms_freighter_a", 30, 34)])
        members = {"convoy": ["Taskforce1Vessel1", "Taskforce1Vessel2"]}
        zones = bp.deployment_zones(mission, placed, members)
        self.assertEqual(mission["_parked"], {})
        self.assertEqual([z["tags"] for z in zones], [["Taskforce1Vessel1"], ["Taskforce1Vessel2"]])
        self.assertEqual(self.box(zones[0])[2], 14 - bp.DEPLOY_NEAR_PAD_NM)
        text = ("[Trigger1]\nName=Objective met\nCondition_Condition1_Type=UnitsInTheArea\n"
                "Condition_Condition1_PositionNM=0.00,0,0.00\nCondition_Condition1_AreaRadiusNM=12\n"
                "Condition_Condition1_Units=Taskforce1Vessel1,Taskforce1Vessel2\n")
        bp.check_zone_areas(mission, placed, zones, text)
        zones[1]["at"] = (self.CENTRE[0] + 14.0 / 60.0, self.CENTRE[1])   # the far box moved to 2 NM off too
        zones[1]["width"] = zones[1]["height"] = 1.0
        bp.check_zone_areas(mission, placed, zones, text)                 # the counted start: allowed
        zones[1]["at"] = (self.CENTRE[0] + 12.5 / 60.0, self.CENTRE[1])   # to the circle's edge: not
        with self.assertRaisesRegex(SystemExit, "must keep 1.0"):
            bp.check_zone_areas(mission, placed, zones, text)

    def test_an_escort_at_the_circles_edge_is_parked_and_the_straggler_boxed_on_her_own(self):
        # Broken Wake's shape: the straggler, which the circle counts, 4 NM
        # off it; her escort, uncounted, 0.2 NM off its edge. The escort can
        # have no box that stays out of the circle; the straggler's box ends
        # at her.
        mission = self.mission(victory=dict(kind="arrive", units=["straggler"], min_units=1, radius=10,
                                            at=self.CENTRE))
        placed = self.placement([("ran_ffh_anzac", 0, 10.2), ("ran_ffh_anzac", -6, 14)])
        zones = bp.deployment_zones(mission, placed, {"straggler": ["Taskforce1Vessel2"]})
        self.assertEqual(list(mission["_parked"]), ["Taskforce1Vessel1"])
        self.assertIn("0.2 NM off the edge of the 10 NM circle", mission["_parked"]["Taskforce1Vessel1"])
        self.assertEqual([z["tags"] for z in zones], [["Taskforce1Vessel2"]])
        self.assertGreaterEqual(self.box(zones[0])[2], 14 - bp.DEPLOY_NEAR_PAD_NM)
        bp.check_deployment_cover(mission, placed, zones)

    def test_the_gate_refuses_a_box_that_reaches_into_an_arrival_circle(self):
        mission = self.mission(victory=self.arrive(0, 30, 12))
        placed = self.placement([("plan_type_054a_p5", 0, 0)])
        zones = bp.deployment_zones(mission, placed, self.HULL)
        text = ("[Trigger1]\nName=Objective met\nCondition_Condition1_Type=UnitsInTheArea\n"
                "Condition_Condition1_PositionNM=0.00,0,30.00\nCondition_Condition1_AreaRadiusNM=12\n"
                "Condition_Condition1_Units=Taskforce1Vessel1\n")
        bp.check_zone_areas(mission, placed, zones, text)          # north edge at 13: clear
        zones[0]["height"] += 20                                   # north edge to 33: 15 NM inside
        zones[0]["at"] = (zones[0]["at"][0] + 10 / 60.0, zones[0]["at"][1])
        with self.assertRaises(SystemExit) as cm:
            bp.check_zone_areas(mission, placed, zones, text)
        self.assertIn("placed into an objective", str(cm.exception))
        self.assertIn("Zone1 (Deployment Zone)", str(cm.exception))

    def test_the_gate_reads_condition_numbers_of_ten_and_above(self):
        # The same circle as the tenth condition of a trigger: '(\d)' read
        # only Condition1-9 and would let this box through.
        mission = self.mission(victory=self.arrive(0, 30, 12))
        placed = self.placement([("plan_type_054a_p5", 0, 0)])
        zones = bp.deployment_zones(mission, placed, self.HULL)
        text = ("[Trigger1]\nName=Objective met\nCondition_Condition1_Type=Time\n"
                "Condition_Condition1_Time=60\nCondition_Condition10_Type=UnitsInTheArea\n"
                "Condition_Condition10_PositionNM=0.00,0,30.00\nCondition_Condition10_AreaRadiusNM=12\n"
                "Condition_Condition10_Units=Taskforce1Vessel1\n")
        bp.check_zone_areas(mission, placed, zones, text)
        zones[0]["height"] += 20
        zones[0]["at"] = (zones[0]["at"][0] + 10 / 60.0, zones[0]["at"][1])
        with self.assertRaisesRegex(SystemExit, "placed into an objective"):
            bp.check_zone_areas(mission, placed, zones, text)

    # --- generated missions: the stock pattern (15 October) ---------------

    def generated(self):
        """The anchor, an escort 0.6 NM off her, a freighter of the convoy
        4 NM off, a slot-tagged P-8 and a supplied Triton 40 NM away."""
        placed = self.placement([("ran_ffh_anzac", 0, 0), ("ran_ffh_anzac", 0.6, 0),
                                 ("civ_ms_freighter_a", 0, 4)])
        placed["Taskforce1Aircraft"] = [
            ("Taskforce1Aircraft1", _keys("usn_p8", 40, 0, TaskForceModeAirTaskingSlot="1"), None, False),
            ("Taskforce1Aircraft2", _keys("raaf_mq-4c_triton", 40, 6), None, False)]
        return self.mission(generation="Generated"), placed

    def test_a_generated_mission_boxes_the_anchor_and_the_slots_only(self):
        mission, placed = self.generated()
        zones = bp.deployment_zones(mission, placed, {})
        self.assertEqual([(z["label"], z["tags"]) for z in zones],
                         [("Deployment Zone", ["Taskforce1Vessel1"]),
                          ("Air Station", ["Taskforce1Aircraft1"])])
        for x, z in ((0.6, 0), (0, 4), (40, 6)):          # escort, freighter, Triton
            self.assertFalse(any(self.holds(zone, x, z) for zone in zones), (x, z))
        west, east, south, north = self.box(zones[0])
        self.assertLessEqual(east, 0.6 - bp.DEPLOY_KEEP_OUT_NM + 0.05)   # the escort cut out
        bp.check_deployment_cover(mission, placed, zones)

    def test_the_gate_refuses_a_generated_box_holding_a_supplied_unit(self):
        mission, placed = self.generated()
        zones = bp.deployment_zones(mission, placed, {})
        zones[0]["width"] += 20                              # now reaches the escort
        with self.assertRaisesRegex(SystemExit, "Taskforce1Vessel2 in Zone1"):
            bp.check_deployment_cover(mission, placed, zones)

    def test_a_panel_mission_flags_every_unit_it_supplies_as_stock_09_does(self):
        mission, placed = self.generated()
        placed["Taskforce1Vessel"][0][1]["TaskForceModeAnchor"] = "True"
        placed["Taskforce1Helicopter"] = [
            ("Taskforce1Helicopter1", _keys("usn_mh-60r", 0, 1), None, False)]
        placed["Taskforce1Submarine"] = [
            ("Taskforce1Submarine1", _keys("ran_ss_collins", 0, 8), None, False)]
        self.assertTrue(bp.deployment_panel(mission, placed))
        self.assertEqual(bp.mark_supplied(mission, placed),
                         ["Taskforce1Vessel2", "Taskforce1Vessel3",
                          "Taskforce1Submarine1",
                          "Taskforce1Aircraft2", "Taskforce1Helicopter1"])
        flagged = {tag for entries in placed.values() for tag, keys, _n, _x in entries
                   if keys.get("TaskForceModeIgnoreUnit") == "True"}
        self.assertNotIn("Taskforce1Vessel1", flagged)        # the anchor
        self.assertNotIn("Taskforce1Aircraft1", flagged)      # the slot
        self.assertIn("Taskforce1Submarine1", flagged)        # retain the supplied boat
        text = bp.block("Taskforce1Vessel3", placed["Taskforce1Vessel"][2][1])
        self.assertIn("TaskForceModeIgnoreUnit=True", text)

    def test_no_panel_no_flag(self):
        mission, placed = self.generated()
        mission.pop("generation")                             # blank: launches as authored
        self.assertFalse(bp.deployment_panel(mission, placed))
        self.assertEqual(bp.mark_supplied(mission, placed), [])
        mission, placed = self.generated()
        mission["detached"] = True                            # the force does not sail
        self.assertEqual(bp.mark_supplied(mission, placed), [])

    def test_a_granted_unit_joins_and_is_never_ignored(self):
        mission, placed = self.generated()
        placed["Taskforce1Aircraft"][1][1]["JoinTaskForce"] = "True"
        self.assertNotIn("Taskforce1Aircraft2", bp.mark_supplied(mission, placed))

    def test_only_a_box_a_hull_can_be_moved_in_is_held_off_land(self):
        saved = bp.fix_land_positions.water
        bp.fix_land_positions.water = lambda *a, **k: False       # land everywhere
        try:
            main, air = self.zones([("plan_type_054a_p5", 0, 0), ("usn_p8", 0, 60, "Aircraft")])
        finally:
            bp.fix_land_positions.water = saved
        self.assertEqual((main["width"], main["height"]), (6.0, 6.0))   # the pad alone
        self.assertEqual((air["width"], air["height"]), (56.0, 56.0))   # fully open

    def test_the_build_stops_when_a_unit_is_outside_every_box_of_its_type(self):
        m = self.mission()
        placed = self.placement([("plan_type_054a_p5", 0, 0), ("usn_p8", 0, 60, "Aircraft")])
        zones = bp.deployment_zones(m, placed, {})
        bp.check_deployment_cover(m, placed, zones)                 # as built: fine
        with self.assertRaises(SystemExit) as stop:
            bp.check_deployment_cover(m, placed, zones[:1])         # the aircraft's box dropped
        self.assertIn("usn_p8 at Taskforce1Aircraft1 (Aircraft", str(stop.exception))
        # a box of the wrong type over the unit does not count
        wrong = [dict(zones[1], types="Submarine")]
        with self.assertRaises(SystemExit):
            bp.check_deployment_cover(m, placed, zones[:1] + wrong)
        # a base outside every box is not a reason to stop
        bases = self.placement([("plan_type_054a_p5", 0, 0), ("airfield_small_1", 300, 300, "LandUnit")])
        bp.check_deployment_cover(m, bases, bp.deployment_zones(m, bases, {}))

    def test_the_mission_file_carries_every_box_in_order(self):
        placed, members = small_placement()
        placed["Taskforce1Aircraft"] = [("Taskforce1Aircraft1", _keys("usn_p8", 0, 70), None, False)]
        _name, text = bp.render(small_mission(), placed, members)
        self.assertIn("Zone1Label_en=Deployment Zone\nZone2Label_en=Detachment Zone\n"
                      "Zone3Label_en=Air Station", text)
        self.assertIn("NumberOfZones=3\nZone1=Zone1\nZone2=Zone2\nZone3=Zone3\n", text)
        self.assertIn("[Zone3]\nType=Deployment", text)
        self.assertIn("AllowedUnitTypes=Aircraft\n", text)


class AlliedFleetReview(unittest.TestCase):
    """The review of 2e845dc9: the flight rule on allied aircraft, the allied
    sentence's grammar, and the gate on a twin that drifted. The twins are
    built into a temporary folder (built_twin): none ships since 21 Oct 2026."""

    def test_an_aircraft_whose_role_a_row_takes_without_its_fits_is_dropped(self):
        spec = bp.campaign_specs()[0]
        bp.set_campaign(spec)
        rows = [r for m in spec["MISSIONS"] for r in m.get("window", {}).get("flights", [])]
        authored = {u["type"] for m in spec["MISSIONS"] for u in m["units"] if u.get("slot")}
        saved = bp.airframe_rows
        bp.airframe_rows = lambda uid, m, placed: [("Attack", 400.0, True, 1)]
        try:
            kept, dropped = bp.usable_allied(
                [dict(unit="usaf_f-16cm-bl52d", picks=["Squadron1"], points=32)],
                spec["MISSIONS"], {m["key"]: {} for m in spec["MISSIONS"]},
                rows, spec["ROSTER"], authored)
        finally:
            bp.airframe_rows = saved
        self.assertEqual(kept, [])
        self.assertIn("offers none of its fits", dropped[0][1])

    def test_the_allied_sentence_reads_for_one_nation_and_for_several(self):
        commander = "CommanderNations=Australia\n"
        one = bp.allied_line([dict(unit="plan_j-15", picks=["Squadron1"])], commander)
        self.assertEqual(one, "The allied fleet is on sale beside it at full price: "
                              "1 class from China. ")
        two = bp.allied_line([dict(unit="plan_j-15", picks=["Squadron1"]),
                              dict(unit="usn_fa-18f_blk3", picks=["Squadron8"]),
                              dict(unit="usn_p8_2027", picks=["Squadron1"])], commander)
        self.assertIn("2 classes from China and USA.", two)
        self.assertEqual(bp.allied_line([dict(unit="usn_p8", picks=["Squadron3"])],
                                        commander), "")

    def test_the_allied_sentence_counts_the_allied_fleet_not_the_roster(self):
        # Sulu Line's own roster sells Thai, Australian and MSC units, and
        # the sentence built from the twin's whole roster called them "the
        # allied fleet ... 5 classes from Thailand, Australia and USA" (until
        # 20 Oct 2026). The builder passes the allied entries alone; Sulu's
        # commander calls on none.
        spec = next(s for s in bp.campaign_specs() if s["SLUG"] == "sest-sulu-line")
        self.assertTrue(bp.allied_line(spec["ROSTER"], spec["COMMANDER"]))
        self.assertEqual(spec["ALLIED_FLEET"], [])
        self.assertEqual(bp.allied_line(spec["ALLIED_FLEET"], spec["COMMANDER"]), "")
        tmp = Path(tempfile.mkdtemp())
        try:
            if built_twin(spec["SLUG"], tmp) is None:
                self.skipTest("pack not built")
            twin = tmp / "campaigns" / bp.open_slug(spec["SLUG"]) / "campaign.ini"
            description = re.search(r"^Description=(.*)$", twin.read_text(encoding="utf-8"),
                                    re.M).group(1)
            self.assertNotIn("allied fleet", description)
        finally:
            shutil.rmtree(tmp, ignore_errors=True)

    def test_the_gate_refuses_a_twin_that_drifted(self):
        slug = "sest-red-line"
        tmp = Path(tempfile.mkdtemp())
        try:
            twin = built_twin(slug, tmp)
            if twin is None:
                self.skipTest("pack not built")
            # Red Line's twin added its commander's PLAN support ships until
            # 21 Oct 2026; the standard campaign's reserve sells them now, so
            # they are on the roster the twin starts from and it adds none.
            self.assertEqual([e["unit"] for e in twin["allied"]], [])
            self.assertEqual([e["unit"] for e in twin["roster"]][-2:],
                             ["plan_aor_type901", "plan_aor_type903a"])
            self.assertEqual(coverage_check.open_twin(tmp, slug), [])
            ini = tmp / "campaigns" / bp.open_slug(slug) / "campaign.ini"
            good = ini.read_text(encoding="utf-8")
            for bad in (good.replace("Description=OPEN ALLOCATION - ",
                                     "Description=OPEN ALLOCATION - junk ", 1),
                        good.replace("|plan_z-9c,Squadron1", "", 1)):
                self.assertNotEqual(bad, good)
                ini.write_text(bad, encoding="utf-8")
                self.assertTrue(coverage_check.open_twin(tmp, slug))
        finally:
            shutil.rmtree(tmp, ignore_errors=True)

    def test_the_gate_refuses_a_twin_that_sells_a_held_unit(self):
        # Sulu Line's twin sells its supply ships only where the story does
        # (OPEN_HOLD). The C8 back at The Island Road is the shipped defect.
        slug = "sest-sulu-line"
        hold = next(s for s in bp.campaign_specs() if s["SLUG"] == slug)["OPEN_HOLD"]
        tmp = Path(tempfile.mkdtemp())
        try:
            if built_twin(slug, tmp) is None:
                self.skipTest("pack not built")
            self.assertEqual(coverage_check.open_twin(tmp, slug, hold), [])
            # Without the hold, the gate expects every window to sell all.
            self.assertTrue(coverage_check.open_twin(tmp, slug))
            ini = tmp / "campaigns" / bp.open_slug(slug) / "campaign.ini"
            good = ini.read_text(encoding="utf-8")
            first = good.index("TaskForceModeAllowedRosterUnits=")
            end = good.index("\n", first)
            bad = good[:end] + "|civ_ms_c8,Variant1,Variant2" + good[end:]
            ini.write_text(bad, encoding="utf-8")
            self.assertTrue(coverage_check.open_twin(tmp, slug, hold))
        finally:
            shutil.rmtree(tmp, ignore_errors=True)


class AlliedReserve(unittest.TestCase):
    """The allied reserve (mission_depth.apply_reserve): what a standard
    campaign sells beside its own navy from a window its story names, never
    a hull a mission places. The owner's decisions of 20 Oct 2026 sold
    escorts only - eleven classes in Southern Watch from Weapons Free (Q2),
    three in Southern Reach from Tasman Crossing (Q3). On 21 Oct, retiring
    the Open Allocation twins, the owner put what they sold in the standard
    campaigns from those same windows: the whole allied fleet, aircraft
    where a row launches and recovers them, and in Red Line the PLAN's own
    Type 901 and 903A from Trailing Contact. Sulu Line's commander calls on
    none, and its twin sold nothing beyond its roster. Later that day (step
    2) each window from the same opening was opened to the whole roster as
    well: OpenAllocationStandard."""

    PACK = bp.ROOT / "integration" / "campaign" / "SEST_Campaign" / "campaigns"
    OPENS = {"sest-southern-watch": "SW05", "sest-southern-reach": "TS04",
             "sest-red-line": "RL01"}
    # The opening window's own entry in the built spine.
    HEADS = {"sest-southern-watch": "#05 ", "sest-southern-reach": "#TS04 ",
             "sest-red-line": "#RL01 "}
    COVERAGE = {"sest-southern-watch": bp.ROOT / "docs" / "campaign-coverage.md",
                "sest-southern-reach": bp.ROOT / "docs" / "campaigns" / "southern-reach"
                / "coverage.md",
                "sest-red-line": bp.ROOT / "docs" / "campaigns" / "red-line" / "coverage.md"}
    # usable_allied's three reasons for leaving an aircraft out, and the
    # named-hull filter's one for a ship.
    AIR_REASONS = ("no air-tasking row in this campaign takes it",
                   "a row takes its role but offers none of its fits: ",
                   "no field or deck in reach in ")
    PLACED = "every hull it prices is placed by a mission"

    @classmethod
    def setUpClass(cls):
        import allied_fleet
        import mission_depth
        cls.md = mission_depth
        cls.af = allied_fleet
        cls.specs = {s["SLUG"]: s for s in bp.campaign_specs()}

    def fleet(self, slug):
        nation = re.search(r"^CommanderNations=(.+)$", self.specs[slug]["COMMANDER"],
                           re.M).group(1).strip()
        return self.af.FOR_NATION.get(nation, [])

    def windows(self, slug):
        """[(code, allowlist)] - every buy window of the campaign, in date order."""
        buying = [m for m in self.specs[slug]["MISSIONS"] if m.get("window", {}).get("buy")]
        return [(self.md.code_of(m), m["window"].get("allow", []))
                for m in sorted(buying, key=self.md._when)]

    def built(self, slug, name):
        path = self.PACK / slug / name
        if not path.is_file():
            self.skipTest("pack not built")
        return path.read_text(encoding="utf-8")

    def built_roster(self, slug):
        """{uid: [picks]} - the built player_task_force_roster.ini."""
        text = self.built(slug, "player_task_force_roster.ini")
        return {uid: picks.split(",") for uid, picks in
                re.findall(r"^([^;\[\s=]+)=([^|\n]+)\|", text, re.M)}

    def not_sold(self, slug):
        """{uid: why} - the coverage report's record of the reserve's left-out
        classes (build_pack.reserve_report)."""
        if not self.COVERAGE[slug].is_file():
            self.skipTest("pack not built")
        text = self.COVERAGE[slug].read_text(encoding="utf-8")
        self.assertIn("## The reserve", text, slug)
        part = text.split("## The reserve", 1)[1].split("\n## ", 1)[0]
        return dict(re.findall(r"^\| `([^`]+)` \| (.*) \|$", part, re.M))

    def test_each_campaign_names_its_whole_fleet_from_its_window(self):
        for slug, opens in self.OPENS.items():
            spec, fleet = self.specs[slug], self.fleet(slug)
            self.assertTrue(fleet, slug)
            self.assertEqual(spec["RESERVE_FLEET"], dict(opens=opens), slug)
            self.assertFalse(spec.get("RESERVE"), slug)
            self.assertEqual(spec["RESERVE_OPENS"], {e["unit"]: opens for e in fleet}, slug)
            # Each class of the fleet is in exactly one place: on the roster
            # (a ship), held for the build to judge (an aircraft), or left out
            # with the reason. None stays in the fleet a twin would sell.
            on_roster = {e["unit"] for e in spec["ROSTER"]}
            held = {e["unit"] for e in spec["RESERVE_AIR"]}
            left = {e["unit"]: why for e, why in spec["RESERVE_LEFT_OUT"]}
            for e in fleet:
                self.assertEqual([e["unit"] in on_roster, e["unit"] in held,
                                  e["unit"] in left].count(True), 1, (slug, e["unit"]))
                self.assertEqual(e["unit"] in held, self.md.is_aircraft(e), (slug, e["unit"]))
            self.assertEqual(spec["ALLIED_FLEET"], [], slug)
            self.assertEqual(set(left.values()) - {self.PLACED}, set(), slug)
            # The roster grows by the fleet's ships less those left out.
            ships = [e for e in fleet if not self.md.is_aircraft(e)]
            sold = [e for e in spec["ROSTER"] if e["unit"] in spec["RESERVE_OPENS"]]
            self.assertEqual(len(sold), len(ships) - len(left), slug)
        # Every hull of HMAS Choules and of the Supply-class AOR sails in a
        # Southern Watch or Southern Reach mission; the twins sold them.
        for slug in ("sest-southern-watch", "sest-southern-reach"):
            self.assertEqual(sorted(e["unit"] for e, _w in self.specs[slug]["RESERVE_LEFT_OUT"]),
                             ["ran_aor_supply", "ran_lsd_choules"], slug)
        self.assertFalse(self.specs["sest-sulu-line"].get("RESERVE_OPENS"))
        self.assertEqual(self.specs["sest-sulu-line"]["ALLIED_FLEET"], [])

    def test_windows_before_the_opening_keep_the_storys_own_lists(self):
        import campaign_data as sw
        for slug, opens in self.OPENS.items():
            reserve = set(self.specs[slug]["RESERVE_OPENS"])
            ships = reserve & {e["unit"] for e in self.specs[slug]["ROSTER"]}
            opened = False
            for code, allow in self.windows(slug):
                opened = opened or code == opens
                self.assertEqual(set(allow) & reserve, ships if opened else set(), (slug, code))
                self.assertEqual(len(allow), len(set(allow)), (slug, code))
            self.assertTrue(opened, slug)
        story = {code: allow for code, allow in self.windows("sest-southern-watch")}
        self.assertEqual([story["SW01"], story["SW02"], story["SW03"]],
                         [sw.BUY_01, sw.BUY_02, sw.BUY_03])
        # From the opening each window offers the whole roster, in roster
        # order, every story unit among it (step 2, 21 Oct 2026; until then
        # the story's own list came first and the reserve after it). The
        # lists campaign_data shares between windows were replaced, never
        # extended in place (BUY_03 is BUY_02, BUY_09 is BUY_07).
        roster = [e["unit"] for e in self.specs["sest-southern-watch"]["ROSTER"]]
        for code, own in (("SW05", sw.BUY_05), ("SW09", sw.BUY_09), ("SW11", sw.BUY_11),
                          ("SW12", sw.BUY_12)):
            self.assertEqual(story[code], roster, code)
            self.assertEqual(set(own) - set(story[code]), set(), code)
        for name in ("BUY_01", "BUY_02", "BUY_03", "BUY_05", "BUY_07", "BUY_09", "BUY_11",
                     "BUY_12"):
            self.assertFalse(set(getattr(sw, name)) & set(self.specs["sest-southern-watch"]
                                                          ["RESERVE_OPENS"]), name)

    def test_a_second_call_changes_nothing(self):
        before = {slug: ([e["unit"] for e in s["ROSTER"]], self.windows(slug),
                         [e["unit"] for e in s.get("RESERVE_AIR", [])])
                  for slug, s in self.specs.items()}
        again = {s["SLUG"]: s for s in bp.campaign_specs()}
        for slug, s in again.items():
            self.assertEqual(([e["unit"] for e in s["ROSTER"]], self.windows(slug),
                              [e["unit"] for e in s.get("RESERVE_AIR", [])]), before[slug], slug)

    def test_admitted_aircraft_are_sold_from_the_opening_and_said_once(self):
        # On a copy: main() admits what usable_allied keeps after placement,
        # then each window from the opening says what the reserve sells.
        spec = copy.deepcopy(self.specs["sest-southern-reach"])
        held = spec["RESERVE_AIR"]
        kept, dropped = held[:2], [(e, self.AIR_REASONS[0]) for e in held[2:]]
        self.md.admit_aircraft(spec, kept, dropped)
        self.md.admit_aircraft(spec, kept, dropped)
        self.md.say_reserve(spec)
        self.md.say_reserve(spec)
        units = [e["unit"] for e in spec["ROSTER"]]
        self.assertEqual(len(units), len(set(units)))
        self.assertEqual(len(spec["RESERVE_LEFT_OUT"]), 2 + len(held) - 2)
        allied = [e for e in spec["ROSTER"] if e["unit"] in spec["RESERVE_OPENS"]
                  and self.md._navy(e) != "Australia"]
        ships = sum(1 for e in allied if not self.md.is_aircraft(e))
        by_code = {self.md.code_of(m): m for m in spec["MISSIONS"]}
        ts04 = by_code["TS04"]["window"]
        for e in kept:
            self.assertIn(e["unit"], ts04["allow"])
            self.assertNotIn(e["unit"], by_code["TS01"]["window"]["allow"])
        # The window offers the whole roster with the kept aircraft, in
        # roster order, the admitted ones last.
        self.assertEqual(ts04["allow"], units)
        lead = " This force allocation offers the campaign's whole roster"
        self.assertEqual(ts04["situation"].count(lead), 1)
        said = ts04["situation"].split(lead, 1)[1]
        self.assertTrue(said.startswith(" and, at their own navies' prices, the allied fleet - "
                                        f"{ships} ship classes and 2 aircraft types from the "
                                        "USA, "), said)
        self.assertTrue(said.endswith(" - and the Royal Australian Navy's Canberra-class LHD."),
                        said)
        self.assertNotIn("Also on sale", ts04["situation"])
        self.assertNotIn(lead, by_code["TS01"]["window"]["situation"])
        # Red Line's are its own navy's ships, and never called allied.
        rl = copy.deepcopy(self.specs["sest-red-line"])
        self.md.admit_aircraft(rl, [], [])
        self.md.say_reserve(rl)
        rl01 = next(m for m in rl["MISSIONS"] if self.md.code_of(m) == "RL01")
        self.assertTrue(rl01["window"]["situation"].endswith(
            lead + " and the People's Liberation Army Navy's Type 901 Fuyu fast combat "
            "support ship and Type 903A Fuchi replenishment oiler."))

    def test_a_class_with_no_hull_left_is_set_aside_not_fatal(self):
        def spec(windows, fleet, placed=(), named=(), whole="M2"):
            missions = [dict(code=code, num=code, key=f"Mission {code}", group="core",
                             date=(2028, 10, n + 1), units=[], window=w)
                        for n, (code, w) in enumerate(windows)]
            missions[0]["units"] = [dict(type=t, variant=v) for t, v in placed]
            out = dict(TITLE="Test", COMMANDER="CommanderNations=Australia\n",
                       MISSIONS=missions, ALLIED_FLEET=fleet,
                       ROSTER=[dict(unit="ran_ffh_anzac", picks=["Variant3"], points=240)],
                       RESERVE=list(named))
            if whole:
                out["RESERVE_FLEET"] = dict(opens=whole)
            return out
        fleet = [dict(unit="rn_ff_type23", picks=["Variant3"], points=260,
                      note="United Kingdom - Type 23 class (LIFEX)"),
                 dict(unit="js_ffg_mogami", picks=["Variant1", "Variant2"], points=300,
                      note="Japan - Mogami-class"),
                 dict(unit="usn_p8_2027", picks=["Squadron1"], points=55,
                      note="USA - P-8A Poseidon (2027)")]
        windows = [("M1", dict(buy=True, allow=["ran_ffh_anzac"])),
                   ("M2", dict(buy=True, allow=["ran_ffh_anzac"]))]
        s = spec(windows, copy.deepcopy(fleet),
                 placed=[("rn_ff_type23", "Variant3"), ("js_ffg_mogami", "Variant1")])
        self.md.apply_reserve([s])
        self.assertEqual([(e["unit"], why) for e, why in s["RESERVE_LEFT_OUT"]],
                         [("rn_ff_type23", self.PLACED)])
        self.assertEqual(next(e for e in s["ROSTER"] if e["unit"] == "js_ffg_mogami")["picks"],
                         ["Variant2"])
        self.assertEqual([e["unit"] for e in s["RESERVE_AIR"]], ["usn_p8_2027"])
        self.assertEqual([w["allow"] for _c, w in windows],
                         [["ran_ffh_anzac"], ["ran_ffh_anzac", "js_ffg_mogami"]])
        # With no class of the commander's own navy among them, the words
        # are the allied fleet's alone.
        self.assertEqual(self.md.reserve_phrase(s, ["js_ffg_mogami"]),
                         "the allied fleet, 1 ship class from Japan")
        # A named class may open earlier than the rest of the fleet.
        windows = [("M1", dict(buy=True, allow=["ran_ffh_anzac"])),
                   ("M2", dict(buy=True, allow=["ran_ffh_anzac"]))]
        s = spec(windows, copy.deepcopy(fleet), named=[dict(unit="js_ffg_mogami", opens="M1")])
        self.md.apply_reserve([s])
        self.assertEqual(s["RESERVE_OPENS"], {"js_ffg_mogami": "M1", "rn_ff_type23": "M2",
                                              "usn_p8_2027": "M2"})
        self.assertEqual([w["allow"] for _c, w in windows],
                         [["ran_ffh_anzac", "js_ffg_mogami"],
                          ["ran_ffh_anzac", "js_ffg_mogami", "rn_ff_type23"]])
        # A window with no allowlist before the opening would sell it early;
        # an opening that is not a mission here is a typo.
        with self.assertRaisesRegex(SystemExit, "M1's window has no allowlist"):
            self.md.apply_reserve([spec([("M1", dict(buy=True)), ("M2", dict(buy=True))],
                                        copy.deepcopy(fleet))])
        with self.assertRaisesRegex(SystemExit, "which is not one of its missions"):
            self.md.apply_reserve([spec(windows, copy.deepcopy(fleet), whole="M9")])

    def test_a_squadron_a_mission_places_stays_on_sale(self):
        # The named-hull rule is about ships: a variant is one hull. A
        # squadron names a type - Southern Watch O2 places Kiwi 01 from No. 5
        # Squadron RNZAF, and the reserve still sells the squadron's P-8A
        # (10 Nov 2026), as the RAN's own roster sells the RAAF squadrons
        # its missions place. A placed hull variant still comes off sale,
        # whether the placement names its variant or its squadron.
        missions = [dict(code=c, num=c, key=f"Mission {c}", group="core", date=(2028, 10, n + 1),
                         units=[], window=dict(buy=True, allow=["ran_ffh_anzac"]))
                    for n, c in enumerate(("M1", "M2"))]
        missions[0]["units"] = [dict(type="rnzaf_p8", squadron="Squadron1"),
                                dict(type="rnzaf_p8", variant="Squadron1"),
                                dict(type="js_ffg_mogami", variant="Variant1")]
        fleet = [dict(unit="rnzaf_p8", picks=["Squadron1"], points=55,
                      note="New Zealand - P-8A Poseidon"),
                 dict(unit="js_ffg_mogami", picks=["Variant1", "Variant2"], points=300,
                      note="Japan - Mogami-class")]
        s = dict(TITLE="Test", COMMANDER="CommanderNations=Australia\n", MISSIONS=missions,
                 ALLIED_FLEET=copy.deepcopy(fleet), RESERVE_FLEET=dict(opens="M2"),
                 ROSTER=[dict(unit="ran_ffh_anzac", picks=["Variant3"], points=240)])
        self.md.apply_reserve([s])
        self.assertEqual([(e["unit"], e["picks"]) for e in s["RESERVE_AIR"]],
                         [("rnzaf_p8", ["Squadron1"])])
        self.assertEqual(s["RESERVE_LEFT_OUT"], [])
        self.assertEqual(next(e for e in s["ROSTER"] if e["unit"] == "js_ffg_mogami")["picks"],
                         ["Variant2"])
        # And in the build: the P-8A is on sale in both campaigns though O2
        # flies one, and sells to a New Zealand commander at the discount.
        for slug in ("sest-southern-watch", "sest-southern-reach"):
            self.assertEqual(self.built_roster(slug).get("rnzaf_p8"), ["Squadron1"], slug)
        self.assertEqual(bp.pick_nation("rnzaf_p8", "Squadron1"), "NewZealand")
        # The RCAF CC-330 is not: a tanker with no search sensor, it passed
        # the patrol rows only as the mod's Role=AEW (dropped 10 Nov 2026).
        self.assertNotIn("ca_a330_mrtt", {e["unit"] for e in self.af.ALLIED})
        for slug in ("sest-southern-watch", "sest-southern-reach"):
            self.assertNotIn("ca_a330_mrtt", self.built_roster(slug), slug)

    def test_no_reserve_hull_is_one_a_mission_places(self):
        # Southern Reach sold JS Mogami (Variant1; Common Sea, The Other
        # Picture) and Daegu (Variant1; O3) until 20 Oct 2026: the filter
        # looked at its own campaign's blue units only. The twins sold JS
        # Maya Variant1, which Red Line places, until 21 Oct.
        placed = {(u["type"], u.get("variant", "Variant1"))
                  for spec in self.specs.values() for m in spec["MISSIONS"]
                  if m["group"] != "dispatch" for u in m["units"]}
        for slug in self.OPENS:
            spec = self.specs[slug]
            for e in spec["ROSTER"]:
                if e["unit"] in spec["RESERVE_OPENS"]:
                    self.assertTrue(e["picks"], (slug, e["unit"]))
                    for pick in e["picks"]:
                        self.assertNotIn((e["unit"], pick), placed, slug)
        for slug in ("sest-southern-watch", "sest-southern-reach"):
            sold = {e["unit"]: e["picks"] for e in self.specs[slug]["ROSTER"]}
            self.assertEqual(sold["jmsdf_ddg_maya"], ["Variant2"], slug)
            self.assertNotIn("Variant1", sold["js_ffg_mogami"], slug)
            self.assertNotIn("Variant1", sold["ko_ffg-818"], slug)
        rl = {e["unit"]: e["picks"] for e in self.specs["sest-red-line"]["ROSTER"]}
        self.assertEqual(rl["plan_aor_type901"], ["Variant2"])
        self.assertEqual(rl["plan_aor_type903a"], ["Variant2", "Variant3", "Variant4"])

    def test_no_reserve_hull_on_sale_is_placed_in_a_built_mission(self):
        # The same rule on the built bytes, where a variant left to the
        # file's default is spelled out: every reserve pick on a standard
        # roster against every VariantReference of every campaign mission.
        placed = set()
        for ini in self.PACK.glob("*/missions/*.ini"):
            for block in re.split(r"\n(?=\[)", ini.read_text(encoding="utf-8")):
                kind = re.search(r"^Type=(\S+)", block, re.M)
                variant = re.search(r"^VariantReference=(\S+)", block, re.M)
                if kind and variant:
                    placed.add((kind.group(1), variant.group(1)))
        for slug in self.OPENS:
            reserve = set(self.specs[slug]["RESERVE_OPENS"])
            for uid, picks in self.built_roster(slug).items():
                if uid in reserve:
                    for pick in picks:
                        self.assertNotIn((uid, pick), placed, slug)
        self.assertGreater(len(placed), 100)

    def test_no_submarine_is_on_sale(self):
        for slug in self.OPENS:
            self.assertNotIn("[AllowedSubmarines]", self.built(slug, "player_task_force_roster.ini"))
            for uid in self.built_roster(slug):
                self.assertNotEqual(bp.unit_type(uid), "Submarine", (slug, uid))

    def test_the_built_rosters_sell_what_the_twins_sold(self):
        # The Open Allocation twins sold the whole fleet beside the roster
        # until 21 Oct 2026, aircraft where usable_allied kept them. Every
        # class of it is on the built standard roster now or in the
        # coverage report's record of what is not sold, with the reason.
        counts = {}
        for slug in self.OPENS:
            sold, left = self.built_roster(slug), self.not_sold(slug)
            fleet = self.fleet(slug)
            for e in fleet:
                self.assertEqual([e["unit"] in sold, e["unit"] in left].count(True), 1,
                                 (slug, e["unit"]))
                if e["unit"] in left and not self.md.is_aircraft(e):
                    self.assertEqual(left[e["unit"]], self.PLACED, (slug, e["unit"]))
                elif e["unit"] in left:
                    self.assertTrue(left[e["unit"]].startswith(self.AIR_REASONS),
                                    (slug, e["unit"], left[e["unit"]]))
            # The campaign's own roster is still sold whole.
            own = [e["unit"] for e in self.specs[slug]["ROSTER"]
                   if e["unit"] not in self.specs[slug]["RESERVE_OPENS"]]
            self.assertEqual(sorted(u for u in sold
                                    if u not in self.specs[slug]["RESERVE_OPENS"]),
                             sorted(own), slug)
            air = sum(1 for e in fleet if self.md.is_aircraft(e) and e["unit"] in sold)
            counts[slug] = (len(sold) - len(own) - air, air)
        # Ships: the fleet's less Choules and the Supply-class AOR. Aircraft:
        # the 19 and 10 the twins sold (their "63 and 62 allied units on sale"
        # less the 44 and 52 ships beyond the reserve they had), since 10
        # Nov 2026 the RNZAF P-8A, which both campaigns' rows launch and
        # recover, and since the 15 Dec 2026 capture the B-52H: its author
        # re-roled it Bomber (was HeavyBomber), the SEST B-52 ARRW file built
        # on it followed, and the strike rows take a Bomber; since MNO 1.2 (19
        # Dec 2026) the E-3G: the E-7A now flies on Modern RAN's raaf_e-7a,
        # whose only loadout is AEW (Pog Frog's retired copy had none), so the
        # Recon rows take AEW and the E-3G's AEW fit qualifies too. A change
        # here is a change in what the player can buy, so it is counted, not
        # derived.
        ships = sum(1 for e in self.af.ALLIED if not self.md.is_aircraft(e)) - 2
        self.assertEqual(counts, {"sest-southern-watch": (ships, 22),
                                  "sest-southern-reach": (ships, 13),
                                  "sest-red-line": (2, 0)})
        for slug in ("sest-southern-watch", "sest-southern-reach"):
            self.assertIn("dts_b-52h", self.built_roster(slug), slug)

    def test_the_aircraft_judgement_is_usable_allieds(self):
        # Re-judged here on the built missions, read back into the placement
        # shape airframe_rows reads (each Taskforce section's keys), against
        # the rows widened by the campaign's own roster as main() widens
        # them. What usable_allied keeps is what the built roster sells and
        # what it drops is the record, word for word.
        for slug in ("sest-southern-watch", "sest-southern-reach"):
            spec = self.specs[slug]
            sold, left = self.built_roster(slug), self.not_sold(slug)
            bp.set_campaign(spec)
            missions = copy.deepcopy(spec["MISSIONS"])
            bp.widen_flights(missions, spec["ROSTER"])
            rows = [r for m in missions for r in m.get("window", {}).get("flights", [])]
            authored = {u["type"] for m in missions for u in m["units"] if u.get("slot")}
            placements = {}
            for m in missions:
                if m["group"] == "dispatch":
                    path = PACK / "missions" / bp.browse_folder(m) / f"{bp.mission_name(m)}.ini"
                else:
                    path = self.PACK / slug / "missions" / f"{bp.mission_name(m)}.ini"
                self.assertTrue(path.is_file(), path)
                placed = collections.defaultdict(list)
                for tag, keys in coverage_check.blocks(path.read_text(encoding="utf-8")).items():
                    family = re.match(r"(Taskforce\d+\D+?)\d+$", tag)
                    if family and keys.get("Type"):
                        placed[family.group(1)].append((tag, keys, None, None))
                placements[m["key"]] = placed
            held = {e["unit"] for e in spec["RESERVE_AIR"]}
            # rule 1 counts the reserve's held aircraft, as admit_reserve_aircraft
            # passes them
            kept, dropped = bp.usable_allied(spec["RESERVE_AIR"], missions, placements, rows,
                                             spec["ROSTER"], authored,
                                             reserve=[e["unit"] for e in spec["RESERVE_AIR"]])
            self.assertEqual(sorted(e["unit"] for e in kept),
                             sorted(u for u in sold if u in held), slug)
            self.assertEqual({e["unit"]: why for e, why in dropped},
                             {u: why for u, why in left.items() if u in held}, slug)

    def test_the_built_windows_follow_the_reserve(self):
        for slug in self.OPENS:
            sold = self.built_roster(slug)
            reserve = {u for u in sold if u in self.specs[slug]["RESERVE_OPENS"]}
            self.assertTrue(reserve, slug)
            opened, windows = False, 0
            for sec in re.split(r"\n(?=\[)", self.built(slug, "campaign.ini")):
                head = sec.split("\n", 1)[0]
                opened = opened or self.HEADS[slug] in head
                allow = re.search(r"^TaskForceModeAllowedRosterUnits=(.*)$", sec, re.M)
                if allow:
                    windows += 1
                    on_sale = {e.split(",")[0] for e in allow.group(1).split("|")}
                    self.assertEqual(on_sale & reserve, reserve if opened else set(), head)
                    situation = re.search(r"^TaskForceModeBuilderSituation_en=(.*)$", sec,
                                          re.M).group(1)
                    self.assertEqual(situation.count("This force allocation offers the "
                                                     "campaign's whole roster"),
                                     int(opened), head)
                    self.assertNotIn("Also on sale here", situation, head)
            self.assertTrue(opened and windows, slug)


class OpenAllocationStandard(unittest.TestCase):
    """Open Allocation built into the standard campaigns (the owner's
    decision of 21 Oct 2026, step 2): from the window where the allied
    reserve opens - Weapons Free, Tasman Crossing, Red Line's first force
    allocation - every force allocation offers the campaign's whole roster,
    every priced variant, with the fleet the reserve admits, as the Open
    Allocation versions did from the first (mission_depth.open_from,
    open_offer). Step 1 had added the fleet after each story list, so the
    window before Fujian's Shadow still sold no Seahawk, Wedgetail or Triton
    and Red Line's aircraft waited for the windows its story released them
    at. The windows before the opening, and every window without a builder,
    are the story's own. Sulu Line has no opening and is unchanged."""

    PACK = AlliedReserve.PACK
    OPENS = AlliedReserve.OPENS
    COVERAGE = AlliedReserve.COVERAGE
    LEAD = " This force allocation offers the campaign's whole roster"

    @classmethod
    def setUpClass(cls):
        import allied_fleet
        import mission_depth
        cls.md = mission_depth
        cls.af = allied_fleet
        cls.specs = {s["SLUG"]: s for s in bp.campaign_specs()}
        cls.story = story_windows()

    def built(self, slug):
        """{mission code: its [MissionN] section} of the built spine."""
        path = self.PACK / slug / "campaign.ini"
        if not path.is_file():
            self.skipTest("pack not built")
        bp.set_campaign(self.specs[slug])
        by_file = {bp.mission_name(m): self.md.code_of(m) for m in self.specs[slug]["MISSIONS"]}
        out = {}
        for sec in re.split(r"\n(?=\[)", path.read_text(encoding="utf-8")):
            f = re.search(r"^MissionFile=campaigns/[^/]+/missions/(.+)\.ini$", sec, re.M)
            if f:
                out[by_file[f.group(1)]] = sec
        return out

    @staticmethod
    def key(sec, name):
        m = re.search(rf"^{name}=(.*)$", sec, re.M)
        return m.group(1) if m else None

    def built_roster(self, slug):
        """{uid: [picks]} - the built player_task_force_roster.ini."""
        text = (self.PACK / slug / "player_task_force_roster.ini").read_text(encoding="utf-8")
        return {uid: picks.split(",") for uid, picks in
                re.findall(r"^([^;\[\s=]+)=([^|\n]+)\|", text, re.M)}

    def whole(self, slug):
        """The roster as the build settled it: the spec's, then the reserve
        aircraft the build admitted, in the order admit_aircraft() appends
        them (RESERVE_AIR's, those the built roster sells)."""
        spec, sold = self.specs[slug], self.built_roster(slug)
        return spec["ROSTER"] + [e for e in spec.get("RESERVE_AIR", []) if e["unit"] in sold]

    def is_open(self, slug, m):
        start = self.md.open_from(self.specs[slug])
        return (start is not None and m.get("window", {}).get("buy")
                and self.md._when(m) >= self.md._when(start))

    @staticmethod
    def offer(line):
        return {(e.split(",")[0], p) for e in line.split("|") for p in e.split(",")[1:]}

    def test_every_window_from_the_opening_offers_the_whole_roster(self):
        for slug, opens in self.OPENS.items():
            spec, built = self.specs[slug], self.built(slug)
            self.assertEqual(self.md.code_of(self.md.open_from(spec)), opens, slug)
            whole = self.whole(slug)
            # Every priced variant: the built roster file is the whole roster.
            self.assertEqual({e["unit"]: e["picks"] for e in whole}, self.built_roster(slug),
                             slug)
            line = bp.allowed_roster_units([e["unit"] for e in whole], whole, slug)
            windows = 0
            for m in spec["MISSIONS"]:
                if not self.is_open(slug, m):
                    continue
                windows += 1
                code, sec = self.md.code_of(m), built[self.md.code_of(m)]
                self.assertEqual(self.key(sec, "TaskForceModeAllowedRosterUnits"), line,
                                 (slug, code))
                # The story's own list is all on offer: nothing it sold is lost.
                story = self.story[slug][code]["allow"] or []
                self.assertEqual(set(story) - {e["unit"] for e in whole}, set(), (slug, code))
                situation = self.key(sec, "TaskForceModeBuilderSituation_en")
                self.assertTrue(situation.startswith(
                    bp.ini_text(self.story[slug][code]["situation"]) + self.LEAD + " and"),
                    (slug, code, situation))
                self.assertEqual(situation.count(self.LEAD), 1, (slug, code))
                self.assertNotIn("Also on sale here", situation, (slug, code))
            self.assertGreater(windows, 0, slug)
        # What the story held back from a window it now offers: the cases
        # the owner's request named.
        def sold(slug, code):
            return {u for u, _p in self.offer(self.key(self.built(slug)[code],
                                                       "TaskForceModeAllowedRosterUnits"))}
        self.assertLessEqual({"ran_mh-60r", "E7A_Wedgetail", "raaf_mq-4c_triton"},
                             sold("sest-southern-watch", "SW11"))
        self.assertLessEqual({"ran_ddg_hobart", "usn_ea-18g"}, sold("sest-southern-watch", "SW12"))
        self.assertIn("raaf_mq-4c_triton", sold("sest-southern-watch", "SW05"))
        self.assertIn("ran_ddg_hobart", sold("sest-southern-reach", "TS12"))
        rl = {e["unit"] for e in self.specs["sest-red-line"]["ROSTER"]}
        for code in ("RL01", "RL02", "RL03", "RL06"):
            self.assertEqual(sold("sest-red-line", code), rl, code)
        # Red Line's window words stay the PLAN's own.
        for sec in self.built("sest-red-line").values():
            self.assertNotIn("llied", self.key(sec, "TaskForceModeBuilderSituation_en") or "")

    def test_windows_before_the_opening_and_without_a_builder_are_the_storys(self):
        # Every window but an open one, in every campaign, Sulu Line's all:
        # the spec's list and words are the story's, and the built line is
        # allowed_roster_units() of the story's list.
        checked = collections.Counter()
        for slug, spec in self.specs.items():
            built = self.built(slug)
            whole = self.whole(slug)
            for m in spec["MISSIONS"]:
                if self.is_open(slug, m):
                    continue
                code, w, story = self.md.code_of(m), m.get("window", {}), self.story[slug]
                self.assertEqual((bool(w.get("buy")), w.get("allow"), w.get("situation", "")),
                                 (story[code]["buy"], story[code]["allow"],
                                  story[code]["situation"]), (slug, code))
                if code not in built:
                    continue            # a Dispatch: the campaign never loads it
                sec = built[code]
                allow = story[code]["allow"]
                self.assertEqual(self.key(sec, "TaskForceModeAllowedRosterUnits"),
                                 bp.allowed_roster_units(allow, whole, code)
                                 if story[code]["buy"] and allow else None, (slug, code))
                self.assertEqual(self.key(sec, "TaskForceModeBuilderSituation_en"),
                                 bp.ini_text(story[code]["situation"])
                                 if story[code]["situation"] else None, (slug, code))
                checked["buy" if story[code]["buy"] else "no builder"] += 1
        # Southern Watch's three, Southern Reach's eight, Sulu Line's four,
        # Makran Line's three and Northern Watch's five buy windows; Red Line
        # opens at its first.
        self.assertEqual(checked["buy"], 3 + 8 + 4 + 3 + 5)
        self.assertTrue(checked["no builder"])
        self.assertIsNone(self.md.open_from(self.specs["sest-sulu-line"]))
        self.assertIsNone(self.md.open_from(self.specs["sest-makran-line"]))

    def test_the_story_lists_are_replaced_not_extended(self):
        # campaign_data's windows share their lists (BUY_03 is BUY_02, BUY_09
        # is BUY_07): an open window is given a new list, and the module's
        # stay as the story wrote them.
        import campaign_data as sw
        story = self.story["sest-southern-watch"]
        for code, name in (("SW01", "BUY_01"), ("SW02", "BUY_02"), ("SW03", "BUY_03"),
                           ("SW05", "BUY_05"), ("SW09", "BUY_09"), ("SW11", "BUY_11"),
                           ("SW12", "BUY_12")):
            self.assertEqual(getattr(sw, name), story[code]["allow"], name)
        for m in self.specs["sest-southern-watch"]["MISSIONS"]:
            if self.is_open("sest-southern-watch", m):
                for name in ("BUY_05", "BUY_07", "BUY_09", "BUY_11", "BUY_12"):
                    self.assertIsNot(m["window"]["allow"], getattr(sw, name))

    def test_opening_twice_changes_nothing(self):
        # Admission, the windows and the words, each run twice on a copy:
        # main() runs them once, campaign_specs() may run many times.
        spec = copy.deepcopy(self.specs["sest-southern-watch"])
        held = spec["RESERVE_AIR"]
        self.md.admit_aircraft(spec, held[:3], [(e, "x") for e in held[3:]])
        once = {self.md.code_of(m): list(m["window"]["allow"])
                for m in spec["MISSIONS"] if m.get("window", {}).get("buy")}
        self.md.admit_aircraft(spec, held[:3], [(e, "x") for e in held[3:]])
        self.md._open_windows(spec, [e["unit"] for e in spec["ROSTER"]
                                     if e["unit"] in spec["RESERVE_OPENS"]])
        self.md.say_reserve(spec)
        self.md.say_reserve(spec)
        roster = [e["unit"] for e in spec["ROSTER"]]
        self.assertEqual(len(roster), len(set(roster)))
        for m in spec["MISSIONS"]:
            w = m.get("window", {})
            if not w.get("buy"):
                continue
            code = self.md.code_of(m)
            self.assertEqual(w["allow"], once[code], code)
            if self.is_open("sest-southern-watch", m):
                self.assertEqual(w["allow"], roster, code)
                self.assertEqual(self.md.open_offer(spec, m), roster, code)
                self.assertEqual(w["situation"].count(self.LEAD), 1, code)
            else:
                self.assertIsNone(self.md.open_offer(spec, m), code)
                self.assertNotIn(self.LEAD, w["situation"], code)

    def test_a_named_class_opening_later_waits_for_its_own_window(self):
        # A class RESERVE names may open after the fleet's window: the open
        # windows before it offer the whole roster less that class, and a
        # window without a builder gets no list.
        def spec(opens="M2"):
            fleet = [dict(unit="rn_ff_type23", picks=["Variant3"], points=260,
                          note="United Kingdom - Type 23 class (LIFEX)"),
                     dict(unit="js_ffg_mogami", picks=["Variant2"], points=300,
                          note="Japan - Mogami-class")]
            windows = [dict(buy=True, allow=["ran_ffh_anzac"]),
                       dict(buy=True, allow=["ran_ffh_anzac"]),
                       dict(repair=True),
                       dict(buy=True, allow=["ran_ffh_anzac"])]
            missions = [dict(code=f"M{n + 1}", num=f"M{n + 1}", key=f"Mission {n + 1}",
                             group="core", date=(2028, 10, n + 1), units=[], window=w)
                        for n, w in enumerate(windows)]
            return dict(TITLE="Test", COMMANDER="CommanderNations=Australia\n",
                        MISSIONS=missions, ALLIED_FLEET=fleet,
                        RESERVE=[dict(unit="js_ffg_mogami", opens="M4")],
                        RESERVE_FLEET=dict(opens=opens),
                        ROSTER=[dict(unit="ran_ffh_anzac", picks=["Variant3"], points=240),
                                dict(unit="ran_ddg_hobart", picks=["Variant1"], points=480)])
        s = spec()
        self.md.apply_reserve([s])
        self.assertEqual([m["window"].get("allow") for m in s["MISSIONS"]],
                         [["ran_ffh_anzac"],
                          ["ran_ffh_anzac", "ran_ddg_hobart", "rn_ff_type23"],
                          None,
                          ["ran_ffh_anzac", "ran_ddg_hobart", "js_ffg_mogami", "rn_ff_type23"]])
        with self.assertRaisesRegex(SystemExit, "RESERVE_FLEET opens at M9"):
            self.md.apply_reserve([spec("M9")])
        # A twin built from the opened campaign would quote the open
        # windows' sentence as the story's (review of 21 Oct 2026): a spec
        # takes OPEN_ALLOCATION or RESERVE_FLEET, not both.
        with self.assertRaisesRegex(SystemExit, "OPEN_ALLOCATION and RESERVE_FLEET are both set"):
            self.md.apply_reserve([dict(spec(), OPEN_ALLOCATION=True)])

    def test_the_coverage_report_names_windows_before_only_where_there_are_some(self):
        # Red Line opens at its first force allocation, so its report says
        # nothing of windows before it, as its rules page does not (review
        # of 21 Oct 2026); the RAN campaigns' do.
        for slug, opens in self.OPENS.items():
            spec = self.specs[slug]
            bp.set_campaign(spec)
            text = "\n".join(bp.reserve_report(spec))
            buying = sorted((m for m in spec["MISSIONS"] if m.get("window", {}).get("buy")),
                            key=self.md._when)
            first = self.md.code_of(buying[0]) == opens
            self.assertEqual("the ones before it offer what the story releases" in text,
                             not first, slug)
            self.assertEqual(text.count("| yes |"),
                             sum(1 for m in buying if self.is_open(slug, m)), slug)
        self.assertEqual(self.OPENS["sest-red-line"], "RL01")

    def test_red_lines_last_window_says_its_aircraft_will_not_fly(self):
        # The whole roster at The Quiet Side sells the Y-9, KJ-500, J-15 and
        # J-15D, and nothing after it tasks an aircraft but the ship's flight
        # there: the owner accepted the version's offer, and the window says
        # what it means. Every other open window in the pack has a row for
        # each aircraft it sells, there or later (checked on the built rows,
        # 21 Oct 2026).
        spec = self.specs["sest-red-line"]
        rl06 = next(m for m in spec["MISSIONS"] if self.md.code_of(m) == "RL06")
        self.assertEqual([self.md.code_of(m) for m in spec["MISSIONS"]
                          if self.md._when(m) > self.md._when(rl06)], [])
        self.assertEqual({r.split("|")[1] for r in rl06["window"]["flights"]}, {"Ship's Flight"})
        fixed = [e["unit"] for e in spec["ROSTER"] if bp.unit_type(e["unit"]) == "Aircraft"]
        self.assertEqual(sorted(fixed), ["plaaf_kj-500", "plan_j-15", "plan_j-15d", "plan_y-9fq"])
        self.assertLessEqual(set(fixed), set(rl06["window"]["allow"]))
        situation = self.built("sest-red-line")["RL06"]
        self.assertIn("no operation follows this one: a fixed-wing aircraft allocated here "
                      "will not fly.", self.key(situation, "TaskForceModeBuilderSituation_en"))

    def test_the_twins_offer_is_sold_from_the_opening(self):
        # The twins sold, at every window, the campaign's own roster and the
        # fleet its commander calls on, every priced variant. Derived here
        # from those two lists, that offer holds every unit and variant the
        # twins' built rosters sold at 9035f291 (304 Southern Watch, 261
        # Southern Reach and 23 Red Line pairs, checked 21 Oct 2026) and
        # more - the aircraft usable_allied dropped, the escort hulls the 20
        # Oct reserve had taken off. Each pair is on sale at every window
        # from the opening, or its class is in the coverage report's record
        # of what is not sold, with the reason, or the hull is one a mission
        # places.
        placed = {(u["type"], u.get("variant", "Variant1"))
                  for spec in self.specs.values() for m in spec["MISSIONS"]
                  if m["group"] != "dispatch" for u in m["units"]}
        for slug in self.OPENS:
            spec, built = self.specs[slug], self.built(slug)
            nation = re.search(r"^CommanderNations=(.+)$", spec["COMMANDER"],
                               re.M).group(1).strip()
            own = [e for e in spec["ROSTER"] if e["unit"] not in spec["RESERVE_OPENS"]]
            fleet = self.af.FOR_NATION[nation]
            left = AlliedReserve.not_sold(self, slug)
            offers = [self.offer(self.key(built[self.md.code_of(m)],
                                          "TaskForceModeAllowedRosterUnits"))
                      for m in spec["MISSIONS"] if self.is_open(slug, m)]
            self.assertTrue(offers, slug)
            self.assertEqual(len({frozenset(o) for o in offers}), 1, slug)
            counts = collections.Counter()
            for e in own + fleet:
                for pick in e["picks"]:
                    if (e["unit"], pick) in offers[0]:
                        counts["sold"] += 1
                    elif e["unit"] in left:
                        self.assertTrue(left[e["unit"]].startswith(
                            (AlliedReserve.PLACED,) + AlliedReserve.AIR_REASONS),
                            (slug, e["unit"]))
                        counts["class left out"] += 1
                    else:
                        self.assertIn((e["unit"], pick), placed, (slug, e["unit"], pick))
                        counts["hull placed"] += 1
            self.assertGreater(counts["sold"], 0, slug)
            # The campaign's own roster is sold whole, every variant.
            self.assertLessEqual({(e["unit"], p) for e in own for p in e["picks"]}, offers[0],
                                 slug)

    def test_sulu_line_sells_every_unit_at_some_window(self):
        # No reserve and no opening: its twin's only difference was its own
        # roster from the first window, and the story sells all of it, every
        # variant, at Service at Sea and The Aborlan Battery.
        spec, built = self.specs["sest-sulu-line"], self.built("sest-sulu-line")
        on_sale = set()
        for sec in built.values():
            line = self.key(sec, "TaskForceModeAllowedRosterUnits")
            if line:
                on_sale |= self.offer(line)
            self.assertNotIn(self.LEAD, self.key(sec, "TaskForceModeBuilderSituation_en") or "")
        self.assertEqual({(e["unit"], p) for e in spec["ROSTER"] for p in e["picks"]}, on_sale)
        self.assertNotIn("RESERVE_OPENS", spec)


class SuluOpenAllocation(unittest.TestCase):
    """Sulu Line's Open Allocation twin, built: its supply ships only where
    the story sells them, and no allied-fleet sentence (20 Oct 2026). Built
    into a temporary folder from the shipped campaign (built_twin), as no
    twin ships since 21 Oct 2026."""

    @classmethod
    def setUpClass(cls):
        cls.tmp = Path(tempfile.mkdtemp())
        cls.built = built_twin("sest-sulu-line", cls.tmp) is not None

    @classmethod
    def tearDownClass(cls):
        shutil.rmtree(cls.tmp, ignore_errors=True)

    def setUp(self):
        if not self.built:
            self.skipTest("pack not built")

    def sections(self, slug):
        text = (self.tmp / "campaigns" / slug / "campaign.ini").read_text(encoding="utf-8")
        return {s.split("\n", 1)[0].split("]")[0] + "]": s for s in re.split(r"\n(?=\[)", text)}

    @staticmethod
    def sold(sec):
        allow = re.search(r"^TaskForceModeAllowedRosterUnits=(.*)$", sec, re.M)
        return {e.split(",")[0] for e in allow.group(1).split("|")} if allow else None

    def test_supply_ships_are_sold_only_where_the_story_sells_them(self):
        spec = next(s for s in bp.campaign_specs() if s["SLUG"] == "sest-sulu-line")
        hold = set(spec["OPEN_HOLD"])
        self.assertEqual(hold, {"phl_lpd_tarlac", "tha_aor_chula", "civ_ms_c8"})
        base, twin = self.sections("sest-sulu-line"), self.sections("sest-sulu-line-open")
        windows = 0
        for head, sec in base.items():
            if self.sold(sec) is None:
                continue
            windows += 1
            self.assertEqual(self.sold(twin[head]) & hold, self.sold(sec) & hold, head)
        self.assertEqual(windows, 4)
        # The two shipped leaks: the C8 at The Island Road, every supply ship
        # at Fire Mission Jolo.
        self.assertNotIn("civ_ms_c8", self.sold(twin["[Mission2]"]))
        self.assertEqual(self.sold(twin["[Mission5]"]) & hold, set())
        self.assertIn(bp.OPEN_NOTE_HELD, twin["[Mission5]"])

    def test_the_description_names_no_allied_fleet(self):
        description = re.search(r"^Description=(.*)$", self.sections("sest-sulu-line-open")
                                ["[Language_en]"], re.M).group(1)
        self.assertTrue(description.startswith(bp.OPEN_BLURB_HELD))
        self.assertNotIn("allied fleet", description)


class ServiceAtSea(unittest.TestCase):
    """Sulu Line's charter (owner's decision Q8, 20 Oct 2026): her loss is a
    failed objective, not the end of the mission, so a won Service at Sea
    can leave The Aborlan Battery without her; the rearm is the transfer
    alongside, and no variable is set for one."""

    def setUp(self):
        sl = next(s for s in bp.campaign_specs() if s["SLUG"] == "sest-sulu-line")
        self.missions = {m["code"]: m for m in sl["MISSIONS"]}

    def test_the_charter_is_scored_not_fatal(self):
        m = self.missions["SL04"]
        self.assertFalse([f for f in m.get("fatal", []) if f["objective"] == "Charter"])
        self.assertEqual(m["resolve"]["Charter"], ("protect", "charter#1"))
        self.assertEqual(m["victory"]["station"], "screen#1")
        self.assertNotIn("sets", m["victory"]["after"])
        self.assertEqual(m["declares"], ["SL04SupplierLost"])
        reader = self.missions["SL06"]
        self.assertIn(("SL04SupplierLost", "IsFalse"),
                      [u.get("spawn_if") for u in reader["units"]])

    def test_the_okean_says_what_loses_it(self):
        m = self.missions["SL03A"]
        self.assertFalse(m.get("fatal"))
        self.assertIn("lost both its ships", m["lose"])


class SouthernWatchReveals(unittest.TestCase):
    """The Quiet Passenger reads both of its side operations: Paper Trail's
    datum on the passenger and Southern Cross's on the submarine. From 18 to
    20 Oct 2026 the second was assigned over the first."""

    def test_both_reveals_are_in_the_mission(self):
        sw = bp.campaign_specs()[0]
        m = next(m for m in sw["MISSIONS"] if m["num"] == "04" and m["group"] == "core")
        self.assertEqual([r["variable"] for r in m["reveal_if"]],
                         ["O5ReceiverNamed", "O2KiwiPicture"])

    def test_both_reveals_are_built(self):
        ini = (bp.ROOT / "integration" / "campaign" / "SEST_Campaign" / "campaigns" /
               "sest-southern-watch" / "missions" / "Southern Watch 04 - The Quiet Passenger.ini")
        if not ini.is_file():
            self.skipTest("pack not built")
        text = ini.read_text(encoding="utf-8")
        for var in ("O5ReceiverNamed", "O2KiwiPicture"):
            self.assertIn(f"#Reveal from {var}\n", text)
            self.assertIn(f"Condition_Condition1_Variable={var}\n", text)


class CampaignVariables(unittest.TestCase):
    """Pack-wide: every campaign variable a mission reads is declared by one
    that writes it, and every one declared is read. Sulu Line declared
    SL04ServiceHeld and nothing read it; Southern Watch wrote O5ReceiverNamed
    for The Quiet Passenger, which had stopped reading it."""

    @staticmethod
    def audit(spec):
        """(declared, written, read) - the variable names in the spec."""
        declared, written, read = set(), set(), set()
        for m in spec["MISSIONS"]:
            declared |= set(m.get("declares", []))
            victory = m.get("victory", {})
            for stage in (victory, victory.get("after") or {}):
                if stage.get("sets"):
                    written.add(stage["sets"])
            written |= {loss["sets"] for loss in m.get("support_loss", []) if loss.get("sets")}
            written |= {flag["name"] for flag in m.get("flags", [])}
            written |= {how[3] for how in m.get("resolve", {}).values()
                        if isinstance(how, tuple) and how[0] == "classify"
                        and len(how) > 3 and how[3]}
            read |= {r["variable"] for r in m.get("reveal_if", [])}
            read |= {u["spawn_if"][0] for u in m["units"] if u.get("spawn_if")}
            if m.get("window", {}).get("rearm_if"):
                read.add(m["window"]["rearm_if"][0])
            # An event's report (mission_events.py) writes its variable;
            # check() declares it at build time.
            sets = {ev["sets"] for ev in m.get("events", []) if ev.get("sets")}
            declared |= sets
            written |= sets
        # The Situation screen's intelligence picture (campaign_intel.py)
        # reads the variables its INTEL table raises entries on.
        for _label, _uid, _start, raises in (spec.get("INTEL") or {}).get("rows", []):
            read |= {var for _level, var in raises}
        return declared, written, read

    def test_every_variable_read_is_declared_and_every_declared_variable_is_read(self):
        for spec in bp.campaign_specs():
            declared, written, read = self.audit(spec)
            self.assertEqual(sorted(read - declared), [], f"{spec['SLUG']}: read, never declared")
            self.assertEqual(sorted(declared - read), [], f"{spec['SLUG']}: declared, never read")
            self.assertEqual(written, declared, spec["SLUG"])

    def test_the_built_campaigns_agree(self):
        # The same rule on the built bytes, every key that reads or writes
        # one: SpawnByVariableAND, a VariableCheck condition and the window's
        # TaskForceModeRearmByVariableAND read; [CampaignVariables] declares;
        # Action_VariableSet writes.
        pack = bp.ROOT / "integration" / "campaign" / "SEST_Campaign" / "campaigns"
        if not pack.is_dir():
            self.skipTest("pack not built")
        checked = 0
        for spec in bp.campaign_specs():
            camp = pack / spec["SLUG"]
            declared, written, read = set(), set(), set()
            spine = (camp / "campaign.ini").read_text(encoding="utf-8")
            read |= set(re.findall(r"^TaskForceModeRearmByVariableAND=([^,\n]+),", spine, re.M))
            # sest_intel.ini (campaign_intel.py): each entry's Level:Variable
            # raises are reads, done by SEST Runtime between missions.
            intel = camp / "sest_intel.ini"
            if intel.is_file():
                read |= set(re.findall(r"(?:Class|Known):(\w+)",
                                       intel.read_text(encoding="utf-8")))
            for ini in camp.glob("missions/*.ini"):
                text = ini.read_text(encoding="utf-8")
                block = re.search(r"^\[CampaignVariables\]\n(.*?)(?:\n\n|\Z)", text, re.M | re.S)
                if block:
                    declared |= set(re.findall(r"^([^=\n]+)=False$", block.group(1), re.M))
                written |= set(re.findall(r"^Action_VariableSet=([^,\n]+),True$", text, re.M))
                read |= set(re.findall(r"^SpawnByVariableAND=([^,\n]+),", text, re.M))
                read |= set(re.findall(r"^Condition_Condition\d+_Variable=(\S+)$", text, re.M))
            self.assertEqual(sorted(read - declared), [], spec["SLUG"])
            self.assertEqual(sorted(declared - read), [], spec["SLUG"])
            self.assertEqual(written, declared, spec["SLUG"])
            checked += len(declared)
        self.assertGreater(checked, 30)


class RedSidePresentation(unittest.TestCase):
    """What a briefing and the Situation window give away (20 Oct 2026).
    recognise=False keeps a unit's photograph out of the briefing and
    orbat=False keeps it out of the Situation window; a red class every
    hull of which a `spare` resolver names is labelled as protected."""

    PACK = bp.ROOT / "integration" / "campaign" / "SEST_Campaign" / "campaigns"

    def test_recognise_false_leaves_the_photo_out(self):
        cat = bp.gallery_catalogue()
        if not cat:
            self.skipTest("no gallery source in this checkout")
        a, b = sorted(cat)[:2]
        picked = bp.recognition({"units": [
            {"side": "red", "type": a, "recognise": False},
            {"side": "red", "type": b}]})
        self.assertEqual([p[1]["unit_id"].lower() for p in picked], [b])

    def test_a_class_is_protected_only_when_every_hull_of_it_is_spared(self):
        mission = {"units": [
            U("red", "m", "usn_p8", "patrol"),
            U("red", "m", "plan_type_054a_p5", "group"),
            U("red", "m", "plan_type_054a_p5", "group"),
            U("red", "m", "plan_type_056a", "group"),
            U("neutral", "m", "civ_ms_roro_b", "ferry")],
            "resolve": {"Restraint": ("spare", "patrol", "group#2", "ferry"),
                        "Corvette": ("spare", "group#3")}}
        self.assertEqual(bp.protected_classes(mission),
                         {"usn_p8": "Protected - do not engage",
                          "plan_type_056a": "Protected - do not engage"})
        entry = {"unit_id": "usn_p8", "label": "P-8A Poseidon", "mapping_status": "exact"}
        asset = {"label": "P-8A", "asset_id": "p8a"}
        saved = bp.photo_credit
        bp.photo_credit = lambda asset: "Photo: test"
        try:
            xml = bp.recognition_xml([("s", entry, asset, "red")],
                                     {"usn_p8": "Protected - do not engage"})
            self.assertIn("Protected - do not engage. Photo: test", xml)
            self.assertNotIn("Expected opposition", xml)
            self.assertIn("Expected opposition", bp.recognition_xml([("s", entry, asset, "red")]))
        finally:
            bp.photo_credit = saved

    def test_a_lifted_restraint_is_do_not_fire_first(self):
        # TS11A's shape: Restraint lifts on the frigate's fire-control lock,
        # after which the mission clears the player to engage her and her
        # helicopter, so "do not engage" under their photos was false. A hull
        # an unlifted restraint also names stays protected, and a class
        # whose hulls are under different rules keeps the plain label.
        mission = {"units": [
            U("red", "m", "plan_type_054a_p5", "frigate"),
            U("red", "m", "plan_z-9c", "helo"),
            U("red", "m", "usn_p8", "patrol"),
            U("red", "m", "plan_type_056a", "group"),
            U("red", "m", "plan_type_056a", "group")],
            "resolve": {"Restraint": ("spare", "frigate", "helo", "patrol", "group#1"),
                        "Umpire": ("spare", "patrol", "group#2")},
            "lift": [dict(objective="Restraint", units=["frigate"])]}
        self.assertEqual(bp.protected_classes(mission),
                         {"plan_type_054a_p5": "Opposition - do not fire first",
                          "plan_z-9c": "Opposition - do not fire first",
                          "usn_p8": "Protected - do not engage"})

    def test_twelve_mile_line_says_do_not_fire_first(self):
        brief = (self.PACK / "sest-southern-reach" / "missions" /
                 "Tasman Shield 11A - The Twelve-Mile Line_briefing" / "BriefingText_en.xml")
        if not brief.is_file():
            self.skipTest("pack not built")
        text = brief.read_text(encoding="utf-8")
        # the 054A and the Z-9C; the corvette is under the player's protection, blue
        self.assertEqual(text.count("Protected - do not engage"), 0)
        self.assertEqual(text.count("Opposition - do not fire first. "), 2)

    def test_an_unlisted_unit_is_not_in_the_order_of_battle(self):
        missions = [dict(key="m", group="core", red_nation="Australia",
                         _unlisted={"Taskforce2Submarine1"})]
        placed = {"Taskforce2Submarine": [
            ("Taskforce2Submarine1", {"Type": "ran_ssg_collins", "VariantReference": "Variant3"},
             None, False)],
            "Taskforce2Aircraft": [
            ("Taskforce2Aircraft1", {"Type": "usn_p8", "SquadronReference": "Squadron3"},
             None, False)]}
        text = bp.enemy_roster_ini(missions, {"m": placed})
        self.assertNotIn("ran_ssg_collins", text)
        self.assertIn("usn_p8=Squadron3,1", text)

    def test_red_lines_boats_are_puzzles_in_the_built_campaign(self):
        rl = self.PACK / "sest-red-line"
        if not (rl / "enemy_theater_roster.ini").is_file():
            self.skipTest("pack not built")
        roster = (rl / "enemy_theater_roster.ini").read_text(encoding="utf-8")
        self.assertNotIn("SubmarinesPersistent_USN", roster)
        self.assertNotIn("ran_ssg_collins", roster)
        brief = (rl / "missions" / "Red Line 02 - Routes They Can See_briefing" /
                 "BriefingText_en.xml").read_text(encoding="utf-8")
        self.assertNotIn("Virginia", brief)
        self.assertIn("protected non-belligerent", brief)
        brief = (rl / "missions" / "Red Line 01 - Trailing Contact_briefing" /
                 "BriefingText_en.xml").read_text(encoding="utf-8")
        self.assertNotIn("Collins", brief)
        # ALPHA is the one Collins hull no other mission places.
        rl01 = (rl / "missions" / "Red Line 01 - Trailing Contact.ini").read_text(encoding="utf-8")
        self.assertIn("Type=ran_ssg_collins\nVariantReference=Variant3\n", rl01)

    def test_red_lines_civilians_fly_no_russian_flag(self):
        rl = self.PACK / "sest-red-line" / "missions"
        if not rl.is_dir():
            self.skipTest("pack not built")
        for ini in sorted(rl.glob("*.ini")):
            for block in re.split(r"\n(?=\[)", ini.read_text(encoding="utf-8")):
                if block.startswith("[Neutral"):
                    self.assertNotIn("\nNation=Russia", block, ini.name)

    def test_red_lines_reports_name_no_one(self):
        import mission_depth
        # Every Red Line report, the side operations' with the rest.
        codes = sorted(c for c in mission_depth.REPORTS if c.startswith("RL"))
        self.assertEqual(len(codes), 9)
        for code in codes:
            speaker = mission_depth.REPORTS[code].split(":", 1)[0]
            for name in ("LI", "CHEN"):
                self.assertNotIn(name, speaker.split(), code)
        self.assertNotIn("ceasefire", mission_depth.REPORTS["RL02"])
        self.assertNotIn("snorkel", mission_depth.REPORTS["RL05"])
        for code in ("SL01", "SL05", "SL07"):
            self.assertTrue(mission_depth.REPORTS[code].startswith("MANALO:"), code)


class RedLineReleaseTerms(unittest.TestCase):
    """Red Line text fixes of 10 Nov 2026 (step 1 of the builder-grammar
    design): briefs that state the release terms the victory triggers test,
    RL04's withdrawal as the five-mile circle it is, victory-required
    objectives flagged Main and labelled "Also required" (not "Required",
    which made the primary lines beside them read as optional), and RLC1's
    one-mile race. Victory logic is unchanged."""

    PACK = bp.ROOT / "integration" / "campaign" / "SEST_Campaign" / "campaigns" / "sest-red-line"

    def setUp(self):
        rl = next(s for s in bp.campaign_specs() if s["SLUG"] == "sest-red-line")
        self.m = {m["code"]: m for m in rl["MISSIONS"]}

    def brief(self, code):
        b = self.m[code]["brief"]
        return " ".join(b) if isinstance(b, (tuple, list)) else b

    def test_minute_gates_are_in_the_briefs(self):
        # Every term of every way to win, any_of paths' own minutes included
        # (RL03's Disengage opens at eighteen, step 3).
        # All six combat exits (the ones that wait for no incoming weapon):
        # RL01 and RLO2's terms were added to their briefs on 10 Nov 2026.
        exits = [c for c, m in self.m.items()
                 if {"kind": "no_incoming"} in m["victory"].get("also", [])]
        self.assertEqual(sorted(exits), ["RL01", "RL02", "RL03", "RL04", "RL06", "RLO2"])
        for code, radius in (("RL01", "three"), ("RL02", "two"), ("RL03", "eight"),
                             ("RL04", "five"), ("RL06", "four"), ("RLO2", "ten")):
            v, brief = self.m[code]["victory"], self.brief(code)
            terms = (bp.victory_terms(v) + ([v["after"]] if v.get("after") else [])
                     + [p for p in v.get("any_of", []) if p.get("after_minutes")])
            with self.subTest(mission=code):
                self.assertIn(f"within {radius} miles", brief)
                self.assertEqual(bp.number_words(v["radius"]), radius)
                for term in terms:
                    if "after_minutes" in term:
                        self.assertIn(f"minute {bp.number_words(term['after_minutes'])}", brief)
                    if term.get("kind") == "no_incoming":
                        self.assertIn("no incoming weapon", brief)
        self.assertIn("(within eight miles of it)", self.brief("RL06"))
        # The stage is the circle AND Time=480, so it passes whenever the
        # screen is there at or after minute eight, not only at minute eight.
        self.assertIn("at or after minute eight", self.brief("RL06"))
        self.assertNotIn("has been on the decoy station", self.brief("RL06"))
        self.assertEqual(self.m["RL06"]["victory"]["after"]["radius"], 8)

    def test_the_withdrawal_is_a_circle(self):
        m = self.m["RL04"]
        v = m["victory"]
        self.assertEqual((v["radius"], v["min_units"], v["units"]), (5, 2, ["group#1", "group#2"]))
        self.assertIn("within five miles of the withdrawal point", self.brief("RL04"))
        for text in [self.brief("RL04"), m["win"], m["timeout"]] + [t for _o, t, _s in m["objectives"]]:
            self.assertNotRegex(text, r"\bthe line\b")
        self.assertIn("MERIDIAN HARMONY is sunk or has hove to", self.brief("RL04"))
        self.assertTrue(any(t.get("kind") == "destroyed" and t["units"] == ["spoiler"]
                            for t in bp.victory_terms(v)))
        # The first ship in is told the whole release term, and the timeout
        # names every term that can be missing, not only the circle.
        first_in = next(e for e in m["progress"] if e["name"] == "FirstIn")
        self.assertIn("MERIDIAN HARMONY is sunk or has hove to", first_in["intel"])
        self.assertNotIn("is stopped", first_in["intel"])
        self.assertIn("LIAONING and HULUNHU are not both inside the circle", m["timeout"])
        self.assertIn("MERIDIAN HARMONY is neither sunk nor hove to", m["timeout"])

    def test_rl03s_disengage_radius_is_in_the_words(self):
        # The Disengage circle is the F-35s' AIM-120C7 reach as the builder
        # derives it (70 NM, the winning pack copy): the brief and the
        # Dragon Eye report state that figure, measured from the centre.
        words = bp.number_words(math.ceil(bp.air_reach("raaf_f-35a", "AirToAir")))
        self.assertEqual(words, "seventy")
        self.assertIn(f"within {words} miles of the box's centre", self.brief("RL03"))
        eye = next(e for e in self.m["RL03"]["progress"] if e["name"] == "EyeHome")
        self.assertIn(f"within {words} miles of the box's centre", eye["intel"])
        self.assertIn("from minute nine", eye["intel"])
        self.assertIn("from minute eighteen", eye["intel"])

    def test_required_objectives_say_so(self):
        for code, oid in (("RL01", "Raiders"), ("RL04", "Spoiler"), ("RL06", "Qship")):
            m = self.m[code]
            text, spec = next((t, s) for o, t, s in m["objectives"] if o == oid)
            with self.subTest(mission=code, objective=oid):
                self.assertIn("Main", spec.split(",")[3:])
                self.assertTrue(text.startswith("Also required: "), text)
                # Required because every way to win needs it: destroyed, or
                # (RL04's HoveTo path) the turn_back that completes it.
                self.assertEqual(set(bp.required_objectives(m, {s: [s] for s in m["stations"]})),
                                 {oid})
                ini = next(self.PACK.glob(f"missions/Red Line {m['num']} - *.ini"), None)
                if ini is None:
                    self.skipTest("pack not built")
                self.assertIn(f"\n{oid}={spec}\n", ini.read_text(encoding="utf-8"))
        # RL03's intercept also breaks without a kill (the Disengage path,
        # step 3), so Fighters is a bonus again and says how it helps.
        text, spec = next((t, s) for o, t, s in self.m["RL03"]["objectives"] if o == "Fighters")
        self.assertEqual(spec, "20,0,None")
        self.assertNotIn("required", text.lower())
        # No objective anywhere in the campaign keeps the bare prefix.
        for code, m in self.m.items():
            for oid, text, _spec in m["objectives"]:
                self.assertFalse(text.startswith("Required:"), (code, oid))
        # RL04's coaster is sunk or hove to (step 4), and the line says both.
        spoiler = next(t for o, t, _s in self.m["RL04"]["objectives"] if o == "Spoiler")
        self.assertEqual(spoiler, "Also required: stop Meridian Harmony before she clears the "
                                  "screen, by sinking her or closing her until she heaves to")

    def test_the_patrol_vessels_mile_is_stated(self):
        m = self.m["RLC1"]
        denied = m["denied"][0]
        self.assertEqual(denied["radius"], 1)
        self.assertEqual(m["victory"]["after"]["radius"], 0.3)
        pilot = next(t for o, t, _s in m["objectives"] if o == "Pilot")
        for text in (self.brief("RLC1"), pilot, denied["message"]):
            self.assertIn("within a mile", text)
        self.assertIn("within three cables of the raft", pilot)
        self.assertNotIn("alongside him first", self.brief("RLC1"))
        self.assertNotIn("alongside\n", self.brief("RLC1"))


class RedLineVictoryPaths(unittest.TestCase):
    """The built missions' any_of paths (steps 3 and 4 of the builder-grammar
    design), read from the pack."""

    PACK = RedLineReleaseTerms.PACK

    def mission(self, num):
        ini = next(self.PACK.glob(f"missions/Red Line {num} - *.ini"), None)
        if ini is None:
            self.skipTest("pack not built")
        text = ini.read_text(encoding="utf-8")
        return text, coverage_check.blocks(text), _trigger_numbers(text)

    def test_rl03_breaks_the_intercept_either_way(self):
        _text, parsed, n = self.mission("03")
        intercept = parsed[f"Trigger{n['Objective met']}"]
        disengage = parsed[f"Trigger{n['Objective met: Disengage']}"]
        self.assertEqual(parsed[f"Trigger{n['Opens at minute 18: Disengage']}"]
                         ["Condition_Condition1_Time"], "1080")
        refresh = parsed[f"Trigger{n['Refresh: Disengage']}"]
        self.assertEqual(refresh["Condition_Condition1_Time"], "5")
        self.assertEqual(refresh["Action_ReactivateTriggers"],
                         f"Trigger{n['Objective met: Disengage']},Trigger{n['Refresh: Disengage']}")
        # Neither F-35 down: after a kill only the Intercept path can win,
        # so the two are never met in one tick.
        self.assertEqual(disengage["ConditionsCompleted"],
                         "<Condition1> AND <Condition2> AND NOT <Condition3> AND NOT <Condition4>")
        self.assertEqual(disengage["Condition_Condition4_Type"], "UnitDestroyed")
        self.assertEqual(disengage["Condition_Condition4_Units"],
                         intercept["Condition_Condition3_Units"])
        self.assertEqual(disengage["Condition_Condition4_MinimumUnits"], "1")
        self.assertEqual(disengage["Condition_Condition3_AreaRadiusNM"], "70")
        # The radius is the builder's AIM-120C7 reach, and the brief and the
        # report say it in words.
        self.assertEqual(int(disengage["Condition_Condition3_AreaRadiusNM"]),
                         math.ceil(bp.air_reach("raaf_f-35a", "AirToAir")))
        # A win ends the report on Dragon Eye, which is written after both.
        for name in ("Objective met", "Objective met: Disengage"):
            with self.subTest(name=name):
                self.assertIn(f"Trigger{n['Progress: EyeHome']}",
                              parsed[f"Trigger{n[name]}"]["Action_DisableTriggers"].split(","))
                self.assertLess(n[name], n["Progress: EyeHome"])
        self.assertEqual(disengage["Condition_Condition3_Taskforce"], "Taskforce2")
        self.assertNotIn("Fighters", disengage["Action_ObjectivesCompleted"].split(","))
        self.assertNotIn("Fighters", intercept["Action_ObjectivesCompleted"].split(","))
        for lines in (intercept, disengage):
            self.assertEqual(lines["Action_EnableTriggers"], "Trigger1")
            self.assertEqual(lines["Condition_Condition2_Type"], "NoIncomingWeapons")


    def test_rl04_stops_the_coaster_sunk_or_hove_to(self):
        _text, parsed, n = self.mission("04")
        challenges = sorted((v for k, v in n.items() if k.startswith("Challenge HeaveTo ")))
        self.assertGreaterEqual(len(challenges), 2)
        turn = parsed[f"Trigger{n['Turns back: HeaveTo']}"]
        self.assertEqual(turn["Action_UnitTransferToTaskforce"], "Neutral")
        self.assertEqual(turn["Action_UnitTelegraph"], "2")
        off = turn["Action_DisableTriggers"].split(",")
        for name in ("Spoiler denied", "Objective met", "Spoiler met"):
            self.assertIn(f"Trigger{n[name]}", off)
        self.assertEqual(off[:len(challenges)], [f"Trigger{c}" for c in challenges])
        # The chain runs along her route to the edge of the circle where she
        # clears the screen: the last challenge is within a step of it.
        denied = parsed[f"Trigger{n['Spoiler denied']}"]
        dx, _y, dz = map(float, denied["Condition_Condition1_PositionNM"].split(","))
        last = parsed[f"Trigger{challenges[-1]}"]
        x, _y, z = map(float, last["Condition_Condition1_PositionNM"].split(","))
        edge = math.hypot(x - dx, z - dz) - float(denied["Condition_Condition1_AreaRadiusNM"])
        self.assertTrue(0 <= edge <= bp.TRACK_STEP_NM, edge)
        lost = parsed[f"Trigger{n['HeaveTo sunk after turning']}"]
        self.assertEqual(lost["Action_ObjectivesFailed"], "Restraint")
        # Sunk before she turns: 'Spoiler met' switches off every challenge
        # and the turn-back, so no challenge can turn the wreck Neutral.
        sunk = parsed[f"Trigger{n['Spoiler met']}"]
        self.assertEqual(sunk["Condition_Condition1_Type"], "UnitDestroyed")
        self.assertEqual(sunk["Condition_Condition1_Units"], lost["Condition_Condition1_Units"])
        off = sunk["Action_DisableTriggers"].split(",")
        for c in challenges + [n["Turns back: HeaveTo"]]:
            self.assertIn(f"Trigger{c}", off)
        self.assertLess(n["Spoiler met"], challenges[0])
        # The other side's text for the HoveTo path is the HoveTo path's.
        hove = parsed[f"Trigger{n['Objective met: HoveTo']}"]
        self.assertEqual(hove["Action_Taskforce2_Message"], "PathHoveToTaskforce2DefeatMessage")


    def test_progress_reports_only_report(self):
        rl = next(s for s in bp.campaign_specs() if s["SLUG"] == "sest-red-line")
        names = {m["code"]: [e["name"] for e in m.get("progress", [])] for m in rl["MISSIONS"]}
        self.assertEqual({c: v for c, v in names.items() if v},
                         {"RL02": ["Closing"], "RL03": ["EyeHome"],
                          "RL04": ["Halfway", "FirstIn", "Running"], "RL06": ["TenderIn"]})
        for num in ("02", "03", "04", "06"):
            _text, parsed, n = self.mission(num)
            reports = [parsed[f"Trigger{v}"] for k, v in n.items() if k.startswith("Progress: ")]
            self.assertTrue(reports, num)
            for keys in reports:
                self.assertEqual(keys["Condition_Condition1_AreaDisplaySide"], "None")
                self.assertEqual(sorted(k for k in keys if k.startswith("Action_")),
                                 ["Action_Taskforce1_Intel"])


class RedLineSideOperations(unittest.TestCase):
    """Red Line's step RL-1 (campaign-upgrade-plan.md section 4.2, 20 Oct
    2026): two optionals flown by the enclave field's own aircraft and a
    contingency for the screen's detachment - Datum read by the next core
    mission, The Ships from the North's read held (21 Oct 2026), the
    contingency a race of its own - on days neither coalition campaign
    flies, with no hull a coalition mission can own or lose first."""

    PACK = bp.ROOT / "integration" / "campaign" / "SEST_Campaign" / "campaigns"

    def setUp(self):
        self.specs = bp.campaign_specs()
        self.rl = next(s for s in self.specs if s["SLUG"] == "sest-red-line")
        self.missions = {m["code"]: m for m in self.rl["MISSIONS"]}

    def test_the_shape(self):
        groups = collections.Counter(m["group"] for m in self.rl["MISSIONS"])
        self.assertEqual(groups, {"core": 6, "optional": 2, "contingency": 1})
        self.assertEqual(len(self.rl["EVENTS"]), 8)
        for code, closer in (("RLO1", "Routes They Can See"),
                             ("RLO2", "The Other Picture"),
                             ("RLC1", "The Order to Withdraw")):
            self.assertEqual(self.missions[code]["expires_after"], closer, code)
        # The optionals are somebody else's aircraft: nothing the player
        # owns sails and no window opens. The contingency is a detachment.
        for code in ("RLO1", "RLO2"):
            self.assertIsNone(self.missions[code]["generation"], code)
            self.assertEqual(self.missions[code]["window"], {}, code)
        self.assertEqual(self.missions["RLC1"]["generation"], "Generated")
        self.assertTrue(self.missions["RLC1"]["window"]["detachment"])
        self.assertFalse(self.missions["RLC1"]["window"].get("rearm"))

    def test_datum_is_read_and_the_ships_from_the_north_is_held(self):
        datum, names = self.missions["RLO1"], self.missions["RLO2"]
        self.assertEqual(datum["victory"]["after"]["sets"], "RLO1GolfDatum")
        # A datum on GOLF for fifteen minutes, as Southern Watch's O2 gives
        # SW04: classifying her is still RL02's own objective.
        golf = self.missions["RL02"]["reveal_if"]
        self.assertEqual([(r["variable"], r["units"], r["level"], r["time"]) for r in golf],
                         [("RLO1GolfDatum", ["red_sub"], "", 900)])
        self.assertIn(("classify", "red_sub", 1), self.missions["RL02"]["resolve"].values())
        # Held (owner, 21 Oct 2026): O2 names both escorts and writes
        # nothing, and RL03 reads nothing, until the Red Line test card's
        # 7.4 shows a reveal at Classify satisfying a UnitClassified stage.
        # RL03 started with both escorts classified (RLO2EscortsNamed) until
        # then; the reveal is restorable from commit 9035f291.
        self.assertEqual(names["victory"]["after"]["units"], ["jmsdf#1", "jmsdf#2"])
        self.assertNotIn("sets", names["victory"]["after"])
        self.assertNotIn("sets", names["victory"])
        self.assertEqual(names["declares"], [])
        self.assertNotIn("reveal_if", self.missions["RL03"])

    def test_red_line_flies_no_day_the_coalition_campaigns_fly(self):
        # Correction X3: no day Southern Watch or Southern Reach flies,
        # optionals and dispatches included. Sulu Line may share a day.
        flown = {m["date"]: f"{s['TITLE']} {m['key']}" for s in self.specs
                 if s["SLUG"] in ("sest-southern-watch", "sest-southern-reach")
                 for m in s["MISSIONS"]}
        for m in self.rl["MISSIONS"]:
            self.assertNotIn(m["date"], flown, f"{m['code']} shares {m['date']} with "
                             f"{flown.get(m['date'])}")

    def test_no_hull_a_coalition_mission_can_own_or_lose_first(self):
        # The bible's rule as corrected on 20 Oct 2026: a coalition warship
        # Red Line places is no hull another standard campaign sells (its
        # roster, the allied reserve included) or places on the player's
        # side before her last Red Line appearance. GOLF was Variant1 until
        # then, the hull Fujian's Shadow can lose on the 23rd.
        last = {}
        for m in self.rl["MISSIONS"]:
            for u in m["units"]:
                if u["side"] != "blue" and bp.unit_type(u["type"]) in ("Vessel", "Submarine") \
                        and bp.is_combat(u["type"]):
                    key = (u["type"], u.get("variant", "Variant1"))
                    last[key] = max(last.get(key, m["date"]), m["date"])
        self.assertIn(("ran_opv_arafura", "Variant4"), last)
        self.assertEqual(last[("usn_ssn_virginia_block2", "Variant6")], (2028, 11, 27))
        for spec in self.specs:
            if spec is self.rl:
                continue
            for e in spec["ROSTER"]:
                for pick in e.get("picks", []):
                    self.assertNotIn((e["unit"], pick), last, f"{spec['TITLE']} sells it")
            for m in spec["MISSIONS"]:
                if m["group"] == "dispatch":
                    continue
                for u in m["units"]:
                    key = (u["type"], u.get("variant", "Variant1"))
                    if u["side"] == "blue" and key in last:
                        self.assertGreater(m["date"], last[key],
                                           f"{spec['TITLE']} {m['key']} places {key}")
        # The Open Allocation twins sold the whole allied fleet unfiltered,
        # JS Maya Variant1 - Red Line's - among it, until 21 Oct 2026. The
        # standard campaigns sell that fleet now through the reserve, whose
        # named-hull filter is pack-wide, so the rosters above are the whole
        # check; what a twin would still add is pinned empty.
        self.assertIn(("jmsdf_ddg_maya", "Variant1"), last)
        on_twins = sorted({(e["unit"], pick) for spec in self.specs
                           if spec is not self.rl
                           for e in spec.get("ALLIED_FLEET", []) for pick in e["picks"]
                           if (e["unit"], pick) in last})
        self.assertEqual(on_twins, [])

    def test_golf_is_one_boat(self):
        golf = {(code, u.get("variant")) for code, m in self.missions.items()
                for u in m["units"] if u.get("name") == "Contact GOLF"}
        # Minnesota SSN-783: usn_ssn_virginia_block2 Variant6 since U.S. Navy
        # 2027 Capabilities retired its usn_ssn_virginia_2027 (20 Nov 2026).
        self.assertEqual(sorted(golf), [("RL02", "Variant6"), ("RL04", "Variant6"),
                                        ("RLO1", "Variant6")])
        # Spared in Datum: sunk there, she could not be in RL02 or RL04.
        self.assertIn("red_sub", self.missions["RLO1"]["fatal"][0]["units"])

    def test_the_pilot_race(self):
        m = self.missions["RLC1"]
        v, stage = m["victory"], m["victory"]["after"]
        pilot = m["stations"]["pilot"]["at"]
        # The held stage needs its pop-up (the builder refuses one without);
        # the win's box is round the raft and wider than the stage's, so the
        # pilot aboard is the win and the patrol vessel arriving after it
        # changes nothing.
        self.assertEqual((stage["kind"], stage["at_unit"]), ("area", "pilot"))
        self.assertTrue(stage["hold_minutes"] and stage["held"])
        self.assertEqual(v["at"], pilot)
        self.assertGreater(v["radius"], stage["radius"])
        self.assertEqual([(d["units"], d["at"]) for d in m["denied"]], [(["opv"], pilot)])
        # The hold needs the ship stopped: crossing the stage's circle
        # through its centre takes the four minutes only at ten knots or
        # less. The first build's mile let an 054A at 30 knots win without
        # slowing (review of 20 Oct 2026).
        self.assertLessEqual(2 * stage["radius"] / (stage["hold_minutes"] / 60.0), 10)
        # And it is a race: the patrol vessel (20 knots at telegraph 4) is
        # at the mile after an 054A at 27 knots has the pilot aboard from
        # the authored start, and before a ship at the builder's 18 has.
        start = bp.nm_between(m["stations"]["frigate"]["at"], pilot) - stage["radius"]
        hers = (bp.nm_between(m["stations"]["opv"]["at"], pilot) - m["denied"][0]["radius"]) / 20
        self.assertLess(start / 27 + stage["hold_minutes"] / 60.0, hers)
        self.assertGreater(start / 18 + stage["hold_minutes"] / 60.0, hers)
        opv = next(u for u in m["units"] if u["station"] == "opv")
        self.assertEqual((opv["type"], opv["variant"], opv["weapons"]),
                         ("ran_opv_arafura", "Variant4", "Hold"))
        self.assertEqual(m["fatal"][0]["units"], ["opv", "red_air"])

    def test_the_pages_are_from_this_side(self):
        for e in self.rl["EVENTS"]:
            form = e.get("form", "press")
            self.assertIn(form, ("signal", "log", "intsum"), e["file"])
            if form in ("signal", "log") and e.get("note"):
                # Never the coalition analyst's or a merchant master's box.
                self.assertIn(e.get("note_label"), ("COMMANDER'S NOTE", "FILE NOTE"),
                              e["file"])
            if form == "log":
                self.assertNotEqual(e.get("master_label", "MASTER"), "MASTER", e["file"])
            if form == "intsum":
                self.assertNotIn("COALITION", e["marking"], e["file"])
        befores = [e.get("before") for e in self.rl["EVENTS"][1:-1]]
        for key in ("Datum", "The Ships from the North", "Pilot in the Water"):
            self.assertIn(key, befores)

    def test_the_built_spine(self):
        ini = self.PACK / "sest-red-line" / "campaign.ini"
        if not ini.is_file():
            self.skipTest("pack not built")
        text = ini.read_text(encoding="utf-8")
        self.assertIn("NumberOfMissions=17\n", text)
        self.assertIn("Length=6\n", text)
        index = {name: int(n) for n, name in
                 re.findall(r"^\[Mission(\d+)\]  #RL\w+ (.+)$", text, re.M)}
        for side, closer in (("Datum", "Routes They Can See"),
                             ("The Ships from the North", "The Other Picture"),
                             ("Pilot in the Water", "The Order to Withdraw")):
            section = re.search(rf"^\[Mission{index[side]}\].*?(?=^\[Mission|\Z)", text,
                                re.M | re.S).group(0)
            self.assertIn(f"ExpiresAfterMissionComplete={index[closer]}\n", section, side)


class RevealBeforeClassify(unittest.TestCase):
    """A campaign variable's reveal at Classify or Identify must not land on
    a unit a classify stage of the reading mission names (21 Oct 2026).
    Nothing has shown that the reveal counts for that stage's
    UnitClassified, and if it does not, the unit is classified already and
    can never be classified again: the mission cannot be won by a player who
    won the one before. RL03's reveal on RLO2EscortsNamed had that shape and
    is held (Red Line test card 7.4)."""

    # The in-pack proof of the shape, on optional objectives only, so
    # neither mission becomes unwinnable if the answer is no: TS03's Tender
    # after TS01 (Southern Reach test card 3.10) and SL03A's Identify after
    # Night Market (Sulu Line test card 7.1). Their answer decides whether
    # RL03's reveal comes back. Any other overlap is a decision, made here.
    PROOF = {("TS03", "tender"): "Southern Reach test card 3.10",
             ("SL03A", "okean"): "Sulu Line test card 7.1"}

    @staticmethod
    def refs(units):
        """A unit reference or a list of them, as (station, index) pairs:
        index "" is every unit at the station, as build_pack.refs() reads it."""
        return {tuple(u.partition("#")[::2])
                for u in ([units] if isinstance(units, str) else units)}

    @staticmethod
    def same_unit(a, b):
        return a[0] == b[0] and (not a[1] or not b[1] or a[1] == b[1])

    def test_no_classify_level_reveal_lands_on_a_classify_target(self):
        seen = set()
        for spec in bp.campaign_specs():
            for m in spec["MISSIONS"]:
                code = bp.mission_code(m)
                victory = m.get("victory", {})
                staged = set()
                for stage in (victory, victory.get("after") or {}):
                    if stage.get("kind") == "classify":
                        staged |= self.refs(stage["units"])
                optional = set()
                for how in m.get("resolve", {}).values():
                    if isinstance(how, tuple) and how[0] == "classify":
                        optional |= self.refs(how[1])
                for r in m.get("reveal_if", []):
                    # The builder's default level is Identify; "" is the bare
                    # datum, which reveals a contact and no class.
                    if r.get("level", "Identify") not in ("Classify", "Identify"):
                        continue
                    for ref in self.refs(r["units"]):
                        where = (f"{spec['TITLE']} {code}: {r['variable']} reveals "
                                 f"{'#'.join(filter(None, ref))}")
                        self.assertFalse([s for s in staged if self.same_unit(ref, s)],
                                         where + ", which a classify stage names")
                        if [o for o in optional if self.same_unit(ref, o)]:
                            self.assertIn((code, ref[0]), self.PROOF,
                                          where + ", which a classify objective names")
                            seen.add((code, ref[0]))
        self.assertEqual(seen, set(self.PROOF))


class OpenAllocationRetired(unittest.TestCase):
    """The owner retired the Open Allocation twins from the pack on 21 Oct
    2026, once the allied reserve put allied escorts in the standard
    campaigns, and the same day put what they sold there too: the allied
    fleet (AlliedReserve) and the whole roster from the same windows
    (OpenAllocationStandard). No campaign opts in (spec OPEN_ALLOCATION),
    no twin folder ships, and the pack's Mod Manager entry no longer offers
    one. The machinery stays for a world-wide campaign: OpenAllocation,
    AlliedFleetReview and SuluOpenAllocation build it."""

    DIST = bp.ROOT / "integration" / "dist" / "SEST_Integration"

    def test_no_campaign_opts_in(self):
        self.assertEqual([s["SLUG"] for s in bp.campaign_specs()
                          if s.get("OPEN_ALLOCATION")], [])

    def test_no_twin_folder_ships(self):
        roots = [r for r in (PACK, self.DIST) if (r / "campaigns").is_dir()]
        if not roots:
            self.skipTest("pack not built")
        for root in roots:
            self.assertEqual(sorted(f.name for f in (root / "campaigns").iterdir()
                                    if f.name.endswith(bp.OPEN_SUFFIX)), [], root.name)

    def test_the_mod_manager_entry_offers_no_twin(self):
        infos = [r / "_info.ini" for r in (PACK, self.DIST) if (r / "_info.ini").is_file()]
        if not infos:
            self.skipTest("pack not built")
        for info in infos:
            self.assertNotIn("Open Allocation", info.read_text(encoding="utf-8"),
                             info.parent.name)

    def test_the_gate_refuses_a_twin_nothing_builds(self):
        # A pack synced over an old one keeps its -open folders, and the
        # game lists each as a campaign; check_campaign_coverage refuses
        # one unless its campaign opts in.
        specs = bp.campaign_specs()
        with tempfile.TemporaryDirectory() as d:
            pack = Path(d)
            for spec in specs:
                (pack / "campaigns" / spec["SLUG"]).mkdir(parents=True)
            self.assertEqual(coverage_check.stray_campaigns(pack, specs), [])
            twin = bp.open_slug(specs[0]["SLUG"])
            (pack / "campaigns" / twin).mkdir()
            (pack / "campaigns" / "sest-elsewhere").mkdir()
            found = coverage_check.stray_campaigns(pack, specs)
            self.assertEqual(len(found), 2, found)
            self.assertIn(f"campaigns/{twin}: no campaign builds it - an Open Allocation "
                          "twin, and its campaign does not opt in to one", " ".join(found))
            opted = [dict(s, OPEN_ALLOCATION=True) if s is specs[0] else s for s in specs]
            self.assertEqual(coverage_check.stray_campaigns(pack, opted),
                             ["campaigns/sest-elsewhere: no campaign builds it"])


class RulesPage(unittest.TestCase):
    """The Campaign Rules button opens campaign_rules_en.xml; each campaign's
    page is the stock one with its own passages and thresholds in place."""

    def test_each_page_parses_and_carries_only_its_own_campaign(self):
        import xml.dom.minidom
        for spec in bp.campaign_specs():
            page = bp.campaign_rules(spec)
            xml.dom.minidom.parseString(page.encode("utf-8"))
            self.assertIn(f'Text="{bp._xml_text(spec["TITLE"])} - Task Force Mode"', page)
            for stock in ("Pacific Strike", "Japanese units, for example", "optional side missions",
                          "include their airwing for free"):
                self.assertNotIn(stock, page, f"{spec['SLUG']}: {stock}")

    def test_the_story_page_says_when_the_reserve_is_on_sale(self):
        # Story mode only: the availability line says what is on sale when,
        # and the line after it the catalogue, the prices and the named
        # hulls. Until 21 Oct 2026 the line named the escorts and said no
        # allied aircraft, carrier, amphibious ship or tanker was sold; step
        # 1 of that day said every force allocation from the opening "also
        # sells" the fleet, and step 2 says the opening offers the whole
        # roster with it, the windows before it what the story releases.
        leads = {"sest-southern-watch": "- Force allocations before Weapons Free offer what "
                                        "the story releases. From the force allocation before "
                                        "Weapons Free, every force allocation offers the whole "
                                        "roster and the allied fleet - ",
                 "sest-southern-reach": "- Force allocations before Tasman Crossing offer what "
                                        "the story releases. From the force allocation before "
                                        "Tasman Crossing, every force allocation offers the "
                                        "whole roster and the allied fleet - ",
                 "sest-red-line": "- Every force allocation offers the whole roster and the "
                                  "People's Liberation Army Navy's Type 901 Fuyu fast combat "
                                  "support ship and Type 903A Fuchi replenishment oiler. Some "
                                  "operations still limit what sails."}
        story = ("- Unit availability changes between missions: Task Force Builder offers only "
                 "what the current force-allocation window allows.")
        for spec in bp.campaign_specs():
            page = bp.campaign_rules(spec)
            twin = bp.campaign_rules(spec, open_allocation=True)
            for text in (page, twin):
                self.assertNotIn("No allied aircraft, carrier", text, spec["SLUG"])
                self.assertNotIn(" also sells ", text, spec["SLUG"])
            if spec["SLUG"] not in leads:
                self.assertIn(story, page, spec["SLUG"])
                self.assertNotIn("whole roster", page, spec["SLUG"])
                continue
            self.assertNotIn(story, page, spec["SLUG"])
            self.assertEqual(page.count(leads[spec["SLUG"]]), 1, spec["SLUG"])
            line = page[page.index(leads[spec["SLUG"]]):].split('"', 1)[0]
            after = page[page.index(line) + len(line):].split('Text="', 1)[1].split('"', 1)[0]
            self.assertTrue(line.endswith(" Some operations still limit what sails."), line)
            if spec["SLUG"] == "sest-red-line":
                # The PLAN's own supply ships: never called allied, and the
                # first window is where everything opens.
                self.assertEqual(after, "- No hull a mission names is sold.")
                for text in (line, after):
                    self.assertNotIn("llied", text)
                    self.assertNotIn("story releases", text)
                continue
            for said in ("Carriers and amphibious ships come without aircraft, as every ship "
                         "bought here does.",
                         "An allied aircraft is sold only where some mission here can launch "
                         "and recover it.",
                         "- and the Royal Australian Navy's Canberra-class LHD."):
                self.assertIn(said, line, spec["SLUG"])
            # Both offer an American, British or Japanese commander, whose
            # own navy's classes the discount covers (service_awards.NATIONS).
            self.assertEqual(after, "- The Unit Catalog lists all of it from the start. Allied "
                                    "classes cost their listed price unless they are registered "
                                    "to the commander's nation. No hull a mission names is sold.")
            # The airwing line is every campaign's: no bought ship brings one.
            self.assertIn("Ships purchased in Task Force Builder come without aircraft", page)

    def test_the_fixed_wing_line_follows_the_first_window(self):
        # Red Line's first window offers the whole roster since 21 Oct 2026,
        # its J-15s and Y-9 among it, so the stock "not available at the
        # start" line would be false there, and Northern Watch sells its Royal
        # Air Force Poseidon for the opening submarine hunt; the others sell
        # no fixed-wing aircraft before their second window.
        stock = "Fixed-wing aircraft are not available for purchase at the start"
        on_sale = "Fixed-wing aircraft are on sale from the first force allocation."
        import mission_depth
        for spec in bp.campaign_specs():
            first = min((m for m in spec["MISSIONS"] if m.get("window", {}).get("buy")),
                        key=mission_depth._when)
            sold = first["window"].get("allow") or [e["unit"] for e in spec["ROSTER"]]
            fixed = [u for u in sold if bp.unit_type(u) in ("Aircraft", "VTOL")]
            page = bp.campaign_rules(spec)
            self.assertEqual((stock in page, on_sale in page), (not fixed, bool(fixed)),
                             spec["SLUG"])
            self.assertEqual(bool(fixed), spec["SLUG"] in ("sest-red-line", "sest-northern-watch"),
                             spec["SLUG"])

    def test_the_built_pages_count_what_the_built_rosters_sell(self):
        # The aircraft are judged in the build, so the counts are the built
        # page's: ships and aircraft as the built roster sells them.
        import mission_depth
        for spec in bp.campaign_specs():
            folder = PACK / "campaigns" / spec["SLUG"]
            if not (folder / "campaign_rules_en.xml").is_file():
                self.skipTest("pack not built")
            page = (folder / "campaign_rules_en.xml").read_text(encoding="utf-8")
            roster = (folder / "player_task_force_roster.ini").read_text(encoding="utf-8")
            sold = re.findall(r"^([^;\[\s=]+)=", roster, re.M)
            reserve = [u for u in sold if u in spec.get("RESERVE_OPENS", {})]
            allied = [u for u in reserve if not u.startswith("ran_")]
            if spec["SLUG"] not in ("sest-southern-watch", "sest-southern-reach"):
                self.assertNotIn("the allied fleet", page, spec["SLUG"])
                continue
            air = sum(1 for u in allied
                      if bp.unit_type(u) in ("Aircraft", "Helicopter", "VTOL"))
            self.assertIn(f"the allied fleet - {len(allied) - air} ship classes and {air} "
                          "aircraft types from the USA, ", page, spec["SLUG"])
            self.assertEqual([mission_depth.code_of(m) for m, _u in
                              mission_depth.reserve_offer(spec)],
                             [{"sest-southern-watch": "SW05",
                               "sest-southern-reach": "TS04"}[spec["SLUG"]]])

    def test_a_held_aircraft_must_be_one(self):
        # The reserve holds an entry priced by squadron for the aircraft
        # judgement; the unit file has the last word.
        spec = copy.deepcopy(next(s for s in bp.campaign_specs()
                                  if s["SLUG"] == "sest-southern-reach"))
        bp.set_campaign(spec)
        spec["RESERVE_AIR"] = spec["RESERVE_AIR"] + [
            dict(unit="rn_ff_type23", picks=["Squadron1"], points=260,
                 note="United Kingdom - Type 23 class (LIFEX)")]
        with self.assertRaisesRegex(SystemExit, r"holds rn_ff_type23 \(Vessel\) as aircraft"):
            bp.admit_reserve_aircraft(spec, spec["MISSIONS"], {})

    def test_the_survived_missions_column_is_the_campaigns_thresholds(self):
        spec = dict(bp.campaign_specs()[0])
        spec["TASKFORCE"] = dict(spec["TASKFORCE"], CrewSkillThresholds=
                                 "Trained:3|Seasoned:6|Veterans:11|Ultra:23")
        page = bp.campaign_rules(spec)
        table = page[page.index('Text="Survived Missions"'):]
        cells = re.findall(r'Grid\.Row="\d" Grid\.Column="1"[^>]*><TextBlock Text="([^"]*)"',
                           table)
        # Since 0.8.3 the game fills the column from CrewSkillThresholds
        # itself: the page carries its bindings, not our numbers.
        self.assertEqual(cells, [f"{{Binding {lvl}CrewSkillSurvivalRequirement}}" for lvl in
                                 ("Green", "Trained", "Seasoned", "Veterans", "Ultra")])


class RulesRibbons(unittest.TestCase):
    """Each rules page's Ribbons and Awards section, on the Commander tab,
    lists that campaign's ribbons and awards from service_awards - the
    tables its ribbon definitions and award keys are written from."""

    @staticmethod
    def section(page):
        start = page.index('<TextBlock Text="Ribbons and Awards"')
        end = page.index("</StackPanel>", start)
        return re.findall(r'<TextBlock Text="([^"]*)"', page[start:end])[1:]

    def test_every_page_has_the_section_with_its_completion_ribbon(self):
        import service_awards as sa
        import xml.dom.minidom
        pages = {}
        for spec in bp.campaign_specs():
            page = bp.campaign_rules(spec)
            dom = xml.dom.minidom.parseString(page.encode("utf-8"))
            self.assertEqual(page.count('Text="Ribbons and Awards"'), 1, spec["SLUG"])
            # The section is on the Commander tab, after Awards and Promotions.
            tab = page[page.index('<TabItem Header="Commander">'):]
            tab = tab[:tab.index("</TabItem>")]
            self.assertLess(tab.index("Awards and Promotions"), tab.index("Ribbons and Awards"))
            said = self.section(page)
            completion = sa.catalogue(spec["SLUG"])[sa.award_id(spec["SLUG"])]["name"]
            final = sa.FINAL[spec["SLUG"]]
            self.assertIn(f"- {completion}: completing the campaign through {final} "
                          f"{sa.MISSIONS[spec['SLUG']][final][0]}.", said, spec["SLUG"])
            for _code, (rid, name, _w, _s) in sa.MILESTONES[spec["SLUG"]].items():
                self.assertTrue(any(name in s for s in said), (spec["SLUG"], name))
            # Every award the campaign grants natively or at runtime is named,
            # and no other campaign's completion ribbon is.
            defs = sa.catalogue(spec["SLUG"])
            for rid in list(sa.grants(spec["SLUG"])) + list(sa.runtime_grants(spec["SLUG"])):
                self.assertTrue(any(defs[rid]["name"] in s for s in said), (spec["SLUG"], rid))
            for other in sa.CAMPAIGNS:
                if other != spec["SLUG"]:
                    self.assertNotIn(sa.CAMPAIGNS[other][1], " ".join(said), spec["SLUG"])
            # Text only: no markup extension, nothing unescaped.
            self.assertFalse(any(s.startswith("{") for s in said), spec["SLUG"])
            self.assertTrue(dom.getElementsByTagName("TextBlock"))
            pages[spec["SLUG"]] = said
        self.assertEqual(set(pages), set(sa.CAMPAIGNS))

    def test_red_line_lists_its_runtime_ribbons(self):
        spec = next(s for s in bp.campaign_specs() if s["SLUG"] == "sest-red-line")
        said = self.section(bp.campaign_rules(spec))
        self.assertIn("- Silent Passage Ribbon (RL05 Under the Convergence): the Passage "
                      "objective completed and no weapon launched or gun round fired by any "
                      "unit of the task force (noisemakers, chaff, decoys, sonobuoys and CIWS "
                      "rounds do not count).", said)
        self.assertIn("- Personnel Recovery Ribbon (RLC1 Pilot in the Water): the Pilot "
                      "objective completed and at least one survivor recovered.", said)
        self.assertTrue(any("MissionAwards=0" in s for s in said))
        self.assertIn("- No real national award is represented in this campaign.", said)
        for spec in bp.campaign_specs():
            if spec["SLUG"] != "sest-red-line":
                page = bp.campaign_rules(spec)
                self.assertNotIn("Silent Passage", page, spec["SLUG"])
                self.assertNotIn("MissionAwards=0", page, spec["SLUG"])

    def test_national_awards_follow_the_commander_nation(self):
        spec = next(s for s in bp.campaign_specs() if s["SLUG"] == "sest-sulu-line")
        said = self.section(bp.campaign_rules(spec))
        self.assertIn("- Philippine commander: Military Merit Medal (SL05 Celebes Gate); "
                      "Distinguished Service Star (SL07 Balabac Strait).", said)
        self.assertIn("- The task group, whoever commands it: Philippine Republic Presidential "
                      "Unit Citation (SL07 Balabac Strait).", said)
        self.assertIn("- Thai and Australian commanders receive no national award: only the "
                      "fictional ribbons and the task group's Philippine Republic Presidential "
                      "Unit Citation.", said)

    def test_the_built_pages_carry_the_section(self):
        import xml.dom.minidom
        for spec in bp.campaign_specs():
            built = PACK / "campaigns" / spec["SLUG"] / "campaign_rules_en.xml"
            if not built.is_file():
                self.skipTest("pack not built")
            page = built.read_text(encoding="utf-8")
            xml.dom.minidom.parseString(page.encode("utf-8"))
            self.assertEqual(self.section(page), self.section(bp.campaign_rules(spec)),
                             spec["SLUG"])


class DefectorEscortFeatures(unittest.TestCase):
    """TS11A's three builder features: waypoint orders (a salvo at one named
    ship), disable= (weapons off from the first second) and lift= (a
    restraint that stops binding at hostile intent). Each emits only stock
    keys; a mission without them renders byte-for-byte as before."""

    CENTRE = (-37.28, 150.45)
    STATIONS = {"escort": S(-37.12, 150.35, "Detachment", heading=140),
                "defector": S(-37.36, 150.61, "The corvette", heading=295),
                "frigate": S(-37.47, 150.91, "Type 054A", heading=295),
                "helo": S(-37.41, 150.75, "Z-9", heading=295, alt=1000)}
    ANZAC = dict(side="blue", mod="SEST_RAN_Fleet", type="ran_ffh_anzac",
                 station="escort", variant="Variant7", weapons="Tight")
    CORVETTE = dict(side="blue", mod="modern-plan-systems", type="plan_type_056a",
                    station="defector", name="The corvette", weapons="Hold",
                    route=[(-37.18, 150.12, 0)], telegraph=4, disable=("weapons",))
    Z9 = dict(side="red", mod="modern-plan-systems", type="plan_z-9c", station="helo",
              loadout="ASWHunter", weapons="Tight", alt=1000,
              route=[(-37.38, 150.67, 1000), (-37.29, 150.42, 1000)], loop=True)

    def setUp(self):
        del bp.PLACEMENT_PROBLEMS[:]

    def frigate(self, orders=None, **over):
        orders = orders if orders is not None else [
            ("AttackAtWaypoint", "plan_yj-83a", "defector", 2)]
        return dict(dict(side="red", mod="modern-plan-systems", type="plan_type_054a_p5",
                         station="frigate", weapons="Tight", telegraph=5,
                         route=[(-37.42, 150.78, 0, orders), (-37.50, 150.62, 0)]),
                    **over)

    def mission(self, units, **over):
        m = dict(key="Test Line", code="T11A", num="11A", group="optional",
                 brief="Brief.", win="Won.", lose="Lost.", timeout="Out of time.",
                 date=(2029, 2, 27), time=(4, 55), sea=3, clouds="Clear", wind="NE",
                 centre=self.CENTRE, blue_nation="Australia", red_nation="China",
                 minutes=80, role="escort", generation="Generated", anchor="escort",
                 stations=self.STATIONS, units=units,
                 objectives=[("Protection", "Bring her in", "30,-30,Fail,Main"),
                             ("Restraint", "Do not fire first", "15,-30,Complete")],
                 victory=dict(kind="arrive", station="defector", at=(-37.18, 150.12),
                              radius=9, objective="Protection"),
                 fatal=[F("Protection", ["defector"])],
                 resolve={"Protection": "victory",
                          "Restraint": ("spare", "frigate", "helo")})
        m.update(over)
        return m

    def place(self, m):
        return bp.place(m, bp.CoastPlacer(bp.coast_data(), m))

    def sections(self, placed):
        return {tag: keys for entries in placed.values() for tag, keys, _n, _x in entries}

    def test_attack_names_the_corvettes_section_and_overrides_status(self):
        m = self.mission([self.ANZAC, self.CORVETTE, self.frigate()])
        placed, members, _c, _f = self.place(m)
        frigate = self.sections(placed)["Taskforce2Vessel1"]
        self.assertEqual(frigate["Waypoints"],
                         "19.80,0,-8.40/AttackAtWaypoint,plan_yj-83a,Taskforce1Vessel2,2"
                         "|10.20,0,-13.20")
        self.assertEqual(frigate["OverrideWeaponStatus"], "Tight")

    def test_telegraph_and_status_orders(self):
        corvette = dict(self.CORVETTE, route=[
            (-37.27, 150.36, 0, [("SetTelegraph", 2), ("SetWeaponStatus", "Tight")]),
            (-37.18, 150.12, 0)])
        m = self.mission([self.ANZAC, corvette, self.frigate([("SetTelegraph", 2)])])
        placed, _m, _c, _f = self.place(m)
        sections = self.sections(placed)
        self.assertIn("/SetTelegraph,2/SetWeaponStatus,Tight|",
                      sections["Taskforce1Vessel2"]["Waypoints"])
        self.assertTrue(sections["Taskforce2Vessel1"]["Waypoints"].startswith(
            "19.80,0,-8.40/SetTelegraph,2|"))

    def test_a_computer_run_units_status_is_pinned(self):
        # The game sets every unit outside the player's task force Free as
        # the mission loads; OverrideWeaponStatus is read after that. The
        # player's own units keep theirs, and Free needs no pin.
        trawler = dict(side="neutral", mod="_vanilla", type="civ_fv_okean",
                       station="helo", weapons="Hold", alt=0)
        m = self.mission([self.ANZAC, self.CORVETTE, self.Z9, trawler,
                          self.frigate([("SetTelegraph", 2)], weapons="Hold"),
                          self.frigate([("SetTelegraph", 2)], weapons="Free")])
        placed, _m, _c, _f = self.place(m)
        sections = self.sections(placed)
        pinned = {tag: keys.get("OverrideWeaponStatus") for tag, keys in sections.items()}
        self.assertEqual(pinned, {
            "Taskforce1Vessel1": None, "Taskforce1Vessel2": None,
            "Taskforce2Helicopter1": "Tight", "Taskforce2Vessel1": "Hold",
            "Taskforce2Vessel2": None, "NeutralVessel1": "Hold"})
        self.assertEqual(sections["Taskforce2Vessel1"]["WeaponStatus"], "Hold")

    def test_the_pack_checker_wants_the_pin_or_the_weapons_off(self):
        text = ("[Taskforce1Vessel1]\nType=a\nWeaponStatus=Hold\n"
                "[Taskforce2Vessel1]\nType=b\nWeaponStatus=Hold\n"
                "[Taskforce2Vessel2]\nType=c\nWeaponStatus=Tight\nOverrideWeaponStatus=Tight\n"
                "[Taskforce2Vessel3]\nType=d\nWeaponStatus=Hold\n"
                "[Taskforce2Vessel4]\nType=e\nWeaponStatus=Free\n"
                "[NeutralVessel1]\nType=f\nWeaponStatus=Hold\n"
                "[Trigger1]\nAction_Units=Taskforce1Vessel1,Taskforce2Vessel3\n"
                "Action_EnableDisableWeaponSystems=Disable\n")
        problems = coverage_check.weapon_status_holds("t.ini", coverage_check.blocks(text))
        self.assertEqual([p.split("]")[0].split("[")[1] for p in problems],
                         ["Taskforce2Vessel1", "NeutralVessel1"])

    def test_a_status_waypoint_cannot_release_a_computer_run_unit(self):
        for status in ("Free", "Tight", "Hold"):
            m = self.mission([self.ANZAC, self.CORVETTE, self.Z9, self.frigate(
                [("SetWeaponStatus", status)], weapons="Hold")])
            with self.assertRaisesRegex(SystemExit, "arm=<minute> releases it by the clock"):
                self.place(m)

    def test_a_route_without_orders_is_unchanged(self):
        plain = dict(self.frigate(), route=[(-37.42, 150.78, 0), (-37.50, 150.62, 0)])
        m = self.mission([self.ANZAC, self.CORVETTE, plain])
        placed, _m, _c, _f = self.place(m)
        self.assertEqual(self.sections(placed)["Taskforce2Vessel1"]["Waypoints"],
                         "19.80,0,-8.40|10.20,0,-13.20")

    def test_orders_are_refused_when_they_cannot_be_carried_out(self):
        bad = [
            [("Ram", "defector")],                                    # unknown
            [("SetTelegraph", 7)],                                    # out of range
            [("SetWeaponStatus", "Weapons free")],                   # not a status
            [("SetWeaponStatus", "Free")],                           # not the player's
            [("AttackAtWaypoint", "usn_rgm-84d", "defector", 2)],     # not carried
            [("AttackAtWaypoint", "plan_yj-83a", "defector", 0)],     # no rounds
            [("AttackAtWaypoint", "plan_yj-83a", "helo", 2)],         # own side
        ]
        for orders in bad:
            del bp.PLACEMENT_PROBLEMS[:]
            m = self.mission([self.ANZAC, self.CORVETTE, self.Z9, self.frigate(orders)])
            with self.assertRaises(SystemExit, msg=repr(orders)):
                self.place(m)

    def test_disable_emits_north_borneos_trigger(self):
        m = self.mission([self.ANZAC, self.CORVETTE, self.Z9, self.frigate()])
        placed, members, _c, _f = self.place(m)
        self.assertEqual(m["_disabled"], [("Taskforce1Vessel2", ("weapons",))])
        triggers = rendered(m, placed, members)
        self.assertEqual(triggers["Systems disabled at start"], [
            "Condition_Condition1_Type=OnMissionStart",
            "ConditionsCompleted=<Condition1>",
            "Action_Units=Taskforce1Vessel2",
            "Action_EnableDisableWeaponSystems=Disable"])

    def test_a_disarmed_hull_is_not_her_own_escort(self):
        # The detachment 150 NM away cannot reach her in 80 minutes. Counted
        # as armed, the corvette would be her own escort at 0 NM and pass.
        stations = dict(self.STATIONS, escort=S(-35.00, 152.50, "Far detachment"))
        m = self.mission([self.ANZAC, self.CORVETTE, self.Z9, self.frigate()],
                         stations=stations)
        placed, members, _c, _f = self.place(m)
        del bp.CLOSURE_PROBLEMS[:]
        bp.check_closure(m, placed, members)
        problems = list(bp.CLOSURE_PROBLEMS)
        del bp.CLOSURE_PROBLEMS[:]
        self.assertTrue(any("Taskforce1Vessel2" in p and "Taskforce1Vessel1" in p
                            for p in problems), problems)

    def test_disable_is_refused_on_the_anchor_and_unknown_systems(self):
        for anchor in (dict(self.ANZAC, disable=("weapons",)),):
            m = self.mission([anchor, self.CORVETTE, self.frigate()])
            with self.assertRaises(SystemExit):
                self.place(m)
        m = self.mission([self.ANZAC, dict(self.CORVETTE, disable=("guns",)),
                          self.frigate()])
        with self.assertRaises(SystemExit):
            self.place(m)

    def test_arm_emits_north_borneos_pair_of_triggers(self):
        # A pinned Hold holds a computer-run unit for the whole mission.
        # arm= keeps its weapons off until its minute instead, with stock's
        # own Disable / Enable pair (08 Defense of North Borneo, Trigger4 and
        # Trigger5).
        late = self.frigate(orders=[("SetTelegraph", 5)], weapons="Hold", arm=20)
        m = self.mission([self.ANZAC, self.CORVETTE, self.Z9, late])
        placed, members, _c, _f = self.place(m)
        self.assertEqual(m["_armed"], [("Taskforce2Vessel1", 20)])
        triggers = rendered(m, placed, members)
        self.assertEqual(triggers["Weapons off at start"], [
            "Condition_Condition1_Type=OnMissionStart",
            "ConditionsCompleted=<Condition1>",
            "Action_Units=Taskforce2Vessel1",
            "Action_EnableDisableWeaponSystems=Disable"])
        self.assertEqual(triggers["Weapons on at minute 20"], [
            "Condition_Condition1_Type=Time",
            "Condition_Condition1_Time=1200",
            "ConditionsCompleted=<Condition1>",
            "Action_Units=Taskforce2Vessel1",
            "Action_EnableDisableWeaponSystems=Enable"])
        # Her section differs from a held one by the pin alone: she must be
        # Free once her weapons are on.
        plain = self.mission([self.ANZAC, self.CORVETTE, self.Z9,
                              self.frigate(orders=[("SetTelegraph", 5)], weapons="Hold")])
        plain_placed, plain_members, _c, _f = self.place(plain)
        self.assertNotIn("OverrideWeaponStatus", self.sections(placed)["Taskforce2Vessel1"])
        self.assertEqual(dict(self.sections(placed)["Taskforce2Vessel1"],
                              OverrideWeaponStatus="Hold"),
                         self.sections(plain_placed)["Taskforce2Vessel1"])
        self.assertNotIn("Weapons off at start", rendered(plain, plain_placed, plain_members))

    def test_arm_is_refused_where_it_cannot_mean_anything(self):
        free = [("SetTelegraph", 5)]
        for bad in (
                self.frigate(arm=20),                        # her attack pins her status
                self.frigate(orders=free, arm=2),            # inside the quiet opening
                self.frigate(orders=free, arm=80),           # at the end of the window
                self.frigate(orders=free, arm=True),
                self.frigate(orders=free, arm="20"),
                self.frigate(orders=free, arm=20, disable=("weapons",))):
            m = self.mission([self.ANZAC, self.CORVETTE, self.Z9, bad])
            with self.assertRaises(SystemExit, msg=bad):
                self.place(m)
        m = self.mission([self.ANZAC, dict(self.CORVETTE, disable=None, arm=20),
                          self.frigate()])
        with self.assertRaises(SystemExit):
            self.place(m)

    def test_lift_switches_off_exactly_the_restraint_trigger(self):
        lift = [dict(objective="Restraint", units=["frigate"], at=(-37.42, 150.78),
                     radius=2.5, intel="BLUEFIN 31: Hostile intent.")]
        m = self.mission([self.ANZAC, self.CORVETTE, self.Z9, self.frigate()], lift=lift)
        placed, members, _c, _f = self.place(m)
        _name, text = bp.render(m, placed, members)
        numbers = {}
        for chunk in text.split("\n\n"):
            rows = chunk.strip().splitlines()
            if rows and rows[0].startswith("[Trigger"):
                numbers[rows[1].partition("=")[2]] = (rows[0].split("]")[0][1:], rows[2:])
        broken, _ = numbers["Restraint broken"]
        _tag, lifted = numbers["Restraint lifted"]
        self.assertIn(f"Action_DisableTriggers={broken}", lifted)
        self.assertIn("Condition_Condition1_AreaDisplaySide=None", lifted)
        self.assertIn("Action_Taskforce1_Intel=RestraintLiftIntel", lifted)
        self.assertIn("RestraintLiftIntel=BLUEFIN 31: Hostile intent.", text)
        rendered(m, placed, members)            # the pack checker's integrity pass

    def test_lift_is_refused_when_it_could_never_fire_or_is_not_a_restraint(self):
        units = [self.ANZAC, self.CORVETTE, self.Z9, self.frigate()]
        cases = [
            dict(objective="Protection", units=["frigate"], at=(-37.42, 150.78), radius=2.5),
            dict(objective="Restraint", units=["defector"], at=(-37.42, 150.78), radius=2.5),
            dict(objective="Restraint", units=["frigate"], at=(-37.00, 151.40), radius=2.5),
        ]
        for lift in cases:
            del bp.PLACEMENT_PROBLEMS[:]
            m = self.mission(units, lift=[dict(lift, intel="x")])
            placed, members, _c, _f = self.place(m)
            with self.assertRaises(SystemExit, msg=repr(lift)):
                bp.render(m, placed, members)


class BriefingChartSupport(unittest.TestCase):
    """An unarmed aircraft far from the ships is named, not charted.

    The wider forces put tankers 130-280 NM behind the fighters and a Midas
    behind the Bear; charted, they tripled the span of TS09, TS11 and SR07.
    A Hold aircraft near the ships (SR05's Triton at 102 NM), an armed one
    far out, and every surface unit stay on the chart."""

    def setUp(self):
        sys.path.insert(0, str(HERE.parent / "missions"))
        import briefing_maps
        self.bm = briefing_maps

    @staticmethod
    def _u(kind, lat, lon, hold=False, side="friend"):
        return dict(kind=kind, lat=lat, lon=lon, hold=hold, side=side, key=f"{kind}{lat}")

    def test_far_tanker_is_named_near_triton_is_drawn(self):
        ships = [self._u("Vessel", -40.0, 140.0), self._u("Vessel", -40.1, 140.1)]
        tanker = self._u("Aircraft", -36.2, 140.0, hold=True)    # ~230 NM
        triton = self._u("Aircraft", -38.4, 140.0, hold=True)    # ~100 NM
        fighter = self._u("Aircraft", -36.0, 140.0)              # far, armed
        kept, named, far = self.bm.off_chart(ships + [tanker, triton, fighter], 350)
        self.assertEqual(named, [tanker])
        self.assertIn(triton, kept)
        self.assertIn(fighter, kept)
        self.assertEqual(len(far.centre), 2)

    def test_far_field_rule_unchanged(self):
        ships = [self._u("Vessel", -43.0, 147.5)]
        field = self._u("LandUnit", -34.7, 138.6)                # Edinburgh, ~640 NM
        kept, named, _far = self.bm.off_chart(ships + [field], 350)
        self.assertEqual(named, [field])
        self.assertEqual(kept, ships)

    def test_no_ships_no_support_rule(self):
        planes = [self._u("Aircraft", -40.0, 140.0), self._u("Aircraft", -30.0, 140.0, hold=True)]
        kept, named, _far = self.bm.off_chart(planes, 350)
        self.assertEqual(named, [])
        self.assertEqual(kept, planes)


class CoverageGeography(unittest.TestCase):
    """The coverage report says how positions were placed, per campaign.

    It said every campaign snapped to points from a loading mission, "0.0 NM"
    included, while Southern Reach places every position as authored against
    the coastline extract and Red Line does so in two of its six."""

    MISSIONS = [dict(units=[]), dict(units=[]), dict(units=[])]

    def _sentence(self, pooled):
        text = bp.report([], self.MISSIONS, 6.7, pooled=pooled)
        return next(l for l in text.splitlines() if l.startswith("Sea and land"))

    def test_all_pooled_keeps_the_snap_sentence(self):
        line = self._sentence(3)
        self.assertIn("snapped to points already used by a loading mission", line)
        self.assertIn("6.7 NM", line)
        self.assertEqual(line, self._sentence(None))    # the old default

    def test_all_coast_says_nothing_was_snapped(self):
        line = self._sentence(0)
        self.assertIn("used as authored and checked against the coastline", line)
        self.assertNotIn("NM", line)

    def test_mixed_names_both_halves(self):
        line = self._sentence(2)
        self.assertIn("in 2 of the 3 missions are snapped", line)
        self.assertIn("6.7 NM", line)
        self.assertIn("the other 1 use them as authored", line)



class ClockAndSea(unittest.TestCase):
    """The planned window, the deadline behind it, and the sea's price."""

    def test_window_closes_with_a_message_and_the_mission_is_lost_later(self):
        t = rendered(small_mission())          # small_mission plans 80 minutes
        self.assertIn("Condition_Time=4800", t["Window closed"])
        self.assertIn("Action_Taskforce1_Message=BehindScheduleMessage", t["Window closed"])
        self.assertIn("Condition_Time=7200", t["Deadline"])       # 80 x 1.5
        self.assertIn("Action_Victory=Taskforce2", t["Deadline"])
        self.assertNotIn("Action_Victory=Taskforce2", t["Window closed"])

    def test_deadline_is_half_as_long_again(self):
        self.assertEqual(bp.deadline_minutes({"minutes": 60}), 90)
        self.assertEqual(bp.deadline_minutes({"minutes": 45}), 68)

    def test_only_ships_pay_for_the_sea(self):
        calm, rough = {"sea": 2}, {"sea": 5}
        self.assertEqual(bp.ship_speed("Vessel", calm), 18.0)
        self.assertAlmostEqual(bp.ship_speed("Vessel", rough), 18.0 * 0.45)
        self.assertAlmostEqual(bp.ship_speed("Vessel", rough, calm=9.0), 9.0 * 0.45)
        self.assertEqual(bp.ship_speed("Submarine", rough), 10.0)
        self.assertEqual(bp.ship_speed("Aircraft", rough), 300.0)
        self.assertEqual(bp.sea_factor({"sea": 9}), 0.25)       # off the table: the worst row
        self.assertEqual(bp.sea_factor({}), 1.0)

    def test_a_held_stage_comes_off_the_window(self):
        held = {"after": dict(kind="area", units=["a"], at_unit="a", radius=5,
                              after_minutes=30)}
        self.assertEqual(bp.hold_minutes(held), 30)
        self.assertEqual(bp.hold_minutes({"after": dict(kind="classify", units="x")}), 0)
        self.assertEqual(bp.hold_minutes({}), 0)

    def test_timeout_figures_are_the_builders(self):
        m = dict(small_mission(), time=(7, 10), minutes=75)
        self.assertEqual(bp.clock_text(m, "{Deadline} minutes; {deadline}; {deadline_clock}."),
                         "One hundred and twelve minutes; one hundred and twelve; 0902.")
        self.assertEqual(bp.number_words(68), "sixty-eight")
        self.assertEqual(bp.number_words(100), "one hundred")
        self.assertEqual(bp.number_words(135), "one hundred and thirty-five")
        for bad in ("Seventy-five minutes and the ships are still south.",
                    "0820, and FUJIAN is short of her station.",
                    "has not met the requirement within ninety minutes.",
                    "No more than 90 minutes."):
            with self.assertRaisesRegex(SystemExit, "names a time", msg=bad):
                bp.check_message_texts(dict(small_mission(), timeout=bad))
        bp.check_message_texts(dict(small_mission(),
                                    timeout="{Deadline} minutes and HULL 419 is short of the box."))


class RecognitionPhotos(unittest.TestCase):
    """The briefing's RECOGNITION photos: own side first, conditional units
    left out, one photo per class, every bound stem written as a PNG."""

    def setUp(self):
        cat = bp.gallery_catalogue()
        if not cat:
            self.skipTest("no gallery source in this checkout")
        self.ids = sorted(cat)[:12]

    def mission(self, units):
        return {"units": units}

    def test_own_side_first_and_spawn_if_left_out(self):
        a, b, c = self.ids[:3]
        picked = bp.recognition(self.mission([
            {"side": "red", "type": a},
            {"side": "blue", "type": b},
            {"side": "red", "type": c, "spawn_if": "x"},
            {"side": "neutral", "type": self.ids[3]}]))
        sides = [p[3] for p in picked]
        self.assertEqual(sides, sorted(sides))           # blue before red
        self.assertNotIn(c, [p[1]["unit_id"].lower() for p in picked])
        self.assertNotIn("neutral", sides)

    def test_capped_and_bound_in_the_page(self):
        units = [{"side": "blue", "type": t} for t in self.ids]
        picked = bp.recognition(self.mission(units))
        self.assertLessEqual(len(picked), bp.REC_MAX)
        self.assertEqual(len({p[2]["asset_id"] for p in picked}), len(picked))
        xml = bp.recognition_xml(picked)
        for stem, *_ in picked:
            self.assertIn(f"Assets[{stem}]", xml)
        self.assertTrue(bp.recognition_png(picked[0][2]["file"]).startswith(b"\x89PNG"))


class MenuBackground(unittest.TestCase):
    """The plugins/ folder: the plugin, its film and the files a player reads,
    and never a second AnchorChain.dll - Anchor Chain loads every DLL it
    finds in a mod folder, and the compile-time stub would be one."""

    def setUp(self):
        self.tmp = Path(tempfile.mkdtemp(prefix="sest-menu-test-"))

    def tearDown(self):
        shutil.rmtree(self.tmp, ignore_errors=True)

    def test_the_folder_holds_the_plugin_film_settings_and_credits(self):
        with contextlib.redirect_stdout(io.StringIO()):
            bp.write_menu_background(self.tmp)
        folder = self.tmp / "plugins"
        self.assertEqual(sorted(f.name for f in folder.iterdir()),
                         ["MENU_CREDITS.txt", "README.txt", "SEST.MenuBackground.dll",
                          "sest_menu.ini", "sest_menu.mp4"])
        self.assertEqual([f.name for f in self.tmp.rglob("*.dll")], ["SEST.MenuBackground.dll"])
        ini = (folder / "sest_menu.ini").read_text(encoding="utf-8")
        self.assertIn("\nEnabled=1\n", ini)
        self.assertIn("\nFilm=sest_menu.mp4\n", ini)
        self.assertEqual((folder / "sest_menu.mp4").read_bytes()[4:8], b"ftyp")

    def test_no_plugin_no_folder(self):
        saved = bp.MENU_BACKGROUND
        bp.MENU_BACKGROUND = self.tmp / "nothing-here"
        try:
            with contextlib.redirect_stdout(io.StringIO()):
                bp.write_menu_background(self.tmp)
        finally:
            bp.MENU_BACKGROUND = saved
        self.assertFalse((self.tmp / "plugins").exists())


class PluginsFolder(unittest.TestCase):
    """All three SEST plugins share plugins/: the menu background, SEST
    Runtime Fixes and SEST UI Follow-up. Each ships byte for byte as
    committed; their sources and the compile-time AnchorChain stand-ins
    never do, and the folder README names every file in the folder."""

    def setUp(self):
        self.tmp = Path(tempfile.mkdtemp(prefix="sest-plugins-test-"))

    def tearDown(self):
        shutil.rmtree(self.tmp, ignore_errors=True)

    def write_all(self):
        with contextlib.redirect_stdout(io.StringIO()):
            bp.write_menu_background(self.tmp)
            bp.write_runtime_fixes(self.tmp)
            bp.write_contacts_fix(self.tmp)
        return self.tmp / "plugins"

    def test_the_folder_holds_three_plugins_and_nothing_to_compile(self):
        folder = self.write_all()
        self.assertEqual(sorted(f.name for f in folder.iterdir()),
                         ["MENU_CREDITS.txt", "README.txt", "SEST.ContactsFix.dll",
                          "SEST.MenuBackground.dll", "SEST.RuntimeFixes.dll", "SEST_RUNTIME_README.txt",
                          "editor-places", "sest_menu.ini", "sest_menu.mp4", "sest_runtime.ini"])
        # The mission editor's place lists ride with the Runtime that reads them.
        self.assertEqual(sorted(f.name for f in (folder / "editor-places").iterdir()),
                         sorted(f.name for f in (bp.ROOT / "integration/editor-places/editor-places").glob("*.ini")))
        self.assertEqual(sorted(f.name for f in self.tmp.rglob("*.dll")),
                         ["SEST.ContactsFix.dll", "SEST.MenuBackground.dll", "SEST.RuntimeFixes.dll"])
        self.assertEqual([f for f in self.tmp.rglob("*") if f.suffix in (".cs", ".py")], [])

    def test_each_plugin_ships_as_committed(self):
        folder = self.write_all()
        for src in (bp.UI_FOLLOWUP / "SEST.ContactsFix.dll",
                    bp.ROOT / "integration/runtime-fixes/SEST.RuntimeFixes.dll",
                    bp.ROOT / "integration/runtime-fixes/sest_runtime.ini",
                    bp.ROOT / "integration/runtime-fixes/SEST_RUNTIME_README.txt"):
            with self.subTest(file=src.name):
                self.assertEqual((folder / src.name).read_bytes(), src.read_bytes())

    def test_the_readme_names_every_file_in_the_folder(self):
        folder = self.write_all()
        readme = (folder / "README.txt").read_text(encoding="utf-8")
        for f in folder.iterdir():
            if f.name != "README.txt":
                with self.subTest(file=f.name):
                    self.assertIn(f.name, readme)

    def test_no_contacts_fix_stops_the_build(self):
        saved = bp.UI_FOLLOWUP
        bp.UI_FOLLOWUP = self.tmp / "nothing-here"
        try:
            with self.assertRaises(SystemExit), contextlib.redirect_stdout(io.StringIO()):
                bp.write_contacts_fix(self.tmp)
        finally:
            bp.UI_FOLLOWUP = saved


class LoadingScreens(unittest.TestCase):
    """Every one of the game's 80 loading-screen slots gets a SEST photograph,
    in turn, under the game's own file name."""

    def setUp(self):
        self.tmp = Path(tempfile.mkdtemp(prefix="sest-loading-test-"))

    def tearDown(self):
        shutil.rmtree(self.tmp, ignore_errors=True)

    def test_all_slots_filled_in_turn(self):
        with contextlib.redirect_stdout(io.StringIO()):
            bp.write_loading_screens(self.tmp)
        slots = sorted((self.tmp / "ui" / "backgrounds").iterdir(), key=lambda f: int(f.stem.split("_")[-1]))
        self.assertEqual([f.name for f in slots], [f"loading_screen_{n}.png" for n in range(1, 81)])
        photos = sorted(bp.LOADING.glob("sest_loading_*.jpg"))
        self.assertGreater(len(photos), 1)
        self.assertEqual(slots[0].read_bytes(), photos[0].read_bytes())
        self.assertEqual(slots[len(photos)].read_bytes(), photos[0].read_bytes())
        self.assertEqual(slots[0].read_bytes()[:2], b"\xff\xd8")    # JPEG data
        self.assertTrue((self.tmp / "LOADING-SCREEN-CREDITS.txt").is_file())


class RussianRegistration(unittest.TestCase):
    """Step 5, R0-R3 (11 Nov 2026): SEST Collection Fixes re-registers the
    post-1991, Russian-built hulls to the game's Russia key by #!extend Nation
    stubs, and the builder reads the stub before the winning file, as the
    game does. The identity entry in common/flags.py keeps every SEST mission
    writing the same Nation=Russia whatever the file registers."""

    HULL = "rfn_ffg_22350_1-4"
    REL = f"vessels/{HULL}_variants.ini"

    def test_flags_map_russia_to_itself_and_keep_the_rest(self):
        self.assertEqual(bp.flags.flag_for("Russia"), "Russia")
        self.assertEqual(bp.flags.flag_for("russia"), "Russia")
        self.assertEqual(bp.flags.flag_for("Soviet"), "Russia")
        self.assertEqual(bp.flags.flag_for("USSR"), "Russia")
        self.assertEqual(bp.flags.flag_for("Iran"), "Meridian")
        self.assertIsNone(bp.flags.flag_for("China"))
        self.assertIsNone(bp.flags.flag_for("RU"))

    def test_a_stubbed_hull_reads_russia_while_its_winner_still_says_soviet(self):
        if not bp.nation_stubs.sections(self.REL):
            self.skipTest("SEST Collection Fixes not built")
        winner = bp.winning(self.REL)
        text = bp.read(winner)
        own = re.search(r"^\[Variant1\][^\n]*\n(.*?)(?=^\[|\Z)", text, re.M | re.S).group(1)
        self.assertRegex(own, r"(?m)^Nation=Soviet\s*$")
        self.assertEqual(bp.pick_nation(self.HULL, "Variant1"), "Russia")
        self.assertEqual(bp.pick_nation(self.HULL, "Default"), "Russia")
        # The credit is unchanged: the variants file is still Russian Navy 21's.
        self.assertEqual(bp.owner(self.REL), "3597650470")
        self.assertIn("mods-source", winner.parts)

    def test_a_hull_the_rule_leaves_soviet_still_reads_soviet(self):
        for uid in ("wp_ssn_akula", "ru_cv_kuznetsov", "wp_rkr_pyotr_veliky", "wp_em_sovremenny"):
            self.assertEqual(bp.pick_nation(uid, "Variant1"), "Soviet", uid)

    def test_the_pashin_registers_russia_in_its_own_file(self):
        f = bp.winning("vessels/rfn_aor_pashin_variants.ini")
        if f is None or "SEST_Replenishment" not in f.parts:
            self.skipTest("SEST Replenishment not built")
        self.assertEqual(bp.pick_nation("rfn_aor_pashin", "Variant1"), "Russia")
        self.assertFalse(bp.nation_stubs.sections("vessels/rfn_aor_pashin_variants.ini"))

    def test_a_stub_comes_before_the_file_section_by_section(self):
        """The game reads the stub's keys before the file's, per section: a
        stub that names only [Default] does not override a section that
        declares its own nation, and does override the [Default] it falls
        back to."""
        tmp = Path(tempfile.mkdtemp()) / "u_variants.ini"
        tmp.write_text("[General]\nNumberOfVariants=2\n[Default]\nNation=Soviet\n"
                       "[Variant1]\nNation=India\n[Variant2]\nName=x\n", encoding="utf-8")
        saved = bp.unit_file, bp.winning, bp.nation_stubs.nation
        bp.unit_file = lambda uid: ("vessels", tmp)
        bp.winning = lambda rel: tmp
        bp.nation_stubs.nation = (lambda rel, section, root=None:
                                  "Russia" if (rel, section) == ("vessels/u_variants.ini", "Default")
                                  else None)
        try:
            self.assertEqual(bp.pick_nation("u", "Variant1"), "India")
            self.assertEqual(bp.pick_nation("u", "Variant2"), "Russia")
            self.assertEqual(bp.pick_nation("u", "Default"), "Russia")
        finally:
            bp.unit_file, bp.winning, bp.nation_stubs.nation = saved
            shutil.rmtree(tmp.parent, ignore_errors=True)

    def test_a_placed_hull_flies_russia_whether_or_not_it_is_stubbed(self):
        m = dict(key="Test Russian flags", num="01", group="core", centre=(-30.0, 110.0),
                 minutes=60, blue_nation="Australia", red_nation="Russia",
                 stations={"a": S(-30.0, 110.0, "A"), "b": S(-30.05, 110.05, "B")},
                 units=[U("red", "russian-navy-21", self.HULL, "a"),
                        U("red", "russian-submarines", "wp_ssn_akula", "b")])
        placed, _members, _credits, _far = bp.place(m, bp.CoastPlacer(bp.coast_data(), m))
        rows = placed["Taskforce2Vessel"] + placed["Taskforce2Submarine"]
        self.assertEqual({keys["Type"]: keys.get("Nation") for _t, keys, _n, _f in rows},
                         {self.HULL: "Russia", "wp_ssn_akula": "Russia"})

    def test_a_refit_registers_only_its_modern_fit(self):
        if not bp.nation_stubs.sections("vessels/ru_cv_kuznetsov_variants.ini"):
            self.skipTest("SEST Collection Fixes not built")
        self.assertEqual(bp.pick_nation("ru_cv_kuznetsov", "Variant2"), "Russia")   # her 2016 fit
        self.assertEqual(bp.pick_nation("ru_cv_kuznetsov", "Variant1"), "Soviet")   # her 1991 fit
        self.assertEqual(bp.pick_nation("ru_cv_kuznetsov", "Default"), "Soviet")
        self.assertEqual(bp.pick_nation("wp_ssn_akula", "Variant13"), "Russia")     # K-335 Gepard
        self.assertEqual(bp.pick_nation("wp_ssn_akula", "Default"), "Soviet")

    def test_a_post_1991_aircraft_reads_russia_squadron_by_squadron(self):
        rel = "aircraft/wp_su-35s_squadrons.ini"
        if not bp.nation_stubs.sections(rel):
            self.skipTest("SEST Collection Fixes not built")
        self.assertRegex(bp.read(bp.winning(rel)), r"(?m)^Nation=Soviet\s*$")
        self.assertEqual(bp.pick_nation("wp_su-35s", "Squadron1"), "Russia")
        self.assertEqual(bp.pick_nation("wp_su-35s", "Default"), "Russia")
        self.assertEqual(bp.pick_nation("wp_su-35s", "Squadron4"), "China")         # the Su-35SK
        self.assertEqual(bp.pick_nation("wp_su-27", "Squadron1"), "Soviet")         # Cold War
        self.assertEqual(bp.pick_nation("wp_su_33", "Squadron1"), "Russia")         # the 279th
        self.assertEqual(bp.pick_nation("wp_su_33", "Squadron3"), "Russia")         # a post-1991 type
        # The credit is unchanged: the squadrons file is still the Flanker family's.
        self.assertEqual(bp.owner(rel), "3434072450")

    def test_a_roster_can_not_sell_one_unit_under_two_nations(self):
        if not bp.nation_stubs.sections("aircraft/wp_su-35s_squadrons.ini"):
            self.skipTest("SEST Collection Fixes not built")
        self.assertEqual(bp.roster_nations([{"unit": "wp_su-57", "picks": ["Squadron1"]}]),
                         {"wp_su-57": "Russia"})
        self.assertEqual(bp.roster_nations([{"unit": "wp_su_33", "picks": ["Squadron1", "Squadron3"]}]),
                         {"wp_su_33": "Russia"})
        # The stub's Squadron1 says Russia; the Su-35SK's Squadron4 is China's.
        with self.assertRaises(SystemExit) as caught:
            bp.roster_nations([{"unit": "wp_su-35s", "picks": ["Squadron1", "Squadron4"]}])
        self.assertIn("no single declared nation", str(caught.exception))

    def test_a_placed_aircraft_flies_by_its_squadron(self):
        """The flag is the squadron's (SquadronReference), not [Default]'s:
        a Russian squadron flies Russia whether its file or a SEST stub
        registers it, and the Su-35S's Chinese squadron keeps China."""
        m = dict(key="Test Russian flags", num="01", group="core", centre=(-30.0, 110.0),
                 minutes=60, blue_nation="Australia", red_nation="Russia",
                 stations={"a": S(-30.0, 110.0, "A"), "b": S(-30.05, 110.05, "B")},
                 units=[U("red", "flanker-family", "wp_su-35s", "a", squadron="Squadron1",
                          route=[(-30.2, 110.2, 20000)]),
                        U("red", "flanker-family", "wp_su-35s", "a", squadron="Squadron4",
                          route=[(-30.2, 110.2, 20000)]),
                        U("red", "flanker-family", "wp_su-27", "b", route=[(-30.2, 110.2, 20000)])])
        placed, _members, _credits, _far = bp.place(m, bp.CoastPlacer(bp.coast_data(), m))
        rows = [(keys["Type"], keys.get("SquadronReference"), keys.get("Nation"))
                for _t, keys, _n, _f in placed["Taskforce2Aircraft"]]
        self.assertEqual(rows, [("wp_su-35s", "Squadron1", "Russia"),
                                ("wp_su-35s", "Squadron4", None),
                                ("wp_su-27", "Squadron1", "Russia")])

    def test_the_russian_federation_is_named(self):
        self.assertEqual(bp.nation_name("Russia"), "Russian Federation")
        self.assertEqual(bp.nation_name("Meridian"), "Meridian Maritime Group")
        self.assertEqual(bp.nation_name("Soviet"), "USSR")
        self.assertEqual(bp.nation_name("Australia"), "Australia")
        self.assertEqual(bp.nation_name("NoSuchNation"), "NoSuchNation")

    def test_a_russian_commander_has_an_adjective(self):
        self.assertEqual(bp.service_awards.describe("Russia"), "a Russian commander")


class BriefingPhotoCredits(unittest.TestCase):
    """Every photograph on a briefing card names its creator and its licence
    (29 Nov 2026). Until then the J-15 banner of Red Line O2 and Tasman
    Shield 04 read "Photo supplied by the SEST author", and five banners and
    53 recognition captions read "Photo: see PHOTO_CREDITS.txt" where the
    creator is recorded only in Chinese or Japanese."""

    BANNED = ("supplied by the SEST author", "Credit to be added", "Not recorded",
              "see PHOTO_CREDITS", "Photo: See source", "Photo: (see source",
              "Photo: Unknown author ·", "Photo: Unknown author Unknown")
    # label or side, then "Photo: <creator> · <licence> · cropped|resized"
    CREDIT = re.compile(r"\. Photo: (?P<who>.+?) · (?P<lic>[^·]+?) · (?:cropped|resized)$")
    LINE = re.compile(r'<Image Source="\{Binding Assets\[(sest_(?:banner|rec)_[^\]]+)\]\}"'
                      r'.*?<TextBlock FontSize="12" [^>]*Text="([^"]*)"/>')
    BUILT = (bp.ROOT / "integration" / "campaign" / "SEST_Campaign",
             bp.ROOT / "integration" / "dist" / "SEST_Integration")

    @classmethod
    def setUpClass(cls):
        cls.assets = bp.gallery_assets()
        cls.licences = {(a.get("license") or "").strip() for a in cls.assets.values()
                        } - {"", bp.NO_LICENCE}

    def setUp(self):
        if not self.assets:
            self.skipTest("no gallery source in this checkout")

    def check_page(self, text, where):
        """The page's photo credits, each checked; returns how many."""
        for banned in self.BANNED:
            self.assertFalse(banned in text, f"{where}: {banned!r}")
        lines = self.LINE.findall(text)
        self.assertEqual(len(lines), len(re.findall(r"Binding Assets\[sest_(?:banner|rec)_", text)),
                         f"{where}: a photo without a credit line")
        for stem, caption in lines:
            with self.subTest(briefing=where, photo=stem):
                caption = (caption.replace("&amp;", "&").replace("&quot;", '"')
                           .replace("&lt;", "<").replace("&gt;", ">"))
                hit = self.CREDIT.search(caption)
                self.assertTrue(hit, caption)
                self.assertRegex(hit["who"], r"[A-Za-z]")
                self.assertIn(hit["lic"], self.licences)
                # nothing the game's font has no glyph for
                self.assertFalse([c for c in hit["who"] if c.isalpha()
                                  and "LATIN" not in bp.unicodedata.name(c, "")], caption)
        return len(lines)

    def test_every_planned_banner_and_recognition_photo_is_credited(self):
        self.addCleanup(bp.set_campaign, bp.campaign_specs()[0])
        self.addCleanup(bp.BANNER_PLAN.clear)
        banners = photos = 0
        for spec in bp.campaign_specs():
            bp.set_campaign(spec)
            bp.plan_banners(spec["MISSIONS"])
            for m in spec["MISSIONS"]:
                where = f"{spec['SLUG']} {m['num']}"
                picked = bp.recognition(m)
                self.assertTrue(bp.banner(m), f"{where}: no banner")
                for _stem, _entry, asset, _side in picked + [(None, None, bp.banner(m)[1], None)]:
                    self.assertTrue(bp.briefing_photo_ok(asset), f"{where}: {asset['asset_id']}")
                page = bp.banner_xml(m) + bp.recognition_xml(picked, bp.protected_classes(m))
                photos += self.check_page(page, where)
                banners += 1
        self.assertGreater(banners, 80)
        self.assertGreater(photos, 400)

    def test_every_built_briefing_is_credited(self):
        pages = [p for root in self.BUILT for p in sorted(root.rglob("BriefingText_en.xml"))]
        if not pages:
            self.skipTest("pack not built")
        for page in pages:
            n = self.check_page(page.read_text(encoding="utf-8"), str(page.relative_to(bp.ROOT)))
            self.assertGreaterEqual(n, 1, page)

    def test_an_uncredited_photo_is_never_chosen_or_printed(self):
        blank = {"asset_id": "x", "creator": bp.NO_CREATOR, "license": bp.NO_LICENCE,
                 "origin": "sest_author_supplied"}
        self.assertFalse(bp.briefing_photo_ok(blank))
        self.assertFalse(bp.briefing_photo_ok(dict(blank, creator="A. Person")))
        self.assertFalse(bp.briefing_photo_ok(dict(blank, license="CC0")))
        self.assertTrue(bp.briefing_photo_ok(dict(blank, creator="A. Person", license="CC0")))
        with self.assertRaises(SystemExit):
            bp.photo_credit(blank)
        for table in (bp.gallery_catalogue(), bp.profile_pictures(),
                      bp.gallery_catalogue(True, frozenset({bp.REC_EXACT}))):
            for uid, (_entry, asset) in table.items():
                self.assertTrue(bp.briefing_photo_ok(asset), uid)
        # the photos themselves stay in the gallery
        self.assertIn("j15", self.assets)
        self.assertFalse(bp.briefing_photo_ok(self.assets["j15"]))

    def test_a_creator_is_printed_in_latin_only_where_the_credits_record_one(self):
        name = lambda creator: bp.credit_name({"creator": creator})
        self.assertEqual(name("https://www.mod.go.jp/msdf/index.html  海上自衛隊"),
                         "Japan Maritime Self-Defense Force")
        self.assertEqual(name("대한민국 국군 Republic of Korea Armed Forces"),
                         "Republic of Korea Armed Forces")
        self.assertEqual(name("Денис Абрамов (Denis Abramov)"), "Denis Abramov")
        self.assertEqual(name("Thomas Dahlstrøm Nielsen"), "Thomas Dahlstrøm Nielsen")
        # a person's name on record in one script only is not romanised, and
        # what is left of it once the script is removed is not a name
        for creator in ("樱井千一", "颐园居", "辽宁号航母123", "日本防衛省·", "И. Руденко", ""):
            self.assertEqual(name(creator), "", creator)
        # a pointer to another record, or an author nobody knows, names nobody
        for creator in ("See source credit record", "(see source page)",
                        "Unknown author Unknown author", "Unknown author"):
            self.assertEqual(name(creator), "", creator)
        self.assertEqual(name("Unknown author, UK Ministry of Defence"),
                         "Unknown author, UK Ministry of Defence")
        # every English name in the table is one the gallery's own credit
        # files carry
        credits = "".join((bp.GALLERY / f).read_text(encoding="utf-8")
                          for f in ("PHOTO_CREDITS.txt", "VISUAL_CREDITS.txt"))
        for latin in set(bp.CREATOR_LATIN.values()):
            self.assertIn(f"Creator: {latin}", credits)

    def test_the_catalogues_exact_class_photos_stand_behind_the_profile_table(self):
        late = bp.gallery_catalogue(True, frozenset({bp.REC_EXACT}))
        if "e7a_wedgetail" not in late or "airbase_raaf_east_sale" not in late:
            self.skipTest("the gallery no longer maps these")
        mission = {"units": [{"side": "blue", "type": "E7A_Wedgetail"},
                             {"side": "blue", "type": "airbase_raaf_east_sale"}]}
        picked = {p[1]["unit_id"]: p[2]["asset_id"] for p in bp.recognition(mission)}
        self.assertEqual(picked["E7A_Wedgetail"], "e7_raaf")          # the profile table's
        self.assertEqual(picked["airbase_raaf_east_sale"], "raaf_east_sale")
        self.assertNotIn("(class photo)", bp.recognition_xml(bp.recognition(mission)))


if __name__ == "__main__":
    unittest.main(verbosity=2)
