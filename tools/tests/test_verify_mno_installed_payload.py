"""Installed verifier and capture comparator fixtures; no Steam/game installation needed."""
import hashlib
import importlib.util
import json
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import unittest
import zipfile


ROOT = Path(__file__).resolve().parents[2]
SPEC = importlib.util.spec_from_file_location("mno_payload_comparison", ROOT / "tools/compare_mno_payload.py")
PAYLOAD = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(PAYLOAD)
PWSH = shutil.which("pwsh") or shutil.which("powershell")
VERIFIER = ROOT / "tools/verify-mno-installed-payload.ps1"


class PayloadFixture(unittest.TestCase):
    def setUp(self):
        self.temporary = tempfile.TemporaryDirectory(prefix="mno-payload-test-")
        self.addCleanup(self.temporary.cleanup)
        self.root = Path(self.temporary.name)
        self.game = self.root / "game"
        self.workshop = self.root / "workshop"
        self.game.mkdir()
        self.workshop.mkdir()
        self.files = {}
        self.hashes = {}
        for name, relative in {**PAYLOAD.OWN_FILES, PAYLOAD.NATIVE_NAME: PAYLOAD.NATIVE_PATH}.items():
            base = self.workshop if relative.startswith("3812461539/") else self.game
            path = base / relative
            path.parent.mkdir(parents=True, exist_ok=True)
            data = ("Synthetic fixture, not a DLL: " + name).encode()
            path.write_bytes(data)
            self.files[name] = path
            self.hashes[name] = hashlib.sha256(data).hexdigest()
        self.receipt = {
            "format": 1,
            "target_game_sha256": self.hashes[PAYLOAD.NATIVE_NAME],
            "captured_references": {PAYLOAD.NATIVE_NAME: self.hashes[PAYLOAD.NATIVE_NAME]},
            "files": {name: self.hashes[name] for name in PAYLOAD.OWN_FILES},
            "source_files": {"source/example.cs": "1" * 64},
        }
        self.receipt_path = self.root / "build-receipt.json"
        self.save_receipt()
        self.evidence = {
            "format": "mno-rigging-evidence/1", "label": "baseline",
            "created_utc": "2026-11-30T04:44:11Z",
            "payload": [{"path": relative.replace("/", "\\"), "sha256": self.hashes[name]}
                        for name, relative in {**PAYLOAD.OWN_FILES, PAYLOAD.NATIVE_NAME: PAYLOAD.NATIVE_PATH}.items()],
        }

    def save_receipt(self):
        self.receipt_path.write_text(json.dumps(self.receipt), encoding="utf-8")

    def capture(self, raw=None, extra=None):
        path = self.root / "capture.zip"
        with zipfile.ZipFile(path, "w") as archive:
            archive.writestr("evidence.json", raw if raw is not None else json.dumps(self.evidence))
            for name, data in (extra or {}).items():
                archive.writestr(name, data)
        return path


class CaptureComparatorTests(PayloadFixture):
    def test_complete_match_is_only_reported_hash_evidence(self):
        result = PAYLOAD.compare(PAYLOAD.read_capture(self.capture()), PAYLOAD.receipt_hashes(self.receipt))
        self.assertTrue(result["all_reported_hashes_match_receipt"])
        self.assertEqual(len(result["files"]), 6)
        self.assertEqual(result["loaded_state"], "not_assessed")
        self.assertEqual(result["gameplay_acceptance"], "not_assessed")

    def test_missing_and_mismatched_are_distinct(self):
        self.evidence["payload"] = self.evidence["payload"][1:]
        self.evidence["payload"][0]["sha256"] = "0" * 64
        result = PAYLOAD.compare(self.evidence, PAYLOAD.receipt_hashes(self.receipt))
        self.assertFalse(result["all_reported_hashes_match_receipt"])
        self.assertEqual(result["files"][0]["status"], "missing")
        self.assertEqual(result["files"][1]["status"], "mismatch")

    def test_receipt_path_is_rejected(self):
        self.receipt["files"]["../AnchorChain.dll"] = self.receipt["files"].pop("AnchorChain.dll")
        with self.assertRaises(PAYLOAD.PayloadError):
            PAYLOAD.receipt_hashes(self.receipt)

    def test_duplicate_and_escaped_case_collision_json_keys(self):
        for raw in [b'{"files":{},"files":{}}', b'{"files":{},"FILES":{}}', b'{"files":{},"\\u0066iles":{}}']:
            with self.subTest(raw=raw), self.assertRaises(PAYLOAD.PayloadError):
                PAYLOAD.strict_json(raw)

    def test_native_hash_is_required_and_consistent(self):
        for value in [None, "not-a-hash", "0" * 64]:
            with self.subTest(value=value):
                self.receipt["target_game_sha256"] = value
                with self.assertRaises(PAYLOAD.PayloadError):
                    PAYLOAD.receipt_hashes(self.receipt)

    def test_duplicate_capture_paths_rejected(self):
        self.evidence["payload"].append(dict(self.evidence["payload"][0]))
        with self.assertRaises(PAYLOAD.PayloadError):
            PAYLOAD.compare(self.evidence, PAYLOAD.receipt_hashes(self.receipt))

    def test_capture_path_traversal_rejected(self):
        self.evidence["payload"][0]["path"] = "../AnchorChain.dll"
        with self.assertRaises(PAYLOAD.PayloadError):
            PAYLOAD.compare(self.evidence, PAYLOAD.receipt_hashes(self.receipt))

    def test_archive_case_collision_rejected(self):
        with self.assertRaises(PAYLOAD.PayloadError):
            PAYLOAD.read_capture(self.capture(extra={"EVIDENCE.JSON": "{}"}))

    def test_cli_exit_codes_and_output_preservation(self):
        output = self.root / "comparison.json"
        command = [sys.executable, str(ROOT / "tools/compare_mno_payload.py"), str(self.capture()), str(self.receipt_path), "--output", str(output)]
        run = subprocess.run(command, text=True, capture_output=True, timeout=30)
        self.assertEqual(run.returncode, 0, run.stderr)
        self.assertTrue(json.loads(output.read_text())["all_reported_hashes_match_receipt"])
        kept = output.read_bytes()
        run = subprocess.run(command, text=True, capture_output=True, timeout=30)
        self.assertEqual(run.returncode, 2, run.stderr)
        self.assertEqual(output.read_bytes(), kept)
        self.evidence["payload"][0]["sha256"] = "0" * 64
        self.capture()
        run = subprocess.run(command[:-2], text=True, capture_output=True, timeout=30)
        self.assertEqual(run.returncode, 1, run.stderr)


@unittest.skipUnless(PWSH, "pwsh or powershell is required for the installed-verifier fixtures")
class InstalledVerifierTests(PayloadFixture):
    def run_verifier(self, output=None):
        command = [PWSH, "-NoLogo", "-NoProfile", "-NonInteractive", "-File", str(VERIFIER),
                   "-Receipt", str(self.receipt_path), "-GameRoot", str(self.game), "-WorkshopRoot", str(self.workshop)]
        if output is not None:
            command += ["-Output", str(output)]
        return subprocess.run(command, text=True, capture_output=True, timeout=30)

    def test_complete_match_and_read_only_inputs(self):
        before = {path: path.read_bytes() for path in [self.receipt_path, *self.files.values()]}
        output = self.root / "installed.json"
        run = self.run_verifier(output)
        self.assertEqual(run.returncode, 0, run.stdout + run.stderr)
        result = json.loads(output.read_text())
        self.assertTrue(result["all_installed_hashes_match_receipt"])
        self.assertEqual(len(result["files"]), 6)
        self.assertEqual(result["loaded_state"], "not_assessed")
        for path, data in before.items():
            self.assertEqual(path.read_bytes(), data)

    def test_mismatch_nonzero_and_exact_observed_hash(self):
        self.files["SEST.RuntimeFixes.dll"].write_bytes(b"different runtime")
        output = self.root / "installed.json"
        run = self.run_verifier(output)
        self.assertEqual(run.returncode, 1, run.stdout + run.stderr)
        row = next(r for r in json.loads(output.read_text())["files"] if r["name"] == "SEST.RuntimeFixes.dll")
        self.assertEqual(row["status"], "mismatch")
        self.assertEqual(row["observed_sha256"], hashlib.sha256(b"different runtime").hexdigest())

    def test_missing_file_nonzero(self):
        self.files["SEST.BetaSafeBootstrap.dll"].unlink()
        output = self.root / "installed.json"
        run = self.run_verifier(output)
        self.assertEqual(run.returncode, 1, run.stdout + run.stderr)
        row = next(r for r in json.loads(output.read_text())["files"] if r["name"] == "SEST.BetaSafeBootstrap.dll")
        self.assertEqual(row["status"], "missing")
        self.assertIsNone(row["observed_sha256"])

    def test_native_mismatch_nonzero(self):
        self.files[PAYLOAD.NATIVE_NAME].write_bytes(b"another game build")
        run = self.run_verifier()
        self.assertEqual(run.returncode, 1, run.stdout + run.stderr)
        self.assertIn("mismatch", run.stdout)

    def test_malicious_receipt_name_is_rejected(self):
        self.receipt["files"]["../outside.dll"] = self.receipt["files"].pop("AnchorChain.dll")
        self.save_receipt()
        run = self.run_verifier()
        self.assertEqual(run.returncode, 2, run.stdout + run.stderr)
        self.assertIn("exactly the five", run.stderr)

    def test_duplicate_and_escaped_keys_are_rejected(self):
        good = json.dumps(self.receipt)
        for extra in ['"AnchorChain.dll"', '"ANCHORCHAIN.DLL"', '"\\u0041nchorChain.dll"']:
            with self.subTest(extra=extra):
                raw = good.replace('"AnchorChain.dll":', extra + ':"' + '0' * 64 + '","AnchorChain.dll":', 1)
                self.receipt_path.write_text(raw)
                run = self.run_verifier()
                self.assertEqual(run.returncode, 2, run.stdout + run.stderr)
                self.assertIn("Duplicate or case-colliding JSON key", run.stderr)

    def test_invalid_hash_is_rejected(self):
        for value in ["untrusted", "0" * 64 + "\n", None, 1234]:
            with self.subTest(value=value):
                self.receipt["files"]["AnchorChain.dll"] = value
                self.save_receipt()
                run = self.run_verifier()
                self.assertEqual(run.returncode, 2, run.stdout + run.stderr)
                self.assertIn("Invalid SHA-256", run.stderr)

    def test_invalid_format_is_rejected(self):
        for value in ["1", True, 2]:
            with self.subTest(value=value):
                self.receipt["format"] = value
                self.save_receipt()
                run = self.run_verifier()
                self.assertEqual(run.returncode, 2, run.stdout + run.stderr)

    def test_conflicting_native_reference_is_rejected(self):
        self.receipt["captured_references"][PAYLOAD.NATIVE_NAME] = "0" * 64
        self.save_receipt()
        run = self.run_verifier()
        self.assertEqual(run.returncode, 2, run.stdout + run.stderr)
        self.assertIn("conflicts", run.stderr)

    def test_missing_native_target_hash_is_rejected(self):
        del self.receipt["target_game_sha256"]
        self.save_receipt()
        run = self.run_verifier()
        self.assertEqual(run.returncode, 2, run.stdout + run.stderr)
        self.assertIn("target_game_sha256", run.stderr)

    def test_output_in_game_or_workshop_is_rejected(self):
        for base in [self.game, self.workshop]:
            with self.subTest(base=base):
                output = base / "should-not-exist.json"
                run = self.run_verifier(output)
                self.assertEqual(run.returncode, 2, run.stdout + run.stderr)
                self.assertFalse(output.exists())

    def test_existing_output_is_preserved(self):
        output = self.root / "keep.json"
        output.write_bytes(b"existing user file")
        run = self.run_verifier(output)
        self.assertEqual(run.returncode, 2, run.stdout + run.stderr)
        self.assertEqual(output.read_bytes(), b"existing user file")


if __name__ == "__main__":
    unittest.main()
