#!/usr/bin/env python3
"""Bind reviewed portable/local file lists to the actual MNO payload receipt.

SEST-DEV. This writes one new manifest only. It does not create a Steam item,
invent an item ID, upload content, or touch an installed game.
"""
import argparse
import hashlib
import json
from pathlib import Path, PurePosixPath
import re

OWN = {"AnchorChain.dll", "SEST.BetaSafeBootstrap.dll", "SEST.RuntimeFixes.dll",
       "SEST.ContactsFix.dll", "SEST.IdentifyDataPaths.dll"}
PLUGINS = ("SEST.RuntimeFixes.dll", "SEST.ContactsFix.dll", "SEST.IdentifyDataPaths.dll")
LEGACY = "3812461539"
RESERVED = {LEGACY, "3380210757", "3790594162", "3807187341", "3819427362",
            "3818251045", "3826396311", "3826122523", "3833019654", "3843688859"}
FLAGS = {"d3efd98fa563a48c669ce1d2cf83ca87998fd3721abed48df32f62bf8d25a928":
         "enable-093-261130-d3efd98f"}
# The installed R16 profile this release migrates from: game build and its activation token.
PREVIOUS = {"d3efd98fa563a48c669ce1d2cf83ca87998fd3721abed48df32f62bf8d25a928": ("ea653e49632dbaaad16d33b9c51d79b3eec420e7c41954dbcd09d19157beb65a", "enable-093-261123-ea653e49")}
BAD_COMPONENT = re.compile(r"(?i)^(?:con|prn|aux|nul|com[1-9]|lpt[1-9])(?:\.|$)")


def unique_object(pairs):
    result, seen = {}, set()
    for key, value in pairs:
        if key.casefold() in seen:
            raise ValueError("Duplicate or case-colliding JSON key: " + key)
        seen.add(key.casefold())
        result[key] = value
    return result


def read_json(path):
    raw = Path(path).read_bytes()
    if len(raw) > 16 * 1024 * 1024:
        raise ValueError("Manifest exceeds 16 MiB")
    return json.loads(raw.decode("utf-8-sig"), object_pairs_hook=unique_object), hashlib.sha256(raw).hexdigest()


def valid_id(value):
    if not isinstance(value, str) or not re.fullmatch(r"[1-9][0-9]{5,19}", value) or int(value) > 2**64 - 1:
        raise ValueError("Supply the real decimal Workshop item ID; no zero, placeholder or path is accepted")
    return value


def valid_hash(value):
    if not isinstance(value, str) or not re.fullmatch(r"[0-9a-f]{64}", value):
        raise ValueError("Expected a lowercase SHA-256")
    return value


def valid_path(value):
    if not isinstance(value, str) or not value or "\\" in value or re.search(r'[\x00-\x1f<>:"|?*]', value):
        raise ValueError("Unsafe manifest path: " + repr(value))
    path = PurePosixPath(value)
    if path.is_absolute() or value != path.as_posix() or any(
        p in (".", "..") or p.endswith((".", " ")) or BAD_COMPONENT.match(p) for p in path.parts
    ):
        raise ValueError("Unsafe manifest path: " + value)
    return value


def file_list(document):
    if not isinstance(document, dict) or not isinstance(document.get("files"), list) or not document["files"]:
        raise ValueError("Expected a nonempty files array")
    result, seen = [], set()
    for entry in document["files"]:
        if not isinstance(entry, dict):
            raise ValueError("Invalid file entry")
        name = valid_path(entry.get("path"))
        if name.casefold() in seen:
            raise ValueError("Duplicate or case-colliding file path: " + name)
        seen.add(name.casefold())
        size = entry.get("bytes")
        if type(size) is not int or size < 0:
            raise ValueError("Invalid file length: " + name)
        result.append({"path": name, "bytes": size, "sha256": valid_hash(entry.get("sha256"))})
    directories = {}
    for row in result:
        for parent in PurePosixPath(row["path"]).parents:
            if parent == PurePosixPath("."):
                continue
            name = parent.as_posix()
            if name.casefold() in seen:
                raise ValueError("File/directory collision: " + name)
            if name.casefold() in directories and directories[name.casefold()] != name:
                raise ValueError("Directory case collision: " + name)
            directories[name.casefold()] = name
    return sorted(result, key=lambda item: item["path"])


def prepare(portable_path, materialized_path, receipt_path, destination_id=None):
    portable, portable_hash = read_json(portable_path)
    materialized, materialized_hash = read_json(materialized_path)
    receipt, receipt_hash = read_json(receipt_path)
    if portable.get("format") != "mno-portable-distribution/1" or materialized.get("format") != "mno-local-content-receipt/1":
        raise ValueError("Use the actual portable distribution and local-content receipt")
    if portable.get("build_receipt_sha256") != receipt_hash or materialized.get("build_receipt_sha256") != receipt_hash:
        raise ValueError("Portable/local content declares a different candidate receipt")
    if materialized.get("portable_manifest_sha256") != portable_hash:
        raise ValueError("Local assembly receipt does not bind this exact portable manifest")
    plan_hash = valid_hash(materialized.get("plan_sha256"))
    if type(receipt.get("format")) is not int or receipt["format"] != 1 or set(receipt.get("files", {})) != OWN:
        raise ValueError("Use the actual five-DLL format 1 build receipt")
    own = {name: valid_hash(value) for name, value in receipt["files"].items()}
    native = valid_hash(receipt.get("target_game_sha256"))
    if native not in FLAGS:
        raise ValueError("This migration release supports reviewed beta Build 261130 only")
    before, after = file_list(portable), file_list(materialized)
    before_map, after_map = ({row["path"]: row for row in rows} for rows in (before, after))
    for name, row in before_map.items():
        if after_map.get(name) != row:
            raise ValueError("Portable file changed or disappeared during local assembly: " + name)
    for name in PLUGINS:
        relative = "plugins/" + name
        if relative not in before_map or relative not in after_map or after_map[relative]["sha256"] != own[name]:
            raise ValueError("Both trees must contain the current receipt-matched plugin: " + name)
    forbidden = {"sest-setup.ps1", "sest-workshop-features.ps1", "install-sest-beta.ps1",
                 "repair-sest-beta-startup.ps1", "setup - double-click me.cmd"}
    for name in after_map:
        lower = name.casefold()
        if PurePosixPath(lower).name in forbidden or "beta-support" in PurePosixPath(lower).parts:
            raise ValueError("Legacy setup/repair entrypoint must not be included: " + name)
    reserved = set(RESERVED)
    requirements = portable.get("required_workshop_ids")
    if not isinstance(requirements, list) or not requirements:
        raise ValueError("Portable manifest must declare its required Workshop IDs")
    if len(set(requirements)) != len(requirements):
        raise ValueError("Duplicate required Workshop ID")
    for value in requirements:
        reserved.add(valid_id(value))
    if destination_id is not None:
        valid_id(destination_id)
        if destination_id in reserved:
            raise ValueError("Destination must be the NEW MNO item, not a legacy/dependency item")
    return {
        "format": "mno-item-migration/1", "author": "SEST-DEV", "steam_app_id": "1286220",
        "legacy_workshop_id": LEGACY, "destination_workshop_id": destination_id,
        "binding": "owner-supplied-real-id" if destination_id else "awaiting-real-workshop-id",
        "candidate_revision": receipt["candidate_revision"], "candidate_receipt_sha256": receipt_hash,
        "target_game_sha256": native, "activation_flag": FLAGS[native],
        "previous_target_game_sha256": PREVIOUS[native][0], "previous_activation_flag": PREVIOUS[native][1],
        "portable_manifest_sha256": portable_hash, "materialized_manifest_sha256": materialized_hash,
        "local_content_plan_sha256": plan_hash,
        "portable_files": before, "materialized_files": after,
        "reserved_workshop_ids": sorted(reserved),
        "scope": "Local installation transaction only. Publish the separate portable tree, never the assembled installed tree.",
    }


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--portable-manifest", type=Path, required=True)
    parser.add_argument("--materialized-manifest", type=Path, required=True)
    parser.add_argument("--receipt", type=Path, required=True)
    parser.add_argument("--destination-workshop-id")
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    try:
        result = prepare(args.portable_manifest, args.materialized_manifest, args.receipt,
                         args.destination_workshop_id)
        with args.output.open("x", encoding="utf-8", newline="\n") as handle:
            json.dump(result, handle, indent=2)
            handle.write("\n")
    except (OSError, ValueError, KeyError, TypeError, json.JSONDecodeError) as error:
        parser.exit(2, "Migration preparation failed: " + str(error) + "\n")
    print("Saved:", args.output)
    print("Destination:", result["destination_workshop_id"] or "unbound; supply the actual Steam-created ID to migration")
    print("No Steam item was created and no installed files were changed.")


if __name__ == "__main__":
    main()
