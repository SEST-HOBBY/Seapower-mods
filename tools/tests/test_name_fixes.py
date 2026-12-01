"""Pins for the intentional two-key Nimrod category normalization.

The generator and drift checker must not turn the historical vanilla
collision into a whole-section or all-category exemption.
"""
import importlib.util
import json
import unittest
from pathlib import Path

SOURCE = Path(__file__).resolve().parents[2] / "integration/name-fixes/build_patch.py"
SPEC = importlib.util.spec_from_file_location("name_fixes_builder", SOURCE)
builder = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(builder)


class ReviewedCategoryTests(unittest.TestCase):
    def setUp(self):
        self.winners, self.vanilla, self.corrections = {}, {}, {}
        for unit in ("rn_nimrod_mr1", "rn_nimrod_mr2"):
            key = (f"[{unit}]", "Type")
            self.winners[key] = ("ASW Plane,Maritime Patrol", "3491248180")
            self.vanilla[key] = "Maritime Patrol,MPA"
            self.corrections[key] = ("ASW Aircraft,Maritime Patrol", "3491248180")

    def reviewed(self, name="aircraft_names.ini"):
        return builder.reviewed_category_declarations(
            name, self.winners, self.vanilla, self.corrections)

    def test_only_the_two_pinned_type_keys_receive_a_review(self):
        comments, stale = self.reviewed()
        self.assertEqual(stale, [])
        self.assertEqual(set(comments), set(self.winners))
        for key, line in comments.items():
            row = json.loads(line.removeprefix("# reviewed-key: "))
            self.assertEqual((row["section"], row["key"]), (key[0][1:-1], "Type"))
            self.assertEqual(row["source"], "3491248180")
            self.assertEqual(row["source_value"], "ASW Plane,Maritime Patrol")
            self.assertEqual(row["vanilla_value"], "Maritime Patrol,MPA")
            self.assertEqual(row["value"], "ASW Aircraft,Maritime Patrol")
            self.assertIn("9ec2e28680391c83d9da74602b0b0ca981376037", row["reason"])

    def test_each_changed_or_missing_tuple_component_is_stale(self):
        key = ("[rn_nimrod_mr1]", "Type")
        changes = (
            ("winners", ("Changed author category", "3491248180")),
            ("winners", ("ASW Plane,Maritime Patrol", "9999999999")),
            ("vanilla", "Changed stock category"),
            ("corrections", ("Changed correction", "3491248180")),
            ("corrections", ("ASW Aircraft,Maritime Patrol", "9999999999")),
            ("winners", None), ("vanilla", None), ("corrections", None),
        )
        for collection, value in changes:
            with self.subTest(collection=collection, value=value):
                self.setUp()
                values = getattr(self, collection)
                if value is None:
                    del values[key]
                else:
                    values[key] = value
                comments, stale = self.reviewed()
                self.assertEqual(len(stale), 1)
                self.assertIn("[rn_nimrod_mr1] Type", stale[0])
                self.assertNotIn(key, comments)
                self.assertIn(("[rn_nimrod_mr2]", "Type"), comments)

    def test_neighbouring_corrections_do_not_gain_a_review(self):
        self.corrections["[rn_nimrod_mr1]", "Default"] = ("Unreviewed name", "3491248180")
        self.corrections["[another_aircraft]", "Type"] = ("ASW Aircraft", "3491248180")
        comments, stale = self.reviewed()
        self.assertEqual(stale, [])
        self.assertEqual(set(comments), set(self.winners))

    def test_other_name_files_do_not_gain_a_review(self):
        self.assertEqual(self.reviewed("vessel_names.ini"), ({}, []))

    def test_the_retained_correction_only_normalizes_the_author_category(self):
        spellings = builder.category_spellings(
            "aircraft_names.ini", ["ASW Plane,Maritime Patrol"],
            ["Maritime Patrol,MPA", "ASW Aircraft"])
        self.assertEqual(builder.canonical_type("ASW Plane,Maritime Patrol", spellings),
                         "ASW Aircraft,Maritime Patrol")


if __name__ == "__main__":
    unittest.main()
