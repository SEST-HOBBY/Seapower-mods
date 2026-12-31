"""Loading screens that follow the player's nation (NationLoading.cs).

The list the Runtime reads, Gallery/loading_nations.tsv, is written by
integration/gallery/loading_nations.py from the Gallery's own catalogue: this
holds the committed lists to what the tool writes, the hand verdicts to
photographs the catalogue has, every listed picture to a credited photograph
that is in the pack and fits a screen, the nations to names the game's unit
files use, and the option to on.
"""
import importlib.util
import re
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
TOOL = ROOT / "integration/gallery/loading_nations.py"
PACK = ROOT / "integration/gallery/SEST_Gallery/Gallery"
INIS = ["integration/runtime-fixes/sest_runtime.ini", "integration/campaign/SEST_Campaign/plugins/sest_runtime.ini",
        "integration/dist/SEST_Integration/plugins/sest_runtime.ini"]

spec = importlib.util.spec_from_file_location("loading_nations", TOOL)
tool = importlib.util.module_from_spec(spec)
spec.loader.exec_module(tool)


class LoadingNations(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.assets = {a["asset_id"]: a for a in tool.assets(tool.GALLERY / "catalogue.js")}
        cls.rows = tool.build()

    def test_committed_lists_are_what_the_tool_writes(self):
        text = tool.render(self.rows)
        for path in tool.OUTPUTS:
            self.assertEqual(path.read_text(encoding="utf-8"), text, path)

    def test_hand_verdicts_are_of_photographs_the_catalogue_has(self):
        self.assertEqual(sorted(set(tool.HAND) - set(self.assets)), [])
        for nation in filter(None, tool.HAND.values()):
            self.assertIn(nation, tool.RULES, nation)

    def test_each_listed_picture_is_a_credited_photograph_that_fits_a_screen(self):
        by_file = {a["file"]: a for a in self.assets.values()}
        credits = (PACK / "PHOTO_CREDITS.txt").read_text(encoding="utf-8")
        seen = set()
        for nation, file in self.rows:
            asset = by_file[file]
            self.assertTrue((PACK / file).is_file(), file)
            self.assertGreaterEqual(asset["width"], tool.MIN_WIDTH, file)
            self.assertTrue(tool.MIN_SHAPE <= asset["width"] / asset["height"] <= tool.MAX_SHAPE, file)
            self.assertTrue(asset.get("license"), file)
            self.assertTrue(("\n%s — " % asset["asset_id"]) in ("\n" + credits), file + " has no credit")
            self.assertNotIn(file, seen)
            seen.add(file)

    def test_nations_are_the_games_own_names(self):
        named = set()
        for ini in (ROOT / "mods-source/_vanilla/original").glob("*/*_variants.ini"):
            named.update(re.findall(r"(?m)^Nation=([A-Za-z_]+)", ini.read_text(encoding="utf-8", errors="replace")))
        for ini in (ROOT / "mods-source/_vanilla/original").glob("*/*_squadrons.ini"):
            named.update(re.findall(r"(?m)^Nation=([A-Za-z_]+)", ini.read_text(encoding="utf-8", errors="replace")))
        self.assertGreater(len(named), 10)
        for nation in ("US", "Soviet", "China", "UK"):
            self.assertIn(nation, named)
            self.assertGreaterEqual(sum(1 for n, _ in self.rows if n == nation), 12, nation)
        # No list name is a second spelling of a nation the game names.
        lower = {n.lower(): n for n in named}
        for nation in {n for n, _ in self.rows}:
            self.assertEqual(lower.get(nation.lower(), nation), nation)

    def test_option_is_on(self):
        # On when the line is absent (RuntimeFixesMod.cs gives "1"); the release
        # that takes the feature in lists it, once and as on, in all three copies.
        runtime = (ROOT / "integration/beta-feature-parity/runtime/RuntimeFixesMod.cs").read_text(encoding="utf-8")
        self.assertIn('Policy.TextOption(lines, "NationLoadingScreens", "1") == "1"', runtime)
        listed = [re.findall(r"(?m)^NationLoadingScreens=(.*?)\r?$", (ROOT / p).read_text(encoding="utf-8")) for p in INIS]
        self.assertIn(listed, ([[], [], []], [["1"], ["1"], ["1"]]))


if __name__ == "__main__":
    unittest.main()
