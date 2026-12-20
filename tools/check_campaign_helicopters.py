#!/usr/bin/env python3
"""Release gate: no helicopter in a Dynamic Campaign Mod Air force.

    python3 tools/check_campaign_helicopters.py            # MNO's campaigns
    python3 tools/check_campaign_helicopters.py --all      # and every exported campaign
    python3 tools/check_campaign_helicopters.py FILE...    # these campaign.json files

Dynamic Campaign Mod 1.0.6 (b0d6664b) has no helicopter battle-unit kind
(BattleUnitKind is Ship, Submarine, Aircraft, Land, Field). It writes every
unit of an "Air" force into a fixed-wing [TaskforceNAircraftM] section of the
generated battle_<id>.ini; only a SEAL insertion craft is written as a
helicopter. A helicopter there is spawned through SceneCreator.initAircraft
and Aircraft.setTelegraph, and SpeedState.UpdateMachLimit can throw a
NullReferenceException when the aircraft Mach limit curve is absent.
The captured crash is consistent with this path but does not identify the unit.

A unit counts as a helicopter when any definition this repository has for its
id (mods-source exports, the game's own files and the SEST packs, following
#!alias as the game does) says UnitType=Helicopter. Ids compare without case,
as the game's file lookups do on Windows. Ships keep their own helicopters
(AllowHelicopters); catalogue entries and values are not checked here.

Standard library only; reads files, writes nothing. Exit 1 on any finding.
"""
import argparse
import json
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
DEFINITIONS = ("mods-source/*/aircraft/*.ini", "mods-source/_vanilla/original/aircraft/*.ini",
               "integration/*/SEST_*/aircraft/*.ini", "integration/dist/*/aircraft/*.ini")
MNO_CAMPAIGNS = ("integration/*/*/dynamic_campaigns/*/campaign.json",
                 "integration/*/*/legacy_campaigns/*/campaign.json")
ALL_CAMPAIGNS = MNO_CAMPAIGNS + ("mods-source/*/dynamic_campaigns/*/campaign.json",
                                 "mods-source/*/*/dynamic_campaigns/*/campaign.json",
                                 "mods-source/*/legacy_campaigns/*/campaign.json")
UNIT_TYPE = re.compile(r"^\s*UnitType\s*=\s*(\w+)", re.M)
ALIAS = re.compile(r"#!alias\s+(\S+)")
SPEC = re.compile(r"^(?P<uid>\S+)(?: x(?P<n>\d+))?(?: named (?P<names>.+))?$")


def definitions(root):
    """{lower-case unit id: [file, ...]} for every aircraft definition."""
    out = {}
    for pattern in DEFINITIONS:
        for f in sorted(root.glob(pattern)):
            if f.stem.lower().endswith(("_squadrons", "_variants")):
                continue
            out.setdefault(f.stem.lower(), []).append(f)
    return out


def helicopter_ids(root):
    """Every id any of whose definitions resolves to UnitType=Helicopter."""
    defs = definitions(root)
    cache = {}

    def types(uid, depth=0):
        if uid in cache:
            return cache[uid]
        found = set()
        if depth <= 4:
            for f in defs.get(uid, ()):
                text = f.read_text(encoding="utf-8-sig", errors="replace")
                m = UNIT_TYPE.search(text)
                if m:
                    found.add(m.group(1))
                    continue
                a = ALIAS.search(text)
                if a:
                    found |= types(Path(a.group(1)).stem.lower(), depth + 1)
        cache[uid] = found
        return found

    return {uid for uid in defs if "Helicopter" in types(uid)}


def findings(campaign, helicopters):
    """[(line, force, base, spec)] for each helicopter in an Air force."""
    text = campaign.read_text(encoding="utf-8")
    lines = text.splitlines()
    out = []
    for f in json.loads(text).get("forces", []):
        if f.get("type") != "Air":
            continue
        for spec in f.get("units", []):
            m = SPEC.match(spec)
            if not m or m.group("uid").lower() not in helicopters:
                continue
            start = next((i for i, l in enumerate(lines) if '"name": ' + json.dumps(f["name"]) in l), 0)
            line = next((j + 1 for j in range(start, len(lines)) if json.dumps(spec) in lines[j]), None)
            out.append((line, f["name"], f.get("base"), spec))
    return out


def campaigns(root, patterns):
    return sorted({p for pattern in patterns for p in root.glob(pattern)})


def main(argv=None):
    p = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    p.add_argument("files", nargs="*", type=Path)
    p.add_argument("--all", action="store_true", help="also the exported (third-party) campaigns")
    p.add_argument("--root", type=Path, default=ROOT)
    args = p.parse_args(argv)
    helicopters = helicopter_ids(args.root)
    files = args.files or campaigns(args.root, ALL_CAMPAIGNS if args.all else MNO_CAMPAIGNS)
    bad = 0
    for c in files:
        hits = findings(c, helicopters)
        bad += len(hits)
        try:
            shown = c.resolve().relative_to(args.root.resolve())
        except ValueError:
            shown = c
        print(f"{shown}: {'PASS' if not hits else f'{len(hits)} helicopter(s) in Air forces'}")
        for line, force, base, spec in hits:
            print(f"    line {line}: force \"{force}\" (base {base}): {spec}")
    print(f"{len(helicopters)} helicopter ids known; {len(files)} campaign(s); {bad} finding(s)")
    if bad:
        print("FAIL: Dynamic Campaign Mod writes an Air force as fixed-wing [TaskforceNAircraftM]; "
              "a helicopter there can stop the battle load (SpeedState.UpdateMachLimit).")
    return 1 if bad else 0


if __name__ == "__main__":
    sys.exit(main())
