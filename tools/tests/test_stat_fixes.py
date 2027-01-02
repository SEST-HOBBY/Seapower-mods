"""SEST Stat Fixes: every sourced correction must be what the game assembles.

integration/stat-fixes/build_pack.py writes one `#!extend` stub per unit or
weapon from fixes.tsv (the curated part of the 18 Dec 2026 audit's fix list).
These read each corrected unit the way the game assembles it, every layer
INCLUDING the committed pack output, so they fail when another mod or SEST
pack starts to set one of the keys first, when an author removes a unit the
pack still corrects, or when the committed pack drifts from fixes.tsv.
"""
import csv
import importlib.util
import re
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
PACK = ROOT / "integration" / "stat-fixes"
sys.path.insert(0, str(ROOT / "integration"))

from common.effective_ini import effective, header_directives  # noqa: E402

# Several packs name their builder build_pack.py; load this one under its own
# name so test discovery never hands us another pack's cached module.
_spec = importlib.util.spec_from_file_location("stat_fixes_build_pack", PACK / "build_pack.py")
build_pack = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(build_pack)

OUT = build_pack.OUT
SECTION = re.compile(r"^\[(.+)\]\s*$")


def stub_values(path):
    """[(section, key, value)] a stub sets, in file order."""
    out, sec = [], None
    for line in path.read_text(encoding="utf-8").splitlines():
        m = SECTION.match(line)
        if m:
            sec = m.group(1)
        elif sec and "=" in line and not line.startswith("#"):
            k, v = line.split("=", 1)
            out.append((sec, k.strip(), v.strip()))
    return out


def stubs():
    return sorted(p for p in OUT.glob("*_overwrite/*.ini"))


def same(a, b):
    try:
        return abs(float(a) - float(b)) < 1e-6
    except (TypeError, ValueError):
        return (a or "").strip() == (b or "").strip()


def left_out():
    """{(target, key)} the committed REVIEW.md lists under "Left out by the build"."""
    text = build_pack.REVIEW.read_text(encoding="utf-8")
    part = text.split("## Left out by the build", 1)[1] if "## Left out by the build" in text else ""
    return {(m.group(1), m.group(2)) for m in re.finditer(r"^\| (\S+\.ini) \| ([\w./+-]+) \|", part, re.M)}


class StatFixes(unittest.TestCase):
    def test_every_stub_extends_a_unit_that_still_loads(self):
        bad = []
        for p in stubs():
            targets = [t for kind, ts in header_directives(p) if kind == "extend" for t in ts]
            folder = p.parent.name[:-len("_overwrite")]
            want = f"{folder}/{p.name[:-len(build_pack.SUFFIX + '.ini')]}.ini"
            if targets != [want]:
                bad.append(f"{p.name}: extends {targets}, expected [{want}]")
            elif effective(want, exclude=(OUT,)) is None:
                bad.append(f"{p.name}: no layer ships {want} any more")
        self.assertEqual(bad, [], "rebuild integration/stat-fixes (build_all)")

    def test_every_value_the_pack_sets_is_what_the_game_reads(self):
        lost = []
        for p in stubs():
            target = re.match(r"#!extend\s+(\S+)", p.read_text(encoding="utf-8")).group(1)
            e = effective(target)
            for sec, key, value in stub_values(p):
                got = e.get(sec, key)
                if not same(got, value):
                    lost.append(f"{target} [{sec}] {key}: pack sets {value}, game reads {got} "
                                f"from {e.set_by(sec, key)}")
        self.assertEqual(lost, [], "another layer now sets these keys first; move the fix there")

    def test_every_fix_is_applied_or_explained(self):
        with (PACK / "fixes.tsv").open(encoding="utf-8", newline="") as fh:
            rows = list(csv.DictReader(fh, delimiter="\t"))
        applied = set()
        for p in stubs():
            target = re.match(r"#!extend\s+(\S+)", p.read_text(encoding="utf-8")).group(1)
            for sec, key, _v in stub_values(p):
                applied |= {(target, key), (target, f"{sec}/{key}")}
        twice = sorted({f"{r['target']} {r['key']}" for r in rows
                        if sum(1 for x in rows if (x["target"], x["key"]) == (r["target"], r["key"])) > 1})
        self.assertEqual(twice, [], "one value per key: curate.py must drop the proposal a reviewed value replaces")
        skipped = left_out()
        missing = [f"{r['target']} {r['key']}" for r in rows
                   if (r["target"], r["key"].lstrip("+")) not in applied and (r["target"], r["key"]) not in skipped]
        self.assertEqual(missing, [], "fixes.tsv rows neither in a stub nor in REVIEW.md")

    def test_every_value_cites_its_source(self):
        bare = []
        for p in stubs():
            text = p.read_text(encoding="utf-8")
            keys = {k for _s, k, _v in stub_values(p)} - {"Altitudes"}
            cited = set(re.findall(r"^# (?:\S+/)?(\w+): .*-> .*Published", text, re.M))
            sources = len(re.findall(r"^#   Source: https://", text, re.M))
            if keys - cited or sources < len(cited):
                bare.append(p.name)
        self.assertEqual(bare, [], "each corrected key needs its published figure and source")

    def test_corrected_ceilings_keep_the_altitude_presets(self):
        broken = []
        for p in sorted(OUT.glob("aircraft_overwrite/*.ini")):
            if not any(k == "Ceiling" for _s, k, _v in stub_values(p)):
                continue
            target = re.match(r"#!extend\s+(\S+)", p.read_text(encoding="utf-8")).group(1)
            e = effective(target)
            sec = build_pack.section_of(e, "Ceiling")
            ceiling = float(e.get(sec, "Ceiling"))
            cruise = build_pack.numbers(e.get(build_pack.section_of(e, "CruiseAltitude") or "", "CruiseAltitude"))
            steps = build_pack.numbers(e.get(build_pack.section_of(e, "Altitudes") or "", "Altitudes"))
            if (cruise and cruise[0] >= ceiling) or (steps and max(steps) >= ceiling):
                broken.append(f"{target}: ceiling {ceiling:g}, cruise {cruise[:1]}, highest step "
                              f"{max(steps) if steps else '-'}")
        self.assertEqual(broken, [], "Cruise and Ceiling presets would swap (Altitudes gets both appended)")

    def test_infrared_lrasm_seekers_can_find_a_group_that_moved(self):
        # 24 Dec 2026, owner's GCO battle: 48 dts_agm-158c-3 fired at 170 nmi all flew past a
        # group that had reversed course. The game aims an unlinked missile at launch position
        # plus launch velocity and switches an infrared seeker on TerminalApproachDist from that
        # point, looking at most SeekerGimbalFOV/2 off the nose out to SeekerPassiveRange.
        # The stubs set only those seeker keys; the authors' guidance type, link and
        # TargetMemory (which keeps it off neutral ships) stay theirs.
        for unit in ("dts_agm-158c-3", "f16_agm-158c-3", "usn_agm-158c-3", "usaf_b21_agm-158c"):
            e = effective(f"ammunition/{unit}.ini")
            self.assertIsNotNone(e, unit)
            self.assertEqual(e.get("Guidance", "GuidanceType"), "1", unit)
            reach = float(e.get("Guidance", "SeekerPassiveRange"))
            self.assertGreaterEqual(reach, 25, unit)
            self.assertGreaterEqual(float(e.get("Guidance", "TerminalApproachDist")), reach, unit)
            self.assertGreaterEqual(float(e.get("Guidance", "SeekerGimbalFOV") or 90), 90, unit)
            stub = OUT / "ammunition_overwrite" / f"{unit}_SEST_stat.ini"
            keys = {k for _, k, _ in stub_values(stub)}
            self.assertLessEqual(keys, {"SeekerPassiveRange", "SeekerFOV", "SeekerGimbalFOV",
                                        "TerminalApproachDist", "Power"}, unit)


if __name__ == "__main__":
    unittest.main()
