#!/usr/bin/env python3
"""The battalions of MNO's ground war: check them, look their claims up, pack them.

    python3 battalions.py check      every unit is one the standard mod list
                                     carries, every unit has a claim, every
                                     battalion four vehicles
    python3 battalions.py sources    look every 'in service' and 'closest type'
                                     claim not looked up yet up in the Wikipedia
                                     article it names (needs the network)
    python3 battalions.py recheck    the same for every claim, about three minutes
    python3 battalions.py build      write ../pack/battalions.tsv

The units, the standard mod list and the look-up are those of
../../land-warfare/land_warfare.py; a unit that forces.json already lists for a
nation has its source there.
"""
import datetime
import json
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parents[1] / 'land-warfare'))
import land_warfare as land  # noqa: E402

FILE = HERE / 'battalions.json'
PACK = HERE.parent / 'pack' / 'battalions.tsv'
ROLES = {'tank': 'Tank', 'light tank': 'LightTank', 'fighting vehicle': 'AntiTank', 'anti-tank': 'AntiTank',
         'carrier': 'Carrier', 'air defence': 'AntiAir', 'artillery': 'Artillery'}
BASES = ('in service', 'closest type', 'stand-in')
SIZE = 4
MOST = 9  # garrisons of one nation; each place keeps one of them (core/Battalions.cs, Choice)


def claimed(data, forces, nation, unit):
    """The claim about a unit of a nation: this file's own, or forces.json's."""
    own = data['claims'].get(nation, {}).get(unit)
    if own:
        return own
    sections = forces['nations'].get(nation, {})
    return next((e for s in ('troops', 'garrisons', 'airDefence') for e in sections.get(s, []) if e['unit'] == unit), None)


def each(data):
    for nation, kinds in data['nations'].items():
        for kind, battalion in kinds.items():
            for entry in battalion['vehicles'] + [battalion['support']]:
                yield nation, kind, entry


def check(data, forces):
    problems, seen, used = [], {}, set()
    game, mods = land.seapower(), land.standard_mods()
    if data['format'] != 'mno-ground-battalions/1':
        problems.append('unknown format')
    for nation, kinds in data['nations'].items():
        more = [f'garrison {n}' for n in range(2, MOST + 1)]
        if 'garrison' not in kinds or set(kinds) - {'garrison', 'landing', *more} or [k for k in more if k in kinds] != more[:sum(k in kinds for k in more)]:
            problems.append(f'{nation}: needs a garrison, and may have a garrison 2 to {MOST} without a gap, and a landing')
        for kind, battalion in kinds.items():
            if sum(v['count'] for v in battalion['vehicles']) != SIZE:
                problems.append(f'{nation} {kind}: not {SIZE} vehicles')
    for nation, kind, entry in each(data):
        unit = entry['unit']
        used.add((nation, unit))
        if entry['role'] not in ROLES:
            problems.append(f'{nation} {kind}: {unit} has no known role')
        elif seen.setdefault(unit, entry['role']) != entry['role']:
            problems.append(f'{unit} is a {seen[unit]} and a {entry["role"]}')
        claim = claimed(data, forces, nation, unit)
        if claim is None:
            problems.append(f'{nation}: nothing says what {unit} stands for')
        elif claim['basis'] not in BASES or (claim['basis'] != 'stand-in' and unit in data['claims'].get(nation, {}) and 'page' not in claim):
            problems.append(f'{nation}: {unit} needs a basis and, unless a stand-in, a source')
        info = game.unit_info(unit)
        if info is None:
            problems.append(f'{nation}: no unit file for {unit}')
            continue
        source = land.provider_id(info)
        if source not in mods and source not in ('game', 'MNO'):
            problems.append(f'{nation}: {unit} comes from {source}, which is not in the standard mod list')
        if info['guidance'] and not info['guidance'] & set(info['radars']):
            problems.append(f'{nation}: {unit} needs a radar it does not carry')
    problems += [f'{nation}: {unit} has a claim and no battalion' for nation, units in data['claims'].items() for unit in units if (nation, unit) not in used]
    return sorted(set(problems))


def sources(data, every):
    """Look the claims up; returns those whose page does not say it."""
    pages, missing, today = {}, [], datetime.date.today().isoformat()
    for nation, units in data['claims'].items():
        for unit, claim in units.items():
            if 'page' not in claim or ('checked' in claim and not every):
                continue
            page = claim['page']
            if page not in pages:
                try:
                    pages[page] = land.article(page, pause=1.0)
                except OSError as error:
                    pages[page] = None
                    print(f'{page}: {error}', file=sys.stderr)
            if pages[page] is not None and claim['find'].lower() in pages[page].lower():
                claim['checked'] = today
            else:
                claim.pop('checked', None)
                missing.append(f'{nation}: {unit} ({claim["find"]}) is not in "{page}"')
    return missing


def lines(data):
    yield 'mno-ground-battalions/1'
    for nation, kinds in sorted(data['nations'].items()):
        for kind, battalion in sorted(kinds.items()):
            vehicles = ','.join(f"{v['count']}*{v['unit']}:{ROLES[v['role']]}" for v in battalion['vehicles'])
            yield '\t'.join((nation, kind, battalion['name'], vehicles, f"{battalion['support']['unit']}:{ROLES[battalion['support']['role']]}"))


def main(what):
    data = json.loads(FILE.read_text(encoding='utf-8'))
    forces = land.read('forces.json')
    if what in ('sources', 'recheck'):
        missing = sources(data, what == 'recheck')
        FILE.write_text(json.dumps(data, ensure_ascii=False, indent=1) + '\n', encoding='utf-8')
        print('\n'.join(missing) or 'every claim found')
        return 1 if missing else 0
    problems = check(data, forces)
    if problems:
        print('\n'.join(problems))
        return 1
    bases = [claimed(data, forces, n, e['unit'])['basis'] for n, e in {(n, e['unit']): (n, e) for n, _, e in each(data)}.values()]
    print(f"{len(data['nations'])} nations, {sum(len(k) for k in data['nations'].values())} battalions; " + ', '.join(f'{bases.count(b)} {b}' for b in BASES))
    if what == 'build':
        PACK.write_text('\n'.join(lines(data)) + '\n', encoding='utf-8')
    return 0


if __name__ == '__main__':
    if len(sys.argv) != 2 or sys.argv[1] not in ('check', 'sources', 'recheck', 'build'):
        sys.exit(__doc__)
    sys.exit(main(sys.argv[1]))
