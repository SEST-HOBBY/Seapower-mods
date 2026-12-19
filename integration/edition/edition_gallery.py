#!/usr/bin/env python3
"""Write the edition's Gallery overrides from the canonical Gallery.

The edition (build_edition.py) leaves out the 21 photographs the MNO author
supplied without a recorded source or licence (content-audit.json omits
them). The Gallery files that name those photographs ship as overrides:

  Gallery/catalogue.js                the 21 assets removed; the unit and
                                      system records that used them become
                                      photo gaps; distribution_photo_omissions
                                      lists them; the summary is recounted.
  Gallery/PHOTO_CREDITS.txt           their credit blocks removed, and a note
                                      saying so under the title.
  Gallery/data/unit_image_mapping.csv their rows become photo gaps; every
                                      other line is kept byte for byte.
  Gallery/gallery.js                  the canonical file: it needs no change
                                      (its Encyclopedia tab already skips
                                      pictures whose photograph is absent).

GPT made these by hand on 30 Nov 2026, so every gallery rebuild meant a
manual merge. This makes them from the canonical bytes instead, and records
those bytes in overrides/BASIS.json, so build_edition.py accepts them.

    python3 integration/edition/edition_gallery.py [--canonical <dist>] [--check]

--check writes nothing and fails if an override is out of date.
"""
import argparse
import csv
import hashlib
import io
import json
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
sys.path.insert(0, str(ROOT / "integration" / "gallery"))
import publish  # noqa: E402

OVERRIDES = HERE / "overrides"
AUDIT = HERE / "gpt-20261130" / "content-audit.json"
CAT_NOTE = ("No photo is included in this distribution: source/licence evidence was not "
            "recorded for the supplied replacement.")
CSV_NOTE = "No image included: supplied photo source/licence was not recorded."
PATHS = ("Gallery/catalogue.js", "Gallery/PHOTO_CREDITS.txt", "Gallery/data/unit_image_mapping.csv",
         "Gallery/gallery.js")


def sha(b):
    return hashlib.sha256(b).hexdigest()


def omitted_photos(canonical):
    """{asset id: shipped file} of the photographs the edition leaves out:
    content-audit's omitted Gallery images, under the names the published
    Gallery gives them (*_sest.* became *_author.*)."""
    audit = json.loads(AUDIT.read_text(encoding="utf-8"))
    files = {publish.publish_path(f["path"][len("Gallery/"):]) for f in audit["files"]
             if f["action"] == "omit" and f["path"].startswith("Gallery/images/")}
    cat = publish.read_catalogue((canonical / "Gallery/catalogue.js").read_text(encoding="utf-8"))
    out = {a["asset_id"]: a["file"] for a in cat["assets"] if a["file"] in files}
    missing = files - set(out.values())
    if missing:
        sys.exit(f"omitted Gallery images with no catalogue record: {sorted(missing)[:5]}")
    return out


def catalogue(data, gone):
    cat = publish.read_catalogue(data.decode("utf-8"))
    cat["assets"] = [a for a in cat["assets"] if a["asset_id"] not in gone]
    for rec in cat["entries"] + cat["systems"]:
        if rec.get("asset_id") in gone:
            rec.update(asset_id=None, image_file=None, mapping_status="photo_gap", mapping_note=CAT_NOTE)
    cat["distribution_photo_omissions"] = sorted(gone)
    return publish.write_catalogue(publish.recount(cat)).encode("utf-8")


def credits(data, gone):
    text = data.decode("utf-8")
    head, _, body = text.partition("\n\n")
    blocks = body.split("\n\n")
    kept = [b for b in blocks if b.split(" — ", 1)[0].strip() not in gone]
    if len(blocks) - len(kept) != len(gone):
        sys.exit(f"PHOTO_CREDITS.txt: found {len(blocks) - len(kept)} of the {len(gone)} omitted blocks")
    note = (f"{len(gone)} photographs supplied without a recorded source or licence are not "
            "included in this distribution; the units they pictured show no photograph.")
    return (head + "\n\n" + note + "\n\n" + "\n\n".join(kept)).encode("utf-8")


def mapping(data, gone):
    bom = data.startswith(b"\xef\xbb\xbf")
    text = data.decode("utf-8-sig")
    nl = "\r\n" if "\r\n" in text else "\n"
    lines = text.split(nl)
    head = next(csv.reader([lines[0]]))
    col = {k: i for i, k in enumerate(head)}
    hits = 0
    for i, line in enumerate(lines[1:], 1):
        if not line.strip():
            continue
        cells = next(csv.reader([line]))
        if cells[col["asset_id"]] not in gone:
            continue
        cells[col["asset_id"]] = cells[col["image_file"]] = ""
        cells[col["mapping_status"]], cells[col["mapping_note"]] = "photo_gap", CSV_NOTE
        buf = io.StringIO()
        csv.writer(buf, lineterminator="").writerow(cells)
        lines[i] = buf.getvalue()
        hits += 1
    out = nl.join(lines)
    return (b"\xef\xbb\xbf" if bom else b"") + out.encode("utf-8"), hits


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--canonical", type=Path, default=ROOT / "integration/dist/SEST_Integration")
    ap.add_argument("--check", action="store_true")
    a = ap.parse_args()
    gone = omitted_photos(a.canonical)
    canon = {p: (a.canonical / p).read_bytes() for p in PATHS}
    made = {"Gallery/catalogue.js": catalogue(canon["Gallery/catalogue.js"], gone),
            "Gallery/PHOTO_CREDITS.txt": credits(canon["Gallery/PHOTO_CREDITS.txt"], gone),
            "Gallery/gallery.js": canon["Gallery/gallery.js"]}
    made["Gallery/data/unit_image_mapping.csv"], rows = mapping(canon["Gallery/data/unit_image_mapping.csv"], gone)
    for p, b in made.items():
        left = publish.leftovers(b.decode("utf-8-sig"))
        if left:
            sys.exit(f"{p}: SEST left in {left[:3]}")
    basis = json.loads((OVERRIDES / "BASIS.json").read_text(encoding="utf-8"))
    stale = [p for p in PATHS if basis.get(p) != sha(canon[p])
             or not (OVERRIDES / p).is_file() or (OVERRIDES / p).read_bytes() != made[p]]
    if a.check:
        if stale:
            sys.exit("out of date: " + ", ".join(stale) + " (run integration/edition/edition_gallery.py)")
        print(f"Gallery overrides up to date ({len(gone)} photos omitted)")
        return
    for p in PATHS:
        (OVERRIDES / p).parent.mkdir(parents=True, exist_ok=True)
        (OVERRIDES / p).write_bytes(made[p])
        basis[p] = sha(canon[p])
    (OVERRIDES / "BASIS.json").write_text(json.dumps(basis, indent=1, sort_keys=True) + "\n", encoding="utf-8")
    print(f"wrote {len(PATHS)} Gallery overrides: {len(gone)} photos omitted, {rows} index rows made photo gaps"
          + (f"; updated {', '.join(stale)}" if stale else "; no change"))


if __name__ == "__main__":
    main()
