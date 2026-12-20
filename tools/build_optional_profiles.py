#!/usr/bin/env python3
"""Generate opt-in, isolated 261216 MNO test profiles; never edit PC settings.

The standard order is authoritative. The captured SHA-256s are review inputs,
not compatibility endorsements. An optional profile cannot remove or reorder
standard items. A changed image requires re-review before use.
"""
import argparse
import hashlib
import json
from pathlib import Path
import re
import sys

import make_load_order_profile as base

SPEC = base.ROOT / "data" / "optional-mod-profiles.json"


def digest(path):
    with path.open("rb") as f:
        return hashlib.file_digest(f, "sha256").hexdigest()


def compile_profiles(text, spec, candidate_loader=False):
    part, _ = base.split(text)
    problems = base.problems(part)
    if problems:
        raise ValueError("; ".join(problems))
    ids = [wid for _, wid, _ in base.rows(part)]
    ver = base.version(part)
    if spec["format"] != 1 or not re.fullmatch(r"[0-9]{8}[a-z]", spec["revision"]):
        raise ValueError("unsupported optional profile manifest")
    items = spec["items"]
    if set(items) & set(spec["blocked"]):
        raise ValueError("blocked item declared as supported")
    if set(items) & set(ids):
        raise ValueError("optional items are already in the standard profile; reconcile instead")
    out = {}
    for label, added in spec["profiles"].items():
        if not re.fullmatch(r"[A-Za-z0-9 ]+", label):
            raise ValueError("unsafe profile name")
        order = ids.copy()
        for wid in added:
            if wid not in items or wid in order:
                raise ValueError(f"{label}: unknown or repeated optional item {wid}")
            item = items[wid]
            if not set(item["requires"]) <= set(order):
                raise ValueError(f"{label}: {wid} dependency missing or out of order")
            order.append(wid)
        for wid in added:
            conflicts = set(items[wid]["conflicts"]) & set(order)
            if conflicts:
                raise ValueError(f"{label}: {wid} incompatible with {sorted(conflicts)}")
        if set(order) & set(spec["blocked"]):
            raise ValueError(f"{label}: blocked item present")
        # Use the game's exact format and distinct versioned names. Nothing
        # writes usersettings.ini and nothing here enables mods automatically.
        name = f"{ver} Test {spec['revision']} {label}"
        if candidate_loader:
            # Local StreamingAssets mod folder (separate from Steam item).
            # Selecting this profile disables the published Loader row.
            order[0] = f"MNO-OptionalLoader-{spec['revision']}"
            name += " Local"
        out[label] = base.block(order, name)
    return out


def candidate_roots(root, wid):
    """Live Steam root or captured Workshop/<id>/<copy> tree."""
    folder = root / wid
    if not folder.is_dir():
        return []
    options = [folder, *sorted(p for p in folder.iterdir() if p.is_dir())]
    return [p for p in options if (p / "_info.ini").is_file()]


def preflight(spec, root, native, labels):
    errors = []
    if not native.is_file() or digest(native) != spec["native_sha256"]:
        errors.append("Native game DLL differs from the captured 261216 image")
    selected = {wid for label in labels for wid in spec["profiles"][label]}
    if any("3813157776" in spec["items"][wid]["requires"] for wid in selected):
        # The stripped review capture keeps only the base plugin. A live
        # Workshop item can have additional files, but only one core DLL.
        cores = list((root / "3813157776").rglob("DynamicCampaignMod.dll"))
        if len(cores) != 1 or digest(cores[0]) != spec["dcm_core_sha256"]:
            errors.append("3813157776: DCM core missing, duplicated or changed")
    for wid in sorted(selected):
        item = spec["items"][wid]
        roots = candidate_roots(root, wid)
        if len(roots) != 1:
            errors.append(f"{wid}: expected exactly one discovered item root, found {len(roots)}")
            continue
        if "data_files" in item:
            # Settings are user choices. Changes to the author's campaign
            # data can affect a save even when the DLL hash is unchanged.
            actual = {p.relative_to(roots[0]).as_posix(): digest(p)
                      for p in roots[0].rglob("*") if p.is_file()
                      and p.suffix.lower() in (".json", ".ini")
                      and p.relative_to(roots[0]).as_posix().lower() not in ("settings.json", "_info.ini")}
            expected = item["data_files"]
            drift = sorted(k for k in set(expected) | set(actual) if expected.get(k) != actual.get(k))
            if drift:
                errors.append(f"{wid}: data review required: " + ", ".join(drift))
        # Reject extra .NET DLLs too: all plugin images must be reviewed.
        disk_dlls = {p.relative_to(roots[0]).as_posix(): p for p in roots[0].rglob("*")
                     if p.is_file() and p.suffix.lower() == ".dll"}
        if set(disk_dlls) != set(item["dlls"]):
            errors.append(f"{wid}: DLL inventory changed")
        for name, sha in item["dlls"].items():
            if name not in disk_dlls or digest(disk_dlls[name]) != sha:
                errors.append(f"{wid}: {name} missing or changed")
    return errors


def main(argv=None):
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("--profile", action="append", help="repeat to select profiles; default all")
    p.add_argument("--workshop-root", type=Path)
    p.add_argument("--native", type=Path)
    p.add_argument("--candidate-loader", action="store_true",
                   help="use the matching local MNO OptionalLoader candidate instead of the published Loader")
    p.add_argument("--output", type=Path, help="write NEW file only; default stdout")
    args = p.parse_args(argv)
    spec = json.loads(SPEC.read_text(encoding="utf-8"))
    try:
        profiles = compile_profiles(base.LOAD_ORDER.read_text(encoding="utf-8"), spec, args.candidate_loader)
        labels = list(dict.fromkeys(args.profile or profiles))
        if set(labels) - set(profiles):
            raise ValueError("unknown profile; choose " + ", ".join(profiles))
        if bool(args.workshop_root) != bool(args.native):
            raise ValueError("supply both --workshop-root and --native, or neither")
        if args.native:
            errors = preflight(spec, args.workshop_root, args.native, labels)
            if errors:
                raise ValueError("\n".join(errors))
        else:
            print("WARNING: generated offline; verify installed DLL hashes before testing.", file=sys.stderr)
        result = "\n".join(profiles[label] for label in labels)
        if args.output:
            with args.output.open("x", encoding="utf-8", newline="\n") as f:
                f.write(result)
        else:
            print(result, end="")
        return 0
    except (ValueError, OSError) as exc:
        print(str(exc), file=sys.stderr)
        return 1


if __name__ == "__main__":
    raise SystemExit(main())
