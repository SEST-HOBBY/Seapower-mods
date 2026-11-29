"""The release records describe the current build.

tools/update_release_records.py derives the current-release statements in
upload-manifest.json and validation.json from the files that are authoritative
for them. If this fails, run python3 tools/update_release_records.py after
refresh_upload_manifest.py and commit the result.
"""
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]


def run(*args):
    return subprocess.run([sys.executable, *args], cwd=ROOT, capture_output=True, text=True)


def test_release_records_are_current():
    r = run('tools/update_release_records.py', '--check')
    assert r.returncode == 0, r.stdout + r.stderr


def test_release_consistency_strict_passes():
    r = run('tools/check_release_consistency.py', '--strict')
    assert r.returncode == 0, r.stdout + r.stderr
