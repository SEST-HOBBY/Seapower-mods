"""Aircraft a GCO nation flies that no mod carries under that nation.

Dynamic Campaign Mod (DCM) sells a nation the aircraft its catalogue lists for
it, and an air base start may take only those. Its lane cover order counts only
fixed-wing aircraft with the MPA or ASW role (Lanes.PatrolAircraft, 1.0.7), and
a start whose squadrons have none gets no first order at all. Germany's list
held Eurofighters, helicopters and transports, so a start at Nordholz, the
German Navy's patrol base, could not have done its first task.

Each entry gives an aircraft of the collection a second id of ours under the
nation that flies it: one #!alias line, so the author's own unit is what the
game loads, plus our squadrons and name. Nothing of the author's is copied. The
catalogue then finds it like any other unit.

The game reads an alias target as shipped, without the #!extend patches that
name it (integration/unit-rules/README.md). MNO's own patches to the base unit
(refuelling, loadouts, corrected figures) are therefore written again under our
id by --patches, which tools/build_all.py runs once every pack is built.

Germany: eight P-8A on order for Marinefliegergeschwader 3 "Graf Zeppelin" at
Nordholz, the first delivered in the autumn of 2025, three there by June 2026,
the last due by 2029 (Janes, FlightGlobal). The model has no German paint: it
wears the author's US Navy grey (USN.png).

The Luftwaffe of October 2028: the first F-35As reach Buechel in 2027 and the
Tornado leaves in 2030 (Janes, Bundeswehr), so both are in service. The F-35A
wears the model's own plain grey, without a roundel; the Tornado is the Italian
Navy mod's and keeps its paint. Their bases (Buechel, Schleswig-Jagel) are not
among GCO's, so they are for purchase and for Career starts only.

    python3 integration/world-sandbox/own_aircraft.py             # write the files
    python3 integration/world-sandbox/own_aircraft.py --patches   # MNO's patches under our ids
"""
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
PACK = ROOT / "integration" / "world-sandbox" / "SEST_World_Campaign"

OWN = {
    "ger_p-8a": {
        "base": "usn_p8", "nation": "Germany", "since": 2025,
        "type": "ASW Aircraft,Maritime Patrol", "name": "P-8A Poseidon (Germany),P-8A",
        "description": "The German Navy's P-8A Poseidon replaces the P-3C Orion. Eight are on order for "
                       "Marinefliegergeschwader 3 'Graf Zeppelin' at Nordholz, near Cuxhaven, which hunts submarines "
                       "and watches shipping in the North Sea, the Baltic and the North Atlantic.",
        "squadron": "P-8A MFG 3 'Graf Zeppelin',P-8A", "callsign": "Zeppelin",
        "livery": ("aircraft/P8_Poseidon/Upgrade/Liveries/", "USN.png"),
        # The author's 65 t of fuel on the published empty weight is 49% over the
        # maximum take-off weight, and in Northern Watch the US one stalled into the
        # sea in a 4 g turn (27 Dec 2026). The figures are SEST Stat Fixes' for the
        # other P-8As (PR 113), kept here so that this one never flies without them.
        "keys": {"Performance": {"MaxFuel": "34096", "MaxG": "2.5"}},
    },
    "ger_f-35a": {
        "base": "raaf_f-35a", "nation": "Germany", "since": 2027,
        "type": "Fighter", "name": "F-35A Lightning II (Germany),F-35A",
        "description": "Germany ordered 35 F-35As to replace the Tornado. They go to Taktisches Luftwaffengeschwader 33 "
                       "at Buechel, where the first are due in 2027.",
        "squadron": "F-35A TaktLwG 33,F-35A", "callsign": "Eifel",
        "livery": ("assets/models/vehicle/aircraft/f-35/textures/", "f-35a_tex.png"),
    },
    "ger_tornado_ids": {
        "base": "am_tornado_ids_95", "nation": "Germany", "since": 1995,
        "type": "Attack", "name": "Tornado IDS (Germany),Tornado",
        "description": "The Luftwaffe's low-level strike aircraft since the 1980s. Taktisches Luftwaffengeschwader 33 "
                       "at Buechel flies it until the F-35A takes over; the type leaves German service in 2030.",
        "squadron": "Tornado IDS TaktLwG 33,Tornado", "callsign": "Panther",
        # Without the author's AntiArmor and AntiRunway fits: both are the MW-1
        # submunition dispenser, and Germany had destroyed its cluster
        # munitions by 25 November 2015 (its declaration to the Convention).
        "keys": {"WeaponSystems": {"AvailableLoadouts": "Ferry,AntiShip,AntiShipHeavy,Strike,StrikeHeavy,StrikeLowAlt,"
                                                        "StrikePrecision,StrikePrecisionHeavy"}},
    },
    "ger_tornado_ecr": {
        "base": "am_tornado_ecr", "nation": "Germany", "since": 1996,
        "type": "Attack", "name": "Tornado ECR (Germany),Tornado",
        "description": "The Luftwaffe's radar hunter: a Tornado that finds air defence radars and attacks them with HARM. "
                       "Taktisches Luftwaffengeschwader 51 'Immelmann' at Schleswig flies it until the Eurofighter EK "
                       "replaces it around 2030.",
        "squadron": "Tornado ECR TaktLwG 51 'Immelmann',Tornado", "callsign": "Immelmann",
    },
}


def unit_text(a):
    """The alias file: the base unit, and the keys that differ from it."""
    text = f"#!alias aircraft/{a['base']}.ini\n"
    for section, keys in a.get("keys", {}).items():
        text += f"\n[{section}]\n" + "".join(f"{key}={value}\n" for key, value in keys.items())
    return text


def write(pack=PACK):
    """The alias and squadrons files, and the names added to the pack's
    aircraft_names.ini. Stops when an author's unit is gone."""
    out = pack / "aircraft"
    out.mkdir(parents=True, exist_ok=True)
    names = pack / "language_en" / "aircraft_names.ini"
    text = names.read_text(encoding="utf-8") if names.exists() else ""
    for ours, a in OWN.items():
        if not [*(ROOT / "mods-source").glob(f"*/aircraft/{a['base']}.ini")]:
            raise SystemExit(f"own_aircraft.py: no mod has aircraft/{a['base']}.ini any more")
        (out / f"{ours}.ini").write_text(unit_text(a), encoding="utf-8")
        paint = "ResourcesLiveryFolder={}\nLiveryTexture={}\n".format(*a["livery"]) if "livery" in a else ""
        body = f"ServiceDate={a['since']}\n{paint}Nation={a['nation']}\n"
        (out / f"{ours}_squadrons.ini").write_text(
            f"# MNO: {a['base']} under {a['nation']}'s flag (integration/world-sandbox/own_aircraft.py)\n"
            f"# The aircraft itself is loaded from its author's own mod.\n"
            f"[General]\nNationFlagReference=Flag1\nNumberOfSquadrons=1\n\n"
            f"[Default]\n{body}\n[Squadron1]\n{body}", encoding="utf-8")
        text = re.sub(rf"(?ms)^\[{re.escape(ours)}\]\n.*?(?=^\[|\Z)", "", text).rstrip("\n")
        text += ("\n\n" if text else "") + (
            f"[{ours}]\nType={a['type']}\nDefault={a['name']}\nDefaultDescription={a['description']}\n"
            f"Squadron1={a['squadron']}\nCallsigns=Squadron1,{a['callsign']}\n")
    names.parent.mkdir(parents=True, exist_ok=True)
    names.write_text(text, encoding="utf-8")


def base_patches(base):
    """MNO's own #!extend patches to an aircraft, from every pack but the dist."""
    return sorted(p for p in (ROOT / "integration").glob(f"*/SEST_*/aircraft_overwrite/{base}_SEST_*.ini")
                  if p.parts[-4] != "dist")


def write_patches(pack=PACK):
    """The base units' patches again, each under our id. Returns the files."""
    out = pack / "aircraft_overwrite"
    out.mkdir(parents=True, exist_ok=True)
    for ours in OWN:
        for old in out.glob(f"{ours}_SEST_*.ini"):
            old.unlink()
    written = []
    for ours, a in OWN.items():
        for path in base_patches(a["base"]):
            line, rest = path.read_text(encoding="utf-8").split("\n", 1)
            if line != f"#!extend aircraft/{a['base']}.ini":
                raise SystemExit(f"own_aircraft.py: {path.name} does not start with the line expected: {line}")
            target = out / path.name.replace(a["base"], ours, 1)
            target.write_text(f"#!extend aircraft/{ours}.ini\n# {path.name} again for {ours}, an alias of {a['base']} "
                              f"(integration/world-sandbox/own_aircraft.py --patches).\n{rest}", encoding="utf-8")
            written.append(target)
    return written


if __name__ == "__main__":
    if "--patches" in sys.argv[1:]:
        print(f"own aircraft: {len(write_patches())} patch(es) of the base units written under {len(OWN)} own ids")
    else:
        write()
