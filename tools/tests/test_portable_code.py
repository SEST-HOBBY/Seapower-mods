#!/usr/bin/env python3
"""The game-free check (tools/check_portable_code.py) sees what it must.

The check is the only thing that keeps MNO's portable code portable, so these
tests give it small files with each kind of tie to the game and make sure it
names them, that a mention in a comment is not a tie, and that the list in
integration/beta-feature-parity/portable-files.txt passes the source scan. The
compile runs in the release gates, not here.

Run from the repository root:
    python3 -m unittest discover -s tools/tests -p 'test_portable_code.py' -v
"""
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools"))
import check_portable_code as check  # noqa: E402


class Ties(unittest.TestCase):
    def reaches(self, source):
        return [what for _, what, _ in check.ties(source)]

    def test_each_kind_of_tie_is_seen(self):
        for source in ("using SeaPower;", "using UnityEngine;", "using UnityEngine.UI;", "global::SeaPower.Unit u;",
                       "class A : MonoBehaviour, IB {}", "[HarmonyPatch(typeof(A))]", "using BepInEx.Logging;",
                       'var t = "SeaPower.Weapon, Assembly-CSharp";', "using System.Reflection;",
                       'var m = type.GetMethod("Fire");', "var x = Api.Units();"):
            with self.subTest(source):
                self.assertTrue(self.reaches(source))

    def test_comments_and_plain_code_are_not_ties(self):
        for source in ("// what SeaPower.Unit does", "/* using UnityEngine; */", "/// <see cref=\"Api.Units\"/>",
                       'var s = "Sea Power"; var g = o.GetType();', "double Harmony = 1;"):
            with self.subTest(source):
                self.assertEqual([], self.reaches(source))

    def test_a_slash_pair_in_a_string_does_not_hide_the_rest(self):
        self.assertTrue(self.reaches('var u = "https://example.org"; SeaPower.Unit x;'))
        self.assertTrue(self.reaches('var p = @"C:\\"; SeaPower.Unit x; // "'))
        self.assertTrue(self.reaches("var q = '\"'; SeaPower.Unit x; // \""))

    def test_line_numbers_survive_comments(self):
        self.assertEqual(4, check.ties("/* a\nb */\n// c\nusing SeaPower;")[0][0])


class List(unittest.TestCase):
    def test_the_listed_files_are_game_free(self):
        names = check.listed()
        self.assertTrue(names)
        self.assertEqual([], check.scan(names))

    def test_a_missing_and_a_repeated_file_are_reported(self):
        with tempfile.TemporaryDirectory() as folder:
            (Path(folder) / "A.cs").write_text("class A {}", encoding="utf-8")
            problems = check.scan(["A.cs", "A.cs", "B.cs"], Path(folder))
        self.assertEqual(2, len(problems))


if __name__ == "__main__":
    unittest.main()
