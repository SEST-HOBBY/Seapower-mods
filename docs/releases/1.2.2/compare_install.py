"""Audit Workshop paths and R4 hashes. Optionally check all bytes against a second inventory."""
import argparse
import json
from pathlib import Path
import re

HERE = Path(__file__).resolve().parent
MEASURED = 'c10e95de04d9fc29320c72bb1f1a67c4d72dc4d2593565c14ed6cfcf77fe91e7'


def read(path):
    obj = json.loads(path.read_bytes())
    if obj['item'] != '3849057685':
        raise ValueError('Wrong item')
    rows = {}
    for row in obj['files']:
        name = row['path'].casefold()
        if name in rows or not re.fullmatch('[0-9a-f]{64}', row['sha256']):
            raise ValueError('Duplicate path or invalid digest: ' + name)
        rows[name] = row
    return rows


def audit(rows, baseline=None):
    manifest = json.loads((HERE / 'update.json').read_bytes())
    updates = {x['path'].casefold(): x['sha256'] for x in manifest['files']}
    expected = {name.casefold() for name in manifest['known']} | updates.keys()
    missing = expected - rows.keys()
    extra = rows.keys() - expected
    bad = set()
    for key in updates.keys() & rows.keys():
        if rows[key]['sha256'] != updates[key]:
            if key == 'vessels/usn_lhd_wasp.ini' and rows[key].get('normalized') == MEASURED:
                print('Reviewed Wasp measurement variant')
            else:
                bad.add(key)
    print(f'{len(expected)} expected paths, {len(rows)} installed, '
          f'{len(updates.keys() & rows.keys()) - len(bad)}/{len(updates)} R4 hashes accepted')
    for label, paths in [('Missing', missing), ('Extra', extra), ('Changed R4', bad)]:
        for name in sorted(paths):
            print(label, name)
    if baseline is None:
        print('Inherited files checked by path only. Retain the inventory for full byte comparisons.')
    else:
        if expected - baseline.keys():
            raise ValueError('Reference inventory is incomplete')
        for name in sorted(rows.keys() & expected):
            if rows[name]['sha256'] != baseline[name]['sha256']:
                print('Different bytes', name)
                bad.add(name)
    return int(bool(missing or extra or bad))


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('inventory', type=Path)
    parser.add_argument('--reference', type=Path)
    args = parser.parse_args()
    raise SystemExit(audit(read(args.inventory), read(args.reference) if args.reference else None))
