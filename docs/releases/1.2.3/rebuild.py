"""Write and check the files of the MNO 1.2.3 update. Touches no installation.

    python3 docs/releases/1.2.3/rebuild.py --check
    python3 docs/releases/1.2.3/rebuild.py --plugins BUILT_PLUGINS --out NEW_FOLDER
    python3 docs/releases/1.2.3/rebuild.py --item-list FILE

1.2.3 is an update of the installed MNO 1.2.2 Workshop item: it adds files,
replaces files and removes files. update.json lists all three with their
SHA-256, and published-1.2.2.sha256 lists the whole 1.2.2 item as Steam
delivers it. Never publish the output folder or the development tree as a
whole Workshop item: Publish-MNO-123.ps1 builds the publishing copy from the
installed 1.2.2 item.

Where a file's bytes come from, in this order:
  the three plugins       BUILT_PLUGINS, the output of integration/mno-loader/build-keel-mods.sh
                          (.NET SDK 8.0.428, the 1.2.2 reference set, MNO Loader 1.2)
  the GCO definition      composed here: the published 1.2.2 file without the E-3C (campaigns.py),
                          the Arctic bases and forces (integration/world-sandbox/arctic_theatre.py)
                          each nation's own land forces (integration/land-warfare/land_warfare.py)
                          and the Career start points (CAREER_START_POINTS below)
  its operations manifest the published 1.2.2 file with the four counts of the new definition
  update/                 files worked out on the installed 1.2.2 bytes, which the builders do not
                          reproduce: texts, the Gallery's data files, the units a renamed weapon touches
  update.json "sources"   the builders' output, for every file whose bytes they do reproduce

--check needs no plugins: it checks every other file, the manifest and that
build-receipt.json describes this checkout's sources. --item-list writes the
whole 1.2.3 item as "sha256  path" lines, for checking a publishing copy.
"""
import argparse
import functools
import hashlib
import importlib.util
import json
import re
from pathlib import Path

import campaigns

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
PLUGINS = ('SEST.RuntimeFixes.dll', 'SEST.ContactsFix.dll', 'SEST.IdentifyDataPaths.dll')
GCO = 'dynamic_campaigns/sest-world-regions-2028/campaign.json'
OPERATIONS = 'dynamic_campaigns/sest-world-regions-2028/sest_operations.json'
COUNTED = ('bases', 'forces', 'patrols', 'catalogue')
# The game measured this hull when 1.2.2 was uploaded, so Steam's copy is not the release record's bytes.
MEASURED_AT_UPLOAD = {'vessels/usn_lhd_wasp.ini'}
# What a new GCO Career has to buy its first force with; what is left over stays with the Career as yard
# points. Dynamic Campaign Mod's Task Force Builder charges a ship as her hull plus her weapons, and for a
# modern hull the weapons are nearly all of it: read on the test PC on 23 December 2026, a 1991 Flight I
# Burke with her standard weapons is 498, a 2000 to 2005 Flight IIA 832, a 2011 one 885, the Flight III
# 1,281 and a 2022-fit Flight IIA 1,773. The "values" table of this file (233 to 245 for the same ships)
# is not what the player pays. 1.2.2 gave 500, one ship of the 1980s or 1990s against a side that fields
# its whole catalogue from the first day. The third small fix of 23 December 2026 raised it, after a
# player's report and on the owner's choice, to four Flight IIA Burkes of 2000 to 2005.
CAREER_START_POINTS_122 = 500
CAREER_START_POINTS = 3500


def sha(data):
    return hashlib.sha256(data).hexdigest()


def published():
    """Every file of the 1.2.2 item as Steam delivers it: path -> SHA-256."""
    listing = {}
    for line in (HERE / 'published-1.2.2.sha256').read_text(encoding='utf-8').splitlines():
        digest, path = line.split('  ', 1)
        listing[path] = digest
    return listing


def manifest():
    data = json.loads((HERE / 'update.json').read_bytes())
    files = {entry['path']: entry['sha256'] for entry in data['files']}
    baseline = {entry['path']: entry['sha256'] for entry in data['baseline']}
    delete = set(data['delete'])
    previous = json.loads((HERE.parent / '1.2.2' / 'update.json').read_bytes())
    before = published()
    if set(before) != set(previous['known']) | {entry['path'] for entry in previous['files']}:
        raise ValueError('published-1.2.2.sha256 is not the path list of the published 1.2.2 item')
    if any(before[entry['path']] != entry['sha256'] for entry in previous['files']
           if entry['path'] not in MEASURED_AT_UPLOAD):
        raise ValueError('published-1.2.2.sha256 differs from the 1.2.2 release record')
    if not delete <= set(before) or delete & set(files):
        raise ValueError('delete must name 1.2.2 files that 1.2.3 does not write')
    if set(data['known']) != (set(before) - delete) | set(files):
        raise ValueError('known is not the path list of the 1.2.3 item')
    if set(baseline) != (set(files) & set(before)) | delete or any(before[path] != digest for path, digest in baseline.items()):
        raise ValueError('baseline is not the 1.2.2 bytes of the files this update replaces or removes')
    if not set(data['essential']) <= set(data['known']):
        raise ValueError('an essential file is not a path of the 1.2.3 item')
    if any(files[path] == baseline.get(path) for path in files):
        raise ValueError('an update file equals its 1.2.2 bytes')
    return data, files


def expected():
    """The whole 1.2.3 item: path -> SHA-256."""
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


def module(name, path):
    spec = importlib.util.spec_from_file_location(name, path)
    loaded = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(loaded)
    return loaded


@functools.lru_cache(maxsize=1)
def gco():
    """The 1.2.3 GCO definition as a dict; see the module text for its four steps. Do not change the result."""
    arctic = module('mno_123_arctic', ROOT / 'integration/world-sandbox/arctic_theatre.py')
    land = module('mno_123_land', ROOT / 'integration/land-warfare/land_warfare.py')
    world = arctic.apply(json.loads(campaigns.build(GCO)))
    # the ground forces as they were then: integration/land-warfare/forces.json goes on with each update
    land.apply(world, json.loads((Path(__file__).resolve().parent / 'forces.json').read_text(encoding='utf-8')))
    if world['careerStarts']['budget'] != CAREER_START_POINTS_122:
        raise ValueError('careerStarts: the published 1.2.2 file no longer gives %d points' % CAREER_START_POINTS_122)
    world['careerStarts']['budget'] = CAREER_START_POINTS
    return world


def operations(world):
    """The published operations manifest with the counts of the new definition; nothing else changes."""
    text = (campaigns.BASE / OPERATIONS).read_text(encoding='utf-8')
    for key in COUNTED:
        text, found = re.subn(r'("%s": )\d+' % key, r'\g<1>%d' % len(world[key]), text)
        if found != 1:
            raise ValueError(f'sest_operations.json: expected one count for {key}')
    return text.encode('utf-8')


def payload(name, plugins=None, digest=None, sources=None):
    """The bytes of one update file, or None for a plugin when no built folder is given."""
    if name == GCO:
        return json.dumps(gco(), indent=2).encode()
    if name == OPERATIONS:
        return operations(gco())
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
    parser.add_argument('--item-list', type=Path, help='write the whole 1.2.3 item as "sha256  path" lines')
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
        if len(staged) != len(files):
            raise ValueError('not every update file was produced')
        if args.out.exists() or args.out.is_symlink():
            raise FileExistsError(args.out)
        if args.out.resolve().is_relative_to(ROOT) or args.out.resolve().is_relative_to(args.plugins.resolve()):
            raise ValueError('Use a new output folder outside the checkout and the plugin build')
        for name, found in staged.items():
            target = args.out / name
            target.parent.mkdir(parents=True, exist_ok=True)
            target.write_bytes(found)
    print(f'PASS: {len(staged)} of {len(files)} update files match update.json; {len(data["delete"])} files are removed'
          + (f'; written to {args.out}' if args.out else '; the plugins need --plugins'))


if __name__ == '__main__':
    main()
