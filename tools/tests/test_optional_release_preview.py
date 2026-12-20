import importlib.util
from pathlib import Path
import sys
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import build_optional_profiles as optional
from test_load_order_profile import read_profile

ROOT = Path(__file__).resolve().parents[2]
SPEC = importlib.util.spec_from_file_location("build_edition", ROOT / "integration/edition/build_edition.py")
edition = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(edition)


class ReleasePreviewTests(unittest.TestCase):
    def test_edition_uses_current_sources_and_rejects_unlisted_donors(self):
        plan = {"sources": {}, "required_workshop_ids": ["3403661005"]}
        ids = edition.edition_requirements(plan)
        self.assertEqual(len(ids), 227)
        self.assertIn("3813157776", ids)
        self.assertFalse(set(ids) & {"3403661005", "3847479552", "3849094699"})
        plan["sources"]["s1"] = {"root": "workshop", "workshop_id": "3403661005"}
        with self.assertRaisesRegex(ValueError, "Unlisted"):
            edition.edition_requirements(plan)

    def test_release_bundle_contains_only_first_party_profile_and_readme(self):
        import json
        files = edition.optional_preview_files()
        self.assertEqual(set(files), {"OPTIONAL-MODS-READ-ME.txt", "OPTIONAL-TEST-PROFILES.ini", "DCM-ADDONS.txt", "DCM-LAND-PROFILES.ini"})
        spec = json.loads(optional.SPEC.read_text())
        text = optional.base.LOAD_ORDER.read_text()
        std = [wid for _, wid, _ in optional.base.rows(optional.base.split(text)[0])]
        land = files["DCM-LAND-PROFILES.ini"].decode()
        self.assertEqual(land.count("[LoadOrderProfile_"), 2)
        self.assertEqual(len(std), 229)
        for label, extra in [("DCM Land", ["3847479552", "3849094699"]), ("Standard", [])]:
            got = read_profile(land, f"MNO 1.2.1 {label}")
            self.assertEqual(got, [(wid, True) for wid in std + extra])
            self.assertEqual(len(set(got)), len(got))
        self.assertIn("3813157776", std)
        self.assertIn("3835527459", std)
        profile_text = files["OPTIONAL-TEST-PROFILES.ini"].decode()
        for label, ids in spec["profiles"].items():
            name = f"MNO {optional.base.version(text)} Test {spec['revision']} {label}"
            self.assertEqual(read_profile(profile_text, name), [(wid, True) for wid in std + ids])
        self.assertNotIn("MNO-OptionalLoader-", profile_text)
        self.assertNotIn("3854800081", profile_text)


if __name__ == "__main__":
    unittest.main()
