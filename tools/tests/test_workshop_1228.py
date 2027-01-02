"""MNO 1.2.28: the update over the published 1.2.27 Workshop item, rebuilt from this checkout."""
import hashlib
import importlib.util
import json
import re
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
RELEASE = ROOT / "docs/releases/1.2.28"


def load(release):
    spec = importlib.util.spec_from_file_location("mno_rebuild_" + release.name.replace(".", ""), release / "rebuild.py")
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


rebuild = load(RELEASE)
COUNTS = (25, 1, 0, 7601, 7602)  # files written, new among them, removed, the 1.2.27 item, the 1.2.28 item
before = load(ROOT / "docs/releases/1.2.27")
older_1226 = load(ROOT / "docs/releases/1.2.26")
older_1225 = load(ROOT / "docs/releases/1.2.25")
older_1224 = load(ROOT / "docs/releases/1.2.24")
older_1223 = load(ROOT / "docs/releases/1.2.23")
older_1222 = load(ROOT / "docs/releases/1.2.22")
older_1221 = load(ROOT / "docs/releases/1.2.21")
older_1220 = load(ROOT / "docs/releases/1.2.20")
older_1219 = load(ROOT / "docs/releases/1.2.19")
older_1218 = load(ROOT / "docs/releases/1.2.18")
older_1217 = load(ROOT / "docs/releases/1.2.17")
older_1216 = load(ROOT / "docs/releases/1.2.16")
older_1215 = load(ROOT / "docs/releases/1.2.15")
older_1214 = load(ROOT / "docs/releases/1.2.14")
older_1213 = load(ROOT / "docs/releases/1.2.13")
older_1212 = load(ROOT / "docs/releases/1.2.12")
older_1211 = load(ROOT / "docs/releases/1.2.11")
older_1210 = load(ROOT / "docs/releases/1.2.10")
older_129 = load(ROOT / "docs/releases/1.2.9")
older_128 = load(ROOT / "docs/releases/1.2.8")
older_127 = load(ROOT / "docs/releases/1.2.7")
older = load(ROOT / "docs/releases/1.2.5")
older_126 = load(ROOT / "docs/releases/1.2.6")
UNREP, UNREP_BETA, CONTROLS = "3817593145", "3864104394", "3839698527"
# Joined in 1.2.22: RORO, Republic of China Armed Forces, Turkish Navy Mod, Cold War Dutch Navy, F-16D Barak II.
NEW_1222 = ("3866843292", "3836580322", "3865216392", "3786522899", "3505388387")
# Joined in 1.2.23, in the order of the list; the Queen Elizabeth CATOBAR pack stands last.
NEW_1223 = tuple(line.split("\t")[0] for line in (ROOT / "data/mod-list.tsv").read_text(encoding="utf-8").splitlines()
                 if line.split("\t")[2:3] == ["1.2.23"])
# Joined in 1.2.26: Radio Net and its two voices, Sea Lance and SUBROC, ICBM silos, spy ships.
NEW_1226 = ("3826433579", "3864626995", "3864604906", "3851194199", "3556629790", "3865606948")
QE_CATOBAR = "3687145109"
ROC_NAVY, TURKIYE = "3584490776", "3857585294"


class UpdateTests(unittest.TestCase):
    """The 1.2.28 update over the published 1.2.27 item."""

    def setUp(self):
        self.manifest, self.files = rebuild.manifest()

    def test_the_update_lies_over_the_1227_item(self):
        self.assertEqual((self.manifest["format"], self.manifest["release"], self.manifest["item"], self.manifest["over"]),
                         (4, "1.2.28", "3849057685", "1.2.27"))
        published = before.expected()
        new = {name for name in self.files if name not in published}
        self.assertEqual((len(self.files), len(new), len(self.manifest["delete"]), len(published), len(rebuild.expected())),
                         COUNTS)

    def test_a_fire_has_a_place_of_three_numbers(self):
        # The game's T2 tanker has "0,0.0.064", which is no place; six hulls took it over.
        for name in ("ae_ao_teide", "wp_vt_kazbek", "rfn_aor_pashin", "usn_tao_kaiser", "usn_ao_t2", "ran_aor_supply"):
            self.assertIn(f"vessels/{name}.ini", older_1218.published() | rebuild.expected())
        for name in rebuild.expected():
            if name.startswith("vessels/") and name.endswith(".ini"):
                path = ROOT / "integration/dist/SEST_Integration" / name
                if path.is_file():
                    for place in re.findall(r"^\w*FirePosition=([-\d.,]+)", path.read_text(encoding="utf-8", errors="replace"), re.M):
                        self.assertNotRegex(place, r"\d\.\d+\.\d", name)

    def test_a_half_inch_round_costs_dollars(self):
        costs = rebuild.payload("systems/sest_weapon_costs.ini").decode("utf-8").replace("\r\n", "\n")
        for name in ("hn_cal_05in", "hn_cal_05in_api"):
            section = costs.split(f"\n[{name}]\n", 1)[1].split("\n[", 1)[0]
            self.assertRegex(section, r"(?m)=\s*5(\.0+)?\s*$", name)

    def test_the_old_hull_copies_stay_out_of_the_item(self):
        # The item kept whole copies of 139 hulls the pack no longer ships. Twenty of them hid
        # their authors' newer files; 1.2.11 took them out.
        item, pack = rebuild.expected(), ROOT / "integration/dist/SEST_Integration"
        hulls = [name for name in older_1211.manifest()[0]["delete"] if name.startswith("vessels/")]
        self.assertEqual(len(hulls), 20)
        for name in hulls:
            self.assertNotIn(name, item)
            self.assertFalse((pack / name).exists(), name)
            self.assertIn(f"vessels_overwrite/{Path(name).stem}_Reload_SEST.ini", item)

    def test_every_hull_that_lost_its_copy_has_its_sizes(self):
        # 1.2.16 took copies out without the small size files, and eighteen hulls lost their sizes.
        item, pack = rebuild.expected(), ROOT / "integration/dist/SEST_Integration"
        hulls = [name for name in older_1218.manifest()[0]["delete"] if name.startswith("vessels/")]
        self.assertEqual(len(hulls), 118)
        # The sizes come from MNO's small file, or from the author's own one.
        for name in hulls:
            self.assertFalse((pack / name).exists(), name)
            self.assertNotIn(name, item)
            if name == "vessels/wp_rkr_kirov_improved.ini":
                continue    # the unit left its mod on 31 Dec 2026; her sizes went to wp_rkr_pyotr_veliky
            if f"vessels_overwrite/{Path(name).stem}_Sizes_SEST.ini" not in item:
                own = [path.read_text(encoding="utf-8", errors="replace") for path in (ROOT / "mods-source").glob(f"*/{name}")]
                self.assertTrue(any("FrontalArea=" in text for text in own), name)
        self.assertIn("vessels/rn_type23_refit.ini", item)       # MNO's own stand-in for a mod that is gone

    def test_f11_prices_everything_without_another_mod(self):
        for kind in ("weapon", "vessel", "aircraft"):
            self.assertIn(f"systems/sest_{kind}_own_costs.ini", rebuild.expected())

    def test_the_stat_fixes_taken_out_leave_the_item(self):
        # Their values came from an article about another type (integration/stat-fixes/not-applied.tsv).
        # Nothing but the deletion takes a file out of an installed item.
        item = rebuild.expected()
        pack = ROOT / "integration/dist/SEST_Integration"
        for name in older_128.manifest()[0]["delete"]:
            self.assertNotIn(name, item)
            self.assertFalse((pack / name).exists(), name)
        shipped = {name for name in item if name.endswith("_SEST_stat.ini")}
        self.assertEqual({name for name in shipped if not (pack / name).is_file()},
                         {"ammunition_overwrite/usn_aim-120d3_w_SEST_stat.ini"})

    def test_every_change_of_the_pack_since_1227_is_in_the_update(self):
        # A pack file that differs from the published one and is not listed would go up stale or
        # not at all: 1.2.4 lost its briefing card that way. The folders checked are the ones
        # whose published bytes are the builders' own output.
        item = rebuild.expected()
        pack = ROOT / "integration/dist/SEST_Integration"
        for folder in ("dynamic_campaigns/sest-world-regions-2028", "plugins/editor-places", "gco_briefing", "gco_commanders",
                       "language_en", "land_units_overwrite", "systems"):
            for path in sorted((pack / folder).rglob("*")):
                name = path.relative_to(pack).as_posix()
                if path.is_file() and not (ROOT / "integration/edition/overrides" / name).is_file():
                    self.assertIn(name, item)
                    self.assertEqual(hashlib.sha256(path.read_bytes()).hexdigest(), item[name], name)

    def test_every_own_flag_aircraft_goes_up_with_its_files(self):
        # Unit, squadrons, patches and rounds of the types MNO sells under another flag.
        item = rebuild.expected()
        world, pack = ROOT / "integration/world-sandbox/SEST_World_Campaign", ROOT / "integration/dist/SEST_Integration"
        units = [path for path in sorted((world / "aircraft").glob("*.ini"))
                 if path.read_text(encoding="utf-8").startswith("#!alias")]
        self.assertGreaterEqual(len(units), 34)
        for path in [*units, *sorted((world / "ammunition").glob("mno_*.ini")),
                     *sorted((world / "aircraft_overwrite").glob("*.ini"))]:
            name = path.relative_to(world).as_posix()
            self.assertEqual(hashlib.sha256((pack / name).read_bytes()).hexdigest(), item.get(name), name)

    def test_the_new_things_are_in_the_files(self):
        world = json.loads(rebuild.payload("dynamic_campaigns/sest-world-regions-2028/campaign.json"))
        for unit in ("ger_ffg_MEKO_A-400_AMD", "spa_ha-200", "spa_ha-220", "ger_p-8a", "ger_a400m_rd", "fr_a400m_rd",
                     "nor_f-35a", "ind_su-30mki", "jasdf_f-35a", "rok_kf21_blk2"):
            self.assertIn(unit, world["values"])
        self.assertIn("[spa_ha-200]", rebuild.payload("systems/sest_aircraft_costs.ini").decode("utf-8"))
        self.assertIn("[spa_cal_03in]", rebuild.payload("systems/sest_weapon_costs.ini").decode("utf-8"))
        for unit in ("usn_fa_47", "usaf_f_47_aurora", "alg_su-30mka", "alg_su-57e", "ir_p-3f"):
            self.assertIn(unit, world["values"])
        sold = json.dumps(world["catalogue"])
        self.assertIn('"usn_fa_47"', sold)
        for hidden in ("usaf_f_47", "usn_fa_xx"):
            self.assertNotIn(f'"{hidden}"', sold)
        self.assertIn("[usn_fa_47]", rebuild.payload("systems/sest_aircraft_costs.ini").decode("utf-8"))
        switches = rebuild.payload("plugins/sest_runtime.ini").decode("utf-8").replace("\r\n", "\n")
        for name in ("BaseAlerts", "WorldMovesOn", "WorldNeutralsJoin", "WorldLandMissiles", "NuclearRelease", "EditorHangarList",
                     "WorldTutorial", "WorldHullPrices", "CanalWaypoints", "WorldPlaces", "DecoyRounds", "WorldAllSaves",
                     "WorldWeatherMap", "MissionStorms", "NetworkGuidance", "ShippingCanals", "CanalLimits", "WorldLift", "WorldLandWar", "WorldUnitLists", "BaseDamage",
                     "AircraftGrouping", "GalleryLink", "PalletStrikes", "SalvosFlyOn", "ResupplyMenu", "WorldBuilderNuclear"):
            self.assertIn(f"\n{name}=1", switches)
        self.assertIn("\nWorldMissileSiteStrikes=1", switches)
        self.assertIn("\nNuclearFirstUseRank=4", switches)
        self.assertIn("\nClockCatchUp=2", switches)
        self.assertIn("\nStrikePlanner=1", switches)
        for name in ("WindowSeeThrough", "TaskForcePortraits", "SaveUnitRenames", "UnitRenameGuard", "NationLoadingScreens", "WorldFixedFleet", "AuthorNewVersions", "StaleCopies", "GalleryOutside", "BattleSalvos", "FlightStores", "WorldBaseAccess",
                     "WorldSpace", "WorldSpaceStations", "SpaceWeapons", "WorldCalm", "WorldBattleShapes",
                     "SpaceView", "WorldZones", "WorldSkip", "WorldWeek", "LauncherShare", "SavedLoadouts", "OwnAircraftLoadouts",
                     "GroundWar", "GroundPace", "GroundVehicles", "GroundMissions", "GroundBattles", "GroundGates", "GroundMap",
                     "GcoMenuButton", "StealthStrikes", "StrikeWording", "MedalsEarned", "WorldPress",
                     "LoadoutsMenuButton", "WorldRulesFixed", "WarpSteps", "ContactClasses", "WorldPlanning", "EncyclopediaLoadouts", "EncyclopediaMenuLabel"):
            self.assertIn(f"\n{name}=1", switches)
        # Nobody's campaign changes its pace or its enemy by itself.
        for name in ("WorldCalmChosen", "WorldSpaceEnemyLooks"):
            self.assertIn(f"\n{name}=0", switches)

    def test_the_decoy_launchers_have_their_lids(self):
        # The file was only in the Anchorchain pack, which left with 1.2.23. Every move a ship names is in it.
        lids = rebuild.payload("animations/eu_nulka_hatches.ini").decode("utf-8")
        for name in ("ran_ddg_hobart", "ran_ffh_anzac", "ran_lhd_canberra"):
            text = (ROOT / f"integration/dist/SEST_Integration/vessels/{name}.ini").read_text(encoding="utf-8")
            self.assertRegex(text, r"(?m)^AnimationFile_\d=eu_nulka_hatches\s*$")
            moves = set(re.findall(r"HatchAnimation=(EDM_Nulka\w+)", text))
            self.assertEqual(len(moves), 16, name)
            for move in moves:
                self.assertIn(f"[{move}]", lids)

    def test_the_generated_forces_missions_are_todays(self):
        # They are not in the combined pack, so from 1.2.6 to 1.2.23 no update carried their changes.
        item, folder = rebuild.expected(), ROOT / "integration/generated-forces"
        missions = sorted((folder / "missions").rglob("*.ini"))
        self.assertEqual(len(missions), 23)
        for path in missions:
            name = path.relative_to(folder).as_posix()
            self.assertEqual(hashlib.sha256(path.read_bytes()).hexdigest(), item[name], name)

    def test_the_naval_base_starts_are_in(self):
        world = json.loads(rebuild.payload("dynamic_campaigns/sest-world-regions-2028/campaign.json"))
        starts = [start["id"] for start in world["careerStarts"]["starts"]]
        self.assertEqual((len(starts), len([start for start in starts if "_navbase_" in start])), (71, 8))

    def test_the_five_guided_bombs_can_be_released(self):
        # Their authors' seeker angle or range lets no aircraft drop them (30 Dec 2026).
        for name in ("dts_gbu-31", "dts_gbu-32", "f16_gbu-32", "us_gbu-31v3", "usn_gbu-31"):
            self.assertIn("SeekerFOV=", rebuild.payload(f"ammunition_overwrite/{name}_SEST_stat.ini").decode("utf-8").replace(" ", ""))

    def test_the_hornets_leave_the_light_trail(self):
        for name in ("usn_fa-18e", "usn_fa-18f", "usn_fa-18e_blk3", "usn_fa-18f_blk3", "usn_ea-18g", "usn_ea-18g_2020",
                     "raaf_fa-18f", "usn_f-35c"):
            text = rebuild.payload(f"aircraft/{name}.ini").decode("utf-8")
            self.assertIn("\nExhaustSmoke=aircraft/particles/usn_fa-18_smokeemitter\n", text.replace("\r\n", "\n"), name)

    def test_the_renamed_seahawk_has_its_year(self):
        table = (ROOT / "integration/beta-feature-parity/runtime/UnitYearsTable.cs").read_text(encoding="utf-8")
        self.assertIn('{ "usn_sh-60b_musn", 1984 }', table)

    def test_the_five_new_mods_have_their_places(self):
        # Republic of China Armed Forces stands directly above Modern ROC Navy, so its Hsiung Feng
        # rounds are the ones read; the two mods it needs are last, where their shared rounds lose.
        order = re.findall(r"^Mod\d+Directory=(\d+)\r?$", rebuild.payload("LOAD-ORDER.txt").decode("utf-8"), re.M)
        for item in NEW_1222:
            self.assertEqual(order.count(item), 1, item)
        at = order.index(ROC_NAVY)
        self.assertEqual(order[at - 1], "3836580322")
        self.assertEqual(order[at - 7:at - 1], ["3866843292", "3867242907", "3866773268", "3866809813", "3866888270", "3865606948"])
        self.assertEqual(order[order.index(TURKIYE) + 1], "3865216392")
        self.assertEqual(order[-3:], ["3786522899", "3505388387", QE_CATOBAR])
        required = rebuild.payload("REQUIRED-MODS.txt").decode("utf-8")
        for item in NEW_1222:
            self.assertIn(item, required)
        self.assertIn("253 Workshop items.", required)
        world = json.loads(rebuild.payload("dynamic_campaigns/sest-world-regions-2028/campaign.json"))
        for unit in ("roc_ddg_keelung_class", "tdk_ffg_barbaros", "tdk_dd_savastepe", "tdk_ss_preveze"):
            self.assertIn(unit, world["values"])
        self.assertIn("civ_xinghai_ferry_179_blue", json.dumps(world))

    def test_the_thirty_mods_of_1223_have_their_places(self):
        order = re.findall(r"^Mod\d+Directory=(\d+)\r?$", rebuild.payload("LOAD-ORDER.txt").decode("utf-8"), re.M)
        required = rebuild.payload("REQUIRED-MODS.txt").decode("utf-8")
        self.assertEqual(len(NEW_1223), 30)
        for item in NEW_1223:
            self.assertEqual(order.count(item), 1, item)
            self.assertIn(item, required)
        world = json.loads(rebuild.payload("dynamic_campaigns/sest-world-regions-2028/campaign.json"))
        for unit in ("san_valour", "san_ss_heroine", "saaf_gripen_c", "roc_ffg_kangding_2016"):
            self.assertIn(unit, world["values"])

    def test_the_six_mods_of_1226_have_their_places(self):
        order = re.findall(r"^Mod\d+Directory=(\d+)\r?$", rebuild.payload("LOAD-ORDER.txt").decode("utf-8"), re.M)
        required = rebuild.payload("REQUIRED-MODS.txt").decode("utf-8")
        for item in NEW_1226:
            self.assertEqual(order.count(item), 1, item)
            self.assertIn(item, required)
        for above, *below in (("3833019654", *NEW_1226[:3]), ("3390330875", NEW_1226[3]), (NEW_1226[4], "3571718093"), ("3866888270", NEW_1226[5])):
            self.assertEqual(order[order.index(above) + 1:][:len(below)], below)

    def test_the_ground_war_goes_up_with_its_maps(self):
        item, pack = rebuild.expected(), ROOT / "integration/ground-war/pack"
        self.assertIn("plugins/MNO.GroundWar.dll", item)
        for path in sorted(pack.iterdir()):
            self.assertEqual(hashlib.sha256(path.read_bytes()).hexdigest(), item.get(f"plugins/ground/{path.name}"), path.name)
        self.assertIn("MNO.GroundWar.dll", rebuild.payload("plugins/README.txt").decode("utf-8"))

    def test_the_menu_plugin_is_the_one_the_runtime_pins(self):
        digest = hashlib.sha256(rebuild.payload("plugins/SEST.MenuBackground.dll")).hexdigest()
        self.assertEqual(digest, rebuild.expected()["plugins/SEST.MenuBackground.dll"])
        self.assertIn(digest, (ROOT / "integration/beta-feature-parity/ui/PerformanceReview.cs").read_text(encoding="utf-8").lower())

    def test_the_load_order_is_the_old_one_with_unrep_beta(self):
        # Everything keeps its place, so nothing else changes which file wins. UNREP Beta stands
        # above the regular item: MNO Loader runs the copy that is higher in the list.
        now, was = (rebuild.payload("LOAD-ORDER.txt").decode("utf-8").replace("\r\n", "\n"), older_1211.payload("LOAD-ORDER.txt").decode("utf-8"))
        entries = re.findall(r"^Mod\d+Directory=(\d+)$", now, re.M)
        self.assertEqual(len(entries), 255)
        self.assertLess(entries.index(UNREP_BETA), min(entries.index(CONTROLS), entries.index(UNREP)))
        rest = [item for item in entries if item != UNREP_BETA and item not in NEW_1222 + NEW_1223 + NEW_1226]
        self.assertEqual(rest, [item for item in re.findall(r"^Mod\d+Directory=(\d+)\r?$", was, re.M) if item in rest])
        self.assertIn("[LoadOrderProfile_MNO recommended order]\nNumberOfModFiles=255\n", now)
        self.assertNotIn("LoadOrderProfile_MNO 1.", now)

    def test_a_save_with_a_unit_of_the_mods_that_left_still_loads(self):
        # Dynamic Campaign Mod refuses a save that names a unit the game does not have.
        item = rebuild.expected()
        for name in ("vessels/rn_type23.ini", "vessels/rn_type23_refit.ini", "aircraft/rn_lynx.ini",
                     "aircraft/wp_su-24sm3.ini", "aircraft/rn_wildcat.ini"):
            self.assertIn(name, item)
        for name in ("ammunition/mno_sea_venom.ini", "ammunition/mno_martlet.ini"):
            self.assertIn(name, item)

    def test_the_mod_list_is_in_the_item_and_names_every_required_mod(self):
        text = rebuild.payload("MOD-LIST.txt").decode("utf-8")
        self.assertIn("1.2.28", text)
        order = rebuild.payload("LOAD-ORDER.txt").decode("utf-8")
        for item in re.findall(r"^Mod\d+Directory=(\d+)", order, re.M):
            if item not in ("3857664985", "3849057685"):     # MNO Loader and MNO themselves
                self.assertIn(item, text)

    def test_the_hidden_fighters_still_load(self):
        # Careers and missions save unit ids: the two are hidden, never deleted.
        for name in ("usaf_f_47", "usn_fa_xx"):
            self.assertIn(f"aircraft_overwrite/{name}_SEST_review.ini", rebuild.expected())

    def test_no_briefing_names_a_picture_that_left(self):
        item = rebuild.expected()
        pack = ROOT / "integration/dist/SEST_Integration"
        for name in (name for name in item if name.endswith("_briefing/BriefingText_en.xml")):
            folder = name.rsplit("/", 1)[0]
            for picture in set(re.findall(r"sest_(?:rec|banner)_\w+(?:\.png)?", (pack / name).read_text(encoding="utf-8"))):
                self.assertIn(f"{folder}/{picture.removesuffix('.png')}.png", item)

    def test_every_navy_has_its_officers(self):
        # Five navies keep seven painted officers; 39 have portraits redrawn from photographs of real ones (2 Jan 2027).
        item = rebuild.expected()
        faces = [name for name in item if re.fullmatch(r"gco_commanders/mno_\w+_0\d\.jpg", name)]
        navies = {name.rsplit("_", 1)[0] for name in faces}
        self.assertEqual((len(faces), len(navies)), (35, 5))
        self.assertIn("gco_commanders/mno_kpan", navies)
        photos = [name for name in item if re.fullmatch(r"gco_commanders/mno_\w+_\d\d\.png", name)]
        real = {name.rsplit("_", 1)[0].rsplit("/", 1)[1]: 0 for name in photos}
        for name in photos:
            real[name.rsplit("_", 1)[0].rsplit("/", 1)[1]] += 1
        self.assertEqual((len(real), sum(real.values()), min(real.values())), (39, 176, 3))
        self.assertEqual((real["mno_usn"], real["mno_jmsdf"], real["mno_plan"]), (26, 6, 5))
        self.assertFalse(navies & {f"gco_commanders/{navy}" for navy in real})
        for name in photos:
            self.assertTrue(any(name in release.manifest()[1] for release in (older_1221, older_1226)), name)

    def test_the_russian_airbase_is_mnos_own(self):
        # 1.2.16 shipped the author's list with wp_il-20m and wp_a40, two aircraft
        # no required mod has. Since 28 Dec 2026 the base is MNO's (integration/own-units).
        text = rebuild.payload("land_units/wp_airbase_modern.ini").decode("utf-8")
        self.assertIn("#!alias land_units/wp_airbase_1.ini", text)
        self.assertIn("wp_il-38=Squadron1,4", text)
        self.assertNotIn("wp_il-20m", text)

    def test_the_partner_f35as_stand_on_the_block_4(self):
        # Their old corrections belong to the aircraft they stood on before, so they leave the item.
        item = rebuild.expected()
        for nation in ("ger", "nor", "nld", "pol", "dnk", "ita", "jasdf"):
            text = rebuild.payload(f"aircraft/{nation}_f-35a.ini").decode("utf-8")
            self.assertTrue(text.startswith("#!alias aircraft/raaf_f-35a_blk4.ini"), nation)
            self.assertNotIn(f"aircraft_overwrite/{nation}_f-35a_SEST_stat.ini", item)

    def test_every_file_but_the_plugins_rebuilds_from_this_checkout(self):
        for name, digest in self.files.items():
            data = rebuild.payload(name)
            if data is None:
                self.assertIn(Path(name).name, rebuild.PLUGINS)
                continue
            self.assertEqual(hashlib.sha256(data).hexdigest(), digest, name)

    def test_the_battle_briefing_files_belong_together(self):
        # 1.2.4 and 1.2.5 went up with a new manifest.json beside the old photos, so the Runtime
        # refused MNO's briefing card in GCO battles ("a picture in banners.bin is not the one
        # the manifest lists").
        item = rebuild.expected()
        pack = ROOT / "integration/dist/SEST_Integration"
        for name in sorted(path for path in item if path.startswith("gco_briefing/")):
            self.assertEqual(hashlib.sha256((pack / name).read_bytes()).hexdigest(), item[name], name)

    def test_the_texts_name_this_release_and_the_runtime_that_is_compiled(self):
        source = (ROOT / "integration/beta-feature-parity/runtime/RuntimeFixesMod.cs").read_text()
        version = source.split('internal const string Version = "', 1)[1].split('"', 1)[0]
        readme = rebuild.payload("plugins/SEST_RUNTIME_README.txt").decode("utf-8")
        self.assertTrue(readme.startswith(f"MNO 1.2.28 | WHAT CHANGED (Runtime {version}"))
        self.assertIn(f"SEST Runtime {version}. SEST_RUNTIME_README.txt", rebuild.payload("plugins/README.txt").decode("utf-8"))
        self.assertIn("Description=MNO 1.2.28. ", rebuild.payload("_info.ini").decode("utf-8"))

    def test_the_runtime_knows_dynamic_campaign_mod_107(self):
        images = json.loads((ROOT / "data/dcm-images.json").read_bytes())
        self.assertIn("a2c4bec8718f9b41520f5915a864056077cb72b5340296e73ae78cffe2b739ce", json.dumps(images))

    def test_the_build_receipt_describes_this_checkout(self):
        receipt = rebuild.receipt()
        self.assertEqual(receipt["status"], "compiled-not-gameplay-verified")
        self.assertIn("dotnet SDK 8.0.428", receipt["compiler"])
        self.assertEqual(set(receipt["files"]), set(rebuild.PLUGINS))


class PublishedItemTests(unittest.TestCase):
    """What the published items hold, read from the 1.2.5 to 1.2.27 records."""

    def setUp(self):
        self.manifest, self.files = older.manifest()

    def text(self, name):
        return older.payload(name).decode("utf-8")

    def test_the_125_record_still_describes_the_published_item(self):
        published = older.published()
        added = set(self.files) - set(published)
        self.assertEqual((len(added), len(set(self.files) & set(published)), len(self.manifest["delete"])), (40, 238, 6))
        self.assertEqual((len(older.expected()), len(older_126.expected()), len(older_127.expected()), len(older_128.expected()),
                          len(older_129.expected()), len(older_1210.expected()), len(older_1211.expected()),
                          len(older_1212.expected()), len(older_1213.expected()), len(older_1214.expected()), len(older_1215.expected()), len(older_1216.expected()), len(older_1217.expected()), len(older_1218.expected()), len(older_1219.expected()), len(older_1220.expected()), len(older_1221.expected()), len(older_1222.expected()), len(older_1223.expected()), len(older_1224.expected()), len(older_1225.expected()), len(older_1226.expected()), len(before.expected())),
                         (6574, 6574, 6580, 6577, 6577, 6937, 6917, 6931, 7081, 7101, 7378, 7378, 7510, 7395, 7395, 7400, 7375, 7440, 7553, 7574, 7596, 7549, 7601))

    def test_the_126_to_1227_files_keep_their_published_bytes(self):
        for release in (older_126, older_127, older_128, older_129, older_1210, older_1211, older_1212, older_1213, older_1214, older_1215, older_1216, older_1217, older_1218, older_1219, older_1220, older_1221, older_1222, older_1223, older_1224, older_1225, older_1226, before):
            _, files = release.manifest()
            for name, digest in files.items():
                if name in ("_info.ini", "Gallery/specs.js") or name.startswith("plugins/") and not name.endswith(".dll"):
                    self.assertEqual(hashlib.sha256(release.payload(name)).hexdigest(), digest, name)

    def test_the_generated_forces_scenarios_are_in_the_item(self):
        folder = "missions/MNO Generated Forces/"
        self.assertEqual(len([name for name in self.files if name.startswith(folder)]), 23)
        self.assertIn("GeneratedForces=1", self.text("plugins/sest_runtime.ini"))

    def test_the_125_lists_name_the_mods_of_that_item(self):
        order, required = self.text("LOAD-ORDER.txt"), self.text("REQUIRED-MODS.txt")
        self.assertIn("MNO 1.2.4", order)                  # the load order did not change since 1.2.4
        for text in (order, required):
            self.assertIn("3836992660", text)              # Swedish Armed Forces - Combined pack
            for gone in ("3829171147", "3681748718", "3673908868", "3762023575", "3587091564"):
                self.assertNotIn(gone, text)

    def test_the_seahawk_stays_and_the_cost_lists_follow_the_tracker(self):
        # U.S. Navy 2027 dropped usn_mh-60r on 23 Dec 2026; MNO builds it from United States
        # Naval Aviation's file, so the unit is replaced, never removed.
        self.assertIn("aircraft/usn_mh-60r.ini", self.files)
        self.assertNotIn("aircraft/usn_mh-60r.ini", self.manifest["delete"])
        record = json.loads((ROOT / "integration/combat-costs/superseded-by-author.json").read_bytes())
        costs = self.text("systems/sest_weapon_costs.ini").casefold()
        for item in record["items"]:
            if item["kind"] == "weapon":
                self.assertNotIn(f"\n[{item['target'].casefold()}]\n", costs, item["target"])

    def test_gco_and_the_lrasm_seeker_are_as_published(self):
        world = json.loads(self.text("dynamic_campaigns/sest-world-regions-2028/campaign.json"))
        self.assertEqual(world["careerStarts"]["budget"], 3500)
        values = world["values"]
        self.assertLess(values["usn_fa-18e_blk3"], values["usn_f-35c"])
        self.assertEqual(values["usn_cg_ticonderoga"], 243)
        for name in ("dts_agm-158c-3", "f16_agm-158c-3", "usaf_b21_agm-158c", "usn_agm-158c-3"):
            self.assertIn("SeekerPassiveRange=25", self.text(f"ammunition_overwrite/{name}_SEST_stat.ini").replace(" ", ""))


if __name__ == "__main__":
    unittest.main()
