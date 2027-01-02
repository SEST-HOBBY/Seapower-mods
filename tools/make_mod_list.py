#!/usr/bin/env python3
"""Write the mod list players read: what each required mod is for, and what changed.

    python3 tools/make_mod_list.py            # write MOD-LIST.txt and docs/MOD-LIST.md
    python3 tools/make_mod_list.py --check    # verify only (what the test runs)
    python3 tools/make_mod_list.py --steam    # the same list as a Steam discussion post

Where it comes from:
  LOAD-ORDER.txt              which mods, their order and their names
  _info.ini                   the MNO version in the heading
  data/mod-list.tsv           per mod: group, the version it joined in, author, what it is for
  data/mod-list-changes.tsv   mods that left and why, and notes about mods that stay

Adding a mod: put it in LOAD-ORDER.txt and give it a line in mod-list.tsv.
Removing one: take it out of LOAD-ORDER.txt, move its line out of mod-list.tsv
and write in mod-list-changes.tsv why it left. Then run this script. --check
stops on a mod without a line, a line without a mod, a mod that left without a
reason, or lists of required mods that disagree with each other.
"""
import argparse
import json
import re
import sys
import textwrap
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import make_load_order_profile as order  # noqa: E402

ROOT = Path(__file__).resolve().parents[1]
OVERRIDES = ROOT / "integration" / "edition" / "overrides"
MODS = ROOT / "data" / "mod-list.tsv"
CHANGES = ROOT / "data" / "mod-list-changes.tsv"
WATCH = ROOT / "data" / "workshop-watch.json"
TEXT = OVERRIDES / "MOD-LIST.txt"
PAGE = ROOT / "docs" / "MOD-LIST.md"
PAGE_URL = "https://github.com/SEST-HOBBY/Seapower-mods/blob/feature/mno-r16/docs/MOD-LIST.md"
ITEM = "https://steamcommunity.com/sharedfiles/filedetails/?id="
OWN = (order.MNO_LOADER, order.MNO)
STEAM_LIMIT = 8000   # characters in one Steam discussion post
STEAM_VERSIONS = 2   # how many versions' changes the Steam post repeats
STEAM_JOINED = 5     # more mods than this joining at once are named, not described, in the Steam post
GROUPS = {
    "tools": "Loaders, tools and windows",
    "campaign": "Campaign and resupply",
    "shared": "Shared packs and forces of several nations",
    "usa": "United States",
    "europe": "Europe",
    "russia": "Russia and the Soviet Union",
    "china": "China",
    "pacific": "Japan, Korea, Taiwan, Australia and South-East Asia",
    "world": "India, Pakistan, the Middle East, Africa and South America",
    "civil": "Civilian traffic, wildlife and scenery",
}


class Mod:
    def __init__(self, slot, wid, name, group, since, author, purpose):
        self.slot, self.wid, self.name, self.group = slot, wid, name, group
        self.since, self.author, self.purpose = since, author, purpose


def number(version):
    return tuple(int(part) for part in version.split("."))


def table(text, columns, name):
    """The rows of one of the two tab-separated files."""
    rows = []
    for at, line in enumerate(text.splitlines(), 1):
        if not line.strip() or line.startswith("#"):
            continue
        cells = [cell.strip() for cell in line.split("\t")]
        if len(cells) != columns or not all(cells):
            raise ValueError(f"{name} line {at}: {columns} filled columns wanted, separated by tabs")
        rows.append(cells)
    return rows


def collect(load_order, mods_text, changes_text, version, required):
    """(mods, changes, problems). changes is [(version, id, name, text)]."""
    listed = [row for row in order.rows(order.split(load_order)[0]) if row[1] not in OWN]
    names = {wid: name for _, wid, name in listed}
    found, details = [], {}
    for wid, group, since, author, purpose in table(mods_text, 5, MODS.name):
        if wid in details:
            found.append(f"{MODS.name} has {wid} twice")
        details[wid] = (group, since, author, purpose)
        if group not in GROUPS:
            found.append(f"{wid}: no group called {group}")
        if since != "-" and (not re.fullmatch(r"\d+(\.\d+)+", since) or number(since) > number(version)):
            found.append(f"{wid}: joined in {since}, but this is MNO {version}")
        if len(purpose) > 160 or not purpose.endswith("."):
            found.append(f"{wid}: what it is for should be a sentence of at most 160 characters")
    changes = [tuple(row) for row in table(changes_text, 4, CHANGES.name)]
    for ver, wid, name, _ in changes:
        if not re.fullmatch(r"\d+(\.\d+)+", ver) or number(ver) > number(version):
            found.append(f"{CHANGES.name}: {name} changed in {ver}, but this is MNO {version}")
    for wid, name in names.items():
        if wid not in details:
            found.append(f"{wid} {name} is in LOAD-ORDER.txt and has no line in {MODS.name}")
    for wid in details:
        if wid not in names:
            found.append(f"{wid} has a line in {MODS.name} and is not in LOAD-ORDER.txt; "
                         f"if it left, say why in {CHANGES.name}")
    for wid in sorted(set(required) ^ set(names)):
        found.append(f"{wid} is in only one of LOAD-ORDER.txt and data/{WATCH.name} (REQUIRED-MODS.txt)")
    mods = [Mod(slot, wid, name, *details[wid]) for slot, wid, name in listed if wid in details]
    return mods, changes, found


def history(mods, changes):
    """[(version, joined mods, [(reason, [names])], [(name, note)])], newest first."""
    here = {mod.wid for mod in mods}
    versions = {mod.since for mod in mods if mod.since != "-"} | {row[0] for row in changes}
    out = []
    for version in sorted(versions, key=number, reverse=True):
        left, notes = {}, []
        for ver, wid, name, text in changes:
            if ver != version:
                continue
            if wid in here:
                notes.append((name, text))
            else:
                left.setdefault(text, []).append(name)
        out.append((version, [mod for mod in mods if mod.since == version], list(left.items()), notes))
    return out


def told(version, past):
    """The history with an entry for this version, also when nothing changed."""
    if past and past[0][0] == version:
        return past
    return [(version, [], [], [])] + past


def lines_of(entry):
    """One version's changes as plain sentences."""
    _, joined, left, notes = entry
    out = [f"Joined: {mod.name}. {mod.purpose}" for mod in joined]
    out += [f"Left: {', '.join(names)}. {reason}" for reason, names in left]
    out += [f"{name}: {text}" for name, text in notes]
    return out or ["No mod joined or left."]


def grouped(mods):
    for key, title in GROUPS.items():
        members = sorted((mod for mod in mods if mod.group == key), key=lambda mod: mod.name.casefold())
        if members:
            yield title, members


def text_file(mods, past, version):
    def wrap(text, first, rest):
        return textwrap.fill(text, 76, initial_indent=first, subsequent_indent=rest,
                             break_long_words=False, break_on_hyphens=False)
    out = [f"MODERN NAVAL OPERATIONS {version} - mod list", "",
           wrap(f"The {len(mods)} Workshop mods that MNO needs besides MNO Loader, what each one is for and who "
                "made it. Steam offers them all when you subscribe to MNO.", "", ""), "",
           wrap("The number in front is the place in the load order. To set the order, press Load next to \"MNO "
                "recommended order\" in the Mod Manager; LOAD-ORDER.txt has the steps.", "", ""), "",
           "", "WHAT CHANGED"]
    for entry in told(version, past):
        out += ["", f"MNO {entry[0]}"] + [wrap(line, "  - ", "    ") for line in lines_of(entry)]
    for title, members in grouped(mods):
        out += ["", "", f"{title.upper()} ({len(members)})", ""]
        for mod in members:
            joined = "" if mod.since == "-" else f" Joined in {mod.since}."
            out += [wrap(f"{mod.name} ({mod.wid}), by {mod.author}", f"{mod.slot:4d}. ", "      "),
                    wrap(mod.purpose + joined, "      ", "      ")]
    return "\n".join(out) + "\n"


def cell(text):
    return re.sub(r"([\\|<>\[\]*_])", r"\\\1", text)


def page(mods, past, version):
    out = [f"# Mod list of Modern Naval Operations {version}", "",
           "<!-- Written by tools/make_mod_list.py. Edit data/mod-list.tsv, not this page. -->", "",
           f"These are the {len(mods)} Workshop mods that MNO needs besides MNO Loader, what each one is for and "
           "who made it. Steam offers them all when you subscribe to MNO.", "",
           "The first column is the place in the load order. To set the order, press Load next to "
           "\"MNO recommended order\" in the Mod Manager.", "", "## What changed"]
    for entry in told(version, past):
        out += ["", f"### MNO {entry[0]}", ""] + [f"- {cell(line)}" for line in lines_of(entry)]
    for title, members in grouped(mods):
        out += ["", f"## {title} ({len(members)})", "", "| # | Mod | By | What it is for | Joined |", "|--:|---|---|---|---|"]
        out += [f"| {mod.slot} | [{cell(mod.name)}]({ITEM}{mod.wid}) | {cell(mod.author)} | {cell(mod.purpose)} | "
                f"{'' if mod.since == '-' else mod.since} |" for mod in members]
    return "\n".join(out) + "\n"


def steam_post(mods, past, version):
    """A Steam discussion post: the latest changes, then every mod's name by group."""
    for versions in range(STEAM_VERSIONS, 0, -1):
        post = steam_text(mods, told(version, past)[:versions], version)
        if len(post) <= STEAM_LIMIT:
            break
    return post


def steam_text(mods, entries, version):
    out = [f"The {len(mods)} Workshop mods that MNO {version} needs besides MNO Loader. What each one is for and who "
           f"made it: [url={PAGE_URL}]the full mod list[/url].", ""]
    marked = set()
    for entry in entries:
        lines = lines_of(entry)
        if len(entry[1]) > STEAM_JOINED:
            marked |= {mod.wid for mod in entry[1]}
            lines = [f"Joined: {len(entry[1])} mods, marked with + below."] + lines[len(entry[1]):]
        out += [f"[b]Changed in MNO {entry[0]}[/b]", "[list]"] + [f"[*]{line}" for line in lines] + ["[/list]", ""]
    for title, members in grouped(mods):
        names = (("+ " if mod.wid in marked else "") + mod.name for mod in members)
        out += [f"[b]{title} ({len(members)})[/b]", "; ".join(names), ""]
    return "\n".join(out).rstrip("\n") + "\n"


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    what = parser.add_mutually_exclusive_group()
    what.add_argument("--check", action="store_true", help="verify only; exit 1 on a problem")
    what.add_argument("--steam", action="store_true", help="print the list as a Steam discussion post")
    args = parser.parse_args(argv)
    version = order.mno_version()
    required = [entry["id"] for entry in json.loads(WATCH.read_text(encoding="utf-8"))["required"]]
    mods, changes, found = collect(order.LOAD_ORDER.read_text(encoding="utf-8"), MODS.read_text(encoding="utf-8"),
                                   CHANGES.read_text(encoding="utf-8"), version, required)
    past = history(mods, changes)
    post = steam_post(mods, past, version)
    if len(post) > STEAM_LIMIT:
        found.append(f"the Steam post has {len(post)} characters; one post holds {STEAM_LIMIT}")
    wanted = {TEXT: text_file(mods, past, version), PAGE: page(mods, past, version)}
    if args.check:
        found += [f"{path.name} is out of date; run tools/make_mod_list.py" for path, text in wanted.items()
                  if not path.is_file() or path.read_text(encoding="utf-8") != text]
    if found:
        print("\n".join("PROBLEM " + problem for problem in found))
        return 1
    if args.steam:
        sys.stdout.write(post)
        return 0
    if not args.check:
        for path, text in wanted.items():
            path.write_text(text, encoding="utf-8", newline="\n")
            print(f"wrote {path.relative_to(ROOT)}")
    print(f"ok: MNO {version}, {len(mods)} mods")
    return 0


if __name__ == "__main__":
    sys.exit(main())
