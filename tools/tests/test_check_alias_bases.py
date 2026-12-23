"""tools/check_alias_bases.py reads a directive's path the way the game does.

The game (SeaPower.IniHandler, builds 261216 and 261116) takes everything
after "#!alias" or "#!extend" on the line as the path: one file for an alias,
a comma-separated list for an extend, each entry trimmed, a backslash read as
a slash. A path may hold spaces. The checker used to stop at the first space,
which turned the reload patch for
"vessels/Project 2498 Zyetseth Class Assault Vessel.ini" (Workshop item
3399699218) into a patch on "vessels/Project" and failed the gate with a
STALE OVERWRITE that was not one (found 23 Dec 2026 by the gates job).
"""
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools"))

import check_alias_bases as c  # noqa: E402

SPACED = "Project 2498 Zyetseth Class Assault Vessel"


def named(line):
    match = c.ALIAS.match(line)
    return (match.group(1), c.targets(match)) if match else None


class DirectivePaths(unittest.TestCase):
    def test_a_path_with_spaces_is_read_whole(self):
        self.assertEqual(named(f"#!extend vessels/{SPACED}.ini\n[WeaponSystem1]\n"),
                         ("extend", [f"vessels/{SPACED}.ini"]))
        self.assertEqual(named(f"#!alias vessels/{SPACED}.ini\n"), ("alias", [f"vessels/{SPACED}.ini"]))

    def test_an_extend_list_is_split_at_commas_and_trimmed(self):
        self.assertEqual(named("#!extend ammunition/a.ini, ammunition/b c.ini ,ammunition/d.ini,\n"),
                         ("extend", ["ammunition/a.ini", "ammunition/b c.ini", "ammunition/d.ini"]))

    def test_an_alias_names_one_file(self):
        self.assertEqual(named("#!alias vessels/a.ini, vessels/b.ini\n"), ("alias", ["vessels/a.ini, vessels/b.ini"]))

    def test_backslashes_a_byte_order_mark_and_windows_line_ends(self):
        self.assertEqual(named("\ufeff#!extend vessels\\a b.ini\r\n[General]\r\n"), ("extend", ["vessels/a b.ini"]))

    def test_the_path_ends_with_its_line(self):
        self.assertEqual(named("#!extend vessels/a.ini\n# a comment line\n[General]\n"), ("extend", ["vessels/a.ini"]))
        self.assertEqual(named("#!extend \nvessels/a.ini\n"), ("extend", []))

    def test_other_first_lines_are_no_directive(self):
        for line in ("[General]\n", "# #!extend vessels/a.ini\n", "#!prepend vessels/a.ini\n", ""):
            self.assertIsNone(named(line), line)


class TheHullWithSpacesInItsName(unittest.TestCase):
    def test_its_reload_patch_names_a_hull_a_mod_ships(self):
        patch = ROOT / "integration/replenishment/SEST_Replenishment/vessels_overwrite" / f"{SPACED}_Reload_SEST.ini"
        if not patch.is_file():
            self.skipTest("the rule no longer reaches this hull")
        kind, paths = named(patch.read_text(encoding="utf-8"))
        self.assertEqual((kind, paths), ("extend", [f"vessels/{SPACED}.ini"]))
        self.assertIsNotNone(c.winning_file(paths[0]), "no enabled mod ships the hull any more")

    def test_no_overwrite_file_is_cut_at_a_space(self):
        cut = [message for message, fatal in c.stale_overwrites() if "vessels/Project," in message]
        self.assertEqual(cut, [])


class TheReloadCheckReadsItTheSameWay(unittest.TestCase):
    def test_the_patch_counts_for_the_hull_it_names(self):
        """tools/check_reloadable.py took the same patch for a hull called
        "Project", so two launchers of the real hull counted as unflagged."""
        import check_reloadable as r
        patched = r.patched_launchers()
        if not any(hull == SPACED for _, hull in patched):
            self.assertFalse((r.DIST / "vessels_overwrite" / f"{SPACED}_Reload_SEST.ini").is_file(),
                             "the dist ships the patch and the check does not count it for its hull")
            self.skipTest("the rule no longer reaches this hull")
        self.assertTrue(patched[("vessels", SPACED)])
        self.assertNotIn(("vessels", "Project"), patched)


if __name__ == "__main__":
    unittest.main()
