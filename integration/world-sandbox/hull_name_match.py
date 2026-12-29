#!/usr/bin/env python3
"""Named ships of Global Command Operations, matched to the hulls the game has.

Dynamic Campaign Mod (1.0.6) gives a ship its own hull number and emblem only
when the name a force gives it is one of the unit's variants that is in service
in the campaign's year. Any other name sails as the class's default hull under
that name and is logged at every start:

    campaign.json names 83 ships the game has no hull of (...)

Most of those were the right ship written another way: "DD-115 Akizuki" where
the game says "Akizuki DD-115", "DDG-174 Kirishima" for "Kirishima DDG-174",
"Vasily Bykov (368)" for "Vasily Bykov 368". This module models the mod's
matching rule (CampaignDefinition.ShipNamed, UnitCatalog.Hulls) and

  * rewrites such a name to the game's own spelling, so the ship gets its hull;
  * lists every name that still has no hull as a deliberate stand-in, which is
    the mod's own way to say so: "standIns" in campaign.json for surface
    forces, and a class's names in hull_names.json for the rest.

Nothing is renamed to a different ship. A name is only respelled when the
game's variant is the same ship: the same hull number, or the same name words
where neither side gives a number.
"""
from __future__ import annotations

import collections
import re
import unicodedata
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]

SPEC = re.compile(r"^(?P<uid>\S+)(?: x(?P<n>\d+))?(?: named (?P<names>.+))?$")
# Ship prefixes that are not part of the name (never a hull type or number).
PREFIXES = {"uss", "usns", "hmas", "hms", "hmcs", "hmnzs", "js", "ins", "roks", "hs", "knm",
            "brp", "sas", "nns", "kns", "plan", "plans", "rfs", "fs", "its", "tcg", "sps"}

_name_sections = None


def _read(path):
    return path.read_text(encoding="utf-8", errors="replace").replace("\r\n", "\n")


def _bp():
    import sys
    sys.path.insert(0, str(ROOT / "integration/campaign"))
    import build_pack
    return build_pack


def _sections(path):
    out, sec = {}, None
    for line in _read(path).splitlines():
        line = line.strip()
        m = re.match(r"^\[([^\]]+)\]", line)
        if m:
            sec = m.group(1).strip()
            out.setdefault(sec, {})
            continue
        m = re.match(r"^(Variant\d+)\s*=\s*(.*)$", line)
        if sec and m:
            out[sec][m.group(1)] = m.group(2).split("//")[0]
    return out


def _names_for(uid, variants_file):
    """The English name lines of a unit: from the mod that owns the winning
    variants file, else from any mod that names the unit. Two mods can ship
    one unit id with different variant lists; mixing their name lines would
    pair a name with another mod's hull."""
    global _name_sections
    if _name_sections is None:
        _name_sections = {}
    own = variants_file.parent.parent / "language_en" / "vessel_names.ini"
    files = [own] + sorted(ROOT.glob("mods-source/*/language_en/vessel_names.ini")) + \
        sorted(ROOT.glob("mods-source/_vanilla/*/language_en/vessel_names.ini")) + \
        sorted(ROOT.glob("integration/*/SEST_*/language_en/vessel_names.ini"))
    for f in files:
        if not f.is_file():
            continue
        if f not in _name_sections:
            _name_sections[f] = _sections(f)
        if _name_sections[f].get(uid):
            return _name_sections[f][uid]
    return {}


def variants(uid):
    """[(key, full name, short name, nation, entry year, exit year)] in file
    order, and the Default variant's nation. Empty when the repository has no
    variants file for the unit."""
    f = _bp().winning(f"vessels/{uid}_variants.ini")
    if f is None:
        return [], ""
    sections, order, sec = {}, [], None
    for line in _read(f).splitlines():
        line = line.split("#")[0].strip() if not line.lstrip().startswith("[") else line.strip()
        m = re.match(r"^\[([^\]]+)\]", line)
        if m:
            sec = m.group(1).strip()
            sections[sec] = {}
            order.append(sec)
            continue
        if sec and "=" in line:
            k, v = line.split("=", 1)
            sections[sec][k.strip()] = v.strip()
    default_nation = sections.get("Default", {}).get("Nation", "")
    names = _names_for(uid, f)
    out = []
    for key in order:
        if not re.match(r"^Variant\d+$", key):
            continue
        parts = [p.strip() for p in names.get(key, "").split(",")]
        full = parts[0] if parts and parts[0] else ""
        if not full:
            continue                    # the mod drops a variant with no name
        short = parts[1] if len(parts) > 1 and parts[1] else full
        entry, _, leave = sections[key].get("ServiceDate", "").partition("|")
        out.append((key, full, short, sections[key].get("Nation", ""),
                    int(entry) if entry.strip().isdigit() else 0,
                    int(leave) if leave.strip().isdigit() else 0))
    return out, default_nation


def game_hulls(uid, year):
    """The hulls Dynamic Campaign Mod offers for a unit in a year
    (UnitCatalog.Hulls): the default nation's variants, those in service when
    any is, one per name."""
    rows, nation = variants(uid)
    rows = [r for r in rows if not (r[3] and nation) or r[3] == nation]

    def in_service(r):
        return (r[4] <= 0 or r[4] <= year) and (r[5] <= 0 or r[5] >= year)
    if any(in_service(r) for r in rows):
        rows = [r for r in rows if in_service(r)]
    seen, out = set(), []
    for r in rows:
        if r[1] not in seen:
            seen.add(r[1])
            out.append(r)
    return out


def ship_named(full, short, name):
    """CampaignDefinition.ShipNamed: the whole name, the short name, the name
    without its last word, or the name without its first word."""
    want = name.strip().lower()
    full = (full or "")

    def same(a):
        return (a or "").strip().lower() == want
    if same(full) or same(short):
        return True
    last, first = full.rfind(" "), full.find(" ")
    if last > 0 and same(full[:last]):
        return True
    return first > 0 and same(full[first + 1:])


def _fold(text):
    text = unicodedata.normalize("NFKD", text)
    return "".join(c for c in text if not unicodedata.combining(c)).lower()


PENNANT = re.compile(r"^[A-Za-z]{0,4}[- ]?\d+$")


def _tokens(name):
    """(name words, hull numbers) of a ship name, however it is laid out:
    "DDG-174 Kirishima", "Kirishima DDG-174" and "(F33) Nilgiri" give the same
    pair as their plain forms. A bracket that is not a pennant - "(MH-60R)",
    "(Amphibious)" - describes a fit, not the ship, and is left out."""
    name = re.sub(r"\(([^)]*)\)",
                  lambda m: m.group(0) if PENNANT.match(m.group(1).strip()) else " ", name)
    words = [w for w in re.split(r"[^a-z0-9]+", _fold(name).replace("'", "").replace("\u00b4", ""))
             if w]
    numbers, letters = set(), []
    for w in words:
        if w.isdigit():
            numbers.add(w.lstrip("0") or "0")
            continue
        if w in PREFIXES:
            continue
        m = re.match(r"^([a-z]{1,4})(\d+)$", w)          # CV17, P3124, S181
        if m:
            numbers.add(m.group(2).lstrip("0") or "0")
            continue
        letters.append(w)
    return letters, numbers


TYPE_WORDS = re.compile(r"^(cvn?|ddgh?|ddh?|dd|ffgh?|ffh|ffm|ff|cg|lhd|lha|lpd|ssn?|ssk|ssgn?|"
                        r"aoe|ao|t|pcc|ps|ptg|bpk|mrk|l|f|d|p|s|a|b|k|hq|gs|pn)$")


def _words(name):
    letters, numbers = _tokens(name)
    return [w for w in letters if not TYPE_WORDS.match(w)], numbers


def same_ship(game_name, wanted, numbers=True):
    """True when the two names are one ship written two ways. The words of the
    name must agree once hull type letters are set aside. With `numbers`, the
    hull numbers must agree too where both names give one: every number of
    one name is in the other ("Yuan Zheng 64 Hao" and "Yuan Zheng 64 Hao
    (364)")."""
    gw, gd = _words(game_name)
    ww, wd = _words(wanted)
    if not gw or not ww or sorted(gw) != sorted(ww):
        return False
    return not numbers or not (gd and wd) or gd <= wd or wd <= gd


def near_ship(game_name, wanted):
    """The same hull number and almost the same name: one ship romanised two
    ways ("Oumi" and "Omi", AOE-426)."""
    import difflib
    gw, gd = _words(game_name)
    ww, wd = _words(wanted)
    if not gd or gd != wd or not gw or not ww:
        return False
    return difflib.SequenceMatcher(None, " ".join(gw), " ".join(ww)).ratio() >= 0.8


def canonical(uid, name, year, taken=()):
    """(the game's own spelling, True) when the unit has that ship in service;
    (name, False) when it has not. `taken` holds variant keys already used on
    this side: the mod gives each hull to one ship."""
    hulls = [h for h in game_hulls(uid, year) if h[0] not in taken]
    for h in hulls:
        if ship_named(h[1], h[2], name):
            return name, h[0]
    for h in hulls:
        if same_ship(h[1], name):
            return h[1], h[0]
    # The same name words with another number: the register's pennant and the
    # mod's differ (a renumbered ship, or a typing slip). One hull of the class
    # may carry those words, or it is not a match.
    by_words = [h for h in hulls if same_ship(h[1], name, numbers=False)]
    if len({h[1] for h in by_words}) == 1:
        return by_words[0][1], by_words[0][0]
    near = [h for h in hulls if near_ship(h[1], name)]
    if len(near) == 1:
        return near[0][1], near[0][0]
    return name, None


def apply(campaign):
    """Respell the named ships of every force, then declare the rest.

    Returns (campaign, hull_names or None, report). `report` lists what was
    respelled and what stays a stand-in, for the conversion record and tests.
    """
    year = int(str(campaign["start"])[:4])
    taken = collections.defaultdict(set)              # (side, uid) -> variant keys
    respelled, stand_in = [], []
    surface, other = [], collections.OrderedDict()
    # First the names that already match, so a respelling never takes a hull
    # another force names outright (the mod matches in force order too).
    pending = []
    for force in campaign.get("forces", []):
        for i, unit in enumerate(force.get("units", [])):
            m = SPEC.match(unit)
            if not m or not m.group("names"):
                continue
            uid, names = m.group("uid"), m.group("names").split("; ")
            for j, n in enumerate(names):
                key = None
                for h in game_hulls(uid, year):
                    if h[0] not in taken[(force["side"], uid)] and ship_named(h[1], h[2], n):
                        key = h[0]
                        break
                if key:
                    taken[(force["side"], uid)].add(key)
                else:
                    pending.append((force, i, j))
    for force, i, j in pending:
        m = SPEC.match(force["units"][i])
        uid, names = m.group("uid"), m.group("names").split("; ")
        old = names[j]
        new, key = canonical(uid, old, year, taken[(force["side"], uid)])
        if key:
            taken[(force["side"], uid)].add(key)
            names[j] = new
            count = f" x{m.group('n')}" if m.group("n") else ""
            force["units"][i] = f"{uid}{count} named {'; '.join(names)}"
            respelled.append({"unit": uid, "from": old, "to": new, "force": force["name"]})
            continue
        stand_in.append({"unit": uid, "name": old, "force": force["name"],
                         "type": force.get("type", "Surface")})
        if force.get("type", "Surface") == "Surface":
            entry = f"{uid} named {old}"
            if entry not in surface:
                surface.append(entry)
        else:
            nation = force.get("nation") or _side_nation(campaign, force["side"])
            cls = other.setdefault(uid, {"nation": nation, "names": []})
            if old not in cls["names"]:
                cls["names"].append(old)
    if surface:
        campaign["standIns"] = surface
    else:
        campaign.pop("standIns", None)
    hull_names = {"year": year, "classes": other} if other else None
    return campaign, hull_names, {"respelled": respelled, "standIns": stand_in}


def _side_nation(campaign, side_id):
    for side in campaign.get("sides", []):
        if side.get("id") == side_id:
            nations = side.get("nations") or []
            return side.get("nation") or (nations[0] if nations else "")
    return ""


def unmatched(campaign):
    """Named ships the mod would log: no hull of that name in service, and not
    declared in "standIns" (hull_names.json is checked by the caller)."""
    year = int(str(campaign["start"])[:4])
    declared = {s.lower() for s in campaign.get("standIns", [])}
    taken = collections.defaultdict(set)
    out = []
    for force in campaign.get("forces", []):
        for unit in force.get("units", []):
            m = SPEC.match(unit)
            if not m or not m.group("names"):
                continue
            uid = m.group("uid")
            for n in m.group("names").split("; "):
                key = None
                for h in game_hulls(uid, year):
                    if h[0] not in taken[(force["side"], uid)] and ship_named(h[1], h[2], n):
                        key = h[0]
                        break
                if key:
                    taken[(force["side"], uid)].add(key)
                elif f"{uid} named {n}".lower() not in declared:
                    out.append((uid, n, force["name"], force.get("type", "Surface")))
    return out
