#!/usr/bin/env python3
"""Rebuild every SEST pack from mods-source/, in dependency order.

Why order matters: SEST_RAAF_Bases validates its air groups against sibling
packs' output (integration/raaf-bases/build_pack.py resolves squadrons through
integration/*/SEST_*/aircraft/), so on a clean tree it must build after the
packs it reads. That edge is declared in data/mod-catalog.json's local_packs
registry as "build_after" — this script topologically sorts on it, so the
ordering can never again be satisfied only by accident of alphabetical
iteration. Once every pack is built it runs the steps that read all of them
(AFTER_EVERY_PACK: the unit rules, the combat cost list, the Gallery's spec
sheet) and then consolidates the dist.

    python3 tools/build_all.py               # rebuild every pack in order
    python3 tools/build_all.py --from-scratch  # delete pack output first, then
                                               # rebuild; with committed output,
                                               # `git status` after a clean run
                                               # must come back empty

--from-scratch plus a clean `git status` is the repo's regression gate: it
proves the committed pack output is byte-identical to what the builders
produce from the current mods-source export.
"""
import argparse
import json
import shutil
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent


def ordered_packs():
    packs = json.loads((ROOT / "data" / "mod-catalog.json").read_text(encoding="utf-8"))["local_packs"]
    by_folder = {p["folder"]: p for p in packs}
    # Gallery resolves display names from the generated Name Fixes pack.
    gallery = by_folder.get("SEST_Gallery")
    if gallery and "SEST_Name_Fixes" in by_folder:
        dependencies = gallery.setdefault("build_after", [])
        if "SEST_Name_Fixes" not in dependencies:
            dependencies.append("SEST_Name_Fixes")
    done, out = set(), []

    def visit(pack, chain=()):
        if pack["folder"] in done:
            return
        if pack["folder"] in chain:
            sys.exit(f"build_after cycle: {' -> '.join(chain + (pack['folder'],))}")
        for dep in pack.get("build_after", []):
            if dep not in by_folder:
                sys.exit(f"{pack['folder']}: build_after names unknown pack {dep!r}")
            visit(by_folder[dep], chain + (pack["folder"],))
        done.add(pack["folder"])
        out.append(pack)

    for pack in packs:
        visit(pack)
    return out


# What runs once every pack is built, in this order. Each step reads output of
# packs that build after its owner, so the owner's own turn cannot write it on
# a clean tree: there, those packs do not exist yet.
AFTER_EVERY_PACK = (
    # GCO's aircraft values (integration/world-sandbox/aircraft_values.py)
    # read SEST_Combat_Costs' aircraft price list, and SEST_Combat_Costs builds
    # after SEST_World_Campaign. On --from-scratch that list does not exist in
    # the world pack's own turn (found 24 Dec 2026 by the gates job), so its
    # builder runs again here, before the steps that read the built campaign.
    ("aircraft values from the built price list (SEST_World_Campaign, built again)",
     "integration/world-sandbox/build_dynamic_campaign.py"),
    # GCO's own-flag aircraft are aliases, which the game reads without the
    # patches to the unit they are made from. Those patches come from packs
    # that build after SEST_World_Campaign (refuelling, stat fixes, loadouts).
    ("base units' patches for GCO's own-flag aircraft",
     "integration/world-sandbox/own_aircraft.py", "--patches"),
    # The unit rules (integration/unit-rules) reach every unit of every pack,
    # and SEST_Replenishment's builder writes their patches. Packs that build
    # after it ship units too. SEST_World_Campaign has to build after it,
    # because its fleets name units from every other pack, and it adds five
    # hull names that old saves use (ch_ffg_jvh and four Indian Navy hulls).
    # On --from-scratch those hulls did not exist in SEST_Replenishment's own
    # turn, so the build came out five reload patches short of the committed
    # pack (found 22 Dec 2026 by the gates job). Its builder therefore runs a
    # second time here, with every pack in place. It has to come before the
    # spec sheet, which reads the patches.
    ("unit rules over every pack (SEST_Replenishment, built again)",
     "integration/replenishment/build_patch.py"),
    # SEST_Campaign stops a mission whose aircraft counts on a tanker and
    # cannot take fuel in the air. The receiver fittings of some aircraft come
    # from SEST_Aerial_Refuelling, which builds after SEST_Campaign (it reads
    # the built missions), so on --from-scratch that stop cannot hold in the
    # campaign pack's own turn (found 23 Dec 2026: Southern Watch 07 and the
    # B-21). Its builder runs again here, with the refuelling pack in place.
    ("missions checked against every pack (SEST_Campaign, built again)",
     "integration/campaign/build_pack.py"),
    # The combat cost list (docs/combat-costs/cost-list.md and .csv) reads
    # SEST_Campaign's built missions, and SEST_Campaign builds after
    # SEST_Combat_Costs (its build_after names the cost pack), so the list is
    # written here rather than by the cost pack's own turn - which on
    # --from-scratch runs before any mission exists.
    ("combat cost list (docs/combat-costs)",
     "integration/combat-costs/build_pack.py", "--list"),
    # The Gallery's spec sheet (SEST_Gallery/Gallery/specs.js) reads every
    # pack's built units - SEST_Stat_Fixes' overwrite patches included, which
    # build after SEST_Gallery - and the cost list just written, so it is
    # written here, before consolidation copies SEST_Gallery into the dist.
    ("Gallery spec sheet (specs.js)",
     "tools/build_encyclopedia_specs.py"),
    # Final stage: merge the per-pack outputs into the one deployable pack.
    ("SEST_Integration (dist)",
     "tools/consolidate_packs.py"),
)


# Generated output is committed, and .gitattributes pins every .ini in it to
# LF. Python's text mode translates "\n" to os.linesep on write, so the same
# builder emits LF on Linux and CRLF on Windows - and 111 of the 117
# write_text() calls across these builders do not pass newline=. Building on
# the gaming PC therefore rewrote roughly 200 files with different bytes and
# identical content, which git reports as a 200-file diff and sync-sest
# refuses to merge on top of.
#
# Fixing it here rather than at the 111 call sites is deliberate: one place
# instead of a hundred, it catches any future builder for free, and it does
# not depend on Path.write_text(newline=...), which only exists on Python
# 3.10+ and would break the build outright on an older interpreter.
#
# .xml is in the list because the campaign pack ships XAML briefing and event
# pages alongside its .ini missions, and they are written by the same builders.
#
# Scope is the generated tree only. mods-source/ is a byte-faithful export
# whose CRLF files are meant to stay CRLF - .gitattributes marks it -text for
# exactly that reason - and it is never touched here.
GENERATED_TEXT = (".ini", ".txt", ".json", ".md", ".cfg", ".csv", ".xml")


def normalise_newlines():
    """Rewrite CRLF to LF across the built packs. A no-op on Linux."""
    fixed = 0
    roots = list((ROOT / "integration").glob("*/SEST_*"))
    for root in roots:
        for f in root.rglob("*"):
            if not (f.is_file() and f.suffix.lower() in GENERATED_TEXT):
                continue
            raw = f.read_bytes()
            if b"\r\n" not in raw:
                continue
            f.write_bytes(raw.replace(b"\r\n", b"\n"))
            fixed += 1
    return fixed


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--from-scratch", action="store_true",
                        help="delete every pack's output folder before rebuilding")
    args = parser.parse_args()

    packs = ordered_packs()
    if args.from_scratch:
        for pack in packs:
            target = ROOT / pack["source"] / pack["folder"]
            if target.exists():
                shutil.rmtree(target)
        dist = ROOT / "integration" / "dist" / "SEST_Integration"
        if dist.exists():
            shutil.rmtree(dist)
        print(f"deleted {len(packs)} pack folders + dist")

    failed = []
    for pack in packs:
        builder = ROOT / pack["source"] / pack["builder"]
        run = subprocess.run([sys.executable, str(builder)], cwd=ROOT,
                             capture_output=True, text=True)
        status = "ok" if run.returncode == 0 else "FAILED"
        print(f"  {status:<7} {pack['folder']}")
        if run.returncode != 0:
            failed.append(pack["folder"])
            print("    " + (run.stdout + run.stderr).strip().replace("\n", "\n    "))

    if failed:
        sys.exit(f"{len(failed)} builder(s) failed: {', '.join(failed)}")

    for label, script, *arguments in AFTER_EVERY_PACK:
        run = subprocess.run([sys.executable, str(ROOT / script), *arguments],
                             cwd=ROOT, capture_output=True, text=True)
        print(("  ok      " if run.returncode == 0 else "  FAILED  ") + label)
        if run.returncode != 0:
            sys.exit("    " + (run.stdout + run.stderr).strip().replace("\n", "\n    "))

    fixed = normalise_newlines()
    if fixed:
        print(f"  normalised {fixed} generated file(s) to LF")

    print(f"\nall {len(packs)} packs built and consolidated. If output is committed, "
          "`git status` should now be clean — a diff means mods-source or a builder changed.")


if __name__ == "__main__":
    main()
