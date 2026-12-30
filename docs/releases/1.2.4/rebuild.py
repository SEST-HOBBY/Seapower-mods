"""Write and check the files of the MNO 1.2.4 update. Touches no installation.

    python3 docs/releases/1.2.4/rebuild.py --check
    python3 docs/releases/1.2.4/rebuild.py --plugins BUILT_PLUGINS --out NEW_FOLDER
    python3 docs/releases/1.2.4/rebuild.py --item-list FILE

1.2.4 is an update of the installed MNO 1.2.3 Workshop item with its four small
fixes of 23 December 2026: it adds files, replaces files and removes files.
update.json lists all three with their SHA-256, and published-1.2.3.sha256
lists the whole 1.2.3 item as Steam delivers it. Never publish the output
folder or the development tree as a whole Workshop item: the publishing copy
is the installed 1.2.3 item with these files laid over it and the "delete"
files taken out.

Where a file's bytes come from, in this order:
  the three plugins       BUILT_PLUGINS, the output of integration/mno-loader/build-keel-mods.sh
  update/                 files worked out on the published 1.2.3 bytes, which the builders do not
                          reproduce: the load order and required mods texts, the credits, merged
                          counts, and unit files that keep an edit made for 1.2.2 or 1.2.3
  update.json "sources"   the builders' output, for every file whose bytes they do reproduce

--check needs no plugins: it checks every other file, the manifest and that
build-receipt.json describes this checkout's sources. --item-list writes the
whole 1.2.4 item as "sha256  path" lines, for checking a publishing copy.
"""
import argparse
import functools
import hashlib
import json
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
PLUGINS = ('SEST.RuntimeFixes.dll', 'SEST.ContactsFix.dll', 'SEST.IdentifyDataPaths.dll')
# The game's uploader measured 46 vessel files again when 1.2.3 went up, so Steam's copies of
# those are not the 1.2.3 release record's bytes. published-1.2.3.sha256 carries the delivered
# bytes for the ones this update replaces (read from the installed item on 23 December 2026)
# and the record's bytes for the rest.
MEASURED_AT_UPLOAD = 46


def sha(data):
    return hashlib.sha256(data).hexdigest()


@functools.cache  # each release reads the one before it: without this the reads double per release
def published():
    """Every file of the published 1.2.3 item: path -> SHA-256 (see MEASURED_AT_UPLOAD)."""
    listing = {}
    for line in (HERE / 'published-1.2.3.sha256').read_text(encoding='utf-8').splitlines():
        digest, path = line.split('  ', 1)
        listing[path] = digest
    return listing


def previous():
    """The 1.2.3 release record: path -> SHA-256 of the item it describes."""
    data = json.loads((HERE.parent / '1.2.3' / 'update.json').read_bytes())
    return set(data['known']), {entry['path']: entry['sha256'] for entry in data['files']}


def manifest():
    data = json.loads((HERE / 'update.json').read_bytes())
    files = {entry['path']: entry['sha256'] for entry in data['files']}
    baseline = {entry['path']: entry['sha256'] for entry in data['baseline']}
    delete = set(data['delete'])
    before = published()
    known, recorded = previous()
    if set(before) != known:
        raise ValueError('published-1.2.3.sha256 is not the path list of the published 1.2.3 item')
    differ = {path for path, digest in recorded.items() if before[path] != digest}
    if len(differ) > MEASURED_AT_UPLOAD or not all(path.startswith('vessels/') for path in differ):
        raise ValueError('published-1.2.3.sha256 differs from the 1.2.3 release record')
    if not delete <= set(before) or delete & set(files):
        raise ValueError('delete must name 1.2.3 files that 1.2.4 does not write')
    if set(data['known']) != (set(before) - delete) | set(files):
        raise ValueError('known is not the path list of the 1.2.4 item')
    if set(baseline) != (set(files) & set(before)) | delete or any(before[path] != digest for path, digest in baseline.items()):
        raise ValueError('baseline is not the 1.2.3 bytes of the files this update replaces or removes')
    if not set(data['essential']) <= set(data['known']):
        raise ValueError('an essential file is not a path of the 1.2.4 item')
    if any(files[path] == baseline.get(path) for path in files):
        raise ValueError('an update file equals its 1.2.3 bytes')
    return data, files


def expected():
    """The whole 1.2.4 item: path -> SHA-256."""
    data, files = manifest()
    item = {path: digest for path, digest in published().items() if path not in set(data['delete'])}
    item.update(files)
    return item


def receipt():
    """The compile record, held to the manifest and to this checkout's sources."""
    data = json.loads((HERE / 'build-receipt.json').read_bytes())
    _, files = manifest()
    for name in PLUGINS:
        if data['files'][name] != files['plugins/' + name]:
            raise ValueError(f'build-receipt.json and update.json differ on {name}')
    changed = [name for name, digest in data['source_files'].items()
               if not (ROOT / name).is_file() or sha((ROOT / name).read_bytes()) != digest]
    if changed:
        raise ValueError('sources changed since the recorded build (rebuild, then refresh '
                         'build-receipt.json and update.json): ' + ', '.join(changed[:4]))
    return data


def payload(name, plugins=None, digest=None, sources=None):
    """The bytes of one update file, or None for a plugin when no built folder is given."""
    if name.startswith('plugins/') and name.endswith('.dll'):
        if plugins is None:
            return None
        return (plugins / Path(name).name).read_bytes()
    held = HERE / 'update' / name
    if held.is_file():
        return held.read_bytes()
    if digest is None or sources is None:
        data, files = manifest()
        digest, sources = files[name], data['sources']
    for source in sources:
        built = ROOT / source / name
        if built.is_file():
            found = built.read_bytes()
            if sha(found) == digest:
                return found
    raise FileNotFoundError(f'{name}: not in update/ and no source holds the recorded bytes')


def main():
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument('--check', action='store_true', help='check everything that needs no compiled plugins')
    parser.add_argument('--plugins', type=Path, help='folder with the three built plugins')
    parser.add_argument('--out', type=Path, help='a new folder outside the checkout for the update files')
    parser.add_argument('--item-list', type=Path, help='write the whole 1.2.4 item as "sha256  path" lines')
    args = parser.parse_args()
    if not args.check and not (args.plugins and args.out) and not args.item_list:
        parser.error('give --check, or --plugins and --out, or --item-list')
    data, files = manifest()
    receipt()
    if args.item_list:
        item = expected()
        args.item_list.write_text(''.join(f'{item[path]}  {path}\n' for path in sorted(item)), encoding='utf-8')
        print(f'{len(item)} files listed in {args.item_list}')
        if not args.check and not args.out:
            return
    staged = {}
    for name, digest in files.items():
        found = payload(name, args.plugins, digest, data['sources'])
        if found is None:
            continue
        if sha(found) != digest:
            raise ValueError(f'Unexpected SHA-256 for {name}')
        staged[name] = found
    if args.out:
        out = args.out.resolve()
        if out.exists() or ROOT in out.parents or out == ROOT:
            raise ValueError('--out must be a new folder outside the checkout')
        if len(staged) != len(files):
            raise ValueError('--out needs --plugins')
        for name, found in staged.items():
            target = out / name
            target.parent.mkdir(parents=True, exist_ok=True)
            target.write_bytes(found)
        print(f'{len(staged)} update files written to {out}; {len(data["delete"])} files leave the item')
    else:
        print(f'{len(staged)} of {len(files)} update files reproduce from this checkout '
              f'({len(files) - len(staged)} compiled plugins not checked); '
              f'{len(data["delete"])} files leave the item, {len(data["known"])} files in all')


if __name__ == '__main__':
    main()
