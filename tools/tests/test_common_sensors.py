"""Tests for integration/common/sensors.py and integration/common/drift.py."""

import io
import json
import os
import sys
import tempfile
import unittest
from contextlib import redirect_stdout
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "integration"))

from common import drift, sensors  # noqa: E402

# Shape of U.S. Navy 2027's December 2026 EA-18G: count 7, no [SensorSystem7],
# a datalink as [SensorSystem8] that the game's 1..count loop never reads.
GROWLER = """[SensorSystems]
NumberOfSensorSystems=7

[SensorSystem1] #Cockpit
Type=Visual
SystemName=Eyes
ModuleType=Sensor

[SensorSystem2] #Radar
Type=Radar
SystemName=AN/APG-79
ModuleType=Sensor

[SensorSystem5] #ECM Pod Central
Type=ECM
SystemName=AN/ALQ-99G
Mount=ALQ-99_C
ModuleType=Sensor

[SensorSystem6] #ECM Pod Wings
Type=ECM
SystemName=AN/ALQ-99G
Mount=ALQ-99
ModuleType=Sensor

[SensorSystem8] #AAM Datalink
Type=Radar
SystemName=AAM_Datalink_AN/APG-79
ModuleType=Sensor

[---------- Weapon Systems ----------]
[WeaponSystems]
NumberOfWeaponSystems=1
Ferry_SensorsToRemove=5,6

[WeaponSystem1] #Hardpoint
AssociatedSensors=SensorSystem8,SensorSystem7,SensorSystem6
AssociatedSensor1=SensorSystem2
"""


class SensorListTests(unittest.TestCase):
    def test_read_reports_gaps_the_game_would_hit(self):
        blocks, declared = sensors.read(GROWLER, "t")
        self.assertEqual([b.old for b in blocks], [1, 2, 5, 6, 8])
        problems = sensors.gaps(blocks, declared)
        self.assertIn("[SensorSystem3] is missing but NumberOfSensorSystems=7", problems)
        self.assertIn("[SensorSystem8] is above NumberOfSensorSystems=7 and never loads", problems)

    def test_write_renumbers_and_follows_references(self):
        blocks, _ = sensors.read(GROWLER, "t")
        pods = [b for b in blocks if (b.value("SystemName") or "").startswith("AN/ALQ-99")]
        ngj = sensors.Sensor(pods[0].old, " #NGJ", "Type=ECM\nSystemName=AN/ALQ-249\n\n")
        kept = [ngj if b is pods[0] else b for b in blocks if b is not pods[1]]
        out = sensors.write(GROWLER, kept, "t", merge={pods[1].old: pods[0].old})
        self.assertIn("NumberOfSensorSystems=4", out)
        self.assertIn("[SensorSystem3] #NGJ", out)
        self.assertIn("[SensorSystem4] #AAM Datalink", out)
        self.assertNotIn("[SensorSystem5]", out)
        # datalink 8->4, missing 7 dropped, wing pod 6 follows the NGJ to 3
        self.assertIn("AssociatedSensors=SensorSystem4,SensorSystem3", out)
        self.assertIn("Ferry_SensorsToRemove=3\n", out)
        self.assertIn("AssociatedSensor1=SensorSystem2", out)
        again, declared = sensors.read(out, "t")
        self.assertEqual(sensors.gaps(again, declared), [])

    def test_dropped_single_reference_is_commented_out(self):
        blocks, _ = sensors.read(GROWLER, "t")
        kept = [b for b in blocks if b.old != 2]
        out = sensors.write(GROWLER, kept, "t")
        self.assertIn("#AssociatedSensor1=SensorSystem2", out)

    def test_unknown_replace_lists_stop_the_build(self):
        with self.assertRaises(SystemExit):
            blocks, _ = sensors.read(GROWLER, "t")
            sensors.write(GROWLER + "AssociatedSensorsReplace=1\n", blocks, "t")


class DriftTests(unittest.TestCase):
    def setUp(self):
        drift._skipped.clear()
        self.env = os.environ.pop("SEST_STRICT_DRIFT", None)

    def tearDown(self):
        drift._skipped.clear()
        if self.env is not None:
            os.environ["SEST_STRICT_DRIFT"] = self.env

    def test_skip_records_and_write_is_deterministic(self):
        with tempfile.TemporaryDirectory() as tmp:
            with redirect_stdout(io.StringIO()):
                drift.skip("P", "b", "gone")
                drift.skip("P", "a", "gone too")
            path = drift.write("P", root=Path(tmp))
            data = json.loads(path.read_text())
            self.assertEqual([s["item"] for s in data["skipped"]], ["a", "b"])
            drift._skipped.clear()
            self.assertIsNone(drift.write("P", root=Path(tmp)))
            self.assertFalse(path.exists())

    def test_strict_mode_stops(self):
        os.environ["SEST_STRICT_DRIFT"] = "1"
        with self.assertRaises(SystemExit):
            drift.skip("P", "x", "gone")


if __name__ == "__main__":
    unittest.main()
