#!/usr/bin/env python3
"""Advisory inventory delta; no rights verdicts, writes, or network access.

Run from a checkout containing the original inventory commit. Reports file
changes that require provenance review, not a legal determination. JSON is
printed to stdout; redirect it to a private working directory if desired.
"""
import argparse
import csv
import io
import json
import re
import subprocess
import sys
from collections import Counter
from pathlib import Path, PurePosixPath

ROOT = Path(__file__).resolve().parents[1]
BASELINE = 'fc6e618c8ef48edd0c6b8641c1249a3e6983a0af'
MANIFEST = 'docs/releases/20261107/upload-manifest.json'
INVENTORY = 'docs/mno/permissions/FILE-LIST.csv'


def manifest_index(doc):
    rows = doc['files']
    if not isinstance(rows, list) or not rows or doc['file_count'] != len(rows):
        raise ValueError('manifest count mismatch or empty list')
    out, seen = {}, set()
    for row in rows:
        p = row['path']
        if (not isinstance(p, str) or not p or p != PurePosixPath(p).as_posix()
                or p.startswith('/') or '\\' in p or ':' in p
                or any(s in ('', '.', '..') for s in p.split('/'))):
            raise ValueError(f'invalid manifest path: {p!r}')
        if p.casefold() in seen:
            raise ValueError(f'duplicate/case-colliding manifest path: {p}')
        seen.add(p.casefold())
        if not re.fullmatch(r'[0-9a-f]{64}', row['sha256']):
            raise ValueError(f'invalid hash: {p}')
        if type(row['bytes']) is not int or row['bytes'] < 0:
            raise ValueError(f'invalid byte count: {p}')
        out[p] = {'sha256': row['sha256'], 'bytes': row['bytes']}
    return out


def inventory_rows(data):
    reader = csv.DictReader(io.StringIO(data.lstrip('\ufeff'), newline=''))
    required = {'shipped_path', 'author_group', 'workshop_id', 'class', 'author_source'}
    if not required.issubset(reader.fieldnames or []):
        raise ValueError('inventory missing required columns')
    rows = list(reader)
    if not rows or any(None in x or any(x.get(k) is None for k in required)
                       or not x['shipped_path'] for x in rows):
        raise ValueError('empty or malformed inventory')
    if len({x['shipped_path'].casefold() for x in rows}) != len(rows):
        raise ValueError('duplicate inventory path; reconcile before comparing')
    return rows


def audit(before_doc, after_doc, inventory):
    before, after = manifest_index(before_doc), manifest_index(after_doc)
    added = sorted(after.keys() - before.keys())
    removed = sorted(before.keys() - after.keys())
    changed = sorted(p for p in before.keys() & after.keys() if before[p] != after[p])
    inventory_changes, inventory_counts, author_counts = [], Counter(), {}
    inventoried = {r['shipped_path'] for r in inventory}
    for row in inventory:
        p = row['shipped_path']
        state = ('baseline_missing' if p not in before else 'removed' if p not in after
                 else 'changed' if before[p] != after[p] else 'unchanged')
        inventory_counts[state] += 1
        author_counts.setdefault(row['author_group'], Counter())[state] += 1
        if state != 'unchanged':
            inventory_changes.append({'path': p, 'state': state,
                **{k: row[k] for k in ('author_group', 'workshop_id', 'class', 'author_source')},
                'before': before.get(p), 'after': after.get(p)})
    def records(paths):
        return [{'path': p, 'before': before.get(p), 'after': after.get(p),
                 'in_baseline_inventory': p in inventoried} for p in paths]
    return {
        'mode': 'advisory-not-permission-clearance',
        'before_files': len(before), 'after_files': len(after),
        'counts': {'added': len(added), 'removed': len(removed), 'changed': len(changed),
                   'unchanged': len(after) - len(added) - len(changed)},
        'baseline_inventory_rows': len(inventory),
        'inventory_states': dict(sorted(inventory_counts.items())),
        'authors': {k: dict(sorted(v.items())) for k, v in sorted(author_counts.items())},
        'inventory_changes': sorted(inventory_changes, key=lambda x: x['path']),
        'added': records(added), 'removed': records(removed), 'changed': records(changed),
        'review_note': ('Review all additions and modified content; an unchanged file does not establish '
                        'permission, and changed bytes alone do not establish new authorship. '
                        'Re-run the full provenance inventory and check code/data/image licences separately.')
    }


def git_read(root, revision, path):
    # Accept only a full commit SHA; never evaluate user-provided revision syntax.
    if not re.fullmatch(r'[0-9a-f]{40}', revision):
        raise ValueError('baseline must be a full lowercase 40-character Git commit SHA')
    return subprocess.run(['git', '-C', str(root), 'show', revision + ':' + path],
                          check=True, capture_output=True).stdout.decode('utf-8-sig')


def main(argv=None):
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('--root', type=Path, default=ROOT)
    p.add_argument('--baseline', default=BASELINE, help='commit containing both original manifest and inventory')
    args = p.parse_args(argv)
    try:
        before = json.loads(git_read(args.root, args.baseline, MANIFEST))
        inventory = inventory_rows(git_read(args.root, args.baseline, INVENTORY))
        current = json.loads((args.root / MANIFEST).read_text(encoding='utf-8-sig'))
        result = audit(before, current, inventory)
        result['baseline_commit'] = args.baseline
        print(json.dumps(result, indent=2, ensure_ascii=True))
        return 0
    except (OSError, ValueError, TypeError, KeyError, subprocess.CalledProcessError) as e:
        print(f'Cannot produce inventory delta: {e}', file=sys.stderr)
        return 2


if __name__ == '__main__':
    sys.exit(main())
