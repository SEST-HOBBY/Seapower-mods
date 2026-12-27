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

The A400M missile carrier is a what-if. Airbus showed the concept in April 2026
(up to 12 Taurus-class missiles on pallets off the ramp) and the Luftwaffe was
reported in May 2026 as studying it: no contract, no date. It drops the launch
boxes of the FAMM and MACE Loadouts mod (3849836588) with that mod's datalink
and its MC-130J fit, moved to this hold. The export has no meshes, so the
places are worked out from the ramp hinge (z -0.1227, y -0.0226, taken as the
cargo floor): each box stands as far ahead of it as on the MC-130J. The other
nations' missile carriers are in pallet_carriers.py.

    python3 integration/world-sandbox/own_aircraft.py             # write the files
    python3 integration/world-sandbox/own_aircraft.py --patches   # MNO's patches under our ids
"""
import re
import sys
from pathlib import Path

import pallet_carriers
from own_aircraft_europe import EUROPE, F35A_JASSM, LOADOUTS_EUROPE, TORNADO_TAURUS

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
        # The base unit's fits, and the JASSM-ER Germany ordered for this aircraft.
        "keys": {"WeaponSystems": {"AvailableLoadouts": "AirToAirStealth,AirToAir,StrikeStealth,Strike,"
                                                        "StrikeLongRangeStealth,StrikeLongRange,AntiShip,AntiShipHeavy,"
                                                        "Intercept260Stealth,Intercept260,Intercept260Beast,Malice424,"
                                                        "MNO_EU_F35A_JASSM"},
                 **F35A_JASSM},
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
                                                        "StrikePrecision,StrikePrecisionHeavy,"
                                                        "MNO_EU_TornadoTaurus"},
                 **TORNADO_TAURUS},
    },
    "ger_tornado_ecr": {
        "base": "am_tornado_ecr", "nation": "Germany", "since": 1996,
        "type": "Attack", "name": "Tornado ECR (Germany),Tornado",
        "description": "The Luftwaffe's radar hunter: a Tornado that finds air defence radars and attacks them with HARM. "
                       "Taktisches Luftwaffengeschwader 51 'Immelmann' at Schleswig flies it until the Eurofighter EK "
                       "replaces it around 2030.",
        "squadron": "Tornado ECR TaktLwG 51 'Immelmann',Tornado", "callsign": "Immelmann",
    },
    "ger_a400m_rd": {
        "base": "ger_a400m_airdroop-para", "nation": "Germany", "since": 2028,
        "type": "Attack", "name": "A400M Missile Carrier (Germany),A400M",
        "description": "A what-if for 2028: an A400M that drops pallets of cruise missiles from its cargo ramp. Airbus "
                       "showed the idea in April 2026 with up to 12 Taurus-class missiles and the Luftwaffe has studied "
                       "it, but none had been ordered. Release from 5,000 ft or higher.",
        "squadron": "A400M LTG 62,A400M", "callsign": "Wunstorf",
        # The Bundeswehr's technical centre at Manching, which flies the A400M's trials.
        "squadrons": [{"name": "A400M WTD 61 (trials),A400M", "callsign": "Manching",
                       "markings": {"ResourcesSerialnumberFolder": "assets/numbers/",
                                    "SerialnumberTextures": "54-01.png"}}],
        "markings": {
            "General": {"SerialnumberReferences": "Numbers", "EmblemReference": "Emblem"},
            "Squadron1": {"ResourcesSerialnumberFolder": "assets/numbers/",
                          "SerialnumberTextures": "54-01.png,54-02.png,54-03.png,54-04.png",
                          "ResourcesEmblemFolder": "assets/emblem/", "EmblemTexture": "A400M_All.png"}},
        "keys": {
            "AI": {"Role": "Attack"},
            "SensorSystems": {"NumberOfSensorSystems": "3"},
            # The A400M's AN/APN-241E; the game's APN-239 stands in, as on the FAMM mod's MC-130J.
            "SensorSystem2": {"Type": "Radar", "SystemName": "AN/APN-239", "Mount": "Dummy", "ModuleType": "Sensor"},
            "SensorSystem3": {"Type": "Radar", "SystemName": "RapidDragon_BMS", "Mount": "Dummy",
                              "ModuleType": "Sensor"},
            "WeaponSystems": {"AvailableLoadouts": "StrikeTaurusPalletHeavy,StrikeTaurusPallet,"
                                                   "StrikeRapidDragon158BHeavy,StrikeRapidDragon158B,"
                                                   "StrikeRapidDragonBoxHeavy,StrikeRapidDragonBox,Empty"},
            "WeaponSystem1": {
                "AssociatedSensors": "SensorSystem3,SensorSystem2", "ExternalGuidingSystems": "RapidDragon_BMS",
                "SystemName": "MC130_RD_Bay", "HideWeaponsInsideSystem": "True",
                "FiringArcs": "-180,180",
                "RD158Positions": "-0.0024,-0.0121,-0.0805",
                "RD158HPositions": "-0.0024,-0.0121,-0.0805|-0.0024,-0.0121,-0.002",
                "RDBOX12Positions": "-0.0024,-0.0095,-0.0937",
                "RDBOX24Positions": "-0.0024,-0.0095,-0.0937|-0.0024,-0.0095,-0.0397"},
            "WeaponSystem1StrikeTaurusPalletHeavy": {"Station1": "mno_rd_box_taurus6|RD158H"},
            "WeaponSystem1StrikeTaurusPallet": {"Station1": "mno_rd_box_taurus6|RD158"},
            # Germany ordered the JASSM-ER for its F-35As.
            "WeaponSystem1StrikeRapidDragon158BHeavy": {"Station1": "usaf_rd_box158b6|RD158H"},
            "WeaponSystem1StrikeRapidDragon158B": {"Station1": "usaf_rd_box158b6|RD158"},
            "WeaponSystem1StrikeRapidDragonBoxHeavy": {"Station1": "usaf_rd_box12|RDBOX24"},
            "WeaponSystem1StrikeRapidDragonBox": {"Station1": "usaf_rd_box12|RDBOX12"},
        },
    },
} | EUROPE

# Rounds of ours, each an alias of an author's with the keys that differ.
OWN_ROUNDS = {
    # The FAMM mod's six-round JASSM-ER box, releasing the Eurofighter mod's
    # Taurus instead. In the box the missiles still look like JASSM-ERs.
    "mno_rd_box_taurus6": {
        "base": "usaf_rd_box158b6", "round": "eu_kepd_350",
        "name": "KEPD 350 Box,Taurus,Land Attack,Palletised launch box with six Taurus KEPD 350 cruise missiles in two "
                "tiers of three. It leaves the cargo ramp, sinks under a large parachute and releases its missiles one "
                "after another. Needs the Euromod Anchorchain Expansion Pack.",
        "keys": {
            # 6 x 1,230 kg (the round's own figure) + 612 kg of box and chutes, as the author's box.
            "General": {"Mass": "7992", "AmmoPoints": "38000", "LandAttackCapability": "Installation",
                        "WeaponCosts": "10550000", "CurrentYearCost": "10550000", "IOCDate": "2028",
                        "FOCDate": "2028"},
            "Guidance": {"MinLaunchRange": "22", "MaxLaunchRange": "270"},
            "Models": {"Submunition1Ammunition": "eu_kepd_350", "Submunition2Ammunition": "eu_kepd_350"},
        },
    },
}
OWN_LOADOUTS = {"StrikeTaurusPallet": "Taurus KEPD 350 Pallet (6)",
                "StrikeTaurusPalletHeavy": "Taurus KEPD 350 Pallet Heavy (12)"} | LOADOUTS_EUROPE

OWN.update(pallet_carriers.carriers(OWN["ger_a400m_rd"]))
OWN_ROUNDS.update(pallet_carriers.ROUNDS)
OWN_LOADOUTS.update(pallet_carriers.LOADOUTS)


def unit_text(a, folder="aircraft"):
    """The alias file: the base unit, and the keys that differ from it."""
    text = f"#!alias {folder}/{a['base']}.ini\n"
    for section, keys in a.get("keys", {}).items():
        text += f"\n[{section}]\n" + "".join(f"{key}={value}\n" for key, value in keys.items())
    return text


def lines(keys):
    return "".join(f"{key}={value}\n" for key, value in keys.items())


def squadron_names(squadrons, first=1):
    """The names and callsigns of an aircraft's squadrons, for aircraft_names.ini."""
    return "".join(f"Squadron{n}={q['name']}\n" for n, q in enumerate(squadrons, first)) + "Callsigns=" + "|".join(
        f"Squadron{n},{q['callsign']}" for n, q in enumerate(squadrons, first)) + "\n"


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
        general, squadron = (lines(a.get("markings", {}).get(s, {})) for s in ("General", "Squadron1"))
        more = a.get("squadrons", [])
        (out / f"{ours}_squadrons.ini").write_text(
            f"# MNO: {a['base']} under {a['nation']}'s flag (integration/world-sandbox/own_aircraft.py)\n"
            f"# The aircraft itself is loaded from its author's own mod.\n"
            f"[General]\n{general}NationFlagReference=Flag1\nNumberOfSquadrons={1 + len(more)}\n\n"
            f"[Default]\n{body}\n[Squadron1]\n{squadron}{body}"
            + "".join(f"\n[Squadron{n}]\n{lines(q.get('markings', {}))}{body}" for n, q in enumerate(more, 2)),
            encoding="utf-8")
        text = re.sub(rf"(?ms)^\[{re.escape(ours)}\]\n.*?(?=^\[|\Z)", "", text).rstrip("\n")
        text += ("\n\n" if text else "") + (
            f"[{ours}]\nType={a['type']}\nDefault={a['name']}\nDefaultDescription={a['description']}\n"
            + squadron_names([{"name": a["squadron"], "callsign": a["callsign"]}, *more]))
    text = write_extended(pack, text)
    names.parent.mkdir(parents=True, exist_ok=True)
    names.write_text(text, encoding="utf-8")
    write_rounds(pack)


def author_s(path, pattern):
    """What an author's file says, from the one mod that ships it."""
    found = [*(ROOT / "mods-source").glob(f"*/{path}")]
    if not found:
        raise SystemExit(f"own_aircraft.py: no mod has {path} any more")
    match = re.search(pattern, found[0].read_text(encoding="utf-8-sig", errors="replace"), re.M)
    if not match:
        raise SystemExit(f"own_aircraft.py: {path} no longer has {pattern}")
    return match[1].strip()


def write_extended(pack, text):
    """pallet_carriers.EXTENDED: more loadouts and squadrons for authors' own
    carriers, added after the ones the author has today. Returns aircraft_names.ini
    with the squadrons' names."""
    out = pack / "aircraft_overwrite"
    out.mkdir(parents=True, exist_ok=True)
    by = "(integration/world-sandbox/pallet_carriers.py)"
    for uid, a in pallet_carriers.EXTENDED.items():
        fits = author_s(f"aircraft/{uid}.ini", r"^AvailableLoadouts=([^\n#/]*)")
        keys = {"WeaponSystems": {"AvailableLoadouts": ",".join([fits, *a["loadouts"]])}, **a["keys"]}
        (out / f"{uid}_pallets_SEST.ini").write_text(
            f"#!extend aircraft/{uid}.ini\n# MNO: mixed pallets {by}\n"
            + "".join(f"\n[{section}]\n{lines(values)}" for section, values in keys.items()), encoding="utf-8")
        squadrons = f"aircraft/{uid}_squadrons.ini"
        have = int(author_s(squadrons, r"^NumberOfSquadrons=(\d+)"))
        nation, since = (author_s(squadrons, rf"^{key}=(\w+)") for key in ("Nation", "ServiceDate"))
        (out / f"{uid}_squadrons_SEST.ini").write_text(
            f"#!extend {squadrons}\n# MNO: more squadrons {by}\n\n[General]\n"
            f"NumberOfSquadrons={have + len(a['squadrons'])}\n"
            + "".join(f"\n[Squadron{n}]\nServiceDate={since}\nNation={nation}\n"
                      for n, _ in enumerate(a["squadrons"], have + 1)), encoding="utf-8")
        text = re.sub(rf"(?ms)^\[{re.escape(uid)}\]\n.*?(?=^\[|\Z)", "", text).rstrip("\n")
        text += f"\n\n[{uid}]\n{squadron_names(a['squadrons'], have + 1)}"
    return text


def write_rounds(pack):
    """The alias files of OWN_ROUNDS, and the names of those rounds and of our loadouts."""
    out = pack / "ammunition"
    out.mkdir(parents=True, exist_ok=True)
    for ours, a in OWN_ROUNDS.items():
        for needed in (a["base"], a["round"]):
            if not [*(ROOT / "mods-source").glob(f"*/ammunition/{needed}.ini")]:
                raise SystemExit(f"own_aircraft.py: no mod has ammunition/{needed}.ini any more")
        (out / f"{ours}.ini").write_text(unit_text(a, "ammunition"), encoding="utf-8")
    language = pack / "language_en"
    (language / "ammunition_names.ini").write_text(
        "[AmmunitionNames]\n" + "".join(f"{ours}={a['name']}\n" for ours, a in OWN_ROUNDS.items()), encoding="utf-8")
    (language / "loadout_names.ini").write_text(
        "[LoadoutNames]\n" + "".join(f"{key}={name}\n" for key, name in OWN_LOADOUTS.items()), encoding="utf-8")


def base_patches(base):
    """MNO's own #!extend patches to an aircraft, from every pack but the dist."""
    return sorted(p for p in (ROOT / "integration").glob(f"*/SEST_*/aircraft_overwrite/{base}_SEST_*.ini")
                  if p.parts[-4] != "dist")


def without_our_keys(text, keys):
    """A patch's text without the lines that give one of our own keys another value.
    The game reads a patch before the unit file and keeps the first value it finds,
    so a copied line would otherwise win over ours."""
    ours = {(section.lower(), key.lower()): str(value).strip()
            for section, pairs in keys.items() for key, value in pairs.items()}
    section, kept = "", []
    for line in text.split("\n"):
        stripped = line.strip()
        if stripped.startswith("[") and "]" in stripped:
            section = stripped[1:stripped.index("]")].strip().lower()
        elif "=" in stripped and not stripped.startswith(("#", ";", "//")):
            key, value = (part.strip() for part in stripped.split("=", 1))
            if ours.get((section, key.lower()), value) != value:
                continue
        kept.append(line)
    return "\n".join(kept)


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
            rest = without_our_keys(rest, a.get("keys", {}))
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
