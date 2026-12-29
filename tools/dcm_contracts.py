#!/usr/bin/env python3
"""Does a Dynamic Campaign Mod (DCM) version still fit MNO's GCO features?

    python3 tools/dcm_contracts.py <references folder> <DynamicCampaignMod.dll> ...
        for each DLL, which GCO features run on it and why the others do not,
        as the Runtime decides it in the game (runtime/DcmFit.cs)

    python3 tools/dcm_contracts.py <references folder> <DynamicCampaignMod.dll> ... --write
        record the DLLs' fingerprints in data/dcm-contracts.json; each DLL must
        be on data/dcm-images.json. Then run tools/sync_game_builds.py.

When DCM is updated: run the first form. What it says runs, runs without an
MNO update. To review the version, run integration/beta-feature-parity/tests/
run-review-tests.sh on it, add it to data/dcm-images.json, then --write and
tools/sync_game_builds.py. After a change to the 'unchanged' lists, --write
needs every reviewed DLL.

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

ROOT = Path(__file__).resolve().parents[1]
CONTRACTS = ROOT / "data" / "dcm-contracts.json"
IMAGES = ROOT / "data" / "dcm-images.json"
PREFIX = "DynamicCampaignMod."


def compiler():
    found = [line.split(" ", 1) for line in subprocess.run(["dotnet", "--list-sdks"], capture_output=True, text=True, check=True).stdout.splitlines()]
    found = [(v, p.strip("[]")) for v, p in found if int(v.split(".")[0]) >= 8]
    if not found:
        sys.exit("needs the .NET SDK 8 or later")
    version, folder = found[-1]
    return Path(folder) / version / "Roslyn" / "bincore" / "csc.dll"


def build(refs, work):
    beta = ROOT / "integration" / "beta-feature-parity"
    managed, cecil = refs / "managed", refs / "bepinex" / "core" / "Mono.Cecil.dll"
    exe = work / "DcmFitReport.exe"
    (work / "Mono.Cecil.dll").write_bytes(cecil.read_bytes())
    anchor = work / "Anchor.cs"  # DcmFit.cs opens the namespace; nothing of it is used here
    anchor.write_text("namespace AnchorChain { internal static class None { } }\n", encoding="utf-8")
    subprocess.run(["dotnet", str(compiler()), "-nostdlib", "-noconfig", "-nologo", "-warn:0", "-optimize+", "-langversion:12", "-target:exe", f"-out:{exe}",
                    *[f"-r:{managed / n}.dll" for n in ("mscorlib", "netstandard", "System", "System.Core")], f"-r:{cecil}",
                    *[str(beta / "runtime" / f"{n}.cs") for n in ("DcmImages", "DcmContracts", "DcmFit", "DcmFingerprint")],
                    str(beta / "tests" / "DcmFitReport.cs"), str(anchor)], check=True)
    return exe


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("references", type=Path)
    ap.add_argument("dll", type=Path, nargs="+")
    ap.add_argument("--write", action="store_true")
    args = ap.parse_args()
    listed = {i["sha256"]: i["version"] for i in json.loads(IMAGES.read_text(encoding="utf-8"))["images"]}
    data = json.loads(CONTRACTS.read_text(encoding="utf-8"))
    named = sorted({m for f in data["features"].values() for m in f["unchanged"]})
    with tempfile.TemporaryDirectory() as folder:
        work = Path(folder)
        exe = build(args.references.resolve(), work)
        (work / "methods.txt").write_text("".join(PREFIX + m + "\n" for m in named), encoding="utf-8")

        def start(dll):
            dll = str(dll.resolve())
            how = ["prints", str(work / "methods.txt"), dll] if args.write else ["fit", dll]
            return subprocess.Popen(["mono", str(exe), *how], stdout=subprocess.PIPE, text=True)

        if args.write:
            versions = []
            for dll in args.dll:
                sha = hashlib.sha256(dll.read_bytes()).hexdigest()
                if sha not in listed:
                    sys.exit(f"{dll}: {sha[:8]} is not on data/dcm-images.json; review it and add it there first")
                versions.append(listed[sha])
        runs = [start(d) for d in args.dll]
        rows = []
        for dll, run in zip(args.dll, runs):
            out = run.communicate()[0]
            if run.returncode:
                sys.exit(f"{dll}: the report failed ({run.returncode})")
            rows.append([line.split("\t", 1) for line in out.splitlines()])
    if not args.write:
        for dll, lines in zip(args.dll, rows):
            print(f"{dll}: {lines[0][1]}")
            for feature, answer in lines[1:]:
                print(f"  {'runs' if answer == 'runs' else 'OFF '}  {feature}" + ("" if answer == "runs" else f"\n          {answer}"))
        return
    for version, lines in zip(versions, rows):
        data["images"][version] = {m[len(PREFIX):]: None if p == "-" else p for m, p in lines}
        gone = [m for m, p in data["images"][version].items() if p is None]
        print(f"{version}: {len(lines)} methods" + (f", not there: {', '.join(gone)}" if gone else ""))
    order = list(listed.values())
    data["images"] = {v: data["images"][v] for v in order if v in data["images"]}
    CONTRACTS.write_text(json.dumps(data, indent=1, ensure_ascii=False) + "\n", encoding="utf-8", newline="\n")
    print("wrote data/dcm-contracts.json; now run tools/sync_game_builds.py")


if __name__ == "__main__":
    main()
