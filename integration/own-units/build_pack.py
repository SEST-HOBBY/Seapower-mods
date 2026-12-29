#!/usr/bin/env python3
"""Build SEST Own Units: MNO's own versions of small Workshop units that stand
on the game's own models, so that MNO does not need the Workshop item.

Each unit keeps the id the missions, campaigns and saves already name. It is an
#!alias of one of the GAME'S units plus the keys below, so the layout, the model
and later changes of the game come from the game. Nothing is taken from the
Workshop files these units replace: the ids, the names of the variants and the
aircraft each base must be able to host are what other files refer to, and the
figures are MNO's own or the published ones named beside them.

  airbase_us, pla_airbase_modern, wp_airbase_modern
      3592460366, 3631042692, 3629269283 (three modern airbases)
  wp_S-500_40n6_tel, wp_S-500_77n6_tel, wp_91n6_bigbird, wp_96l6
      3496055699 (S-500)

Run from the repo root: python3 integration/own-units/build_pack.py
"""
import re
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from common import airbase  # noqa: E402

ROOT = Path(__file__).resolve().parents[2]
MODS = ROOT / "mods-source"
GAME = MODS / "_vanilla" / "original"
OUT = Path(__file__).resolve().parent / "SEST_Own_Units"

# The Workshop items whose units this pack carries on.
REPLACES = {
    "3592460366": ["airbase_us"],
    "3629269283": ["wp_airbase_modern"],
    "3631042692": ["pla_airbase_modern"],
    "3496055699": ["wp_S-500_40n6_tel", "wp_S-500_77n6_tel", "wp_91n6_bigbird", "wp_96l6"],
}

# A modern main operating base. Capacity is at least what the missions and the
# world campaign could base there before. Crews and parking follow the game's
# own ratios (integration/common/airbase.py): one crew for two aircraft, one
# parking place for each.
BASES = {
    "airbase_us": {
        "base": "is_airbase_reykjavik", "nation": "US", "capacity": 200,
        "variants": ["US", "Germany"],
        "name": "Modern US Air Base",
        "description": "A US Air Force main operating base of the 2020s with fighters, bombers, tankers and radar aircraft.",
        "airgroup": [
            ("usaf_f-22", "Squadron1,12"), ("usaf_f-15ex_SEII", "Squadron1,12"),
            ("usaf_f-16cm-bl52d", "Squadron1,12"), ("usa_a-10c", "Squadron1,8"),
            ("usaf_b-1b_dts", "Squadron1,4"), ("dts_b-52h", "Squadron1,4"), ("usaf_b-2_spirit", "Squadron1,2"),
            ("usaf_ac-130j", "Squadron1,2"), ("usaf_e-3g", "Squadron1,2"), ("usaf_u-2", "Squadron1,2"),
            ("usn_ea-18g", "Squadron1,4"), ("usaf_kc-46a_boom", "Squadron1,4"),
            ("usaf_stratotanker", "Squadron1,4"), ("usaf_kc-10a_extender", "Squadron1,2"),
            ("usn_p8", "Squadron1,4"), ("usaf_mq-9a", "Squadron1,4"), ("usa_ah-64e", "Squadron1,8"),
            ("usn_mh-60r", "Squadron1,4"),
        ],
    },
    "pla_airbase_modern": {
        "base": "wp_airbase_1", "nation": "China", "capacity": 260,
        "variants": ["China"],
        "name": "Modern Chinese Air Base",
        "description": "A large Chinese air force base of the 2020s with fighters, H-6 bombers, tankers and radar aircraft.",
        "airgroup": [
            ("plaaf_j-20a", "Squadron1,16"), ("plaaf_j-16", "Squadron1,16"), ("plaaf_j-16d", "Squadron1,6"),
            ("plan_j-35", "Squadron1,8"), ("plaaf_j-10c", "Squadron1,16"), ("plaaf_j-11b", "Squadron1,12"),
            ("plaaf_j-11bg", "Squadron1,8"), ("plaaf_jh7a", "Squadron1,12"), ("plaaf_h-6k_late", "Squadron1,8"),
            ("plaaf_h-6n", "Squadron1,4"), ("plaaf_kj-500", "Squadron1,4"), ("plaaf_kj-3000", "Squadron1,2"),
            ("plaaf_y-9lg", "Squadron1,4"), ("plaaf_yy-20a", "Squadron1,6"), ("plan_y-8fq", "Squadron1,4"),
            ("plan_y-9fq", "Squadron1,4"), ("plaaf_wz-10", "Squadron1,8"), ("plan_z-20f", "Squadron1,4"),
        ],
    },
    "wp_airbase_modern": {
        "base": "wp_airbase_1", "nation": "Russia", "capacity": 266,
        "variants": ["Russia"],
        "name": "Modern Russian Air Base",
        "description": "A large Russian aerospace forces base of the 2020s with fighters, long-range bombers, tankers and radar aircraft.",
        "airgroup": [
            ("wp_su-57", "Squadron1,8"), ("wp_su-35s", "Squadron1,12"), ("wp_su-30sm", "Squadron1,12"),
            ("wp_su-27sm", "Squadron1,8"), ("wp_mig-31bm", "Squadron1,8"), ("wp_mig-31k", "Squadron1,6"),
            ("wp_mig-29smt_918", "Squadron1,8"), ("wp_mig-35", "Squadron1,6"), ("wp_su-24m2", "Squadron1,8"),
            ("wp_su-25sm3", "Squadron1,12"), ("wp_tu-22m2", "Squadron1,8"), ("wp_tu-95ms", "Squadron1,4"),
            ("wp_tu-160", "Squadron1,4"), ("wp_a-50u", "Squadron1,2"), ("msdvd_tu-214r", "Squadron1,2"),
            ("wp_il-78", "Squadron1,4"), ("wp_il-38", "Squadron1,4"), ("wp_tu-142m", "Squadron1,4"),
            ("wp_mi-24p", "Squadron1,6"), ("wp_mi-8t", "Squadron1,6"),
        ],
    },
}

# The S-500 (55R6M) is drawn with the game's S-300 vehicles. Its launcher
# carries two large tubes in place of four. 91N6 and 96L6 are the published
# names of the battle management and the acquisition radar:
#   https://en.wikipedia.org/wiki/S-500_missile_system
#   https://en.wikipedia.org/wiki/S-400_missile_system
# The two radars have names of their own (mno_), so no other mod's section of
# the same name can change them.
SENSORS = {
    "mno_91n6e": ("91N6E, the S-400 and S-500 battle management radar: 600 km, 300 targets (published); "
                  "the rest is the game's Big Bird, its predecessor", "Big_Bird",
                  {"TargetChannels": "80", "WeaponChannels": "20", "MaxAltitude": "185000", "Gain": "50"}),
    "mno_96l6e": ("96L6E, the all-altitude acquisition radar of the S-300PMU2, S-400 and S-500: 300 km, "
                  "100 targets, a ceiling of 100 km (published); the rest is the game's Big Bird", "Big_Bird",
                  {"TargetChannels": "100", "WeaponChannels": "0", "MaxRange": "300.0",
                   "MaxAltitude": "100000"}),
}
GUIDED_BY = {"ExternalGuidingSystems": "mno_91n6e,36H6", "ExternalGuidingSystemSearchRadius": "20"}


# 77N6: a hit-to-kill round against ballistic missiles, 180 to 200 km high,
# targets at up to 7 km/s, in service since 2021 (published, see above). How far
# it flies is not published: motor and range stay those of the Euromod's 40N6
# family round it stands on, the S-400's long-range missile.
ROUNDS = {
    "wp_77n6": {
        "base": "wp_sa-21b", "owner": "3629144864", "name": "77N6,77N6",
        "keys": {
            "General": {"IOCDate": "2021", "FOCDate": "2025"},
            "WarheadData": {"FuzeProximityDistance": "5"},
            "Guidance": {"MinAttackAltitude": "3281", "MaxAttackAltitude": "656168",
                         "MaxAttackVelocity": "13607"},
        },
    },
}


def launcher(round_id):
    return {"WeaponSystem1": {
        **GUIDED_BY, "NumberOfContainers": "2",
        "Container1_Position": "-0.0125,0.0185,0.032", "Container2_Position": "0.0125,0.0185,0.032",
        "Ammunition": round_id}}


LAUNCHERS = {
    "wp_S-500_40n6_tel": {
        "base": "wp_sa-10_tel", "type": "SAM Launcher", "name": "S-500 Launcher (40N6),S-500 40N6",
        "description": "S-500 launcher with two long-range 40N6 missiles. It needs a 91N6 radar within 20 nautical miles.",
        "keys": launcher("wp_40n6")},
    "wp_S-500_77n6_tel": {
        "base": "wp_sa-10_tel", "type": "SAM Launcher", "name": "S-500 Launcher (77N6),S-500 77N6",
        "description": "S-500 launcher with two 77N6 interceptors against ballistic missiles. It needs a 91N6 radar within 20 nautical miles.",
        "keys": launcher("wp_77n6")},
    "wp_91n6_bigbird": {
        "base": "wp_sa-10_flaplid", "type": "Radar", "name": "91N6E Big Bird Radar,91N6E",
        "description": "Battle management radar of the S-400 and S-500. It sees out to 600 km and guides their missiles.",
        "keys": {"SensorSystem2": {"SystemName": "mno_91n6e"}}},
    "wp_96l6": {
        "base": "wp_sa-10_flaplid", "type": "Radar", "name": "96L6E Cheese Board Radar,96L6E",
        "description": "All-altitude search radar of the S-300PMU2, S-400 and S-500. It finds targets for a battery but does not guide missiles.",
        "keys": {"SensorSystem2": {"SystemName": "mno_96l6e"}}},
}


def fail(text):
    sys.exit(f"own-units: {text}")


def game_file(rel):
    path = GAME / rel
    if not path.exists():
        fail(f"the game has no {rel}")
    return path.read_text(encoding="utf-8-sig")


def section(text, name):
    m = re.search(rf"^\[{re.escape(name)}\][^\n]*\n(.*?)(?=^\[|\Z)", text, re.M | re.S)
    return m.group(1) if m else None


def keys_of(body):
    return re.findall(r"^([^\s=#;/\[][^=\n]*?)\s*=", body or "", re.M)


def render(sections):
    out = []
    for name, keys in sections.items():
        out.append("\n".join([f"[{name}]"] + [f"{k}={v}" for k, v in keys.items()]))
    return "\n\n".join(out) + "\n"


def write(rel, text):
    path = OUT / rel
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(text, encoding="utf-8", newline="\n")


def squadron_count(aircraft):
    """The most [SquadronN] sections any file that can win defines."""
    hits = [p for p in (ROOT / "integration").glob(f"*/SEST_*/aircraft/{aircraft}_squadrons.ini")
            if "dist" not in p.parts]
    hits += list(MODS.glob(f"*/aircraft/{aircraft}_squadrons.ini"))
    hits += list(GAME.glob(f"aircraft/{aircraft}_squadrons.ini"))
    return max((len(re.findall(r"^\s*\[Squadron\d+\]", p.read_text(encoding="utf-8-sig", errors="replace"), re.M))
                for p in hits), default=-1)


def total_of(squadrons):
    return sum(int(part.split(",")[1]) for part in squadrons.split("|"))


def base_text(uid, b):
    game = game_file(f"land_units/{b['base']}.ini")
    group = {k: "" for k in keys_of(section(game, "AirGroup"))}
    total = 0
    for aircraft, squadrons in b["airgroup"]:
        have = squadron_count(aircraft)
        for part in squadrons.split("|"):
            name, count = part.split(",")
            if have < 0:
                fail(f"{uid}: no such aircraft: {aircraft}")
            if have and int(name.replace("Squadron", "")) > have:
                fail(f"{uid}: {aircraft} has {have} squadrons, not {name}")
            total += int(count)
        # An aircraft without squadrons of its own flies as Default.
        group[aircraft] = squadrons if have else f"Default,{total_of(squadrons)}"
    if total > b["capacity"]:
        fail(f"{uid}: {total} aircraft on {b['capacity']} places")
    # The game's text with the new capacity, run through the same launch-rate
    # rule as every other large base; only what differs from the game is kept.
    body = section(game, "FlightDeck")
    deck, _ = airbase.retune("[FlightDeck]\n" + re.sub(r"^AircraftCapacity=\d+", f"AircraftCapacity={b['capacity']}",
                                                        body, flags=re.M))
    before = dict(re.findall(r"^(\w+)=([^\s/#]+)", body, re.M))
    after = dict(re.findall(r"^(\w+)=([^\s/#]+)", deck, re.M))
    changed = {k: v for k, v in after.items() if before.get(k) != v}
    # The game's own bases count three weapon categories (air torpedoes, AS-4,
    # Harpoon), and a loadout with any other category can then never be picked
    # (FlightDeck.UpdateLoadoutsAvailability). With no capacity and no category
    # written, the game works the stock out from the aircraft that are there.
    changed["FlightDeck_AmmoCapacity"] = "0"
    changed["FlightDeck_NumberOfAccountableAmmunitionCategories"] = "0"
    return (f"#!alias land_units/{b['base']}.ini\n\n"
            + render({"General": {"DisplayClassName": b["name"]}, "AirGroup": group, "FlightDeck": changed}))


def variants_text(nations):
    parts = {"General": {"NumberOfVariants": str(len(nations))}, "Default": {"Nation": nations[0]}}
    if len(set(nations)) > 1:
        parts["General"]["AllVariantsAreOfSameNation"] = "False"
    for n, nation in enumerate(nations, 1):
        parts[f"Variant{n}"] = {"Nation": nation}
    return render(parts)


def sensors_text():
    game = game_file("systems/sensors.ini")
    out = ["# SEST Own Units: the two radars of MNO's S-500 battery."]
    for name, (about, base, keys) in SENSORS.items():
        values = dict(re.findall(r"^(\w+)=([^\s/#]+)", section(game, base) or fail(f"no [{base}]"), re.M))
        values.update(keys)
        out += ["", f"# {about}.", f"[{name}]"] + [f"{k}={v}" for k, v in values.items()]
    return "\n".join(out) + "\n"


INFO = """[Language_en]
Name=SEST Own Units
Description=MNO's own versions of small units that stand on the game's own models: three modern airbases and the S-500 battery.

[Compatibility]
ApproximateVersion=0.9.3
"""


def main():
    names = ["[ -------------------- MNO's own land units ----------------]", ""]
    for uid, b in BASES.items():
        write(f"land_units/{uid}.ini", base_text(uid, b))
        write(f"land_units/{uid}_variants.ini", variants_text(b["variants"]))
        names += [f"[{uid}]", "Type=Airbase", f"DefaultDescription={b['description']}",
                  f"Default={b['name']},{b['name']}"]
        names += [f"Variant{n}={b['name']},{b['name']}" for n in range(1, len(b["variants"]) + 1)] + [""]
    for uid, u in LAUNCHERS.items():
        game_file(f"land_units/{u['base']}.ini")
        write(f"land_units/{uid}.ini", f"#!alias land_units/{u['base']}.ini\n\n"
              + render(u["keys"]))
        write(f"land_units/{uid}_variants.ini", variants_text(["Russia"]))
        names += [f"[{uid}]", f"Type={u['type']}", f"DefaultDescription={u['description']}",
                  f"Default={u['name']}", f"Variant1={u['name']}", ""]
    rounds = ["[ -------------------- MNO's own rounds ----------------]", ""]
    for uid, r in ROUNDS.items():
        if not (MODS / r["owner"] / "ammunition" / f"{r['base']}.ini").exists():
            fail(f"{uid}: {r['owner']} has no {r['base']} any more")
        write(f"ammunition/{uid}.ini", f"#!alias ammunition/{r['base']}.ini\n\n" + render(r["keys"]))
        rounds += [f"[{uid}]", f"Default={r['name']}", ""]
    write("language_en/ammunition_names.ini", "\n".join(rounds))
    write("systems/sensors.ini", sensors_text())
    write("language_en/land_units_names.ini", "\n".join(names))
    write("_info.ini", INFO)
    units = len(BASES) + len(LAUNCHERS)
    print(f"built {OUT.relative_to(ROOT)}: {units} units for {len(REPLACES)} Workshop items")


if __name__ == "__main__":
    main()
