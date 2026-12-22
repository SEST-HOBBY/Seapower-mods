#!/usr/bin/env python3
"""Watch MNO's Required Items for removals, renames and updates.

MNO ships no other author's unit: a campaign that names ins_d63 counts on
Euromod's Modern India Navy still having vessels/ins_d63.ini on the player's
PC. On 17 Dec 2026 two Required Items moved under the released 1.0.1. The
AVIC HARBIN Z-21 item (3774746803) left the Workshop, and Modern India Navy
renamed four ships. Campaigns stopped starting, and a player's bug report was
the first anyone heard of it. Nothing compared the live Workshop with what the
campaigns name. This does.

It works in three places, and each one needs only what it has:

  index    (the repository) writes data/workshop-watch.json: the Required Items
           MNO's Workshop page lists, and every unit MNO's shipped missions,
           rosters, world campaigns and unit stubs name, with the Required
           Item that supplied it when mods-source was captured. Rerun after a
           capture take-in or a campaign rebuild; tools/tests checks it is
           current.

  check    (any PC with the game) reads the installed Workshop folder,
           steamapps/workshop/content/1286220, read-only, and reports
             MISSING   a Required Item whose folder is gone,
             BROKEN    a unit a campaign names that no installed item defines
                       any more (with the nearest name the supplier now has,
                       and, when the unit was captured in mods-source, the
                       installed unit whose file says most of the same thing:
                       a rename found by content, not by name, with the
                       #!alias stub that would let MNO follow it),
             MOVED     a unit that is still defined, but by another item,
             UPDATED   an item whose text files changed since the capture
                       (data/mod-fingerprints.json; the same hash as
                       tools/fingerprint_mods.py and export-mod-configs.ps1).
           Exit code 1 on MISSING or BROKEN.

  online   (anywhere with web access) asks Steam which Required Items still
           exist and which changed since a date. With api.steampowered.com
           (a PC or a GitHub runner) it uses GetPublishedFileDetails, which
           needs no key. Without it, --source community reads the MNO
           collection page once (every item that still exists is listed) and
           the Workshop's "last updated" browse pages until they pass --since.
           Exit code 1 when an item is gone, hidden or banned.

  subscriptions (the PC, read-only) compares what this Steam account is
           subscribed to (steamapps/workshop/appworkshop_1286220.acf), what is
           on disk and what the game's Mod Manager has ticked (usersettings.ini
           [LoadOrder]) with MNO's Required Items, and sorts every item into
             MISSING     a Required Item this account is not subscribed to,
             OFF         a Required Item that is subscribed but not ticked,
             MISSING FOR OTHER MODS  not subscribed, but another subscribed
                         mod lists it among its Steam Required Items,
             NEEDED BY OTHER MODS    outside MNO (or retired by MNO), but
                         another subscribed mod requires it: keep it,
             RETIRED     an item MNO no longer uses (data/workshop-retired.json)
                         and no other subscribed mod requires: safe to
                         unsubscribe,
             EXTRA ON    an item outside MNO that loads with it (ticked),
             EXTRA OFF   an item outside MNO, downloaded but not ticked,
             KEPT        an extra the owner keeps on purpose (--keep),
             LEFTOVER    a folder Steam no longer manages (unsubscribed but
                         still on disk, or not a Workshop id),
             NOT ON DISK a subscription Steam has not downloaded.
           Every subscribed item outside MNO has its Required Items read
           from its Steam page (steamcommunity.com), so an item another mod
           needs is never called removable; with --offline, or a page that
           cannot be read, the report says nothing was checked.
           It prints the Workshop links to act on and changes nothing: Steam
           unsubscribes, and Mod Manager ticks. Exit code 1 on MISSING or OFF.

    python3 tools/workshop_watch.py index
    python3 tools/workshop_watch.py index --check          # is the index current?
    python3 tools/workshop_watch.py check --workshop "C:/Program Files (x86)/Steam/steamapps/workshop/content/1286220"
    python3 tools/workshop_watch.py online --since 2026-12-18
    python3 tools/workshop_watch.py online --source community
    python3 tools/workshop_watch.py subscriptions --steam "C:/Program Files (x86)/Steam" \
        --usersettings "%USERPROFILE%/AppData/LocalLow/Triassic Games/Sea Power/usersettings.ini"

Only the standard library is used, so the same file runs on the owner's PC,
in a GitHub Actions runner and here. Nothing is ever written outside the
repository's data/ folder, and the Workshop folder is only read.
"""
import argparse
import difflib
import hashlib
import html
import json
import re
import sys
import time
import urllib.parse
import urllib.request
from datetime import datetime, timezone
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
INDEX = ROOT / "data" / "workshop-watch.json"
# Steam's own titles as last seen (MNO's REQUIRED-MODS.txt uses curated names,
# so a title change is only news against what Steam said before).
STEAM_TITLES = ROOT / "data" / "workshop-steam-titles.json"
# Items MNO once required or shipped beside and no longer uses.
RETIRED = ROOT / "data" / "workshop-retired.json"
KEEP = ROOT / "data" / "workshop-keep.txt"  # extras kept on purpose on the owner's PC
FINGERPRINTS = ROOT / "data" / "mod-fingerprints.json"
DIST = ROOT / "integration" / "dist" / "SEST_Integration"
OVERRIDES = ROOT / "integration" / "edition" / "overrides"
MODS = ROOT / "mods-source"

FORMAT = "mno-workshop-watch/1"
APP_ID = "1286220"
MNO_ITEM = "3849057685"
MNO_LOADER = "3857664985"
KEEL = "3835527459"
COLLECTION = "3812390790"
UNIT_DIRS = ("aircraft", "vessels", "submarines", "land_units", "biologic")
# Folders whose files a reference can name. A store on a pylon (Station<N>=)
# and a weapon a stat stub extends live in ammunition/.
INDEXED_DIRS = UNIT_DIRS + ("ammunition",)
STATION = re.compile(r"^Station\d+=([^|,\s]+)", re.M)

# Must match tools/fingerprint_mods.py (and $TextExtensions / $MaxFileBytes in
# tools/export-mod-configs.ps1); test_workshop_watch.py holds them together.
FP_EXTS = {".ini", ".txt", ".json", ".cfg", ".xml", ".md", ".yaml", ".yml", ".csv"}
FP_MAX_BYTES = 2 * 1024 * 1024
FP_RUNTIME_FILES = {"helicopterdoorgunnerreport.txt"}

UNIT_SECTION = re.compile(r"^\[(?:Taskforce\d+|Neutral)"
                          r"(?:Vessel|Submarine|Aircraft|Helicopter|LandUnit|Biologic)\d+\]$")
REQUIRED_ROW = re.compile(r"^(\d{9,11})\s{2,}(.+?)\s{2,}(.+?)\s*$")
UNIT_ID = re.compile(r"^[A-Za-z0-9][A-Za-z0-9_\-\.]*$")


# --------------------------------------------------------------------- shared

def fingerprint(mod_dir):
    """(sha256, files) of a mod's text files: tools/fingerprint_mods.py's hash."""
    parts = []
    for f in sorted(mod_dir.rglob("*")):
        if not f.is_file() or f.suffix.lower() not in FP_EXTS:
            continue
        if f.name.lower() in FP_RUNTIME_FILES:
            continue
        if f.stat().st_size > FP_MAX_BYTES:
            continue
        rel = f.relative_to(mod_dir).as_posix().lower()
        parts.append(f"{rel}:{hashlib.sha256(f.read_bytes()).hexdigest()}")
    if not parts:
        return None, 0
    return hashlib.sha256("\n".join(sorted(parts)).encode("utf-8")).hexdigest(), len(parts)


def read_required(path):
    """[(id, supplies, title)] from a REQUIRED-MODS.txt in the 1.0 layout."""
    rows = []
    for line in path.read_text(encoding="utf-8-sig").splitlines():
        m = REQUIRED_ROW.match(line)
        if m:
            rows.append((m.group(1), m.group(2).strip(), m.group(3).strip()))
    return rows


def unit_index(mod_root):
    """{'vessels/ins_d63': 'vessels/ins_d63.ini'} for one mod folder, lower-cased keys.

    Only the unit folders and ammunition/ at the mod's root count: that is
    where the game looks. Unit stubs (#!extend, *_variants.ini) are not units.
    """
    out = {}
    for kind in INDEXED_DIRS:
        d = None
        for child in (mod_root.iterdir() if mod_root.is_dir() else ()):
            if child.is_dir() and child.name.lower() == kind:
                d = child
                break
        if d is None:
            continue
        for f in d.iterdir():
            n = f.name.lower()
            if f.is_file() and n.endswith(".ini") and not n.endswith("_variants.ini") \
                    and not n.endswith("_loadouts.ini"):
                out[f"{kind}/{n[:-4]}"] = f"{kind}/{f.name}"
    return out


# ---------------------------------------------------------------------- index

def _unit_refs_in_mission(text):
    refs = []
    in_unit = False
    for raw in text.splitlines():
        line = raw.strip()
        if line.startswith("["):
            in_unit = bool(UNIT_SECTION.match(line))
            continue
        if in_unit and line.startswith("Type="):
            v = line[5:].strip()
            if UNIT_ID.match(v):
                refs.append(v)
    return refs


def _unit_refs_in_roster(text):
    refs = []
    for raw in text.splitlines():
        line = raw.strip()
        if not line or line[0] in ";#[" or "=" not in line:
            continue
        key = line.split("=", 1)[0].strip()
        if UNIT_ID.match(key):
            refs.append(key)
    return refs


def _unit_refs_in_dcm(obj, out):
    """Every 'unit' string and 'units' list entry in a DCM campaign.json."""
    if isinstance(obj, dict):
        for k, v in obj.items():
            if k == "unit" and isinstance(v, str):
                out.append(v.split()[0] if v.split() else v)
            elif k == "units" and isinstance(v, list):
                for e in v:
                    if isinstance(e, str) and e.split():
                        out.append(e.split()[0])
                    else:
                        _unit_refs_in_dcm(e, out)
            else:
                _unit_refs_in_dcm(v, out)
    elif isinstance(obj, list):
        for e in obj:
            _unit_refs_in_dcm(e, out)


def shipped_references(dist=DIST, overrides=OVERRIDES):
    """{unit_id: set(relative file that names it)} over what MNO ships.

    Edition overrides replace dist files at the same path, so a path present in
    both is read from the override.
    """
    files = {}
    for base in (dist, overrides):
        if not base.is_dir():
            continue
        for f in base.rglob("*"):
            if f.is_file():
                files[f.relative_to(base).as_posix()] = f
    refs = {}

    def add(uid, rel):
        refs.setdefault(uid, set()).add(rel)

    for rel, f in sorted(files.items()):
        low = rel.lower()
        name = f.name.lower()
        if low.endswith(".ini") and (low.startswith("campaigns/") or low.startswith("missions/")
                                     or low.startswith("legacy_campaigns/")):
            text = f.read_text(encoding="utf-8", errors="replace")
            if name.endswith("_roster.ini"):
                for u in _unit_refs_in_roster(text):
                    add(u, rel)
            else:
                for u in _unit_refs_in_mission(text):
                    add(u, rel)
        elif low.startswith("dynamic_campaigns/") and name == "campaign.json":
            try:
                data = json.loads(f.read_text(encoding="utf-8-sig"))
            except ValueError:
                continue
            found = []
            _unit_refs_in_dcm(data, found)
            for u in found:
                if UNIT_ID.match(u):
                    add(u, rel)
        elif low.endswith(".ini") and low.split("/", 1)[0] in (
                UNIT_DIRS + tuple(d + "_overwrite" for d in INDEXED_DIRS)):
            text = f.read_text(encoding="utf-8", errors="replace")
            first = text.lstrip().split("\n", 1)[0].strip()
            # A #!extend stub names the file it extends: "#!extend aircraft/x.ini".
            if first.lower().startswith("#!extend "):
                target = first.split(None, 1)[1].strip().replace("\\", "/")
                kind = target.split("/", 1)[0].lower()
                if kind in INDEXED_DIRS and target.lower().endswith(".ini"):
                    add(f"{kind}/{Path(target).stem}", rel)
            for store in STATION.findall(text):
                if UNIT_ID.match(store):
                    add(f"ammunition/{store}", rel)
    return refs


def supplier_at_capture(uid, order, mods=MODS):
    """(kind, supplier, mno_copy) for <uid> at capture time, or None.

    supplier is the highest Required Item in load order that defines the unit
    in mods-source, else 'vanilla', else 'MNO' (a unit only MNO defines).
    mno_copy says MNO also ships its own copy of the unit file (one of the
    author files MNO edits), which outranks the author's: a rename upstream
    then leaves MNO's copy working, but drawing on a folder that may move.
    None when nothing defines it (an id the scan picked up that is no unit).
    """
    kinds = UNIT_DIRS
    if "/" in uid:
        kind0, uid = uid.split("/", 1)
        kinds = (kind0,)

    def find(base):
        if not base.is_dir():
            return None
        idx = _UNIT_CACHE.get(base)
        if idx is None:
            idx = _UNIT_CACHE[base] = unit_index(base)
        for kind in kinds:
            if f"{kind}/{uid.lower()}" in idx:
                return kind
        return None

    own = find(DIST)
    for token in order:
        if token.startswith("SEST_") or not token[:1].isdigit():
            continue
        kind = find(mods / token)
        if kind:
            return kind, token, bool(own)
    kind = find(mods / "_vanilla" / "original")
    if kind:
        return kind, "vanilla", bool(own)
    if own:
        return own, "MNO", True
    return None


_UNIT_CACHE = {}


def build_index():
    required = read_required(OVERRIDES / "REQUIRED-MODS.txt")
    order = [l.strip() for l in (ROOT / "data" / "load-order.tokens.txt").read_text(
        encoding="utf-8").splitlines() if l.strip() and not l.startswith("#")]
    req_ids = [r[0] for r in required]
    # Required Items first in their load-order rank, then any other exported mod.
    ranked = [t for t in order if t in req_ids] + [t for t in req_ids if t not in order]
    refs = shipped_references()
    units = {}
    used_by = {}
    unresolved = 0
    for uid in sorted(refs, key=str.lower):
        hit = supplier_at_capture(uid, ranked)
        if hit is None:
            unresolved += 1
            continue
        kind, supplier, mno_copy = hit
        if supplier in ("MNO", "vanilla"):
            continue
        name = uid.split("/", 1)[-1]
        # One unit is named two ways: bare by a mission or a campaign, and with
        # its folder by a patch ("#!extend vessels/x.ini"). One entry, every
        # use: the patch's entry used to replace the missions' (a hull with a
        # reload or cross-deck patch showed as used by that one file).
        used_by.setdefault(f"{kind}/{name.lower()}", set()).update(refs[uid])
        used = sorted(used_by[f"{kind}/{name.lower()}"])
        units[f"{kind}/{name.lower()}"] = {
            "unit": name,
            "supplier": supplier,
            "mno_copy": mno_copy,
            "uses": len(used),
            "examples": used[:2],
        }
    titles = {r[0]: r[2] for r in required}
    return {
        "format": FORMAT,
        "_comment": "Generated by tools/workshop_watch.py index from the shipped MNO files "
                    "(dist + edition overrides) and mods-source. Regenerate after a capture "
                    "take-in or a campaign rebuild.",
        "app": APP_ID,
        "mno_item": MNO_ITEM,
        "collection": COLLECTION,
        "loaders": {MNO_LOADER: "MNO Loader", KEEL: "Keel - Sea Power Mod Loader"},
        "required": [{"id": r[0], "supplies": r[1], "title": r[2]} for r in required],
        "units": units,
        "stats": {
            "required_items": len(required),
            "units_named": len(refs),
            "units_from_required_items": len(units),
            "names_that_are_not_units": unresolved,
            "suppliers": len({u["supplier"] for u in units.values()}),
        },
        "titles": titles,
    }


def cmd_index(args):
    data = build_index()
    text = json.dumps(data, indent=1, ensure_ascii=False, sort_keys=False) + "\n"
    if args.check:
        if not INDEX.is_file() or INDEX.read_text(encoding="utf-8") != text:
            print(f"{INDEX.relative_to(ROOT)} is stale: run python3 tools/workshop_watch.py index")
            return 1
        print(f"{INDEX.relative_to(ROOT)} is current ({data['stats']['units_from_required_items']} units, "
              f"{data['stats']['required_items']} Required Items)")
        return 0
    INDEX.write_text(text, encoding="utf-8")
    s = data["stats"]
    print(f"wrote {INDEX.relative_to(ROOT)}: {s['required_items']} Required Items, "
          f"{s['units_from_required_items']} units from {s['suppliers']} of them "
          f"({s['units_named']} names scanned, {s['names_that_are_not_units']} not units)")
    return 0


# ---------------------------------------------------------------------- check

def load_index(path=None):
    p = Path(path) if path else INDEX
    data = json.loads(p.read_text(encoding="utf-8"))
    if data.get("format") != FORMAT:
        sys.exit(f"{p}: format {data.get('format')!r}, expected {FORMAT}")
    return data


# A rename found by content: the share of a unit file's lines (section names
# and key=value pairs, comments and spacing dropped) that the candidate file
# has too. An author who renames a unit keeps its data. Sister ships often
# share all of it (242 of 597 units in six big mods have a sibling at 80% or
# more, many at 100%: hull-number variants), so only NEW names count: a unit
# the item did not have when mods-source was captured, and no unit MNO names.
RENAME_MIN_SHARED = 0.8
_LINE_CACHE = {}


def content_lines(path):
    """The set of a unit file's meaningful lines, normalised; cached by path."""
    key = str(path)
    if key not in _LINE_CACHE:
        out = set()
        section = ""
        try:
            text = Path(path).read_text(encoding="utf-8", errors="replace")
        except OSError:
            text = ""
        for raw in text.splitlines():
            line = raw.split("//", 1)[0].split("#", 1)[0].strip()
            if not line or line.startswith(";"):
                continue
            if line.startswith("["):
                section = line.lower()
                out.add(section)
            elif "=" in line:
                k, v = line.split("=", 1)
                out.add(f"{section}{k.strip().lower()}={' '.join(v.split()).lower()}")
        _LINE_CACHE[key] = frozenset(out)
    return _LINE_CACHE[key]


def shared(a, b):
    """Jaccard share of two line sets (0..1)."""
    if not a or not b:
        return 0.0
    return len(a & b) / len(a | b)


def find_renamed(kind, unit, captured, installed, named, mods=MODS):
    """(item, unit, share) of the installed unit most like the captured file,
    or None. `installed` = {item: (folder, unit index)}. Candidates are new
    names only: not in the item's captured folder in <mods>, not named by MNO.
    Ties go to the closer name."""
    old = content_lines(captured)
    best = None
    for item, (base, idx) in installed.items():
        before = unit_index(Path(mods) / item) if mods else {}
        for key, rel in idx.items():
            if not key.startswith(kind + "/") or key in named or key in before:
                continue
            score = shared(old, content_lines(base / rel))
            name = key.split("/", 1)[1]
            rank = (score, difflib.SequenceMatcher(None, unit.lower(), name).ratio())
            if score >= RENAME_MIN_SHARED and (best is None or rank > best[3]):
                best = (item, name, score, rank)
    return best[:3] if best else None


def check_workshop(index, workshop, fingerprints=None, game=None, mods=MODS):
    """The offline report: a dict of finding lists. Reads <workshop> and, for
    a broken unit, its captured file in <mods> (mods-source)."""
    workshop = Path(workshop)
    findings = {"missing": [], "broken": [], "moved": [], "copies": [], "updated": [], "ok_items": 0}
    present = {}
    for row in index["required"] + [{"id": k, "title": v} for k, v in index["loaders"].items()]:
        d = workshop / row["id"]
        if d.is_dir():
            present[row["id"]] = d
        else:
            findings["missing"].append({"id": row["id"], "title": row.get("title", "")})
    if fingerprints:
        for wid, d in present.items():
            old = fingerprints.get(wid)
            if not old:
                continue
            fp, _ = fingerprint(d)
            if fp and fp != old.get("fingerprint"):
                findings["updated"].append({"id": wid, "title": index["titles"].get(wid, "")})
    indexes = {wid: unit_index(d) for wid, d in present.items()}
    vanilla = unit_index(Path(game)) if game else None
    for key, u in sorted(index["units"].items()):
        sup = u["supplier"]
        if key in indexes.get(sup, {}):
            continue
        elsewhere = [w for w, idx in indexes.items() if key in idx]
        if vanilla is not None and key in vanilla:
            elsewhere.append("vanilla")
        row = {"unit": u["unit"], "kind": key.split("/", 1)[0], "supplier": sup,
               "supplier_title": index["titles"].get(sup, ""), "uses": u["uses"],
               "examples": u["examples"]}
        if elsewhere:
            row["now_in"] = elsewhere
            findings["moved"].append(row)
            continue
        if u.get("mno_copy") and sup in present:
            # MNO's own copy still defines the unit; the author no longer does.
            findings["copies"].append(row)
            continue
        kind = key.split("/", 1)[0]
        if sup in present:
            names = [k.split("/", 1)[1] for k in indexes[sup] if k.startswith(kind + "/")]
            row["nearest"] = difflib.get_close_matches(u["unit"].lower(), names, n=3, cutoff=0.6)
        else:
            row["nearest"] = []
            row["supplier_missing"] = True
        captured_idx = unit_index(Path(mods) / sup) if mods else {}
        if key in captured_idx:
            # The supplier's own folder first: an author renames in place.
            pools = [{sup: (present[sup], indexes[sup])}] if sup in present else []
            pools.append({w: (present[w], indexes[w]) for w in present if w != sup})
            for pool in pools:
                hit = find_renamed(kind, u["unit"], Path(mods) / sup / captured_idx[key], pool, index["units"], mods)
                if hit:
                    row["renamed_to"] = {"item": hit[0], "unit": hit[1], "shared": round(hit[2], 3),
                                         "alias": f"{kind}/{u['unit']}.ini = #!alias {kind}/{hit[1]}.ini"}
                    break
        findings["broken"].append(row)
    findings["ok_items"] = len(present)
    return findings


def print_check(findings, index):
    n_req = len(index["required"]) + len(index["loaders"])
    print(f"Required Items installed: {findings['ok_items']} of {n_req}")
    for m in findings["missing"]:
        print(f"MISSING  {m['id']}  {m['title']}")
    for b in findings["broken"]:
        why = "its item is not installed" if b.get("supplier_missing") else (
            "nearest now: " + ", ".join(b["nearest"]) if b["nearest"] else "no similar name in the item")
        print(f"BROKEN   {b['kind']}/{b['unit']}  (was in {b['supplier']} {b['supplier_title']}; "
              f"{why}) used by {b['uses']} file(s), e.g. {b['examples'][0]}")
        r = b.get("renamed_to")
        if r:
            print(f"         RENAMED? {b['kind']}/{r['unit']} in {r['item']} has {round(r['shared'] * 100)}% of the "
                  f"captured file's lines; MNO can follow it with {r['alias']}")
    for m in findings["moved"]:
        print(f"MOVED    {m['kind']}/{m['unit']}  (was in {m['supplier']}, now in {', '.join(m['now_in'])})")
    for c in findings["copies"]:
        print(f"COPY     {c['kind']}/{c['unit']}  ({c['supplier']} {c['supplier_title']} dropped it; "
              f"MNO's own copy still loads, check the models it draws)")
    for u in findings["updated"]:
        print(f"UPDATED  {u['id']}  {u['title']}")
    bad = bool(findings["missing"] or findings["broken"])
    print("RESULT   " + ("ACTION NEEDED" if bad else "every unit MNO names is still defined"))
    return 1 if bad else 0


def cmd_check(args):
    index = load_index(args.index)
    fps = None
    if not args.no_fingerprints and FINGERPRINTS.is_file():
        fps = json.loads(FINGERPRINTS.read_text(encoding="utf-8")).get("mods", {})
    findings = check_workshop(index, args.workshop, fps, args.game)
    if args.json:
        Path(args.json).write_text(json.dumps(findings, indent=1) + "\n", encoding="utf-8")
    return print_check(findings, index)


# --------------------------------------------------------------------- online

UA = "mno-workshop-watch/1 (+https://github.com/SEST-HOBBY/Seapower-mods)"


def _get(url, data=None, timeout=30):
    req = urllib.request.Request(url, data=data, headers={"User-Agent": UA})
    with urllib.request.urlopen(req, timeout=timeout) as r:
        return r.read().decode("utf-8", errors="replace")


def api_details(ids, fetch=_get):
    """{id: details} from ISteamRemoteStorage/GetPublishedFileDetails (no key)."""
    out = {}
    ids = list(ids)
    for i in range(0, len(ids), 100):
        chunk = ids[i:i + 100]
        form = {"itemcount": str(len(chunk))}
        for n, wid in enumerate(chunk):
            form[f"publishedfileids[{n}]"] = wid
        body = fetch("https://api.steampowered.com/ISteamRemoteStorage/GetPublishedFileDetails/v1/",
                     urllib.parse.urlencode(form).encode())
        for d in json.loads(body)["response"].get("publishedfiledetails", []):
            out[str(d.get("publishedfileid"))] = d
    return out


def parse_collection(page):
    """{id: title} of every child a Workshop collection page lists."""
    out = {}
    for m in re.finditer(r'id="sharedfile_(\d+)"(.*?)class="workshopItemTitle">([^<]*)<', page, re.S):
        out[m.group(1)] = html.unescape(m.group(3)).strip()
    return out


def parse_browse(page):
    """[{publishedfileid, title, time_updated, banned}] from a Workshop browse page.

    The page embeds its query result as escaped JSON; only the fields this
    needs are read, with a pattern per item so a layout change fails loudly
    (no rows) rather than quietly.
    """
    text = page.replace('\\"', '"')
    rows = []
    for m in re.finditer(r'\{"publishedfileid":"(\d+)","creator":"\d*",'
                         r'"consumer_appid":(\d+).*?"title":"((?:[^"\\]|\\.)*)".*?'
                         r'"banned":(true|false).*?"time_updated":(\d+)', text, re.S):
        rows.append({"publishedfileid": m.group(1), "appid": m.group(2),
                     "title": m.group(3), "banned": m.group(4) == "true",
                     "time_updated": int(m.group(5))})
    return rows


def _renamed(want, now, seen):
    """Items whose Steam title differs from the last one seen (not from MNO's name)."""
    return [{"id": w, "title": seen[w], "now": now[w]} for w in want
            if w in now and w in seen and now[w] and seen[w] != now[w]]


def community_report(index, since_ts, fetch=_get, max_pages=12, pause=3.0, seen=None):
    """(gone, renamed, updated, titles) using only steamcommunity.com pages."""
    coll = parse_collection(fetch(f"https://steamcommunity.com/sharedfiles/filedetails/?id={COLLECTION}"))
    want = {r["id"]: r["title"] for r in index["required"]}
    want.update(index["loaders"])
    gone = [{"id": w, "title": t} for w, t in want.items() if w not in coll]
    renamed = _renamed(want, coll, seen or {})
    updated = []
    for p in range(1, max_pages + 1):
        page = fetch(f"https://steamcommunity.com/workshop/browse/?appid={APP_ID}&browsesort=lastupdated"
                     f"&section=readytouseitems&actualsort=lastupdated&p={p}&numperpage=30")
        rows = parse_browse(page)
        if not rows:
            break
        for r in rows:
            if r["publishedfileid"] in want and r["time_updated"] >= since_ts:
                updated.append({"id": r["publishedfileid"], "title": want[r["publishedfileid"]],
                                "time_updated": r["time_updated"], "banned": r["banned"]})
        if rows[-1]["time_updated"] < since_ts:
            break
        time.sleep(pause)
    return gone, renamed, updated, {w: coll[w] for w in want if w in coll}


def api_report(index, since_ts, fetch=_get, seen=None):
    want = {r["id"]: r["title"] for r in index["required"]}
    want.update(index["loaders"])
    det = api_details(list(want) + [MNO_ITEM], fetch)
    gone, renamed, updated = [], [], []
    titles = {w: det[w].get("title", "") for w in want if w in det and det[w].get("result") == 1}
    for wid, title in want.items():
        d = det.get(wid)
        # result 1 = OK; 9 = not found (deleted); visibility 0 = public.
        if not d or d.get("result") != 1 or d.get("banned") or d.get("visibility", 0) != 0:
            gone.append({"id": wid, "title": title,
                         "why": (f"result {d.get('result')}" if d else "no answer")
                         + (", banned" if d and d.get("banned") else "")
                         + (f", visibility {d.get('visibility')}" if d and d.get("visibility") else "")})
            continue
        if d.get("time_updated", 0) >= since_ts:
            updated.append({"id": wid, "title": title, "time_updated": d["time_updated"]})
    return gone, _renamed(want, titles, seen or {}), updated, titles


def cmd_online(args):
    index = load_index(args.index)
    since = datetime.strptime(args.since, "%Y-%m-%d").replace(tzinfo=timezone.utc) if args.since \
        else datetime.now(timezone.utc).replace(hour=0, minute=0, second=0, microsecond=0)
    since_ts = int(since.timestamp())
    seen = json.loads(STEAM_TITLES.read_text(encoding="utf-8")).get("titles", {}) \
        if STEAM_TITLES.is_file() else {}
    source = args.source
    if source == "auto":
        try:
            result = api_report(index, since_ts, seen=seen)
            source = "api"
        except Exception as exc:  # no route to api.steampowered.com
            print(f"(Steam Web API not reachable: {exc.__class__.__name__}; using community pages)")
            result = community_report(index, since_ts, seen=seen)
            source = "community"
    elif source == "api":
        result = api_report(index, since_ts, seen=seen)
    else:
        result = community_report(index, since_ts, seen=seen)
    gone, renamed, updated, titles = result
    if args.write_titles:
        STEAM_TITLES.write_text(json.dumps({
            "_comment": "Steam titles of the Required Items as last seen by "
                        "tools/workshop_watch.py online --write-titles. A later run reports "
                        "items whose Steam title changed since.",
            "seen": datetime.now(timezone.utc).strftime("%Y-%m-%d"),
            "titles": dict(sorted(titles.items())),
        }, indent=1, ensure_ascii=False) + "\n", encoding="utf-8")
    n = len(index["required"]) + len(index["loaders"])
    print(f"Source: {source}. Required Items checked: {n}. Updated since {since:%Y-%m-%d %H:%M} UTC:")
    for g in gone:
        print(f"GONE     {g['id']}  {g['title']}" + (f"  ({g['why']})" if g.get("why") else ""))
    for r in renamed:
        print(f"RETITLED {r['id']}  {r['title']} -> {r['now']}")
    for u in sorted(updated, key=lambda x: -x["time_updated"]):
        t = datetime.fromtimestamp(u["time_updated"], timezone.utc)
        print(f"UPDATED  {u['id']}  {t:%Y-%m-%d %H:%M} UTC  {u['title']}")
    if updated:
        print("An update can rename or drop a unit: run 'check --workshop' on a PC once Steam has "
              "downloaded it.")
    if args.json:
        Path(args.json).write_text(json.dumps({"source": source, "since": since_ts, "gone": gone,
                                               "renamed": renamed, "updated": updated}, indent=1) + "\n",
                                   encoding="utf-8")
    print("RESULT   " + ("ACTION NEEDED" if gone else "every Required Item is still on the Workshop"))
    return 1 if gone else 0


# -------------------------------------------------------------- subscriptions

ITEM_URL = "https://steamcommunity.com/sharedfiles/filedetails/?id="
LOAD_ORDER_ROW = re.compile(r"^Mod(\d+)Directory=([^,\r\n]+),(True|False)", re.M | re.I)
INFO_NAME = re.compile(r"^\s*(?:Name|Title|ModName)\s*=\s*(.+?)\s*$", re.M | re.I)


def parse_vdf(text):
    """Steam's KeyValues text (appworkshop_*.acf) as nested dicts.

    Only what .acf files use: quoted keys, quoted values, braces, // comments.
    """
    tokens = re.findall(r'"((?:[^"\\]|\\.)*)"|([{}])', re.sub(r"//[^\n]*", "", text))
    root, stack, key = {}, [], None
    cur = root
    for quoted, brace in tokens:
        if brace == "{":
            if key is None:
                raise ValueError("vdf: '{' without a key")
            child = {}
            cur[key] = child
            stack.append(cur)
            cur, key = child, None
        elif brace == "}":
            if not stack:
                raise ValueError("vdf: unbalanced '}'")
            cur, key = stack.pop(), None
        elif key is None:
            key = quoted
        else:
            cur[key] = quoted
            key = None
    if stack:
        raise ValueError("vdf: unclosed '{'")
    return root


def read_subscriptions(acf_text):
    """({id: details}, {id: installed}) from appworkshop_1286220.acf.

    An item counts as subscribed when its WorkshopItemDetails entry names a
    subscriber (Steam drops the entry when the last local account
    unsubscribes; the folder can stay behind)."""
    app = parse_vdf(acf_text).get("AppWorkshop", {})
    details = {k: v for k, v in app.get("WorkshopItemDetails", {}).items() if isinstance(v, dict)}
    installed = {k: v for k, v in app.get("WorkshopItemsInstalled", {}).items() if isinstance(v, dict)}
    subscribed = {k: v for k, v in details.items() if v.get("subscribedby")}
    return subscribed, installed


def read_load_order(usersettings_text):
    """[(id, ticked)] from usersettings.ini [LoadOrder], in Mod Manager order."""
    m = re.search(r"^\[LoadOrder\]\s*$(.*?)(?=^\[|\Z)", usersettings_text, re.M | re.S)
    if not m:
        return []
    rows = sorted(((int(n), wid.strip(), on.lower() == "true")
                   for n, wid, on in LOAD_ORDER_ROW.findall(m.group(1))))
    return [(wid, on) for _, wid, on in rows]


def load_retired(path=None):
    path = Path(path) if path else RETIRED
    if not path.is_file():
        return {}
    return {str(r["id"]): r for r in json.loads(path.read_text(encoding="utf-8"))["items"]}


def read_keep(values):
    """Ids from --keep: each value is an id, a comma list, or a file of ids (# comments)."""
    out = {}
    for v in values or []:
        p = Path(v)
        lines = p.read_text(encoding="utf-8-sig").splitlines() if p.is_file() else v.split(",")
        for line in lines:
            line = line.split("#", 1)
            wid = line[0].strip()
            if wid.isdigit():
                out[wid] = line[1].strip() if len(line) > 1 else ""
    return out


def _folder_title(d):
    info = d / "_info.ini"
    if info.is_file():
        m = INFO_NAME.search(info.read_text(encoding="utf-8-sig", errors="replace"))
        if m:
            return m.group(1).strip().strip('"')
    return ""


def parse_required_items(page):
    """[(id, title)] from a Workshop item page's "Required items" panel.

    [] when the item requires nothing; None when the page is not an item
    page (an error or sign-in page), so the caller cannot mistake a failed
    fetch for "requires nothing".
    """
    if 'class="workshopItemTitle"' not in page:
        return None
    i = page.find('id="RequiredItems"')
    if i < 0:
        return []
    end = page.find("<!-- created by -->", i)
    seg = page[i:end if end > 0 else i + 40000]
    return [(m.group(1), html.unescape(" ".join(m.group(2).split())))
            for m in re.finditer(r'filedetails/\?id=(\d+)"[^>]*>\s*<div class="requiredItem">\s*(.*?)\s*</div>',
                                 seg, re.S)]


def fetch_requirements(ids, fetch=_get, pause=1.0):
    """{id: [(id, title)] or None} for each Workshop id, read from its item page."""
    import time
    out = {}
    for n, wid in enumerate(ids):
        if n and pause:
            time.sleep(pause)
        try:
            out[wid] = parse_required_items(fetch(ITEM_URL + wid))
        except Exception:  # offline, blocked or a Steam error: unknown, never "requires nothing"
            out[wid] = None
    return out


def subscription_report(index, subscribed, installed, folders, load_order,
                        retired=None, keep=None, titles=None, requires=None):
    """Sort every item into the categories the docstring lists. Pure: no I/O.

    folders: {name: title-or-""} of the entries in content/1286220.
    titles: {id: title} from any source (Steam titles, the index, _info.ini).
    requires: {id: [(id, title)] or None} - the Steam Required Items of the
    subscribed items that are not MNO's (None: that page could not be read).
    An item another subscribed mod requires is never listed as removable,
    even when MNO has retired it; requires=None means nothing was checked.
    """
    retired, keep, titles = retired or {}, keep or {}, dict(titles or {})
    for r in index["required"]:
        titles.setdefault(r["id"], r.get("title", ""))
    for k, v in index["loaders"].items():
        titles.setdefault(k, v)
    titles.setdefault(MNO_ITEM, "Modern Naval Operations (MNO)")
    required = [MNO_LOADER, MNO_ITEM] + [r["id"] for r in index["required"]]
    required += [k for k in index["loaders"] if k not in required]
    req_set = set(required)
    ticked = {wid: on for wid, on in load_order}

    def row(wid, **extra):
        t = titles.get(wid) or folders.get(wid) or retired.get(wid, {}).get("title", "")
        return dict({"id": wid, "title": t, "url": ITEM_URL + wid if wid.isdigit() else ""}, **extra)

    rep = {k: [] for k in ("missing", "off", "retired", "extra_on", "extra_off", "kept",
                           "leftover", "not_on_disk", "stale_load_order")}
    rep["ok"] = 0
    for wid in required:
        if wid not in subscribed:
            rep["missing"].append(row(wid, on_disk=wid in folders))
        elif not ticked.get(wid):
            rep["off"].append(row(wid, in_load_order=wid in ticked))
        else:
            rep["ok"] += 1
    needed_by = {}
    for owner, reqs in (requires or {}).items():
        if owner in subscribed and owner not in req_set:
            for rid, rtitle in reqs or []:
                titles.setdefault(rid, rtitle)
                if rid != owner:
                    needed_by.setdefault(rid, []).append(owner)

    def needers(wid):
        return ", ".join(titles.get(o) or folders.get(o) or o for o in needed_by.get(wid, []))

    rep["needed"], rep["missing_for_others"] = [], []
    rep["requirements_checked"] = requires is not None
    rep["requirements_unread"] = sorted((w for w, r in (requires or {}).items() if r is None), key=int)
    for wid in sorted(subscribed, key=int):
        if wid in req_set:
            continue
        if wid in needed_by and wid not in keep:
            why = "required by " + needers(wid)
            if wid in retired:
                why += f"; MNO itself no longer uses it ({retired[wid].get('why', '')})"
            rep["needed"].append(row(wid, why=why, ticked=bool(ticked.get(wid))))
        elif wid in retired:
            rep["retired"].append(row(wid, why=retired[wid].get("why", ""),
                                      since=retired[wid].get("since", ""), ticked=bool(ticked.get(wid))))
        elif wid in keep:
            note = keep[wid]
            if wid in needed_by and "required by" not in note:
                note = (note + "; " if note else "") + "required by " + needers(wid)
            rep["kept"].append(row(wid, note=note, ticked=bool(ticked.get(wid))))
        elif ticked.get(wid):
            rep["extra_on"].append(row(wid))
        else:
            rep["extra_off"].append(row(wid))
    for rid in sorted(needed_by, key=int):
        if rid not in subscribed:
            rep["missing_for_others"].append(row(rid, why="needed by " + needers(rid)))
    for name in sorted(folders):
        if name not in subscribed:
            why = "not a Workshop id" if not name.isdigit() else "no longer subscribed"
            if name in retired:
                why += "; " + retired[name].get("why", "")
            rep["leftover"].append(row(name, why=why))
    for wid in sorted(subscribed, key=int):
        if wid not in folders:
            rep["not_on_disk"].append(row(wid))
    for wid, on in load_order:
        if not wid.isdigit():
            # A local folder in StreamingAssets, not a Workshop item.
            rep["stale_load_order"].append(row(wid, ticked=on, why="local folder entry, not a Workshop item"))
        elif wid not in subscribed:
            rep["stale_load_order"].append(row(wid, ticked=on, why="no subscription"))
    rep["counts"] = {"subscribed": len(subscribed), "installed": len(installed),
                     "folders": len(folders), "required": len(required),
                     "load_order": len(load_order), "ticked": sum(1 for _, on in load_order if on)}
    return rep


def print_subscriptions(rep):
    c = rep["counts"]
    print(f"Subscribed {c['subscribed']}, folders on disk {c['folders']}, "
          f"Mod Manager {c['ticked']} ticked of {c['load_order']}, MNO needs {c['required']}")
    print(f"Required Items subscribed and ticked: {rep['ok']} of {c['required']}")
    checked = rep.get("requirements_checked") and not rep.get("requirements_unread")
    labels = (("missing", "MISSING", "subscribe (MNO needs it)"),
              ("off", "OFF", "tick it in Mod Manager (MNO needs it)"),
              ("missing_for_others", "MISSING FOR OTHER MODS",
               "not subscribed, but another mod you have lists it as a Required Item"),
              ("needed", "NEEDED BY OTHER MODS", "not part of MNO, but another mod you have requires it: keep it"),
              ("retired", "RETIRED", "MNO no longer uses it and no other mod you have requires it: "
                                     "safe to unsubscribe" if checked else
                                     "MNO no longer uses it (other mods' needs NOT checked)"),
              ("extra_on", "EXTRA ON", "not part of MNO but loads with it"),
              ("extra_off", "EXTRA OFF", "not part of MNO, downloaded, not ticked"),
              ("kept", "KEPT", "kept on purpose"),
              ("leftover", "LEFTOVER", "folder Steam no longer manages"),
              ("not_on_disk", "NOT ON DISK", "subscribed, not downloaded yet"),
              ("stale_load_order", "STALE", "Mod Manager entry with no Workshop subscription"))
    for key, tag, what in labels:
        rows = rep[key]
        if not rows:
            continue
        print(f"\n{tag} ({len(rows)}): {what}")
        for r in rows:
            note = r.get("why") or r.get("note") or ""
            if r.get("since"):
                note += f" (since MNO {r['since']})"
            if r.get("ticked"):
                note += " [ticked]"
            print(f"  {r['id']:<12} {r['title'][:60]:<60} {note}".rstrip())
            if r["url"] and key in ("missing", "missing_for_others", "retired", "extra_on", "extra_off"):
                print(f"  {'':<12} {r['url']}")
    if not rep.get("requirements_checked"):
        print("\nOther mods' Required Items were NOT checked (--offline): an EXTRA or RETIRED item may "
              "still be needed by another mod you have. Check before unsubscribing anything.")
    elif rep.get("requirements_unread"):
        print("\nCould not read the Steam page of " + ", ".join(rep["requirements_unread"]) +
              ": what those mods require is unknown. Check before unsubscribing anything.")
    bad = bool(rep["missing"] or rep["off"])
    print("\nRESULT   " + ("ACTION NEEDED: MNO is missing Required Items" if bad else
                          "every Required Item is subscribed and ticked"))
    return 1 if bad else 0


def _default_usersettings():
    import os
    base = os.environ.get("USERPROFILE")
    if not base:
        return None
    p = Path(base) / "AppData" / "LocalLow" / "Triassic Games" / "Sea Power" / "usersettings.ini"
    return p if p.is_file() else None


def cmd_subscriptions(args):
    index = load_index(args.index)
    steam = Path(args.steam) if args.steam else None
    acf = Path(args.acf) if args.acf else steam / "steamapps" / "workshop" / f"appworkshop_{APP_ID}.acf"
    content = Path(args.workshop) if args.workshop else steam / "steamapps" / "workshop" / "content" / APP_ID
    subscribed, installed = read_subscriptions(acf.read_text(encoding="utf-8", errors="replace"))
    folders = {}
    if content.is_dir():
        for d in content.iterdir():
            if d.is_dir():
                folders[d.name] = _folder_title(d)
    us = Path(args.usersettings) if args.usersettings else _default_usersettings()
    load_order = read_load_order(us.read_text(encoding="utf-8-sig", errors="replace")) if us else []
    titles = {}
    if STEAM_TITLES.is_file():
        titles.update(json.loads(STEAM_TITLES.read_text(encoding="utf-8")).get("titles", {}))
    for wid, t in folders.items():
        if t:
            titles.setdefault(wid, t)
    if args.online:
        try:
            for wid, d in api_details(sorted(set(subscribed) | set(folders))).items():
                if d.get("title"):
                    titles[wid] = d["title"]
        except Exception as exc:  # no route to api.steampowered.com: keep local titles
            print(f"(online titles unavailable: {exc.__class__.__name__})")
    requires = None
    if not args.offline:
        mno = {MNO_LOADER, MNO_ITEM} | {r["id"] for r in index["required"]} | set(index["loaders"])
        others = sorted((w for w in subscribed if w not in mno), key=int)
        print(f"(reading the Required Items of {len(others)} other subscribed mod(s) from Steam)")
        requires = fetch_requirements(others)
    rep = subscription_report(index, subscribed, installed, folders, load_order,
                              load_retired(args.retired),
                              read_keep(args.keep or ([str(KEEP)] if KEEP.is_file() else [])), titles,
                              requires)
    if not us:
        print("(no usersettings.ini given or found: OFF/EXTRA ON cannot be told apart)")
    if args.json:
        Path(args.json).write_text(json.dumps(rep, indent=1, ensure_ascii=False) + "\n", encoding="utf-8")
    return print_subscriptions(rep)


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = ap.add_subparsers(dest="cmd", required=True)
    p = sub.add_parser("index", help="write data/workshop-watch.json from the repository")
    p.add_argument("--check", action="store_true", help="fail if the committed index is stale")
    p.set_defaults(func=cmd_index)
    p = sub.add_parser("check", help="compare an installed Workshop folder with the index (read-only)")
    p.add_argument("--workshop", required=True, help="steamapps/workshop/content/1286220")
    p.add_argument("--game", help="optional: Sea Power_Data/StreamingAssets/original, to count vanilla units")
    p.add_argument("--index", help="index file (default data/workshop-watch.json)")
    p.add_argument("--no-fingerprints", action="store_true", help="skip the UPDATED hashes (faster)")
    p.add_argument("--json", help="also write the findings as JSON")
    p.set_defaults(func=cmd_check)
    p = sub.add_parser("online", help="ask Steam which Required Items are gone or updated")
    p.add_argument("--source", choices=("auto", "api", "community"), default="auto")
    p.add_argument("--since", help="report updates at or after this UTC date (default: today 00:00)")
    p.add_argument("--index", help="index file (default data/workshop-watch.json)")
    p.add_argument("--json", help="also write the result as JSON")
    p.add_argument("--write-titles", action="store_true",
                   help="save the Steam titles seen now to data/workshop-steam-titles.json")
    p.set_defaults(func=cmd_online)
    p = sub.add_parser("subscriptions", help="sort this PC's Workshop subscriptions against MNO (read-only)")
    p.add_argument("--steam", help="Steam folder, e.g. 'C:/Program Files (x86)/Steam'")
    p.add_argument("--acf", help="appworkshop_1286220.acf (default: under --steam)")
    p.add_argument("--workshop", help="content/1286220 folder (default: under --steam)")
    p.add_argument("--usersettings", help="the game's usersettings.ini (default: LocalLow on Windows)")
    p.add_argument("--keep", action="append", help="ids kept on purpose: id, comma list, or a file of ids "
                   "(default data/workshop-keep.txt)")
    p.add_argument("--retired", help="retired list (default data/workshop-retired.json)")
    p.add_argument("--index", help="index file (default data/workshop-watch.json)")
    p.add_argument("--online", action="store_true", help="fetch current Steam titles (api.steampowered.com)")
    p.add_argument("--offline", action="store_true",
                   help="skip reading other mods' Required Items from steamcommunity.com (then nothing "
                        "is reported as safe to unsubscribe)")
    p.add_argument("--json", help="also write the report as JSON")
    p.set_defaults(func=cmd_subscriptions)
    args = ap.parse_args(argv)
    if args.cmd == "subscriptions" and not args.steam and not (args.acf and args.workshop):
        ap.error("subscriptions needs --steam, or both --acf and --workshop")
    return args.func(args)


if __name__ == "__main__":
    sys.exit(main())
