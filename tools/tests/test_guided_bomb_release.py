"""Guided bombs: every one an aircraft carries must be releasable by the game's rules.

Found 30 Dec 2026 (owner's play test, Southern Watch 2, F-15EX with the
Quicksink loadout): Dingtools Weapon Pack's dts_gbu-31 has SeekerFOV=1 and
SeekerPassiveRange=1. The game (Seapower-Scripts 0.9.3-261116 and -261216,
read from the decompiled assembly) treats a bomb with a GuidanceType and no
launcher guidance as one that must see its target before it is let go:

 1. WeaponSystemHardpoint.CheckRange refuses the drop ("target is not in
    vertical arc") while the target is more than SeekerFOV / 2 off the
    aircraft's nose.
 2. The sensor range of such a bomb is its seeker's lock range
    (ObjectBase's weapon sensor limit; SeekerPassiveRange, for infrared
    scaled by the target's signature), and CheckMaxRange refuses a target
    beyond it.
 3. EngageSurfaceContact.HighLevelIngress caps the attack height at
    SeekerPassiveRange x sin(SeekerFOV / 2) x 0.7, less 50 ft.

And an aircraft lets any bomb go at its fall point: ObjectBase.GetKinematicRange
is ground speed x fall time, with [Guidance] GravityFactor read as the gravity
itself in m/s2. Above 2 x speed squared / gravity that point is more than 45
degrees below the nose, so a 90 degree seeker (the base game's figure) stops
the drop above 19,500 ft at 300 kn (owner's play test of 1 Jan 2027, MNO
1.2.22). The bombs MNO corrects must be releasable at every height and speed.

So a narrow seeker sends the aircraft down to the sea, below the bomb's own
MinLaunchAltitude, and nothing is ever dropped. These tests read every bomb
the way the game assembles it (all layers, MNO's stubs included) and fail
when one cannot be released. FIXED are the bombs MNO corrects (rows in
integration/stat-fixes/extra-fixes.tsv); KNOWN are faults seen and left
alone, each with its reason, so a new one is noticed when an author's update
brings it.
"""
import math
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "integration"))

from common.effective_ini import effective, layer_roots  # noqa: E402

FEET_PER_NMI = 6076.115
INGRESS_MARGIN_FT = 50.0   # the 0.227 game units HighLevelIngress takes off the cap

# Bombs MNO corrects with a stub; the test fails if one of them is broken again.
FIXED = ("dts_gbu-31", "dts_gbu-32", "f16_gbu-32", "us_gbu-31v3", "usn_gbu-31")

# Faults seen and not corrected: {ammunition: reason}. Remove a line when the author corrects the file.
KNOWN = {}


def number(text, default):
    try:
        return float((text or "").split(",")[0].split("//")[0].strip())
    except ValueError:
        return default


def release_fault(e):
    """Why the game can never release this ammunition from an aircraft, or "" when it can."""
    if (e.get("General", "Type") or "").split("//")[0].strip() != "Bomb":
        return ""
    if int(number(e.get("Guidance", "GuidanceType"), 0)) == 0:
        return ""                                     # unguided: the release point is computed
    if int(number(e.get("Guidance", "MidCourseCorrection"), 0)) in (1, 3):
        return ""                                     # radio command and datalink: the launcher guides
    fov = number(e.get("Guidance", "SeekerFOV"), 60.0)          # the game's default
    reach = number(e.get("Guidance", "SeekerPassiveRange"), 0.0) * FEET_PER_NMI
    floor = number(e.get("Guidance", "MinLaunchAltitude"), 0.0)
    if fov <= 0 or reach <= 0:
        return ""                                     # the game applies neither rule 1 nor rule 3
    half = math.radians(min(fov, 360.0) / 2)
    cap = reach * math.sin(half) * 0.7 - INGRESS_MARGIN_FT
    if cap < floor:
        return (f"high-level attack height {max(cap, 0):,.0f} ft is under MinLaunchAltitude {floor:,.0f} ft "
                f"(SeekerFOV {fov:g}, SeekerPassiveRange {reach / FEET_PER_NMI:g} nmi)")
    if half < math.pi / 2:
        # at the lowest release height the target must be inside the cone AND inside the seeker's reach
        nearest = max(floor, 1.0) / math.tan(half)
        if nearest * nearest + floor * floor > reach * reach:
            return (f"no release point: at {floor:,.0f} ft the target enters the {fov:g} degree cone at "
                    f"{nearest / FEET_PER_NMI:.1f} nmi, beyond the seeker's {reach / FEET_PER_NMI:g} nmi")
    return ""


def envelope_fault(e):
    """Why a level release fails somewhere between the bomb's height limits at 250 to 600 kn, or ""."""
    fov = number(e.get("Guidance", "SeekerFOV"), 60.0)
    reach = number(e.get("Guidance", "SeekerPassiveRange"), 0.0) * FEET_PER_NMI
    gravity = number(e.get("Guidance", "GravityFactor"), 9.81)
    low = number(e.get("Guidance", "MinLaunchAltitude"), 0.0)
    high = min(number(e.get("Guidance", "MaxLaunchAltitude"), 60000.0), 65000.0)
    for knots in (250, 300, 400, 500, 600):
        speed = knots * 0.514444
        for feet in range(int(max(low, 500)), int(high) + 1, 500):
            height = feet * 0.3048
            ahead = speed * math.sqrt(2 * height / gravity)          # the fall point, metres
            below = math.degrees(math.atan2(height, ahead))
            if below > fov / 2:
                return f"at {feet:,} ft and {knots} kn the fall point is {below:.0f} degrees below the nose (SeekerFOV {fov:g})"
            if reach > 0 and math.hypot(ahead, height) > reach * 0.3048:
                return (f"at {feet:,} ft and {knots} kn the fall point is beyond the seeker's "
                        f"{reach / FEET_PER_NMI:g} nmi")
    return ""


def bombs():
    names = set()
    for root in layer_roots():
        folder = root / "ammunition"
        if folder.is_dir():
            names.update(p.stem for p in folder.glob("*.ini"))
    return sorted(names)


class GuidedBombRelease(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.faults = {}
        for name in bombs():
            e = effective(f"ammunition/{name}.ini")
            why = release_fault(e) if e is not None else ""
            if why:
                cls.faults[name] = why

    def test_corrected_bombs_can_be_released(self):
        for name in FIXED:
            self.assertIsNotNone(effective(f"ammunition/{name}.ini"), f"{name}: no layer ships it any more; "
                                 "drop its rows from integration/stat-fixes/extra-fixes.tsv and from FIXED")
            self.assertNotIn(name, self.faults, f"{name}: {self.faults.get(name)}")

    def test_corrected_bombs_drop_at_every_height_and_speed(self):
        for name in FIXED:
            e = effective(f"ammunition/{name}.ini")
            if e is not None:
                self.assertEqual(envelope_fault(e), "", name)

    def test_the_fault_is_in_the_authors_file(self):
        """Without MNO's stub the bomb is broken; when this fails the author has corrected it: drop the rows."""
        pack = ROOT / "integration" / "stat-fixes" / "SEST_Stat_Fixes"
        dist = ROOT / "integration" / "dist" / "SEST_Integration"
        for name in FIXED:
            e = effective(f"ammunition/{name}.ini", exclude=(pack, dist))
            if e is None:
                continue
            self.assertTrue(release_fault(e), f"{name} can be released without MNO's stub: the author has "
                            "corrected it. Drop its rows from integration/stat-fixes/extra-fixes.tsv and from FIXED")

    def test_no_new_bomb_is_unreleasable(self):
        new = {n: w for n, w in self.faults.items() if n not in KNOWN}
        self.assertEqual(new, {}, "guided bombs the game cannot release (see this file's header):\n" +
                         "\n".join(f"  {n}: {w}" for n, w in sorted(new.items())))

    def test_known_list_is_current(self):
        gone = sorted(n for n in KNOWN if n not in self.faults)
        self.assertEqual(gone, [], f"no longer at fault, remove from KNOWN: {gone}")


if __name__ == "__main__":
    unittest.main()
