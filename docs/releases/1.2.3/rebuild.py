"""Write and check the nine files of the MNO 1.2.3 update. Touches no installation.

    python3 docs/releases/1.2.3/rebuild.py --check
    python3 docs/releases/1.2.3/rebuild.py --plugins BUILT_PLUGINS --out NEW_FOLDER

1.2.3 is an update of the installed MNO 1.2.2 Workshop item: three compiled
plugins, the three GCO campaign definitions (campaigns.py) and three texts
(update/). update.json lists them with their SHA-256. Never publish the
output folder or the development tree as a whole Workshop item:
Publish-MNO-123.ps1 builds the publishing copy from the installed 1.2.2 item.

--check needs no plugins: it checks the texts, the campaigns, the manifest and
that build-receipt.json describes this checkout's sources. BUILT_PLUGINS is
the output of integration/mno-loader/build-keel-mods.sh (.NET SDK 8.0.428,
the 1.2.2 reference set, MNO Loader 1.2).
"""
import argparse
import hashlib
import json
from pathlib import Path

import campaigns

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
PLUGINS = ('SEST.RuntimeFixes.dll', 'SEST.ContactsFix.dll', 'SEST.IdentifyDataPaths.dll')


def sha(data):
    return hashlib.sha256(data).hexdigest()


def manifest():
    data = json.loads((HERE / 'update.json').read_bytes())
    files = {entry['path']: entry['sha256'] for entry in data['files']}
    baseline = {entry['path']: entry['sha256'] for entry in data['baseline']}
    previous = json.loads((HERE.parent / '1.2.2' / 'update.json').read_bytes())
    published = {entry['path']: entry['sha256'] for entry in previous['files']}
    if set(data['known']) != set(previous['known']) | set(published):
        raise ValueError('known is not the path list of the published 1.2.2 item')
    if set(files) != set(baseline) or any(published.get(path) != digest for path, digest in baseline.items()):
        raise ValueError('baseline is not the 1.2.2 bytes of the files this update replaces')
    if not set(files) <= set(data['known']) or not set(data['essential']) <= set(data['known']):
        raise ValueError('an update or essential file is not a path of the 1.2.2 item')
    if any(files[path] == baseline[path] for path in files):
        raise ValueError('an update file equals its 1.2.2 bytes')
    return data, files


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


def payload(name, plugins=None):
    """The bytes of one update file; a plugin comes from the built folder."""
    if name in campaigns.recipe()['campaigns']:
        return campaigns.build(name)
    if name.startswith('plugins/') and name.endswith('.dll'):
        if plugins is None:
            return None
        return (plugins / Path(name).name).read_bytes()
    return (HERE / 'update' / name).read_bytes()


def main():
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument('--check', action='store_true', help='check everything that needs no compiled plugins')
    parser.add_argument('--plugins', type=Path, help='folder with the three built plugins')
    parser.add_argument('--out', type=Path, help='a new folder outside the checkout for the nine files')
    args = parser.parse_args()
    if not args.check and not (args.plugins and args.out):
        parser.error('give --check, or --plugins and --out')
    _, files = manifest()
    receipt()
    staged = {}
    for name, digest in files.items():
        data = payload(name, args.plugins)
        if data is None:
            continue
        if sha(data) != digest:
            raise ValueError(f'Unexpected SHA-256 for {name}')
        staged[name] = data
    if args.out:
        if len(staged) != len(files):
            raise ValueError('not every update file was produced')
        if args.out.exists() or args.out.is_symlink():
            raise FileExistsError(args.out)
        if args.out.resolve().is_relative_to(ROOT) or args.out.resolve().is_relative_to(args.plugins.resolve()):
            raise ValueError('Use a new output folder outside the checkout and the plugin build')
        for name, data in staged.items():
            target = args.out / name
            target.parent.mkdir(parents=True, exist_ok=True)
            target.write_bytes(data)
    print(f'PASS: {len(staged)} of {len(files)} update files match update.json'
          + (f'; written to {args.out}' if args.out else '; the plugins need --plugins'))


if __name__ == '__main__':
    main()
