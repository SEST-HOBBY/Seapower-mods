#!/usr/bin/env python3
"""Bind reviewed MNO Steam text to owner-declared IDs, entirely offline.

Writes seven public text files and a preparation receipt to a new directory.
It does not verify that an item/discussion exists, belongs to the owner, is
pinned, or has any particular visibility. No network or Steam write is made.
Exit 0: prepared; 2: invalid input, collision or I/O error.
"""
import argparse
from datetime import datetime, timezone
import hashlib
import json
from pathlib import Path
import re
import sys
from urllib.parse import urlsplit


LEGACY_ITEM_ID = "3812461539"
MAX_TEMPLATE_BYTES = 1024 * 1024
PUBLIC_FILES = (
    "Steam-TITLE.txt",
    "Steam-SHORT-DESCRIPTION.txt",
    "Steam-PAGE-DESCRIPTION.txt",
    "Steam-CHANGE-NOTE.txt",
    "Steam-PINNED-DISCUSSION.txt",
    "Steam-COLLECTION-TITLE.txt",
    "Steam-COLLECTION-DESCRIPTION.txt",
)
TOKENS = (
    "NEW_MNO_ITEM_ID", "NEW_MNO_ITEM_URL", "REQUIRED_COLLECTION_URL",
    "INSTALLATION_GUIDE_URL",
)
DEFAULT_SOURCE = Path(__file__).resolve().parents[1] / "docs/mno/release-recovery-20261130"


class BindingError(ValueError):
    pass


def checked_id(value, label):
    if (not isinstance(value, str) or not re.fullmatch(r"[1-9][0-9]{5,19}", value)
            or int(value) > 2**64 - 1):
        raise BindingError(label + " must be 6-20 ASCII decimal digits within UInt64, without leading zeros")
    return value


def checked_discussion_url(value, new_item_id):
    """Accept only the canonical Workshop discussion route for this item."""
    if (not isinstance(value, str) or not value
            or any(ord(char) < 33 or ord(char) > 126 for char in value)
            or "\\" in value):
        raise BindingError("Installation guide must be a plain HTTPS Steam Workshop discussion URL")
    try:
        parsed = urlsplit(value)
        port = parsed.port
    except ValueError as exc:
        raise BindingError("Invalid installation discussion URL") from exc
    if (parsed.scheme != "https" or parsed.hostname != "steamcommunity.com"
            or parsed.username is not None or parsed.password is not None
            or port is not None or parsed.netloc.lower() != "steamcommunity.com"
            or parsed.query or parsed.fragment):
        raise BindingError("Use https://steamcommunity.com/ with no credentials, port, query or fragment")
    match = re.fullmatch(r"/workshop/filedetails/discussion/([1-9][0-9]*)/([1-9][0-9]*)/?", parsed.path)
    if not match:
        raise BindingError("Use the main Workshop discussion URL: /workshop/filedetails/discussion/ITEM/THREAD/")
    item_id = checked_id(match.group(1), "Discussion item ID")
    thread_id = checked_id(match.group(2), "Discussion thread ID")
    if item_id != new_item_id:
        raise BindingError("Installation discussion item ID does not match the new MNO item ID")
    return "https://steamcommunity.com/workshop/filedetails/discussion/" + item_id + "/" + thread_id + "/"


def make_bindings(new_item_id, collection_id, installation_guide_url):
    new_item_id = checked_id(new_item_id, "New MNO item ID")
    collection_id = checked_id(collection_id, "Collection ID")
    if new_item_id == LEGACY_ITEM_ID:
        raise BindingError("The new MNO item cannot be legacy item " + LEGACY_ITEM_ID)
    if collection_id in (new_item_id, LEGACY_ITEM_ID):
        raise BindingError("Collection ID must be distinct from the new and legacy pack item IDs")
    return {
        "NEW_MNO_ITEM_ID": new_item_id,
        "NEW_MNO_ITEM_URL": "https://steamcommunity.com/sharedfiles/filedetails/?id=" + new_item_id,
        "REQUIRED_COLLECTION_URL": "https://steamcommunity.com/sharedfiles/filedetails/?id=" + collection_id,
        "INSTALLATION_GUIDE_URL": checked_discussion_url(installation_guide_url, new_item_id),
    }


def _digest(data):
    return hashlib.sha256(data).hexdigest()


def bind_copy(source_dir, output_dir, new_item_id, collection_id, installation_guide_url):
    bindings = make_bindings(new_item_id, collection_id, installation_guide_url)
    source = Path(source_dir).resolve()
    output = Path(output_dir).absolute()
    if not source.is_dir():
        raise BindingError("Source directory does not exist: " + str(source))
    if output.exists() or output.is_symlink():
        raise BindingError("Output must be a fresh directory; it already exists: " + str(output))
    resolved_output = output.resolve()
    if resolved_output == source or source in resolved_output.parents:
        raise BindingError("Output must be outside the template source directory")
    if not output.parent.is_dir():
        raise BindingError("Output parent directory must already exist: " + str(output.parent))

    rendered = {}
    records = []
    observed_tokens = set()
    for name in PUBLIC_FILES:
        path = source / name
        if path.is_symlink() or not path.is_file():
            raise BindingError("Missing or symlinked public template: " + name)
        if path.stat().st_size > MAX_TEMPLATE_BYTES:
            raise BindingError("Public template exceeds 1 MiB: " + name)
        with path.open("rb") as stream:
            raw = stream.read(MAX_TEMPLATE_BYTES + 1)
        if len(raw) > MAX_TEMPLATE_BYTES:
            raise BindingError("Public template exceeds 1 MiB: " + name)
        try:
            text = raw.decode("utf-8")
        except UnicodeDecodeError as exc:
            raise BindingError("Public template is not UTF-8: " + name) from exc
        if "\x00" in text:
            raise BindingError("Public template contains a NUL byte: " + name)
        found = set(re.findall(r"\{\{([^{}]*)\}\}", text))
        unknown = found - set(TOKENS)
        if unknown:
            raise BindingError("Unknown template token in " + name + ": " + ", ".join(sorted(unknown)))
        observed_tokens.update(found)
        for key, value in bindings.items():
            text = text.replace("{{" + key + "}}", value)
        if "{{" in text or "}}" in text:
            raise BindingError("Unresolved or malformed template token in " + name)
        data = text.encode("utf-8")
        rendered[name] = data
        records.append({
            "path": name,
            "source_bytes": len(raw), "source_sha256": _digest(raw),
            "bytes": len(data), "sha256": _digest(data),
        })
    missing = set(TOKENS) - observed_tokens
    if missing:
        raise BindingError("Template set is missing expected tokens: " + ", ".join(sorted(missing)))

    receipt = {
        "format": "mno-steam-copy-binding/1",
        "created_utc": datetime.now(timezone.utc).isoformat().replace("+00:00", "Z"),
        "status": "prepared-offline-owner-review-required",
        "identifiers": {
            "new_mno_item_id": new_item_id, "collection_id": collection_id,
            "installation_guide_url": bindings["INSTALLATION_GUIDE_URL"],
            "source": "operator-declared; not verified against Steam",
        },
        "bindings": bindings,
        "steam_existence_ownership_visibility_and_pinning": "not_assessed",
        "pc_acceptance": "not_assessed",
        "network_requests_made": False,
        "steam_changes_made": False,
        "files": records,
    }

    # All input/template checks finish before creating any output. mkdir and xb
    # refuse an existing destination, including a collision after validation.
    output.mkdir()
    for name, data in rendered.items():
        with (output / name).open("xb") as stream:
            stream.write(data)
    with (output / "steam-binding-receipt.json").open("xb") as stream:
        stream.write((json.dumps(receipt, ensure_ascii=False, indent=2) + "\n").encode("utf-8"))
    return receipt


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--new-item-id", required=True, help="Actual new Workshop ID issued by Steam; never the legacy pack ID")
    parser.add_argument("--collection-id", required=True, help="Actual reviewed Required Mods collection ID")
    parser.add_argument("--installation-guide-url", required=True, help="Main HTTPS Workshop discussion URL attached to that new item")
    parser.add_argument("--source-dir", type=Path, default=DEFAULT_SOURCE, help="Reviewed template folder")
    parser.add_argument("--output", type=Path, required=True, help="New review folder under an existing parent")
    args = parser.parse_args(argv)
    try:
        receipt = bind_copy(args.source_dir, args.output, args.new_item_id,
                            args.collection_id, args.installation_guide_url)
    except (BindingError, OSError) as exc:
        print("Not prepared: " + str(exc), file=sys.stderr)
        print("No Steam action was made. If an I/O error left an output folder, retain it and choose a fresh folder for a retry.", file=sys.stderr)
        return 2
    print("Prepared " + str(len(receipt["files"])) + " text files and an offline binding receipt in " + str(args.output.resolve()))
    print("IDs are operator-declared. Confirm actual pages, membership, visibility and PC acceptance before posting.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
