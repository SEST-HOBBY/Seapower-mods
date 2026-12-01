#!/usr/bin/env python3
"""Re-derive MNO local-assembly recipes against the current author and game files.

The separate-distribution edition (GPT, 30 Nov 2026) ships most of SEST_Integration
as portable files and rebuilds the files that are mostly an author's text on the
player's PC, from that player's own subscribed Workshop folders and game install
(tools/Build-MNO-LocalContent.ps1, format mno-local-content-plan/1). Its generator
was not in the handoff. This tool rebuilds the recipe half of it:

  * the set of recipe paths comes from an existing plan (plus --rename old=new
    for files a capture renamed);
  * each recipe's donors are the files its old recipe copied from, looked up at
    their current bytes (Workshop: mods-source/<id>/<path>; game: --game, a
    StreamingAssets/original export of the build the PC runs); new paths take
    their donor from docs/mno/permissions/FILE-LIST.csv;
  * the target is the current canonical file (--canonical, normally
    integration/dist/SEST_Integration);
  * operations are whole lines: a run of target lines that appears as a run in
    a donor becomes one copy of that donor's bytes (from its LF view when the
    donor has CRLF and the target does not), everything else is a literal.

Every recipe is replayed and must reproduce the target's SHA-256. Recipes whose
literal additions exceed --max-literal-share of the file are reported, since
that means the donor no longer matches and the file would be shipped as text.

Read-only apart from --output. Never contacts Steam or the network.
"""
import argparse
import base64
import csv
import difflib
import hashlib
import json
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def sha(b):
    return hashlib.sha256(b).hexdigest()


def lf_view(b):
    return b.decode('latin-1').replace('\r\n', '\n').encode('latin-1')


def lines_with_offsets(b):
    out, pos = [], 0
    for line in b.splitlines(keepends=True):
        out.append((pos, line))
        pos += len(line)
    return out


def derive(target, donors):
    """donors: list of (sid, raw bytes). Returns operations covering target."""
    tl = target.splitlines(keepends=True)
    want_lf = b'\r\n' not in target
    # covered[i] = (sid, offset, length, lf) for target line i
    covered = [None] * len(tl)
    for sid, raw in donors:
        lf = want_lf and b'\r\n' in raw
        view = lf_view(raw) if lf else raw
        dl = lines_with_offsets(view)
        dlines = [l for _, l in dl]
        # match only the still-uncovered stretches against this donor
        i = 0
        while i < len(tl):
            if covered[i] is not None:
                i += 1
                continue
            j = i
            while j < len(tl) and covered[j] is None:
                j += 1
            sm = difflib.SequenceMatcher(None, tl[i:j], dlines, autojunk=False)
            for a, b, n in sm.get_matching_blocks():
                if n == 0:
                    continue
                # a lone blank or bracket line is not worth a copy of its own
                if n == 1 and len(tl[i + a].strip()) < 4:
                    continue
                for k in range(n):
                    off, line = dl[b + k]
                    covered[i + a + k] = (sid, off, len(line), lf)
            i = j
    ops, lit = [], bytearray()

    def flush():
        if lit:
            ops.append({'literal': base64.b64encode(bytes(lit)).decode('ascii')})
            lit.clear()
    for line, cov in zip(tl, covered):
        if cov is None:
            lit.extend(line)
            continue
        sid, off, n, lf = cov
        last = ops[-1]['copy'] if ops and 'copy' in ops[-1] and not lit else None
        if last and last['source'] == sid and last['lf'] == lf and last['offset'] + last['length'] == off:
            last['length'] += n
        else:
            flush()
            ops.append({'copy': {'source': sid, 'offset': off, 'length': n, 'lf': lf}})
    flush()
    return ops


def replay(ops, sources_bytes):
    out = bytearray()
    for op in ops:
        if 'literal' in op:
            out.extend(base64.b64decode(op['literal']))
        else:
            c = op['copy']
            raw = sources_bytes[c['source']]
            view = lf_view(raw) if c['lf'] else raw
            out.extend(view[c['offset']:c['offset'] + c['length']])
    return bytes(out)


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument('--plan', type=Path, required=True, help='existing local-content-plan.json')
    ap.add_argument('--canonical', type=Path, default=ROOT / 'integration/dist/SEST_Integration')
    ap.add_argument('--mods', type=Path, default=ROOT / 'mods-source')
    ap.add_argument('--game', type=Path, required=True, help='StreamingAssets/original export of the target build')
    ap.add_argument('--file-list', type=Path, default=ROOT / 'docs/mno/permissions/FILE-LIST.csv')
    ap.add_argument('--rename', action='append', default=[], metavar='OLD=NEW')
    ap.add_argument('--drop', action='append', default=[], metavar='PATH', help='a recipe path no longer shipped')
    ap.add_argument('--new', action='append', default=[], metavar='PATH',
                    help='a canonical path with no old recipe: becomes one if its best single donor '
                         '(mods-source/*/PATH or the game file) covers at least --min-new-share of it')
    ap.add_argument('--min-new-share', type=float, default=0.5)
    ap.add_argument('--max-literal-share', type=float, default=0.5)
    ap.add_argument('--output', type=Path, required=True)
    ap.add_argument('--report', type=Path)
    a = ap.parse_args()

    old = json.loads(a.plan.read_text(encoding='utf-8'))
    renames = dict(r.split('=', 1) for r in a.rename)
    drops = set(a.drop)
    inventory = {}
    if a.file_list.is_file():
        for row in csv.DictReader(a.file_list.open(encoding='utf-8-sig')):
            inventory.setdefault(row['shipped_path'], row)

    def donor_bytes(root, wid, path):
        p = (a.game / path) if root == 'vanilla' else (a.mods / wid / path)
        return p.read_bytes() if p.is_file() else None

    sources, sources_bytes, sid_of = {}, {}, {}

    def source_id(root, wid, path):
        key = (root, wid, path)
        if key in sid_of:
            return sid_of[key]
        b = donor_bytes(root, wid, path)
        if b is None:
            return None
        sid = f's{len(sid_of) + 1:04d}'
        sid_of[key] = sid
        sources[sid] = {'root': root, 'workshop_id': wid, 'path': path, 'bytes': len(b), 'sha256': sha(b)}
        if root == 'vanilla':
            del sources[sid]['workshop_id']
        sources_bytes[sid] = b
        return sid

    def best_donor(target, path):
        cands = [('vanilla', None, path)] if (a.game / path).is_file() else []
        cands += sorted(('workshop', d.name, path) for d in a.mods.iterdir()
                        if d.is_dir() and d.name.isdigit() and (d / path).is_file())
        best = None
        for root, wid, p in cands:
            ops = derive(target, [('x', donor_bytes(root, wid, p))])
            copied = sum(op['copy']['length'] for op in ops if 'copy' in op)
            if best is None or copied > best[0]:
                best = (copied, root, wid, p)
        return best

    recipes, problems, notes = [], [], []
    for rec in old['recipes']:
        path = rec['path']
        if path in drops:
            notes.append(f'dropped {path}')
            continue
        path = renames.get(path, path)
        target_file = a.canonical / path
        if not target_file.is_file():
            problems.append(f'{path}: not in the canonical tree (rename or drop it)')
            continue
        target = target_file.read_bytes()
        donors = []
        for op in rec['operations']:
            if 'copy' in op:
                s = old['sources'][op['copy']['source']]
                key = (s['root'], s.get('workshop_id'), s['path'])
                if key not in [d[0] for d in donors]:
                    donors.append((key, None))
        resolved, gone = [], False
        for (root, wid, p), _ in donors:
            if root == 'workshop' and path in renames.values():
                # the donor was renamed with the output
                for o, n in renames.items():
                    if n == path and p.endswith(Path(o).name):
                        p = str(Path(p).parent / Path(n).name)
            sid = source_id(root, wid, p)
            if sid is None:
                notes.append(f'{path}: donor {root}:{wid or ""}/{p} is gone')
                gone = True
                continue
            resolved.append(sid)
        if gone:
            best = best_donor(target, path)
            if best:
                sid = source_id(*best[1:])
                if sid not in resolved:
                    resolved.append(sid)
                    notes.append(f'{path}: added donor {best[1]}:{best[2] or ""}/{best[3]}')
        if not resolved and path in inventory:
            row = inventory[path]
            src = row['author_source']
            if src.startswith('mods-source/'):
                _, wid, rel = src.split('/', 2)
                sid = source_id('workshop', wid, rel)
                if sid:
                    resolved.append(sid)
        ops = derive(target, [(sid, sources_bytes[sid]) for sid in resolved])
        if replay(ops, sources_bytes) != target:
            problems.append(f'{path}: replay does not reproduce the target')
            continue
        copied = sum(op['copy']['length'] for op in ops if 'copy' in op)
        literal = len(target) - copied
        if not resolved or literal > a.max_literal_share * len(target):
            notes.append(f'{path}: literal {literal} of {len(target)} bytes'
                         + ('' if resolved else ' (no donor)'))
        recipes.append({'path': path, 'bytes': len(target), 'sha256': sha(target), 'operations': ops,
                        'source_copy_bytes': copied, 'literal_addition_bytes': literal})

    for path in a.new:
        target_file = a.canonical / path
        if not target_file.is_file():
            problems.append(f'{path}: --new path not in the canonical tree')
            continue
        target = target_file.read_bytes()
        best = best_donor(target, path)
        if not best or best[0] < a.min_new_share * len(target):
            notes.append(f'{path}: new path kept portable (best donor covers '
                         f'{best[0] if best else 0} of {len(target)} bytes)')
            continue
        sid = source_id(best[1], best[2], best[3])
        ops = derive(target, [(sid, sources_bytes[sid])])
        if replay(ops, sources_bytes) != target:
            problems.append(f'{path}: replay does not reproduce the target')
            continue
        copied = sum(op['copy']['length'] for op in ops if 'copy' in op)
        notes.append(f'{path}: new recipe from {best[1]}:{best[2] or ""}/{best[3]} '
                     f'({copied} of {len(target)} bytes copied)')
        recipes.append({'path': path, 'bytes': len(target), 'sha256': sha(target), 'operations': ops,
                        'source_copy_bytes': copied, 'literal_addition_bytes': len(target) - copied})

    # sources numbered in first-use order; keep only those a recipe copies
    used = {op['copy']['source'] for r in recipes for op in r['operations'] if 'copy' in op}
    plan = {k: v for k, v in old.items() if k not in ('sources', 'recipes')}
    plan['sources'] = {sid: sources[sid] for sid in sorted(used)}
    plan['recipes'] = recipes
    plan['required_workshop_ids'] = sorted({s['workshop_id'] for s in plan['sources'].values() if s['root'] == 'workshop'}
                                           | set(old.get('required_workshop_ids', [])))
    a.output.write_text(json.dumps(plan, indent=1, ensure_ascii=False) + '\n', encoding='utf-8')
    report = {'recipes': len(recipes), 'sources': len(plan['sources']),
              'copied_bytes': sum(r['source_copy_bytes'] for r in recipes),
              'literal_bytes': sum(r['literal_addition_bytes'] for r in recipes),
              'problems': problems, 'notes': notes}
    if a.report:
        a.report.write_text(json.dumps(report, indent=1, ensure_ascii=False) + '\n', encoding='utf-8')
    print(f"{len(recipes)} recipes from {len(plan['sources'])} sources; "
          f"{report['copied_bytes']} bytes copied, {report['literal_bytes']} literal; "
          f"{len(problems)} problem(s), {len(notes)} note(s)")
    for p in problems:
        print('PROBLEM ' + p)
    return 1 if problems else 0


if __name__ == '__main__':
    sys.exit(main())
