"""The commander's face in the game's Task Force campaigns (TaskForcePortrait.cs).

The runtime's table from a nation to the navy its faces are filed under is
written by hand: this holds it to Dynamic Campaign Mod's navies, to the navies
MNO adds, to the faces MNO ships and to every nation an MNO campaign offers a
commander, and that the option is on.
"""
import json
import re
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
RULES = ROOT / "integration/beta-feature-parity/runtime/TaskForcePortraitRules.cs"
SOURCE = ROOT / "integration/world-sandbox/gco_commanders/commanders.json"
MANIFEST = ROOT / "integration/world-sandbox/SEST_World_Campaign/gco_commanders/manifest.json"
DIST = ROOT / "integration/dist/SEST_Integration/gco_commanders"
DCM_NAVIES = ROOT / "mods-source/3813157776/commanders/navies.json"
CAMPAIGNS = ROOT / "integration/campaign/SEST_Campaign/campaigns"
INIS = ["integration/runtime-fixes/sest_runtime.ini", "integration/campaign/SEST_Campaign/plugins/sest_runtime.ini",
        "integration/dist/SEST_Integration/plugins/sest_runtime.ini"]
# Other names the game or a mod may use for a nation the two lists name once.
ALSO = {"USA": "US", "Taiwan": "RoC", "USSR": "Soviet", "Russia": "Soviet", "New_Zealand": "NewZealand", "Saudi_Arabia": "Saudi"}


def table():
    return dict(re.findall(r'\{ "([A-Za-z_]+)", "([a-z_]+)" \}', RULES.read_text(encoding="utf-8")))


class TaskForcePortraits(unittest.TestCase):
    def test_table_is_the_navies_own(self):
        dcm = json.loads(DCM_NAVIES.read_text(encoding="utf-8"))
        dcm = dcm["navies"] if isinstance(dcm, dict) else dcm
        own = {nation: navy["id"] for navy in dcm for nation in navy["nations"]}
        own.update({nation: navy["id"] for navy in json.loads(SOURCE.read_text(encoding="utf-8"))["addNavies"] for nation in navy["nations"]})
        faces = {p["navy"] for p in json.loads(MANIFEST.read_text(encoding="utf-8"))["portraits"]}
        mapped = table()
        self.assertGreaterEqual(len(mapped), 44)
        for nation, navy in mapped.items():
            self.assertEqual(own.get(ALSO.get(nation, nation)), navy, nation)
            self.assertIn(navy, faces, nation)
        # Every navy with faces is reached by its own nation's name.
        for nation, navy in own.items():
            if navy in faces:
                self.assertEqual(mapped.get(nation), navy, nation)

    def test_every_campaign_nation_has_faces_in_the_pack(self):
        mapped = table()
        manifest = json.loads((DIST / "manifest.json").read_text(encoding="utf-8"))
        offered = set()
        for settings in sorted(CAMPAIGNS.glob("*/commander_settings.ini")):
            line = re.search(r"^CommanderNations=(.+)$", settings.read_text(encoding="utf-8"), re.M)
            offered.update(n.strip() for n in line.group(1).split("|"))
        self.assertGreaterEqual(len(offered), 15)
        for nation in sorted(offered):
            files = [p["file"] for p in manifest["portraits"] if p["navy"] == mapped.get(nation)]
            self.assertGreaterEqual(len(files), 5, nation)
            for name in files:
                self.assertTrue((DIST / name).is_file(), name)

    def test_option_is_on(self):
        # On when the line is absent (RuntimeFixesMod.cs); a release that lists it lists it as on, once.
        start = (ROOT / "integration/beta-feature-parity/runtime/RuntimeFixesMod.cs").read_text(encoding="utf-8")
        self.assertIn('Policy.TextOption(lines, "TaskForcePortraits", "1") == "1"', start)
        for ini in INIS:
            lines = [l for l in (ROOT / ini).read_text(encoding="utf-8").splitlines() if l.startswith("TaskForcePortraits=")]
            self.assertIn(lines, ([], ["TaskForcePortraits=1"]), ini)

if __name__ == "__main__":
    unittest.main()
