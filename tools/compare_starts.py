#!/usr/bin/env python3
"""Did a game start lose something an earlier start had?

    python3 tools/compare_starts.py <old Keel-log.txt> <new Keel-log.txt> [--allow TEXT ...]

Reads two logs of R.A.T.S. Keel (BepInEx/Keel-log.txt, one game start each) and
lists what the old start had and the new one does not:

  * a mod that ran and now has errors, failed, was not started or is gone;
  * a mod MNO Loader changed for this game build and now left as published;
  * a feature MNO's own plugins reported installed and no longer do;
  * a feature MNO's plugins report as off now and did not before.

Then what is new or better, for the release notes. Exit code 0 when nothing
was lost, 1 when something was, 2 when a log is not a whole start.

Before a release: play the published MNO and the candidate once each on every
supported game version, the same way (main menu, a Global Command Operations
campaign map, one battle: some features attach only there), and compare the two
logs per version. "98 running" alone does not show a lost feature: MNO 1.2.6
lost the GCO side choice with every plugin still RUNNING. A loss that is meant
is accepted by name with --allow, and belongs in the release's known issues.
Both logs must come from the same game version and the same ticked mods.
"""
import argparse
import re
import sys
from pathlib import Path

LINE = re.compile(r"^\S+ \+[\d.,]+s \[\w+ *: ?([^\]]+?) *\] (.*)$")
ROW = re.compile(r"^(RUNNING|ERRORS|FAILED|NOT STARTED): (.+)$")
LOADER = re.compile(r"^(\S+\.dll) \((.+)\)(?: changed by MNO Loader:|: .*loaded as published\.)")
OURS = re.compile(r"^\[(SEST [^\]]+|MNO[^\]]*)\] (.*)$")
OFF = re.compile(r"^(.{3,70}?) (unavailable|not installed|inactive|not hidden|stopped|off:)")
ON = re.compile(r"^(.{3,70}?)(?: installed\b|: installed\b| enabled:| attached\b| on:)")
BUILD = re.compile(r"game build (\S+) ")
RANK = {"RUNNING": 0, "ERRORS": 1, "FAILED": 2, "NOT STARTED": 2, "gone": 2}


def mod_name(text):
    """'Taigei fittings 1.3.1 (JMSDF Fleet (Workshop 38140)): why' -> (name, folder)."""
    m = re.match(r"^(.*?)(?: v?\d[\w.+-]*)? \((.*?\(Workshop (\d+)\))\)", text)
    return (m[1], m[3]) if m else (re.sub(r" v?\d[\w.+-]*(?= \()", "", text).split(": ")[0], "")


def read(path):
    start = {"mods": {}, "changed": set(), "published": set(), "on": {}, "off": {}, "build": None, "done": None, "path": path}
    for raw in Path(path).read_text(encoding="utf-8", errors="replace").splitlines():
        m = LINE.match(raw)
        if not m:
            continue
        text = m[2]
        if m[1] == "Keel":
            if row := ROW.match(text):
                key = mod_name(row[2])
                start["mods"][key] = (row[1], row[2])
            elif text.startswith("Done: "):
                start["done"] = text[6:].split(". Report")[0]
            elif found := LOADER.match(text):
                folder = re.search(r"Workshop (\d+)", found[2])
                (start["changed"] if " changed by MNO Loader:" in text else start["published"]).add((found[1], folder[1] if folder else ""))
        elif ours := OURS.match(text):
            what = ours[2]
            if b := BUILD.match(what):
                start["build"] = b[1]
            if off := OFF.match(what):
                start["off"].setdefault(off[1].strip(" :"), what)
            elif on := ON.match(what):
                start["on"].setdefault(on[1].strip(" :"), what)
    return start


def compare(old, new):
    """(losses, gains) as readable lines."""
    lost, won = [], []
    for key, (was, _) in sorted(old["mods"].items()):
        now, words = new["mods"].get(key, ("gone", ""))
        if RANK[now] > RANK[was]:
            lost.append(f"mod: {key[0]} was {was}, now {now}" + (f" ({words[:200]})" if words and now != "gone" else ""))
        elif RANK[now] < RANK[was]:
            won.append(f"mod: {key[0]} was {was}, now {now}")
    won += [f"mod: {k[0]} is new ({s})" for k, (s, _) in sorted(new["mods"].items()) if k not in old["mods"]]
    lost += [f"MNO Loader: {dll} ({folder}) was changed for this game version, now not" for dll, folder in sorted(old["changed"] - new["changed"])]
    won += [f"MNO Loader: {dll} ({folder}) is changed for this game version now" for dll, folder in sorted(new["changed"] - old["changed"])]
    lost += [f"feature: '{name}' was installed, now " + ("off: " + new["off"][name][:240] if name in new["off"] else "not reported")
             for name in sorted(old["on"].keys() - new["on"].keys())]
    lost += [f"feature: '{name}' is off now: {new['off'][name][:240]}" for name in sorted(new["off"].keys() - old["off"].keys() - old["on"].keys())]
    won += [f"feature: '{name}' is installed now" for name in sorted(new["on"].keys() - old["on"].keys())]
    return lost, won


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("old")
    ap.add_argument("new")
    ap.add_argument("--allow", action="append", default=[], metavar="TEXT", help="a loss that is meant: any loss line holding this text")
    args = ap.parse_args(argv)
    old, new = read(args.old), read(args.new)
    for start in (old, new):
        if not start["mods"] or not start["done"]:
            print(f"{start['path']}: not a whole start (no mods, or Keel did not get to its 'Done' line)")
            return 2
        print(f"{start['path']}: game {start['build'] or 'unknown'}; {start['done']}; {len(start['changed'])} changed by MNO Loader; {len(start['on'])} MNO features installed")
    if old["build"] != new["build"]:
        print(f"Different game versions ({old['build']} and {new['build']}): compare starts of the same one.")
        return 2
    lost, won = compare(old, new)
    meant = [line for line in lost if any(a in line for a in args.allow)]
    lost = [line for line in lost if line not in meant]
    for title, lines in (("LOST", lost), ("Lost, accepted", meant), ("New or better", won)):
        if lines:
            print(f"\n{title} ({len(lines)}):")
            print("\n".join("  " + line for line in lines))
    print("\nNothing was lost." if not lost else f"\n{len(lost)} lost.")
    return 1 if lost else 0


if __name__ == "__main__":
    sys.exit(main())
