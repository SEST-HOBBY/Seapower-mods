"""SEST Menu Background 1.4.1: a full mod list stays under the game's limit of
4,032 unit classes (the game stopped on its loading screen at 4,040 on
1 January 2027, after a Required Item added ships). The committed DLL runs here
under Mono against a provider that numbers units the way the game does."""
from pathlib import Path
import shutil
import subprocess
import tempfile
import unittest

ROOT = Path(__file__).resolve().parents[2]
PLUGIN = ROOT / "integration/menu-background"
DLL = PLUGIN / "SEST.MenuBackground.dll"


class MenuCatalogGuard(unittest.TestCase):
    def test_the_guard_comes_first(self):
        source = (PLUGIN / "SestMenuBackground.cs").read_text(encoding="utf-8")
        self.assertLess(source.index("CatalogGuard.Install();"), source.index("try { Configure(); }"))

    def test_the_guard_on_the_committed_dll(self):
        if not (shutil.which("mcs") and shutil.which("mono")):
            self.skipTest("needs mono-mcs")
        with tempfile.TemporaryDirectory() as tmp:
            tmp = Path(tmp)
            shutil.copy2(DLL, tmp / DLL.name)
            unity, exe = tmp / "UnityEngine.CoreModule.dll", tmp / "CatalogGuardTests.exe"
            for args in (["-target:library", f"-out:{unity}", str(PLUGIN / "tests/UnityDebugStub.cs")],
                         [f"-r:{tmp / DLL.name}", f"-r:{unity}", f"-out:{exe}", str(PLUGIN / "tests/CatalogGuardTests.cs")]):
                build = subprocess.run(["mcs", "-nologo", "-langversion:7", *args], capture_output=True, text=True, timeout=120)
                self.assertEqual(build.returncode, 0, build.stdout + build.stderr)
            run = subprocess.run(["mono", str(exe)], capture_output=True, text=True, timeout=120)
            self.assertEqual(run.returncode, 0, run.stdout + run.stderr)
            self.assertIn("checks passed", run.stdout)


if __name__ == "__main__":
    unittest.main()
