#!/usr/bin/env python3
"""Does a new version of another author's mod still fit MNO's add-ons to it?

    python3 tools/author_contracts.py <references folder> <mod DLL> ...
        for each DLL, which SEST features run on it and why the others do
        not, as the Runtime decides it in the game (runtime/AuthorFit.cs)

    python3 tools/author_contracts.py <references folder> <mod DLL> ... --write
        record the DLLs' fingerprints in data/author-contracts.json; each DLL
        must be on data/author-images.json. Then run tools/sync_game_builds.py.

The mods are those of data/author-images.json (Pop-Out Windows, Group Manager,
Contact Log, Combat Cost Tracker, Coordinated Strike Tool, CV-16, Identify
Expanded, Topographic Map and three that are only timed). When one of them is
updated: run the first form. What it says runs, runs without an MNO update. To
review the version, run integration/beta-feature-parity/tests/
run-review-tests.sh on it, add it to data/author-images.json, then --write and
tools/sync_game_builds.py. After a change to an 'unchanged' list, --write needs
every DLL of that mod that is at hand: the fingerprints of the others are
dropped, and those versions are then no longer compared with.

The references folder is an extracted capture's references/ folder. Needs the
.NET SDK 8 and mono, like the review tests. The DLLs are read, never loaded,
and nothing of them is written into the repository but the fingerprints.
"""
import argparse
import hashlib
import json
import subprocess
import sys
import tempfile
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from dcm_contracts import compiler  # noqa: E402

ROOT = Path(__file__).resolve().parents[1]
CONTRACTS = ROOT / "data" / "author-contracts.json"
IMAGES = ROOT / "data" / "author-images.json"


def build(refs, work):
    beta = ROOT / "integration" / "beta-feature-parity"
    managed, cecil = refs / "managed", refs / "bepinex" / "core" / "Mono.Cecil.dll"
    exe = work / "AuthorFitReport.exe"
    (work / "Mono.Cecil.dll").write_bytes(cecil.read_bytes())
    subprocess.run(["dotnet", str(compiler()), "-nostdlib", "-noconfig", "-nologo", "-warn:0", "-optimize+", "-langversion:12", "-target:exe", f"-out:{exe}",
                    *[f"-r:{managed / n}.dll" for n in ("mscorlib", "netstandard", "System", "System.Core")], f"-r:{cecil}",
                    *[str(beta / "runtime" / f"{n}.cs") for n in ("AuthorImages", "AuthorContracts", "AuthorFit", "DcmFingerprint")],
                    str(beta / "tests" / "AuthorFitReport.cs")], check=True)
    return exe


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("references", type=Path)
    ap.add_argument("dll", type=Path, nargs="+")
    ap.add_argument("--write", action="store_true")
    args = ap.parse_args()
    listed = {m["assembly"]: {i["sha256"]: i["version"] for i in m["images"]} for m in json.loads(IMAGES.read_text(encoding="utf-8"))["mods"]}
    data = json.loads(CONTRACTS.read_text(encoding="utf-8"))
    named = {a: sorted({m for f in mod["features"].values() for m in f["unchanged"]}) for a, mod in data["mods"].items()}

    def mod_of(dll, declared=""):
        # The list decides first: the tracker inside the Anchorchain Expansion
        # Pack is named CombatCosts.ACPack and is listed under CombatCosts.
        sha = hashlib.sha256(Path(dll).read_bytes()).hexdigest()
        for assembly, images in listed.items():
            if sha in images:
                return assembly
        stem = declared or Path(dll).stem
        return stem if stem in listed else stem.split(".")[0]

    with tempfile.TemporaryDirectory() as folder:
        work = Path(folder)
        exe = build(args.references.resolve(), work)
        (work / "methods.txt").write_text("".join(m + "\n" for a in named for m in named[a]), encoding="utf-8")

        def start(dll):
            dll = str(dll.resolve())
            how = ["prints", str(work / "methods.txt"), dll] if args.write else ["fit", mod_of(dll), dll]
            return subprocess.Popen(["mono", str(exe), *how], stdout=subprocess.PIPE, text=True)

        runs = [start(d) for d in args.dll]
        rows = []
        for dll, run in zip(args.dll, runs):
            out = run.communicate()[0]
            if run.returncode:
                sys.exit(f"{dll}: the report failed ({run.returncode})")
            rows.append([line.split("\t", 1) for line in out.splitlines()])
    if not args.write:
        for dll, lines in zip(args.dll, rows):
            print(f"{dll}: {mod_of(dll, lines[0][1])} {hashlib.sha256(dll.read_bytes()).hexdigest()[:8]}, {lines[1][1]}")
            for feature, answer in lines[2:]:
                print(f"  {'runs' if answer == 'runs' else 'OFF '}  {feature}" + ("" if answer == "runs" else f"\n          {answer}"))
        return
    fresh = {}
    for dll, lines in zip(args.dll, rows):
        assembly, sha = mod_of(dll, lines[0][1]), hashlib.sha256(dll.read_bytes()).hexdigest()
        if sha not in listed.get(assembly, {}):
            sys.exit(f"{dll}: {assembly} {sha[:8]} is not on data/author-images.json; review it and add it there first")
        got = {m: None if p == "-" else p for m, p in lines[1:] if m in named[assembly]}
        fresh.setdefault(assembly, {})[sha] = got
        gone = [m for m, p in got.items() if p is None]
        print(f"{assembly} {listed[assembly][sha]}: {len(got)} methods" + (f", not there: {', '.join(gone)}" if gone else ""))
    for assembly, images in fresh.items():
        kept = {s: r for s, r in data["mods"][assembly].get("images", {}).items() if set(r) == set(named[assembly])}
        kept.update(images)
        data["mods"][assembly]["images"] = {s: kept[s] for s in listed[assembly] if s in kept}
    CONTRACTS.write_text(json.dumps(data, indent=1, ensure_ascii=False) + "\n", encoding="utf-8", newline="\n")
    print("wrote data/author-contracts.json; now run tools/sync_game_builds.py")


if __name__ == "__main__":
    main()
