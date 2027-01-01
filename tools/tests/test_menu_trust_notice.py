"""SEST Menu Background 1.4.0: the early start and the Trust notice.

The plugin asks Keel to start it before the game's first load screen. Keel
0.10.0 does not ask an untrusted player about MNO Loader on such a start (PC
test of 31 Dec 2026), so the same DLL tells the player where Keel's Trust
button is. The rules run here under Mono against the committed DLL; the look
on screen is the PC test's.
"""
from pathlib import Path
import shutil
import subprocess
import tempfile
import unittest

ROOT = Path(__file__).resolve().parents[2]
PLUGIN = ROOT / "integration/menu-background"
DLL = PLUGIN / "SEST.MenuBackground.dll"


class MenuTrustNotice(unittest.TestCase):
    def test_the_source_asks_for_the_blocking_start_and_carries_the_notice(self):
        source = (PLUGIN / "SestMenuBackground.cs").read_text(encoding="utf-8")
        self.assertIn('[assembly: AssemblyMetadata("Keel.BlockingStart", "true")]', source)
        # The early start is only safe with the notice in the same DLL.
        for name in ("class TrustNoticeRules", "class TrustNotice\n", "class TrustNoticeView : MonoBehaviour", "trust.Begin("):
            self.assertIn(name, source)
        # The plugin reads Keel's config; the answer is the player's to give to Keel.
        notice = source[source.index("public static class TrustNoticeRules"):source.index("// The campaign map's tile guard (TileGuard=1")]
        for write in ("File.Write", "File.Append", "File.Delete", "File.Move", "File.Copy", "StreamWriter", "FileMode."):
            self.assertNotIn(write, notice, "the Trust notice must not write any file")

    def test_the_rules_on_the_committed_dll(self):
        if not (shutil.which("mcs") and shutil.which("mono")):
            self.skipTest("needs mono-mcs")
        with tempfile.TemporaryDirectory() as tmp:
            tmp = Path(tmp)
            shutil.copy2(DLL, tmp / DLL.name)
            exe = tmp / "TrustNoticeTests.exe"
            build = subprocess.run(["mcs", "-nologo", "-langversion:7", f"-r:{tmp / DLL.name}", f"-out:{exe}",
                                    str(PLUGIN / "tests/TrustNoticeTests.cs")], capture_output=True, text=True, timeout=120)
            self.assertEqual(build.returncode, 0, build.stdout + build.stderr)
            run = subprocess.run(["mono", str(exe)], capture_output=True, text=True, timeout=120)
            self.assertEqual(run.returncode, 0, run.stdout + run.stderr)
            self.assertIn("checks passed", run.stdout)


if __name__ == "__main__":
    unittest.main()
