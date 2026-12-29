"""MNO's mod list for players (tools/make_mod_list.py) and the versions in the item's texts."""
from pathlib import Path
import re
import sys
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import make_load_order_profile as mlp  # noqa: E402
import make_mod_list as mml  # noqa: E402

ORDER = """MODERN NAVAL OPERATIONS 2.0 - standard load order

4 entries, top of the list first.

   1. (Required)    MNO Loader (see Required Items on the Steam page)
   2. 3849057685    Modern Naval Operations (this item)
   3. 1000000001    Old Mod
   4. 1000000002    New Mod
"""
MODS = ("# comment\n"
        "1000000001\ttools\t-\tAnna\tA window.\n"
        "1000000002\tusa\t2.0\tBen\tA ship.\n")
CHANGES = ("1.9\t1000000003\tGone Mod\tNow inside Old Mod.\n"
           "2.0\t1000000004\tSecond Gone Mod\tNow inside Old Mod.\n"
           "2.0\t1000000001\tOld Mod\tMNO has its own window now.\n")
IDS = ["1000000001", "1000000002"]


def collect(order=ORDER, mods=MODS, changes=CHANGES, version="2.0", required=IDS):
    return mml.collect(order, mods, changes, version, required)


class ShippedListTests(unittest.TestCase):
    def test_the_list_is_current_and_agrees_with_the_required_mods(self):
        self.assertEqual(mml.main(["--check"]), 0)

    def test_every_required_mod_is_in_the_player_list_with_its_place(self):
        text = mml.TEXT.read_text(encoding="utf-8")
        for slot, wid, _ in mlp.rows(mlp.split(mlp.LOAD_ORDER.read_text(encoding="utf-8"))[0]):
            if wid not in mml.OWN:
                self.assertRegex(re.sub(r"\s+", " ", text), rf"(?<!\d){slot}\. [^\n]*?\({wid}\), by ")

    def test_no_text_of_the_item_names_an_older_version_in_its_first_line(self):
        version = mlp.mno_version()
        for path in sorted(mml.OVERRIDES.glob("*.txt")):
            first = path.read_text(encoding="utf-8-sig").splitlines()[0][:60]
            for named in re.findall(r"\b\d+\.\d+(?:\.\d+)?\b", first):
                self.assertEqual(named, version, f"{path.name}: {first}")

    def test_no_text_of_the_item_offers_a_profile_with_a_version(self):
        for path in sorted(mml.OVERRIDES.glob("*.txt")):
            self.assertNotRegex(path.read_text(encoding="utf-8-sig"), r"LoadOrderProfile_MNO \d", path.name)


class RuleTests(unittest.TestCase):
    def test_a_complete_list_has_no_problems(self):
        self.assertEqual(collect()[2], [])

    def test_what_changed_names_joined_left_and_noted_mods_by_version(self):
        mods, changes, _ = collect()
        past = mml.history(mods, changes)
        self.assertEqual([entry[0] for entry in past], ["2.0", "1.9"])
        self.assertEqual(mml.lines_of(past[0]), ["Joined: New Mod. A ship.", "Left: Second Gone Mod. Now inside Old Mod.",
                                                 "Old Mod: MNO has its own window now."])
        self.assertEqual(mml.lines_of(mml.told("2.1", past)[0]), ["No mod joined or left."])

    def test_versions_sort_as_numbers(self):
        mods, _, _ = collect(changes="", version="1.10", mods=MODS.replace("\t2.0\t", "\t1.10\t").replace("\t-\t", "\t1.9\t"))
        self.assertEqual([entry[0] for entry in mml.history(mods, [])], ["1.10", "1.9"])

    def test_a_mod_without_a_line_and_a_line_without_a_mod_are_problems(self):
        found = "\n".join(collect(mods=MODS.replace("1000000002", "1000000009"))[2])
        self.assertIn("1000000002 New Mod is in LOAD-ORDER.txt and has no line", found)
        self.assertIn("1000000009 has a line in mod-list.tsv and is not in LOAD-ORDER.txt", found)

    def test_lists_that_disagree_and_versions_to_come_are_problems(self):
        self.assertIn("1000000002 is in only one of", "\n".join(collect(required=IDS[:1])[2]))
        self.assertIn("joined in 2.0, but this is MNO 1.9", "\n".join(collect(version="1.9")[2]))

    def test_a_line_with_a_missing_column_stops(self):
        with self.assertRaises(ValueError):
            collect(mods=MODS + "1000000003\ttools\tAnna\tA window.\n")


if __name__ == "__main__":
    unittest.main()
