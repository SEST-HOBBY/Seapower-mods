"""Upstream drift: a Workshop author removed something a SEST pack builder names.

The pack builders stop (sys.exit) whenever the mods they adapt no longer look
the way the builder expects, so a person decides what the change means. Most
of those stops must stay: a renumbered section or a reworked loadout needs a
judgement. One kind does not: the thing the SEST change was for is gone from
every mod. A stub, an override or a roster line for a unit no mod ships any
more changes nothing, or names a unit the game cannot spawn; the only safe
answer is to leave it out. Stopping the whole pack for that made every
author's clean-up a failed build (15 Dec 2026: five packs, one stop each).

A builder calls skip() at exactly those places, instead of sys.exit. The
skip is printed as a DRIFT line and kept, so the build's summary and
data/drift/<pack>.json list every item left out and why; a person reviews
them when convenient, and the next capture shows whether the item came back.

    from common import drift
    if gone:
        drift.skip("SEST_Collection_Fixes", uid, "no mod ships vessels/x.ini any more")
        continue
    ...
    drift.write("SEST_Collection_Fixes")      # once, at the end of the build

SEST_STRICT_DRIFT=1 in the environment turns every skip back into a stop,
for a release candidate that must have no unreviewed drift.
"""
import json
import os
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "data" / "drift"

_skipped = {}


def strict():
    return os.environ.get("SEST_STRICT_DRIFT", "") == "1"


def skip(pack, item, reason):
    """Leave item out of pack's output because the mods no longer ship it."""
    if strict():
        sys.exit(f"{item}: {reason} (SEST_STRICT_DRIFT=1)")
    _skipped.setdefault(pack, []).append({"item": item, "reason": reason})
    print(f"    DRIFT {item}: {reason} - left out")


def skipped(pack):
    return list(_skipped.get(pack, []))


def write(pack, root=None):
    """data/drift/<pack>.json: what this build left out. Sorted, no time stamp,
    so an unchanged build writes the same bytes; removed when nothing drifted
    (returns None then). root overrides the folder, for tests."""
    out = Path(root) if root else OUT
    path = out / f"{pack}.json"
    rows = sorted(_skipped.get(pack, []), key=lambda r: (r["item"], r["reason"]))
    if not rows:
        if path.exists():
            path.unlink()
        return None
    out.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps({
        "_comment": "Items this pack's builder left out because no installed mod ships "
                    "them any more (integration/common/drift.py). Review, then either "
                    "remove the entry from the builder's tables or re-export.",
        "pack": pack,
        "skipped": rows,
    }, indent=1, ensure_ascii=False) + "\n", encoding="utf-8")
    return path
