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
    """The nine-file 1.2.3 update over the published 1.2.2 item."""

    def setUp(self):
        self.manifest, self.files = rebuild.manifest()
        self.published = json.loads((ROOT / "docs/releases/1.2.2/update.json").read_bytes())

    def test_the_update_is_nine_files_of_the_122_item(self):
        self.assertEqual(len(self.files), 9)
        self.assertEqual(len(self.manifest["known"]), 5893)
        self.assertEqual(self.manifest["known"], sorted(self.manifest["known"]))
        self.assertEqual(self.manifest["essential"], self.published["essential"])
        self.assertEqual((self.manifest["release"], self.manifest["item"], self.manifest["over"]),
                         ("1.2.3", "3849057685", "1.2.2"))

    def test_campaigns_and_texts_match_the_manifest(self):
        made = 0
        for name, digest in self.files.items():
            data = rebuild.payload(name)
            if data is None:
                self.assertIn(Path(name).name, rebuild.PLUGINS)
                continue
            made += 1
            self.assertEqual(hashlib.sha256(data).hexdigest(), digest, name)
        self.assertEqual(made, 6)

    def test_the_update_folder_holds_only_the_texts(self):
        held = {p.relative_to(RELEASE / "update").as_posix() for p in (RELEASE / "update").rglob("*") if p.is_file()}
        self.assertEqual(held, {"_info.ini", "WORLD-CAMPAIGN-READ-ME.txt", "plugins/SEST_RUNTIME_README.txt"})

    def test_each_text_differs_from_122_only_where_123_says(self):
        old = ROOT / "docs/releases/1.2.2/update"
        new = RELEASE / "update"
        self.assertEqual((old / "_info.ini").read_text().replace("Description=MNO 1.2.2. ", "Description=MNO 1.2.3. "),
                         (new / "_info.ini").read_text())
        self.assertEqual((old / "WORLD-CAMPAIGN-READ-ME.txt").read_text().replace("1,733 buy entries", "1,732 buy entries"),
                         (new / "WORLD-CAMPAIGN-READ-ME.txt").read_text())
        count = len(json.loads(campaigns.build("dynamic_campaigns/sest-world-regions-2028/campaign.json"))["catalogue"])
        self.assertEqual(count, 1732)
        self.assertEqual((new / "plugins/SEST_RUNTIME_README.txt").read_bytes(),
                         (ROOT / "integration/edition/overrides/plugins/SEST_RUNTIME_README.txt").read_bytes())

    def test_the_readme_names_the_runtime_that_is_compiled(self):
        source = (ROOT / "integration/beta-feature-parity/runtime/RuntimeFixesMod.cs").read_text()
        version = source.split('internal const string Version = "', 1)[1].split('"', 1)[0]
        text = (RELEASE / "update/plugins/SEST_RUNTIME_README.txt").read_text()
        self.assertIn(f"SEST Runtime {version} (Modern Naval Operations)", text)
        self.assertIn(f"MNO 1.2.3 | WHAT CHANGED (Runtime {version})", text)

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
            broken = json.loads((RELEASE / "update.json").read_bytes())
            broken["known"].append("plugins/Extra.dll")
            (fake / "update.json").write_text(json.dumps(broken))
            rebuild.HERE = fake
            try:
                with self.assertRaisesRegex(ValueError, "known is not the path list"):
                    rebuild.manifest()
                broken["known"].pop()
                broken["baseline"][0]["sha256"] = "0" * 64
                (fake / "update.json").write_text(json.dumps(broken))
                with self.assertRaisesRegex(ValueError, "baseline is not the 1.2.2 bytes"):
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


if __name__ == "__main__":
    unittest.main()
