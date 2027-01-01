#!/usr/bin/env python3
"""Build SEST Modern Aircraft: the aircraft review the owner asked for on 16 Dec 2026.

"Go over the loadout for all modern aircraft and ships and ensure accurate and
deep choice for modern near-future loadouts", then "the aircraft need review
for these speed and altitude increments too" (the Global Hawk and the F-15
first). This pack writes one `#!extend` stub per unit file it touches, in
aircraft_overwrite/, the game's own modifier mechanism, so no author's file is
copied or edited. Four things go into a stub:

1. Loadouts hidden by another mod's list (worked out on every build).
   Sea Power 0.9.3 reads every `#!extend` file of a unit BEFORE the unit file
   itself, and the first value of a key wins (IniHandler.open, read from the
   261130 Seapower-Scripts.dll; integration/common/effective_ini.py). A patch
   that repeats `[WeaponSystems] AvailableLoadouts` to add its own loadouts
   therefore REPLACES the unit file's list: the 15 Dec U.S. Navy 2027 and F-35C
   Alt Loadouts patches hid every loadout the SEST F/A-18E/F and F-35C forks add
   (MALICE, AIM-260, Redback, MALD-N, the F-35C's JATM and strike sets). The
   stub sets the union: the unit file's own list (its author's order), then
   whatever the patches add. A loadout another patch adds for a DIFFERENT
   airframe (ADM-160N MALD-N writes its stations for US Naval Aviation's
   Super Hornet, not U.S. Navy 2027's) is not listed by the unit file, so it is
   not restored.

2. Altitude steps above the cruise altitude (worked out on every build).
   The loader appends CruiseAltitude and Ceiling to `Altitudes` and sorts
   (AircraftLoader); the AI and the waypoint menu then take the last-but-one
   entry as "Cruise" and the last as "Ceiling" (GoToWaypointTask). A step
   above CruiseAltitude pushes both up: the F-35s flew "Cruise" waypoints at
   50,000 ft and "Ceiling" at 55,000 ft, above their real ceiling. The stub
   drops the steps above CruiseAltitude; the Cruise and Ceiling presets stay.
   Values the base game wrote are left to the developers.

3. Flight data corrected to public figures (review_data.FLIGHT_DATA).

4. New loadouts built from loadouts the aircraft already has
   (review_data.LOADOUTS), with English names and service-entry years, and the
   stations, racks and guidance sensors some of them need
   (review_data.UNIT_KEYS). For the F-47 Aurora (review_f47.py) these also
   replace what the author's own loadouts carry, and DESCRIPTIONS the text
   the encyclopedia shows.

Everything is read from the collection as it is at build time (every layer
but this pack's own output), so the next capture's author updates are carried
through on the next build. tools/tests/test_modern_aircraft.py fails when the
collection hides a loadout or carries a step above cruise that this pack has
not answered.

Usage (repo root):  python3 integration/modern-aircraft/build_pack.py
"""
import copy
import re
import shutil
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = HERE / "SEST_Modern_Aircraft"
sys.path.insert(0, str(ROOT / "integration"))
sys.path.insert(0, str(HERE))
from common.effective_ini import (_ci_files, effective, layer_roots, parse,  # noqa: E402
                                  provider_of, winning)
from review_data import DESCRIPTIONS, FILES, FIRST_LOADOUT, FLIGHT_DATA, LOADOUTS, UNIT_KEYS  # noqa: E402
sys.path.insert(0, str(ROOT / "integration" / "world-sandbox"))
from own_aircraft import OWN, OWN_ROUNDS  # noqa: E402

STUB_DIR = "aircraft_overwrite"
STUB_SUFFIX = "_SEST_review"
# SEST Stat Fixes builds after this pack and reads its stubs; leaving it out
# here keeps this build the same whether or not a previous Stat Fixes build
# is on disk (build_all --from-scratch deletes it first, a plain run does not).
# The RAAF F-35A pack is left out because the published MNO leaves it out
# (integration/edition): players get raaf_f-35a from Euromod's Royal Australian
# Navy mod, and a patch written for the pack's file gave that one a loadout list
# whose fits it does not have (MNO 1.2.13 to 1.2.16).
EXCLUDE = (OUT, ROOT / "integration" / "stat-fixes" / "SEST_Stat_Fixes",
           ROOT / "integration" / "raaf-f-35a-jatm" / "SEST_RAAF_F-35A_JATM")
CATALOG_SUFFIX = "_Catalog_SEST.ini"    # the stubs of collection-fixes/build_patch.py CATALOG_ROOM
SKIP_SUFFIXES = ("_squadrons", "_variants", "_shared", "shared_settings")
MAX_HEAVIER = 1.35
RESERVED = ("Empty", "Ferry")   # a section NAME containing these adds the loadout (LoadLoadouts)

INFO_INI = """[Language_en]
Name=SEST Modern Aircraft
Description=Aircraft review for MNO. Restores loadouts another mod's patch hides (the SEST F/A-18E/F and F-35C sets after the 15 Dec U.S. Navy 2027 and F-35C Alt Loadouts updates), drops altitude steps above an aircraft's cruise altitude so the Cruise and Ceiling presets mean what they say, corrects the F-15E and F-15EX engines, weights and range basis to public figures, and adds modern loadouts (F-15E: AIM-120D-3, AIM-9X, StormBreaker, JASSM-ER; P-8A: Mk 54 and an armed patrol fit), and brings the F-47 Aurora up to 2028 and hides the F-47A Talon and the F/A-38A Specter. One extend per aircraft; no author file is copied.

[Compatibility]
ApproximateVersion=0.9.3
"""


def roots():
    return tuple(layer_roots(EXCLUDE))


def unit_files(kind):
    """kind/<id>.ini paths (lowercase) of every unit any layer ships."""
    out = set()
    for r in roots():
        for rel in _ci_files(str(r)):
            if not rel.startswith(kind + "/") or rel.count("/") != 1:
                continue
            stem = rel[len(kind) + 1:-4]
            # MNO's own-flag aliases take their base's patch (own_aircraft.py --patches).
            if stem.endswith(SKIP_SUFFIXES) or kind == "aircraft" and stem in OWN:
                continue
            out.add(rel)
    return sorted(out)


def split_list(v):
    return [x.strip() for x in (v or "").split(",") if x.strip()]


def file_list(path):
    """AvailableLoadouts as one file gives it, or None when it has none."""
    for name, pairs in parse(path):
        if name == "WeaponSystems":
            for k, v in pairs:
                if k.lower() == "availableloadouts":
                    return split_list(v)
    return None


def own_list(eff):
    """AvailableLoadouts as the unit's own files (not its extends) give it,
    without the name SEST Collection Fixes took off on purpose (CATALOG_ROOM:
    the game numbers 4,032 unit classes at most, and each name is one)."""
    own = next((found for f in eff.files if f not in eff.extends and (found := file_list(f)) is not None), [])
    for f in eff.extends:
        if str(f).endswith(CATALOG_SUFFIX):
            kept = file_list(f) or []
            own = [x for x in own if x in kept]
    return own


def n_systems(eff):
    try:
        return int(re.sub(r"\D", "", eff.get("WeaponSystems", "NumberOfWeaponSystems", "1")) or 1)
    except ValueError:
        return 1


def number(v, default):
    try:
        return float(re.split(r"[^0-9.\-]", (v or "").strip())[0])
    except (ValueError, IndexError):
        return default


# ---------------------------------------------------------------- ammunition
_AMMO = {}


def ammo(aid):
    """(type, mass) of an ammunition id as the collection resolves it, or None."""
    key = aid.lower()
    if key not in _AMMO:
        # MNO's own rounds (own_aircraft.py) may not be on disk yet: SEST_World_Campaign can build later.
        own = OWN_ROUNDS.get(aid)
        eff = effective(f"ammunition/{own['base'] if own else aid}.ini", exclude=EXCLUDE)
        if eff is None:
            _AMMO[key] = None
        else:
            typ = mass = None
            for sec in eff.order:
                typ = typ or eff.get(sec, "Type")
                mass = mass or eff.get(sec, "Mass")
            mass = own and own["keys"].get("General", {}).get("Mass") or mass
            _AMMO[key] = ((typ or "").strip(), number(mass, 0.0))
    return _AMMO[key]


# ---------------------------------------------------------------- loadouts
def build_loadout(eff, rec, problems):
    """[(section, [(key, value)])] for one recipe, or [] after a problem."""
    aid, key, base = rec["aircraft"], rec["key"], rec["base"]
    where = f"{aid} {key}"
    if any(r in key for r in RESERVED):
        problems.append(f"{where}: a key containing Empty/Ferry makes the game add that loadout")
        return []
    n = n_systems(eff)
    swap, setv = rec.get("swap", {}), dict(rec.get("set", {}))
    drop, keys = set(rec.get("drop", [])), rec.get("keys", {})
    out, swapped = [], 0
    new_racks = rec.get("racks", {})
    if not any(eff.has_section(f"WeaponSystem{i}{base}") for i in range(1, n + 1)):
        problems.append(f"{where}: base loadout {base} has no sections")
        return []
    for i in range(1, n + 1):
        table = eff.data.get(f"WeaponSystem{i}", {})
        src = eff.data.get(f"WeaponSystem{i}{base}")
        mine = {(w, s): v for (w, s), v in setv.items() if w == i}
        mykeys = {k: v for (w, k), v in keys.items() if w == i}
        if src is None and not mine:
            continue
        nst = int(number(table.get("NumberOfStations"), 0))
        racks = {k[:-9].lower() for k in table if k.lower().endswith("positions")}
        for w, rack in new_racks:
            if w == i and rack.lower() in racks:
                problems.append(f"{where}: WS{i} already has {rack}Positions")
        racks |= {rack.lower() for w, rack in new_racks if w == i}
        pairs, seen = [], set()
        for k, v in (src or {}).items():
            m = re.fullmatch(r"Station(\d+)", k, re.I)
            if m:
                st = int(m.group(1))
                if (i, st) in drop:
                    continue
                if (i, st) in mine:
                    swapped += mine[(i, st)] != v
                    v = mine.pop((i, st))
                elif not v.strip():
                    continue   # an author's empty station
                else:
                    am, _, rack = v.partition("|")
                    new = swap.get(am.strip())
                    if new:
                        old_info, new_info = ammo(am.strip()), ammo(new)
                        if new_info and old_info and not rec.get("retype") and \
                                old_info[0].lower() != new_info[0].lower() and \
                                "" not in (old_info[0], new_info[0]):
                            problems.append(f"{where}: {am} ({old_info[0]}) -> {new} "
                                            f"({new_info[0]}) changes the store type")
                        if new_info and old_info and old_info[1] and new_info[1] > \
                                MAX_HEAVIER * old_info[1] and not rec.get("heavy"):
                            problems.append(f"{where}: {new} is {new_info[1]:.0f} kg against "
                                            f"{am}'s {old_info[1]:.0f} kg")
                        v = new + ("|" + rack if rack else "")
                        swapped += 1
                seen.add(st)
                pairs.append((f"Station{st}", v))
                continue
            if k in mykeys:
                if mykeys[k] is not None:
                    pairs.append((k, mykeys.pop(k)))
                else:
                    mykeys.pop(k)
                continue
            pairs.append((k, v))
        for (w, st), v in sorted(mine.items()):
            pairs.append((f"Station{st}", v))
            seen.add(st)
            swapped += 1
        for k, v in mykeys.items():
            if v is not None:
                pairs.append((k, v))
        for k, v in pairs:
            m = re.fullmatch(r"Station(\d+)", k)
            if not m:
                continue
            st = int(m.group(1))
            if nst and st > nst:
                problems.append(f"{where}: WS{i} Station{st} past NumberOfStations {nst}")
            am, _, rack = v.partition("|")
            am = am.strip()
            if not am.startswith("DateBased_") and ammo(am) is None:
                problems.append(f"{where}: no enabled mod ships ammunition {am}")
            if rack and rack.strip().lower() not in racks:
                problems.append(f"{where}: WS{i} has no {rack}Positions")
        out.append((f"WeaponSystem{i}{key}", pairs))
    if not swapped:
        problems.append(f"{where}: no swap or set changed anything in {base} - re-check the recipe")
    return out


def rated_range_sections(eff, aid, spec, problems):
    base, tanks = spec
    out = []
    for i in range(1, n_systems(eff) + 1):
        src = eff.data.get(f"WeaponSystem{i}{base}") or {}
        pairs = [(k, v) for k, v in src.items()
                 if re.fullmatch(r"Station\d+", k, re.I) and v.partition("|")[0].strip() in tanks]
        if pairs:
            out.append((f"WeaponSystem{i}SEST_RatedRange", pairs))
    if not out:
        problems.append(f"{aid}: {base} carries none of {tanks} for RatedRangeLoadout")
    return out


# ---------------------------------------------------------------- per unit
def with_unit_keys(eff, sections):
    """The unit as it will be with our own keys, which win over every other file's."""
    out = copy.copy(eff)
    out.data = {name: dict(pairs) for name, pairs in eff.data.items()}
    for name, keys in sections.items():
        table = out.data.setdefault(name, {})
        for k, v in keys.items():
            table.pop(next((x for x in table if x.lower() == k.lower()), None), None)
            table[k] = v
    return out


def review_unit(rel, recipes, problems):
    """(stub text, report entry) for one unit, or (None, None)."""
    eff = effective(rel, exclude=EXCLUDE)
    if eff is None:
        if recipes:
            problems.append(f"{rel}: no layer ships it")
        return None, None
    aid = Path(eff.target).stem
    rel = f"{rel.split('/')[0]}/{Path(eff.target).name}"
    flight = FLIGHT_DATA.get(aid) if rel.startswith("aircraft/") else None
    fitting = UNIT_KEYS.get(aid) if rel.startswith("aircraft/") else None
    notes, ws_keys, perf, extra = [], [], [], []

    # 1. hidden loadouts
    current = split_list(eff.get("WeaponSystems", "AvailableLoadouts"))
    own = own_list(eff)
    union = list(own) + [x for x in current if x not in own]
    restored = [x for x in union if x not in current]
    new_keys = [r["key"] for r in recipes]
    clash = [k for k in new_keys if k in union or any(
        s.endswith(k) for s in eff.data if s.startswith("WeaponSystem"))]
    if clash:
        problems.append(f"{aid}: loadout keys already in use: {clash}")
    if restored:
        by = provider_of(eff.set_by("WeaponSystems", "AvailableLoadouts"))
        notes.append(f"AvailableLoadouts: {by}'s patch repeats the list without "
                     f"{len(restored)} of this unit's own loadouts ({', '.join(restored)}); "
                     "the list here is the unit's own plus the patch's.")
    lead = FIRST_LOADOUT.get(aid) if rel.startswith("aircraft/") else None
    if lead and lead[0] not in union:
        problems.append(f"{aid}: FIRST_LOADOUT names {lead[0]}, which it does not have")
    elif lead and union[0] != lead[0]:
        union = [lead[0]] + [x for x in union if x != lead[0]]
        notes.append(f"AvailableLoadouts: {lead[0]} comes first. {lead[1]}")
    else:
        lead = None
    if restored or recipes or lead:
        ws_keys.append(("AvailableLoadouts", ",".join(union + new_keys)))
    for r in recipes:
        if r.get("year"):
            ws_keys.append((f"LoadoutDate_{r['key']}", str(r["year"])))

    # 3. flight data (before 2, which needs the corrected cruise altitude)
    if flight:
        for k, v in flight["set"].items():
            perf.append((k, v))
        notes.append("Flight data: " + flight["why"])
        if "ferry" in flight:
            extra += rated_range_sections(eff, aid, flight["ferry"], problems)

    # 2. altitude steps
    alts = eff.get("Performance", "Altitudes") if rel.startswith("aircraft/") else None
    if alts and provider_of(eff.set_by("Performance", "Altitudes")) != "_vanilla":
        cruise = number(dict(perf).get("CruiseAltitude") or
                        eff.get("Performance", "CruiseAltitude"), 37000.0)
        ceiling = number(dict(perf).get("Ceiling") or eff.get("Performance", "Ceiling"), 42000.0)
        try:
            steps = [int(float(x)) for x in split_list(alts)]
        except ValueError:
            steps = []
        keep = [s for s in steps if s <= cruise and s <= ceiling]
        if steps and keep != steps and len(keep) >= 2:
            perf.append(("Altitudes", ",".join(str(s) for s in keep)))
            gone = [s for s in steps if s not in keep]
            notes.append(f"Altitudes: {', '.join(map(str, gone))} ft sat above the "
                         f"{cruise:.0f} ft cruise altitude and pushed the Cruise and Ceiling "
                         "presets up; the steps above cruise are dropped.")
        elif steps and keep != steps:
            problems.append(f"{aid}: fewer than two altitude steps below cruise: {alts}")

    # 4. new loadouts
    racks = {}
    for r in recipes:
        for (w, rack), at in r.get("racks", {}).items():
            racks.setdefault(f"WeaponSystem{w}", {})[f"{rack}Positions"] = at
    extra += [(section, list(keys.items())) for section, keys in racks.items()]
    if fitting:
        reserved = {"WeaponSystems", "Performance"} & set(fitting["keys"])
        if reserved:
            problems.append(f"{aid}: UNIT_KEYS may not set {sorted(reserved)}, which this builder writes")
        extra += [(sec, list(keys.items())) for sec, keys in fitting["keys"].items()]
        notes.append("Fittings: " + fitting["why"])
        eff = with_unit_keys(eff, fitting["keys"])
    for r in recipes:
        extra += build_loadout(eff, r, problems)
        notes.append(f"Loadout {r['key']} \"{r['name']}\": {r['why']}")

    if not (ws_keys or perf or extra):
        return None, None
    lines = [f"#!extend {rel}",
             f"# SEST Modern Aircraft - {aid}. Unit file: {provider_of(eff.target)}."]
    for n in notes:
        lines += ["#"] + ["# " + w for w in wrap(n)]
    if flight:
        lines += ["# Sources:"] + [f"#   {s[0]} - {s[1]}" for s in flight["sources"]]
    for r in recipes:
        for s in r.get("sources", []):
            lines.append(f"#   {r['key']}: {s[0]} - {s[1]}")
    lines.append("# Generated by integration/modern-aircraft/build_pack.py - edit review_data.py.")
    if ws_keys:
        lines += ["", "[WeaponSystems]"] + [f"{k}={v}" for k, v in ws_keys]
    if perf:
        lines += ["", "[Performance]"] + [f"{k}={v}" for k, v in perf]
    for sec, pairs in extra:
        lines += ["", f"[{sec}]"] + [f"{k}={v}" for k, v in pairs]
    for ln in lines:
        if not ln.startswith(("#", "[")) and re.search(r";|//|#", ln):
            problems.append(f"{aid}: a value holds a comment marker the game would cut: {ln}")
    report = {"id": aid, "unit": provider_of(eff.target), "notes": notes,
              "restored": restored, "steps": [k for k, _ in perf if k == "Altitudes"],
              "flight": bool(flight), "loadouts": [(r["key"], r["name"]) for r in recipes]}
    return "\n".join(lines) + "\n", report


def wrap(text, width=86):
    out, cur = [], ""
    for word in text.split():
        if cur and len(cur) + 1 + len(word) > width:
            out.append(cur)
            cur = word
        else:
            cur = f"{cur} {word}" if cur else word
    if cur:
        out.append(cur)
    return out


def write_review(reports):
    restored = [r for r in reports if r["restored"]]
    steps = [r for r in reports if r["steps"]]
    flight = [r for r in reports if r["flight"]]
    new = [r for r in reports if r["loadouts"]]
    md = ["# SEST Modern Aircraft - review record",
          "",
          "Generated by `build_pack.py` from the collection and `review_data.py`; "
          "rebuild, do not edit. What each change is and why is in the stub headers too.",
          "",
          f"- {len(restored)} unit(s) with loadouts restored from another mod's list",
          f"- {len(steps)} aircraft with altitude steps above cruise dropped",
          f"- {len(flight)} aircraft with flight data corrected to public figures",
          f"- {sum(len(r['loadouts']) for r in new)} new loadouts on {len(new)} aircraft",
          ""]
    for title, rows in (("Loadouts restored", restored), ("Flight data", flight),
                        ("New loadouts", new), ("Altitude steps", steps)):
        md += [f"## {title}", ""]
        for r in rows:
            md.append(f"### {r['id']} ({r['unit']})")
            md.append("")
            for n in r["notes"]:
                if (title == "Altitude steps" and n.startswith("Altitudes")) or \
                        (title == "Loadouts restored" and n.startswith("AvailableLoadouts")) or \
                        (title == "Flight data" and n.startswith("Flight data")) or \
                        (title == "New loadouts" and n.startswith(("Loadout ", "Fittings"))):
                    md.append(f"- {n}")
            md.append("")
    md += ["## Sources", ""]
    seen = set()
    for spec in FLIGHT_DATA.values():
        for s in spec["sources"]:
            if s not in seen:
                seen.add(s)
                md.append(f"- [{s[0]}]({s[1]})")
    for r in LOADOUTS:
        for s in r.get("sources", []):
            if s not in seen:
                seen.add(s)
                md.append(f"- [{s[0]}]({s[1]})")
    (HERE / "REVIEW.md").write_text("\n".join(md).rstrip() + "\n", encoding="utf-8")


def main():
    problems = []
    by_aircraft = {}
    for r in LOADOUTS:
        by_aircraft.setdefault(f"aircraft/{r['aircraft']}.ini".lower(), []).append(r)
    keys = [r["key"] for r in LOADOUTS]
    dup = sorted({k for k in keys if keys.count(k) > 1})
    if dup:
        problems.append(f"duplicate loadout keys: {dup}")
    for aid in {**FLIGHT_DATA, **UNIT_KEYS, **FIRST_LOADOUT}:
        if f"aircraft/{aid}.ini".lower() not in unit_files("aircraft"):
            problems.append(f"FLIGHT_DATA, UNIT_KEYS or FIRST_LOADOUT names {aid}, which no layer ships")

    stubs, reports = {}, []
    for kind in ("aircraft", "vessels"):
        for rel in unit_files(kind):
            text, report = review_unit(rel, by_aircraft.pop(rel, []), problems)
            if text:
                folder = STUB_DIR if kind == "aircraft" else "vessels_overwrite"
                stub = f"{folder}/{report['id']}{STUB_SUFFIX}.ini"
                stubs[stub] = text
                reports.append(report)
    for rel in by_aircraft:
        problems.append(f"LOADOUTS names {rel}, which no layer ships")
    for rel, (target, why, sections) in FILES.items():
        theirs = effective(target, exclude=EXCLUDE)
        gone = [s for s in sections if theirs is None or not theirs.has_section(s)]
        if gone:
            problems.append(f"{rel}: {target} has no section {gone} - re-check review_f47.FILES")
        lines = [f"#!extend {target}"] + ["# " + w for w in wrap(why)]
        lines.append("# Generated by integration/modern-aircraft/build_pack.py - edit review_f47.py.")
        for sec, keys in sections.items():
            lines += ["", f"[{sec}]"] + [f"{k}={v}" for k, v in keys.items()]
        stubs[rel] = "\n".join(lines) + "\n"
    if problems:
        sys.exit("SEST Modern Aircraft: refusing to build:\n  " + "\n  ".join(problems))

    if OUT.exists():
        shutil.rmtree(OUT)
    for rel, text in stubs.items():
        p = OUT / rel
        p.parent.mkdir(parents=True, exist_ok=True)
        p.write_text(text, encoding="utf-8")
    names = ["[LoadoutNames]", "# SEST Modern Aircraft - names of the loadouts it adds."]
    names += [f"{r['key']}={r['name']}" for r in LOADOUTS]
    (OUT / "language_en").mkdir(parents=True, exist_ok=True)
    (OUT / "language_en" / "loadout_names.ini").write_text("\n".join(names) + "\n", encoding="utf-8")
    texts = ["# SEST Modern Aircraft - encyclopedia texts of the aircraft it brings up to date."]
    for aid, (text, squadrons) in DESCRIPTIONS.items():
        texts += [f"[{aid}]", f"DefaultDescription={text}"]
        texts += [f"Squadron{i}Description={text}" for i in range(1, squadrons + 1)]
    (OUT / "language_en" / "aircraft_names.ini").write_text("\n".join(texts) + "\n", encoding="utf-8")
    (OUT / "_info.ini").write_text(INFO_INI, encoding="utf-8")
    write_review(reports)
    print(f"SEST Modern Aircraft: {len(reports)} stubs "
          f"({sum(1 for r in reports if r['restored'])} list repairs, "
          f"{sum(1 for r in reports if r['steps'])} altitude fixes, "
          f"{sum(1 for r in reports if r['flight'])} flight-data fixes, "
          f"{len(LOADOUTS)} new loadouts)")


if __name__ == "__main__":
    main()
