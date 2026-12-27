#!/usr/bin/env python3
"""Keep the paste-in Mod Profile at the end of the player's LOAD-ORDER.txt.

Players asked for MNO's load order as text to paste into usersettings.ini.
Sea Power 0.9.3 Build 261216 has Mod Profiles in its Mod Manager: a section
[LoadOrderProfile_<name>] in usersettings.ini that "Mod Profiles" lists and
applies in one go. MNO ships its tested order as such a section, so a player
appends it to the END of usersettings.ini (nothing in the file is replaced)
and applies it in the game. The game then writes [LoadOrder] itself.

How the game reads it (Seapower-Scripts.dll 261216, FileManager.
ApplyLoadOrderProfile and IniHandler.ReadFileToIni):
  - NumberOfModFiles=N, then Mod1Directory .. ModNDirectory; entries past N
    are not read. Each value is "folder[,True|False[,workshop id]]": a missing
    flag means ticked, and a Workshop item's folder name is its id, so
    "Mod1Directory=3857664985" is enough.
  - Listed mods move to the top in this order; every mod the profile does not
    list is switched off. Mods the player has not downloaded are skipped.
  - A section name already seen in the file is ignored on its second
    appearance (the first one wins).
  - "//" and "#" start a comment anywhere in a line, so nothing in the
    block may contain them.

The profile has the name of the entry MNO itself keeps in Mod Profiles
(LoadOrderOffer.cs), "MNO recommended order", and no version. MNO writes that
entry fresh from the installed LOAD-ORDER.txt at every Load, so a pasted one
cannot grow old. Up to 1.2.13 the name carried the version ("MNO 1.2.11"):
those profiles stayed behind after an update, and loading one switched off
the mods that had joined since.

The list rows of LOAD-ORDER.txt are the single source: this script derives
the block from them and rewrites everything from the PASTE-IN heading to the
end of the file, and puts the version of _info.ini in the first line. --check
(what the test runs) fails if the block, the version, the header count or the
row numbering has drifted.

    python3 tools/make_load_order_profile.py            # rewrite the section
    python3 tools/make_load_order_profile.py --check    # verify only
    python3 tools/make_load_order_profile.py --print    # the block alone
"""
import argparse
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
LOAD_ORDER = ROOT / "integration" / "edition" / "overrides" / "LOAD-ORDER.txt"
INFO = LOAD_ORDER.with_name("_info.ini")
PROFILE = "MNO recommended order"  # LoadOrderOfferRules.Name
MNO = "3849057685"
MNO_LOADER = "3857664985"  # lib/common.ps1 $MnoLoaderWorkshopId
HEADING = "PASTE-IN VERSION FOR USERSETTINGS.INI"
ROW = re.compile(r"^\s*(\d+)\.\s+(\(Required\)|\d{9,10})\s+(.+?)\s*$")


def split(text):
    """(list part, paste section or '') of LOAD-ORDER.txt."""
    i = text.find(HEADING)
    if i < 0:
        return text, ""
    return text[:i], text[i:]


def mno_version():
    """The version in the item's _info.ini, which the Mod Manager shows."""
    m = re.search(r"^Description=MNO (\d+(?:\.\d+)+)\. ", INFO.read_text(encoding="utf-8"), re.M)
    if not m:
        raise ValueError(f"{INFO.name} does not start its description with the MNO version")
    return m.group(1)


def stamp(list_part, ver):
    """The list with ver in its first line."""
    out, n = re.subn(r"\A(MODERN NAVAL OPERATIONS )\d+(?:\.\d+)+(?= )", rf"\g<1>{ver}", list_part)
    if not n:
        raise ValueError("first line does not name the MNO version")
    return out


def rows(list_part):
    out = []
    for line in list_part.splitlines():
        m = ROW.match(line)
        if not m:
            continue
        num, wid, name = int(m.group(1)), m.group(2), m.group(3)
        if wid == "(Required)":
            if "MNO Loader" not in name:
                raise ValueError(f"row {num}: only MNO Loader may be listed without an id")
            wid = MNO_LOADER
        out.append((num, wid, name))
    return out


def problems(list_part):
    found = []
    rs = rows(list_part)
    nums = [n for n, _, _ in rs]
    if nums != list(range(1, len(rs) + 1)):
        found.append("rows are not numbered 1..N without gaps")
    ids = [w for _, w, _ in rs]
    dup = sorted({w for w in ids if ids.count(w) > 1})
    if dup:
        found.append("listed twice: " + ", ".join(dup))
    if ids[:2] != [MNO_LOADER, MNO]:
        found.append("MNO Loader must be row 1 and Modern Naval Operations row 2")
    m = re.search(r"^(\d+) entries, top of the list first", list_part, re.M)
    if not m or int(m.group(1)) != len(rs):
        found.append(f"header count does not match the {len(rs)} rows")
    return found


def block(ids):
    lines = [f"[LoadOrderProfile_{PROFILE}]", f"NumberOfModFiles={len(ids)}"]
    lines += [f"Mod{i}Directory={w}" for i, w in enumerate(ids, 1)]
    text = "\n".join(lines) + "\n"
    assert "//" not in text and "#" not in text
    return text


def section(ids):
    return (
        f"{HEADING}\n"
        "\n"
        f"Only needed when Mod Profiles does not list {PROFILE}.\n"
        "The lines at the end of this file are the list above under that\n"
        "name. To add it:\n"
        "\n"
        "1. Let Steam finish downloading, start Sea Power once to the main\n"
        "   menu, then quit.\n"
        "2. With the game closed, press Windows key + R, paste this line and\n"
        "   press Enter; the settings open in Notepad:\n"
        "notepad \"%USERPROFILE%\\AppData\\LocalLow\\Triassic Games\\Sea Power\\usersettings.ini\"\n"
        "3. Go to the very end of the file, start a new line, and paste\n"
        f"   everything from [LoadOrderProfile_{PROFILE}]\n"
        "   to the last line of this file. Change nothing else. Save and\n"
        "   close.\n"
        "4. Start the game and open the Mod Manager. Under Mod Profiles,\n"
        f"   press Load next to {PROFILE}: MNO Loader and\n"
        "   Modern Naval Operations move to the top and the list falls into\n"
        "   this order.\n"
        "   Optional Pacific 2027 portraits in GCO: subscribe to the main\n"
        "   Pacific 2027 campaign (3820272150). Steam lists Pacific 2027\n"
        "   Extras (3855294021) among that campaign's Required Items, and\n"
        "   may download it too. MNO reads the portraits from the main\n"
        "   campaign, not Extras. For an isolated GCO portrait test only,\n"
        "   tick the main campaign at the bottom and leave Extras off.\n"
        "   The main campaign DLL must actually load; this combination\n"
        "   is not verified for gameplay. Do not play Pacific 2027's own\n"
        "   campaigns without its author's required items. Neither mod\n"
        "   is required by MNO's standard profile.\n"
        "   U.S. Navy 2027 Capabilities is a separate mod.\n"
        "5. Press Accept, then Restart in Keel's box. The game saves the\n"
        "   list and starts again with it.\n"
        "6. Keel asks you to Trust MNO Loader the first time, and again\n"
        "   after an MNO Loader update. Press Trust. Missed it? At the\n"
        "   main menu click Keel's card at the bottom left (or press\n"
        "   Ctrl+Shift+K). If the report starts with \"Waiting for your\n"
        "   OK: MNO Loader\", press Trust there and restart the game.\n"
        "\n"
        "Pasted it before? The game reads only the first section of a name.\n"
        f"Press Delete next to {PROFILE} in the Mod Manager,\n"
        "close the game, then paste the new one.\n"
        "\n"
        "Loading a profile switches off every mod the profile does not\n"
        "list. Your other mods stay at the bottom: tick the ones you want\n"
        "before you press Accept.\n"
        "\n"
        "Then leave the order as it is. The red ! beside Modern Naval\n"
        "Operations lists its Required Items as \"Must load above this mod\",\n"
        "and the one beside MNO Loader names Keel: both are expected, ignore\n"
        "them. The fix behind the ! (\"Move dependencies above this mod\") and\n"
        "the Sort button both put those mods above MNO, and then their files\n"
        "win over MNO's fixes.\n"
        "\n"
        + block(ids)
    )


def build(text, ver):
    list_part = stamp(split(text)[0], ver)
    ids = [w for _, w, _ in rows(list_part)]
    return list_part.rstrip("\n") + "\n\n\n" + section(ids)


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--file", type=Path, default=LOAD_ORDER)
    g = ap.add_mutually_exclusive_group()
    g.add_argument("--check", action="store_true", help="verify only; exit 1 on drift")
    g.add_argument("--print", action="store_true", help="print the profile block alone")
    a = ap.parse_args(argv)
    text = a.file.read_text(encoding="utf-8")
    list_part, _ = split(text)
    found = problems(list_part)
    if found:
        print("\n".join("PROBLEM " + p for p in found))
        return 1
    if a.print:
        ids = [w for _, w, _ in rows(list_part)]
        sys.stdout.write(block(ids))
        return 0
    want = build(text, mno_version())
    if a.check:
        if text != want:
            print(f"PROBLEM {a.file.name}: the paste-in section or the version in the first line "
                  "is out of date; run tools/make_load_order_profile.py")
            return 1
        print(f"ok: MNO {mno_version()}, {len(rows(list_part))} mods, profile {PROFILE}")
        return 0
    if text != want:
        a.file.write_text(want, encoding="utf-8", newline="\n")
        print(f"wrote {a.file}")
    else:
        print("unchanged")
    return 0


if __name__ == "__main__":
    sys.exit(main())
