#!/usr/bin/env python3
"""MNO generated forces: which installed units can stand in for a force.

WHY THIS EXISTS

The owner, 19 Dec 2026: "Imagine the mission editor being fully capable of
fully integrated custom-built dynamically created Scenarios", with "every
single add-on and unit", and without "this consistent need for updates from my
end" when a mod is updated or renames a unit.

Sea Power can already roll a force when a mission starts (its Dynamic Unit
Generation, in both 0.9.3 builds): a unit of a mission marked
DynamicGenerationSlot=True is replaced, on every start, by a unit drawn from
every installed ship or aircraft, narrowed by a list of allowed types. As the
game ships that list is typed by hand as file names, so it is a 1980s list
that no mod's unit is on, and it goes stale when a mod renames a unit.

Here the list is worked out instead, from what each unit says about itself:

  * its roles ([AI] Role), which put it in force groups such as Carrier,
    AirDefenceShip, AttackSubmarine or Fighter;
  * the nation of each of its variants or squadrons; and
  * the years each variant is in service (ServiceDate), against the date of
    the mission.

A present-day force should also hold only what could be at sea in its year.
The years cannot always say that: an alternate-history mod dates its units by
its own story (Red Storm Arsenal keeps the cruiser Arkansas, retired in 1998,
and builds an Alaska class that never was). The rules therefore name such
mods, and a unit that comes from one is left out of a draw unless the slot
asks for them (what_if in the rules, DynamicGenerationMnoWhatIf=Yes on a
slot). Seen on the PC on 24 Dec 2026, in the first scenario played.

The rules are data (force-rules.json, format mno-force-rules/2) with no file
name in a group. They are applied two ways, as MNO's unit rules are:

  * by MNO Runtime as a mission starts (GeneratedForces.cs), over the units
    installed on the player's PC, so a mod MNO has never seen is drawn from
    and a renamed unit is found again without an MNO update; and
  * here, at build time, over every captured mod, for the lists the built
    scenarios carry. Those lists are the floor for a game MNO's code does not
    run on. A stale list is harmless: the game only ever draws a unit that is
    installed.

THE GAME'S SIDE, AS READ IN ITS CODE (SeaPower.DynamicUnitGeneration and
ObjectBaseLoader, builds 261116 and 261216, 23 Dec 2026; the two agree):

  * A slot is a unit section (TaskforceN or Neutral, then Vessel, Submarine,
    Aircraft or Helicopter, then a number) with DynamicGenerationSlot=True.
    With no roster file the candidates are every loaded unit of that kind, in
    every variant.
  * DynamicGenerationAllowedTypes is a list divided by "|"; an entry is a
    unit's file name, or "name,variant" for one variant of it. The lists made
    here always name the variant, so the nation and the years are exact.
  * With DynamicGenerationMinUnits or MaxUnits the slot becomes a group of
    that many units; a slot nothing is eligible for is removed.
  * A unit's roles are the names in [AI] Role the game knows (ROLES below; a
    name it does not know counts for nothing). A unit is civilian when its
    file name starts with "civ_". A variant is VariantN in <unit>_variants.ini
    or SquadronN in <unit>_squadrons.ini, with Nation and ServiceDate=first|last
    (each falling back to [Default]).
  * An aircraft the game draws keeps the slot's LoadoutVariant, so a list for
    a slot that names a loadout holds only aircraft that have it.

Kept apart from the game on purpose: the rules are versioned, deterministic
data with no Sea Power code in them; only the census reader here and
GeneratedForces.cs know the game.

    python3 integration/generated-forces/forces.py census            # who is in which group
    python3 integration/generated-forces/forces.py eligible --kind Vessel --group Escort --side China --year 2028
    python3 integration/generated-forces/forces.py csharp            # GeneratedForcesData.g.cs
    python3 integration/generated-forces/build_scenarios.py          # the scenarios (see its heading)
"""
import argparse
import fnmatch
import hashlib
import json
import re
import sys
from collections import OrderedDict
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
RULES_FILE = HERE / "force-rules.json"
FORMAT = "mno-force-rules/2"
DATA_CS = ROOT / "integration" / "beta-feature-parity" / "runtime" / "GeneratedForcesData.g.cs"

# SeaPower.ObjectBaseParameters.UnitRoles, as the game spells them.
ROLES = ("Deco", "SeaMine", "SmallCivilian", "Merchant", "Passenger", "Transport", "Landing", "Minesweep", "RAS",
         "Spy", "FAC", "ASuW", "ASuW_VLR", "ASuW_Gun", "NGFS", "AAW", "ASW", "Carrier", "CVS", "CVL", "SS", "SSN",
         "SSG", "SSGN", "SSB", "SSBN", "Airliner", "Fighter", "Bomber", "HeavyBomber", "Recon", "AEW", "EW", "MPA",
         "ESM", "SEAD", "Tanker", "Attack", "Targeting", "SAR", "Airfield", "Port", "Gun", "SAM", "ASM", "Radar",
         "Target", "LifeRaft")
_ROLE = {r.lower(): r for r in ROLES}
KINDS = ("Vessel", "Submarine", "Aircraft", "Helicopter")
SAME = "Same"
_SECTION = re.compile(r"^(Taskforce[0-9]+|Neutral)(Vessel|Submarine|Aircraft|Helicopter)([0-9]+)$", re.I)


# ---------------------------------------------------------------- the rules

def load_rules(path=RULES_FILE):
    data = json.loads(Path(path).read_text(encoding="utf-8"), object_pairs_hook=OrderedDict)
    if data.get("format") != FORMAT:
        raise SystemExit(f"{path}: format {data.get('format')!r}, expected {FORMAT!r}")
    names = [g["name"] for g in data["groups"]]
    if len(set(n.lower() for n in names)) != len(names) or SAME.lower() in (n.lower() for n in names):
        raise SystemExit(f"{path}: group names must be unique and none may be {SAME!r}")
    for g in data["groups"]:
        for role in list(g["any"]) + list(g.get("none", ())):
            if role.lower() not in _ROLE:
                raise SystemExit(f"{path}: group {g['name']}: {role!r} is not a role the game knows")
        for kind in g["kinds"]:
            if kind not in KINDS:
                raise SystemExit(f"{path}: group {g['name']}: {kind!r} is not a kind of unit")
    for role in data["never"]:
        if role.lower() not in _ROLE:
            raise SystemExit(f"{path}: never: {role!r} is not a role the game knows")
    what_if = data.get("what_if") or {}
    for mod in what_if.get("mods", ()):
        if not str(mod.get("id") or "").isdigit() or not str(mod.get("name") or "").strip():
            raise SystemExit(f"{path}: what_if: a mod needs its Workshop id and its name, got {dict(mod)!r}")
    for row in data.get("stand_ins", ()):
        years = row.get("years") or ()
        if not row.get("use") or not row.get("instead_of") or len(years) != 2 or not 0 < years[0] <= years[1]:
            raise SystemExit(f"{path}: stand_ins: a row needs use, instead_of and its first and last year, got {dict(row)!r}")
    return data


def roles_of(text):
    """The roles the game reads from an [AI] Role line: the names it knows,
    in order, whatever their case. A name it does not know counts for nothing."""
    out = []
    for part in (text or "").split(","):
        role = _ROLE.get(part.strip().lower())
        if role and role not in out:
            out.append(role)
    return out


def kind_of(unit_type, folder):
    """The game's kind of unit: [General] UnitType, VTOL and STOL being
    aircraft; a file that does not say is taken by its folder."""
    t = (unit_type or "").strip().lower()
    if t in ("aircraft", "vtol", "stol"):
        return "Aircraft"
    for kind in KINDS:
        if t == kind.lower():
            return kind
    return "Aircraft" if folder == "aircraft" else "Vessel"


def service_years(text):
    """(first, last) of a ServiceDate=first|last value; 0 for an end not given."""
    parts = (text or "").split("|")
    first = parts[0].strip() if parts else ""
    last = parts[1].strip() if len(parts) > 1 else ""
    return (int(first) if first.isdigit() else 0, int(last) if last.isdigit() else 0)


class Variant:
    __slots__ = ("key", "nation", "entry", "exit")

    def __init__(self, key, nation, entry=0, exit=0):
        self.key, self.nation, self.entry, self.exit = key, nation or "", int(entry), int(exit)


class Unit:
    """What a unit says about itself, as far as the rules ask."""
    __slots__ = ("name", "kind", "roles", "civilian", "hidden", "displacement", "loadouts", "variants", "source",
                 "origin")

    def __init__(self, name, kind, roles=(), civilian=None, hidden=False, displacement=0.0, loadouts=(),
                 variants=(), source="", origin=None):
        self.name, self.kind, self.roles = name, kind, list(roles)
        self.civilian = name.lower().startswith("civ_") if civilian is None else bool(civilian)
        self.hidden, self.displacement = bool(hidden), float(displacement or 0)
        self.loadouts, self.variants, self.source = list(loadouts), list(variants), source
        # The mod the unit comes from: the one whose file the game reads, or,
        # where that file is an MNO pack's copy, the mod the copy was made of.
        self.origin = source if origin is None else origin


def in_group(rules, group, unit):
    """Whether a unit is in a group: its kind, a role of any, no role of none
    or of never, civilian or not as the group says, displacement in bounds,
    and a name none of the group's not_named patterns fits."""
    if unit.hidden or unit.kind not in group["kinds"]:
        return False
    have = {r.lower() for r in unit.roles}
    if have & {r.lower() for r in rules["never"]}:
        return False
    if not have & {r.lower() for r in group["any"]}:
        return False
    if have & {r.lower() for r in group.get("none", ())}:
        return False
    civilian = group.get("civilian")
    if civilian is not None and bool(civilian) != unit.civilian:
        return False
    low, high = group.get("min_displacement"), group.get("max_displacement")
    if low is not None and not unit.displacement >= low:
        return False
    if high is not None and not unit.displacement < high:
        return False
    if any(fnmatch.fnmatchcase(unit.name.lower(), pattern.lower()) for pattern in group.get("not_named", ())):
        return False
    return True


def group_named(rules, name):
    for group in rules["groups"]:
        if group["name"].lower() == (name or "").strip().lower():
            return group
    return None


def groups_of(rules, unit):
    """Every group a unit is in, in the rules' order."""
    return [g["name"] for g in rules["groups"] if in_group(rules, g, unit)]


def years_of(rules, unit, variant):
    """A variant's first and last year.

    A hint fills an end the files leave out. A variant with no years at all,
    in a unit whose other variants are dated, takes the span of those (its
    author dated the class and left one name out): the earliest first year,
    and the latest last year unless one of them is still open. A unit that
    stands in for others of its class has the years the rules give the class."""
    for row in rules.get("stand_ins", ()):
        if row["use"].lower() == unit.name.lower():
            return int(row["years"][0]), int(row["years"][1])
    entry, exit_ = variant.entry, variant.exit
    if entry == 0 or exit_ == 0:
        for pattern, first, last in rules["era"]["hints"]:
            if fnmatch.fnmatchcase(unit.name.lower(), pattern.lower()):
                if entry == 0 and first:
                    entry = first
                if exit_ == 0 and last:
                    exit_ = last
                break
    if entry == 0 and exit_ == 0:
        dated = [v for v in unit.variants if v.entry > 0]
        if dated:
            entry = min(v.entry for v in dated)
            exit_ = 0 if any(v.exit == 0 for v in dated) else max(v.exit for v in dated)
    return entry, exit_


def in_service(rules, unit, variant, year):
    era = rules["era"]
    entry, exit_ = years_of(rules, unit, variant)
    if entry == 0:
        return year >= era["undated_from"] and (exit_ == 0 or year <= exit_)
    if year < entry:
        return False
    if exit_:
        return year <= exit_
    life = era["civilian_service_years"] if unit.civilian else era["assumed_service_years"][unit.kind]
    return year - entry <= life


def what_if_mod(rules, unit):
    """The alternate-history mod of the rules a unit comes from, or None."""
    for mod in (rules.get("what_if") or {}).get("mods", ()):
        if str(unit.origin) == str(mod["id"]):
            return mod
    return None


def what_if(rules, unit):
    """Whether a unit is left out of a draw as alternate history or never
    built: it comes from a mod the rules name and is not one of that mod's
    real units, or the rules name the unit itself."""
    name = unit.name.lower()
    mod = what_if_mod(rules, unit)
    if mod is not None:
        return not any(fnmatch.fnmatchcase(name, p.lower()) for p in mod.get("real", ()))
    return any(fnmatch.fnmatchcase(name, p.lower()) for p in (rules.get("what_if") or {}).get("units", ()))


def replaced(rules, units):
    """The names (lower case) a draw leaves out because a better model of the
    same class is installed."""
    installed = {u.name.lower() for u in units}
    return {name.lower() for row in rules.get("stand_ins", ()) if row["use"].lower() in installed
            for name in row["instead_of"]}


def side(rules, names):
    """The nation names of a side. `names` is a side of the rules, or nation
    names divided by commas; each nation brings the side it belongs to."""
    out = []
    for name in (names if isinstance(names, (list, tuple)) else str(names or "").split(",")):
        name = name.strip()
        if not name:
            continue
        members = None
        for title, nations in rules["nations"].items():
            if name.lower() == title.lower() or name.lower() in (n.lower() for n in nations):
                members = nations
                break
        for nation in (members or [name]):
            if nation.lower() not in (o.lower() for o in out):
                out.append(nation)
    return out


def eligible(rules, units, kind, groups, nations, year, loadout="", like=None, with_what_if=False):
    """Every (unit, variant) a slot may draw, sorted by name then variant
    number. `groups` are group names (a unit in any of them counts);
    `nations` the side's nation names, empty for any nation; `loadout` the
    loadout an aircraft must have; `like` the placed unit Same compares
    displacement with; `with_what_if` lets alternate-history and never-built
    units in."""
    chosen = [g for g in (group_named(rules, n) for n in groups) if g]
    wanted = {n.lower() for n in nations}
    factor = float(rules.get("same", {}).get("displacement_factor") or 0)
    poorer = replaced(rules, units)
    out = []
    for unit in units:
        if unit.name.lower() in poorer:
            continue
        if unit.kind != kind or not any(in_group(rules, g, unit) for g in chosen):
            continue
        if not with_what_if and what_if(rules, unit):
            continue
        if loadout and kind in ("Aircraft", "Helicopter") \
                and loadout.lower() not in (name.lower() for name in unit.loadouts):
            continue
        if like is not None and factor > 1 and like.displacement > 0 and unit.displacement > 0 \
                and not like.displacement / factor <= unit.displacement <= like.displacement * factor:
            continue
        for variant in unit.variants:
            if wanted and variant.nation.lower() not in wanted:
                continue
            if in_service(rules, unit, variant, year):
                out.append((unit, variant))
    out.sort(key=lambda pair: (pair[0].name.lower(), _number(pair[1].key), pair[1].key))
    return out


def capped(pairs, types, variants, salt=""):
    """A bounded, even draw from an eligible list: at most `types` unit types
    and `variants` variants of each. Which types stay is settled by a hash of
    the name and `salt`, so a list is the same on every build and does not
    lean to the start of the alphabet; the variants kept are the newest."""
    by_unit = OrderedDict()
    for unit, variant in pairs:
        by_unit.setdefault(unit.name, []).append((unit, variant))
    names = sorted(by_unit, key=lambda n: hashlib.sha1((salt + "|" + n.lower()).encode("utf-8")).hexdigest())
    keep = sorted(names[:types] if types > 0 else names, key=str.lower)
    out = []
    for name in keep:
        rows = by_unit[name]
        out.extend(rows[-variants:] if variants > 0 else rows)
    return out


def shared(rules, pairs, names, types, variants, salt=""):
    """capped(), with the type cap shared evenly between the named sides, so
    a small navy is not crowded out of a force by a large ally's long list.
    What a side cannot use of its share goes to whoever has more."""
    sides = [{n.lower() for n in side(rules, name)} for name in names]
    if types <= 0 or len(sides) < 2:
        return capped(pairs, types, variants, salt)
    out, taken = [], set()
    for members in sides:
        own = [(u, v) for u, v in pairs if v.nation.lower() in members and u.name not in taken]
        part = capped(own, types // len(sides), variants, salt)
        taken.update(u.name for u, _ in part)
        out.extend(part)
    spare = types - len(taken)
    if spare > 0:
        out.extend(capped([(u, v) for u, v in pairs if u.name not in taken], spare, variants, salt))
    out.sort(key=lambda pair: (pair[0].name.lower(), _number(pair[1].key), pair[1].key))
    return out


def _number(key):
    digits = re.search(r"(\d+)$", key)
    return int(digits.group(1)) if digits else 0


def selectors(pairs):
    """The game's allowed-types list for these units and variants."""
    return "|".join(f"{unit.name},{variant.key}" for unit, variant in pairs)


def unit_named(units, name):
    for unit in units:
        if unit.name.lower() == (name or "").strip().lower():
            return unit
    return None


class Request:
    """What a slot asks for: resolved from the keys on its section."""
    __slots__ = ("kind", "groups", "nations", "year", "loadout", "like", "note", "what_if")

    def __init__(self, kind, groups, nations, year, loadout="", like=None, note="", what_if=False):
        self.kind, self.groups, self.nations, self.year = kind, list(groups), list(nations), int(year)
        self.loadout, self.like, self.note, self.what_if = loadout, like, note, bool(what_if)


def request(rules, units, section, keys, mission_year):
    """A slot's request from its section name and keys, or (None, reason).

    The keys MNO reads (typed in the editor's Campaign Values box of a unit,
    where a key has to start with DynamicGeneration):

      DynamicGenerationMnoForce    Same, or group names divided by "|" or ","
      DynamicGenerationMnoNations  a side or nation names, divided by commas,
                                   or Any; left out, the placed unit's own side
      DynamicGenerationMnoYear     the year to be in service in; left out,
                                   the mission's
      DynamicGenerationMnoWhatIf   Yes to draw alternate-history and
                                   never-built units too; left out, they are
                                   drawn only by a Same slot placed as one
    """
    keys = {k.lower(): v for k, v in keys.items()}
    force = (keys.get("dynamicgenerationmnoforce") or "").strip()
    if not force:
        return None, "no DynamicGenerationMnoForce"
    match = _SECTION.match(section or "")
    if not match:
        return None, "not a ship, submarine, aircraft or helicopter of a side"
    kind = next(k for k in KINDS if k.lower() == match.group(2).lower())
    placed = unit_named(units, keys.get("type", ""))
    year_text = (keys.get("dynamicgenerationmnoyear") or "").strip()
    year = int(year_text) if year_text.isdigit() else int(mission_year)
    names = [n.strip() for n in re.split(r"[|,]", force) if n.strip()]
    like = None
    if any(n.lower() == SAME.lower() for n in names):
        if placed is None:
            return None, f"Same needs the placed unit, and {keys.get('type', '')!r} is not installed"
        own = [g for g in groups_of(rules, placed) if placed.kind == kind]
        if not own:
            return None, f"{placed.name} is in no force group"
        names = [own[0]] + [n for n in names if n.lower() != SAME.lower()]
        like = placed
    unknown = [n for n in names if group_named(rules, n) is None]
    if unknown:
        return None, "unknown force group " + ", ".join(unknown)
    nations_text = (keys.get("dynamicgenerationmnonations") or "").strip()
    if nations_text.lower() in ("any", "*"):
        nations = []
    elif nations_text:
        nations = side(rules, nations_text)
    else:
        nation = placed_nation(placed, keys)
        nations = side(rules, nation) if nation else []
    loadout = (keys.get("loadoutvariant") or "").strip() if kind in ("Aircraft", "Helicopter") else ""
    asked = (keys.get("dynamicgenerationmnowhatif") or "").strip().lower() in ("yes", "true", "1")
    return Request(kind, [group_named(rules, n)["name"] for n in names], nations, year, loadout, like,
                   what_if=asked or (like is not None and what_if(rules, like))), None


def placed_nation(placed, keys):
    """The nation of the unit a slot was placed as: its Nation key if the
    mission gives one, else its variant's, else its first variant's."""
    if keys.get("nation", "").strip():
        return keys["nation"].strip()
    if placed is None:
        return ""
    wanted = (keys.get("variantreference") or keys.get("squadronreference") or "").strip().lower()
    for variant in placed.variants:
        if variant.key.lower() == wanted and variant.nation:
            return variant.nation
    for variant in placed.variants:
        if variant.nation:
            return variant.nation
    return ""


def resolve(rules, units, req):
    return eligible(rules, units, req.kind, req.groups, req.nations, req.year, req.loadout, req.like, req.what_if)


# ---------------------------------------------------------------- the census

def census(layers=None):
    """Every ship, submarine and aircraft of the captured mods and the built
    packs, read as the game reads them (integration/unit-rules)."""
    sys.path.insert(0, str(ROOT / "integration" / "unit-rules"))
    import unit_rules
    if layers is None:
        packs = sorted(p for p in (ROOT / "integration").glob("*/SEST_*") if p.is_dir() and p.parent.name != "dist")
        layers = unit_rules.Layers(tops=packs)
    units, held = [], {}

    def origin(rel, winner):
        """The mod a unit comes from: the layer whose file the game reads,
        or, where that is an MNO pack's copy, the first mod below that holds
        the file (the pack's own units stay the pack's)."""
        if not str(winner).startswith("SEST_"):
            return winner
        folder, name = rel.lower().split("/", 1)
        for token, base in layers.layers:
            if str(token).startswith("SEST_"):
                continue
            key = (token, folder)
            if key not in held:
                held[key] = {f.name.lower() for f in (base / folder).glob("*.ini")} if (base / folder).is_dir() else set()
            if name in held[key]:
                return token
        return winner

    for folder in ("vessels", "aircraft"):
        for rel in layers.units(folder + "/*.ini"):
            stem = rel.split("/", 1)[1][:-4]
            if stem.lower().endswith(("_variants", "_squadrons")):
                continue
            merged = layers.merged(rel)
            if not merged:
                continue
            general = _lower(merged.get("General"))
            table, prefix, count_key = layers.merged(f"{folder}/{stem}_squadrons.ini"), "Squadron", "NumberOfSquadrons"
            if not table:
                table, prefix, count_key = layers.merged(f"{folder}/{stem}_variants.ini"), "Variant", "NumberOfVariants"
            if not table:
                continue        # the game cannot place a unit with neither file
            default = _lower(table.get("Default"))
            count = _int(_lower(table.get("General")).get(count_key.lower()))
            variants = []
            for section, values in table.items():
                number = re.fullmatch(prefix + r"(\d+)", section)
                if not number or int(number.group(1)) > count:
                    continue
                row = _lower(values)
                first, last = service_years(row.get("servicedate") or default.get("servicedate"))
                variants.append(Variant(section, row.get("nation") or default.get("nation") or "", first, last))
            weapons = _lower(merged.get("WeaponSystems"))
            winner = layers.whole(rel)[0]
            units.append(Unit(
                stem, kind_of(general.get("unittype"), folder), roles_of(_lower(merged.get("AI")).get("role")),
                hidden="missioneditor" in [p.strip().lower() for p in general.get("hidein", "").split(",")],
                displacement=_float(_lower(merged.get("Physics")).get("displacement")),
                loadouts=[n.strip() for n in weapons.get("availableloadouts", "").split(",") if n.strip()],
                variants=variants, source=winner, origin=origin(rel, winner)))
    units.sort(key=lambda u: u.name.lower())
    return units


def _lower(section):
    return {k.lower(): v for k, v in (section or {}).items()}


def _int(text):
    try:
        return int(str(text).strip())
    except (TypeError, ValueError):
        return 0


def _float(text):
    try:
        return float(str(text).strip())
    except (TypeError, ValueError):
        return 0.0


def summary(rules, units, year):
    """Counts for the README and the census command."""
    out = OrderedDict()
    out["units"] = len(units)
    out["by_kind"] = OrderedDict((k, sum(1 for u in units if u.kind == k)) for k in KINDS)
    out["variants"] = sum(len(u.variants) for u in units)
    out["in_no_group"] = sorted(u.name for u in units if not groups_of(rules, u))
    out["undated_units"] = sum(1 for u in units if u.variants and all(years_of(rules, u, v)[0] == 0 for v in u.variants))
    out["what_if"] = sum(1 for u in units if what_if(rules, u))
    out["year"] = year
    out["in_service"] = OrderedDict()
    for group in rules["groups"]:
        members = [u for u in units if in_group(rules, group, u)]
        serving = [u for u in members if not what_if(rules, u) and any(in_service(rules, u, v, year) for v in u.variants)]
        out["in_service"][group["name"]] = [len(serving), len(members)]
    return out


def dump(units):
    """The census as one line a unit, for MNO Runtime's test to read:
    name, kind, roles, civilian, hidden, displacement, loadouts, variants."""
    lines = []
    for u in units:
        rows = "|".join(f"{v.key}~{v.nation}~{v.entry}~{v.exit}" for v in u.variants)
        lines.append("\t".join([u.name, u.kind, ",".join(sorted(u.roles)), "1" if u.civilian else "0",
                                "1" if u.hidden else "0", repr(float(u.displacement)), ",".join(sorted(u.loadouts)), rows]))
    return "\n".join(lines) + "\n"


# ---------------------------------------------------------------- C#

def _cs(text):
    return '"' + str(text).replace("\\", "\\\\").replace('"', '\\"') + '"'


def _cs_list(items):
    return "new string[] { " + ", ".join(_cs(i) for i in items) + " }" if items else "new string[0]"


def what_if_names(rules, units):
    """{mod id: [the names of every unit that comes from it]} for the mods
    the rules name. MNO Runtime carries these names: in the game a unit's
    file can be an MNO copy, which no longer says whose unit it is."""
    out = OrderedDict()
    for mod in (rules.get("what_if") or {}).get("mods", ()):
        out[str(mod["id"])] = sorted((u.name for u in units if str(u.origin) == str(mod["id"])), key=str.lower)
    return out


def csharp(rules, units, source=RULES_FILE):
    """GeneratedForcesData.g.cs: the rules as MNO Runtime reads them, with
    the names of the units of each alternate-history mod (`units` is the
    census)."""
    digest = hashlib.sha256(Path(source).read_bytes()).hexdigest()
    era = rules["era"]
    names = what_if_names(rules, units)
    lines = [
        "// <auto-generated>",
        "// From integration/generated-forces/force-rules.json and the captured mods by",
        "// integration/generated-forces/forces.py csharp.",
        "// Do not edit: change force-rules.json and run the command again (tools/tests/test_generated_forces.py checks).",
        "// </auto-generated>",
        "using System;",
        "",
        "namespace Sest.RuntimeFixes;",
        "",
        "internal static class GeneratedForcesData",
        "{",
        f"\tinternal const string Format = {_cs(rules['format'])};",
        "",
        f"\tinternal const string RulesSha256 = {_cs(digest)};",
        "",
        "\tinternal static ForceRules Rules()",
        "\t{",
        "\t\treturn new ForceRules(",
        f"\t\t\t{_cs_list(rules['never'])},",
        "\t\t\tnew ForceGroup[]",
        "\t\t\t{",
    ]
    for i, g in enumerate(rules["groups"]):
        civilian = {None: "0", True: "1", False: "-1"}[g.get("civilian")]
        low = g.get("min_displacement")
        high = g.get("max_displacement")
        lines.append(f"\t\t\t\tnew ForceGroup({_cs(g['name'])}, {_cs_list(g['kinds'])}, {_cs_list(g['any'])}, "
                     f"{_cs_list(g.get('none', ()))}, {civilian}, {float(low) if low is not None else -1.0}, "
                     f"{float(high) if high is not None else -1.0}, {_cs_list(g.get('not_named', ()))})"
                     + ("," if i + 1 < len(rules["groups"]) else ""))
    lines += [
        "\t\t\t},",
        f"\t\t\t{float(rules.get('same', {}).get('displacement_factor') or 0)},",
        f"\t\t\t{_cs_list(KINDS)}, new int[] {{ " + ", ".join(str(int(era['assumed_service_years'][k])) for k in KINDS) + " },",
        f"\t\t\t{int(era['civilian_service_years'])}, {int(era['undated_from'])},",
        "\t\t\tnew ForceHint[]",
        "\t\t\t{",
    ]
    for i, (pattern, first, last) in enumerate(era["hints"]):
        lines.append(f"\t\t\t\tnew ForceHint({_cs(pattern)}, {int(first)}, {int(last)})"
                     + ("," if i + 1 < len(era["hints"]) else ""))
    lines += ["\t\t\t},", "\t\t\tnew ForceSide[]", "\t\t\t{"]
    sides = list(rules["nations"].items())
    for i, (title, nations) in enumerate(sides):
        lines.append(f"\t\t\t\tnew ForceSide({_cs(title)}, {_cs_list(nations)})" + ("," if i + 1 < len(sides) else ""))
    lines += ["\t\t\t},", "\t\t\tnew ForceWhatIfMod[]", "\t\t\t{"]
    mods = list((rules.get("what_if") or {}).get("mods", ()))
    for i, mod in enumerate(mods):
        lines.append(f"\t\t\t\tnew ForceWhatIfMod({_cs(str(mod['id']))}, {_cs(mod['name'])}, {_cs_list(mod.get('real', ()))}, new string[]")
        lines.append("\t\t\t\t{")
        own = names[str(mod["id"])]
        for start in range(0, len(own), 4):
            row = ", ".join(_cs(n) for n in own[start:start + 4])
            lines.append("\t\t\t\t\t" + row + ("," if start + 4 < len(own) else ""))
        lines.append("\t\t\t\t})" + ("," if i + 1 < len(mods) else ""))
    lines += ["\t\t\t},", f"\t\t\t{_cs_list((rules.get('what_if') or {}).get('units', ()))},", "\t\t\tnew ForceStandIn[]", "\t\t\t{"]
    stand_ins = list(rules.get("stand_ins", ()))
    for i, row in enumerate(stand_ins):
        lines.append(f"\t\t\t\tnew ForceStandIn({_cs(row['use'])}, {_cs_list(row['instead_of'])}, {int(row['years'][0])}, {int(row['years'][1])})"
                     + ("," if i + 1 < len(stand_ins) else ""))
    lines += ["\t\t\t});", "\t}", "}", ""]
    return "\n".join(lines)


# ---------------------------------------------------------------- command line

def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    sub = ap.add_subparsers(dest="cmd", required=True)
    c = sub.add_parser("census", help="who is in which force group")
    c.add_argument("--year", type=int, default=2028)
    c.add_argument("--json", type=Path)
    c.add_argument("--dump", type=Path, help="write every unit, one line each, for MNO Runtime's test")
    e = sub.add_parser("eligible", help="the units a slot would draw from")
    e.add_argument("--kind", choices=KINDS, required=True)
    e.add_argument("--group", required=True, help='group names divided by "|"')
    e.add_argument("--side", default="", help="a side or nation names, divided by commas; empty for any")
    e.add_argument("--year", type=int, default=2028)
    e.add_argument("--loadout", default="")
    e.add_argument("--what-if", action="store_true", help="alternate-history and never-built units too")
    s = sub.add_parser("csharp", help="write GeneratedForcesData.g.cs")
    s.add_argument("--check", action="store_true", help="fail if the committed file differs")
    args = ap.parse_args(argv)
    rules = load_rules()
    units = census()
    if args.cmd == "csharp":
        text = csharp(rules, units)
        if args.check:
            if not DATA_CS.is_file() or DATA_CS.read_text(encoding="utf-8") != text:
                print(f"{DATA_CS.relative_to(ROOT)} is out of step with force-rules.json or the captured mods; "
                      "run forces.py csharp")
                return 1
            return 0
        DATA_CS.write_text(text, encoding="utf-8", newline="\n")
        print(f"wrote {DATA_CS.relative_to(ROOT)}")
        return 0
    if args.cmd == "census":
        report = summary(rules, units, args.year)
        if args.dump:
            args.dump.write_text(dump(units), encoding="utf-8", newline="\n")
        if args.json:
            args.json.write_text(json.dumps(report, indent=1) + "\n", encoding="utf-8")
        print(f"{report['units']} units ({', '.join(f'{v} {k}' for k, v in report['by_kind'].items())}), "
              f"{report['variants']} variants; {report['undated_units']} units give no years; "
              f"{len(report['in_no_group'])} in no group; {report['what_if']} alternate history or never built")
        print(f"in service in {args.year}, of all in the group:")
        for name, (serving, members) in report["in_service"].items():
            print(f"  {name:24} {serving:4} of {members}")
        return 0
    pairs = eligible(rules, units, args.kind, [n for n in args.group.split("|") if n.strip()],
                     side(rules, args.side), args.year, args.loadout, with_what_if=args.what_if)
    for unit in sorted({u.name: u for u, _ in pairs}.values(), key=lambda u: u.name.lower()):
        mine = [v.key for u, v in pairs if u is unit]
        print(f"{unit.name:44} {','.join(unit.roles):28} {unit.source:14} {' '.join(mine)}")
    print(f"{len({u.name for u, _ in pairs})} units, {len(pairs)} variants")
    return 0


if __name__ == "__main__":
    sys.exit(main())
