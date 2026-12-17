#!/usr/bin/env python3
"""Make one of SEST's own GCO commander portraits from a licensed photograph.

Dynamic Campaign Mod's portraits are 384 x 480 pictures, head and shoulders.
This cuts a 4:5 box out of the original file, scales it to 384 x 480 and
writes it as mno_<navy>_<nn>.png beside gco_commanders/commanders.json, then
prints the entry to add to that file's "portraits" list, with the original's
SHA-256 and the crop so anyone can make the same picture again from the same
file. build_gco_commanders.py refuses an entry without them, and a licence
that is not on its list.

    python3 integration/world-sandbox/make_gco_portrait.py <original> mno_rn_01.png \\
        --box X,Y,W,H --navy rn --rank vice_admiral --from 2015 \\
        --credit "..." --licence "CC BY 4.0" --source https://commons.wikimedia.org/wiki/File:... \\
        [--subject "Vice Admiral ..."] [--to 2030] [--source-file https://upload.wikimedia.org/...]

--box is the head-and-shoulders box in the original's pixels: X, Y of its top
left corner, then width and height. A box that is not 4:5 is grown around its
centre to 4:5 (never shrunk), then kept inside the picture. A box smaller than
the output is refused unless --upscale is given: a blown-up face looks worse
than DCM's painted one. The original is read, never written. Output is
deterministic: same original and box, same bytes.

--source-file is the https address of the exact file read, when that is not
the original named on the file page: Wikimedia serves busy clients only its
standard thumbnail sizes, so a picture may be cut from the 960-pixel copy.
The entry then records it as sourceFile, and sourceSha256 and crop are that
file's.
"""
import argparse
import hashlib
import io
import json
import sys
from pathlib import Path

from PIL import Image, ImageOps

HERE = Path(__file__).resolve().parent
SOURCE = HERE / "gco_commanders"
SIZE = (384, 480)
MIN_SCALE = 0.8  # the box may be at most this much smaller than 384 x 480


def fit_box(box, width, height):
    """Grow (x, y, w, h) around its centre to the smallest 4:5 box holding it, inside the picture."""
    x, y, w, h = box
    k = max(-(-w // 4), -(-h // 5), 1)
    if 4 * k > width or 5 * k > height:
        k = min(width // 4, height // 5)
    nw, nh = 4 * k, 5 * k
    nx = min(max(int(round(x + w / 2 - nw / 2)), 0), width - nw)
    ny = min(max(int(round(y + h / 2 - nh / 2)), 0), height - nh)
    return [nx, ny, nw, nh]


def make(original, box, upscale=False):
    data = Path(original).read_bytes()
    image = Image.open(io.BytesIO(data))
    image = ImageOps.exif_transpose(image).convert("RGB")
    crop = fit_box(box, *image.size)
    if not upscale and (crop[2] < SIZE[0] * MIN_SCALE or crop[3] < SIZE[1] * MIN_SCALE):
        raise ValueError(f"box {crop[2]} x {crop[3]} is too small for {SIZE[0]} x {SIZE[1]}; "
                         "find a larger original or pass --upscale")
    x, y, w, h = crop
    picture = image.crop((x, y, x + w, y + h)).resize(SIZE, Image.LANCZOS)
    out = io.BytesIO()
    picture.save(out, "PNG", optimize=True)
    return out.getvalue(), crop, hashlib.sha256(data).hexdigest()


def main(argv=None):
    a = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    a.add_argument("original")
    a.add_argument("file", help="mno_<navy>_<nn>.png")
    a.add_argument("--box", required=True, help="X,Y,W,H in the original's pixels")
    a.add_argument("--navy", required=True)
    a.add_argument("--rank", choices=["captain", "flag1", "rear_admiral", "vice_admiral"])
    a.add_argument("--from", dest="from_", type=int)
    a.add_argument("--to", type=int)
    a.add_argument("--credit", required=True)
    a.add_argument("--licence", required=True)
    a.add_argument("--source", required=True)
    a.add_argument("--subject")
    a.add_argument("--source-file", help="https address of the exact file read, if not the page's original")
    a.add_argument("--upscale", action="store_true")
    a.add_argument("--out", default=str(SOURCE), help="folder to write the PNG to (default: gco_commanders)")
    args = a.parse_args(argv)
    box = [int(v) for v in args.box.split(",")]
    if len(box) != 4:
        a.error("--box takes X,Y,W,H")
    png, crop, sha = make(args.original, box, args.upscale)
    Path(args.out, args.file).write_bytes(png)
    entry = {"file": args.file, "navy": args.navy}
    for k, v in (("rank", args.rank), ("from", args.from_), ("to", args.to)):
        if v is not None:
            entry[k] = v
    entry.update({"kind": "photograph", "subject": args.subject, "credit": args.credit, "licence": args.licence,
                  "source": args.source, "sourceSha256": sha, "crop": crop})
    if args.source_file:
        entry["sourceFile"] = args.source_file
    if entry["subject"] is None:
        del entry["subject"]
    json.dump(entry, sys.stdout, ensure_ascii=False)
    print()


if __name__ == "__main__":
    main()
