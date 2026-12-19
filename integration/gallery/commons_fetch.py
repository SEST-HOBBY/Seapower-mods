#!/usr/bin/env python3
"""Find and fetch Wikimedia Commons photos for the gallery from the build
machine, as tools/image-acquisition does on the gaming PC.

From the build machine (December 2026) Commons' API answers 429 almost
every time (the address is shared), but its rendered pages do not: category
pages, file pages and resized copies through commons.wikimedia.org/w/thumb.php
at Wikimedia's standard widths (originals on upload.wikimedia.org answer 429
"use thumbnail images in sizes listed on https://w.wiki/GHai"). So this reads the pages: the
gallery boxes of a category for names and sizes, and a file page's licence
templates (the ones Commons' own metadata is built from) for its licence,
author and caption. The output is the kit's: downloaded/ and
ACQUIRED_IMAGES.csv, which commons_photos.py intake reads.

Three steps, all writing only inside <kit>:

    python3 integration/gallery/commons_fetch.py candidates <targets.tsv> <kit>
        for every target, lists the files of its source (a Category:...,
        its "General views of ..." subcategory first and other
        subcategories one level down, or a search string), and saves the
        best few by name and shape as small previews with contact sheets
        (<kit>/sheets/) for a person to look at.

    python3 integration/gallery/commons_fetch.py fetch <picks.tsv> <kit>
        reads each picked file's page, refuses it unless its licence is one
        the kit accepts (public domain, CC0, CC BY, CC BY-SA, OGL; never NC
        or ND), it is at least 750 x 400 and not up for deletion, downloads
        it (at most 1920 px wide, through thumb.php) into <kit>/downloaded/
        and writes ACQUIRED_IMAGES.csv with its Commons credit and licence.

    python3 integration/gallery/commons_photos.py intake <kit> <review.csv>
        (the existing step) takes the approved ones into the gallery.

targets.tsv columns: group, unit_ids (separated by ;), label, source
(Category:... or a search string), want (optional words that should be in
the title or caption, separated by ;). picks.tsv columns: group, file
(File:...), plus the targets' unit_ids and label.

Only real photographs: a picture whose name or caption says drawing,
render, model, map and the like is refused, and every pick is looked at
before it is approved. The request carries a plain tool name and no details
of the person running it.
"""
import csv
import hashlib
import html
import re
import sys
import time
from pathlib import Path
from urllib.error import HTTPError, URLError
from urllib.parse import quote, unquote, urlencode
from urllib.request import Request, urlopen

WIKI = "https://commons.wikimedia.org/wiki/"
INDEX = "https://commons.wikimedia.org/w/index.php"
THUMB = "https://commons.wikimedia.org/w/thumb.php"
UA = "MNO-gallery-photo-fetch/1.0 (Wikimedia Commons attribution check; python-urllib)"
MAX_WIDTH = 1920
PER_TARGET = 8
STANDARD_WIDTHS = (960, 1280, 1920)   # Wikimedia's listed thumbnail widths we use (w.wiki/GHai)
PREVIEW_WIDTH = 330
PAGE_GAP = 1.5      # seconds between page requests
NOT_PHOTO = re.compile(r"(?i)\b(logo|flag of|diagram|map|sketch|illustration|infographic|insignia|badge|"
                       r"drawing|screenshot|render(ing)?|3d model|scale model|model of|poster|coat of arms|"
                       r"schematic|silhouette|cross.section|painting|artist|mock-?up|patch|emblem|seal of|"
                       r"stamp|postcard|blueprint|plan view|line art|cutaway)\b|\.svg$|\.tiff?$|\.gif$")
GOOD = re.compile(r"(?i)\b(underway|under way|transits?|transiting|steams?|steaming|sails?|sailing|departs?|"
                  r"arrives?|cruising|in formation|at sea|flies|flying|in flight|takes off|taking off|"
                  r"airborne|launches|maneuvers|manoeuvres|returns? to|pulls into|starboard|port side|"
                  r"broadside|profile|aerial view)\b")
BAD = re.compile(r"(?i)\b(sailors?|crew|bridge|interior|cockpit|galley|hangar bay|ceremony|commissioning|"
                 r"change of command|mess|flight deck|repair|maintenance|cleaning|inspection|portrait|"
                 r"wardroom|engine room|close-up|closeup|detail|plaque|memorial|keel laying|christening|"
                 r"construction|launching ceremony|drydock|dry dock|scrapping|wreck|model|exhibit|museum|"
                 r"replica|toy|mural|parade|graduation|visit by|visits|tour|award|retirement)\b")


def req(url, tries=8):
    """One polite request: Commons' 429 answers are waited out (Retry-After)."""
    last = None
    for i in range(tries):
        try:
            with urlopen(Request(url, headers={"User-Agent": UA}), timeout=60) as f:
                return f.read(40_000_001)
        except (HTTPError, URLError, TimeoutError) as e:
            last = e
            if isinstance(e, HTTPError) and e.code in (400, 403, 404):
                break
            wait = 5 * 2 ** i
            if isinstance(e, HTTPError) and e.code == 429:
                try:
                    wait = max(wait, int(e.headers.get("Retry-After", "0")))
                except ValueError:
                    pass
            time.sleep(min(wait, 120))
    raise RuntimeError(f"{url}: {last}")


def page(title, **params):
    """The rendered page of a Commons title (Category:..., File:...)."""
    time.sleep(PAGE_GAP)
    url = WIKI + quote(title.replace(" ", "_"), safe=":()_,'!-.")
    if params:
        url = INDEX + "?" + urlencode({"title": title.replace(" ", "_"), **params})
    return req(url).decode("utf-8", "replace")


def strip(s):
    return re.sub(r"\s+", " ", html.unescape(re.sub(r"<[^>]*>", " ", str(s or "")))).strip()


def licence_family(short, copyrighted):
    s = (short or "").lower().replace("_", "-")
    if "noncommercial" in s or "no-derivatives" in s or re.search(r"\b(by-nc|by-nd|nc-sa|nc-nd)\b", s):
        return ""
    if "cc0" in s or "cc-zero" in s:
        return "CC0"
    if "public domain" in s or s.startswith("pd"):
        return "" if copyrighted in ("true", "1") and "public domain" not in s else "PD"
    if "cc by-sa" in s or "cc-by-sa" in s:
        return "CC BY-SA"
    if "cc by" in s or "cc-by" in s:
        return "CC BY"
    if "ogl" in s or "open government licen" in s:
        return "OGL"
    return ""


GENERAL = {}      # file -> True when it sits in a "General views of ..." category
SKIP_CAT = re.compile(r"(?i)interior|crew|people|ceremon|details?\b|bridge|flight deck|insignia|"
                      r"construction|in port|launch(ing)? of|commissioning|drawings|models?\b|"
                      r"videos?\b|logos?\b|patches|weapons?\b|helicopters? (on|aboard)|aircraft on")


def category_files(cat, depth=1, cap=300, max_cats=6):
    """[(file title, width, height)] from the rendered category pages, a
    "General views of ..." subcategory first, other subcategories one level
    down."""
    seen, files, todo = set(), {}, [(cat, 0)]
    while todo and len(files) < cap and len(seen) < max_cats:
        c, d = todo.pop(0)
        if c in seen:
            continue
        seen.add(c)
        params = {}
        while True:
            h = page(c, **params)
            for box in re.findall(r'<li class="gallerybox".*?</li>', h, re.S):
                t = re.search(r'class="galleryfilename[^"]*" title="([^"]+)"', box)
                wh = re.search(r'data-file-width="(\d+)" data-file-height="(\d+)"', box)
                if t and wh:
                    title = html.unescape(t.group(1))
                    files.setdefault(title, (int(wh.group(1)), int(wh.group(2))))
                    if "general views" in c.lower():
                        GENERAL[title] = True
            sub = h.split('id="mw-subcategories"', 1)
            if d < depth and len(sub) == 2:
                block = sub[1].split('id="mw-category-media"', 1)[0]
                for name in re.findall(r'<a href="/wiki/Category:[^"]+" title="(Category:[^"]+)"', block):
                    name = html.unescape(name)
                    if "general views" in name.lower():
                        todo.insert(0, (name, d + 1))
                    elif not SKIP_CAT.search(name):
                        todo.append((name, d + 1))
            nxt = re.search(r'<a href="/w/index\.php\?title=[^"]*?filefrom=([^"#&]+)[^"]*"[^>]*>next page</a>', h)
            if not nxt or len(files) >= cap:
                break
            params = {"filefrom": html.unescape(nxt.group(1)).replace("+", " ")}
    return [(t, w, h) for t, (w, h) in list(files.items())[:cap]]


def search_files(q, cap=100):
    """[(file title, width, height)] from Commons' rendered file search
    (Special:MediaSearch). Its page sometimes comes back with no results
    for a query that has them, so an empty answer is asked again."""
    out = []
    for attempt in range(3):
        time.sleep(PAGE_GAP + 8 * attempt)
        h = req(INDEX + "?" + urlencode({"search": q, "title": "Special:MediaSearch", "type": "image"}))
        for m in re.finditer(r'href="https://commons\.wikimedia\.org/wiki/(File:[^"]+)"',
                             h.decode("utf-8", "replace")):
            title = html.unescape(unquote(m.group(1))).replace("_", " ")
            if title not in [o[0] for o in out]:
                out.append((title, 0, 0))
        if out:
            break
    return out[:cap]


def file_info(title):
    """Licence, author, caption, size and original URL from the rendered
    file page (the same templates Commons' own metadata is read from)."""
    h = page(title)
    lic = []
    # each licence template carries hidden spans: licensetpl_short, _link,
    # _attr (any attributes on the tag); one block per element whose classes
    # include licensetpl (a table, or a div among other classes)
    for t in re.split(r'class="(?:[^"]*\s)?licensetpl(?:\s[^"]*)?"', h)[1:]:
        f = lambda k: strip((re.search(r'<(span|div|td)\b[^>]*\bclass="licensetpl(?:_|&#95;)%s"[^>]*>(.*?)</\1>'
                                       % k, t, re.S) or [None, None, ""])[2])
        lic.append({"short": f("short"), "link": f("link"), "attr": f("attr")})
    aut = re.search(r'id="fileinfotpl(?:_|&#95;)aut"[^>]*>.*?</td>\s*<td[^>]*>(.*?)</td>', h, re.S)
    desc = re.search(r'<td class="description">(.*?)</td>', h, re.S)
    size = re.search(r'class="fileInfo">\(([\d,]+) × ([\d,]+) pixels.*?mime-type">([^<]+)<', h, re.S)
    orig = re.search(r'class="fullMedia".*?href="(https://upload\.wikimedia\.org/wikipedia/commons/[^"?]+)', h, re.S)
    if not (size and orig):
        sys.exit(f"{title}: the file page did not show its size and original link")
    pick = next((l for l in lic if licence_family(l["short"], "")), {"short": "", "link": "", "attr": ""})
    return {"title": title, "width": int(size.group(1).replace(",", "")),
            "height": int(size.group(2).replace(",", "")), "mime": size.group(3).strip(),
            "url": html.unescape(orig.group(1)), "licence": pick["short"], "licence_url": pick["link"],
            "author": pick["attr"] or strip(aut.group(1) if aut else ""),
            "description": strip(desc.group(1) if desc else ""),
            "deletion": bool(re.search(r"(?i)nominated for deletion|speedy deletion|deletion request", h)),
            "all_licences": "; ".join(l["short"] for l in lic)}


def usable(ii):
    if not licence_family(ii["licence"], "") or ii["mime"] not in ("image/jpeg", "image/png"):
        return ""
    if ii["width"] < 750 or ii["height"] < 400 or ii["deletion"]:
        return ""
    if NOT_PHOTO.search(ii["title"]) or NOT_PHOTO.search(ii["description"][:200]):
        return ""
    return licence_family(ii["licence"], "")


def score(title, w, h, want):
    text = title.lower()
    s = 10 * len(GOOD.findall(text)) - 12 * len(BAD.findall(text))
    s += sum(15 for x in want if x and x.lower() in text)
    s += 8 if 1.3 <= w / max(h, 1) <= 2.4 else -8
    s += 5 if w >= 1600 else 0
    s += 25 if GENERAL.get(title) else 0
    return s


def thumb_url(title, width):
    return f"{THUMB}?{urlencode({'f': title.split(':', 1)[1], 'w': str(width)})}"


def read_tsv(path):
    with open(path, encoding="utf-8", newline="") as f:
        return [r for r in csv.DictReader(f, delimiter="\t") if (r.get("group") or "").strip()]


def candidates(targets, kit):
    from PIL import Image, ImageDraw, ImageFont
    kit = Path(kit)
    prev = kit / "previews"
    prev.mkdir(parents=True, exist_ok=True)
    rows = []
    for t in read_tsv(targets):
        src, want = t["source"].strip(), [w.strip() for w in (t.get("want") or "").split(";")]
        try:
            found = category_files(src) if src.startswith("Category:") else search_files(src)
        except RuntimeError as e:
            if not src.startswith("Category:") or "404" not in str(e):
                print(f"{t['group']}: {e}", flush=True)
                continue
            # no such category: search for its name instead
            print(f"{t['group']}: no {src}; searching for it", flush=True)
            found = search_files(src.split(":", 1)[1])
        ok = [(score(ti, w, h, want), ti, w, h) for ti, w, h in found
              if not NOT_PHOTO.search(ti) and ti.lower().endswith((".jpg", ".jpeg", ".png"))
              and (w == 0 or (w >= 750 and h >= 400))]
        ok.sort(key=lambda x: -x[0])
        print(f"{t['group']}: {len(found)} files, {len(ok)} kept", flush=True)
        for n, (s, ti, w, h) in enumerate(ok[:PER_TARGET], 1):
            name = f"{t['group']}__{n}.jpg"
            try:
                (prev / name).write_bytes(req(thumb_url(ti, PREVIEW_WIDTH)))
                time.sleep(0.5)
            except RuntimeError as e:
                print("  preview failed", e)
                continue
            rows.append({"group": t["group"], "n": n, "score": s, "file": ti,
                         "size": f"{w}x{h}", "general_view": "yes" if GENERAL.get(ti) else "",
                         "preview": f"previews/{name}", "unit_ids": t["unit_ids"], "label": t["label"]})
    with (kit / "CANDIDATES.tsv").open("w", encoding="utf-8", newline="") as f:
        w = csv.DictWriter(f, fieldnames=list(rows[0]) if rows else ["group"], delimiter="\t")
        w.writeheader()
        w.writerows(rows)
    # contact sheets: one row per target, its candidates side by side
    try:
        font = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", 13)
    except OSError:
        font = ImageFont.load_default()
    groups = list(dict.fromkeys(r["group"] for r in rows))
    (kit / "sheets").mkdir(exist_ok=True)
    TW, TH, LAB = 240, 150, 34
    for s in range(0, len(groups), 6):
        chunk = groups[s:s + 6]
        sheet = Image.new("RGB", (TW * PER_TARGET, (TH + LAB) * len(chunk)), "white")
        d = ImageDraw.Draw(sheet)
        for gi, g in enumerate(chunk):
            for r in [r for r in rows if r["group"] == g]:
                x, y = TW * (int(r["n"]) - 1), (TH + LAB) * gi
                try:
                    im = Image.open(kit / r["preview"]).convert("RGB")
                    im.thumbnail((TW - 6, TH - 4))
                    sheet.paste(im, (x + 3, y + LAB))
                except OSError:
                    pass
                d.text((x + 4, y + 2), f"{g} #{r['n']}", fill="black", font=font)
                d.text((x + 4, y + 17), r["file"][5:36], fill=(90, 90, 90), font=font)
        sheet.save(kit / "sheets" / f"sheet_{s // 6 + 1:02d}.jpg", quality=82)
    print(f"{len(rows)} candidates for {len(groups)} targets; sheets in {kit / 'sheets'}")


COLS = ["asset_group", "unit_ids", "unit_labels", "local_file", "review_state", "image_exactness_claim",
        "source_file_title", "source_page", "direct_url", "downloaded_url", "width", "height", "mime",
        "licence", "licence_url", "author", "description", "sha256", "changes", "date_checked",
        "source_mode"]


def write_acquired(path, rows):
    with path.open("w", encoding="utf-8", newline="") as f:
        w = csv.DictWriter(f, fieldnames=COLS)
        w.writeheader()
        w.writerows(rows)


def fetch(picks, kit):
    """Each pick: its page read again, then a copy at one of Wikimedia's
    standard thumbnail widths (STANDARD_WIDTHS: the widest the original
    reaches, at most MAX_WIDTH) through thumb.php, as Wikimedia asks of
    tools. ACQUIRED_IMAGES.csv is written after every file, and a pick
    already there with the same file is kept."""
    kit = Path(kit)
    down = kit / "downloaded"
    down.mkdir(parents=True, exist_ok=True)
    path = kit / "ACQUIRED_IMAGES.csv"
    rows = {}
    if path.is_file():
        with path.open(encoding="utf-8-sig", newline="") as f:
            rows = {r["asset_group"]: r for r in csv.DictReader(f)}
    for p in read_tsv(picks):
        title = p["file"].strip()
        have = rows.get(p["group"])
        if have and have["source_file_title"] == title and (kit / have["local_file"]).is_file():
            continue
        ii = file_info(title)
        if not usable(ii):
            print(f"{p['group']}: SKIPPED {title}: licence {ii['all_licences'] or 'none'}, "
                  f"{ii['width']}x{ii['height']} {ii['mime']}{', up for deletion' if ii['deletion'] else ''}")
            continue
        width = max((w for w in STANDARD_WIDTHS if w <= min(ii["width"], MAX_WIDTH)), default=0)
        if not width:
            print(f"{p['group']}: SKIPPED {title}: narrower than {STANDARD_WIDTHS[0]} px")
            continue
        url = thumb_url(title, width)
        data = req(url)
        if not (data.startswith(b"\xff\xd8") or data.startswith(b"\x89PNG\r\n\x1a\n")):
            sys.exit(f"{p['group']}: {url} did not return an image")
        changes = ("unmodified original" if width == ii["width"] else
                   f"resized to {width} px wide by the Wikimedia Commons thumbnail service")
        ext = ".png" if data.startswith(b"\x89PNG") else ".jpg"
        local = down / f"{p['group']}{ext}"
        local.write_bytes(data)
        rows[p["group"]] = {
            "asset_group": p["group"], "unit_ids": p["unit_ids"], "unit_labels": p["label"],
            "local_file": f"downloaded/{local.name}", "review_state": "CANDIDATE - visual review",
            "image_exactness_claim": "", "source_file_title": title,
            "source_page": "https://commons.wikimedia.org/wiki/" + quote(title.replace(" ", "_")),
            "direct_url": ii["url"], "downloaded_url": url, "width": ii["width"],
            "height": ii["height"], "mime": ii["mime"], "licence": ii["licence"],
            "licence_url": ii["licence_url"], "author": ii["author"],
            "description": ii["description"][:1000],
            "sha256": hashlib.sha256(data).hexdigest(), "changes": changes,
            "date_checked": time.strftime("%Y-%m-%d"), "source_mode": "file"}
        write_acquired(path, rows.values())
        print(f"{p['group']}: {title} -> {local.name} ({len(data):,} bytes, {ii['licence']}, "
              f"{ii['author'][:60]})", flush=True)
        time.sleep(1.0)
    print(f"{path} holds {len(rows)}")


if __name__ == "__main__":
    if len(sys.argv) == 4 and sys.argv[1] == "candidates":
        candidates(sys.argv[2], sys.argv[3])
    elif len(sys.argv) == 4 and sys.argv[1] == "fetch":
        fetch(sys.argv[2], sys.argv[3])
    else:
        sys.exit(__doc__)
