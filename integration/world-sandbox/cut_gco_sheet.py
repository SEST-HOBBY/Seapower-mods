#!/usr/bin/env python3
"""Cut SEST's painted portrait sheets into GCO's commander portraits.

A sheet is a picture with rows of seven painted officers on a plain dark
background, as a rule one nation a row with two women in it. This finds the
cells by that background, cuts the largest 4:5 box from the top of each (the
cap stays whole, the loss is at the chest), scales it to 384 x 480 like
Dynamic Campaign Mod's portraits and writes mno_<navy>_<nn>.jpg, nn being the
officer's place in the nation's row. JPEG, not PNG: a painted face is 60 KB instead of 350 KB and
looks the same at this size.

gco_commanders/sheets.json lists the sheets in use and what is in them. The
sheets themselves are not in the repository (30 MB); keep them together in a
folder and give it here:

    python3 integration/world-sandbox/cut_gco_sheet.py <folder with the sheets>
    python3 integration/world-sandbox/build_gco_commanders.py

Every sheet is found by its SHA-256, whatever the copy is called. All
paintings are cut again: their pictures and their entries in commanders.json's
"portraits" are replaced, photographs and everything else stay. The same
sheets give the same entries.

To swap a nation's row for a new sheet: move its line in sheets.json from the
old sheet to the new one (write null where it was), give the new sheet its
file name, leave its sha256 out (this fills it in), and run both commands.
A row is {"navy": id} with, where needed, "women": the women's places when
they are not 6 and 7, "skip": places to leave out, each with the reason, and
"crowns": for a nation without one, the box round the royal crown Gemini put on a cap
badge ([left, top, right, bottom] in the finished picture), which is painted
over with the badge's black cloth; the anchor and wreath stay. Where the crown
runs into the wreath, give two boxes in a list. "marks": lines
[[x, y], ...] along fresh cuts on a face, painted over with the skin beside.
"boards": for a dark jacket whose navy wears its rank on the sleeve, both
shoulders as {"edge": [[x, y], ...], "depth": n}: the jacket's upper edge from
left to right and how far below it the shoulder board's gold reaches, which is
painted over with the jacket's cloth. "stars": the box round a mark inside the
red star of a cap badge, which is painted over with the star's red.

A row of officers from several nations, made to fill gaps or to replace single
faces, has "faces" where the others have "navy": [navy, place] for each of
them, the place being the one the officer takes in that nation's own row.
Everything else in such a row goes by where the officer stands on the sheet.
Such a row may be shorter than seven, so a sheet of 2 x 2 or 1 x 4 larger
faces works too: it has two rows of two "faces", or one of four.
The nation's own row must have the replaced place under "skip".

Paintings redrawn since (take_redrawn_portraits.py, "redrawn" in their entry)
are not cut again; take "redrawn" out of a navy's entries to go back to its sheet.
"""
import argparse
import hashlib
import io
import json
from pathlib import Path

from PIL import Image, ImageChops, ImageDraw

HERE = Path(__file__).resolve().parent
SOURCE = HERE / "gco_commanders"
SIZE = (384, 480)
COLUMNS, WOMEN = 7, [6, 7]
CLOTH = 62  # a badge's black cloth is no lighter than this
JACKET = 46  # nor a dark jacket's than this
INSET = 3  # the painted edge of a cell blends into the background
CREDIT = "SocRefleX27 / SEST-DEV, generated with Google Gemini"
LICENCE = "CC BY-NC-ND 4.0"


def runs(flags, least):
    """[start, end) of each run of False (not background) at least `least` long."""
    found, start = [], None
    for i, background in enumerate(list(flags) + [True]):
        if not background and start is None:
            start = i
        elif background and start is not None:
            if i - start >= least:
                found.append((start, i))
            start = None
    return found


def background_lines(mask, axis):
    """For each column (axis 0) or row (axis 1): is nearly all of it background?"""
    width, height = mask.size
    line = mask.resize((width, 1) if axis == 0 else (1, height), Image.BOX)
    return [v >= 235 for v in line.tobytes()]


def cells(image, counts):
    """The cells of a sheet as (x0, y0, x1, y1), row by row; counts: how many faces each row has."""
    corner = Image.new("RGB", image.size, image.getpixel((2, 2)))
    red, green, blue = ImageChops.difference(image, corner).split()
    far = ImageChops.lighter(ImageChops.lighter(red, green), blue)
    mask = far.point(lambda v: 255 if v <= 26 else 0)
    width, height = image.size
    rows = runs(background_lines(mask, 1), height // 6)
    if len(rows) != len(counts):
        raise ValueError(f"found {len(rows)} rows, not {len(counts)}")
    found = []
    for (y0, y1), count in zip(rows, counts):
        columns = runs(background_lines(mask.crop((0, y0, width, y1)), 0), width // 12)
        if len(columns) != count:
            raise ValueError(f"found {len(columns)} faces in the row at {y0}, not {count}")
        found.append([(x0, y0, x1, y1) for x0, x1 in columns])
    return found


def crop_of(cell):
    """The largest 4:5 box at the top of a cell, centred across it: [x, y, width, height]."""
    x0, y0, x1, y1 = cell
    x0, y0, x1, y1 = x0 + INSET, y0 + INSET, x1 - INSET, y1 - INSET
    k = min((x1 - x0) // 4, (y1 - y0) // 5)
    return [x0 + (x1 - x0 - 4 * k) // 2, y0, 4 * k, 5 * k]


def round_about(spots, by):
    return {(x + i, y + j) for x, y in spots for i in range(-by, by + 1) for j in range(-by, by + 1)}


def fill(face, spots, ring):
    """Let the shade of the pixels in `ring` run in over `spots` until it is even."""
    pixels = face.load()
    ring = sorted(ring)
    middle = tuple(sorted(pixels[p][c] for p in ring)[len(ring) // 2] for c in range(3))
    shade = {p: pixels[p] for p in ring}
    shade.update((p, middle) for p in spots)
    near = {(x, y): [q for q in ((x - 1, y), (x + 1, y), (x, y - 1), (x, y + 1)) if q in shade] for x, y in spots}
    for _ in range(60):
        shade.update({p: tuple(sum(shade[q][c] for q in n) / len(n) for c in range(3)) for p, n in near.items()})
    for p in spots:
        pixels[p] = tuple(round(v) for v in shade[p])


def without_crown(face, box):
    """Paint what is bright inside `box` over with the dark cloth around it.

    box is [left, top, right, bottom) in the finished 384 x 480 picture, drawn
    round the crown on a cap badge. A bright patch that reaches the box's left,
    right or top edge belongs to the wreath or the cap and stays.
    """
    left, top, right, bottom = box
    light = face.convert("L").load()
    area = {(x, y) for y in range(top, bottom) for x in range(left, right)}
    todo, crown, others = {p for p in area if light[p] > CLOTH}, set(), set()
    while todo:
        patch = edge = {todo.pop()}
        while edge:
            edge = round_about(edge, 1) & todo
            todo -= edge
            patch = patch | edge
        if any(x in (left, right - 1) or y == top for x, y in patch):
            others |= patch
        else:
            crown |= patch
    if not crown:
        raise ValueError(f"no crown in {box}")
    # Three more pixels all round for the paint's soft edge, but not into the wreath or the cap.
    crown = (round_about(crown, 3) & area) - round_about(others, 1)
    fill(face, crown, [p for p in round_about(crown, 1) - crown if light[p] <= CLOTH and p[1] < bottom])
    return face


def without_mark(face, line):
    """Paint a cut or a red mark on the skin over with the skin round it. line: its [x, y] points in the finished picture."""
    drawn = Image.new("1", face.size)
    ImageDraw.Draw(drawn).line([tuple(p) for p in line], fill=1, width=4)
    x0, y0, x1, y1 = drawn.getbbox()
    mark = {(x, y) for y in range(y0, y1) for x in range(x0, x1) if drawn.getpixel((x, y))}
    fill(face, mark, round_about(mark, 1) - mark)
    return face


def red(pixel):
    return pixel[0] > 90 and pixel[1] < 50


def without_star_mark(face, box):
    """Paint a mark inside a red star over with the red round it. box: [left, top, right, bottom) in the finished picture."""
    left, top, right, bottom = box
    pixels = face.load()
    mark = {(x, y) for y in range(top, bottom) for x in range(left, right)}
    ring = [p for p in round_about(mark, 1) - mark if red(pixels[p])]
    if len(ring) < (right - left + bottom - top) or all(red(pixels[p]) for p in mark):
        raise ValueError(f"no mark in a red star in {box}")
    fill(face, mark, ring)
    return face


def golden(pixel):
    red, green, blue = pixel
    return red - blue > 42 and green - blue > 16 and red - green < 75


def without_board(face, edge, depth):
    """Paint the gold of a shoulder board over with the dark jacket's cloth.

    edge: the jacket's upper edge as [x, y] points from left to right; the gold
    is looked for down to `depth` pixels below it, so the flag and the
    background above stay as they are.
    """
    pixels, light, width = face.load(), face.convert("L").load(), face.size[0]
    belt, below = set(), set()
    for (x0, y0), (x1, y1) in zip(edge, edge[1:]):
        for x in range(x0, min(x1 + 1, width)):
            top = y0 + (y1 - y0) * (x - x0) / (x1 - x0)
            belt |= {(x, y) for y in range(round(top) - 3, round(top) + depth)}
            below |= {(x, y) for y in range(round(top), round(top) + depth)}
    not_cloth = {p for p in below if light[p] > JACKET or pixels[p][0] > pixels[p][2] + 2}
    gold = {p for p in not_cloth if golden(pixels[p])}
    if not gold:
        raise ValueError(f"no gold below {edge}")
    # The paint's soft edge goes with it, and the pixel or two of gold that stand above the line.
    spots = not_cloth & round_about(gold, 4)
    spots |= {p for p in round_about(gold, 1) & belt if golden(pixels[p]) and light[p] < 150}
    spots = {(x, y) for x, y in spots if {(x - 1, y), (x + 1, y), (x, y - 1), (x, y + 1)} & spots}
    ring = round_about(spots, 1) - spots
    fill(face, spots, [p for p in ring if p[0] in range(width) and light[p] <= JACKET and pixels[p][0] <= pixels[p][2]])
    return face


def picture(image, crop, crowns=(), marks=(), boards=(), stars=()):
    x, y, w, h = crop
    face = image.crop((x, y, x + w, y + h)).resize(SIZE, Image.LANCZOS)
    for box in crowns:
        face = without_crown(face, box)
    for line in marks:
        face = without_mark(face, line)
    for board in boards:
        face = without_board(face, board["edge"], board["depth"])
    for box in stars:
        face = without_star_mark(face, box)
    out = io.BytesIO()
    face.save(out, "JPEG", quality=90, subsampling=0, optimize=True)
    return out.getvalue()


def width_of(row):
    """How many officers stand in a row of sheets.json: as many as "faces" names, else seven."""
    return len(row["faces"]) if row and "faces" in row else COLUMNS


def faces_of(row):
    """(where the officer stands on the sheet, navy, place in the navy's own row) for each face of a row in use."""
    faces = row.get("faces") or [[row["navy"], place] for place in range(1, COLUMNS + 1)]
    return [(at, navy, place) for at, (navy, place) in enumerate(faces, 1) if str(at) not in row.get("skip", {})]


def cut(data, sheet, photographed=()):
    """[(entry, picture bytes)] for the faces of one sheet of sheets.json, but for the navies shown by photographs."""
    image = Image.open(io.BytesIO(data)).convert("RGB")
    made = []
    for row, found in zip(sheet["rows"], cells(image, [width_of(row) for row in sheet["rows"]])):
        if row is None:
            continue
        for at, navy, place in faces_of(row):
            if navy in photographed:
                continue
            crop = crop_of(found[at - 1])
            entry = {"file": f"mno_{navy}_{place:02d}.jpg", "navy": navy}
            if at in row.get("women", WOMEN):
                entry["sex"] = "f"
            entry.update({"kind": "painting", "credit": CREDIT, "licence": LICENCE, "source": sheet["name"],
                          "sourceSha256": sheet["sha256"], "crop": crop})
            crowns = row.get("crowns", {}).get(str(at), [])
            if crowns and not isinstance(crowns[0], list):
                crowns = [crowns]
            marks = row.get("marks", {}).get(str(at), [])
            boards = row.get("boards", {}).get(str(at), [])
            stars = [row["stars"][str(at)]] if str(at) in row.get("stars", {}) else []
            edits = [text for done, text in ((crowns, "royal crown painted out of the cap badge"), (marks, "cuts on the skin painted over"),
                                             (boards, "shoulder boards painted out of the dark jacket"),
                                             (stars, "mark painted out of the cap badge's star")) if done]
            if edits:
                entry["edited"] = "; ".join(edits)
            made.append((entry, picture(image, crop, crowns, marks, boards, stars)))
    return made


def find(sheets, folder):
    """Each sheet's bytes, by its SHA-256, or by its name when sheets.json has no hash for it yet."""
    files = {p: p.read_bytes() for p in sorted(Path(folder).iterdir()) if p.is_file()}
    by_hash = {hashlib.sha256(d).hexdigest(): d for d in files.values()}
    found = []
    for sheet in sheets:
        if "sha256" in sheet:
            data = by_hash.get(sheet["sha256"])
        else:
            data = next((d for p, d in files.items() if p.name == sheet["name"]), None)
        if data is None:
            raise SystemExit(f"cut_gco_sheet: {sheet['name']} ({sheet.get('sha256', 'no hash yet')}) is not in {folder}")
        sheet["sha256"] = hashlib.sha256(data).hexdigest()
        found.append(data)
    return found


def with_portraits(text, portraits):
    """commanders.json with its "portraits" list replaced, one entry a line, and not another byte changed."""
    start = text.index('"portraits": [') + len('"portraits": [')
    end = text.index("\n  ]", start)
    return text[:start] + ",".join("\n    " + json.dumps(p, ensure_ascii=False) for p in portraits) + text[end:]


def sheets_text(book):
    """sheets.json with a row a line."""
    out = ["{", f'  "_about": {json.dumps(book["_about"], ensure_ascii=False)},', f'  "photographs": {json.dumps(book["photographs"])},', '  "sheets": [']
    for i, sheet in enumerate(book["sheets"]):
        rows = ",\n".join("      " + json.dumps(r, ensure_ascii=False) for r in sheet["rows"])
        out.append(f'    {{"name": {json.dumps(sheet["name"], ensure_ascii=False)}, "sha256": "{sheet["sha256"]}", "rows": [\n{rows}\n    ]}}'
                   + ("," if i + 1 < len(book["sheets"]) else ""))
    return "\n".join(out + ["  ]", "}"]) + "\n"


def main(argv=None):
    a = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    a.add_argument("folder", help="the folder with the sheets")
    folder = a.parse_args(argv).folder
    book = json.loads((SOURCE / "sheets.json").read_text(encoding="utf-8"))
    text = (SOURCE / "commanders.json").read_text(encoding="utf-8")
    before = json.loads(text)["portraits"]
    redrawn = {p["navy"] for p in before if p["kind"] == "painting" and "redrawn" in p}
    made = [face for data, sheet in zip(find(book["sheets"], folder), book["sheets"]) for face in cut(data, sheet, redrawn.union(book["photographs"]))]
    names = [entry["file"] for entry, _ in made]
    if len(set(names)) != len(names):
        raise SystemExit(f"cut_gco_sheet: two faces have the same navy and place: {sorted({n for n in names if names.count(n) > 1})}")
    for p in before:
        if p["kind"] == "painting" and "redrawn" not in p:
            (SOURCE / p["file"]).unlink(missing_ok=True)
    for entry, data in made:
        (SOURCE / entry["file"]).write_bytes(data)
    kept = [p for p in before if p["kind"] != "painting" or "redrawn" in p]
    (SOURCE / "commanders.json").write_text(with_portraits(text, kept + [e for e, _ in made]), encoding="utf-8", newline="\n")
    (SOURCE / "sheets.json").write_text(sheets_text(book), encoding="utf-8", newline="\n")
    print(f"{len(made)} faces of {len({e['navy'] for e, _ in made})} navies from {len(book['sheets'])} sheets")


if __name__ == "__main__":
    main()
