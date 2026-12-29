#!/usr/bin/env python3
"""Write the edition's weapon names: overrides/language_en/ammunition_names.ini.

    python3 integration/edition/refresh_names.py          # write
    python3 integration/edition/refresh_names.py --check  # exit 1 when out of date

The edition leaves out the retired RAAF F-35A component, so it also leaves out
the names of that component's six rounds (content-audit.json,
removed_retired_weapon_display_keys). Every other name is the canonical pack's.
The file used to be a hand-made copy: it kept the four names of 30 November
2026, and every round MNO added after that showed its file name in the game
(found 29 December 2026). Run this after a build that changes the names.

usaf_aim-120c7 keeps a name, in our own words: Ultimate Missile Workshop
(3672072359) still ships a round of that id without one.
"""
import hashlib
import json
import re
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
NAMES = "language_en/ammunition_names.ini"
CANONICAL = HERE.parent / "dist" / "SEST_Integration" / NAMES
OVERRIDE = HERE / "overrides" / NAMES
BASIS = HERE / "overrides" / "BASIS.json"
OURS = {"usaf_aim-120c7": "AIM-120C-7,AMRAAM,AAM,The AIM-120C-7 is an export version of the AMRAAM radar-guided "
                          "air-to-air missile. Its clipped fins let it fit inside a weapon bay."}


def text():
    audit = json.loads((HERE / "gpt-20261130" / "content-audit.json").read_text(encoding="utf-8"))
    gone = set(audit["removed_retired_weapon_display_keys"])
    kept = [line for line in CANONICAL.read_text(encoding="utf-8").rstrip("\n").split("\n")
            if (re.match(r"([^=\s]+)=", line) or ["", ""])[1] not in gone]
    return "\n".join(kept + [f"{key}={value}" for key, value in OURS.items()]) + "\n"


def basis():
    """BASIS.json's text with this file's canonical hash brought up to date."""
    digest = hashlib.sha256(CANONICAL.read_bytes()).hexdigest()
    return re.sub(rf'("{re.escape(NAMES)}": ")[0-9a-f]{{64}}', rf"\g<1>{digest}", BASIS.read_text(encoding="utf-8"))


def stale():
    return OVERRIDE.read_text(encoding="utf-8") != text() or BASIS.read_text(encoding="utf-8") != basis()


if __name__ == "__main__":
    if "--check" in sys.argv[1:]:
        sys.exit("the edition's weapon names are out of date: run integration/edition/refresh_names.py" if stale() else 0)
    OVERRIDE.write_text(text(), encoding="utf-8", newline="\n")
    BASIS.write_text(basis(), encoding="utf-8", newline="\n")
    print(f"{NAMES}: {len(re.findall('(?m)^[^=#]+=', text()))} names")
