"""The paste-in Mod Profile at the end of the edition's LOAD-ORDER.txt.

The game (Seapower-Scripts.dll 261216) reads a [LoadOrderProfile_<name>]
section in usersettings.ini: NumberOfModFiles, then ModNDirectory=folder
[,True|False[,id]] with a missing flag meaning ticked; the first section of a
name wins and "//" or "#" start a comment. These tests hold the shipped block
to the list above it and to those rules.
"""
from pathlib import Path
import re
import sys
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import make_load_order_profile as mlp  # noqa: E402

SMALL = """MODERN NAVAL OPERATIONS 9.9 - the load order it was tested with

3 entries, top of the list first.

   1. (Required)    MNO Loader (see Required Items on the Steam page)
   2. 3849057685    Modern Naval Operations (this item)
   3. 3380210757    Anchor Chain
"""


def read_profile(text, name):
    """What the game's IniHandler + ApplyLoadOrderProfile take from text."""
    sections, seen, cur = {}, set(), None
    for raw in text.splitlines():
        line = re.split(r"//|#", raw)[0].strip()
        m = re.match(r"^\[(.+)\]", line)
        if m:
            cur = None if m.group(1) in seen else sections.setdefault(m.group(1), {})
            seen.add(m.group(1))
            continue
        if cur is not None and "=" in line:
            k, _, v = line.partition("=")
            cur.setdefault(k.strip().lower(), v.strip())
    sec = sections["LoadOrderProfile_" + name]
    n = int(sec["numberofmodfiles"])
    out = []
    for j in range(1, n + 1):
        parts = sec[f"mod{j}directory"].split(",")
        on = parts[1].strip().lower() == "true" if len(parts) > 1 else True
        out.append((parts[0].strip(), on))
    return out


class ShippedFileTests(unittest.TestCase):
    def test_shipped_section_matches_its_list(self):
        self.assertEqual(mlp.main(["--check"]), 0)

    def test_game_reads_every_listed_mod_ticked_in_list_order(self):
        text = mlp.LOAD_ORDER.read_text(encoding="utf-8")
        list_part, paste = mlp.split(text)
        ids = [w for _, w, _ in mlp.rows(list_part)]
        got = read_profile(paste, mlp.PROFILE)
        self.assertEqual(got, [(w, True) for w in ids])
        self.assertEqual(ids[:2], [mlp.MNO_LOADER, mlp.MNO])

    def test_block_is_the_last_thing_in_the_file(self):
        text = mlp.LOAD_ORDER.read_text(encoding="utf-8")
        self.assertTrue(text.endswith(mlp.block(
            [w for _, w, _ in mlp.rows(mlp.split(text)[0])])))

    def test_the_profile_is_the_entry_mno_keeps_in_the_mod_manager(self):
        # A name of its own would stay behind after an update and switch newer mods off.
        rules = (mlp.ROOT / "integration/beta-feature-parity/runtime/LoadOrderOfferRules.cs").read_text(encoding="utf-8")
        self.assertIn(f'internal const string Name = "{mlp.PROFILE}";', rules)


class BuildTests(unittest.TestCase):
    def test_build_appends_the_profile_and_names_the_version_in_the_first_line(self):
        out = mlp.build(SMALL, "9.10")
        self.assertTrue(out.startswith("MODERN NAVAL OPERATIONS 9.10 - the load order"))
        self.assertEqual(read_profile(out, mlp.PROFILE),
                         [(mlp.MNO_LOADER, True), (mlp.MNO, True), ("3380210757", True)])
        self.assertEqual(mlp.build(out, "9.10"), out)  # rebuilding changes nothing

    def test_a_second_paste_of_the_same_name_is_ignored_by_the_game(self):
        stale = f"[LoadOrderProfile_{mlp.PROFILE}]\nNumberOfModFiles=1\nMod1Directory=1\n"
        self.assertEqual(read_profile(stale + mlp.build(SMALL, "9.9"), mlp.PROFILE), [("1", True)])

    def test_drift_is_reported(self):
        self.assertIn("header count does not match the 3 rows",
                      mlp.problems(SMALL.replace("3 entries", "4 entries")))
        swapped = SMALL.replace("2. 3849057685", "2. 3380210757x").replace("3. 3380210757", "3. 3849057685") \
            .replace("3380210757x", "3380210757")
        self.assertIn("MNO Loader must be row 1 and Modern Naval Operations row 2", mlp.problems(swapped))
        self.assertIn("listed twice: 3849057685",
                      mlp.problems(SMALL.replace("3. 3380210757", "3. 3849057685")))
        self.assertIn("rows are not numbered 1..N without gaps",
                      mlp.problems(SMALL.replace("   3. ", "   4. ")))


if __name__ == "__main__":
    unittest.main()
