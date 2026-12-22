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
    appearance (the first one wins), so the profile name carries the MNO
    version: a later release adds a new profile instead of a dead duplicate.
  - "//" and "#" start a comment anywhere in a line, so nothing in the
    block may contain them.

The list rows of LOAD-ORDER.txt are the single source: this script derives
the block from them and rewrites everything from the PASTE-IN heading to the
end of the file. --check (what the test runs) fails if the block, the
header count or the row numbering has drifted.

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


def version(text):
    m = re.match(r"MODERN NAVAL OPERATIONS (\d+(?:\.\d+)+) ", text)
    if not m:
        raise ValueError("first line does not name the MNO version")
    return m.group(1)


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


def profile_name(ver):
    return f"MNO {ver}"


def block(ids, ver):
    lines = [f"[LoadOrderProfile_{profile_name(ver)}]", f"NumberOfModFiles={len(ids)}"]
    lines += [f"Mod{i}Directory={w}" for i, w in enumerate(ids, 1)]
    text = "\n".join(lines) + "\n"
    assert "//" not in text and "#" not in text
    return text


def section(ids, ver):
    name = profile_name(ver)
    return (
        f"{HEADING}\n"
        "\n"
        "The Mod Manager's Mod Profiles can set the whole list above in\n"
        f"one go. The lines at the end of this file are that list as a\n"
        f"profile named {name}. To add it:\n"
        "\n"
        "1. Let Steam finish downloading, start Sea Power once to the main\n"
        "   menu, then quit.\n"
        "2. With the game closed, press Windows key + R, paste\n"
        "   %USERPROFILE%\\AppData\\LocalLow\\Triassic Games\\Sea Power\n"
        "   and press Enter. Right-click usersettings.ini (it may appear as\n"
        "   usersettings) and choose Open with > Notepad.\n"
        "3. Go to the very end of usersettings.ini, start a new line, and\n"
        f"   paste everything from [LoadOrderProfile_{name}] to the last\n"
        "   line of this file. Change nothing else. Save and close.\n"
        "4. Start the game and open the Mod Manager. Under Mod Profiles,\n"
        f"   press Load next to {name}: MNO Loader and Modern Naval\n"
        "   Operations move to the top and the list falls into this order.\n"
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
        "The same steps are pinned on MNO's Steam page as the discussion\n"
        f"\"Paste-in load order for MNO {ver}\".\n"
        "\n"
        "Pasted it twice, or an older MNO profile is in the file? The game\n"
        "reads only the first section of each name, so remove the extra copy\n"
        "or delete the old profile in the Mod Manager.\n"
        "\n"
        + block(ids, ver)
    )


def build(text):
    list_part, _ = split(text)
    ids = [w for _, w, _ in rows(list_part)]
    return list_part.rstrip("\n") + "\n\n\n" + section(ids, version(text))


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
        sys.stdout.write(block(ids, version(text)))
        return 0
    want = build(text)
    if a.check:
        if text != want:
            print(f"PROBLEM {a.file.name}: the paste-in section does not match the list; "
                  "run tools/make_load_order_profile.py")
            return 1
        print(f"ok: {len(rows(list_part))} mods, profile {profile_name(version(text))}")
        return 0
    if text != want:
        a.file.write_text(want, encoding="utf-8", newline="\n")
        print(f"wrote {a.file}")
    else:
        print("unchanged")
    return 0


if __name__ == "__main__":
    sys.exit(main())
