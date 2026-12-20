import json
from pathlib import Path
import sys
import tempfile
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import build_optional_profiles as opt
import make_load_order_profile as base
from test_load_order_profile import read_profile


class OptionalProfilesTests(unittest.TestCase):
    def setUp(self):
        self.text = base.LOAD_ORDER.read_text(encoding="utf-8")
        self.spec = json.loads(opt.SPEC.read_text(encoding="utf-8"))
        self.standard = [wid for _, wid, _ in base.rows(base.split(self.text)[0])]

    def test_game_parse_keeps_entire_baseline_in_order(self):
        blocks = opt.compile_profiles(self.text, self.spec)
        for label, block in blocks.items():
            name = f"MNO {base.version(self.text)} Test {self.spec['revision']} {label}"
            expected = self.standard + self.spec["profiles"][label]
            self.assertEqual(read_profile(block, name), [(i, True) for i in expected])
            self.assertEqual(len(set(expected)), len(expected))
            self.assertFalse(set(expected) & self.spec["blocked"].keys())

    def test_candidate_loader_replaces_only_published_loader(self):
        blocks = opt.compile_profiles(self.text, self.spec, True)
        for label, block in blocks.items():
            name = f"MNO {base.version(self.text)} Test {self.spec['revision']} {label} Local"
            got = read_profile(block, name)
            expected = [f"MNO-OptionalLoader-{self.spec['revision']}"] + self.standard[1:] + self.spec["profiles"][label]
            self.assertEqual(got, [(wid, True) for wid in expected])
            self.assertNotIn(base.MNO_LOADER, [wid for wid, _ in got])

    def test_kc10_requires_aar_first(self):
        self.spec["profiles"]["AAR KC10"].reverse()
        with self.assertRaisesRegex(ValueError, "dependency missing or out of order"):
            opt.compile_profiles(self.text, self.spec)

    def test_cannot_enable_blocked_mod(self):
        self.spec["profiles"]["XXL"] = ["3854800081"]
        with self.assertRaisesRegex(ValueError, "unknown or repeated"):
            opt.compile_profiles(self.text, self.spec)

    def test_baseline_conflict_is_not_silently_disabled(self):
        self.spec["items"]["3852242240"]["conflicts"].append(base.MNO)
        with self.assertRaisesRegex(ValueError, "incompatible"):
            opt.compile_profiles(self.text, self.spec)

    def test_baseline_drift_refused(self):
        text = self.text.replace(f"{len(self.standard)} entries", f"{len(self.standard) + 1} entries", 1)
        with self.assertRaisesRegex(ValueError, "header count"):
            opt.compile_profiles(text, self.spec)

    def test_hash_gate(self):
        with tempfile.TemporaryDirectory() as t:
            root = Path(t)
            native = root / "native.dll"
            native.write_bytes(b"native")
            wid = "3852242240"
            folder = root / wid / "1"
            folder.mkdir(parents=True)
            (folder / "_info.ini").write_text("[Language_en]\n")
            plugin = folder / "AARMod.dll"
            plugin.write_bytes(b"plugin")
            self.spec["native_sha256"] = opt.digest(native)
            self.spec["items"][wid]["dlls"][plugin.name] = opt.digest(plugin)
            self.assertEqual(opt.preflight(self.spec, root, native, ["AAR"]), [])
            rogue = folder / "other.dll"
            rogue.write_bytes(b"new")
            self.assertTrue(any("inventory changed" in x for x in opt.preflight(self.spec, root, native, ["AAR"])))
            rogue.unlink()
            plugin.write_bytes(b"changed")
            self.assertTrue(any("missing or changed" in x for x in opt.preflight(self.spec, root, native, ["AAR"])))
            plugin.unlink()
            self.assertTrue(opt.preflight(self.spec, root, native, ["AAR"]))
            native.write_bytes(b"wrong build")
            self.assertTrue(any("Native game DLL" in x for x in opt.preflight(self.spec, root, native, ["AAR"])))
            (root / wid / "_info.ini").write_text("[Language_en]\n")
            self.assertTrue(any("found 2" in x for x in opt.preflight(self.spec, root, native, ["AAR"])))

    def test_dcm_core_and_author_data_drift(self):
        with tempfile.TemporaryDirectory() as t:
            root = Path(t)
            def write(name):
                path = root / name
                path.parent.mkdir(parents=True, exist_ok=True)
                path.write_text("fixture")
                return path
            native = write("game.dll")
            sha = opt.digest(native)
            self.spec["native_sha256"] = self.spec["dcm_core_sha256"] = sha
            core = write("3813157776/DynamicCampaignMod.dll")
            for wid in self.spec["profiles"]["DCM Both"]:
                write(wid + "/_info.ini")
                item = self.spec["items"][wid]
                for f in item["dlls"]:
                    item["dlls"][f] = opt.digest(write(wid + "/" + f))
            self.spec["items"]["3849094699"]["data_files"] = {"x/a.json": sha}
            asset = write("3849094699/x/a.json")
            write("3849094699/settings.json").write_text("owner choices")
            def check(label="DCM Both"):
                return opt.preflight(self.spec, root, native, [label])
            self.assertEqual(check(), [])
            asset.write_text("new release")
            self.assertIn("x/a.json", check()[0])
            self.assertEqual(check("DCM Ground"), [])
            asset.unlink()
            self.assertIn("x/a.json", check()[0])
            write("3849094699/x/a.json")
            write("3849094699/new.ini")
            self.assertIn("new.ini", check("DCM Construction")[0])
            core.write_text("new version")
            self.assertIn("core", check("DCM Ground")[0])
            core.unlink()
            self.assertIn("core", check("DCM Ground")[0])
            write("3813157776/DynamicCampaignMod.dll")
            write("3813157776/2/DynamicCampaignMod.dll")
            self.assertIn("core", check("DCM Ground")[0])

    def test_legacy_aar_not_enabled(self):
        self.assertNotIn("3820705074", self.standard)
        self.assertNotIn("3820705074", opt.compile_profiles(self.text, self.spec)["AAR KC10"])


if __name__ == "__main__":
    unittest.main()
