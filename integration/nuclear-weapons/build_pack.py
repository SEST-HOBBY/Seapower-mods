#!/usr/bin/env python3
"""SEST Nuclear Weapons: every nuclear warhead in the set explodes as one, by its yield.

The nuclear weapons of the load order come from a dozen authors and do not
agree: the Bulava, JL-2, JL-3 and RS-26 end in an ordinary missile explosion,
the RK-55 has the blast of a 200 kg warhead, the M51 a Power of 2,000,000 and
the Iskander's 10 to 50 kt a blast twice as wide as a Trident's 475.

weapons.tsv holds one row per weapon: yield of one warhead, warheads per
missile, where the figure comes from, and which of these the pack sets
(column "set"):
  all     Power, ImpactSize and the explosion
  fast    as "all", and the explosions Anchorchain's code shows instead when the
          round arrives fast (HighSpeedHit*), for a round whose author sets them
  size    Power and ImpactSize; the author's explosion stays
  none    nothing: the author's values already follow the yield (Euromod's),
          or the missile is a carrier whose warheads are rounds of their own

The rule is the one Euromod's nuclear rounds in Anchorchain Expansion Pack
(3784474738) already follow within about a tenth, so theirs and these agree:
  ImpactSize  710 x yield^(1/3) metres, the radius of about 5 psi
  Power       48 x yield^(1/3), at least 100; the Runtime (NuclearBlast.cs)
              lets it fall with distance, which the game does not do for hulls
The explosions are the Anchorchain Expansion Pack's own (a Required Item),
named by path and scaled to the yield; nothing of theirs is copied.

Without that pack the paths lead nowhere. The game reads the key's "Class" only
when the path gives no effect (SeaPower.EffectsManager.spawnEffect, both game
versions), so each explosion also names one of the game's own classes: a large
conventional burst instead of nothing. With the pack installed it is never used.

A missile with several warheads that its author made one round (Bulava,
Sineva, R-39, M51) stays one explosion, of one warhead. The yields
and warhead counts also go to the Runtime as NuclearWeaponsData.g.cs, which
Global Command Operations uses for its nuclear rules.

Usage (repo root):  python3 integration/nuclear-weapons/build_pack.py
"""
import csv
import shutil
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = HERE / "SEST_Nuclear_Weapons"
WEAPONS = HERE / "weapons.tsv"
REVIEW = HERE / "REVIEW.md"
DATA = ROOT / "integration" / "beta-feature-parity" / "runtime" / "NuclearWeaponsData.g.cs"
sys.path.insert(0, str(ROOT / "integration"))
from common.effective_ini import effective, header_directives  # noqa: E402

SUFFIX = "_SEST_nuclear"
EFFECTS = (10, 100, 200, 350, 500)      # kt, the Anchorchain Expansion Pack's
EMITTERS = "effects/explosions/emitters"
LAND = ("HitDefaultExplosion", "HitGroundExplosion", "HitAirExplosion")
SEA = ("HitShipExplosion", "HitWaterSplash")
FAST = {"HighSpeedHitDefaultExplosion": LAND, "HighSpeedHitGroundExplosion": LAND, "HighSpeedHitShipExplosion": SEA}
# The game's own classes (effects/effects.ini), shown only while the pack is missing.
STAND_IN = {"HitDefaultExplosion": "VeryLargeGroundHitExplosions", "HitGroundExplosion": "VeryLargeGroundHitExplosions",
            "HitAirExplosion": "LargeMissileExplosions", "HitShipExplosion": "LargeShipHitExplosion",
            "HitWaterSplash": "LargeWaterSplashes"}
SETS = ("all", "fast", "size", "none")
INFO_INI = """[Language_en]
Name=SEST Nuclear Weapons
Description=Nuclear warheads that explode as nuclear warheads, with a blast radius and force from the yield of the real weapon, the same rule for every nation. One extend per weapon; no author file is copied. The explosions are those of Euromod - Anchorchain Expansion Pack.

[Compatibility]
ApproximateVersion=0.9.3
"""


def read_weapons():
    with WEAPONS.open(encoding="utf-8", newline="") as fh:
        rows = list(csv.DictReader(fh, delimiter="\t"))
    for r in rows:
        if r["set"] not in SETS:
            raise SystemExit(f"{r['id']}: set={r['set']!r}")
        r["kt"], r["warheads"] = float(r["yield_kt"]), int(r["warheads"])
    return rows


def radius(kt):
    return int(round(710 * kt ** (1 / 3) / 50) * 50)


def power(kt):
    return max(100, int(round(48 * kt ** (1 / 3) / 5) * 5))


def explosion(kt):
    """(land effect, sea effect, scale) for a yield: the nearest effect, scaled by the cube root."""
    near = min(EFFECTS, key=lambda e: abs((e / kt) ** (1 / 3) - 1))
    scale = f"{(kt / near) ** (1 / 3):.2f}".rstrip("0").rstrip(".")
    return (f"{EMITTERS}/ac_terra{near}/terra{near}.ini", f"{EMITTERS}/ac_pelagos{near}/pelagos{near}.ini", scale)


def values(row):
    """[(section, key, value)] the pack sets for a weapon."""
    if row["set"] == "none":
        return []
    out = [("WarheadData", "Power", str(power(row["kt"]))), ("WarheadData", "ImpactSize", str(radius(row["kt"])))]
    if row["set"] in ("all", "fast"):
        land, sea, scale = explosion(row["kt"])
        for key in LAND + SEA:
            out += [("Particles", key, land if key in LAND else sea), ("Particles", key + "Position", "0,0,0"),
                    ("Particles", key + "Rotation", "0,360,0"), ("Particles", key + "Scale", f"{scale},{scale},{scale}"),
                    ("Particles", key + "Class", STAND_IN[key])]
        if row["set"] == "fast":
            out += [("Particles", key, land if kind is LAND else sea) for key, kind in FAST.items()]
        # the author's second mushroom cloud on top of the one above
        out.append(("Particles", "ExplosionOverwaterSplash", "None"))
    return out


def other_sest_stub(path):
    """The SEST pack whose #!extend set a value, or None."""
    if not path:
        return None
    p = Path(path).resolve()
    try:
        rel = p.relative_to(ROOT / "integration")
    except ValueError:
        return None
    return rel.parts[0] if rel.parts[0] != HERE.name and any(k == "extend" for k, _ in header_directives(p)) else None


def plan():
    """[(row, [(section, key, value, old)])]; stops on a weapon no layer ships or a key another SEST stub sets."""
    out = []
    for row in read_weapons():
        e = effective(f"ammunition/{row['id']}.ini", exclude=(OUT,))
        if e is None:
            raise SystemExit(f"{row['id']}: no layer ships this weapon any more; take it out of weapons.tsv")
        sets = []
        for sec, key, value in values(row):
            pack = other_sest_stub(e.set_by(sec, key))
            if pack:
                raise SystemExit(f"{row['id']} {key}: already set by SEST {pack}; two SEST stubs must not set one key")
            sets.append((sec, key, value, e.get(sec, key)))
        out.append((row, sets, e.get("WarheadData", "Power"), e.get("WarheadData", "ImpactSize")))
    return out


def stub_text(row, sets):
    lines = [f"#!extend ammunition/{row['id']}.ini",
             f"# SEST Nuclear Weapons - {row['name']}: {row['kt']:g} kt.",
             "# Generated by integration/nuclear-weapons/build_pack.py from weapons.tsv; edit that, not this file.",
             f"# Yield: {row['basis']}"]
    section = None
    for sec, key, value, _ in sets:
        if sec != section:
            lines += ["", f"[{sec}]"]
            section = sec
        lines.append(f"{key}={value}")
    return "\n".join(lines) + "\n"


def review(planned):
    lines = ["# SEST Nuclear Weapons", "",
             "Generated by `build_pack.py` from `weapons.tsv`; do not edit. Radius and Power follow one rule for every "
             "weapon (see the builder). \"Set\": `all` = blast and explosion, `fast` = those and the fast-impact explosion, `size` = blast only, `none` = the author's "
             "values stay.", "",
             "| Weapon | Round | Warheads | Yield of one | Radius, m | Was | Power | Was | Set | Where the yield comes from |",
             "|---|---|---|---|---|---|---|---|---|---|"]
    for row, sets, p, size in planned:
        now = (radius(row["kt"]), power(row["kt"])) if sets else ("as is", "as is")
        lines.append(f"| {row['name']} | `{row['id']}` | {row['warheads']} | {row['kt']:g} kt | {now[0]} | {size} | {now[1]} | {p} | "
                     f"{row['set']} | {row['basis']} |")
    return "\n".join(lines) + "\n"


def data_text(rows):
    lines = ["// Generated by integration/nuclear-weapons/build_pack.py from weapons.tsv; do not edit.",
             "using System;", "using System.Collections.Generic;", "", "namespace Sest.RuntimeFixes;", "",
             "internal static class NuclearWeaponsData", "{",
             "    // Round: yield of one warhead in kilotons, warheads per missile.",
             "    internal static readonly Dictionary<string, KeyValuePair<double, int>> Weapons = "
             "new Dictionary<string, KeyValuePair<double, int>>(StringComparer.OrdinalIgnoreCase)", "    {"]
    lines += [f"        [\"{r['id']}\"] = new KeyValuePair<double, int>({r['kt']:g}, {r['warheads']})," for r in rows]
    return "\n".join(lines + ["    };", "}"]) + "\n"


def main():
    planned = plan()
    if OUT.exists():
        shutil.rmtree(OUT)
    for row, sets, *_ in planned:
        if sets:
            p = OUT / "ammunition_overwrite" / f"{row['id']}{SUFFIX}.ini"
            p.parent.mkdir(parents=True, exist_ok=True)
            p.write_text(stub_text(row, sets), encoding="utf-8", newline="\n")
    (OUT / "_info.ini").write_text(INFO_INI, encoding="utf-8", newline="\n")
    REVIEW.write_text(review(planned), encoding="utf-8", newline="\n")
    DATA.write_text(data_text([row for row, *_ in planned]), encoding="utf-8", newline="\n")
    print(f"SEST Nuclear Weapons: {sum(1 for x in planned if x[1])} of {len(planned)} weapons set (REVIEW.md)")


if __name__ == "__main__":
    main()
