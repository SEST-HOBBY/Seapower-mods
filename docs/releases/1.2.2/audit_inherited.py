"""Compare the edition plan, archived 1.2.1 sample and optional 1.2.2 inventory."""
import argparse
from collections import Counter
import hashlib
import json
from pathlib import Path

from compare_install import HERE, read


def compare(plan, archive, installed=None):
    manifest = json.loads((HERE / 'update.json').read_bytes())
    old = set(manifest['known'])
    changed = {row['path'] for row in manifest['files']}
    if plan.get('format') != 'mno-local-content-plan/1':
        raise ValueError('Expected local-content-plan.json from the edition builder')
    target = {x['path']: x['sha256'] for x in plan['files']}
    if set(target) - changed != old - changed or len(plan["files"]) != len(target):
        raise ValueError('Inherited edition plan paths differ from the 1.2.1 baseline')
    if not (archive / '_info.ini').is_file():
        raise ValueError('Expected the archived 1.2.1 item directory')
    for name in sorted(old - changed):
        sample = archive / name
        before = hashlib.sha256(sample.read_bytes()).hexdigest() if sample.is_file() else None
        if installed is None:
            label = 'no sample' if before is None else (
                'sample matches plan' if before == target[name] else 'sample differs from plan')
        else:
            actual = installed.get(name.casefold(), {}).get('sha256')
            if not actual:
                label = 'missing'
            elif actual == target[name]:
                label = 'matches plan' if before in (None, actual) else 'matches plan only'
            elif actual == before:
                label = 'matches archive only'
            else:
                label = 'unexplained'
        yield name, label


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('plan', type=Path)
    parser.add_argument('archive', type=Path)
    parser.add_argument('--installed', type=Path)
    parser.add_argument('--details', action='store_true')
    args = parser.parse_args()
    inventory = read(args.installed) if args.installed else None
    rows = list(compare(json.loads(args.plan.read_bytes()), args.archive, inventory))
    counts = Counter(label for _, label in rows)
    if args.details:
        for name, label in rows:
            print(label, name, sep='\t')
    print(len(rows), 'inherited paths')
    for label, count in sorted(counts.items()):
        print(label, count)
    if inventory is None:
        print('Coverage only. No subscriber inventory supplied.')
    elif counts['matches plan'] != len(rows):
        raise SystemExit('Review differences before tagging. No files were modified.')
