"""A loadout must not draw two alternative airframe parts at once.

Some models carry a part in two versions and let each loadout hide one: the
F-15EX has `cft` (conformal tanks fitted) and `no_cft` (the bare fuselage
sides). A loadout that hides neither draws both, and once the game has
measured the file (it does when a mod is uploaded: `[Measured]
PartDragArea_<part>`) it adds the drag area of BOTH parts to that loadout.
On the Steam copy of MNO 1.2.3 that was +0.34 m2 on each of the seven
loadouts MNO adds to the F-15EX, more than a third of the MALICE fits' store
drag: found from the 23 Dec 2026 Long Way Home play test, where an F-15EX
with a MALICE fit could not hold the tanker's speed at 26,000 ft.

This reads every aircraft MNO ships or patches the way the game assembles it
and checks each `X` / `no_X` pair of hideable parts.
"""
import re
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
DIST = ROOT / "integration" / "dist" / "SEST_Integration"
sys.path.insert(0, str(ROOT / "integration"))

from common.effective_ini import effective  # noqa: E402

LOADOUT = re.compile(r"WeaponSystem\d+(\w+)$")


def units():
    out = {p.stem for p in (DIST / "aircraft").glob("*.ini") if not p.stem.endswith("_squadrons")}
    out |= {re.sub(r"_SEST_\w+$", "", p.stem) for p in (DIST / "aircraft_overwrite").glob("*.ini")}
    return sorted(out)


def hide_lists(e):
    """{loadout: parts hidden}, over every weapon system of the loadout."""
    out = {}
    for sec, kv in e.data.items():
        m = LOADOUT.match(sec)
        if not m:
            continue
        for k, v in kv.items():
            if k.lower() == "submodelstohide":
                out.setdefault(m.group(1), set()).update(x.strip() for x in v.split(",") if x.strip())
    return out


def pairs(parts):
    low = {p.lower(): p for p in parts}
    return sorted((p, low["no_" + p.lower()]) for p in parts if "no_" + p.lower() in low)


class AlternativeAirframeParts(unittest.TestCase):
    def test_each_loadout_hides_exactly_one_of_a_pair(self):
        bad, seen = [], 0
        for unit in units():
            e = effective(f"aircraft/{unit}.ini")
            if e is None:
                continue
            hides = hide_lists(e)
            if not hides:
                continue
            for on, off in pairs(set().union(*hides.values())):
                seen += 1
                for loadout, hidden in sorted(hides.items()):
                    n = (on in hidden) + (off in hidden)
                    if n != 1:
                        bad.append(f"{unit} [{loadout}] hides {'both' if n else 'neither'} of {on} / {off}")
        self.assertGreaterEqual(seen, 1, "the F-15EX's cft / no_cft pair was not found: the scan no longer sees it")
        self.assertEqual(bad, [], "\n" + "\n".join(bad))

    def test_f15ex_pack_and_built_copy_agree(self):
        """The built copy is what ships; it must carry the pack's hide lists."""
        pack = ROOT / "integration" / "f-15ex-revamp" / "SEST_F-15EX_Revamp" / "aircraft" / "usaf_f-15ex_SEII.ini"
        built = DIST / "aircraft" / "usaf_f-15ex_SEII.ini"
        self.assertEqual(pack.read_bytes(), built.read_bytes())


if __name__ == "__main__":
    unittest.main()
