"""Build v6 telemetry from a merged Workshop release tree and current captures."""
import argparse
import re
from pathlib import Path

import build_encyclopedia_specs as specs


def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("release", type=Path)
    ap.add_argument("workshop", type=Path)
    ap.add_argument("--out", type=Path, required=True)
    args = ap.parse_args()
    order = re.findall(r"^Mod[0-9]+Directory=([0-9]+)", (args.release / "LOAD-ORDER.txt").read_text(encoding="utf-8-sig"), re.M)
    if order[:2] != ["3857664985", "3849057685"]:
        ap.error("expected the MNO Loader and MNO Workshop profile")
    roots = [("MNO", args.release)]
    for tok in order[2:]:
        folder = args.workshop / tok
        if not folder.is_dir():
            folder = specs.MODS / tok
        if folder.is_dir():
            roots.append((tok, folder))
        else:
            print("No source export:", tok)
    roots.append(("vanilla", specs.VANILLA))
    payload = specs.build_specs(roots)
    text = specs.render(payload)
    if specs.publish.leftovers(text):
        raise ValueError("unpublished branding in specs.js")
    args.out.parent.mkdir(parents=True, exist_ok=True)
    args.out.write_bytes(text.encode("utf-8"))
    print({k: v for k, v in payload.items() if k.endswith("_count")})


if __name__ == "__main__":
    main()
