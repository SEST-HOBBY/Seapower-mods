"""MNO's whole copies of other authors' unit files (tools/build_copy_manifest.py,
runtime/StaleCopies.cs): the recorded list is current, and its rules."""
import subprocess
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools"))
import build_copy_manifest as copies  # noqa: E402


class CopyManifest(unittest.TestCase):
    def test_the_recorded_list_is_current(self):
        rows, _ = copies.collect()
        self.assertGreaterEqual(len(rows), 150)
        self.assertEqual(copies.TARGET.read_text(encoding="utf-8", errors="surrogateescape"), copies.render(rows),
                         "run tools/build_copy_manifest.py after the packs or mods-source change, before the Runtime is built")

    def test_every_recorded_copy_is_its_author_file_plus_the_recorded_changes(self):
        rows, _ = copies.collect()
        for rel, mod, theirs, mine, sets, drops in rows:
            folder = copies.MODS / mod / rel.split("/")[0]
            source = next(f for f in folder.iterdir() if f.name.lower() == rel.split("/")[1])
            self.assertEqual(copies.fingerprint(source.read_bytes()), theirs, rel)
            data = {s: {k.lower(): v for k, v in keys.items()} for s, keys in copies.parse(source.read_bytes()).items()}
            for section, key, value in sets:
                data.setdefault(section, {})[key.lower()] = value
            for section, key, value in drops:
                self.assertEqual(data[section].pop(key.lower()), value, rel)
            shipped = next(f for f in (copies.DIST / rel.split("/")[0]).iterdir() if f.name.lower() == rel.split("/")[1])
            want = {s: {k.lower(): v for k, v in keys.items()} for s, keys in copies.parse(shipped.read_bytes()).items()}
            self.assertEqual({s: k for s, k in data.items() if k}, {s: k for s, k in want.items() if k}, rel)

    def test_reading_follows_the_game(self):
        raw = b"\xef\xbb\xbf// note\r\n[A]\r\n Key = 1 // tail\r\nkey=2\r\n; c\r\n# c\r\n[ -- ]\r\nLost=1\r\n[B]\r\nX=a=b # t\r\n[A]\r\nLate=1\r\n"
        self.assertEqual(copies.parse(raw), {"A": {"Key": "1"}, "B": {"X": "a=b"}})
        self.assertIsNone(copies.parse(b"#!alias other\n[A]\nK=1\n"))
        # Comments, blank lines and line ends are no change; a value is.
        self.assertEqual(copies.fingerprint(b"[A]\nK=1\n"), copies.fingerprint(b"// x\r\n\r\n  [A]  \r\nK=1"))
        self.assertNotEqual(copies.fingerprint(b"[A]\nK=1\n"), copies.fingerprint(b"[A]\nK=2\n"))

    def test_the_dutch_destroyer_update_of_30_december(self):
        """The author's rework that MNO's old copy hid until 1.2.21 rebuilt it by
        hand: the author's new file plus the changes recorded from the old copy
        is that rebuilt copy."""
        rev = "1ec7207f~1"
        author = "mods-source/3444379330/vessels/rnn_ddg_zeven.ini"
        copy = "integration/dist/SEST_Integration/vessels/rnn_ddg_zeven.ini"

        def at(path):
            return subprocess.run(["git", "show", f"{rev}:{path}"], cwd=ROOT, capture_output=True).stdout

        old_author, old_copy = at(author), at(copy)
        if not old_author or not old_copy:
            self.skipTest("the history before 1.2.21 is not in this clone")
        new_author = subprocess.run(["git", "show", "1ec7207f:" + author], cwd=ROOT, capture_output=True, check=True).stdout
        rebuilt = subprocess.run(["git", "show", "159f6839:" + copy], cwd=ROOT, capture_output=True, check=True).stdout
        self.assertNotEqual(copies.fingerprint(old_author), copies.fingerprint(new_author))
        sets, drops = copies.delta(copies.parse(old_author), copies.parse(old_copy))
        self.assertEqual((len(sets), len(drops)), (7, 0))
        data = {s: {k.lower(): v for k, v in keys.items()} for s, keys in copies.parse(new_author).items()}
        for section, key, value in sets:
            data.setdefault(section, {})[key.lower()] = value
        want = {s: {k.lower(): v for k, v in keys.items()} for s, keys in copies.parse(rebuilt).items()}
        self.assertEqual({s: k for s, k in data.items() if k}, {s: k for s, k in want.items() if k})


if __name__ == "__main__":
    unittest.main()
