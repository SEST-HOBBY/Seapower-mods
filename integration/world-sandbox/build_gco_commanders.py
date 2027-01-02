#!/usr/bin/env python3
"""Global Command Operations' look for Dynamic Campaign Mod's commanders.

GCO has no commander book of its own: Dynamic Campaign Mod (Bungalow,
Workshop 3813157776) gives it DCM's navies, traits and portraits, and those
files are shipped and kept by their author. What GCO changes is in
gco_commanders/commanders.json beside this script (its _about says why):

  * DCM portraits to hide for GCO (each by file name and the SHA-256 of the
    picture as reviewed), with a fallback so no navy loses its last picture;
  * SEST's own portraits (mno_*.jpg or .png beside it, 384 x 480 like DCM's),
    for a navy, rank and years: paintings the owner made with Google Gemini,
    cut from their sheets (cut_gco_sheet.py), or real photographs under a
    free licence with their credit, licence and file page
    (make_gco_portrait.py); each with its source's SHA-256 and the crop;
  * women's names for the navies with a woman's portrait ("sex": "f"), which
    the runtime (WorldCommanderWomen.cs) keeps with the women's faces;
  * new names and texts for DCM's traits and new names for its navies, the
    same three fields DCM's own campaign "wording" changes;
  * navies for GCO nations DCM's book has none for (addNavies): name, ranks
    and invented officers' names, as DCM's own "wording" can add a navy;
  * other campaign mods whose portraits the runtime may add, read in place
    from that mod's own folder while it is loaded and its [Runtime] switch is
    1 (external: Pacific 2027). Nothing of theirs is copied into the pack.

This checks every entry against DCM's book as taken in (mods-source/
3813157776, the image data/dcm-images.json reviews) and writes

  SEST_World_Campaign/gco_commanders/manifest.json          what the runtime applies
  SEST_World_Campaign/gco_commanders/mno_*                  SEST's own portraits
  SEST_World_Campaign/gco_commanders/GCO-COMMANDERS-READ-ME.txt  credits and what this is

The SEST runtime (integration/beta-feature-parity/runtime/WorldCommanders.cs)
applies the manifest in memory to the book of a campaign in this pack only.
Output is deterministic; a check that fails stops the build.

    python3 integration/world-sandbox/build_gco_commanders.py
"""
import hashlib
import json
import re
import shutil
import sys
import textwrap
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent.parent
SOURCE = HERE / "gco_commanders"
DCM = ROOT / "mods-source" / "3813157776"
OUT = HERE / "SEST_World_Campaign" / "gco_commanders"
RANKS = {"captain", "flag1", "rear_admiral", "vice_admiral"}
SIZE = (384, 480)
OWN = re.compile(r"^mno_[a-z0-9_]+\.(png|jpg)$")
HEX64 = re.compile(r"^[0-9a-f]{64}$")
# Roles a DCM fork may tag its portraits with (Pacific 2027's Fork/Portraits.cs).
ROLES = {"flag", "surface", "submariner", "carrier", "aviator", "airbase_staff", "ground", "any"}
EXTERNAL_KEYS = {"id", "title", "author", "workshop", "assembly", "folder", "switch", "navies", "skipRoles", "skipSex", "why"}
# Free licences that allow a cropped, scaled copy in a free mod, with the
# deed the read-me points to. Nothing NonCommercial (the pack is free, but a
# Workshop item is not a licence-checked NC use) and nothing NoDerivatives (a
# crop is a derivative). The owner, 16 Dec 2026: real licensed photos only.
LICENCES = {
    "Public domain (US government work)": "https://commons.wikimedia.org/wiki/Template:PD-USGov",
    "Public domain (released by its author)": "https://commons.wikimedia.org/wiki/Template:PD-self",
    "CC0 1.0": "https://creativecommons.org/publicdomain/zero/1.0/",
    "CC BY 2.0": "https://creativecommons.org/licenses/by/2.0/",
    "CC BY 2.5 in": "https://creativecommons.org/licenses/by/2.5/in/deed.en",
    "CC BY 3.0": "https://creativecommons.org/licenses/by/3.0/",
    "CC BY 3.0 cl": "https://creativecommons.org/licenses/by/3.0/cl/deed.en",
    "CC BY 4.0": "https://creativecommons.org/licenses/by/4.0/",
    "CC BY-SA 2.0": "https://creativecommons.org/licenses/by-sa/2.0/",
    "CC BY-SA 3.0": "https://creativecommons.org/licenses/by-sa/3.0/",
    "CC BY-SA 4.0": "https://creativecommons.org/licenses/by-sa/4.0/",
    "UK Open Government Licence v3.0": "https://www.nationalarchives.gov.uk/doc/open-government-licence/version/3/",
    "Government of Japan Standard Terms of Use 2.0": "https://www.digital.go.jp/en/resources/open_data/public_data_license_v1.0",
}


# SEST's own artwork, under the repository's terms (LICENSE.md, section 2).
PAINTING_LICENCE = "CC BY-NC-ND 4.0"
# A redrawn version of a share-alike photograph is shared under this licence,
# which every ShareAlike licence above allows as its later version.
SHARE_ALIKE = "CC BY-SA 4.0"
# What the terms of a government's photographs ask to be said of a changed copy.
NOTICES = {
    "UK Open Government Licence v3.0": "Contains public sector information licensed under the Open Government "
                                       "Licence v3.0. Not an official picture, and not endorsed by the Royal Navy.",
    "Government of Japan Standard Terms of Use 2.0": "An edited picture, not made by the Government of Japan.",
}
REDRAWN = {"Google Gemini", "OpenAI image generation"}
# DCM's paintings hidden only because their navy is shown by photographs.
PHOTOGRAPHED = "a painting, in a navy shown by photographs"
RANK_WORDS = [r + s for r in ("captain", "flag1", "rear_admiral", "vice_admiral") for s in ("", "Short")]
ADDED_KEYS = {"id", "name", "nations", "colour", "familyFirst", "avoid", "ranks", "first", "last"}


def fail(message):
    sys.exit("build_gco_commanders: " + message)


def load(path):
    return json.loads(path.read_text(encoding="utf-8"))


def png_size(data):
    if data[:8] != b"\x89PNG\r\n\x1a\n" or data[12:16] != b"IHDR":
        return None
    return int.from_bytes(data[16:20], "big"), int.from_bytes(data[20:24], "big")


def jpg_size(data):
    """(width, height) from a JPEG's frame header; None if it has none."""
    if data[:3] != b"\xff\xd8\xff":
        return None
    at = 2
    while at + 9 <= len(data) and data[at] == 0xFF:
        marker, length = data[at + 1], int.from_bytes(data[at + 2:at + 4], "big")
        if 0xC0 <= marker <= 0xCF and marker not in (0xC4, 0xC8, 0xCC):
            return int.from_bytes(data[at + 7:at + 9], "big"), int.from_bytes(data[at + 5:at + 7], "big")
        at += 2 + length
    return None


def picture_size(name, data):
    return jpg_size(data) if name.endswith(".jpg") else png_size(data)


def check(spec):
    """Every problem with the spec against DCM's book, as lines; none: shippable."""
    problems = []
    added = spec.get("addNavies", [])
    dcm_portraits = load(DCM / "portraits" / "manifest.json")["portraits"]
    navies = {n["id"]: n for n in load(DCM / "commanders" / "navies.json")["navies"]}
    traits = {t["id"]: t for t in load(DCM / "commanders" / "traits.json")["traits"]}
    by_file = {p["file"]: p for p in dcm_portraits}
    dcm_navies = set(navies)
    listed = {nation: n["id"] for n in navies.values() for nation in n["nations"]}
    for n in added:
        name = n.get("id", "")
        if not re.fullmatch(r"[a-z][a-z_]*", name) or name in navies:
            problems.append(f"addNavies: {name!r} is not a new id in lower-case letters")
        if set(n) - ADDED_KEYS:
            problems.append(f"addNavies {name}: unknown keys {sorted(set(n) - ADDED_KEYS)}")
        if not str(n.get("name", "")).strip() or not re.fullmatch(r"#[0-9A-F]{6}", n.get("colour", "")):
            problems.append(f"addNavies {name}: needs a name and a colour #RRGGBB")
        for nation in n.get("nations", []) or [None]:
            if nation is None or nation in listed:
                problems.append(f"addNavies {name}: nation {nation} is missing or has the navy {listed.get(nation)}")
            listed[nation] = name
        if set(n.get("ranks", {})) != set(RANK_WORDS) or not all(str(v).strip() for v in n["ranks"].values()):
            problems.append(f"addNavies {name}: ranks are {', '.join(RANK_WORDS)}")
        for k in ("first", "last"):
            if len(set(n.get(k, []))) < 10 or len(set(n[k])) != len(n[k]):
                problems.append(f"addNavies {name}: {k} needs ten names or more, each once")
        navies[name] = n
    if spec.get("format") != 1:
        problems.append("format is not 1")
    hidden = spec.get("dcmPortraits", {}).get("hide", [])
    seen = set()
    for h in hidden:
        f = h.get("file", "")
        if f in seen:
            problems.append(f"{f} is hidden twice")
        seen.add(f)
        if f not in by_file:
            problems.append(f"{f} is not in DCM's portraits/manifest.json")
        if not re.fullmatch(r"[0-9a-f]{64}", h.get("sha256", "")):
            problems.append(f"{f}: sha256 is not 64 lower-case hex digits")
        if not h.get("why", "").strip():
            problems.append(f"{f}: no reason given")
    # A navy keeps at least one picture: its own additions, its pictures not
    # hidden, else those marked fallback.
    own = spec.get("portraits", [])
    for navy in sorted({p.get("navy") for p in dcm_portraits if p.get("navy")}):
        mine = [p for p in dcm_portraits if p.get("navy") == navy]
        kept = [p for p in mine if p["file"] not in seen]
        ours = [p for p in own if p.get("navy") in (None, navy)]
        fallback = [h for h in hidden if h.get("fallback") and by_file.get(h.get("file"), {}).get("navy") == navy]
        if not kept and not ours and not fallback:
            problems.append(f"navy {navy} would have no portrait left; mark one hidden entry fallback")
    # A navy is all photographs or all paintings.
    photographed = {p.get("navy") for p in own if p.get("kind") == "photograph"}
    for navy in sorted(photographed & {p.get("navy") for p in own if p.get("kind") == "painting"}):
        problems.append(f"navy {navy} has both photographs and paintings")
    for h in hidden:
        if h.get("why") == PHOTOGRAPHED and by_file.get(h.get("file"), {}).get("navy") not in photographed:
            problems.append(f"{h.get('file')} is hidden for photographs its navy does not have")
    names = set()
    for p in own:
        f = p.get("file", "")
        if not OWN.match(f):
            problems.append(f"own portrait {f!r}: name it mno_<navy>_<nn>.png or .jpg (lower case)")
        if f in names:
            problems.append(f"own portrait {f} listed twice")
        names.add(f)
        if p.get("navy") not in navies:
            problems.append(f"{f}: navy {p.get('navy')!r} is not a DCM navy id or one of addNavies")
        if p.get("rank") is not None and p["rank"] not in RANKS:
            problems.append(f"{f}: rank {p['rank']!r} is not one of {sorted(RANKS)}")
        for k in ("from", "to"):
            if p.get(k) is not None and not isinstance(p[k], int):
                problems.append(f"{f}: {k} is not a whole year")
        for k in ("credit", "licence", "source"):
            if not str(p.get(k, "")).strip():
                problems.append(f"{f}: no {k} (who made it, its licence and where it is from)")
        painting = p.get("kind") == "painting"
        if p.get("licence") and painting and p["licence"] != PAINTING_LICENCE:
            problems.append(f"{f}: a painting is SEST's own artwork, licence {PAINTING_LICENCE}")
        if p.get("licence") and not painting and p["licence"] not in LICENCES:
            problems.append(f"{f}: licence {p['licence']!r} is not one of the free licences listed in the builder")
        if not painting and p.get("kind") != "photograph":
            problems.append(f"{f}: kind is not painting (SEST's own, owner 26 Dec 2026) or photograph")
        if p.get("redrawn") is not None and p["redrawn"] not in REDRAWN:
            problems.append(f"{f}: redrawn is not one of {sorted(REDRAWN)}")
        if p.get("sex") not in (None, "f"):
            problems.append(f"{f}: sex is 'f' or left out")
        if p.get("sex") == "f" and p.get("navy") not in spec.get("women", {}):
            problems.append(f"{f}: navy {p.get('navy')} has no women's names (women), so the runtime would not show it")
        if not painting and not str(p.get("source", "")).startswith("https://"):
            problems.append(f"{f}: source is not the https address of the file's page (its licence is read there)")
        if "sourceFile" in p and not str(p["sourceFile"]).startswith("https://"):
            problems.append(f"{f}: sourceFile is not the https address of the file the crop was made from")
        if not HEX64.match(str(p.get("sourceSha256", ""))):
            problems.append(f"{f}: no sourceSha256 (the SHA-256 of the original file the crop was made from)")
        crop = p.get("crop")
        if not (isinstance(crop, list) and len(crop) == 4 and all(isinstance(v, int) and v >= 0 for v in crop) and crop[2] > 0 and crop[3] > 0):
            problems.append(f"{f}: no crop [x, y, width, height] in the original's pixels")
        elif crop[2] * SIZE[1] != crop[3] * SIZE[0]:
            problems.append(f"{f}: crop {crop[2]} x {crop[3]} is not 4:5 like {SIZE[0]} x {SIZE[1]}")
        picture = SOURCE / f
        if not picture.is_file():
            problems.append(f"{f} is not beside commanders.json")
        elif picture_size(f, picture.read_bytes()) != SIZE:
            problems.append(f"{f} is not a {SIZE[0]} x {SIZE[1]} PNG or JPEG, as its name says")
    for navy, words in spec.get("women", {}).items():
        if navy not in navies:
            problems.append(f"women: {navy} is not a DCM navy id or one of addNavies")
            continue
        if set(words) - {"first", "last"} or len(set(words.get("first", []))) < 4:
            problems.append(f"women: {navy} gives first (four names or more) and, where they differ, last")
        both = set(words.get("first", [])) & set(navies[navy]["first"])
        if both:
            problems.append(f"women: {navy} has {sorted(both)} among its men's names")
        if set(words.get("last", {})) - set(navies[navy]["last"]):
            problems.append(f"women: {navy}: {sorted(set(words['last']) - set(navies[navy]['last']))} are not among its surnames")
        if not any(p.get("navy") == navy and p.get("sex") == "f" for p in own):
            problems.append(f"women: {navy} has no woman's portrait, so the runtime would not use the names")
    ids = set()
    for x in spec.get("external", []):
        name = x.get("id", "")
        if not re.fullmatch(r"[a-z0-9][a-z0-9-]*", name):
            problems.append(f"external {name!r}: id is not lower-case letters, digits and hyphens")
        if name in ids:
            problems.append(f"external {name} is listed twice")
        ids.add(name)
        if set(x) - EXTERNAL_KEYS:
            problems.append(f"external {name}: unknown keys {sorted(set(x) - EXTERNAL_KEYS)}")
        for k in ("title", "author", "assembly", "why"):
            if not str(x.get(k, "")).strip():
                problems.append(f"external {name}: no {k}")
        if not re.fullmatch(r"[0-9]+", str(x.get("workshop", ""))):
            problems.append(f"external {name}: workshop is not a Workshop item id")
        if not re.fullmatch(r"[A-Za-z0-9_-]+", str(x.get("folder", ""))):
            problems.append(f"external {name}: folder is not one folder name inside that mod")
        if not re.fullmatch(r"WorldCommanders[A-Za-z0-9]+", str(x.get("switch", ""))):
            problems.append(f"external {name}: switch is not a [Runtime] name WorldCommanders<Name>")
        if not x.get("navies") or any(n not in navies for n in x.get("navies", [])):
            problems.append(f"external {name}: navies must be DCM navy ids ({[n for n in x.get('navies', []) if n not in navies]})")
        if any(r not in ROLES for r in x.get("skipRoles", [])):
            problems.append(f"external {name}: skipRoles has a role a fork does not tag")
    for navy, words in spec.get("navies", {}).items():
        if navy not in dcm_navies:
            problems.append(f"navies: {navy} is not a DCM navy id")
        if set(words) - {"name"} or not str(words.get("name", "")).strip():
            problems.append(f"navies: {navy} gives only a name, not empty")
    for trait, words in spec.get("traits", {}).items():
        if trait not in traits:
            problems.append(f"traits: {trait} is not a DCM trait (only its words can change)")
        extra = set(words) - {"name", "text", "enemyText"}
        if extra or not words:
            problems.append(f"traits: {trait} gives {sorted(extra) or 'nothing'}; only name, text, enemyText")
        for k, v in words.items():
            if not str(v).strip():
                problems.append(f"traits: {trait}.{k} is empty")
    return problems


def manifest_text(spec):
    out = {k: spec[k] for k in ("_about", "format", "reviewed", "dcmImage", "dcmPortraits", "portraits", "navies", "traits")}
    if spec.get("addNavies"):
        out["addNavies"] = spec["addNavies"]
    if spec.get("women"):
        out["women"] = spec["women"]
    if spec.get("external"):
        out["external"] = spec["external"]
    return json.dumps(out, indent=1, ensure_ascii=False) + "\n"


def readme_text(spec):
    hidden = spec["dcmPortraits"]["hide"]
    in_photographed = [h for h in hidden if h["why"] == PHOTOGRAPHED]
    fallback = sum(1 for h in hidden if h.get("fallback")) - len(in_photographed)
    own = spec["portraits"]
    wrap = textwrap.TextWrapper(width=72, initial_indent="  * ", subsequent_indent="    ")
    lines = [
        "Global Command Operations: commanders",
        "",
        *textwrap.wrap("The commanders, traits and portraits of Global Command Operations are "
                       "Dynamic Campaign Mod's (Bungalow, Steam Workshop 3813157776). Nothing of "
                       "DCM's is copied here or changed on disk. This folder tells the SEST "
                       "runtime what to change in memory, for this pack's campaigns only:", 72),
        "",
        *wrap.wrap(f"{len(hidden) - fallback - len(in_photographed)} of DCM's portraits are left out, because a 2028 flag "
                   "officer would not be painted in them (working dress, flight kit, an older "
                   "uniform)" + (f"; {fallback} more stand(s) in until a navy has a better one, "
                                 "since no navy loses its last portrait." if fallback else ".")),
        *(wrap.wrap(f"{len(in_photographed)} more are left out in the navies shown by photographs, so that a "
                    "navy's officers are all photographs or all paintings.") if in_photographed else []),
        *wrap.wrap(f"{len(spec['traits'])} traits and {len(spec['navies'])} navy name(s) have new "
                   "words for a 2028 war. What each trait does is DCM's and is unchanged."),
        *(wrap.wrap(f"{len(spec['addNavies'])} nations DCM has no navy for get their own navy name, "
                    "ranks and officers' names (invented), so that their officers are no longer "
                    "shown as another country's.") if spec.get("addNavies") else []),
        "",
        *textwrap.wrap("Switch it off with WorldCommanders=0 under [Runtime] in "
                       "plugins/sest_runtime.ini: GCO then shows DCM's book exactly as shipped.", 72),
    ]
    if own:
        painted = [p for p in own if p["kind"] == "painting"]
        photographs = [p for p in own if p["kind"] != "painting"]
        lines += ["", "SEST's own portraits in this folder:", ""]
        if painted:
            women = sum(1 for p in painted if p.get("sex") == "f")
            lines += textwrap.wrap(
                f"{len(painted)} painted portraits for {len({p['navy'] for p in painted})} navies, {women} of them "
                f"of women: {', '.join(sorted({p['credit'] for p in painted}))}. The officers are invented and show "
                f"no real person. {PAINTING_LICENCE}, as SEST's other artwork.", 72)
            again = sorted({p["navy"] for p in painted if p.get("redrawn") == "OpenAI image generation"})
            if again:
                whole = len(again) == len({p["navy"] for p in painted})
                lines += textwrap.wrap(f"Redrawn with OpenAI image generation: {'all of them' if whole else ', '.join(again)}.", 72)
            if spec.get("women"):
                lines += textwrap.wrap("Navies with a woman's portrait have women's names too, and an officer's name "
                                       "and face go together.", 72)
        redrawn = [p for p in photographs if p.get("redrawn")]
        if redrawn:
            shared = sum(1 for p in redrawn if "BY-SA" in p["licence"])
            lines += [""] + textwrap.wrap(
                f"{len(redrawn)} portraits of real officers, redrawn from photographs with "
                f"{' and '.join(sorted({p['redrawn'] for p in redrawn}))}. They are not photographs: backgrounds, "
                "uniforms, badges, rank marks and name tags can differ from the photograph. Each line names the "
                f"photographer, the photograph's licence and its page. {shared} are made from share-alike photographs; "
                f"those redrawn versions, and only those, are shared under {SHARE_ALIKE} ({LICENCES[SHARE_ALIKE]}), as "
                f"their line says. The others are SEST's artwork, {PAINTING_LICENCE}; the photographer's terms stay on "
                "what is theirs.", 72) + [""] + textwrap.wrap(
                "The appearance of U.S. Department of War (DoW) visual information does not imply or constitute DoW "
                "endorsement. No photographer, navy or government has approved these portraits.", 72) + [""]
        for p in photographs:
            who = f" of {p['subject']}" if p.get("subject") else ""
            if p.get("redrawn"):
                lines += textwrap.wrap(
                    f"{p['file']}: portrait{who}, redrawn with {p['redrawn']} from the photograph by {p['credit']}, "
                    f"{p['licence']} ({LICENCES[p['licence']]}). From {p['source']}. Changed: cropped and redrawn."
                    + (f" This portrait is shared under {SHARE_ALIKE} ({LICENCES[SHARE_ALIKE]})." if "BY-SA" in p["licence"] else "")
                    + (f" {NOTICES[p['licence']]}" if p["licence"] in NOTICES else ""), 72,
                    initial_indent="  ", subsequent_indent="      ", break_long_words=False, break_on_hyphens=False)
                continue
            lines += textwrap.wrap(f"{p['file']}: {p['kind']}{who} by {p['credit']}, {p['licence']} "
                                   f"({LICENCES[p['licence']]}). From {p['source']}, cropped and "
                                   f"scaled to {SIZE[0]} x {SIZE[1]}.", 72,
                                   initial_indent="  ", subsequent_indent="      ", break_long_words=False,
                                   break_on_hyphens=False)
        if any(p["kind"] == "photograph" for p in own):
            lines += [""] + textwrap.wrap(
                f"The {'portraits listed above' if redrawn else 'photographs'} show real officers, used only as likenesses. A commander's "
                "name, rank, career, strengths and flaws in the game are made up by the "
                "campaign and say nothing about the person pictured.", 72)
    else:
        lines += ["", "SEST has not added portraits of its own yet."]
    for x in spec.get("external", []):
        lines += [""] + textwrap.wrap(
            f"{x['title']} ({x['author']}, Steam Workshop {x['workshop']}): when that mod is loaded "
            f"and {x['switch']}=1 is under [Runtime], GCO also shows its portraits for "
            f"{', '.join(x['navies'])}, read from that mod's own {x['folder']} folder. None of its "
            f"files are in this pack; the portraits are its author's, shown with their agreement. "
            f"MNO ships {x['switch']}=1; {x['switch']}=0 turns them off.", 72)
    return "\n".join(lines) + "\n"


def main():
    spec = load(SOURCE / "commanders.json")
    problems = check(spec)
    if problems:
        fail("\n  " + "\n  ".join(problems))
    if OUT.exists():
        shutil.rmtree(OUT)
    OUT.mkdir(parents=True)
    (OUT / "manifest.json").write_text(manifest_text(spec), encoding="utf-8", newline="\n")
    (OUT / "GCO-COMMANDERS-READ-ME.txt").write_text(readme_text(spec), encoding="utf-8", newline="\n")
    for p in spec["portraits"]:
        shutil.copyfile(SOURCE / p["file"], OUT / p["file"])
    digest = hashlib.sha256((OUT / "manifest.json").read_bytes()).hexdigest()[:8]
    print(f"wrote {OUT.relative_to(ROOT)}: {len(spec['dcmPortraits']['hide'])} DCM portraits hidden, "
          f"{len(spec['portraits'])} own, {len(spec['traits'])} traits and {len(spec['navies'])} navy reworded (manifest {digest})")


if __name__ == "__main__":
    main()
