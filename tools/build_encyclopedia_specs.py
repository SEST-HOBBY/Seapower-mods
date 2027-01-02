#!/usr/bin/env python3
"""Build Gallery/specs.js (window.MNO_SPECS) for the MNO Gallery & Encyclopedia.

Schema v6. Every number is read the way Sea Power reads it: the unit of a
key is fixed by the key (and, for sensors, by the sensor's Kind), never by
the free-text comment beside it. Modders annotate values with their
equivalents ("MaxLaunchRange=65.0 // 120 km", "MaxRange=555.6 // (300 nmi)",
"MaxVelocity=850 // about Mach 1.3"), so a comment that names a unit is
usually describing the OTHER unit, and reading it as the unit of the value
turns a 65 nmi missile into 35 nmi and an 850 kn missile into Mach 850.

  ammunition  [Guidance]    MaxLaunchRange, MinLaunchRange   nautical miles
                            MaxVelocity                      knots
              [Physics]     MaxRange (Type=Projectile)       metres
                            MuzzleVelocity                   metres/second
              [WarheadData] Power                            game power units
              [Guidance]    GuidanceType                     0..10 (table below)
  aircraft    [Performance] or [Physics] (helicopters)
                            Ceiling ft, MaxSpeedAtSeaLevel kn, MachLimit
                            (at 37,000 ft), EmptyMass kg, MaxFuel kg
  vessels     [Physics]     Displacement tons, MaxForwardVelocity kn
  land_units  [Physics]     MaxForwardVelocity kn
  sensors     systems/*.ini, one section per sensor, Kind= decides:
                Radar/ECM/ESM/Visual MaxRange km, Sonar Active/PassiveRange
                km, LaserDesignator MaxRange nm, MaxDetectionRange nm

Files resolve the way the game (and tools/check_alias_bases.py) resolves
them: MNO's per-pack outputs integration/*/SEST_* first (never the
consolidated dist, which is written after this runs), then the Mod Manager
order of data/load-order.tokens.txt, then any other exported mod, then
mods-source/_vanilla/original. Only <kind>/<id>.ini loads; Backup/, Legacy/,
Archived/ subfolders do not. #!alias and #!extend layer onto the next copy
DOWN the order when they name their own path, <kind>_overwrite/ patches are
applied on top, systems/*.ini and language files merge across mods.

    python3 tools/build_encyclopedia_specs.py            # writes SEST_Gallery/Gallery/specs.js
    python3 tools/build_encyclopedia_specs.py --check    # exit 1 if the shipped file is stale

tools/build_all.py runs it after every pack and the combat cost list are
built and before consolidation, so the shipped specs.js describes the build
it ships with.
"""
from __future__ import annotations

import argparse
import csv
import json
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
MODS = ROOT / "mods-source"
VANILLA = MODS / "_vanilla" / "original"
sys.path.insert(0, str(ROOT / "integration" / "mission-seeds"))
sys.path.insert(0, str(ROOT / "integration" / "gallery"))
from refine_civ_traffic import load_order, sest_sources  # noqa: E402
import publish  # noqa: E402

SCHEMA_VERSION = 6
DEFAULT_OUT = ROOT / "integration" / "gallery" / "SEST_Gallery" / "Gallery" / "specs.js"
UNIT_KINDS = ("ammunition", "aircraft", "vessels", "submarines", "land_units")
SIDECARS = ("_variants", "_squadrons")
KN_PER_MACH = 661.5          # sea level, the figure the Gallery charts use
M_PER_NMI = 1852.0
KM_PER_NMI = 1.852
KN_PER_MS = 1.943844

SECTION_RE = re.compile(r"^\s*\[([^\]]*)\]\s*(?:(?:#|//|;).*)?$")
KV_RE = re.compile(r"^\s*([A-Za-z0-9_.\-]+)\s*=\s*(.*)$")
DIRECTIVE_RE = re.compile(r"^#!(alias|extend)\s+(.+?)\s*$", re.I)
NUM_RE = re.compile(r"-?\d+(?:\.\d+)?")

# [General] Type= of a round -> what the Gallery groups it as.
AMMO_KIND = {
    "projectile": "gun", "missile": "missile", "torpedo": "torpedo", "asroc": "torpedo",
    "rbu": "rocket", "aerialrocket": "rocket", "mlrs": "rocket",
    "bomb": "bomb", "airdepthcharge": "bomb", "depthcharge": "bomb",
    "chaff": "countermeasure", "flare": "countermeasure", "noisemaker": "countermeasure",
    "moss": "countermeasure", "decoy": "countermeasure", "sonobuoy": "countermeasure",
    "fueltank": "store", "container": "store", "paratrooper": "store",
}
# Only for a round whose resolved file has no Type= at all.
FALLBACK_KIND = (
    ("countermeasure", re.compile(r"chaff|flare|decoy|noisemaker|nixie|sonobuoy|buoy", re.I)),
    ("store", re.compile(r"(?:^|_)(?:tank|pod|pilot|dummy|rack)(?:_|$)", re.I)),
    ("gun", re.compile(r"(?:^|_)cal_\d|pgu-|(?:^|_)\d+mm(?:_|$)", re.I)),
    ("torpedo", re.compile(r"torp|mk4[468]|mk5[04]|mu90|stingray|a244|yu-\d|ugst|asroc", re.I)),
    ("bomb", re.compile(r"gbu-|jdam|mk8[234]|kab-|fab-|bomb|depth_?charge", re.I)),
    ("rocket", re.compile(r"rocket|hydra|zuni|s-[58]|s-13|s-24|s-25|sneb", re.I)),
)
GUIDANCE = {0: "Unguided", 1: "IR homing", 2: "Semi-active radar", 3: "Active radar",
            4: "Anti-radiation", 5: "Laser homing", 6: "TV homing", 7: "Active sonar",
            8: "Passive sonar", 9: "Wake homing", 10: "Active + passive sonar"}
SENSOR_KIND = {"radar": "Radar", "sonar": "Sonar", "esm": "ESM / RWR", "ecm": "ECM / Jammer",
               "visual": "EO / IRST", "laserdesignator": "Laser Designator", "mad": "MAD"}


# --------------------------------------------------------------------------- files

def providers():
    """[(token, folder)] highest priority first, in refine_civ_traffic.winning_file's order."""
    out, seen = [], set()
    for tok in load_order():
        dirs = [("MNO", p) for p in sest_sources()] if tok.startswith("SEST_") else [(tok, MODS / tok)]
        for t, d in dirs:
            if d.is_dir() and d not in seen:
                out.append((t, d))
                seen.add(d)
    for d in sorted(p for p in MODS.iterdir() if p.is_dir() and p.name[0].isdigit()):
        if d not in seen:
            out.append((d.name, d))
            seen.add(d)
    out.append(("vanilla", VANILLA))
    return out


def _children(d):
    """{lower name: Path} of one folder; Windows paths are case-insensitive."""
    try:
        return {p.name.lower(): p for p in d.iterdir()}
    except OSError:
        return {}


class Files:
    """Every copy of every file this builder reads, per relative path, highest priority first."""

    def __init__(self, roots=None):
        self.order = providers() if roots is None else roots
        self.stack = {}
        for rank, (tok, d) in enumerate(self.order):
            top = _children(d)
            for name, sub in top.items():
                if not sub.is_dir():
                    continue
                if name in UNIT_KINDS or name.endswith("_overwrite") or name in ("systems", "language_en"):
                    for fname, f in _children(sub).items():
                        if f.is_file() and fname.endswith(".ini"):
                            self._add(f"{name}/{fname}", rank, tok, f)
                elif name in ("campaigns", "dynamic_campaigns", "legacy_campaigns", "missions"):
                    for f in sub.rglob("*"):
                        if f.is_file() and f.suffix.lower() in (".ini", ".json"):
                            self._add(f"{name}/{f.relative_to(sub).as_posix().lower()}", rank, tok, f)

    def _add(self, rel, rank, tok, path):
        self.stack.setdefault(rel, []).append((rank, tok, path))

    def winner(self, rel):
        s = self.stack.get(rel.lower())
        return s[0] if s else None

    def paths(self, rel):
        return [p for _, _, p in self.stack.get(rel.lower(), [])]


# --------------------------------------------------------------------------- ini

def clean_value(v):
    """A value without its // comment or a whitespace-led # or ; comment
    ("Ammunition2=usn_mk14      ; ADDED: ..." in mm_ss_longobardo)."""
    v = v.split("//", 1)[0]
    v = re.split(r"\s[#;]", v, 1)[0]
    return v.strip()


_PARSED = {}


def parse_ini(path):
    """(directive or None, {section: {key: value}}), both lower-cased. A
    section header may carry a trailing comment ("[SensorSystem2] #SPS-52"),
    as most vanilla hulls write them; keys before the first header land in "".
    """
    if path in _PARSED:
        return _PARSED[path]
    text = path.read_text(encoding="utf-8-sig", errors="replace")
    directive, secs, cur, meaningful = None, {}, "", False
    for raw in text.splitlines():
        line = raw.strip()
        if not line:
            continue
        if not meaningful:
            m = DIRECTIVE_RE.match(line)
            if m:
                targets = [t.strip().replace("\\", "/").lower() for t in m.group(2).split(",") if t.strip()]
                directive = (m.group(1).lower(), targets)
                meaningful = True
                continue
        if line.startswith(("#", ";", "//")):
            continue
        meaningful = True
        sm = SECTION_RE.match(line)
        if sm:
            cur = sm.group(1).strip().lower()
            secs.setdefault(cur, {})
            continue
        km = KV_RE.match(line)
        if km:
            secs.setdefault(cur, {})[km.group(1).lower()] = clean_value(km.group(2))
    _PARSED[path] = (directive, secs)
    return _PARSED[path]


def overlay(base, patch):
    out = {s: dict(kv) for s, kv in base.items()}
    for s, kv in patch.items():
        out.setdefault(s, {}).update(kv)
    return out


def number(v):
    m = NUM_RE.search(v or "")
    return float(m.group(0)) if m else None


def truthy(v):
    return (v or "").strip().lower() in ("true", "1", "yes")


def field(secs, section_names, key):
    for s in section_names:
        if key in secs.get(s, {}):
            return secs[s][key]
    return None


# --------------------------------------------------------------------------- resolution

class Resolver:
    def __init__(self, files):
        self.files = files
        self.cache = {}
        self.patches = {}
        for rel, stack in files.stack.items():
            folder = rel.split("/", 1)[0]
            if not folder.endswith("_overwrite"):
                continue
            rank, _, path = stack[0]
            directive, secs = parse_ini(path)
            if not directive:
                continue
            for target in directive[1]:
                self.patches.setdefault(target, []).append((rank, rel, secs))

    def sections(self, rel, path=None, depth=0):
        """The unit's sections after #!alias / #!extend layering and overwrite patches."""
        key = (rel, path)
        if key in self.cache:
            return self.cache[key]
        stack = self.files.paths(rel)
        if path is None:
            if not stack:
                return {}
            path = stack[0]
        directive, secs = parse_ini(path)
        if directive and depth < 8:
            target = directive[1][0]
            tstack = self.files.paths(target)
            if path in tstack:
                i = tstack.index(path)
                base = tstack[i + 1] if i + 1 < len(tstack) else None
            else:
                base = tstack[0] if tstack and tstack[0] != path else None
            if base is not None:
                secs = overlay(self.sections(target, base, depth + 1), secs)
        if depth == 0:
            # lowest-priority patch first, so the highest one has the last word
            for _, _, psecs in sorted(self.patches.get(rel, []), key=lambda p: (-p[0], p[1])):
                secs = overlay(secs, psecs)
        self.cache[key] = secs
        return secs


# --------------------------------------------------------------------------- names, sensors

def localized_names(files, unit_ids):
    """{id: display name}. Unit files name a unit in a [<id>] section's
    Default= line; ammunition_names.ini writes <id>=Short,Long,Role,Description.
    Only the first two fields are kept: the descriptions are other authors' prose."""
    names = {}
    for rel in sorted(r for r in files.stack if r.startswith("language_en/")):
        fname = rel.split("/", 1)[1]
        if "names" not in fname or fname.startswith(("loadout_names", "unit_class_names")) or "native" in fname:
            continue
        for rank, _, path in files.stack[rel]:
            cur = None
            for raw in path.read_text(encoding="utf-8-sig", errors="replace").splitlines():
                line = raw.strip()
                if not line or line.startswith(("#", ";", "//")):
                    continue
                sm = SECTION_RE.match(line)
                if sm:
                    cur = sm.group(1).strip().lower()
                    continue
                km = KV_RE.match(line)
                if not km:
                    continue
                k, v = km.group(1).lower(), clean_value(km.group(2))
                if k == "default" and cur in unit_ids:
                    name = v.split(",")[0].strip()
                    uid = cur
                elif k in unit_ids:
                    parts = [p.strip() for p in v.split(",")]
                    name = parts[0]
                    if len(parts) > 1 and parts[1] and parts[1].lower() != parts[0].lower():
                        name += f" \u2014 {parts[1]}"
                    uid = k
                else:
                    continue
                if name and (uid, rank) not in names:
                    names[(uid, rank)] = name
    best = {}
    for (uid, rank), name in names.items():
        if uid not in best or rank < best[uid][0]:
            best[uid] = (rank, name)
    return {uid: name for uid, (_, name) in best.items()}


def km_to_nmi(v):
    return None if v is None else v / KM_PER_NMI


def sensor_records(files):
    """systems/*.ini merge across mods, lowest priority first; a section is a
    sensor when it has Kind=. HideIn=Encyclopedia ones (test rigs) are dropped."""
    merged = {}
    rels = sorted(r for r in files.stack if r.startswith("systems/"))
    layers = []
    for rel in rels:
        for rank, tok, path in files.stack[rel]:
            layers.append((rank, rel, tok, path))
    for rank, rel, tok, path in sorted(layers, key=lambda x: (-x[0], x[1])):
        _, secs = parse_ini(path)
        for name, kv in secs.items():
            if not name:
                continue
            rec = merged.setdefault(name, {"kv": {}, "provider": tok})
            rec["kv"].update(kv)
            rec["provider"] = tok
    out = {}
    for sid, rec in merged.items():
        kv = rec["kv"]
        kind = kv.get("kind", "").strip().lower()
        if kind not in SENSOR_KIND or "encyclopedia" in kv.get("hidein", "").lower():
            continue
        r = {"name": sid, "sensor_type": SENSOR_KIND[kind], "provider": rec["provider"], "mounted_on": []}
        if kind == "sonar":
            rng = max([x for x in (number(kv.get("activerange")), number(kv.get("passiverange"))) if x is not None],
                      default=None)
            rng = km_to_nmi(rng)
        elif kind == "laserdesignator":
            rng = number(kv.get("maxrange"))
        else:
            rng = km_to_nmi(number(kv.get("maxrange")))
        if rng is None and "maxdetectionrange" in kv:
            rng = number(kv.get("maxdetectionrange"))
        if rng is not None and rng > 0:
            r["max_range_nmi"] = round(rng, 1)
        if kv.get("type"):
            r["role"] = kv["type"].split()[0]
        if kv.get("frequency") and kind in ("radar", "ecm", "esm"):
            r["band"] = kv["frequency"]
        ch = number(kv.get("targetchannels"))
        if ch is not None and ch > 0:
            r["channels"] = int(ch)
        if kind == "ecm":
            r["is_ecm"] = True
            jam = number(kv.get("noisejampower"))
            if jam is not None:
                r["jamming"] = round(jam, 1)
        detects = []
        role = kv.get("role", "").strip().lower()
        if role in ("air", "airandsurface"):
            detects.append("Air")
        if role in ("surface", "airandsurface") or kind == "sonar":
            detects.append("Surface")
        if kind in ("sonar", "mad"):
            detects.append("Sub")
        if truthy(kv.get("candetectperiscope")):
            detects.append("Periscope")
        if truthy(kv.get("candetectlandtargets")):
            detects.append("Land")
        if detects:
            r["detects"] = detects
        out[sid] = r
    return out


# --------------------------------------------------------------------------- campaigns, prices

def roster_points(files, unit_ids):
    """{id: [points]} from every loaded player_task_force_roster.ini:
    <id>=<variant or squadron>,...|<points>, in the Allowed* sections only.
    Enemy theatre rosters use the same syntax for |Hide and carry no price."""
    pts = {}
    for rel in sorted(r for r in files.stack if r.startswith("campaigns/") and r.endswith("/player_task_force_roster.ini")):
        _, secs = parse_ini(files.winner(rel)[2])
        for sname, kv in secs.items():
            if not sname.startswith("allowed"):
                continue
            for uid, v in kv.items():
                if uid not in unit_ids or "|" not in v:
                    continue
                tail = v.rsplit("|", 1)[1].strip()
                if re.fullmatch(r"\d+", tail):
                    pts.setdefault(uid, []).append(int(tail))
    return pts


def gco_points(files, unit_ids):
    """{id: [points]} from each of MNO's GCO campaign.json "values": the
    engine's purchase prices (integration/world-sandbox/build_dynamic_campaign.py).
    The Dynamic Campaign Mod's own sample campaigns price units differently
    and are not GCO, so they are not read."""
    pts = {}
    for rel in sorted(r for r in files.stack if re.match(r"(dynamic|legacy)_campaigns/[^/]+/campaign\.json$", r)):
        _, tok, path = files.winner(rel)
        if tok != "MNO":
            continue
        try:
            data = json.loads(path.read_text(encoding="utf-8-sig"))
        except (OSError, json.JSONDecodeError):
            continue
        for uid, v in (data.get("values") or {}).items():
            uid = uid.lower()
            if uid in unit_ids and isinstance(v, (int, float)) and not isinstance(v, bool) and v > 0:
                pts.setdefault(uid, []).append(int(round(v)))
    return pts


def mno_campaign_units(files, unit_ids):
    """Units MNO's own campaigns, missions and GCO campaigns place."""
    found = set()
    for rel, stack in files.stack.items():
        if not rel.startswith(("campaigns/", "dynamic_campaigns/", "legacy_campaigns/", "missions/")):
            continue
        rank, tok, path = stack[0]
        if tok != "MNO":
            continue
        text = path.read_text(encoding="utf-8-sig", errors="replace")
        if rel.endswith(".json"):
            try:
                data = json.loads(text)
            except json.JSONDecodeError:
                continue
            stack_ = [data]
            while stack_:
                o = stack_.pop()
                if isinstance(o, dict):
                    for k, v in o.items():
                        if k.lower() in unit_ids:
                            found.add(k.lower())
                        stack_.append(v)
                elif isinstance(o, list):
                    stack_.extend(o)
                elif isinstance(o, str) and o:
                    tok_ = o.split()[0].split(":")[0].lower()
                    if tok_ in unit_ids:
                        found.add(tok_)
        else:
            for m in re.finditer(r"^\s*(?:Type\s*=\s*([A-Za-z0-9_.\-]+)|([A-Za-z0-9_.\-]+)\s*=)", text, re.M):
                uid = (m.group(1) or m.group(2) or "").lower()
                if uid in unit_ids:
                    found.add(uid)
    return found


def combat_costs():
    costs = {}
    path = ROOT / "docs" / "combat-costs" / "cost-list.csv"
    if path.is_file():
        with path.open(encoding="utf-8-sig", newline="") as f:
            for row in csv.DictReader(f):
                uid = (row.get("id") or "").strip().lower()
                cur, hist = number(row.get("current_usd")), number(row.get("historical_usd"))
                if uid and (cur is not None or hist is not None):
                    costs[uid] = (cur, "Current") if cur is not None else (hist, "Historical")
    return costs


# --------------------------------------------------------------------------- units

AMMO_KEY = re.compile(r"^(?:ammunition\d*|container\d+_ammunition|countermeasure)$")
STATION_KEY = re.compile(r"^station\d+$")
LOADOUT_SECTION = re.compile(r"^weaponsystem\d+([a-z_].*)$")
WEAPON_SECTION = re.compile(r"^weaponsystem\d+$")
SENSOR_SECTION = re.compile(r"^sensorsystem\d+$")


def tokens(v):
    return [t.strip().split(":")[0].strip().lower() for t in re.split(r"[,|]", v or "") if t.strip()]


def weapon_refs(secs):
    """Rounds the unit file loads: Ammunition*/ContainerN_Ammunition/Countermeasure
    keys, and the stores of its loadouts (StationN in [WeaponSystemN<Loadout>]),
    with DateBased_<x> lists expanded wherever they are named. Mount=, Mesh=, ContainerN= and Pilot= name
    models, not rounds, and are not read."""
    datebased = {}
    for kv in secs.values():
        for k, v in kv.items():
            if k.startswith("datebased_"):
                datebased[k] = [t for t in tokens(v) if not NUM_RE.fullmatch(t)]
    refs = set()
    for sname, kv in secs.items():
        loadout = LOADOUT_SECTION.match(sname)
        for k, v in kv.items():
            if AMMO_KEY.match(k):
                found = tokens(v)
            elif loadout and STATION_KEY.match(k):
                found = tokens(v.split("|")[0])
            else:
                continue
            for t in found:
                refs.update(datebased.get(t, [t]))
    return refs


def loadout_display_names(files):
    """{loadout id (lower): display name} from language_en/loadout_names*.ini."""
    out = {}
    for rel in sorted(r for r in files.stack if r.startswith("language_en/loadout_names")):
        for rank, _, path in files.stack[rel]:
            _, secs = parse_ini(path)
            for k, v in secs.get("loadoutnames", {}).items():
                if v and (k not in out or rank < out[k][0]):
                    out[k] = (rank, v)
    return {k: v for k, (_, v) in out.items()}


def loadout_list(secs, display):
    """[(loadout id, name)]: the loadouts the unit offers (AvailableLoadouts=, else its loadout
    sections), by the name the game shows. MNO's own loadouts carry a "SEST"
    build prefix in game; the Gallery is published under MNO's name, so the
    prefix is dropped here rather than tripping publish.leftovers()."""
    listed = field(secs, ("weaponsystems",), "availableloadouts")
    ids = [x.strip() for x in listed.split(",") if x.strip()] if listed else []
    if not ids:
        for sname in secs:
            m = LOADOUT_SECTION.match(sname)
            if m and m.group(1) not in ids:
                ids.append(m.group(1))
    found, names = [], set()
    for lid in ids:
        name = re.sub(r"^SEST[\s_]+", "", display.get(lid.lower(), lid), flags=re.I).strip()
        if name and not publish.leftovers(name) and name not in names:
            names.add(name)
            found.append((lid, name))
    return found


def loadout_stores(secs, lid, ammo_ids):
    """{round id: how many} on the stations of one loadout: what hangs on every
    StationN in [WeaponSystemN<Loadout>]. A DateBased_<x> list is read as its
    last entry, the one a present-day mission gets. Counts are of what the
    station holds: a rack or pod of several rounds is one."""
    latest = {}
    for kv in secs.values():
        for k, v in kv.items():
            if k.startswith("datebased_"):
                rounds = [t for t in tokens(v) if not NUM_RE.fullmatch(t)]
                if rounds:
                    latest[k] = rounds[-1]
    stores = {}
    for sname, kv in secs.items():
        m = LOADOUT_SECTION.match(sname)
        if not m or m.group(1) != lid.lower():
            continue
        for k, v in kv.items():
            found = tokens(v.split("|")[0]) if STATION_KEY.match(k) else []
            for t in found[:1]:
                t = latest.get(t, t)
                if t in ammo_ids:
                    stores[t] = stores.get(t, 0) + 1
    return stores


def ammo_kind(uid, secs):
    t = (field(secs, ("general", ""), "type") or "").strip().lower()
    if t in AMMO_KIND:
        return AMMO_KIND[t]
    if t:
        return "store"
    for kind, rx in FALLBACK_KIND:
        if rx.search(uid):
            return kind
    return "missile" if "guidance" in secs else "store"


def ammo_record(uid, secs, rec):
    kind = ammo_kind(uid, secs)
    rec["ammo_kind"] = kind
    if kind == "gun":
        rng = number(field(secs, ("physics",), "maxrange"))
        if rng and rng > 0:
            rec["max_range_nmi"] = round(rng / M_PER_NMI, 2)
        mv = number(field(secs, ("physics",), "muzzlevelocity"))
        if mv and mv > 0:
            rec["max_speed_kn"] = round(mv * KN_PER_MS, 1)
    else:
        rng = number(field(secs, ("guidance",), "maxlaunchrange"))
        if rng and rng > 0:
            rec["max_range_nmi"] = round(rng, 2)
        mn = number(field(secs, ("guidance",), "minlaunchrange"))
        if mn and mn > 0:
            rec["min_range_nmi"] = round(mn, 2)
        v = number(field(secs, ("guidance",), "maxvelocity"))
        if v and v > 0:
            rec["max_speed_kn"] = round(v, 1)
    if "max_speed_kn" in rec:
        rec["mach_limit"] = round(rec["max_speed_kn"] / KN_PER_MACH, 2)
    power = number(field(secs, ("warheaddata",), "power"))
    if power is not None:
        rec["power"] = round(power, 1)
    g = number(field(secs, ("guidance",), "guidancetype"))
    if g is not None and int(g) in GUIDANCE and kind not in ("gun", "store", "countermeasure"):
        rec["seeker"] = GUIDANCE[int(g)]
    if truthy(field(secs, ("guidance",), "homeonjam")):
        rec["hoj"] = True


def platform_record(folder, secs, rec, display):
    if folder == "aircraft":
        where = ("performance", "physics")
        for key, out, digits in (("ceiling", "ceiling_ft", 0), ("maxspeedatsealevel", "max_speed_kn", 1),
                                 ("machlimit", "mach_limit", 2), ("emptymass", "empty_mass_kg", 0),
                                 ("maxfuel", "max_fuel_kg", 0)):
            v = number(field(secs, where, key))
            if v is not None and v > 0:
                rec[out] = round(v, digits) if digits else int(round(v))
    else:
        v = number(field(secs, ("physics",), "maxforwardvelocity"))
        if v is not None and v > 0:
            rec["max_speed_kn"] = round(v, 1)
        if folder != "land_units":
            d = number(field(secs, ("physics",), "displacement"))
            if d is not None and d > 0:
                rec["displacement_t"] = int(round(d))
    if any(truthy(kv.get("reloadablewithoutmagazine")) for s, kv in secs.items() if WEAPON_SECTION.match(s)):
        rec["reloadable_at_sea"] = True
    loadouts = loadout_list(secs, display)[:12]
    if loadouts:
        rec["loadouts"] = [name for _, name in loadouts]


def safe_name(name, fallback):
    """publish.leftovers() fails the Gallery build on any "SEST" outside a
    lower-case game identifier; fall back to the identifier itself."""
    return fallback if publish.leftovers(name) else name


def points_fields(rec, key, values):
    if values:
        rec[key] = min(values)
        if max(values) != min(values):
            rec[key + "_max"] = max(values)


def build_specs(roots=None):
    files = Files(roots)
    resolver = Resolver(files)
    units = {}
    for rel, stack in files.stack.items():
        folder, _, fname = rel.partition("/")
        if folder not in UNIT_KINDS:
            continue
        uid = fname[:-4]
        if uid.endswith(SIDECARS):
            continue
        # Eight ids name a round and a unit at once (wp_rs26 is a missile in
        # ammunition/ and its launcher in land_units/). The sheet holds one
        # record per id: the round's. Without this rule the folder the disk lists last won, and
        # the gates' build came out different from the committed sheet (found
        # 27 Dec 2026).
        if uid in units and UNIT_KINDS.index(units[uid][0]) < UNIT_KINDS.index(folder):
            continue
        units[uid] = (folder, rel, stack[0][1])
    unit_ids = set(units)
    names = localized_names(files, unit_ids)
    sensors = sensor_records(files)
    tf, gco = roster_points(files, unit_ids), gco_points(files, unit_ids)
    in_campaign = mno_campaign_units(files, unit_ids)
    costs = combat_costs()
    display = loadout_display_names(files)
    ammo_ids = {u for u, (f, _, _) in units.items() if f == "ammunition"}

    resolved = {uid: resolver.sections(rel) for uid, (_, rel, _) in units.items()}
    pod_contents = {uid: weapon_refs(secs) & ammo_ids for uid, secs in resolved.items() if uid in ammo_ids}

    out, carried_by = {}, {}
    for uid in sorted(units):
        folder, rel, provider = units[uid]
        secs = resolved[uid]
        rec = {"folder": folder, "provider": provider}
        if uid in names:
            rec["name"] = safe_name(names[uid], uid)
        if uid in in_campaign:
            rec["in_campaign"] = True
        points_fields(rec, "tf_points", tf.get(uid))
        points_fields(rec, "gco_points", gco.get(uid))
        utype = field(secs, ("general", ""), "unittype") or (field(secs, ("general", ""), "type") if folder == "ammunition" else None)
        if utype:
            rec["unit_type"] = utype
        role = field(secs, ("general",), "role")
        if role:
            rec["role"] = role
        if folder == "ammunition":
            ammo_record(uid, secs, rec)
        else:
            platform_record(folder, secs, rec, display)
            if folder == "aircraft" and "loadouts" in rec:
                # What hangs in each of rec["loadouts"], in the same order.
                fits = [loadout_stores(secs, lid, ammo_ids) for lid, _ in loadout_list(secs, display)[:12]]
                if any(fits):
                    rec["fits"] = fits
            refs = weapon_refs(secs) & ammo_ids
            for r in list(refs):
                refs |= pod_contents.get(r, set())
            if refs:
                rec["weapons"] = sorted(refs)
                for r in refs:
                    carried_by.setdefault(r, set()).add(uid)
            mounted = sorted({secs[s].get("systemname", "").lower() for s in secs if SENSOR_SECTION.match(s)} & set(sensors))
            if mounted:
                rec["sensors"] = mounted[:24]
                for s in mounted:
                    sensors[s]["mounted_on"].append(uid)
        if uid in costs:
            rec["cost_usd"], rec["cost_year"] = costs[uid]
        out[uid] = rec
    for r, carriers in carried_by.items():
        out[r]["carried_by"] = sorted(carriers)[:32]
    for sid, s in sensors.items():
        s["name"] = safe_name(s["name"], sid)
        s["mounted_on"] = sorted(set(s["mounted_on"]))[:48]
    return {
        "schema_version": SCHEMA_VERSION,
        "generated_by": "tools/build_encyclopedia_specs.py",
        "unit_count": len(out),
        "sensor_count": len(sensors),
        "campaign_unit_count": sum(1 for r in out.values() if r.get("in_campaign")),
        "tf_priced_count": sum(1 for r in out.values() if "tf_points" in r),
        "gco_priced_count": sum(1 for r in out.values() if "gco_points" in r),
        "units": out,
        "sensors": sensors,
    }


def render(payload):
    text = "window.MNO_SPECS=" + json.dumps(payload, ensure_ascii=False, sort_keys=True,
                                            separators=(",", ":")) + ";\n"
    return publish.publish_text(text)


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--out", type=Path, default=DEFAULT_OUT)
    ap.add_argument("--json", type=Path, help="also write the bare JSON here (not shipped)")
    ap.add_argument("--check", action="store_true", help="exit 1 if --out is not what this build writes")
    a = ap.parse_args()
    payload = build_specs()
    text = render(payload)
    left = publish.leftovers(text)
    if left:
        sys.exit(f"specs.js: {len(left)} SEST mention(s) the Gallery build would reject, e.g. {left[:3]}")
    data = text.encode("utf-8")
    if a.check:
        same = a.out.is_file() and a.out.read_bytes() == data
        print(f"{a.out}: {'up to date' if same else 'STALE - run tools/build_encyclopedia_specs.py'}")
        sys.exit(0 if same else 1)
    a.out.parent.mkdir(parents=True, exist_ok=True)
    a.out.write_bytes(data)          # bytes: no CRLF on Windows, so the committed file is stable
    if a.json:
        a.json.write_bytes(json.dumps(payload, ensure_ascii=False, sort_keys=True, indent=1).encode("utf-8"))
    print(f"wrote {a.out} ({payload['unit_count']} units, {payload['sensor_count']} sensors, "
          f"{payload['tf_priced_count']} Task Force prices, {payload['gco_priced_count']} GCO prices)")


if __name__ == "__main__":
    main()
