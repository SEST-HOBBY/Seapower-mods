"""Cruise weapons and glide bombs must keep to their own top speed.

Found 2 Jan 2027 (owner's game): the Ghost Bat mod's Powered JDAM, 555 kn in
its file, reached 1,900 kn. Read from the decompiled Seapower-Scripts
0.9.3-261216 (Missile.cs, MissileSimulator.cs):

 - with ApplyKinematics=True the game adds SustainerAcceleration x 9.81 x
   1.94384 x 1.2 kn every second for SustainerAccelerationTime and takes off
   only drag (density x speed squared x 0.2 x DragCoefficient). MaxVelocity is
   not applied. That suits a rocket that burns for seconds; a push that lasts
   minutes takes the weapon to the speed where drag equals it.
 - without it MaxVelocity holds. The engine then runs all the way only when
   AccelerationTime is exactly 6 (the default); an air-launched weapon with
   another value gets no push and keeps its release speed.
 - without it, and with TerminalDiveDistance under TerminalApproachDist, a
   weapon with no sea-skimming height is sent to sea level at
   TerminalApproachDist instead of along a line to its target.
 - any weapon older than MaxFlightTime is destroyed.
"""
import math
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "integration"))

from common.effective_ini import effective, layer_roots  # noqa: E402

KNOTS_TO_UNITY = 0.0076554087
LONG_BURN_S = 60          # longer than any rocket motor of a subsonic weapon in the collection
SLOWEST_RELEASE_KN = 250

# Weapons MNO corrects: {ammunition: has an engine}
FIXED = {"mq28_gbu-32": True, "mq28_gbu-53": False, "mq28_gbu-54": False}


def number(text, default):
    try:
        return float((text or "").split(",")[0].split("//")[0].strip())
    except ValueError:
        return default


def speed_fault(e):
    """Why this subsonic weapon passes its own MaxVelocity by half or more in level flight, or ""."""
    def get(key, default):
        return number(e.get("Guidance", key), default)

    if (e.get("General", "Type") or "").split("//")[0].strip() != "Missile":
        return ""
    if "true" not in (e.get("Guidance", "ApplyKinematics") or "").lower():
        return ""
    top, drag = get("MaxVelocity", 540.0), get("DragCoefficient", -1.0)
    push, burn = get("SustainerAcceleration", -1.0), get("SustainerAccelerationTime", -1.0)
    if top > 700 or drag <= 0 or push <= 0 or burn < LONG_BURN_S:
        return ""          # supersonic, drag fitted to the range by the game, or a short rocket burn
    level = math.sqrt(push * 9.81 * 1.94384 * 1.2 / (0.2 * drag)) / KNOTS_TO_UNITY
    if level > top * 1.5:
        return f"{push:g} g for {burn:g} s levels out at {level:,.0f} kn at sea level; MaxVelocity is {top:g}"
    return ""


class WeaponSpeed(unittest.TestCase):
    def test_no_subsonic_weapon_outruns_its_top_speed(self):
        names = {p.stem for root in layer_roots() for p in (root / "ammunition").glob("*.ini")}
        faults = {n: w for n in sorted(names)
                  for e in [effective(f"ammunition/{n}.ini")] if e is not None
                  for w in [speed_fault(e)] if w}
        self.assertEqual(faults, {}, "set ApplyKinematics=False as for FIXED (this file's header says why)")

    def test_corrected_weapons_arrive(self):
        for name, engine in FIXED.items():
            e = effective(f"ammunition/{name}.ini")
            self.assertIsNotNone(e, f"{name}: no layer ships it any more; drop its rows from extra-fixes.tsv")

            def get(key, default):
                return number(e.get("Guidance", key), default)
            self.assertEqual(get("AccelerationTime", 6.0) == 6.0, engine, name)
            speed = get("MaxVelocity", 540.0) if engine else SLOWEST_RELEASE_KN
            self.assertGreater(get("MaxFlightTime", 1e9), get("MaxLaunchRange", 40.0) / speed * 3600, name)
            self.assertGreater(get("TerminalDiveDistance", 0.3), get("TerminalApproachDist", 1e9), name)

    def test_the_fault_is_in_the_authors_file(self):
        """Without MNO's stub the weapon is too fast; when this fails the author has corrected it: drop the rows."""
        pack = ROOT / "integration" / "stat-fixes" / "SEST_Stat_Fixes"
        dist = ROOT / "integration" / "dist" / "SEST_Integration"
        for name in FIXED:
            e = effective(f"ammunition/{name}.ini", exclude=(pack, dist))
            if e is not None:
                self.assertTrue(speed_fault(e), f"{name}: the author has corrected it")


if __name__ == "__main__":
    unittest.main()
