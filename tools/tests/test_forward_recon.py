"""A ForwardRecon credit must not be earned by the start picture.

Read from the shipped missions, where the game will read them: the UAV field
team's strip snaps to proven land, which can be a mile or two from the very
installation it is there to find. In 1.0 to 1.1 that, and D8's tent village
0.5 NM from the strip, credited "Obtain a current classification of the land
target area" within seconds of the start (owner's playtest, 18 Dec 2026).
integration/campaign/mission_depth.py NO_RECON_CREDIT lists the sites left
without the credit; this holds every shipped one that keeps it to the
stand-off, measured from each target to each blue unit present at the start.
"""
import math
import re
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
DIST = ROOT / "integration" / "dist" / "SEST_Integration"
sys.path.insert(0, str(ROOT / "integration" / "campaign"))
from mission_depth import RECON_STANDOFF_NM  # noqa: E402

SECTION = re.compile(r"^\[([^\]]+)\][^\n]*\n(.*?)(?=^\[|\Z)", re.M | re.S)


def sections(path):
    return dict(SECTION.findall(path.read_text(encoding="utf-8", errors="replace")))


def spot(body):
    m = re.search(r"^RelativePositionInNM=([-\d.]+),[^,]*,([-\d.]+)", body, re.M)
    return (float(m.group(1)), float(m.group(2))) if m else None


def present_at_start(body):
    return not re.search(r"^(Disabled=True|SpawnByVariable=)", body, re.M)


class ForwardRecon(unittest.TestCase):
    def test_no_shipped_recon_credit_is_free(self):
        checked = 0
        for path in sorted(DIST.rglob("*.ini")):
            secs = sections(path)
            trig = next((b for b in secs.values()
                         if "Action_ObjectivesCompleted=ForwardRecon" in b), None)
            if trig is None:
                continue
            checked += 1
            targets = re.search(r"^Condition_Units=(.+)$", trig, re.M).group(1).split(",")
            blue = [spot(b) for n, b in secs.items()
                    if n.startswith("Taskforce1") and spot(b) and present_at_start(b)]
            nearest = min(math.dist(spot(secs[t]), b) for t in targets if spot(secs.get(t, "")) for b in blue)
            with self.subTest(mission=path.name):
                self.assertGreaterEqual(nearest, RECON_STANDOFF_NM,
                                        f"a blue start unit is {nearest:.1f} NM from a ForwardRecon target")
        self.assertGreater(checked, 0, "no mission carries ForwardRecon any more")


if __name__ == "__main__":
    unittest.main()
