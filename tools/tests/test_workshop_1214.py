"""MNO 1.2.14: the update over the published 1.2.13 Workshop item, rebuilt from this checkout."""
import hashlib
import importlib.util
import json
import re
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
RELEASE = ROOT / "docs/releases/1.2.14"


def load(release):
    spec = importlib.util.spec_from_file_location("mno_rebuild_" + release.name.replace(".", ""), release / "rebuild.py")
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


rebuild = load(RELEASE)
before = load(ROOT / "docs/releases/1.2.13")
older_1212 = load(ROOT / "docs/releases/1.2.12")
older_1211 = load(ROOT / "docs/releases/1.2.11")
older_1210 = load(ROOT / "docs/releases/1.2.10")
older_129 = load(ROOT / "docs/releases/1.2.9")
older_128 = load(ROOT / "docs/releases/1.2.8")
older_127 = load(ROOT / "docs/releases/1.2.7")
older = load(ROOT / "docs/releases/1.2.5")
older_126 = load(ROOT / "docs/releases/1.2.6")
# Anchor Chain, Combat Cost Tracker, MORE SU-24M VARIANTS, Type 23 [OLD], Lynx [OLD], and the
# four tools MNO has its own windows for: Contact Log, Coordinated Strike, Better TacMap, Group Manager.
LEFT = {"3380210757", "3807187341", "3716049886", "3378409795", "3373356293",
        "3819427362", "3806686336", "3768036424", "3818251045"}


class UpdateTests(unittest.TestCase):
    """The 1.2.14 update over the published 1.2.13 item: files replaced, new ones added, patches for the mods that left removed."""

    def setUp(self):
        self.manifest, self.files = rebuild.manifest()

    def test_the_update_lies_over_the_1213_item(self):
        self.assertEqual((self.manifest["format"], self.manifest["release"], self.manifest["item"], self.manifest["over"]),
                         (4, "1.2.14", "3849057685", "1.2.13"))
        published = before.expected()
        new = {name for name in self.files if name not in published}
        self.assertEqual((len(self.files), len(new), len(self.manifest["delete"]), len(published), len(rebuild.expected())),
                         (81, 23, 3, 7081, 7101))
        self.assertEqual(new, {
            "MOD-LIST.txt",
            "aircraft/usn_fa_47.ini", "aircraft/usn_fa_47_squadrons.ini",
            "aircraft_overwrite/usn_fa_47_SEST_aar.ini", "aircraft_overwrite/usn_fa_47_SEST_review.ini",
            "aircraft_overwrite/usaf_f_47_SEST_review.ini", "aircraft_overwrite/usn_fa_xx_SEST_review.ini",
            "land_units_overwrite/usa_airbase_6thGEN_variants_SEST_review.ini",
            "vessels_overwrite/usn_cvn_united_states_late_variants_SEST_review.ini",
            # The nine mods that left: the Wildcat of MNO's own, old ids for saves, and two
            # patches for units that leaned on the retired Lynx and Type 23.
            "aircraft/rn_wildcat.ini", "aircraft/rn_wildcat_squadrons.ini", "aircraft_overwrite/rn_wildcat_SEST_stat.ini",
            "ammunition/mno_martlet.ini", "ammunition/mno_sea_venom.ini",
            "aircraft/rn_lynx.ini", "aircraft/rn_lynx_squadrons.ini",
            "aircraft/wp_su-24sm3.ini", "aircraft/wp_su-24sm3_squadrons.ini",
            "vessels/rn_type23_variants.ini", "vessels/rn_type23_refit_variants.ini",
            "vessels_overwrite/rn_type23_Reload_SEST.ini",
            "vessels_overwrite/bra_type22b12_navy_SEST.ini", "aircraft_overwrite/de_sea_lynx_mk88_navy_SEST.ini"})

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

    def test_every_change_of_the_pack_since_1213_is_in_the_update(self):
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
        for unit in ("usn_fa_47", "usaf_f_47_aurora"):
            self.assertIn(unit, world["values"])
        sold = json.dumps(world["catalogue"])
        self.assertIn('"usn_fa_47"', sold)
        for hidden in ("usaf_f_47", "usn_fa_xx"):
            self.assertNotIn(f'"{hidden}"', sold)
        self.assertIn("[usn_fa_47]", rebuild.payload("systems/sest_aircraft_costs.ini").decode("utf-8"))
        switches = rebuild.payload("plugins/sest_runtime.ini").decode("utf-8").replace("\r\n", "\n")
        for name in ("ShippingCanals", "CanalLimits", "WorldLift", "WorldLandWar", "WorldUnitLists", "BaseDamage",
                     "AircraftGrouping", "GalleryLink", "PalletStrikes", "SalvosFlyOn"):
            self.assertIn(f"\n{name}=1", switches)

    def test_the_load_order_is_the_old_one_without_the_nine_mods_that_left(self):
        # Everything that stays keeps its place, so nothing changes which file wins; the paste-in
        # profile now has the name the Mod Manager's own offer has.
        now, was = (text.replace("\r\n", "\n") for text in (rebuild.payload("LOAD-ORDER.txt").decode("utf-8"),
                                                            older_1211.payload("LOAD-ORDER.txt").decode("utf-8")))
        entries = [re.findall(r"^Mod\d+Directory=(\d+)$", text, re.M) for text in (now, was)]
        self.assertEqual(len(entries[0]), 214)
        self.assertEqual(entries[0], [item for item in entries[1] if item not in LEFT])
        self.assertEqual(len(entries[1]) - len(entries[0]), len(LEFT))
        self.assertIn("[LoadOrderProfile_MNO recommended order]\nNumberOfModFiles=214\n", now)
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
        self.assertIn("1.2.14", text)
        order = rebuild.payload("LOAD-ORDER.txt").decode("utf-8")
        for item in re.findall(r"^Mod\d+Directory=(\d+)", order, re.M):
            if item not in ("3857664985", "3849057685"):     # MNO Loader and MNO themselves
                self.assertIn(item, text)

    def test_the_hidden_fighters_still_load(self):
        # Careers and missions save unit ids: the two are hidden, never deleted.
        for name in ("usaf_f_47", "usn_fa_xx"):
            self.assertIn(f"aircraft_overwrite/{name}_SEST_review.ini", self.files)

    def test_only_patches_for_the_mods_that_left_are_removed(self):
        for name in self.manifest["delete"]:
            self.assertRegex(name, r"_overwrite/(rn_type23|rn_lynx|rn_sea|wp_su-24sm3)", name)

    def test_every_navy_has_seven_painted_officers(self):
        faces = [name for name in rebuild.expected() if re.fullmatch(r"gco_commanders/mno_\w+_0\d\.jpg", name)]
        navies = {name.rsplit("_", 1)[0] for name in faces}
        self.assertEqual((len(faces), len(navies)), (308, 44))
        self.assertIn("gco_commanders/mno_rsn", navies)

    def test_the_russian_airbase_has_its_new_aircraft(self):
        text = (ROOT / "integration/dist/SEST_Integration/land_units/wp_airbase_modern.ini").read_text(encoding="utf-8")
        self.assertIn("wp_il-20m=Default,2", text)
        self.assertIn("wp_a40=Default,4", text)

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
        self.assertTrue(readme.startswith(f"MNO 1.2.14 | WHAT CHANGED (Runtime {version})"))
        self.assertIn(f"SEST Runtime {version}. SEST_RUNTIME_README.txt", rebuild.payload("plugins/README.txt").decode("utf-8"))
        self.assertIn("Description=MNO 1.2.14. ", rebuild.payload("_info.ini").decode("utf-8"))

    def test_the_runtime_knows_dynamic_campaign_mod_107(self):
        images = json.loads((ROOT / "data/dcm-images.json").read_bytes())
        self.assertIn("a2c4bec8718f9b41520f5915a864056077cb72b5340296e73ae78cffe2b739ce", json.dumps(images))

    def test_the_build_receipt_describes_this_checkout(self):
        receipt = rebuild.receipt()
        self.assertEqual(receipt["status"], "compiled-not-gameplay-verified")
        self.assertIn("dotnet SDK 8.0.428", receipt["compiler"])
        self.assertEqual(set(receipt["files"]), set(rebuild.PLUGINS))


class PublishedItemTests(unittest.TestCase):
    """What the published items hold, read from the 1.2.5 to 1.2.13 records."""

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
                          len(older_1212.expected()), len(before.expected())),
                         (6574, 6574, 6580, 6577, 6577, 6937, 6917, 6931, 7081))

    def test_the_126_to_1213_files_keep_their_published_bytes(self):
        for release in (older_126, older_127, older_128, older_129, older_1210, older_1211, older_1212, before):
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
