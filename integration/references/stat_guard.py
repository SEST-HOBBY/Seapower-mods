#!/usr/bin/env python3
"""Hold SEST's own packs to the unit and weapon audit (pass 1 and 3a checks on SEST-set values).

The audit of 18 Dec 2026 found implausible numbers in files SEST ships: copied airframes, two SEST
copies of one missile that disagree, warheads off the base game's scale. Most were forked from author
mods, but once SEST ships a file the number is SEST's to answer for. This guard lists every such flag
(consistency_audit.guard() for units, weapon_audit.guard() for weapons) and compares the list with a
reviewed baseline, STAT-GUARD-BASELINE.tsv:

  * a flag that is not in the baseline is new: a pack change or a newly forked file brought it in.
    Fix the value, or add the row with a status and a reason after checking a published source;
  * a baseline row that no longer flags is stale: the value was fixed, remove the row.

    python3 integration/references/stat_guard.py            # report new and stale rows
    python3 integration/references/stat_guard.py --write    # rewrite the baseline, keeping notes

tools/tests/test_unit_stat_guard.py runs the same comparison.
"""
import csv
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import consistency_audit as ca  # noqa: E402
import weapon_audit as wa  # noqa: E402

BASELINE = HERE / "STAT-GUARD-BASELINE.tsv"
FIELDS = ("subject", "check", "status", "note", "detail", "file")
STATUSES = ("open", "deliberate", "to review")


def flags():
    """{(subject, check): flag} for every SEST-set value the audit checks flag."""
    out = {}
    for f in ca.guard(ca.collect()) + wa.guard():
        out.setdefault((f["subject"], f["check"]), f)
    return out


def baseline():
    if not BASELINE.is_file():
        return {}
    with BASELINE.open(encoding="utf-8", newline="") as fh:
        return {(r["subject"], r["check"]): r for r in csv.DictReader(fh, delimiter="\t")}


def compare(current, base):
    new = sorted(k for k in current if k not in base)
    stale = sorted(k for k in base if k not in current)
    return new, stale


def write(current, base):
    rows = []
    for key, f in sorted(current.items()):
        old = base.get(key, {})
        rows.append({"subject": key[0], "check": key[1], "status": old.get("status") or "to review",
                     "note": old.get("note", ""), "detail": f["detail"], "file": f["file"]})
    with BASELINE.open("w", encoding="utf-8", newline="") as fh:
        w = csv.DictWriter(fh, fieldnames=FIELDS, delimiter="\t", lineterminator="\n")
        w.writeheader()
        w.writerows(rows)
    return rows


def main():
    current, base = flags(), baseline()
    if sys.argv[1:] == ["--write"]:
        rows = write(current, base)
        print(f"{len(rows)} rows written to {BASELINE.name}")
        return
    new, stale = compare(current, base)
    for k in new:
        print("NEW   ", k[0], "|", k[1], "|", current[k]["detail"])
    for k in stale:
        print("STALE ", k[0], "|", k[1])
    print(f"{len(current)} flags on SEST-set values; {len(new)} new, {len(stale)} stale")
    sys.exit(1 if new or stale else 0)


if __name__ == "__main__":
    main()
