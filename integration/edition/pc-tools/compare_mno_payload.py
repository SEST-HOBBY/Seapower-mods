#!/usr/bin/env python3
"""Compare reported installed hashes in a Rigging capture with an actual build receipt.

No game files are read or changed. A match is a match of capture-reported hashes;
it does not establish that those DLLs loaded or passed gameplay acceptance.
Exit 0: all six records match; 1: missing/mismatch; 2: invalid input/output.
"""
import argparse
import hashlib
import json
from pathlib import Path
import re
import sys
import zipfile


OWN_FILES = {
    "AnchorChain.dll": "BepInEx/config/SEST-BetaAnchorChain/AnchorChain.dll",
    "SEST.BetaSafeBootstrap.dll": "BepInEx/plugins/SEST.BetaSafeBootstrap.dll",
    "SEST.RuntimeFixes.dll": "3812461539/plugins/SEST.RuntimeFixes.dll",
    "SEST.ContactsFix.dll": "3812461539/plugins/SEST.ContactsFix.dll",
    "SEST.IdentifyDataPaths.dll": "3812461539/plugins/SEST.IdentifyDataPaths.dll",
}
LEGACY_ITEM_ID = "3812461539"
NATIVE_NAME = "Seapower-Scripts.dll"
NATIVE_PATH = "Sea Power_Data/Managed/Seapower-Scripts.dll"
SHA256 = re.compile(r"[0-9a-fA-F]{64}\Z")
MAX_JSON_BYTES = 4 * 1024 * 1024


class PayloadError(ValueError):
    pass


def checked_item_id(value):
    if not isinstance(value, str) or not re.fullmatch(r"[1-9][0-9]{5,19}", value) or int(value) > 2**64 - 1:
        raise PayloadError("MNO Workshop item ID must be 6-20 decimal digits within UInt64")
    return value


def own_paths(item_id):
    item_id = checked_item_id(item_id)
    return {name: (item_id + path[len(LEGACY_ITEM_ID):]
                   if path.startswith(LEGACY_ITEM_ID + "/") else path)
            for name, path in OWN_FILES.items()}


def _unique_object(pairs):
    """Also reject case collisions, matching PowerShell's property lookup rules."""
    result = {}
    seen = set()
    for key, value in pairs:
        folded = key.casefold()
        if folded in seen:
            raise PayloadError(f"Duplicate or case-colliding JSON key: {key}")
        seen.add(folded)
        result[key] = value
    return result


def strict_json(data):
    if len(data) > MAX_JSON_BYTES:
        raise PayloadError("JSON exceeds the 4 MiB input limit")
    def bad_constant(value):
        raise PayloadError(f"Invalid JSON constant: {value}")
    return json.loads(data.decode("utf-8-sig"), object_pairs_hook=_unique_object,
                      parse_constant=bad_constant)


def checked_hash(value, label):
    if not isinstance(value, str) or not SHA256.fullmatch(value):
        raise PayloadError(f"Invalid SHA-256 for {label}")
    return value.lower()


def receipt_hashes(receipt):
    if not isinstance(receipt, dict) or receipt.get("format") != 1 or isinstance(receipt.get("format"), bool):
        raise PayloadError("Expected a format 1 build-receipt.json object")
    files = receipt.get("files")
    if not isinstance(files, dict) or set(files) != set(OWN_FILES):
        raise PayloadError("Receipt files must contain exactly the five recognised MNO payload names")
    hashes = {name: checked_hash(files[name], name) for name in OWN_FILES}
    hashes[NATIVE_NAME] = checked_hash(receipt.get("target_game_sha256"), "target_game_sha256")
    references = receipt.get("captured_references")
    if references is not None:
        if not isinstance(references, dict) or NATIVE_NAME not in references:
            raise PayloadError("captured_references must include Seapower-Scripts.dll")
        if checked_hash(references[NATIVE_NAME], NATIVE_NAME) != hashes[NATIVE_NAME]:
            raise PayloadError("Receipt target_game_sha256 conflicts with captured_references")
    return hashes


def _relative_path(value):
    if not isinstance(value, str):
        raise PayloadError("Capture payload path must be a string")
    value = value.replace("\\", "/")
    if any(part in ("", ".", "..") or ":" in part for part in value.split("/")):
        raise PayloadError(f"Unsafe capture payload path: {value}")
    return value


def read_capture(path):
    with zipfile.ZipFile(path) as archive:
        seen = set()
        selected = None
        for member in archive.infolist():
            if member.is_dir():
                continue
            name = _relative_path(member.filename)
            if name.casefold() in seen:
                raise PayloadError(f"Duplicate archive member: {name}")
            seen.add(name.casefold())
            if name == "evidence.json":
                selected = member
        if selected is None:
            raise PayloadError("Capture has no evidence.json")
        if selected.file_size > MAX_JSON_BYTES:
            raise PayloadError("Capture evidence.json exceeds 4 MiB")
        return strict_json(archive.read(selected))


def compare(evidence, expected, workshop_item_id=None):
    if not isinstance(evidence, dict) or evidence.get("format") != "mno-rigging-evidence/1":
        raise PayloadError("Expected mno-rigging-evidence/1 capture evidence")
    declared_id = evidence.get("mno_workshop_item_id")
    if declared_id is not None:
        declared_id = checked_item_id(declared_id)
    selected_id = checked_item_id(workshop_item_id if workshop_item_id is not None else
                                  declared_id if declared_id is not None else LEGACY_ITEM_ID)
    if declared_id is not None and selected_id != declared_id:
        raise PayloadError("Requested Workshop item ID conflicts with the capture declaration")
    payload = evidence.get("payload")
    if not isinstance(payload, list):
        raise PayloadError("Capture payload must be an array")
    observed = {}
    for record in payload:
        if not isinstance(record, dict):
            raise PayloadError("Capture payload rows must be objects")
        path = _relative_path(record.get("path"))
        key = path.casefold()
        if key in observed:
            raise PayloadError(f"Duplicate capture payload path: {path}")
        observed[key] = checked_hash(record.get("sha256"), path)
    paths = {**own_paths(selected_id), NATIVE_NAME: NATIVE_PATH}
    rows = []
    for name, path in paths.items():
        actual = observed.get(path.casefold())
        rows.append({"name": name, "relative_path": path, "expected_sha256": expected[name],
                     "observed_sha256": actual,
                     "status": "missing" if actual is None else "match" if actual == expected[name] else "mismatch"})
    return {
        "format": "mno-captured-payload-comparison/1",
        "capture_created_utc": evidence.get("created_utc"),
        "capture_label": evidence.get("label"),
        "mno_workshop_item_id": selected_id,
        "scope": "Capture-reported hashes only; binaries are not included in the capture.",
        "loaded_state": "not_assessed", "gameplay_acceptance": "not_assessed",
        "all_reported_hashes_match_receipt": all(row["status"] == "match" for row in rows),
        "files": rows,
        "unmapped_payload_paths": sorted(set(observed) - {p.casefold() for p in paths.values()}),
    }


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("capture", type=Path, help="MNO-Rigging-*.zip")
    parser.add_argument("receipt", type=Path, help="Actual candidate build-receipt.json")
    parser.add_argument("--output", type=Path, help="New JSON file; an existing file is never overwritten")
    parser.add_argument("--workshop-item-id", help="Expected MNO item ID; defaults to capture declaration or legacy ID")
    args = parser.parse_args(argv)
    try:
        raw_receipt = args.receipt.read_bytes()
        expected = receipt_hashes(strict_json(raw_receipt))
        result = compare(read_capture(args.capture), expected, args.workshop_item_id)
        result["receipt_sha256"] = hashlib.sha256(raw_receipt).hexdigest()
        result["capture_sha256"] = hashlib.sha256(args.capture.read_bytes()).hexdigest()
        if args.output is not None:
            with args.output.open("x", encoding="utf-8") as stream:
                json.dump(result, stream, indent=2, allow_nan=False)
                stream.write("\n")
        print(f'{"Component":29} {"Result":9} {"Expected SHA-256":64} Observed SHA-256')
        for row in result["files"]:
            print(f'{row["name"]:29} {row["status"]:9} {row["expected_sha256"]} {row["observed_sha256"] or "(missing)"}')
        print("Scope: capture-reported hashes; loaded state and gameplay acceptance were not assessed.")
        if args.output is not None:
            print(f"Saved: {args.output}")
        return 0 if result["all_reported_hashes_match_receipt"] else 1
    except (OSError, ValueError, TypeError, KeyError, zipfile.BadZipFile, RuntimeError) as error:
        print(f"Payload comparison failed: {error}", file=sys.stderr)
        return 2


if __name__ == "__main__":
    raise SystemExit(main())
