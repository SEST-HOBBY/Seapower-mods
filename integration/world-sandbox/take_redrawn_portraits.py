#!/usr/bin/env python3
"""Put the redrawn commander portraits in the place of GCO's photographs and paintings.

2 Jan 2027, the owner: "just take these images and utilize." Two sets, both
kept outside the repository (project files, portraits/redrawn-20270102):

- a folder with one picture per portrait, under the portrait's own file name,
  redrawn with OpenAI image generation from the photograph or painting here;
- one sheet per navy in SHEETS, two rows of four painted officers without gaps,
  made with Google Gemini. The eighth officer is the third once more, sterner,
  and is left out.

Later the same day the owner sent a third set: the 35 painted officers once
more, in new poses (MNO-Fictional-Officers-v4.zip). Its pictures replace those
of the first two; the sheets stay the source they were made from.

    python3 integration/world-sandbox/take_redrawn_portraits.py <folder> <folder with the sheets> <folder with the third set>
    python3 integration/world-sandbox/build_gco_commanders.py

An entry keeps its source, credit and licence, which are the photograph's, and
gets "redrawn": what redrew it. cut_gco_sheet.py leaves redrawn paintings alone.
"""
import hashlib
import io
import json
import shutil
import sys
from pathlib import Path

from PIL import Image

import cut_gco_sheet as cutter

WITH = "OpenAI image generation"
# navy: (the sheet's name, its SHA-256)
SHEETS = {
    "egyptian": ("Gemini_Generated_Image_edb92c1db18345ca.jpeg", "3b970e33450f2d949851901893f3c7528e0065231afcbde270bc841f4e0a37ab"),
    "qatari": ("Gemini_Generated_Image_edb92c1db18345ca (1).jpeg", "51848377e3fd9dcb4a728559d49867354cb6209918d20976e569f79708d15cf1"),
    "kuwaiti": ("Gemini_Generated_Image_edb92c1db18345ca (2).jpeg", "63eb5d47189f36905ed1c4cbb2322f707f8b398ae363937a8b2c572d75fc436c"),
    "kpan": ("Gemini_Generated_Image_edb92c1db18345ca (3).jpeg", "dfe7bf0e3f27de33384e9a4deffd44baf1d568362717212c030474886c1471ce"),
}
CELL, CROP = (639.5, 800), (628, 785)  # the crop stays clear of the seams


def main(folder, sheets, painted):
    path = cutter.SOURCE / "commanders.json"
    text = path.read_text(encoding="utf-8")
    portraits = json.loads(text)["portraits"]
    by_hash = {hashlib.sha256(d).hexdigest(): d for d in (p.read_bytes() for p in Path(sheets).iterdir() if p.is_file())}
    images = {navy: Image.open(io.BytesIO(by_hash[sha])).convert("RGB") for navy, (_, sha) in SHEETS.items()}
    for p in portraits:
        if p["navy"] in SHEETS:
            place = int(p["file"].rsplit("_", 1)[1][:2]) - 1
            x, y = round(place % 4 * CELL[0]) + 6, place // 4 * CELL[1] + 7
            p.pop("edited", None)
            p.update({"source": SHEETS[p["navy"]][0], "sourceSha256": SHEETS[p["navy"]][1], "crop": [x, y, *CROP],
                      "redrawn": "Google Gemini"})
            (cutter.SOURCE / p["file"]).write_bytes(cutter.picture(images[p["navy"]], p["crop"]))
        else:
            shutil.copyfile(Path(folder) / p["file"], cutter.SOURCE / p["file"])
            p["redrawn"] = WITH
        if p["kind"] == "painting":
            shutil.copyfile(Path(painted) / p["file"], cutter.SOURCE / p["file"])
            p["redrawn"] = WITH
    path.write_text(cutter.with_portraits(text, portraits), encoding="utf-8", newline="\n")
    print(f"{len(portraits)} portraits redrawn, {sum(p['kind'] == 'painting' for p in portraits)} of them painted officers")


if __name__ == "__main__":
    main(*sys.argv[1:])
