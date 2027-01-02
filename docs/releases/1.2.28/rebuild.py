"""Write and check the files of the MNO 1.2.28 update. Touches no installation.

    python3 docs/releases/1.2.28/rebuild.py --check
    python3 docs/releases/1.2.28/rebuild.py --plugins BUILT_PLUGINS --out NEW_FOLDER
    python3 docs/releases/1.2.28/rebuild.py --item-list FILE

1.2.28 is an update of the published MNO 1.2.27 Workshop item: it replaces
files and adds new ones. update.json lists them with their SHA-256 in
1.2.28 and, for the replaced ones, in 1.2.27; every other file is the 1.2.27
item's, whose list comes from docs/releases/1.2.27. Never publish the output
folder or the development tree as a whole Workshop item: the publishing copy
is the installed 1.2.27 item with these files laid over it and the "delete" files
taken out.

Where a file's bytes come from:
  the four plugins      BUILT_PLUGINS, the output of integration/mno-loader/build-keel-mods.sh
  update/               the plugin list, worked out on the published one
  the edition's texts   integration/edition/overrides
  missions/             integration/generated-forces
  plugins/ground/       integration/ground-war/pack
  everything else       integration/dist/SEST_Integration, the builders' output

--check needs no plugins: it checks every other file, the manifest and that
build-receipt.json describes this checkout's sources. --item-list writes the
whole 1.2.28 item as "sha256  path" lines, for checking a publishing copy.
"""
import argparse
import functools
import hashlib
import importlib.util
import json
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
PLUGINS = ('SEST.RuntimeFixes.dll', 'SEST.ContactsFix.dll', 'SEST.IdentifyDataPaths.dll', 'MNO.GroundWar.dll')


def sha(data):
    return hashlib.sha256(data).hexdigest()


@functools.cache  # each release reads the one before it: without this the reads double per release
def published():
    """Every file of the published 1.2.27 item: path -> SHA-256, from that release's record."""
    spec = importlib.util.spec_from_file_location('mno_1227_rebuild', HERE.parent / '1.2.27' / 'rebuild.py')
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module.expected()


def manifest():
    data = json.loads((HERE / 'update.json').read_bytes())
    files = {entry['path']: entry['sha256'] for entry in data['files']}
    baseline = {entry['path']: entry['sha256'] for entry in data['baseline']}
    before = published()
    removed = set(data['delete'])
    if removed & set(files) or not removed <= set(baseline):
        raise ValueError('a removed file is also written, or its 1.2.27 bytes are not recorded')
    if set(baseline) != (set(files) | removed) & set(before) or any(before[path] != digest for path, digest in baseline.items()):
        raise ValueError('baseline is not the 1.2.27 bytes of the files this update replaces and removes')
    if any(files.get(path) == baseline[path] for path in baseline):
        raise ValueError('an update file equals its 1.2.27 bytes')
    return data, files


def expected():
    """The whole 1.2.28 item: path -> SHA-256."""
    data, files = manifest()
    return {path: digest for path, digest in {**published(), **files}.items() if path not in data['delete']}


def receipt():
    """The compile record, held to the manifest and to this checkout's sources."""
    data = json.loads((HERE / 'build-receipt.json').read_bytes())
    item = expected()
    for name in PLUGINS:
        if data['files'][name] != item['plugins/' + name]:
            raise ValueError(f'build-receipt.json and the item differ on {name}')
    changed = [name for name, digest in data['source_files'].items()
               if not (ROOT / name).is_file() or sha((ROOT / name).read_bytes()) != digest]
    if changed:
        raise ValueError('sources changed since the recorded build (rebuild, then refresh '
                         'build-receipt.json and update.json): ' + ', '.join(changed[:4]))
    return data


def payload(name, plugins=None):
    """The bytes of one update file, or None for a plugin when no built folder is given."""
    if Path(name).name in PLUGINS:
        return None if plugins is None else (plugins / Path(name).name).read_bytes()
    for folder in (HERE / 'update', ROOT / 'integration/edition/overrides', ROOT / 'integration/dist/SEST_Integration',
                   ROOT / 'integration/generated-forces'):
        if (folder / name).is_file():
            return (folder / name).read_bytes()
    if name.startswith('plugins/ground/'):
        return (ROOT / 'integration/ground-war/pack' / Path(name).name).read_bytes()
    raise FileNotFoundError(name)


def main():
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument('--check', action='store_true', help='check everything that needs no compiled plugins')
    parser.add_argument('--plugins', type=Path, help='folder with the four built plugins')
    parser.add_argument('--out', type=Path, help='a new folder outside the checkout for the update files')
    parser.add_argument('--item-list', type=Path, help='write the whole 1.2.28 item as "sha256  path" lines')
    args = parser.parse_args()
    if not args.check and not (args.plugins and args.out) and not args.item_list:
        parser.error('give --check, or --plugins and --out, or --item-list')
    _, files = manifest()
    receipt()
    if args.item_list:
        item = expected()
        args.item_list.write_text(''.join(f'{item[path]}  {path}\n' for path in sorted(item)), encoding='utf-8')
        print(f'{len(item)} files listed in {args.item_list}')
    staged = {name: found for name in files if (found := payload(name, args.plugins)) is not None}
    for name, found in staged.items():
        if sha(found) != files[name]:
            raise ValueError(f'Unexpected SHA-256 for {name}')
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
        print(f'{len(staged)} update files written to {out}')
    elif args.check:
        print(f'{len(staged)} of {len(files)} update files reproduce from this checkout '
              f'({len(files) - len(staged)} compiled plugins not checked)')


if __name__ == '__main__':
    main()
