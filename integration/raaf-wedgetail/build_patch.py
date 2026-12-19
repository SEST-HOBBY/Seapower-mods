#!/usr/bin/env python3
"""Build the SEST RAAF Wedgetail patch: MNO's E7A_Wedgetail, its operators.

MNO's missions and campaigns field the E-7A under the unit id E7A_Wedgetail,
which Pog Frog's E-7A Wedgetail item (3499239964) defined. That item is marked
[DEPRECATED] by its author, and MNO 1.2 no longer requires it (owner, 19 Dec
2026: "Swap both in 1.2"). Euromod - Modern Royal Australian Navy
(3820759806), a Required Item, ships its successor, raaf_e-7a: the upgraded
model with RAAF, RAF, ROKAF and Turkish liveries, its own MESA radar and an
AEW loadout. So:

  aircraft/E7A_Wedgetail.ini           #!alias aircraft/raaf_e-7a.ini - the
                                       missions keep their unit id and get
                                       Modern RAN's aircraft
  aircraft/E7A_Wedgetail_squadrons.ini the type's real operators (below),
                                       Squadron1 = No. 2 Squadron RAAF as
                                       before, each now in its own livery
  language_en/aircraft_names.ini       the unit's names and description

Until 1.2 the squadrons differed by nation only: the old item had no livery
textures. Modern RAN's raaf_e-7a_squadrons.ini names its liveries
(aircraft/E7A_Wedgetail/Upgrade/Liveries/<nation>.png); this builder takes the
folder and each texture from there, so a renamed livery stops the build.

Usage (repo root):  python3 integration/raaf-wedgetail/build_patch.py
"""
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
UPSTREAM = ROOT / "mods-source" / "3820759806"          # Euromod - Modern RAN
BASE = "raaf_e-7a"
OUT = Path(__file__).resolve().parent / "SEST_RAAF_Wedgetail"

# The real Wedgetail/AEW&C operators. Squadron1 is No. 2 Squadron RAAF, the
# type's launch and primary operator, so existing missions that already ask
# for Squadron1 get the correct Australian aircraft. The display name pair
# feeds language_en/aircraft_names.ini - without a [E7A_Wedgetail] SquadronN
# name key the picker shows "MISSING: E7A_Wedgetail name or squadron
# reference" for every squadron (seen in game). Names stay comma-free:
# the comma separates the long and short forms. The livery is the texture
# Modern RAN's own squadron for that air force wears.
SQUADRONS = [
    ("No. 2 Squadron RAAF - Williamtown", "Australia", "RAAF.png", 2012,
     "E-7A Wedgetail (2 SQN RAAF)", "E-7A"),
    ("No. 42 Wing RAAF - Williamtown", "Australia", "RAAF.png", 2012,
     "E-7A Wedgetail (42 WG RAAF)", "E-7A"),
    ("No. 8 Squadron RAF - Lossiemouth", "UK", "RAF.png", 2027,
     "Wedgetail AEW.1 (8 SQN RAF)", "Wedgetail"),
    ("Turkish Air Force 131 Filo - Konya", "Turkey", "TAF.png", 2014,
     "E-7T Wedgetail (131 Filo)", "E-7T"),
    ("ROKAF 51st Air Control Group - Gimhae", "South_Korea", "ROKAF.png", 2012,
     "E-7 Wedgetail (ROKAF 51 ACG)", "E-7"),
]

SQUADRONS_INI = """\
# SEST RAAF Wedgetail - squadrons for E7A_Wedgetail, which is Euromod - Modern
# RAN's raaf_e-7a (#!alias). The type's real operators, each in the livery
# Modern RAN's squadron for that air force wears.
[General]
SerialnumberReferences=
EmblemReference=Emblem
NationFlagReference=Flag1
AllVariantsAreOfSameNation=False
NumberOfSquadrons={count}

[Default]
ResourcesLiveryFolder={folder}
LiveryTexture={default_livery}
Nation=Australia
ServiceDate=2012

{blocks}"""

DESCRIPTION = (
    "Airborne early warning and control aircraft on the Boeing 737-700 airframe, "
    "built for the Royal Australian Air Force under Project Wedgetail; also flown by "
    "the Republic of Korea and Turkish air forces and chosen by the Royal Air Force. "
    "Its fixed MESA radar, the dorsal fin array with its 'top hat', watches air and "
    "sea all round without a rotating dome, and its crew directs fighters and strike "
    "aircraft from far behind the front.")


def ini_value(text, section, key):
    m = re.search(rf"^\[{re.escape(section)}\][^\n]*\n(.*?)(?=^\[|\Z)", text, re.M | re.S)
    if not m:
        return None
    v = re.search(rf"^{re.escape(key)}=([^\n]*)", m.group(1), re.M)
    return v.group(1).split("//", 1)[0].strip() if v else None


def main():
    unit = UPSTREAM / "aircraft" / f"{BASE}.ini"
    sq_src = UPSTREAM / "aircraft" / f"{BASE}_squadrons.ini"
    for f in (unit, sq_src):
        if not f.exists():
            sys.exit(f"{f.relative_to(ROOT)} missing - Modern RAN no longer ships {BASE}; re-decide the alias")
    unit_text = unit.read_text(encoding="utf-8-sig", errors="replace")
    if unit_text.lstrip().startswith("#!"):
        sys.exit(f"{BASE}.ini is now itself an alias or extend - re-check before aliasing to it")
    if not re.search(r"^AvailableLoadouts=AEW\b", unit_text, re.M):
        sys.exit(f"{BASE}: AvailableLoadouts is no longer AEW - re-check the missions' default loadout")

    upstream_sq = sq_src.read_text(encoding="utf-8-sig", errors="replace")
    folder = ini_value(upstream_sq, "Default", "ResourcesLiveryFolder")
    liveries = set(re.findall(r"^LiveryTexture=([^\s/]+)", upstream_sq, re.M))
    if not folder or not folder.endswith("/Liveries/"):
        sys.exit(f"{sq_src.name}: [Default] ResourcesLiveryFolder={folder!r} - re-check the liveries")
    if not folder:
        sys.exit(f"{sq_src.name}: no ResourcesLiveryFolder in [Default] - re-check the liveries")
    missing = sorted({lv for _, _, lv, _, _, _ in SQUADRONS} - liveries)
    if missing:
        sys.exit(f"{sq_src.name} no longer names the livery textures {missing} - re-check SQUADRONS")

    # Every nation must be one the game knows, or the aircraft sorts oddly.
    known = set(re.findall(r"^([A-Za-z][\w \-']*)=",
                           (ROOT / "mods-source" / "_vanilla" / "original" /
                            "language_en" / "nations.ini").read_text(
                               encoding="utf-8", errors="replace"), re.M))
    used = {n for _, n, _, _, _, _ in SQUADRONS}
    unknown = sorted(u for u in used if u not in known)
    if unknown:
        sys.exit(f"nations not recognised by the game: {unknown}")

    blocks = "".join(
        f"[Squadron{i}]  {label}\n"
        f"ResourcesLiveryFolder={folder}\nLiveryTexture={livery}\n"
        f"Nation={nation}\nServiceDate={year}\n\n"
        for i, (label, nation, livery, year, _, _) in enumerate(SQUADRONS, start=1))
    body = SQUADRONS_INI.format(count=len(SQUADRONS), folder=folder,
                                default_livery=SQUADRONS[0][2], blocks=blocks).rstrip("\n") + "\n"

    (OUT / "aircraft").mkdir(parents=True, exist_ok=True)
    (OUT / "aircraft" / "E7A_Wedgetail.ini").write_text(f"#!alias aircraft/{BASE}.ini\n", encoding="utf-8")
    (OUT / "aircraft" / "E7A_Wedgetail_squadrons.ini").write_text(body, encoding="utf-8")

    names = ("# SEST RAAF Wedgetail - E7A_Wedgetail's display names (the unit is Modern RAN's\n"
             f"# {BASE} under MNO's id, so it takes no names from that mod's [{BASE}]).\n"
             "[E7A_Wedgetail]\n"
             "Type=AEW&C\n"
             "Default=E-7A Wedgetail,E-7A Wedgetail\n"
             f"DefaultDescription={DESCRIPTION}\n" + "".join(
                 f"Squadron{i}={display},{short}\n"
                 for i, (_, _, _, _, display, short) in enumerate(SQUADRONS, start=1)))
    (OUT / "language_en").mkdir(parents=True, exist_ok=True)
    (OUT / "language_en" / "aircraft_names.ini").write_text(names, encoding="utf-8")
    (OUT / "_info.ini").write_text(
        "[Language_en]\n"
        "Name=SEST RAAF Wedgetail\n"
        "Description=MNO's E-7A Wedgetail (unit id E7A_Wedgetail, which MNO's missions use) is "
        "Euromod - Modern Royal Australian Navy's raaf_e-7a, with the type's real operating "
        "squadrons in their own liveries: No. 2 Squadron and No. 42 Wing RAAF, No. 8 Squadron RAF, "
        "Turkish 131 Filo and the ROKAF 51st Air Control Group. Requires Euromod - Modern Royal "
        "Australian Navy.\n\n"
        "[Compatibility]\nApproximateVersion=0.9.3\n", encoding="utf-8")

    print(f"built {OUT.relative_to(ROOT)}: E7A_Wedgetail = {BASE} (3820759806), {len(SQUADRONS)} squadrons "
          f"({', '.join(sorted(used))}) in Modern RAN's liveries, nations validated")


if __name__ == "__main__":
    main()
