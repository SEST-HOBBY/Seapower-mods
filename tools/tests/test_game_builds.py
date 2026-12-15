"""data/game-builds.json is the one list of reviewed game builds; the C# that
reads it must be the generated copy (tools/sync_game_builds.py), and no
C# source on the Keel path may pin a game build of its own again."""
import re
import subprocess
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]


class GameBuilds(unittest.TestCase):
    def test_generated_files_are_in_sync(self):
        run = subprocess.run([sys.executable, str(ROOT / "tools" / "sync_game_builds.py"), "--check"],
                             capture_output=True, text=True)
        self.assertEqual(run.returncode, 0, run.stdout + run.stderr)

    def test_no_hand_written_game_pin_on_the_keel_path(self):
        sys.path.insert(0, str(ROOT / "tools"))
        import sync_game_builds as sync
        hashes = [b["seapower_scripts_sha256"] for b in sync.load()]
        generated = {ROOT / rel for rel, *_ in sync.TARGETS}
        folders = ["integration/beta-anchorchain/source", "integration/beta-feature-parity/runtime",
                   "integration/beta-feature-parity/ui", "integration/beta-feature-parity/identify",
                   "integration/mno-loader/src"]
        found = []
        for folder in folders:
            for f in sorted((ROOT / folder).rglob("*.cs")):
                if f in generated:
                    continue
                text = f.read_text(encoding="utf-8", errors="replace")
                found += [f"{f.relative_to(ROOT)}: {h[:8]}" for h in hashes if h in text]
        self.assertEqual(found, [])

    def test_the_list_is_well_formed(self):
        sys.path.insert(0, str(ROOT / "tools"))
        import sync_game_builds as sync
        builds = sync.load()
        self.assertTrue(any(b["version"] == "0.9.3-261204b" for b in builds))
        for b in builds:
            self.assertRegex(b["seapower_scripts_sha256"], r"^[0-9a-f]{64}$")


if __name__ == "__main__":
    unittest.main()
