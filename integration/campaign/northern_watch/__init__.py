#!/usr/bin/env python3
"""SEST NORTHERN WATCH - The Bear Gap.

Six Task Force Mode missions, 14 October to 18 November 2028, in the
Norwegian and Barents Seas: the same six weeks as Southern Watch, at the top
of the map. With America's ready combat power drawn to the western Pacific,
Russia declares a "navigation safety zone" from the Kola coast to Svalbard,
and a Royal Navy led NATO task group, Task Group 331, is sent to hold the
line between the North Cape and Bear Island: the gap every Northern Fleet
submarine must cross to reach the Atlantic.

It is the Arctic told as a standard mission campaign, in place of the two
regional cuts of Global Command Operations (Northern Flank and Northern Sea
Route; owner, 22 Dec 2026): the same water and the same Northern Fleet, as
authored missions with a bought force that carries from one to the next.

Built on Southern Watch's, Southern Reach's, Sulu Line's and Makran Line's
rules (campaign_data.py's docstring, southern_reach/AUTHORING.md), plus
three of its own:

  1. The tanker is the campaign. The nearest base is two days' steaming
     south, so the group rearms only where a mission brings its Tide-class
     tanker up (NW01, NW03, NW05), and she is sold only in those windows.

  2. Svalbard is not a base. The 1920 treaty forbids one, and no mission
     places a military unit ashore there for either side. Fields are the
     Norwegian mainland's: Banak, Andoya, Evenes.

  3. "Blue" is the player: Taskforce1 is the United Kingdom, with Danish,
     Dutch and Norwegian ships in the group. The proven-point pool has no
     point north of the Arctic Circle, so every mission is proved against
     the coastline (geo/barents_theatre_coast.json, GEOGRAPHY="coast").
     Every mission stays south and west of the October and November ice
     edge (clear water to 78 N west of Svalbard and across the southern
     Barents Sea; NSIDC 2016-2025, the Arctic sea ice review of 16 Dec
     2026).

Each mission is its own module (nw01_*.py ... nw06_*.py) exporting MISSION:

    python3 integration/campaign/build_pack.py --dry-run --campaign northern-watch --only NW01
"""
import importlib
import os
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent))

from .lore import EVENTS  # noqa: E402
from .tables import (CALENDAR, MODULES, ROSTER, SUPPLY, TASKFORCE,  # noqa: E402
                     DIFFICULTIES, COMMANDER)

# While a mission is being written the others may not exist yet. With
# SR_ALLOW_MISSING set (the builder's own switch for a partial campaign) the
# package skips a missing module; a real build never sets it.
_PARTIAL = bool(os.environ.get("SR_ALLOW_MISSING"))
MISSING = []
MISSIONS = []


def check_fields(mission):
    """A British field holds only what the player buys or the mission
    places. A field written without a CustomAirGroup gets its unit file's
    [AirGroup] for free - the stock airfield_small_1's F-4D/Es, RA-5Cs,
    EA-6Bs, E-3A, P-3Cs, SH-3Hs and CH-46s, a 1970s U.S. wing on a 2028
    British field (Sulu Line's lesson of 27 Oct 2026). So every player-side
    field says what it holds - air_group=[] for an empty one - and one that
    does not stops the build. A field is any unit whose type names an
    airfield or an airbase."""
    for u in mission["units"]:
        if (u["side"] == "blue" and u.get("air_group") is None
                and any(w in u["type"] for w in ("airfield", "airbase"))):
            raise SystemExit(f"{mission['code']}: {u['type']} inherits its stock air "
                             "group - give it air_group=[] or its own flights")


for _mod in MODULES:
    try:
        _m = importlib.import_module(f"{__name__}.{_mod}").MISSION
    except ModuleNotFoundError as _exc:
        if _PARTIAL and _exc.name == f"{__name__}.{_mod}":
            MISSING.append(_mod)
            continue
        raise
    _cal = CALENDAR[_m["code"]]
    for _k, _v in zip(("date", "points", "generation", "anchor"), _cal):
        if _k in _m and _m[_k] != _v:
            raise SystemExit(f"{_m['code']}: {_k}={_m[_k]!r} disagrees with the "
                             f"calendar's {_v!r}")
        _m[_k] = _v
    # The campaign's rule, enforced so no window can drift from it: the group
    # rearms only where its tanker has come up.
    _w = _m.get("window", {})
    if _w.get("rearm") and _m["code"] not in ("NW01", "NW03", "NW05"):
        raise SystemExit(f"{_m['code']}: window rearms - Northern Watch rearms only "
                         "at NW01, NW03 and NW05, where the tanker comes up")
    check_fields(_m)
    MISSIONS.append(_m)

_codes = [m["code"] for m in MISSIONS]
if len(set(_codes)) != len(_codes):
    raise SystemExit("northern_watch: duplicate mission code")
# A variable read is a promise an earlier mission wrote it. This campaign is
# its own save, so every variable it reads is its own.
_declared = {v for m in MISSIONS for v in m.get("declares", [])}
# An event's sets= declares its variable too (mission_events adds it when the
# mission is checked); on a second import the events are already authored.
_declared |= {ev["sets"] for m in MISSIONS for ev in m.get("events", []) if ev.get("sets")}
for _m in MISSIONS:
    _reads = [r["variable"] for r in _m.get("reveal_if", [])]
    _reads += [u["spawn_if"][0] for u in _m["units"] if u.get("spawn_if")]
    if _m.get("window", {}).get("rearm_if"):
        _reads.append(_m["window"]["rearm_if"][0])
    for _v in _reads:
        if _v not in _declared and not _PARTIAL:
            raise SystemExit(f"{_m['code']}: reads campaign variable {_v!r}, "
                             "which no mission declares")
if MISSING:
    print(f"  (partial build) {len(MISSING)} Northern Watch module(s) not written yet: "
          + ", ".join(MISSING))

INFO_DESC = (
    "NORTHERN WATCH - The Bear Gap. October 2028. With America's ready combat power drawn "
    "to the western Pacific, Russia declares a navigation safety zone from the Kola coast "
    "to Svalbard and the Northern Fleet comes out to enforce it. A Royal Navy led NATO task "
    "group, Task Group 331, is sent to hold the line between the North Cape and Bear Island:"
    " the gap every Northern Fleet submarine must cross to reach the Atlantic. Six missions "
    "in the Norwegian and Barents Seas as the polar night comes down: the barrier patrol, "
    "the Svalbard cable, the reinforcement convoy up the Norwegian coast, a submarine trail "
    "under the gap, and the Northern Fleet's surface groups at the edge of their bastion. "
    "The group is Type 45 and Type 23 with their Merlins and Wildcats, Danish, Dutch and "
    "Norwegian ships from the second week, and Royal Air Force Poseidons and Typhoons out "
    "of Norway. The nearest base is two days' steaming south: the group rearms only where "
    "its tanker comes up. The task group, its commander and the events are fiction."
)

BROWSE = {"Northern Watch": "Northern Watch"}
BROWSE_DESC = {
    "Northern Watch": (
        "A Royal Navy led NATO task group's side of the 2028 crisis, October to November: "
        "the Bear Gap barrier, the Svalbard cable and the Northern Fleet's submarines and "
        "surface groups in the Norwegian and Barents Seas."
    ),
}

ROOT = HERE.parents[2]

# In-mission events, weather and the Situation screen's intelligence picture:
# events_intel.py.
from .events_intel import apply as _apply_events, INTEL
_apply_events(MISSIONS)

CAMPAIGN = dict(
    SLUG="sest-northern-watch", TITLE="Northern Watch",
    DISPATCHES="Northern Watch - Dispatches",
    SUBTITLE="The Bear Gap  \u00b7  October - November 2028",
    ART_PREFIX="northern_watch", SERIES_LABEL="NORTHERN WATCH",
    MAP_SERIES="SEST NORTHERN WATCH", GEOGRAPHY="coast", BROWSE=BROWSE,
    BROWSE_DESC=BROWSE_DESC,
    DOCS_DIR=ROOT / "docs" / "campaigns" / "northern-watch",
    COVERAGE_DOC=ROOT / "docs" / "campaigns" / "northern-watch" / "coverage.md",
    CAMPAIGN_NAME_EN="Northern Watch - The Bear Gap (Royal Navy)",
    CAMPAIGN_DIFFICULTY="4", MAP_FOCUS_NM=350, MAP_INSET=(0, 66, 45, 80),
    ROSTER_SOURCE="northern_watch/tables.py",
    INFO_DESC=INFO_DESC, DISPATCH_DESC="", TASKFORCE=TASKFORCE,
    DIFFICULTIES=DIFFICULTIES, ROSTER=ROSTER, COMMANDER=COMMANDER,
    EVENTS=EVENTS, MISSIONS=MISSIONS, EXCUSES={}, INTEL=INTEL,
    OPEN_HOLD=SUPPLY,
    REARM_RULES=(
        "- Rearm: only where the tanker comes up - before The Bear Gap, The Coast Road and "
        "The Bastion's Edge.",
        "- The nearest base is two days' steaming south of the Bear Gap, so the task group "
        "does not go back to rearm between missions. Rearming is free before The Bear Gap, "
        "The Coast Road and The Bastion's Edge, where the group's Tide-class tanker comes up;"
        " at every other force allocation what the ships have fired stays fired. The tanker "
        "is on sale at those three allocations only."))
