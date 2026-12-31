#!/usr/bin/env python3
"""Build the MNO Gallery pack: the offline photo gallery, shipped as files.

The gallery is a set of web pages (gallery.html, visual_overhaul.html) with
the real photographs, flags and loading backgrounds they show, plus the
credits that have to travel with them. It is copied into the pack under
Gallery/ so a subscriber can open it from the pack's folder. The game does
not read Gallery/. The copy goes through publish.py, which turns the
developer copy in source/ into what players see (MNO's name in place of the
pack's build token, no retired SEST artwork); a "SEST" left anywhere but in
a game identifier stops the build.

It also writes encyclopedia PROFILE PICTURES: the game shows
ui/profiles/<unit id>.png as a unit's picture, found by file name (the
convention 2,359 profile images across the collection use, and the
real-photos mod 3796706214 relies on). The SEST pack is first in the order,
so its picture is the one shown. Pictures come only from profiles.tsv: unit
and photo pairs two reviewers looked at and passed (same type, or same
family - labelled "class photo" on the picture). A checked SEST photo
replaces whatever picture the unit had (the base game's, a mod's render),
with one exception: where the unit's picture comes from the real-photos mod
(existing-profiles.tsv, listed on the gaming PC by tools/list-profiles.ps1)
and SEST only has a class photo, that mod's exact photo stays. Each is a 768x232
PNG, the 3.3:1 strip the collection's aircraft and ship profiles use (most
are 512 wide): the photo trimmed of sky and sea, centred over a darkened,
blurred copy of itself, with its credit.

Pictures go only to units the game can load: a unit that no mod in the
load order (nor the base game) ships as <kind>/<id>.ini any more - an author
moved it to a Backup/ or Retired/ folder, or the mod left the collection -
gets none, so the count of pictures is the count of units that show one.

Gallery/encyclopedia.js lists those units with the photo each one shows,
its name and the mod whose unit file the game loads: gallery.html's
Encyclopedia tab and its counts come from it. A copy of the gallery that
leaves a photo out (the edition, build_edition.py) leaves out the units
pictured with it as well, and the page counts only units whose photo it has.

source/ is the player-facing part of the gallery handoff, aligned to the
build's load order by tools/align_gallery.py. The developer files (quality
report, source records, handoff notes, tools) stay out of the pack.

    python3 integration/gallery/build_patch.py
"""
import hashlib
import json
import re
import shutil
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
SOURCE = HERE / "source"
OUT = HERE / "SEST_Gallery"
ROOT = HERE.parents[1]
sys.path.insert(0, str(HERE))
import publish  # noqa: E402

INFO = """[Language_en]
Name=MNO Gallery
Description=An offline photo gallery of the units in Modern Naval Operations: open Gallery/gallery.html in a web browser. The same photos are the units' encyclopedia pictures and appear in MNO mission briefings.

[Compatibility]
ApproximateVersion=0.9.3
"""


# Gallery/specs.js (the encyclopedia's spec sheet) is not built here: it reads
# every pack's output, and SEST_Stat_Fixes and SEST_Aerial_Refuelling build
# after this pack, so tools/build_all.py writes it once all packs and the cost
# list exist (tools/build_encyclopedia_specs.py). A rebuild of this pack alone
# keeps the last one rather than shipping a gallery without it.
SPECS = "Gallery/specs.js"
NATIONS = "loading_nations.tsv"
LAUNCHER = "Open MNO Encyclopedia.cmd"
LAUNCHER_TEXT = b'@echo off\r\nstart "" "%~dp0Gallery\\gallery.html"\r\n'


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def main():
    if not (SOURCE / "gallery.html").is_file():
        sys.exit(f"{SOURCE} has no gallery.html")
    specs = (OUT / SPECS).read_bytes() if (OUT / SPECS).is_file() else None
    if OUT.exists():
        shutil.rmtree(OUT)
    target = OUT / "Gallery"
    (OUT / "_info.ini").parent.mkdir(parents=True)
    (OUT / "_info.ini").write_text(INFO, encoding="utf-8")
    (OUT / LAUNCHER).write_bytes(LAUNCHER_TEXT)
    if specs is not None:
        (OUT / SPECS).parent.mkdir(parents=True, exist_ok=True)
        (OUT / SPECS).write_bytes(specs)

    src = {p.relative_to(SOURCE).as_posix(): p for p in SOURCE.rglob("*") if p.is_file()}
    shipped, left = {}, []
    for rel, p in sorted(src.items()):
        r = publish.publish_file(rel, p.read_bytes())
        if r is None:
            continue
        out, data = r
        if out in shipped:
            sys.exit(f"{rel} and {shipped[out]} would both ship as {out}")
        shipped[out] = rel
        (target / out).parent.mkdir(parents=True, exist_ok=True)
        (target / out).write_bytes(data)
        if out.rsplit(".", 1)[-1] in ("txt", "html", "js", "csv"):
            left += [f"{out}: ...{s}..." for s in publish.leftovers(data.decode("utf-8-sig"))]
    if left:
        sys.exit(f"{len(left)} SEST mention(s) publish.py does not rewrite, e.g.\n  " + "\n  ".join(left[:10]))

    # The loading screens by nation (the Runtime's NationLoading) read their
    # list from the pack. loading_nations.py keeps it beside this tool, where
    # a rebuild of the pack does not wipe it.
    (target / NATIONS).write_bytes((HERE / NATIONS).read_bytes())

    # Every file a page points at must be in the pack.
    text = (SOURCE / "catalogue.js").read_text(encoding="utf-8")
    cat = json.loads(re.match(r"window\.CATALOGUE=(.*);\s*$", text, re.S).group(1))
    wanted = {a["file"] for a in cat["assets"]}
    wanted |= {e["image_file"] for e in cat["entries"] + cat["systems"] if e.get("image_file")}
    missing = sorted(f for f in wanted if publish.publish_path(f) is None
                     or not (target / publish.publish_path(f)).is_file())
    if missing:
        sys.exit(f"{len(missing)} photos the gallery shows are missing, e.g. {missing[0]}")

    # The author-supplied photos: every row of the credits sheet must already
    # be in the catalogue, with the same credit and the same bytes.
    sys.path.insert(0, str(HERE))
    import apply_added_photos as added
    by_id = {a["asset_id"]: a for a in cat["assets"]}
    for row in added.rows():
        a = by_id.get(row["asset_id"].strip())
        want = added.credit_fields(row)
        if (not a or any(a.get(k) != v for k, v in want.items())
                or a["sha256"] != digest(added.ADDED / row["file"])):
            sys.exit(f"{row['file']}: added-photo-credits.csv is not applied - run "
                     "python3 integration/gallery/apply_added_photos.py, then rebuild")

    # The reviewed Commons photos: every row of commons-photos.csv must be
    # in the catalogue as written.
    import commons_photos
    late = commons_photos.stale(cat)
    if late:
        sys.exit(f"commons-photos.csv is not applied ({', '.join(late[:5])}) - run "
                 "python3 integration/gallery/commons_photos.py apply, then rebuild")

    profiles, gone = write_profiles(cat)
    write_encyclopedia(cat, profiles)
    if gone:
        print(f"no picture for {len(gone)} unit(s) no mod in the order ships: {', '.join(gone)}")
    print(f"built {OUT.name}: {len(shipped) + 1} gallery files, {len(cat['assets'])} photos, "
          f"{len(profiles)} profile pictures")


PROFILES = HERE / "profiles.tsv"
EXISTING = HERE / "existing-profiles.tsv"
PROFILE_SIZE = (768, 232)
REAL_PHOTOS = "3796706214"
CREDIT_NAMES = {"hobart": "Japan Maritime Self-Defense Force", "type003": "China News Service"}


def credit_line(asset, family):
    import re
    if asset.get("origin") == "sest_author_supplied" and asset.get("creator") == "Credit to be added":
        who = "supplied by the MNO author"
    else:
        who = CREDIT_NAMES.get(asset["asset_id"]) or re.sub(r"https?://\S+", "", asset.get("creator") or "")
        who = re.sub(r"[\u2e80-\u9fff\uac00-\ud7af\uff00-\uffef]+", "", who)
        # "U.S. Navy photo by Mass Communication Specialist 1st Class X" -> "U.S. Navy, MC1 X"
        who = re.sub(r"\s+photo by\s+", ", ", who)
        who = re.sub(r"Mass Communication Specialist (\d)\w* Class", r"MC\1", who)
        who = re.sub(r"Mass Communication Specialist Seaman", "MCSN", who)
        who = re.sub(r"Senior Airman", "SrA", who)
        who = re.sub(r"Staff Sgt\.|Staff Sergeant", "SSgt", who)
        who = re.sub(r"Tech(nical)? Sgt\.|Technical Sergeant", "TSgt", who)
        who = re.sub(r"\s+", " ", who).strip(" ,;") or "see Gallery/PHOTO_CREDITS.txt"
        if len(who) > 60:
            who = who[:57].rstrip() + "..."
    lic = (asset.get("license") or "").strip()
    text = f"Photo: {who}" + (f" · {lic}" if lic and lic != "Not recorded" else "")
    return ("Class photo · " if family else "") + text


def profile_png(path, credit):
    import io
    from PIL import Image, ImageDraw, ImageEnhance, ImageFilter, ImageFont
    W, H = PROFILE_SIZE
    im = Image.open(path).convert("RGB")
    # Trim sky and sea: a side-on ship or aircraft sits in the middle band of
    # most photos, and the 3.3:1 strip would otherwise shrink it to a sliver.
    if im.width / im.height < 2.0:
        h = round(im.width / 2.0)
        top = (im.height - h) // 2
        im = im.crop((0, top, im.width, top + h))
    bg = im.copy()
    s = max(W / bg.width, H / bg.height)
    bg = bg.resize((max(W, round(bg.width * s)), max(H, round(bg.height * s))), Image.LANCZOS)
    x, y = (bg.width - W) // 2, (bg.height - H) // 2
    bg = bg.crop((x, y, x + W, y + H)).filter(ImageFilter.GaussianBlur(18))
    bg = ImageEnhance.Brightness(bg).enhance(0.45)
    s = min(W / im.width, H / im.height)
    fg = im.resize((round(im.width * s), round(im.height * s)), Image.LANCZOS)
    bg.paste(fg, ((W - fg.width) // 2, (H - fg.height) // 2))
    d = ImageDraw.Draw(bg, "RGBA")
    try:
        fnt = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", 13)
    except OSError:
        fnt = ImageFont.load_default()
    tw = d.textlength(credit, font=fnt)
    d.rectangle([W - tw - 14, H - 20, W, H], fill=(0, 0, 0, 170))
    d.text((W - 7, H - 4), credit, font=fnt, fill=(225, 230, 235), anchor="rd")
    buf = io.BytesIO()
    bg.save(buf, "PNG", optimize=True)
    return buf.getvalue()


def write_profiles(cat):
    """ui/profiles/<unit id>.png for the reviewed pairs in profiles.tsv.

    Returns ([(unit id, photo id, verdict)] written, [unit ids skipped
    because no mod in the order ships them])."""
    if not PROFILES.is_file():
        return [], []
    units = loaded_units()
    order = [l.strip() for l in (HERE.parents[1] / "data" / "load-order.tokens.txt")
             .read_text().splitlines() if l.strip().isdigit()]
    rank = {tok: i for i, tok in enumerate(order)}
    # The mod whose picture the game shows for each unit: the highest in the
    # order of those that ship one. Skipping a unit because the real-photos
    # mod pictures it, when another mod above it wins, left the J-20A on
    # 3591563716's render in the Situation window (16 Oct 2026 test).
    winner = {}
    for line in EXISTING.read_text(encoding="utf-8").splitlines():
        if line.startswith("#") or line.startswith("id\t") or "\t" not in line:
            continue
        uid, mod, _size = line.split("\t")
        if mod not in rank:
            continue
        uid = uid.lower()
        if uid not in winner or rank[mod] < rank[winner[uid]]:
            winner[uid] = mod
    real_photo = {uid for uid, mod in winner.items() if mod == REAL_PHOTOS}
    assets = {a["asset_id"]: a for a in cat["assets"]}
    out = OUT / "ui" / "profiles"
    written, gone = [], []
    for line in PROFILES.read_text(encoding="utf-8").splitlines():
        if line.startswith("#") or line.startswith("unit_id\t") or not line.strip():
            continue
        uid, aid, verdict = line.split("\t")[:3]
        if verdict not in ("same_type", "same_family"):
            continue
        if verdict == "same_family" and uid.lower() in real_photo:
            continue          # that mod's exact photo beats a class photo
        a = assets.get(aid)
        if not a:
            sys.exit(f"profiles.tsv: {uid} names photo {aid}, which the gallery does not have")
        if uid.lower() not in units:
            gone.append(uid)      # the game has no such unit: the picture would never show
            continue
        out.mkdir(parents=True, exist_ok=True)
        (out / f"{uid}.png").write_bytes(
            profile_png(SOURCE / a["file"], credit_line(a, verdict == "same_family")))
        written.append((uid, aid, verdict))
    return written, gone


UNIT_KINDS = ("aircraft", "vessels", "submarines", "land_units")
NAMES = {"aircraft": "aircraft_names.ini", "vessels": "vessel_names.ini",
         "submarines": "vessel_names.ini", "land_units": "land_units_names.ini"}
CATEGORY = {"Aircraft": "Aircraft & helicopters", "Helicopter": "Aircraft & helicopters",
            "Vessel": "Ships", "Submarine": "Submarines", "LandUnit": "Land units"}


def providers():
    """[(token, mod title, folder)] in the order the game resolves a unit
    file: MNO's own packs, the Workshop mods of data/load-order.tokens.txt,
    then the base game."""
    order = [l.strip() for l in (ROOT / "data" / "load-order.tokens.txt").read_text().splitlines()
             if l.strip() and not l.lstrip().startswith("#")]
    out = []
    for tok in order:
        if tok == "SEST_Integration":
            out += [("MNO", "Modern Naval Operations", d) for d in sorted(ROOT.glob("integration/*/SEST_*"))
                    if d.is_dir() and d.parent.name != "dist" and d != OUT]
        elif tok.isdigit():
            d = ROOT / "mods-source" / tok
            out.append((tok, mod_title(d) or tok, d))
    out.append(("vanilla", "Sea Power (base game)", ROOT / "mods-source" / "_vanilla" / "original"))
    return out


def mod_title(folder):
    info = folder / "_info.ini"
    if info.is_file():
        m = re.search(r"^\[Language_en\][^\[]*?^Name=([^\r\n]+)$",
                      info.read_text(encoding="utf-8-sig", errors="replace"), re.M | re.S)
        if m:
            return m.group(1).strip()
    return ""


def loaded_units():
    """{unit id (lower case): (kind, token, title, path)}: the copy of each
    unit file the game loads. Only <kind>/<id>.ini counts; files an author
    keeps in a subfolder (Backup/, Retired/) are not loaded."""
    units = {}
    for tok, title, d in providers():
        for kind in UNIT_KINDS:
            if not (d / kind).is_dir():
                continue
            for p in (d / kind).glob("*.ini"):
                uid = p.stem.lower()
                if uid.endswith(("_squadrons", "_variants")):
                    continue
                units.setdefault(uid, (kind, tok, title, p))
    return units


def unit_names():
    """{unit id (lower case): display name}, first provider in the order that
    names the unit (the Default= line the encyclopedia shows)."""
    names = {}
    for _tok, _title, d in providers():
        for f in sorted(set(NAMES.values())):
            p = d / "language_en" / f
            if not p.is_file():
                continue
            text = p.read_text(encoding="utf-8-sig", errors="replace")
            for m in re.finditer(r"^\[([^\]\r\n]+)\]([^\[]*)", text, re.M):
                d2 = re.search(r"^Default\s*=\s*([^,\r\n]+)", m.group(2), re.M)
                if d2:
                    names.setdefault(m.group(1).strip().lower(), d2.group(1).strip())
    return names


def write_encyclopedia(cat, written):
    """Gallery/encyclopedia.js: the units the encyclopedia shows a gallery
    photo for (the pictures write_profiles wrote), for the Encyclopedia tab."""
    units, names = loaded_units(), unit_names()
    indexed = {}
    for e in cat["entries"]:
        if e.get("is_winning_copy"):
            indexed.setdefault(e["unit_id"].lower(), e)
    rows = []
    for uid, aid, verdict in written:
        kind, tok, title, path = units[uid.lower()]
        e = indexed.get(uid.lower())
        utype = re.search(r"^\s*UnitType\s*=\s*(\w+)", path.read_text(encoding="utf-8-sig", errors="replace"), re.M)
        category = (e or {}).get("category") or CATEGORY.get(utype.group(1) if utype else "", "Land units")
        rows.append({"unit_id": uid, "label": names.get(uid.lower()) or (e or {}).get("label") or uid,
                     "category": category, "asset_id": aid,
                     "match": "exact" if verdict == "same_type" else "class",
                     "mod_id": tok, "mod": title})
    order = {"Ships": 0, "Submarines": 1, "Aircraft & helicopters": 2, "Land units": 3}
    rows.sort(key=lambda r: (order.get(r["category"], 4), r["label"].lower(), r["unit_id"]))
    data = {"note": "Units whose encyclopedia picture (ui/profiles/<unit_id>.png) is a gallery "
                    "photograph. match: exact = the unit's own type, class = a photo of its class "
                    "or family. mod: the mod whose unit file the game loads.",
            "units": rows}
    text = publish.publish_text("window.ENCYCLOPEDIA=" + json.dumps(data, ensure_ascii=False,
                                                                     separators=(",", ":")) + ";\n")
    left = publish.leftovers(text)
    if left:
        sys.exit(f"encyclopedia.js: SEST left in {left[:3]}")
    (OUT / "Gallery" / "encyclopedia.js").write_text(text, encoding="utf-8")


if __name__ == "__main__":
    main()
