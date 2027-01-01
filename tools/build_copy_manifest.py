#!/usr/bin/env python3
"""Record which of MNO's unit files are whole copies of another mod's file.

MNO ships some units whole: a copy of the author's file with MNO's lines put
in (a supply block, a repaired ammunition name, a fuel figure). The game takes
the highest file whole, so such a copy freezes the author's file at the day
MNO was built: when the author reworks the unit, players keep MNO's old copy
(Modern Dutch Navy, 30 Dec 2026: an old hull file under the author's new
model and markings).

This writes integration/beta-feature-parity/runtime/CopiesData.g.cs: for each
copy, the Workshop item it came from, a fingerprint of the author's file it
was made from and of MNO's copy, and MNO's changes key by key. In the game
(runtime/StaleCopies.cs) a copy whose author's file has changed since steps
aside: the author's file is read and MNO's changes are put on top of it.

    python3 tools/build_copy_manifest.py           write the file
    python3 tools/build_copy_manifest.py --check   fail when it is out of date
    python3 tools/build_copy_manifest.py --report  list what is and is not covered

Run it after the packs are rebuilt or mods-source is taken in, before the
Runtime is built. A file is covered when it sits in a unit folder of the
edition, is no patch, has the same path in a captured mod and shares most of
its keys with it. Files with #! directives are left as they are.
"""
import argparse
import hashlib
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
DIST = ROOT / "integration" / "dist" / "SEST_Integration"
MODS = ROOT / "mods-source"
TARGET = ROOT / "integration" / "beta-feature-parity" / "runtime" / "CopiesData.g.cs"
FOLDERS = ("vessels", "aircraft", "ammunition", "land_units", "weapons", "missiles", "torpedoes")
# MNO's own Workshop items are no authors' sources.
OWN = {"3849057685", "3812461539", "3857664985"}
# A copy keeps at least this share of the author's keys; below it the file
# only shares a name.
KEPT = 0.8


def content(raw):
    """The lines that count: trimmed, no blank and no comment lines (as the game reads them)."""
    out = []
    for line in raw.replace(b"\r", b"").split(b"\n"):
        line = line.strip(b" \t\xef\xbb\xbf")
        if not line or line.startswith((b"//", b";")) or (line.startswith(b"#") and not line.startswith(b"#!")):
            continue
        out.append(line)
    return out


def fingerprint(raw):
    return hashlib.sha256(b"\n".join(content(raw))).hexdigest()


def parse(raw):
    """Section -> {key: value}, as SeaPower.IniHandler.ReadFileToIni keeps them:
    the first value of a key wins, keys without case, a section named twice in
    one file is read once. None for a file with #! directives."""
    ini, current, seen = {}, None, set()
    for line in content(raw):
        text = line.decode("utf-8", "surrogateescape")
        if text.startswith("#!"):
            return None
        text = text.split("//")[0].split("#")[0].strip()
        if text.startswith("[") and text.rfind("]") > 1:
            name = text[1:text.rindex("]")]
            if not name or name[0] in " =-*" or name in seen:
                current = None
                continue
            seen.add(name)
            current = ini.setdefault(name, {})
            continue
        if current is None or "=" not in text:
            continue
        key, value = text.split("=", 1)
        key, value = key.strip(), "=".join(part.strip() for part in value.split("="))
        if key.lower() not in {k.lower() for k in current}:
            current[key] = value
    return ini


def delta(old, new):
    """What turns the author's file into MNO's copy: (sets, drops)."""
    sets, drops = [], []
    for section, keys in new.items():
        before = {k.lower(): v for k, v in old.get(section, {}).items()}
        for key, value in keys.items():
            if before.get(key.lower()) != value:
                sets.append((section, key, value))
    for section, keys in old.items():
        now = {k.lower() for k in new.get(section, {})}
        for key, value in keys.items():
            if key.lower() not in now:
                drops.append((section, key, value))
    return sets, drops


def sources():
    index = {}
    for mod in sorted(p for p in MODS.iterdir() if p.is_dir() and p.name not in OWN):
        for folder in FOLDERS:
            for f in sorted(mod.glob(f"{folder}/*.ini")) if (mod / folder).is_dir() else []:
                index.setdefault(f"{folder}/{f.name}".lower(), []).append((mod.name, f))
    return index


def collect():
    index, rows, skipped = sources(), [], []
    for folder in FOLDERS:
        for f in sorted((DIST / folder).glob("*.ini")) if (DIST / folder).is_dir() else []:
            rel = f"{folder}/{f.name}"
            found = index.get(rel.lower())
            if not found:
                continue
            raw = f.read_bytes()
            mine = parse(raw)
            if mine is None:
                skipped.append((rel, "has #! directives"))
                continue
            best = None
            for mod, source in found:
                theirs = parse(source.read_bytes())
                if theirs is None:
                    continue
                sets, drops = delta(theirs, mine)
                total = sum(len(k) for k in theirs.values())
                if total and (best is None or len(sets) + len(drops) < len(best[2]) + len(best[3])):
                    best = (mod, source, sets, drops, total)
            if best is None:
                skipped.append((rel, "the author's file has #! directives"))
                continue
            mod, source, sets, drops, total = best
            if any("\t" in x or "\n" in x for row in sets + drops for x in row):
                skipped.append((rel, "a value holds a tab"))
                continue
            if (total - len(drops) - sum(1 for s in sets if s[1].lower() in {k.lower() for k in parse(source.read_bytes()).get(s[0], {})})) < KEPT * total:
                skipped.append((rel, f"shares too little with {mod} ({len(sets)} set, {len(drops)} dropped of {total})"))
                continue
            rows.append((rel.lower(), mod, fingerprint(source.read_bytes()), fingerprint(raw), sets, drops))
    return rows, skipped


def render(rows):
    lines = []
    for rel, mod, theirs, mine, sets, drops in rows:
        lines.append(f"F\t{rel}\t{mod}\t{theirs}\t{mine}")
        lines += [f"+\t{s}\t{k}\t{v}" for s, k, v in sets]
        lines += [f"-\t{s}\t{k}\t{v}" for s, k, v in drops]
    text = "\n".join(lines)
    digest = hashlib.sha256(text.encode("utf-8", "surrogateescape")).hexdigest()
    body = text.replace('"', '""')
    return f"""// <auto-generated> by tools/build_copy_manifest.py from integration/dist/SEST_Integration and
// mods-source. Do not edit: rebuild the packs and run the tool. </auto-generated>
namespace Sest.RuntimeFixes;

// MNO's whole copies of other authors' unit files (StaleCopies.cs reads it).
// F: path, Workshop item, fingerprint of the author's file the copy was made
// from, fingerprint of MNO's copy. +: a key MNO sets. -: a key MNO leaves out,
// with the author's value.
internal static class CopiesData
{{
    internal const int Files = {len(rows)};
    internal const string Sha256 = "{digest}";
    internal const string Text = @"{body}";
}}
"""


def main():
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument("--check", action="store_true")
    ap.add_argument("--report", action="store_true")
    args = ap.parse_args()
    rows, skipped = collect()
    if args.report:
        for rel, mod, _, _, sets, drops in rows:
            print(f"{rel}\t{mod}\t+{len(sets)} -{len(drops)}")
        for rel, why in skipped:
            print(f"not covered: {rel}: {why}")
    text = render(rows)
    if args.check:
        if not TARGET.exists() or TARGET.read_text(encoding="utf-8", errors="surrogateescape") != text:
            sys.exit("out of date (run tools/build_copy_manifest.py): " + str(TARGET.relative_to(ROOT)))
    elif not args.report:
        TARGET.write_text(text, encoding="utf-8", errors="surrogateescape", newline="\n")
    print(f"{len(rows)} whole copies of other authors' unit files recorded, {len(skipped)} left as they are")


if __name__ == "__main__":
    main()
