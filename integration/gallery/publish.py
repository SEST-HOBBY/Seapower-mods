#!/usr/bin/env python3
"""Turn the gallery's working files into the MNO Gallery players see.

source/ is the developer copy: tools/align_gallery.py, refresh_index.py,
apply_added_photos.py and commons_photos.py read and write it, and they
name MNO's own pack by its build token, SEST_Integration. What ships is the
MNO Gallery, inside Modern Naval Operations (Workshop 3849057685), so
build_patch.py passes every file through here on the way into the pack:

  names      the pack token becomes MNO, its folder 3849057685, and the
             project's old name gives way to MNO in the prose the tools write
             ("Carried by the SEST pack since ...", "Supplied by the SEST
             author");
  files      the author's photos are named <id>_author.<ext> instead of
             <id>_sest.<ext>; the Steam artwork of the retired SEST
             Integration Pack (visuals/steam/) is left out;
  catalogue  MNO's mod record points at its Workshop page, and the
             repository link and internal key names go.

leftovers() is the check: any "SEST" still in a published file, other than
the game identifiers below, stops the build. Game identifiers keep their
spelling because saves, missions and other mods refer to them by it: rounds
such as sest_agr-20, campaign folders such as sest-southern-watch, and files
such as *_CombatSystems_SEST.ini.

build_edition.py uses the same rules for the edition overrides and maps
GPT's omit list through publish_path().
"""
import json
import re

MNO_ID = "3849057685"
MNO_URL = f"https://steamcommunity.com/sharedfiles/filedetails/?id={MNO_ID}"
LEGACY_IDS = ("3812461539", "SEST_Integration")
NOT_SHIPPED = ("visuals/steam/",)
STEAM_CREDITS = "\nSTEAM ARTWORK (visuals/steam/)\n"

# Applied in order to every published text file.
RULES = [
    (re.compile(r"integration/dist/SEST_Integration/"), MNO_ID + "/"),
    (re.compile(r"\bSEST_Integration\b"), "MNO"),
    (re.compile(r"\b([\w-]+)_sest\.(jpe?g|png)\b", re.I), r"\1_author.\2"),
    (re.compile(r"\bsest_author_supplied\b"), "author_supplied"),
    (re.compile(r"\bthis SEST pack record\b"), "this MNO record"),
    (re.compile(r"\b[Tt]he SEST pack\b"), "MNO"),
    (re.compile(r"\bSEST pack\b"), "MNO"),
    (re.compile(r"\b([Tt]he) SEST author\b"), r"\1 MNO author"),
    (re.compile(r"\bSEST author\b"), "MNO author"),
    (re.compile(r"\bthe SEST changes\b"), "MNO's changes"),
    (re.compile(r"\bSEST (JATM|mission briefings?|campaigns?)\b"), r"MNO \1"),
    (re.compile(r"\bA-10C\+ SEST\b"), "A-10C+"),
]
KEYS = {"winner_is_sest_pack": "winner_is_mno",
        "sest_pack_records_restored": "mno_records_restored",
        "sest_pack_units_not_indexed": "mno_units_not_indexed"}
ALLOWED = re.compile(r"\bsest_[a-z0-9][a-z0-9_+.-]*|\bsest-[a-z0-9-]+|\b\w+_CombatSystems_SEST\.ini")
MNO_SCOPE = ("Units and rounds MNO ships itself, such as the RAN hulls and the RAAF and "
             "RNZAF bases. Where MNO replaces another mod's unit file, that mod's record "
             "says the game loads MNO's copy.")


def publish_text(text):
    for rx, rep in RULES:
        text = rx.sub(rep, text)
    return text


def publish_path(rel):
    """The path a Gallery file ships at, or None when it is not shipped."""
    if any(rel.startswith(p) or f"/{p}" in rel for p in NOT_SHIPPED):
        return None
    return RULES[2][0].sub(RULES[2][1], rel)


def leftovers(text):
    """Each "SEST" left in the text that is not part of a game identifier."""
    allowed = [m.span() for m in ALLOWED.finditer(text)]
    out = []
    for m in re.finditer(r"sest", text, re.I):
        if not any(a <= m.start() and m.end() <= b for a, b in allowed):
            out.append(text[max(0, m.start() - 40):m.end() + 40].replace("\n", " "))
    return out


def _walk(v):
    if isinstance(v, str):
        return publish_text(v)
    if isinstance(v, list):
        return [_walk(x) for x in v]
    if isinstance(v, dict):
        return {KEYS.get(k, k): _walk(x) for k, x in v.items()}
    return v


def recount(cat):
    """The summary's counts, from the records themselves: the gallery
    tools that add photos and the edition's omissions both change them."""
    s = cat["summary"]
    tally = lambda xs: dict(sorted(__import__("collections").Counter(xs).items(), key=lambda kv: -kv[1]))
    assets, entries, systems = cat["assets"], cat["entries"], cat["systems"]
    s["photo_assets"] = len(assets)
    s["unique_photo_hashes"] = len({a.get("sha256") for a in assets})
    s["photos_by_category"] = tally(a["category"] for a in assets)
    s["licences"] = tally(a.get("license", "") for a in assets)
    s["physical_definitions_indexed"] = len(entries)
    s["definitions_by_category"] = tally(e["category"] for e in entries)
    s["definitions_with_candidate_photo"] = sum(1 for e in entries if e.get("asset_id"))
    s["mapping_statuses"] = tally(e["mapping_status"] for e in entries)
    s["system_records_indexed"] = len(systems)
    s["systems_with_component_reference"] = sum(1 for x in systems if x.get("asset_id"))
    return cat


def publish_catalogue(cat):
    cat = recount(_walk(cat))
    s = cat["summary"]
    for k in ("repository_url", "repository_commit"):
        s.pop(k, None)
    s["integration_state"] = (
        "Shipped as files inside Modern Naval Operations (MNO). In the game the photographs "
        "are the encyclopedia pictures of the units encyclopedia.js lists, and they appear "
        "in the RECOGNITION section of MNO mission briefings.")
    for m in cat["mods"]:
        if m["id"] in LEGACY_IDS + ("MNO",):
            m.update(id="MNO", title="Modern Naval Operations", url=MNO_URL, scope_note=MNO_SCOPE)
    return cat


def read_catalogue(text, var="CATALOGUE"):
    m = re.match(rf"window\.{var}=(.*);\s*$", text, re.S)
    return json.loads(m.group(1))


def write_catalogue(cat, var="CATALOGUE"):
    return f"window.{var}=" + json.dumps(cat, ensure_ascii=False, separators=(",", ":")) + ";\n"


def publish_file(rel, data):
    """(shipped path, bytes) for one Gallery file, or None if it is not shipped."""
    out = publish_path(rel)
    if out is None:
        return None
    if rel == "catalogue.js":
        cat = publish_catalogue(read_catalogue(data.decode("utf-8")))
        return out, write_catalogue(cat).encode("utf-8")
    if rel.rsplit(".", 1)[-1].lower() in ("txt", "html", "js", "csv"):
        bom = data.startswith(b"\xef\xbb\xbf")
        text = data.decode("utf-8-sig")
        if rel == "VISUAL_CREDITS.txt" and STEAM_CREDITS in text:
            # The last section credits visuals/steam/, which does not ship.
            text = text[:text.index(STEAM_CREDITS)].rstrip("\n") + "\n"
        return out, (b"\xef\xbb\xbf" if bom else b"") + publish_text(text).encode("utf-8")
    return out, data
