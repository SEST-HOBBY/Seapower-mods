"""Run the read-only Rigging collector against isolated, synthetic game folders.

Set SEST_PWSH to a PowerShell executable, or put pwsh/powershell on PATH.
The fixtures contain no captured game binaries, accounts or real save data.
"""
from hashlib import sha256
import json
import os
from pathlib import Path
import shutil
import subprocess
import tempfile
import unittest
import zipfile


ROOT = Path(__file__).resolve().parents[2]
SCRIPT = ROOT / "tools/capture-rigging-evidence.ps1"
PWSH = os.environ.get("SEST_PWSH") or shutil.which("pwsh") or shutil.which("powershell")
PROVIDERS = ("3843688859", "3826122523", "3826396311", "3833019654")
GAME_PAYLOAD = (
    "BepInEx/config/SEST-BetaAnchorChain/AnchorChain.dll",
    "BepInEx/plugins/SEST.BetaSafeBootstrap.dll",
    "Sea Power_Data/Managed/Seapower-Scripts.dll",
)
WORKSHOP_PAYLOAD = tuple("3812461539/plugins/" + name for name in (
    "SEST.RuntimeFixes.dll", "SEST.ContactsFix.dll", "SEST.IdentifyDataPaths.dll"))
MARKER = "SEST/rigging-diagnostics-v1.txt"


def put(path, data):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes(data)
    return path


def snapshot(*roots):
    """Detect changed bytes, timestamps, additions or removals in every input."""
    result = {}
    for root in roots:
        for path in sorted(root.rglob("*")):
            if path.is_file():
                stat = path.stat()
                result[(str(root), path.relative_to(root).as_posix())] = (
                    sha256(path.read_bytes()).hexdigest(), stat.st_size, stat.st_mtime_ns)
    return result


@unittest.skipUnless(PWSH, "PowerShell unavailable: set SEST_PWSH or add pwsh to PATH")
class RiggingCapture(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory(prefix="mno-rigging-capture-")
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name)
        # Spaces and brackets exercise literal path handling, including PS5.1.
        self.game = self.root / "game [fixture]"
        self.workshop = self.root / "workshop [fixture]"
        self.player = self.root / "player [fixture]"
        self.inputs = self.root / "operator inputs"
        self.output = self.root / "output"
        for path in (self.game, self.workshop, self.player, self.inputs, self.output):
            path.mkdir()
        self.source_roots = (self.game, self.workshop, self.player, self.inputs)
        for i, item in enumerate(PROVIDERS):
            # One nested image verifies the recursive provider inventory.
            rel = "nested/SeaPowerRigging.dll" if i == 1 else "SeaPowerRigging.dll"
            put(self.workshop / item / rel, b"synthetic provider image\x00" + item.encode())
        for rel in GAME_PAYLOAD:
            put(self.game / rel, b"synthetic game image\x00" + rel.encode())
        for rel in WORKSHOP_PAYLOAD:
            put(self.workshop / rel, b"synthetic payload image\x00" + rel.encode())
        self.log_sources = {
            "BepInEx.log": put(self.game / "BepInEx/LogOutput.log", b"synthetic loader log\r\n"),
            "Player.log": put(self.player / "Player.log", b"synthetic player log\r\n"),
            "Player-prev.log": put(self.player / "Player-prev.log", b"synthetic previous log\n"),
            "load-order.ini": put(self.player / "load-order.ini", b"[synthetic]\r\n"),
        }
        self.spec_bytes = b'\xef\xbb\xbf{"format":"synthetic-run/1","id":"A1","operator_declared":true}\r\n'
        self.spec = put(self.inputs / "run specification.json", self.spec_bytes)
        self.save = put(self.inputs / "fixed master.save", b"synthetic master save\x00\x01\x02")

    def run_capture(self, label="baseline", extra=(), success=True, freeze_clock=False, output_directory=None):
        before = snapshot(*self.source_roots)
        output_directory = output_directory or self.output
        old_outputs = set(output_directory.glob("*.zip"))
        args = ["-Label", label, "-GameRoot", str(self.game),
                "-WorkshopRoot", str(self.workshop), "-PlayerRoot", str(self.player),
                "-OutputDirectory", str(output_directory), *map(str, extra)]
        if freeze_clock:
            # Deliberately keep the timestamp equal for collision testing.
            # Arguments remain separate argv entries, never shell interpolation.
            shim = self.root / "fixed-clock.ps1"
            shim.write_text("function Get-Date { param([string]$Format) "
                            "if ($Format) { '20000101-000000' } "
                            "else { [datetime]'2000-01-01T00:00:00Z' } }\n"
                            "$scriptPath=$args[0]; $scriptArgs=@($args[1..($args.Length-1)]); "
                            "& $scriptPath @scriptArgs\n", encoding="utf-8")
            command = [str(PWSH), "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass",
                       "-File", str(shim), str(SCRIPT), *args]
        else:
            command = [str(PWSH), "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass",
                       "-File", str(SCRIPT), *args]
        completed = subprocess.run(command, capture_output=True, text=True, timeout=60)
        self.assertEqual(snapshot(*self.source_roots), before,
                         "Collector changed an input file or added a game/Workshop/player file")
        new_outputs = set(output_directory.glob("*.zip")) - old_outputs
        if not success:
            self.assertNotEqual(completed.returncode, 0, completed.stdout + completed.stderr)
            self.assertEqual(new_outputs, set(), completed.stdout + completed.stderr)
            return completed
        self.assertEqual(completed.returncode, 0, completed.stdout + completed.stderr)
        self.assertEqual(len(new_outputs), 1, completed.stdout + completed.stderr)
        archive = new_outputs.pop()
        with zipfile.ZipFile(archive) as zipped:
            members = {name: zipped.read(name) for name in zipped.namelist()}
        evidence = json.loads(members["evidence.json"].decode("utf-8-sig"))
        self.assertEqual(evidence["format"], "mno-rigging-evidence/1")
        self.assertEqual(evidence["label"], label)
        for name in members:
            self.assertFalse(name.lower().endswith((".dll", ".save")), name)
        self.assertNotIn(self.save.read_bytes(), members.values(), "Save content was copied")
        for entry in evidence["logs"]:
            content = members[entry["name"]]
            self.assertEqual(entry["sha256"], sha256(content).hexdigest())
            self.assertEqual(entry["bytes"], len(content))
            self.assertEqual(content, self.log_sources[entry["name"]].read_bytes())
            self.assertIn("last_write_utc", entry)
        return evidence, members, archive

    def test_baseline_preserves_original_payload_contract(self):
        evidence, members, _ = self.run_capture()
        self.assertEqual(set(members), {"evidence.json", *self.log_sources})
        self.assertEqual([p["item"] for p in evidence["providers"]], list(PROVIDERS))
        for provider in evidence["providers"]:
            self.assertTrue(provider["folder_present"])
            self.assertEqual(len(provider["images"]), 1)
            image = provider["images"][0]
            original = self.workshop / provider["item"] / image["path"].replace("\\", "/")
            self.assertEqual(image["sha256"], sha256(original.read_bytes()).hexdigest())
            self.assertEqual(image["bytes"], original.stat().st_size)
            self.assertIn("file_version", image)
        expected = {rel.replace("/", "\\"): sha256((self.game / rel).read_bytes()).hexdigest()
                    for rel in GAME_PAYLOAD}
        expected.update({rel: sha256((self.workshop / rel).read_bytes()).hexdigest()
                         for rel in WORKSHOP_PAYLOAD})
        self.assertEqual({entry["path"]: entry["sha256"] for entry in evidence["payload"]}, expected)
        self.assertEqual(evidence["missing_logs"], [])
        self.assertIsNone(evidence["run_spec"])
        self.assertIsNone(evidence["fixed_save"])
        marker = evidence["diagnostic_marker"]
        self.assertFalse(marker["present"])
        self.assertEqual(marker["state"], "absent")
        self.assertFalse(marker["parser_would_enable"])
        self.assertFalse(marker["runtime_state_verified"])
        for key in ("bytes", "sha256", "bytes_hex", "archive_member"):
            self.assertIsNone(marker[key])

    def test_comparison_metadata_preserves_exact_spec_and_marker(self):
        raw_marker = b"1"
        put(self.player / MARKER, raw_marker)
        evidence, members, _ = self.run_capture("A1", ("-RunSpec", self.spec, "-FixedSave", self.save))
        spec = evidence["run_spec"]
        self.assertEqual(spec["file_name"], self.spec.name)
        self.assertEqual(spec["bytes"], len(self.spec_bytes))
        self.assertEqual(spec["sha256"], sha256(self.spec_bytes).hexdigest())
        self.assertTrue(spec["operator_declared"])
        self.assertEqual(members[spec["archive_member"]], self.spec_bytes)
        save = evidence["fixed_save"]
        self.assertEqual(save["file_name"], self.save.name)
        self.assertEqual(save["bytes"], self.save.stat().st_size)
        self.assertEqual(save["sha256"], sha256(self.save.read_bytes()).hexdigest())
        self.assertFalse(save["actual_loaded_save_verified"])
        marker = evidence["diagnostic_marker"]
        self.assertEqual(marker["relative_path"], MARKER)
        self.assertEqual(marker["state"], "enabled-content")
        self.assertEqual(marker["bytes"], 1)
        self.assertEqual(marker["bytes_hex"], "31")
        self.assertEqual(marker["sha256"], sha256(raw_marker).hexdigest())
        self.assertEqual(members[marker["archive_member"]], raw_marker)
        self.assertTrue(marker["parser_would_enable"])
        self.assertFalse(marker["runtime_state_verified"])
        self.assertIn("operator declarations", evidence["scope"])
        self.assertIn("not proof", evidence["scope"])

    def test_legacy_and_other_run_labels(self):
        for label in ("standalone-on", "standalone-off", "A2", "B1", "B2"):
            with self.subTest(label=label):
                self.run_capture(label)

    def test_marker_empty_disabled_and_trimmed_bom_content(self):
        for raw, enabled in ((b"", False), (b"0", False), (b"\xef\xbb\xbf 1\r\n", True)):
            with self.subTest(raw=raw):
                put(self.player / MARKER, raw)
                evidence, members, _ = self.run_capture()
                marker = evidence["diagnostic_marker"]
                self.assertEqual(marker["state"], "enabled-content" if enabled else "disabled-content")
                self.assertEqual(marker["parser_would_enable"], enabled)
                self.assertEqual(marker["bytes"], len(raw))
                self.assertEqual(marker["bytes_hex"], raw.hex())
                self.assertEqual(marker["sha256"], sha256(raw).hexdigest())
                self.assertEqual(members[marker["archive_member"]], raw)

    def test_oversize_marker_is_explicitly_unread_and_disabled(self):
        put(self.player / MARKER, b"1" + b" " * 64)
        evidence, members, _ = self.run_capture()
        marker = evidence["diagnostic_marker"]
        self.assertTrue(marker["present"])
        self.assertEqual(marker["bytes"], 65)
        self.assertEqual(marker["state"], "oversize-disabled")
        self.assertFalse(marker["parser_would_enable"])
        for key in ("sha256", "bytes_hex", "archive_member"):
            self.assertIsNone(marker[key])
        self.assertNotIn("rigging-diagnostics-v1.txt", members)
        self.assertIn("unavailable", marker["scope"])

    def test_paired_metadata_arguments_required(self):
        for extra in (("-RunSpec", self.spec), ("-FixedSave", self.save)):
            with self.subTest(extra=extra):
                result = self.run_capture("A1", extra, success=False)
                self.assertIn("together", result.stdout + result.stderr)

    def test_unsafe_labels_rejected(self):
        for label in ("../escape", "A1\n", "x" * 33):
            with self.subTest(label=label):
                self.run_capture(label, success=False)

    def test_invalid_spec_rejected_without_output(self):
        for raw in (b"{broken", b"[{}]"):
            with self.subTest(raw=raw):
                self.spec.write_bytes(raw)
                self.run_capture("A1", ("-RunSpec", self.spec, "-FixedSave", self.save), success=False)

    def test_output_names_are_collision_safe_with_same_label_and_timestamp(self):
        _, _, first = self.run_capture(freeze_clock=True)
        first_bytes = first.read_bytes()
        _, _, second = self.run_capture(freeze_clock=True)
        self.assertNotEqual(first.name, second.name)
        for archive in (first, second):
            self.assertRegex(archive.name, r"^MNO-Rigging-baseline-20000101-000000-[0-9a-f]{32}\.zip$")
        self.assertEqual(first.read_bytes(), first_bytes, "Earlier capture was overwritten")

    def test_output_inside_any_protected_root_is_rejected_before_writing(self):
        for root in (self.game, self.workshop, self.player):
            nested = root / "capture output" / "nested"
            nested.mkdir(parents=True)
            for destination in (root, nested):
                with self.subTest(destination=destination):
                    result = self.run_capture(success=False, output_directory=destination)
                    self.assertIn("outside GameRoot, WorkshopRoot and PlayerRoot",
                                  result.stdout + result.stderr)

    def test_output_sibling_with_same_name_prefix_is_allowed(self):
        destination = self.game.with_name(self.game.name + "-captures")
        destination.mkdir()
        _, _, archive = self.run_capture(output_directory=destination)
        self.assertEqual(archive.parent, destination)

    def test_missing_logs_and_provider_remain_explicit(self):
        self.log_sources["Player-prev.log"].unlink()
        shutil.rmtree(self.workshop / PROVIDERS[-1])
        evidence, members, _ = self.run_capture()
        self.assertEqual(evidence["missing_logs"], ["Player-prev.log"])
        self.assertNotIn("Player-prev.log", members)
        self.assertFalse(evidence["providers"][-1]["folder_present"])
        self.assertEqual(evidence["providers"][-1]["images"], [])


if __name__ == "__main__":
    unittest.main()
