import hashlib
import importlib.util
import json
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
RELEASE = ROOT / "docs/releases/1.2.3"
sys.path.insert(0, str(RELEASE))
import campaigns
# Each release folder has its own rebuild.py: load this one under its own name.
_spec = importlib.util.spec_from_file_location("rebuild_123", RELEASE / "rebuild.py")
rebuild = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(rebuild)
sys.path.pop(0)


class CampaignTests(unittest.TestCase):
    """MNO 1.2.3's GCO campaigns: the published 1.2.2 ones without units the default build lacks."""

    def setUp(self):
        self.rules = campaigns.recipe()
        manifest = json.loads((ROOT / "docs/releases/1.2.2/update.json").read_bytes())
        self.published = {x["path"]: x["sha256"] for x in manifest["files"]}

    def test_every_published_gco_campaign_is_covered(self):
        expected = {name for name in self.published if name.endswith("/campaign.json")}
        self.assertEqual(set(self.rules["campaigns"]), expected)
        self.assertEqual(len(expected), 3)

    def test_the_base_is_the_published_122_file(self):
        for name, entry in self.rules["campaigns"].items():
            with self.subTest(campaign=name):
                self.assertEqual(entry["base"], self.published[name])
                self.assertEqual(hashlib.sha256((campaigns.BASE / name).read_bytes()).hexdigest(), entry["base"])

    def test_only_the_dropped_units_change(self):
        drop = set(self.rules["drop_units"])
        self.assertIn("usaf_e-3c", drop)
        for name, entry in self.rules["campaigns"].items():
            with self.subTest(campaign=name):
                data = campaigns.build(name)
                self.assertEqual(hashlib.sha256(data).hexdigest(), entry["sha256"])
                before = json.loads((campaigns.BASE / name).read_bytes())
                after = json.loads(data)
                self.assertEqual(data, json.dumps(after, indent=2).encode())
                self.assertEqual([e for e in before["catalogue"] if e["unit"] not in drop], after["catalogue"])
                self.assertEqual(len(before["catalogue"]) - len(after["catalogue"]), len(drop))
                self.assertEqual({k: v for k, v in before["values"].items() if k not in drop}, after["values"])
                self.assertEqual(list(after["values"]), [k for k in before["values"] if k not in drop])
                for key in before:
                    if key not in ("catalogue", "values"):
                        self.assertEqual(before[key], after[key], key)
                self.assertEqual(list(before), list(after))

    def test_no_dropped_unit_is_named_anywhere(self):
        for name in self.rules["campaigns"]:
            data = campaigns.build(name)
            for unit in self.rules["drop_units"]:
                with self.subTest(campaign=name, unit=unit):
                    self.assertEqual(list(campaigns.uses(json.loads(data), unit)), [])
                    self.assertNotIn(unit.encode(), data)

    def test_the_other_sentries_stay_on_sale(self):
        for name in self.rules["campaigns"]:
            after = json.loads(campaigns.build(name))
            for unit in ("usaf_e-3a", "usaf_e-3g"):
                with self.subTest(campaign=name, unit=unit):
                    entry = [e for e in after["catalogue"] if e["unit"] == unit]
                    self.assertEqual(len(entry), 1)
                    self.assertEqual((entry[0]["side"], entry[0]["tier"], entry[0].get("aircraft")), ("blue", 3, True))
                    self.assertEqual(after["values"][unit], 242)

    def test_a_changed_base_or_a_unit_still_in_use_stops_the_edit(self):
        name = "dynamic_campaigns/sest-gco-northern-sea-route-2028/campaign.json"
        source = (campaigns.BASE / name).read_bytes()
        base = self.rules["campaigns"][name]["base"]
        with self.assertRaises(ValueError):
            campaigns.fixed(source, "0" * 64, ["usaf_e-3c"])
        with self.assertRaises(ValueError):
            campaigns.fixed(source, base, ["sest_no_such_unit"])
        data = json.loads(source)
        data["forces"][0]["units"].append("usaf_e-3c x2")
        used = json.dumps(data, indent=2).encode()
        with self.assertRaisesRegex(ValueError, "still used at /forces/0/units/1"):
            campaigns.fixed(used, hashlib.sha256(used).hexdigest(), ["usaf_e-3c"])

    def test_uses_finds_keys_and_values(self):
        node = {"yards": {"usaf_e-3c": ["x"]}, "wings": [{"aircraft": "usaf_e-3c,Default"}], "other": ["usaf_e-3a"]}
        self.assertEqual(sorted(campaigns.uses(node, "usaf_e-3c")), ["/wings/0/aircraft", "/yards/usaf_e-3c"])


class UpdateTests(unittest.TestCase):
    """The 1.2.3 update over the published 1.2.2 item: files added, replaced and removed."""

    GCO = "dynamic_campaigns/sest-world-regions-2028/campaign.json"
    REGIONAL = ("dynamic_campaigns/sest-gco-northern-flank-2028/", "dynamic_campaigns/sest-gco-northern-sea-route-2028/",
                "dynamic_campaigns/sea_regions_northern_flank.json", "dynamic_campaigns/sea_regions_northern_sea_route.json")
    RENAMED = ("usn_aim-120d-3_w", "usn_aim-120d3_w")

    def setUp(self):
        self.manifest, self.files = rebuild.manifest()
        self.published = json.loads((ROOT / "docs/releases/1.2.2/update.json").read_bytes())
        self.before = rebuild.published()
        self.delete = set(self.manifest["delete"])

    def test_the_update_adds_replaces_and_removes_files_of_the_122_item(self):
        self.assertEqual(len(self.before), 5893)
        added = set(self.files) - set(self.before)
        self.assertEqual((len(added), len(set(self.files) & set(self.before)), len(self.delete)), (847, 30, 200))
        self.assertEqual(len(self.manifest["known"]), 5893 - 200 + 847)
        self.assertEqual(self.manifest["known"], sorted(self.manifest["known"]))
        self.assertEqual(self.manifest["delete"], sorted(self.delete))
        self.assertEqual(self.manifest["essential"], self.published["essential"])
        self.assertEqual((self.manifest["format"], self.manifest["release"], self.manifest["item"], self.manifest["over"]),
                         (2, "1.2.3", "3849057685", "1.2.2"))
        self.assertEqual(set(rebuild.expected()), set(self.manifest["known"]))
        lower = [name.lower() for name in self.manifest["known"]]
        self.assertEqual(len(lower), len(set(lower)), "two paths differ only by case")

    def test_the_f35c_asks_for_the_sidewinder_its_author_ships(self):
        """Fourth small fix of 23 Dec 2026: F-35C Alt. Loadouts renamed usn_aim-9xb2+ to usn_aim-9x3 on 20 Dec."""
        name = "aircraft/usn_f-35c.ini"
        before = {x["path"]: x["sha256"] for x in self.manifest["baseline"]}[name]
        self.assertEqual(before, self.before[name])
        fixed = rebuild.payload(name)
        self.assertEqual(hashlib.sha256(fixed).hexdigest(), self.files[name])
        self.assertNotIn(b"usn_aim-9xb2+", fixed)
        self.assertEqual(fixed.count(b"=usn_aim-9x3\n"), 46)
        self.assertEqual(len(fixed), 43022)

    def test_the_published_list_is_the_122_record_but_for_the_hull_the_game_measured(self):
        differ = {x["path"] for x in self.published["files"] if self.before[x["path"]] != x["sha256"]}
        self.assertEqual(differ, rebuild.MEASURED_AT_UPLOAD)
        self.assertNotIn("Gallery/horizon-1920.jpg", self.before)
        self.assertNotIn("Gallery/horizon-1920.jpg", self.manifest["known"])

    def test_every_file_but_the_plugins_rebuilds_from_this_checkout(self):
        made = 0
        for name, digest in self.files.items():
            data = rebuild.payload(name, digest=digest, sources=self.manifest["sources"])
            if data is None:
                self.assertIn(Path(name).name, rebuild.PLUGINS)
                continue
            made += 1
            self.assertEqual(hashlib.sha256(data).hexdigest(), digest, name)
        self.assertEqual(made, len(self.files) - 3)

    def test_the_update_folder_holds_only_what_the_builders_do_not_reproduce(self):
        held = {p.relative_to(RELEASE / "update").as_posix() for p in (RELEASE / "update").rglob("*") if p.is_file()}
        self.assertEqual(held, {
            "_info.ini", "CREDITS.txt", "WORLD-CAMPAIGN-READ-ME.txt", "plugins/README.txt", "plugins/SEST_RUNTIME_README.txt",
            "Gallery/catalogue.js", "Gallery/PHOTO_CREDITS.txt", "Gallery/data/unit_image_mapping.csv",
            "aircraft/usn_f-35c.ini",
            "aircraft/usn_fa-18e.ini", "aircraft/usn_fa-18f.ini", "aircraft/usn_fa-18f_blk3.ini",
            "ammunition_overwrite/usn_aim-120d3_w_SEST_stat.ini", "systems/sest_weapon_costs.ini"})
        self.assertLessEqual(held, set(self.files))
        for name in held:
            for source in self.manifest["sources"]:
                built = ROOT / source / name
                if built.is_file():
                    self.assertNotEqual(hashlib.sha256(built.read_bytes()).hexdigest(), self.files[name],
                                        f"{name} is in {source}: it does not belong in update/")

    def test_the_texts_say_what_123_changes(self):
        old = ROOT / "docs/releases/1.2.2/update"
        new = RELEASE / "update"
        self.assertEqual((old / "_info.ini").read_text().replace("Description=MNO 1.2.2. ", "Description=MNO 1.2.3. ")
                         .replace("five Task Force campaigns", "six Task Force campaigns"), (new / "_info.ini").read_text())
        world = rebuild.gco()
        text = (new / "WORLD-CAMPAIGN-READ-ME.txt").read_text()
        self.assertIn("%d bases, %d forces, %d patrols and 1,732 buy entries." % (
            len(world["bases"]), len(world["forces"]), len(world["patrols"])), text)
        self.assertEqual(len(world["catalogue"]), 1732)
        for line in ("THE ARCTIC", "GCO: NORTHERN FLANK 2028 AND GCO: NORTHERN SEA ROUTE 2028", "LAND FORCES",
                     "no longer opens", "Northern Watch, under Campaigns"):
            self.assertIn(line, text)
        self.assertNotIn("A second [Dynamic] entry", text)
        self.assertEqual((new / "plugins/SEST_RUNTIME_README.txt").read_bytes(),
                         (ROOT / "integration/edition/overrides/plugins/SEST_RUNTIME_README.txt").read_bytes())
        self.assertIn("editor-places", (new / "plugins/README.txt").read_text())

    def test_the_credits_count_what_the_item_holds(self):
        text = (RELEASE / "update/CREDITS.txt").read_text(encoding="utf-8")
        pictures = sum(1 for name in self.manifest["known"] if name.startswith("ui/profiles/") and name.endswith(".png"))
        self.assertIn(f"The {pictures} encyclopedia pictures in ui/profiles/", text)
        self.assertIn("campaigns/sest-northern-watch/art/ribbons/SOURCES.txt", text)
        self.assertIn("campaigns/sest-northern-watch/art/ribbons/SOURCES.txt", self.files)
        for hull in (name for name in self.delete if name.startswith("vessels/")):
            self.assertNotIn(f"  {hull}\n", text, hull)

    def test_gco_is_122_without_the_e3c_with_the_arctic_and_national_land_forces(self):
        world = rebuild.gco()
        step = json.loads(campaigns.build(self.GCO))
        self.assertEqual((len(world["bases"]), len(world["forces"]), len(world["patrols"])),
                         (len(step["bases"]) + 14, len(step["forces"]) + 17, len(step["patrols"]) + 5))
        self.assertEqual(world["bases"][:len(step["bases"])], step["bases"])
        self.assertEqual(world["catalogue"], step["catalogue"])
        self.assertEqual(step["careerStarts"]["budget"], 500)
        self.assertEqual(world["careerStarts"], dict(step["careerStarts"], budget=3500))
        self.assertNotIn(b"usaf_e-3c", json.dumps(world).encode())
        changed = {nation for section in ("garrisons", "airDefence", "troops") for nation in step["ground"][section]
                   if step["ground"][section][nation] != world["ground"][section][nation]}
        self.assertEqual(len(changed), 33)
        self.assertEqual({k: v for k, v in world["ground"].items() if k not in ("garrisons", "airDefence", "troops")},
                         {k: v for k, v in step["ground"].items() if k not in ("garrisons", "airDefence", "troops")})
        counts = json.loads(rebuild.operations(world))["counts"]
        for key in rebuild.COUNTED:
            self.assertEqual(counts[key], len(world[key]), key)

    def test_the_regional_campaigns_leave_and_northern_watch_arrives(self):
        for name in self.before:
            if name.startswith(self.REGIONAL):
                self.assertIn(name, self.delete, name)
        self.assertFalse([name for name in self.manifest["known"] if name.startswith(self.REGIONAL)])
        self.assertIn("dynamic_campaigns/sea_regions_world.json", self.manifest["known"])
        watch = [name for name in self.files if name.startswith(("campaigns/sest-northern-watch/", "missions/Northern Watch/"))]
        self.assertEqual(len(watch), 172)
        self.assertFalse(set(watch) & set(self.before))

    def test_every_hull_copy_that_leaves_has_its_reload_patch(self):
        hulls = [name for name in self.delete if name.startswith("vessels/")]
        self.assertEqual(len(hulls), 187)
        for hull in hulls:
            patch = "vessels_overwrite/" + Path(hull).stem + "_Reload_SEST.ini"
            self.assertIn(patch, self.manifest["known"], hull)
        self.assertNotIn("vessels/usn_lhd_wasp.ini", self.delete)
        self.assertNotIn("vessels_overwrite/usn_lhd_wasp_Reload_SEST.ini", self.manifest["known"])

    def test_the_renamed_missile_is_followed(self):
        old, new = self.RENAMED
        for name in ("aircraft/usn_fa-18e.ini", "aircraft/usn_fa-18f.ini", "aircraft/usn_fa-18f_blk3.ini"):
            text = (RELEASE / "update" / name).read_text(encoding="utf-8")
            self.assertNotIn(old, text, name)
            self.assertIn(new, text, name)
        costs = (RELEASE / "update/systems/sest_weapon_costs.ini").read_text(encoding="utf-8")
        self.assertIn(f"[{old}]", costs)
        self.assertIn(f"[{new}]", costs)
        self.assertIn(f"ammunition_overwrite/{old}_SEST_stat.ini", self.delete)
        stub = (RELEASE / f"update/ammunition_overwrite/{new}_SEST_stat.ini").read_text(encoding="utf-8")
        self.assertTrue(stub.startswith(f"#!extend ammunition/{new}.ini"))

    def test_the_readme_names_the_runtime_that_is_compiled(self):
        source = (ROOT / "integration/beta-feature-parity/runtime/RuntimeFixesMod.cs").read_text()
        version = source.split('internal const string Version = "', 1)[1].split('"', 1)[0]
        text = (RELEASE / "update/plugins/SEST_RUNTIME_README.txt").read_text()
        self.assertIn(f"SEST Runtime {version} (Modern Naval Operations)", text)
        self.assertIn(f"MNO 1.2.3 | WHAT CHANGED (Runtime {version})", text)
        self.assertIn(f"SEST Runtime {version}. SEST_RUNTIME_README.txt", (RELEASE / "update/plugins/README.txt").read_text())

    def test_the_build_receipt_describes_this_checkout(self):
        receipt = rebuild.receipt()
        self.assertEqual(receipt["status"], "compiled-not-gameplay-verified")
        self.assertIn("dotnet SDK 8.0.428", receipt["compiler"])
        self.assertEqual(set(receipt["files"]), set(rebuild.PLUGINS))

    def test_a_changed_manifest_is_refused(self):
        saved = rebuild.HERE
        with tempfile.TemporaryDirectory() as scratch:
            fake = Path(scratch) / "releases" / "1.2.3"
            fake.mkdir(parents=True)
            (fake.parent / "1.2.2").mkdir()
            (fake.parent / "1.2.2" / "update.json").write_bytes((ROOT / "docs/releases/1.2.2/update.json").read_bytes())
            (fake / "published-1.2.2.sha256").write_bytes((RELEASE / "published-1.2.2.sha256").read_bytes())
            good = (RELEASE / "update.json").read_bytes()

            def refused(change, message):
                broken = json.loads(good)
                change(broken)
                (fake / "update.json").write_text(json.dumps(broken))
                with self.assertRaisesRegex(ValueError, message):
                    rebuild.manifest()

            rebuild.HERE = fake
            try:
                refused(lambda m: m["known"].append("plugins/Extra.dll"), "known is not the path list")
                refused(lambda m: m["baseline"][0].update(sha256="0" * 64), "baseline is not the 1.2.2 bytes")
                refused(lambda m: m["delete"].append("plugins/Never-Shipped.dll"), "delete must name 1.2.2 files")
                refused(lambda m: m["delete"].append(m["files"][0]["path"]), "delete must name 1.2.2 files")
                refused(lambda m: m["known"].append(m["delete"][0]), "known is not the path list")
                (fake / "published-1.2.2.sha256").write_text("0" * 64 + "  _info.ini\n")
                (fake / "update.json").write_bytes(good)
                with self.assertRaisesRegex(ValueError, "published-1.2.2.sha256 is not the path list"):
                    rebuild.manifest()
            finally:
                rebuild.HERE = saved


class PcScriptTests(unittest.TestCase):
    """The PC scripts: launchers name real scripts and actions, and nothing uploads."""

    LAUNCHERS = {"0-Status.cmd": ("Test-MNO-123.ps1", "Status"), "1-Test-Install.cmd": ("Test-MNO-123.ps1", "Install"),
                 "2-Test-Restore.cmd": ("Test-MNO-123.ps1", "Restore"), "3-Stage.cmd": ("Publish-MNO-123.ps1", "Stage"),
                 "4-Finish.cmd": ("Publish-MNO-123.ps1", "Finish"), "5-Verify.cmd": ("Publish-MNO-123.ps1", "Verify")}

    def test_each_launcher_runs_a_known_action(self):
        self.assertEqual({p.name for p in RELEASE.glob("*.cmd")}, set(self.LAUNCHERS))
        for name, (script, action) in self.LAUNCHERS.items():
            with self.subTest(launcher=name):
                text = (RELEASE / name).read_text()
                self.assertIn(f'-File "%~dp0{script}" -Action {action} %*', text)
                source = (RELEASE / script).read_text()
                actions = source.split("[ValidateSet(", 1)[1].split(")", 1)[0]
                self.assertIn(f"'{action}'", actions)

    def test_the_scripts_are_ascii_for_windows_powershell(self):
        for name in ("Publish-MNO-123.ps1", "Test-MNO-123.ps1"):
            (RELEASE / name).read_bytes().decode("ascii")

    def test_the_scripts_target_the_permanent_item_and_never_upload(self):
        for name in ("Publish-MNO-123.ps1", "Test-MNO-123.ps1"):
            text = (RELEASE / name).read_text()
            self.assertIn("3849057685", text)
            self.assertNotIn("3812461539", text)
            for word in ("steamcmd", "Invoke-WebRequest", "Invoke-RestMethod", "Start-Process", "Remove-Item"):
                self.assertNotIn(word.lower(), text.lower(), f"{name}: {word}")

    def test_staging_refuses_an_item_with_the_test_files(self):
        text = (RELEASE / "Publish-MNO-123.ps1").read_text()
        self.assertIn("Run 2-Test-Restore.cmd first", text)
        self.assertIn("This is not the published MNO 1.2.2 release", text)

    def test_staging_checks_every_kept_file_and_leaves_out_what_123_removes(self):
        text = (RELEASE / "Publish-MNO-123.ps1").read_text()
        self.assertIn("published-1.2.2.sha256", text)
        self.assertIn("that are not the published 1.2.2. Nothing was staged.", text)
        self.assertIn("foreach($rel in $manifest.delete){$skip[$rel]=$true}", text)
        self.assertIn("A file 1.2.3 removes is still there", text)
        self.assertIn("'Gallery/horizon-1920.jpg'", text)

    def test_a_file_that_leaves_the_item_is_moved_not_erased(self):
        text = (RELEASE / "Test-MNO-123.ps1").read_text()
        self.assertIn("[IO.File]::Move($from,$to)", text)
        self.assertNotIn("[IO.File]::Delete", text)
        self.assertIn("[IO.Directory]::Delete($folder,$false)", text)   # an empty folder only


if __name__ == "__main__":
    unittest.main()
