"""MNO 1.2.5: an update of the published 1.2.3 Workshop item, rebuilt from this checkout."""
import hashlib
import importlib.util
import json
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
RELEASE = ROOT / "docs/releases/1.2.5"
spec = importlib.util.spec_from_file_location("mno_13_rebuild", RELEASE / "rebuild.py")
rebuild = importlib.util.module_from_spec(spec)
spec.loader.exec_module(rebuild)


class UpdateTests(unittest.TestCase):
    """The 1.2.5 update over the published 1.2.3 item: files added, replaced and removed."""

    def setUp(self):
        self.manifest, self.files = rebuild.manifest()
        self.before = rebuild.published()
        self.delete = set(self.manifest["delete"])

    def test_the_update_adds_replaces_and_removes_files_of_the_123_item(self):
        self.assertEqual((self.manifest["format"], self.manifest["release"], self.manifest["item"], self.manifest["over"]),
                         (2, "1.2.5", "3849057685", "1.2.3"))
        added = set(self.files) - set(self.before)
        self.assertEqual((len(added), len(set(self.files) & set(self.before)), len(self.delete)), (40, 238, 6))
        self.assertEqual(len(self.manifest["known"]), len(self.before) + len(added) - len(self.delete))
        self.assertEqual(len(rebuild.expected()), 6574)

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
        # 20 at publication; three more since, whose builders moved on after 1.2.5 went up (GCO's
        # campaign.json and sest_operations.json and the Gallery's specs.js, when Africa and
        # Antarctica joined GCO on 24 December 2026).
        self.assertEqual(len(held), 23)
        self.assertLessEqual(held, set(self.files))
        for name in held:
            for source in self.manifest["sources"]:
                built = ROOT / source / name
                if built.is_file():
                    self.assertNotEqual(hashlib.sha256(built.read_bytes()).hexdigest(), self.files[name],
                                        f"{name} is in {source}: it does not belong in update/")

    def test_the_generated_forces_scenarios_join_the_item(self):
        folder = "missions/MNO Generated Forces/"
        new = {name for name in self.files if name.startswith(folder)}
        self.assertEqual(len(new), 23)                     # 22 scenarios and the folder's _info.ini
        self.assertIn(folder + "_info.ini", new)
        self.assertFalse([name for name in self.before if name.startswith(folder)])
        ini = rebuild.payload("plugins/sest_runtime.ini").decode("utf-8")
        self.assertIn("GeneratedForces=1", ini)

    def test_the_lists_name_the_mods_of_this_update(self):
        order = rebuild.payload("LOAD-ORDER.txt").decode("utf-8")
        required = rebuild.payload("REQUIRED-MODS.txt").decode("utf-8")
        self.assertIn("MNO 1.2.4", order)                  # the load order did not change in 1.2.5
        for text in (order, required):
            self.assertIn("3836992660", text)              # Swedish Armed Forces - Combined pack
            for gone in ("3829171147", "3681748718", "3673908868", "3762023575", "3587091564"):
                self.assertNotIn(gone, text)

    def test_the_seahawk_stays_and_the_cost_lists_follow_the_tracker(self):
        # U.S. Navy 2027 dropped usn_mh-60r on 23 Dec 2026; MNO builds it from United States
        # Naval Aviation's file, so the unit is replaced, never removed.
        self.assertIn("aircraft/usn_mh-60r.ini", self.files)
        self.assertNotIn("aircraft/usn_mh-60r.ini", self.delete)
        record = json.loads((ROOT / "integration/combat-costs/superseded-by-author.json").read_bytes())
        costs = rebuild.payload("systems/sest_weapon_costs.ini").decode("utf-8").casefold()
        for item in record["items"]:
            if item["kind"] == "weapon":
                self.assertNotIn(f"\n[{item['target'].casefold()}]\n", costs, item["target"])

    def test_the_texts_say_what_13_changes(self):
        old = ROOT / "docs/releases/1.2.3/update"
        new = RELEASE / "update"
        self.assertEqual((old / "_info.ini").read_text().replace("Description=MNO 1.2.3. ", "Description=MNO 1.2.5. "),
                         rebuild.payload("_info.ini").decode("utf-8"))
        world = json.loads(rebuild.payload("dynamic_campaigns/sest-world-regions-2028/campaign.json"))
        self.assertIn("%s buy entries." % format(len(world["catalogue"]), ","),
                      (new / "WORLD-CAMPAIGN-READ-ME.txt").read_text())
        self.assertEqual(world["careerStarts"]["budget"], 3500)
        values = world["values"]                           # aircraft priced by type; ships as before
        self.assertLess(values["usn_fa-18e_blk3"], values["usn_f-35c"])
        self.assertLess(values["usn_f-35c"], values["usaf_f-22a"] if "usaf_f-22a" in values else 240)
        self.assertEqual(values["usn_cg_ticonderoga"], 243)

    def test_the_lrasm_seeker_files_join_the_item(self):
        for name in ("dts_agm-158c-3", "f16_agm-158c-3", "usaf_b21_agm-158c", "usn_agm-158c-3"):
            text = rebuild.payload(f"ammunition_overwrite/{name}_SEST_stat.ini").decode("utf-8")
            self.assertIn("SeekerPassiveRange=25", text.replace(" ", ""))

    def test_the_readme_names_the_runtime_that_is_compiled(self):
        source = (ROOT / "integration/beta-feature-parity/runtime/RuntimeFixesMod.cs").read_text()
        version = source.split('internal const string Version = "', 1)[1].split('"', 1)[0]
        text = rebuild.payload("plugins/SEST_RUNTIME_README.txt").decode("utf-8")
        self.assertIn(f"MNO 1.2.5 | WHAT CHANGED (Runtime {version})", text)
        self.assertIn(f"SEST Runtime {version}. SEST_RUNTIME_README.txt", (RELEASE / "update/plugins/README.txt").read_text())

    def test_the_build_receipt_describes_this_checkout(self):
        receipt = rebuild.receipt()
        self.assertEqual(receipt["status"], "compiled-not-gameplay-verified")
        self.assertIn("dotnet SDK 8.0.428", receipt["compiler"])
        self.assertEqual(set(receipt["files"]), set(rebuild.PLUGINS))


if __name__ == "__main__":
    unittest.main()
