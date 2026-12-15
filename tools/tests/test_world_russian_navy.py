"""Russian officers get Dynamic Campaign Mod's Soviet navy, and the switch is where players look for it.

integration/beta-feature-parity/runtime/WorldRussianNavy.cs answers
CommanderBook.NavyOfNation("Russia") with the book's Soviet navy while the
book has no navy of its own for Russia. Without it DCM gives a Russian
officer the first navy of the coalition that has one (China's PLA Navy in
GCO and Northern Flank, whose Red side lists China first). The behaviour is
checked against DCM's real image by WorldRussianNavyTests.cs; this file holds
the repository's side of it: the book's premise, the switch, the hash lock and
the options file.
"""
import json
import re
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
BOOK = ROOT / "mods-source/3813157776/commanders/navies.json"
HOOK = ROOT / "integration/beta-feature-parity/runtime/WorldRussianNavy.cs"
MOD = ROOT / "integration/beta-feature-parity/runtime/RuntimeFixesMod.cs"
OPTIONS = (ROOT / "integration/runtime-fixes/sest_runtime.ini",
           ROOT / "integration/campaign/SEST_Campaign/plugins/sest_runtime.ini",
           ROOT / "integration/dist/SEST_Integration/plugins/sest_runtime.ini")
CAMPAIGNS = (ROOT / "integration/dist/SEST_Integration/dynamic_campaigns/sest-world-regions-2028/campaign.json",
             ROOT / "integration/dist/SEST_Integration/dynamic_campaigns/sest-gco-northern-flank-2028/campaign.json")


class RussianNavy(unittest.TestCase):
    def test_the_book_has_no_russian_navy_and_a_soviet_one(self):
        navies = json.loads(BOOK.read_text(encoding="utf-8-sig"))["navies"]
        # If DCM ever lists Russia, the hook stands down by itself (it asks the
        # book first); this test then says the premise has changed.
        self.assertEqual([n["id"] for n in navies if "Russia" in (n.get("nations") or [])], [])
        soviet = [n for n in navies if n["id"] == "soviet"]
        self.assertEqual(len(soviet), 1)
        self.assertIn("Soviet", soviet[0]["nations"])
        self.assertEqual([n["id"] for n in navies if "Soviet" in (n.get("nations") or [])], ["soviet"])

    def test_without_the_hook_russia_would_get_the_coalition_s_first_navy(self):
        navies = json.loads(BOOK.read_text(encoding="utf-8-sig"))["navies"]
        of = {nation: n["id"] for n in navies for nation in n.get("nations") or []}
        for path in CAMPAIGNS:
            with self.subTest(campaign=path.parent.name):
                campaign = json.loads(path.read_text(encoding="utf-8"))
                red = next(s for s in campaign["sides"] if "Russia" in s.get("nations", []))
                first = next(of[n] for n in red["nations"] if n in of)
                self.assertEqual(first, "plan", "DCM's own fallback for a Russian officer")
                used = {n for f in campaign["fleets"] if f["side"] == red["id"]
                        for n in [f.get("navy"), *(f.get("sectorNavies") or {}).values()] if n}
                self.assertIn("soviet", used, "the campaign's own Russian fleets use the Soviet navy")

    def test_switch_and_hash_lock(self):
        hook = HOOK.read_text(encoding="utf-8")
        self.assertIn('DcmImages.Refusal(sha, "the Russian navy")', hook)
        self.assertIn('"Russia"', hook)
        self.assertIn('"Soviet"', hook)
        self.assertIn("WorldRussianNavy=0", hook)
        self.assertNotIn("3813157776", hook, "DCM's image comes from the loaded assembly, never a fixed path")
        calls = re.findall(r'WorldRussianNavy\.Start\(assembly, Policy\.TextOption\(lines, "WorldRussianNavy", "1"\) == "1"\);',
                           MOD.read_text(encoding="utf-8"))
        self.assertEqual(len(calls), 1)

    def test_every_options_file_lists_it_on(self):
        for path in OPTIONS:
            with self.subTest(options=str(path.relative_to(ROOT))):
                lines = path.read_text(encoding="utf-8").splitlines()
                self.assertEqual([l for l in lines if l.startswith("WorldRussianNavy=")], ["WorldRussianNavy=1"])
                self.assertEqual(lines.index("WorldRussianNavy=1"), lines.index("WorldCommanderBook=1") + 1)


if __name__ == "__main__":
    unittest.main()
