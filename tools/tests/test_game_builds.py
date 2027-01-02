"""data/game-builds.json is the one list of reviewed game builds,
data/dcm-images.json the one list of reviewed Dynamic Campaign Mod images and
data/author-images.json the one list of other authors' images SEST binds;
the C# that reads them must be the generated copy (tools/sync_game_builds.py),
and no C# source on the Keel path may pin a game build or a DCM image of its
own again. The game exports the builders read (mods-source/_vanilla and
data/game-reference) must be the newest listed build."""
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

    def test_builds_are_listed_oldest_first(self):
        # Builders take the last entry as the newest build.
        sys.path.insert(0, str(ROOT / "tools"))
        import sync_game_builds as sync
        numbers = [re.match(r"\d+\.\d+\.\d+-(\d{6})", b["version"]).group(1) for b in sync.load()]
        self.assertEqual(numbers, sorted(numbers))

    def test_game_exports_are_the_newest_listed_build(self):
        # Every builder forks the game's own text from mods-source/_vanilla, and
        # the sensor fix-ups read data/game-reference/<version>. On 15 Dec the
        # baseline was still 0.9.2 Build 261113 while 261204b was listed, so 12
        # shipped files carried old game text over the game's 4 Dec fixes. Take
        # both exports in with the capture that lists a new build.
        sys.path.insert(0, str(ROOT / "tools"))
        import sync_game_builds as sync
        version = sync.load()[-1]["version"]
        number, build = version.split("-", 1)
        # The game's log leaves off the letter: "0.9.3 Build 261204 Public Beta".
        want = f"{number} Build {build.rstrip('abcdefghijklmnopqrstuvwxyz')} "
        for log in [ROOT / "mods-source" / "_vanilla" / "changelog.txt",
                    ROOT / "data" / "game-reference" / version / "changelog.txt"]:
            with self.subTest(log=log.relative_to(ROOT).as_posix()):
                self.assertTrue(log.is_file(), f"no game export for {version}")
                first = re.search(r"(?m)^\d\d-\w{3}-\d{4}: (.+)$", log.read_text(encoding="utf-8", errors="replace"))
                self.assertIsNotNone(first, "no dated entry in the changelog")
                self.assertIn(want, first.group(1) + " ", f"the export is not {version}")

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

    def test_no_hand_written_dcm_pin_in_the_gco_features(self):
        sys.path.insert(0, str(ROOT / "tools"))
        import sync_game_builds as sync
        hashes = [i["sha256"] for i in sync.load_dcm()]
        generated = {ROOT / rel for rel, *_ in sync.DCM_TARGETS}
        found = []
        for folder in ["integration/beta-feature-parity/runtime", "integration/beta-feature-parity/ui"]:
            for f in sorted((ROOT / folder).rglob("*.cs")):
                if f in generated:
                    continue
                text = f.read_text(encoding="utf-8", errors="replace")
                # A hash in a comment is a record, not a pin.
                code = "\n".join(line.split("//")[0] for line in text.splitlines())
                found += [f"{f.relative_to(ROOT)}: {h[:8]}" for h in hashes if h in code]
        self.assertEqual(found, [])

    def test_no_hand_written_author_pin_in_the_plugins(self):
        sys.path.insert(0, str(ROOT / "tools"))
        import sync_game_builds as sync
        hashes = [i["sha256"] for m in sync.load_authors() for i in m["images"]]
        generated = {ROOT / rel for rel, *_ in sync.AUTHOR_TARGETS} | {ROOT / sync.AUTHOR_CONTRACT_TARGET[0]}
        found = []
        for folder in ["integration/beta-feature-parity/runtime", "integration/beta-feature-parity/ui",
                       "integration/beta-feature-parity/identify"]:
            for f in sorted((ROOT / folder).rglob("*.cs")):
                if f in generated:
                    continue
                code = "\n".join(line.split("//")[0] for line in f.read_text(encoding="utf-8", errors="replace").splitlines())
                found += [f"{f.relative_to(ROOT)}: {h[:8]}" for h in hashes if h in code]
        self.assertEqual(found, [])

    def test_every_author_mod_has_a_contract_and_the_generated_file_is_current(self):
        sys.path.insert(0, str(ROOT / "tools"))
        import sync_game_builds as sync
        mods = sync.load_authors()
        contracts = sync.load_author_contracts(mods)
        self.assertEqual(set(contracts), {m["assembly"] for m in mods})
        for assembly, mod in contracts.items():
            # Every mod can at least be timed on a new version.
            self.assertEqual(mod["features"]["timing observations"]["unchanged"], [], assembly)
        rel, namespace = sync.AUTHOR_CONTRACT_TARGET
        self.assertEqual((ROOT / rel).read_text(encoding="utf-8"), sync.render_author_contracts(namespace, mods, contracts))
        # No feature asks the Runtime for a contract that is not recorded.
        asked = set()
        import re
        for folder in ["runtime", "ui", "identify"]:
            for f in (ROOT / "integration/beta-feature-parity" / folder).glob("*.cs"):
                text = f.read_text(encoding="utf-8", errors="replace")
                asked |= set(re.findall(r'(?:Fits|FitsFile|RequireFit)\((?:\w+(?:\.\w+)*, ?)?"(\w+)", ?"([^"]+)"', text))
                asked |= {("SeaPowerPopOut", x) for x in re.findall(r'RequirePopOutFit\([\w.]+, "([^"]+)"\)', text)}
                asked |= set(re.findall(r'fit\.Invoke\(null, new object\[\] \{ "(\w+)", "([^"]+)"', text))
        asked |= {(m, "pop-out bridge") for m in ("SeaPowerPopOut", "SeaPowerSquadPanel")}
        self.assertGreaterEqual(len(asked), 14)
        for assembly, feature in sorted(asked):
            self.assertIn(feature, contracts[assembly]["features"], assembly)
        named = {(a, f) for a, mod in contracts.items() for f in mod["features"] if f != "timing observations"}
        self.assertEqual(named - asked, set())

    def test_the_dcm_list_is_well_formed(self):
        sys.path.insert(0, str(ROOT / "tools"))
        import sync_game_builds as sync
        images = sync.load_dcm()
        self.assertTrue(any(i["version"] == "1.0.4" and i["status"] == "played" for i in images))
        for i in images:
            self.assertRegex(i["sha256"], r"^[0-9a-f]{64}$")
            self.assertIn(i["status"], ("reviewed", "played"))

    def test_every_gco_feature_has_a_contract(self):
        # A feature that asks DcmAttach.Refusal needs an entry in
        # data/dcm-contracts.json, or it stays off on every new DCM version;
        # and none may go round that question to the list itself.
        import re
        sys.path.insert(0, str(ROOT / "tools"))
        import sync_game_builds as sync
        features, _ = sync.load_contracts(sync.load_dcm())
        asked = set()
        for f in sorted((ROOT / "integration/beta-feature-parity/runtime").glob("*.cs")):
            code = "\n".join(line.split("//")[0] for line in f.read_text(encoding="utf-8").splitlines())
            asked |= set(re.findall(r'DcmAttach\.Refusal\(a, "([^"]+)"\)', code))
            if "DcmAttach.Refusal(a, Feature)" in code:
                asked |= set(re.findall(r'const string Feature = "([^"]+)"', code))
            if f.name not in ("DcmFit.cs", "DcmImages.cs"):
                self.assertNotIn("DcmImages.Refusal(", code, f.name)
        self.assertEqual(asked, set(features))
        withheld = {k for i in sync.load_dcm() for k in i.get("withheld", {})}
        self.assertLessEqual(withheld, set(features))

    def test_the_list_is_well_formed(self):
        sys.path.insert(0, str(ROOT / "tools"))
        import sync_game_builds as sync
        builds = sync.load()
        self.assertTrue(any(b["version"] == "0.9.3-261204b" for b in builds))
        for b in builds:
            self.assertRegex(b["seapower_scripts_sha256"], r"^[0-9a-f]{64}$")


if __name__ == "__main__":
    unittest.main()
