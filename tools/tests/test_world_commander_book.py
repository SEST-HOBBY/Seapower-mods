"""Every fleet navy the pack's dynamic campaigns name is in Dynamic Campaign Mod's commander book.

integration/beta-feature-parity/runtime/WorldCommanderBook.cs sets Dynamic
Campaign Mod 1.0.4's CommanderBook.Fallback to DCM's own folder (from 1.0.5
DCM sets it itself and the hook stands down), so a campaign whose mod ships
no commanders/navies.json (Global Command Operations) reads DCM's navies,
traits, portraits and awards. With a real book
CampaignDefinition.Load checks each fleet's "navy" and every "sectorNavies"
value against it and throws "... names the navy ..., which
commanders/navies.json doesn't list." for an id the book lacks; under the
built-in book it checked nothing. An unknown id would therefore stop the
campaign from loading in game, so it fails here first.

The book is the repository's read-only copy of Workshop item 3813157776
(mods-source); a campaign whose own mod has a commanders folder is checked
against that folder's book, as DCM does.
"""
import json
import re
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
DCM = ROOT / "mods-source/3813157776"
BOOK = DCM / "commanders/navies.json"
HOOK = ROOT / "integration/beta-feature-parity/runtime/WorldCommanderBook.cs"
MOD = ROOT / "integration/beta-feature-parity/runtime/RuntimeFixesMod.cs"
SHIPPED = ROOT / "integration/dist/SEST_Integration/dynamic_campaigns/sest-world-regions-2028/campaign.json"
# Build outputs and old candidates are copies; DCM's own campaigns are its author's.
SKIP = {"mods-source", ".git", "candidates", "node_modules", "__pycache__"}


def navy_ids(path):
    return {n["id"] for n in json.loads(path.read_text(encoding="utf-8-sig"))["navies"]}


def campaigns():
    found = []
    for folder in ("dynamic_campaigns", "legacy_campaigns"):
        for path in sorted(ROOT.glob("integration/**/" + folder + "/*/campaign.json")):
            if not SKIP.intersection(path.relative_to(ROOT).parts):
                found.append(path)
    return found


def named(campaign):
    """(fleet id, navy id) for every id DCM's Load checks: "navy" and each sectorNavies value that is not null."""
    out = []
    for fleet in campaign.get("fleets") or []:
        ids = [fleet.get("navy")] + list((fleet.get("sectorNavies") or {}).values())
        out += [(fleet.get("id"), n) for n in ids if n is not None]
    return out


def unknown(path, fallback):
    # DCM: <mod>/commanders/navies.json three folders above campaign.json, else the fallback.
    own = path.parents[2] / "commanders/navies.json"
    book = navy_ids(own) if own.is_file() else fallback
    campaign = json.loads(path.read_text(encoding="utf-8-sig"))
    if campaign.get("comingSoon"):
        return []
    return [(fleet, navy) for fleet, navy in named(campaign) if navy not in book]


class CommanderBookNavies(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.book = navy_ids(BOOK)

    def test_dcm_book_is_the_inspected_one(self):
        self.assertEqual(len(self.book), 29)
        self.assertTrue({"usn", "rn", "jmsdf", "ran", "soviet", "plan"} <= self.book)
        # The built-in book's only id; a save made under it falls back in DCM.
        self.assertNotIn("navy", self.book)
        for extra in ("commanders/traits.json", "portraits/manifest.json", "career/awards.json"):
            self.assertTrue((DCM / extra).is_file(), extra)

    def test_every_pack_campaign_names_known_navies(self):
        found = campaigns()
        self.assertIn(SHIPPED, found)
        self.assertTrue(any("test-campaigns" in p.parts for p in found))
        for path in found:
            with self.subTest(campaign=str(path.relative_to(ROOT))):
                self.assertEqual(unknown(path, self.book), [])

    def test_shipped_gco_names_navies_and_ships_no_book(self):
        campaign = json.loads(SHIPPED.read_text(encoding="utf-8"))
        ids = {navy for _, navy in named(campaign)}
        self.assertEqual(ids, {"usn", "rn", "jmsdf", "ran", "soviet", "plan"})
        self.assertFalse((SHIPPED.parents[2] / "commanders").exists(), "GCO must read DCM's book, not ship a copy")
        self.assertFalse((SHIPPED.parents[2] / "portraits").exists())

    def test_command_structure_source_names_known_navies(self):
        sys.path.insert(0, str(ROOT / "integration/world-sandbox"))
        try:
            import command_structure
        finally:
            sys.path.pop(0)
        ids = {fleet[2] for fleet in command_structure.FLEETS if fleet[2]}
        self.assertTrue(ids)
        self.assertEqual(ids - self.book, set())

    def test_an_unknown_navy_is_caught(self):
        campaign = {"fleets": [{"id": "a", "navy": "usn"}, {"id": "b", "navy": "indian_navy"},
                               {"id": "c", "sectorNavies": {"north": "rn", "south": "iriN", "east": None}}, {"id": "d", "navy": ""}]}
        bad = [(fleet, navy) for fleet, navy in named(campaign) if navy not in self.book]
        self.assertEqual(bad, [("b", "indian_navy"), ("c", "iriN"), ("d", "")])

    def test_switch_and_hash_lock(self):
        hook = HOOK.read_text(encoding="utf-8")
        # The lock is the reviewed list (data/dcm-images.json, generated into
        # DcmImages.cs); the book these navies are checked against is 1.0.4's.
        self.assertIn('DcmImages.Refusal(sha, "the commander book")', hook)
        listed = {row["sha256"]: row["version"] for row in json.loads((ROOT / "data/dcm-images.json").read_text(encoding="utf-8"))["images"]}
        self.assertEqual(listed.get("b816459dba7fb76b56460006aeabd4e5cce0fe930f8025a72b040af039d07c25"), "1.0.4")
        generated = (ROOT / "integration/beta-feature-parity/runtime/DcmImages.cs").read_text(encoding="utf-8")
        for sha in listed:
            self.assertIn('"' + sha + '"', generated)
        # From 1.0.5 DCM sets the field itself; the hook then stands down.
        self.assertIn("UseModFolderFallback", hook)
        self.assertIn("nothing set here", hook)
        self.assertNotIn("3813157776", hook, "DCM's folder comes from the loaded image, never a fixed path")
        calls = re.findall(r'WorldCommanderBook\.Start\(assembly, Policy\.TextOption\(lines, "WorldCommanderBook", "1"\) == "1"\);', MOD.read_text(encoding="utf-8"))
        self.assertEqual(len(calls), 1)


if __name__ == "__main__":
    unittest.main()
