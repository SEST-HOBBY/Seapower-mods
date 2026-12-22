#!/usr/bin/env python3
"""Land warfare for MNO: fronts, each nation's ground forces, and a census.

    python3 integration/land-warfare/land_warfare.py check
    python3 integration/land-warfare/land_warfare.py campaigns --out NEW_FOLDER
    python3 integration/land-warfare/land_warfare.py apply CAMPAIGN.json --out NEW.json
    python3 integration/land-warfare/land_warfare.py census [--json]
    python3 integration/land-warfare/land_warfare.py sources [--write]

check       every test this folder can make without the game: the fronts in
            theatres.json compile to exactly the land keys of the published
            campaigns, every unit in forces.json is one the standard mod list
            provides, every air-defence launcher has its radar beside it, and
            the campaign files come out with the recorded SHA-256.
campaigns   write the three GCO campaign definitions with forces.json applied.
            The source is the MNO 1.2.3 definition (docs/releases/1.2.3), which
            this folder reads and never changes.
apply       the same change on one campaign.json as it stands, for an integrator
            whose copy already carries other threads' edits.
census      count the land units in every mission of the pack, by side and by
            what they are, and the land data of each GCO campaign.
sources     look each 'in service' and 'closest type' entry of forces.json up
            in the Wikipedia article it names. Needs the network; nothing else
            here does.

theatres.json and forces.json name no game or mod structure beyond unit ids.
Everything that knows Dynamic Campaign Mod's campaign format is in the
"Dynamic Campaign Mod" part of this file; everything that knows Sea Power's
mission and unit files is in the "Sea Power" part.
"""
import argparse
import collections
import datetime
import hashlib
import importlib.util
import json
import re
import sys
import time
import urllib.error
import urllib.parse
import urllib.request
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
PACK = ROOT / 'integration' / 'dist' / 'SEST_Integration'
RELEASE = ROOT / 'docs' / 'releases'
PUBLISHED = RELEASE / '1.2.2' / 'update'
SECTIONS = ('garrisons', 'airDefence', 'troops')
BASES = ('in service', 'closest type', 'stand-in')
LAND_KEYS = ('landGridOrigin', 'landNations', 'landWar', 'divisionTemplates')


def read(name):
    return json.loads((HERE / name).read_bytes())


# --------------------------------------------------------------------------
# Portable part: no game, no mod.

def check_theatre(key, theatre):
    """Why a front cannot be compiled, as a list of plain sentences."""
    problems = []
    sides = theatre['sides']
    if set(sides) != {'blue', 'red'}:
        problems.append(f'{key}: needs exactly a blue and a red side')
        return problems
    line = theatre['startLine']
    if {line['left'], line['right']} != {'blue', 'red'}:
        problems.append(f'{key}: the start line needs blue on one hand and red on the other')
    lats = [p[0] for p in theatre['area']]
    lons = [p[1] for p in theatre['area']]
    for side, kind, lat, lon in theatre['divisions']:
        if side not in sides:
            problems.append(f'{key}: division of unknown side {side}')
        if not (min(lats) <= lat <= max(lats) and min(lons) <= lon <= max(lons)):
            problems.append(f'{key}: {side} {kind} at {lat}, {lon} is outside the front area')
        elif hand_of(line['points'], lat, lon) != side_hand(line, side):
            problems.append(f'{key}: {side} {kind} at {lat}, {lon} starts on the enemy side of the line')
    for side, entry in sides.items():
        _, lat, lon = entry['city']
        if hand_of(line['points'], lat, lon) != side_hand(line, side):
            problems.append(f"{key}: {entry['city'][0]} is on the enemy side of the start line")
    return problems


def side_hand(line, side):
    return 'left' if line['left'] == side else 'right'


def hand_of(points, lat, lon):
    """Which hand of the start line a place is on, walking the line in order.

    The nearest segment decides. Longitude is x and latitude is y, so 'left'
    is the left of the direction of travel on a north-up map.
    """
    best = None
    for (lat1, lon1), (lat2, lon2) in zip(points, points[1:]):
        dx, dy = lon2 - lon1, lat2 - lat1
        length = dx * dx + dy * dy
        t = 0.0 if not length else max(0.0, min(1.0, ((lon - lon1) * dx + (lat - lat1) * dy) / length))
        px, py = lon1 + t * dx, lat1 + t * dy
        distance = (lon - px) ** 2 + (lat - py) ** 2
        cross = dx * (lat - lat1) - dy * (lon - lon1)
        if best is None or distance < best[0]:
            best = (distance, cross)
    return 'left' if best[1] > 0 else 'right'


def check_forces(forces):
    problems = []
    for nation, sections in forces['nations'].items():
        if set(sections) != set(SECTIONS):
            problems.append(f'{nation}: needs exactly {", ".join(SECTIONS)}')
        for section, entries in sections.items():
            if not entries:
                problems.append(f'{nation} {section}: empty')
            for entry in entries:
                if entry['basis'] not in BASES:
                    problems.append(f"{nation} {entry['unit']}: basis {entry['basis']!r}")
                if entry['basis'] == 'in service' and 'page' not in entry:
                    problems.append(f"{nation} {entry['unit']}: an 'in service' entry needs its page and find")
    return problems


# --------------------------------------------------------------------------
# Dynamic Campaign Mod: the campaign.json keys of a front and of ground forces.

def spoken(nation):
    return nation.replace('_', ' ')


def dcm_land_keys(theatres, plan):
    """landGridOrigin, landNations, landWar and divisionTemplates of one campaign."""
    defaults = theatres['defaults']
    names = plan['theatres']
    if len(names) != 1:
        # One grid origin and one pair of regional corps per campaign is all
        # the published campaigns use; a second front needs the land grid
        # files rebuilt, which this compiler cannot do.
        raise ValueError('one front per campaign: more need new land grid files')
    key = names[0]
    theatre = theatres['theatres'][key]
    sides = {side: dict(entry) for side, entry in theatre['sides'].items()}
    for side, port in plan.get('ports', {}).get(key, {}).items():
        sides[side]['port'] = port
    order = ('blue', 'red')
    cities = [{'name': sides[s]['city'][0], 'lat': sides[s]['city'][1], 'lon': sides[s]['city'][2], 'weight': 3}
              for s in order]
    numbers = collections.Counter()
    divisions = []
    for side, kind, lat, lon in theatre['divisions']:
        numbers[side] += 1
        nation = sides[side]['nation']
        divisions.append({'name': f'{spoken(nation)} {numbers[side]} {kind.capitalize()}',
                          'corps': f'land_{side}', 'side': side, 'nation': nation, 'type': kind,
                          'strength': defaults['strength'], 'at': [lat, lon]})
    reserve = defaults['reserve']
    region = {
        'id': 'front01', 'name': theatre['name'], 'startFront': True, 'tempo': defaults['tempo'],
        'attacker': theatre['attacker'],
        'reinforcements': [{'name': f"{sides[s]['nation']} Reserve", 'side': s, 'nation': sides[s]['nation'],
                            'types': list(reserve['types']), 'wave': True, 'count': reserve['count'],
                            'days': reserve['days']} for s in order],
        'area': theatre['area'], 'startLine': theatre['startLine'], 'pockets': [], 'cities': cities,
        'ports': {s: [sides[s]['port']] for s in order}, 'divisions': divisions}
    war = {
        'pocketKm': defaults['pocketKm'], 'garrison': defaults['garrison'],
        'landSupply': {s: defaults['landSupply'] for s in order},
        'countries': {sides[s]['country']: {'nation': sides[s]['nation'], 'landSupply': defaults['landSupply'],
                                            'supplyFrom': [sides[s]['city'][1:]]} for s in order},
        'mainland': [sides[s]['city'][1:] for s in order],
        'corps': [{'id': f'land_{s}', 'name': f"{spoken(sides[s]['nation'])} Regional Corps", 'side': s,
                   'nation': sides[s]['nation'], 'echelon': 'corps', 'parent': theatre['name']} for s in order],
        'divisions': [], 'ends': [], 'pools': [], 'startCells': {}, 'startAreas': [], 'regions': [region]}
    templates = [{'nation': sides[s]['nation'], 'type': kind, **values}
                 for s in order for kind, values in defaults['templates'].items()]
    return {'landGridOrigin': theatre['gridOrigin'],
            'landNations': {sides[s]['country']: s for s in order},
            'landWar': war, 'divisionTemplates': templates}


def dcm_ground(ground, forces):
    """A campaign's ground section with forces.json applied; counts untouched."""
    out = json.loads(json.dumps(ground))
    for nation, sections in forces['nations'].items():
        for section in SECTIONS:
            if nation in out[section]:
                out[section][nation] = [entry['unit'] for entry in sections[section]]
    return out


def apply(campaign, forces=None):
    """Give a GCO campaign definition its nations' own ground forces, in place.

    Works on the campaign as it stands, whatever other edits it has had: only
    ground.garrisons, ground.airDefence and ground.troops of the nations the
    campaign already lists are written. Returns the nations changed. Raises if
    the campaign has no ground section to write to, or if a front would lose
    its land grid: the keys Dynamic Campaign Mod hashes for the grid (bounds,
    landGridOrigin, straits, landNations, bases, cities) are not touched.
    """
    forces = forces or read('forces.json')
    ground = campaign.get('ground')
    if not ground or any(section not in ground for section in SECTIONS):
        raise ValueError('the campaign has no ground.garrisons, ground.airDefence and ground.troops')
    after = dcm_ground(ground, forces)
    changed = sorted({nation for section in SECTIONS for nation in ground[section]
                      if ground[section][nation] != after[section][nation]})
    campaign['ground'] = after
    return changed


def release_123():
    spec = importlib.util.spec_from_file_location('mno_123_campaigns', RELEASE / '1.2.3' / 'campaigns.py')
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def campaign_bytes(name, forces):
    """The next campaign.json: MNO 1.2.3's, with each nation's own ground forces."""
    data = json.loads(release_123().build(name))
    data['ground'] = dcm_ground(data['ground'], forces)
    return json.dumps(data, indent=2).encode()


def check_fronts(theatres):
    problems = []
    for key, theatre in theatres['theatres'].items():
        problems += check_theatre(key, theatre)
    for name, plan in theatres['campaigns'].items():
        published = json.loads((PUBLISHED / name).read_bytes())
        made = dcm_land_keys(theatres, plan)
        for key in LAND_KEYS:
            if made[key] != published[key]:
                problems.append(f'{name}: {key} differs from the published campaign')
        bases = {base['id'] for base in published['bases']}
        for ports in made['landWar']['regions'][0]['ports'].values():
            problems += [f'{name}: front port {port} is not a base of the campaign' for port in ports if port not in bases]
    return problems


# --------------------------------------------------------------------------
# Sea Power: unit files, the standard mod list, missions.

def seapower():
    """The mission tools' reader of unit files through the load order."""
    sys.path.insert(0, str(ROOT / 'integration' / 'mission-seeds'))
    import build_land_defence
    return build_land_defence


def standard_mods():
    """Workshop ids of the published standard profile."""
    text = (PUBLISHED / 'LOAD-ORDER.txt').read_text(encoding='utf-8')
    return set(re.findall(r'^\s*\d+\.\s+(\d{9,10})\s', text, re.M))


def provider_id(info):
    parts = info['file'].parts
    if 'mods-source' not in parts:
        return 'MNO'
    token = parts[parts.index('mods-source') + 1]
    return 'game' if token == '_vanilla' else token


def check_units(forces):
    """Every unit resolves in the standard list, and launchers have their radar."""
    game = seapower()
    mods = standard_mods()
    problems = []
    for nation, sections in forces['nations'].items():
        for section in SECTIONS:
            units = [entry['unit'] for entry in sections[section]]
            infos = {}
            for unit in units:
                info = game.unit_info(unit)
                if info is None:
                    problems.append(f'{nation} {section}: no unit file for {unit}')
                    continue
                source = provider_id(info)
                if source not in ('game', 'MNO') and source not in mods:
                    problems.append(f'{nation} {section}: {unit} comes from {info["provider"]}, '
                                    'which is not in the standard mod list')
                infos[unit] = info
            if section != 'airDefence':
                continue
            radars = set().union(*(info['radars'] for info in infos.values())) if infos else set()
            for unit, info in infos.items():
                if info['guidance'] and not (info['guidance'] & radars):
                    problems.append(f'{nation}: {unit} needs {"/".join(sorted(info["guidance"]))} '
                                    f'and its list provides {"/".join(sorted(radars)) or "no radar"}')
    return problems


def land_kind(info):
    """What a land unit is, in the census's five words."""
    if info is None:
        return 'unknown'
    if info['subtype'] in ('Airbase', 'Port', 'Installation', 'OilRig', 'Bridge') or info['subtype'].startswith('Air'):
        return 'site'
    roles = set(info['roles'])
    if info['bmd'] or info['max_aaw_nm'] is not None or roles & {'AAW', 'SAM', 'AAA'}:
        return 'air defence'
    if any(kind == 'Missile' for kind, _ in info['weapons']):
        return 'missile'
    if info['radars']:
        return 'radar'
    if any(kind == 'Gun' for kind, _ in info['weapons']):
        return 'ground'
    return 'other'


MISSION_UNIT = re.compile(r'^\[(Taskforce\d+)LandUnit\d+\]\s*$((?:\n(?!\[).*)*)', re.M)


def mission_files():
    seen = {}
    for folder in ('campaigns', 'missions'):
        for path in sorted((PACK / folder).rglob('*.ini')):
            if path.parent.name.endswith('_briefing') or path.name.startswith('_'):
                continue
            if folder == 'campaigns' and path.parent.name != 'missions':
                continue
            seen.setdefault(path.name, path)
    return [seen[name] for name in sorted(seen)]


def census():
    game = seapower()
    missions = []
    for path in mission_files():
        text = path.read_text(encoding='utf-8', errors='replace')
        sides = collections.defaultdict(collections.Counter)
        for side, body in MISSION_UNIT.findall(text):
            kind = re.search(r'^Type\s*=\s*(\S+)', body, re.M)
            sides[side][land_kind(game.unit_info(kind.group(1)) if kind else None)] += 1
        missions.append({'mission': path.stem, 'set': path.parent.parent.name if path.parent.name == 'missions' else path.parent.name,
                         'player': dict(sides.get('Taskforce1', {})), 'enemy': dict(sides.get('Taskforce2', {}))})
    campaigns = []
    for name in read('theatres.json')['campaigns']:
        data = json.loads((PUBLISHED / name).read_bytes())
        region = data['landWar']['regions']
        campaigns.append({'campaign': name.split('/')[1], 'fronts': [r['name'] for r in region],
                          'divisions': sum(len(r['divisions']) for r in region),
                          'nations': sum(len(side['nations']) for side in data['sides'])})
    return {'missions': missions, 'campaigns': campaigns}


def census_text(result):
    missions = result['missions']
    fighting = [m for m in missions if set(m['enemy']) - {'site'}]
    lines = [f'{len(missions)} missions; {sum(1 for m in missions if m["enemy"])} have any enemy land unit, '
             f'{len(fighting)} have enemy land units that fight.', '']
    for mission in missions:
        def side(counts):
            return ', '.join(f'{n} {kind}' for kind, n in sorted(counts.items())) or 'none'
        lines.append(f"{mission['mission']}: player {side(mission['player'])}; enemy {side(mission['enemy'])}")
    lines.append('')
    for campaign in result['campaigns']:
        lines.append(f"{campaign['campaign']}: fronts {', '.join(campaign['fronts'])}; "
                     f"{campaign['divisions']} divisions; {campaign['nations']} nations")
    return '\n'.join(lines)


# --------------------------------------------------------------------------
# Sources.

def article(page, pause=3.0, tries=4):
    """The wikitext of an article, through one redirect. Wikipedia answers 429
    to quick callers, so every request waits first."""
    for _ in range(2):
        url = 'https://en.wikipedia.org/w/index.php?action=raw&title=' + urllib.parse.quote(page.replace(' ', '_'))
        request = urllib.request.Request(url, headers={'User-Agent': 'land-forces-source-check/1'})
        for attempt in range(tries):
            time.sleep(pause * (1 + 4 * attempt))
            try:
                with urllib.request.urlopen(request, timeout=60) as reply:
                    text = reply.read().decode('utf-8', 'replace')
                break
            except urllib.error.HTTPError as error:
                if error.code != 429 or attempt == tries - 1:
                    raise
        moved = re.match(r'\s*#REDIRECT\s*\[\[([^\]#|]+)', text, re.I)
        if not moved:
            return text
        page = moved.group(1).strip()
    return text


def check_sources(forces, fetch=article):
    """(found, missing): entries whose page says what the entry claims."""
    pages, found, missing = {}, [], []
    for nation, sections in forces['nations'].items():
        for section in SECTIONS:
            for entry in sections[section]:
                if 'page' not in entry:
                    continue
                if entry['page'] not in pages:
                    try:
                        pages[entry['page']] = fetch(entry['page'])
                    except OSError as error:
                        pages[entry['page']] = None
                        print(f"{entry['page']}: {error}", file=sys.stderr)
                text = pages[entry['page']]
                ok = text is not None and entry['find'].lower() in text.lower()
                (found if ok else missing).append((nation, section, entry))
    return found, missing


# --------------------------------------------------------------------------

def recipe():
    return read('campaigns.json')


def check_all():
    theatres, forces = read('theatres.json'), read('forces.json')
    problems = check_fronts(theatres) + check_forces(forces) + check_units(forces)
    for name, expected in recipe()['campaigns'].items():
        digest = hashlib.sha256(campaign_bytes(name, forces)).hexdigest()
        if digest != expected:
            problems.append(f'{name}: SHA-256 {digest}, campaigns.json records {expected}')
    return problems


def main():
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    commands = parser.add_subparsers(dest='command', required=True)
    commands.add_parser('check')
    out = commands.add_parser('campaigns')
    out.add_argument('--out', type=Path, required=True, help='a new folder outside the checkout')
    out.add_argument('--record', action='store_true', help='also record the new SHA-256 in campaigns.json')
    one = commands.add_parser('apply', help='apply forces.json to one campaign.json, whatever its other edits')
    one.add_argument('campaign', type=Path)
    one.add_argument('--out', type=Path, required=True)
    count = commands.add_parser('census')
    count.add_argument('--json', action='store_true')
    source = commands.add_parser('sources')
    source.add_argument('--write', action='store_true', help="record today's date on each entry found")
    args = parser.parse_args()
    if args.command == 'check':
        problems = check_all()
        print('\n'.join(problems) or 'Land warfare data is consistent.')
        return 1 if problems else 0
    if args.command == 'campaigns':
        forces = read('forces.json')
        if args.out.exists() or args.out.resolve().is_relative_to(ROOT):
            raise SystemExit(f'{args.out}: choose a new folder outside the checkout')
        hashes = {}
        for name in recipe()['campaigns']:
            data = campaign_bytes(name, forces)
            target = args.out / name
            target.parent.mkdir(parents=True)
            target.write_bytes(data)
            hashes[name] = hashlib.sha256(data).hexdigest()
            print(hashes[name], name)
        if args.record:
            rules = recipe()
            rules['campaigns'] = hashes
            (HERE / 'campaigns.json').write_text(json.dumps(rules, indent=1) + '\n', encoding='utf-8')
        return 0
    if args.command == 'apply':
        if args.out.exists():
            raise SystemExit(f'{args.out}: already there')
        data = json.loads(args.campaign.read_bytes())
        changed = apply(data)
        args.out.write_bytes(json.dumps(data, indent=2).encode())
        print(f'{len(changed)} nations changed: {", ".join(changed)}')
        return 0
    if args.command == 'census':
        result = census()
        print(json.dumps(result, indent=1) if args.json else census_text(result))
        return 0
    forces = read('forces.json')
    found, missing = check_sources(forces)
    for nation, section, entry in missing:
        print(f"NOT FOUND {nation} {section} {entry['unit']}: '{entry['find']}' in {entry['page']}")
    print(f'{len(found)} entries found in their article, {len(missing)} not found.')
    if args.write:
        today = datetime.date.today().isoformat()
        for _, _, entry in found:
            entry['checked'] = today
        for _, _, entry in missing:
            entry.pop('checked', None)
        (HERE / 'forces.json').write_text(json.dumps(forces, indent=1, ensure_ascii=False) + '\n', encoding='utf-8')
    return 1 if missing else 0


if __name__ == '__main__':
    sys.exit(main())
