"""MNO 1.2.8: 15 files over the published 1.2.7 Workshop item and four removed, rebuilt from this checkout."""
import hashlib
import importlib.util
import json
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
RELEASE = ROOT / "docs/releases/1.2.8"


def load(release):
    spec = importlib.util.spec_from_file_location("mno_rebuild_" + release.name.replace(".", ""), release / "rebuild.py")
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


rebuild = load(RELEASE)
before = load(ROOT / "docs/releases/1.2.7")
older = load(ROOT / "docs/releases/1.2.5")
older_126 = load(ROOT / "docs/releases/1.2.6")


class UpdateTests(unittest.TestCase):
    """The 1.2.8 update over the published 1.2.7 item: files replaced, one added, four removed."""

    def setUp(self):
        self.manifest, self.files = rebuild.manifest()

    def test_the_update_lies_over_the_127_item(self):
        self.assertEqual((self.manifest["format"], self.manifest["release"], self.manifest["item"], self.manifest["over"]),
                         (4, "1.2.8", "3849057685", "1.2.7"))
        published = before.expected()
        self.assertEqual({name for name in self.files if name not in published},
                         {"aircraft_overwrite/spa_f104g_SEST_review.ini"})
        self.assertEqual((len(self.files), len(self.manifest["delete"]), len(published), len(rebuild.expected())),
                         (15, 4, 6580, 6577))

    def test_the_stat_fixes_taken_out_leave_the_item(self):
        # Their values came from an article about another type (integration/stat-fixes/not-applied.tsv).
        # Nothing but the deletion takes a file out of an installed item.
        item = rebuild.expected()
        pack = ROOT / "integration/dist/SEST_Integration"
        for name in self.manifest["delete"]:
            self.assertNotIn(name, item)
            self.assertFalse((pack / name).exists(), name)
        shipped = {name for name in item if name.endswith("_SEST_stat.ini")}
        self.assertEqual({name for name in shipped if not (pack / name).is_file()},
                         {"ammunition_overwrite/usn_aim-120d3_w_SEST_stat.ini"})

    def test_every_change_of_the_pack_since_127_is_in_the_update(self):
        # A pack file that differs from the published one and is not listed would go up stale or
        # not at all: 1.2.4 lost its briefing card that way. The folders checked are the ones
        # whose published bytes are the builders' own output.
        item = rebuild.expected()
        pack = ROOT / "integration/dist/SEST_Integration"
        for folder in ("dynamic_campaigns/sest-world-regions-2028", "plugins/editor-places", "gco_briefing"):
            for path in sorted((pack / folder).rglob("*")):
                name = path.relative_to(pack).as_posix()
                if path.is_file():
                    self.assertIn(name, item)
                    self.assertEqual(hashlib.sha256(path.read_bytes()).hexdigest(), item[name], name)

    def test_the_new_things_are_in_the_files(self):
        options = rebuild.payload("plugins/sest_runtime.ini").decode("utf-8")
        for line in ("WorldSideChoice=1", "WorldStartPages=1", "AirfieldPreparation=1", "LoaderCheck=1", "StingrayWheelsOnly=1"):
            self.assertIn("\n" + line, options)
        costs = rebuild.payload("systems/sest_weapon_costs.ini").decode("utf-8")
        for name in ("wp_geran-1", "wp_9m55k", "spa_tank_170_f-104g"):
            self.assertIn(f"[{name}]", costs)
        self.assertIn("[wp_bm-30_smerch]", rebuild.payload("systems/sest_land_costs.ini").decode("utf-8"))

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
        self.assertTrue(readme.startswith(f"MNO 1.2.8 | WHAT CHANGED (Runtime {version})"))
        self.assertIn(f"SEST Runtime {version}. SEST_RUNTIME_README.txt", rebuild.payload("plugins/README.txt").decode("utf-8"))
        self.assertIn("Description=MNO 1.2.8. ", rebuild.payload("_info.ini").decode("utf-8"))

    def test_the_runtime_knows_dynamic_campaign_mod_107(self):
        images = json.loads((ROOT / "data/dcm-images.json").read_bytes())
        self.assertIn("a2c4bec8718f9b41520f5915a864056077cb72b5340296e73ae78cffe2b739ce", json.dumps(images))

    def test_the_build_receipt_describes_this_checkout(self):
        receipt = rebuild.receipt()
        self.assertEqual(receipt["status"], "compiled-not-gameplay-verified")
        self.assertIn("dotnet SDK 8.0.428", receipt["compiler"])
        self.assertEqual(set(receipt["files"]), set(rebuild.PLUGINS))


class PublishedItemTests(unittest.TestCase):
    """What the published items hold, read from the 1.2.5 to 1.2.7 records."""

    def setUp(self):
        self.manifest, self.files = older.manifest()

    def text(self, name):
        return older.payload(name).decode("utf-8")

    def test_the_125_record_still_describes_the_published_item(self):
        published = older.published()
        added = set(self.files) - set(published)
        self.assertEqual((len(added), len(set(self.files) & set(published)), len(self.manifest["delete"])), (40, 238, 6))
        self.assertEqual((len(older.expected()), len(older_126.expected()), len(before.expected())), (6574, 6574, 6580))

    def test_the_126_and_127_files_keep_their_published_bytes(self):
        for release in (older_126, before):
            _, files = release.manifest()
            for name, digest in files.items():
                if name in ("_info.ini", "Gallery/specs.js") or name.startswith("plugins/") and not name.endswith(".dll"):
                    self.assertEqual(hashlib.sha256(release.payload(name)).hexdigest(), digest, name)

    def test_the_generated_forces_scenarios_are_in_the_item(self):
        folder = "missions/MNO Generated Forces/"
        self.assertEqual(len([name for name in self.files if name.startswith(folder)]), 23)
        self.assertIn("GeneratedForces=1", self.text("plugins/sest_runtime.ini"))

    def test_the_lists_name_the_mods_of_this_item(self):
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
