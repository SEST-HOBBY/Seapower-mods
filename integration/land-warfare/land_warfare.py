#!/usr/bin/env python3
"""Land warfare for MNO: the land war of GCO, each nation's ground forces, and a census.

    python3 integration/land-warfare/land_warfare.py check
    python3 integration/land-warfare/land_warfare.py apply CAMPAIGN.json --out NEW.json
    python3 integration/land-warfare/land_warfare.py countries --out countries.json
    python3 integration/land-warfare/land_warfare.py census [--json]
    python3 integration/land-warfare/land_warfare.py sources [--write]

check       every test this folder can make without the game: the land war in
            theatres.json is consistent and is what the committed GCO campaign
            carries, every unit in forces.json is one the standard mod list
            provides, and every air-defence launcher has its radar beside it.
apply       write the land war and the ground forces into a campaign.json as it
            stands. world-sandbox/build_regions.py does this for GCO.
countries   write the country list the land grid is baked with (today's borders,
            big countries cut to what a front can reach).
census      count the land units in every mission of the pack, by side and by
            what they are, and the land data of the GCO campaign.
sources     look every named formation of theatres.json and every 'in service'
            and 'closest type' entry of forces.json up in the Wikipedia article
            it names. Needs the network; nothing else here does.

theatres.json and forces.json name no game or mod structure beyond unit and
base ids. Everything that knows Dynamic Campaign Mod's campaign format is in the
"Dynamic Campaign Mod" part of this file; everything that knows Sea Power's
mission and unit files is in the "Sea Power" part.
"""
import argparse
import collections
import datetime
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
CAMPAIGN = ROOT / 'integration/world-sandbox/SEST_World_Campaign/dynamic_campaigns/sest-world-regions-2028/campaign.json'
PUBLISHED = RELEASE / '1.2.2' / 'update'
SECTIONS = ('garrisons', 'airDefence', 'troops')
BASES = ('in service', 'closest type', 'stand-in')
LAND_KEYS = ('landGridOrigin', 'landNations', 'landWar', 'divisionTemplates')


def read(name):
    return json.loads((HERE / name).read_bytes())


# --------------------------------------------------------------------------
# Portable part: no game, no mod.

def owner(data, nation):
    """The side an army fights on in GCO's own line-up."""
    return data['armies']['nations'][nation]['side']


def lands(data):
    return {name: land for name, land in data['lands'].items() if name != '_comment'}


def fronts(data):
    return {key: front for key, front in data['fronts'].items() if key != '_comment'}


def harbours(data):
    return {key: harbour for key, harbour in data['harbours'].items() if key[0] != '_'}


def inside(polygon, lat, lon):
    """Even-odd rule on [lat, lon] points; an edge walked both ways counts as nothing."""
    odd = False
    for (lat1, lon1), (lat2, lon2) in zip(polygon, polygon[1:] + polygon[:1]):
        if (lat1 > lat) != (lat2 > lat) and lon < (lon2 - lon1) * (lat - lat1) / (lat2 - lat1) + lon1:
            odd = not odd
    return odd


def front_at(data, lat, lon):
    return next((key for key, front in fronts(data).items() if inside(front['area'], lat, lon)), None)


def check_land(data):
    """Why the land war cannot be compiled or makes no sense, as plain sentences."""
    problems = []
    armies = data['armies']['nations']
    for name, land in lands(data).items():
        if land['nation'] not in armies:
            problems.append(f'{name}: no army {land["nation"]}')
        if land['side'] not in ('blue', 'red') or not 0 <= land['supply'] <= 1:
            problems.append(f'{name}: needs a side and a supply of 0 to 1')
        for lat, lon in land['supplyFrom']:
            if 'extent' in land and not inside(land['extent'], lat, lon):
                problems.append(f'{name}: supply comes from {lat}, {lon}, outside its extent')
    names = collections.Counter(f['name'] for f in data['formations'])
    problems += [f'{name}: named {n} times' for name, n in names.items() if n > 1]
    cities = collections.Counter(c[0] for front in fronts(data).values() for c in front['cities'])
    problems += [f'city {name}: named {n} times' for name, n in cities.items() if n > 1]
    for corps, entry in data['corps'].items():
        if not any(f['corps'] == corps for f in data['formations']):
            problems.append(f'corps {corps}: has no formation')
    for formation in data['formations']:
        name = formation['name']
        corps = data['corps'].get(formation['corps'])
        if corps is None:
            problems.append(f'{name}: no corps {formation["corps"]}')
        elif owner(data, corps['nation']) != owner(data, formation['nation']):
            problems.append(f'{name}: its corps is the enemy\'s')
        if 'host' in formation and formation['host'] not in lands(data):
            problems.append(f'{name}: no such land {formation["host"]}')
        home = next((land for land in lands(data).values() if land['nation'] == formation['nation']), None)
        if 'host' not in formation and home and 'extent' in home and not inside(home['extent'], *formation['at']):
            problems.append(f'{name}: its garrison is outside the land grid of its country')
        if formation['type'] not in data['armies']['types'] or formation['nation'] not in armies:
            problems.append(f'{name}: no such type or army')
        if (formation['basis'] == 'named') != ('page' in formation):
            problems.append(f'{name}: a named formation needs its page and find, a stand-in has none')
    for key, front in fronts(data).items():
        problems += [f'{key}: no such land {land}' for land in front['lands'] if land not in lands(data)]
        if front['attacker'] not in armies:
            problems.append(f'{key}: no army {front["attacker"]}')
        for city, lat, lon, tier in front['cities']:
            if front_at(data, lat, lon) != key:
                problems.append(f'{key}: {city} is outside its area')
    for port, harbour in harbours(data).items():
        front = front_at(data, *harbour['at'])
        if front is None or port not in fronts(data)[front]['ports'][owner(data, harbour['nation'])]:
            problems.append(f'{port}: is not a port of the front it lies on ({front})')
    return problems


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


def dcm_land_keys(data):
    """landGridOrigin, landNations, landWar and divisionTemplates of the campaign."""
    sides = ('blue', 'red')
    corps = [{'id': key, 'name': c['name'], 'side': owner(data, c['nation']), 'nation': c['nation'],
              'echelon': c.get('echelon', 'corps'), 'parent': c['parent']} for key, c in data['corps'].items()]

    def division(f):
        row = {'name': f['name'], 'corps': f['corps'], 'side': owner(data, f['nation']), 'nation': f['nation'],
               'type': f['type'], 'strength': f.get('strength', 100), 'at': f['at']}
        if f.get('brigade'):
            row['brigade'] = True
        if 'host' in f:                         # read by MNO's Runtime
            row['host'] = f['host']
        return row

    regions, placed = [], collections.defaultdict(list)
    for f in data['formations']:
        placed[front_at(data, *f['at'])].append(division(f))
    for key, front in fronts(data).items():
        region = {
            'id': key, 'name': front['name'], 'startFront': front['fromStart'], 'tempo': front['tempo'],
            'attacker': owner(data, front['attacker']), 'attackerNation': front['attacker'], 'lands': front['lands'],
            'reinforcements': [{'name': name, 'side': owner(data, nation), 'nation': nation, 'types': types,
                                'wave': True, 'count': count, 'days': days}
                               for name, nation, types, count, days in front['reserves']],
            'area': front['area'], 'pockets': [],
            'cities': [{'name': n, 'lat': lat, 'lon': lon, 'tier': tier} for n, lat, lon, tier in front['cities']],
            'ports': {s: front['ports'][s] for s in sides}, 'divisions': placed[key]}
        regions.append(region)
    countries = {}
    for name, land in lands(data).items():
        countries[name] = {'nation': land['nation'], 'landSupply': land['supply'], 'supplyFrom': land['supplyFrom'], 'tempo': land['tempo'],
                           'islandSupply': land['supply'], 'territorials': len(land['homeGuard']),
                           'territorialNames': land['homeGuard']}
        if 'follows' in land:                   # read by MNO's Runtime, not by the campaign mod
            countries[name]['follows'] = land['follows']
    grid = data['grid']
    war = {'pocketKm': grid['pocketKm'], 'garrison': grid['garrison'], 'landSupply': {s: 1 for s in sides},
           'countries': countries, 'mainland': grid['mainland'], 'corps': corps, 'divisions': placed[None],
           'ends': [], 'pools': [], 'startCells': {}, 'startAreas': [], 'regions': regions}
    templates = [{'nation': nation, 'type': kind, 'attack': round(t['attack'] * army['quality'], 1),
                  'defence': round(t['defence'] * army['quality'], 1), 'armour': t['armour'],
                  'organisation': army['cohesion']}
                 for nation, army in data['armies']['nations'].items() for kind, t in data['armies']['types'].items()]
    return {'landGridOrigin': grid['origin'], 'landNations': {name: land['side'] for name, land in lands(data).items()},
            'landWar': war, 'divisionTemplates': templates}


def dcm_countries(data):
    """The country list the land grid is baked with: today's borders, each
    country cut to its extent. A country the list leaves out is one of its own
    in the baker and gets no land, since only landNations are given cells."""
    rows = []
    for name, land in lands(data).items():
        row = {'name': name, 'codes': land['codes']}
        if 'extent' in land:
            rows.append({**row, 'inside': land['extent']})
            rows.append({'name': f'{name} (beyond the fronts)', 'codes': land['codes']})
        else:
            rows.append(row)
    return {'countries': rows}


def dcm_harbours(data):
    """The harbours as bases of the campaign: small ones, fed by convoy."""
    return [{'id': port, 'name': h['name'], 'side': owner(data, h['nation']), 'nation': h['nation'], 'kind': 'NavalBase',
             'lat': h['at'][0], 'lon': h['at'][1], 'income': 1, 'homeland': True, 'supplyFrom': h['from']}
            for port, h in harbours(data).items()]


def check_campaign(campaign, data):
    """What the campaign lacks that the land war names."""
    bases = {base['id']: base for base in campaign['bases']}
    problems = []
    for key, front in fronts(data).items():
        for side, ports in front['ports'].items():
            for port in ports:
                if port not in bases or bases[port]['kind'] == 'AirBase':
                    problems.append(f'{key}: {port} is no port or naval base of the campaign')
                elif bases[port]['side'] != side:
                    problems.append(f'{key}: {port} is not {side}')
    for port, harbour in harbours(data).items():
        depot = bases.get(harbour['from'], {})
        if not depot.get('depot') or depot['side'] != owner(data, harbour['nation']):
            problems.append(f'{port}: {harbour["from"]} is no depot of its side')
    nations = {nation: side['id'] for side in campaign['sides'] for nation in side['nations']}
    for name, land in lands(data).items():
        leader = land.get('follows', land['nation'])
        if nations.get(leader) != land['side']:
            problems.append(f'{name}: {leader} is not a {land["side"]} nation of the campaign')
    return problems


def dcm_ground(ground, forces):
    """A campaign's ground section with forces.json applied; counts untouched."""
    out = json.loads(json.dumps(ground))
    for nation, sections in forces['nations'].items():
        for section in SECTIONS:
            if nation in out[section]:
                out[section][nation] = [entry['unit'] for entry in sections[section]]
    return out


def apply(campaign, forces=None):
    """Give a GCO campaign definition its real ground forces, in place.

    Works on the campaign as it stands, whatever other edits it has had. Only
    ground.garrisons, ground.airDefence and ground.troops of the nations the
    campaign lists are written. Returns the nations that changed.
    docs/releases/1.2.3/rebuild.py uses this for the bytes of that release.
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


def apply_land(campaign, data=None):
    """Give a GCO campaign definition the land war of theatres.json, in place.

    Written are the four LAND_KEYS and the harbours, as bases. The land grid is
    baked from the result (world-sandbox/land-bake): bake again when land_map.py
    says so.
    """
    data = data or read('theatres.json')
    ports = {port['id']: port for port in dcm_harbours(data)}
    campaign['bases'] = [ports.pop(b['id'], b) for b in campaign['bases']] + list(ports.values())
    problems = check_land(data) + check_campaign(campaign, data)
    if problems:
        raise ValueError('; '.join(problems))
    campaign.update(dcm_land_keys(data))
    return campaign


# --------------------------------------------------------------------------
# Sea Power: unit files, the standard mod list, missions.

def seapower():
    """The mission tools' reader of unit files through the load order."""
    sys.path.insert(0, str(ROOT / 'integration' / 'mission-seeds'))
    import build_land_defence
    return build_land_defence


def standard_mods():
    """Workshop ids of the load order this checkout builds for."""
    lines = (ROOT / 'data' / 'load-order.tokens.txt').read_text(encoding='utf-8').splitlines()
    return {line.strip() for line in lines if re.fullmatch(r'\d{9,10}', line.strip())}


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
    data = json.loads(CAMPAIGN.read_text(encoding='utf-8-sig'))
    war = data['landWar']
    campaigns.append({'campaign': CAMPAIGN.parent.name, 'fronts': [r['name'] for r in war['regions']],
                      'divisions': len(war['divisions']) + sum(len(r['divisions']) for r in war['regions']),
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

def check_all():
    data, forces = read('theatres.json'), read('forces.json')
    campaign = json.loads(CAMPAIGN.read_text(encoding='utf-8-sig'))
    problems = check_land(data) + check_campaign(campaign, data) + check_forces(forces) + check_units(forces)
    made = json.loads(json.dumps(dcm_land_keys(data)))
    problems += [f'{CAMPAIGN.parent.name}: {key} is not what theatres.json gives; build the campaign again'
                 for key in LAND_KEYS if campaign.get(key) != made[key]]
    problems += [f'{CAMPAIGN.parent.name}: {port["id"]} is not the harbour theatres.json gives; build the campaign again'
                 for port in dcm_harbours(data) if port not in campaign['bases']]
    return problems


def main():
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    commands = parser.add_subparsers(dest='command', required=True)
    commands.add_parser('check')
    one = commands.add_parser('apply', help='write the land war and ground forces into one campaign.json')
    one.add_argument('campaign', type=Path)
    one.add_argument('--out', type=Path, required=True)
    listed = commands.add_parser('countries')
    listed.add_argument('--out', type=Path, required=True)
    count = commands.add_parser('census')
    count.add_argument('--json', action='store_true')
    source = commands.add_parser('sources')
    source.add_argument('--write', action='store_true', help="record today's date on each entry found")
    args = parser.parse_args()
    if args.command == 'check':
        problems = check_all()
        print('\n'.join(problems) or 'Land warfare data is consistent.')
        return 1 if problems else 0
    if args.command == 'countries':
        args.out.write_text(json.dumps(dcm_countries(read('theatres.json')), indent=1) + '\n', encoding='utf-8')
        return 0
    if args.command == 'apply':
        if args.out.exists():
            raise SystemExit(f'{args.out}: already there')
        data = json.loads(args.campaign.read_bytes())
        changed = apply(data)
        apply_land(data)
        args.out.write_bytes(json.dumps(data, indent=2).encode())
        print(f'{len(changed)} nations changed: {", ".join(changed)}')
        return 0
    if args.command == 'census':
        result = census()
        print(json.dumps(result, indent=1) if args.json else census_text(result))
        return 0
    forces = read('forces.json')
    found, missing = check_sources(forces)
    theatres = read('theatres.json')
    named = {'nations': {'formations': {**dict.fromkeys(SECTIONS, []), 'troops': [f for f in theatres['formations'] if 'page' in f]}}}
    seen, lost = check_sources(named)
    for _, _, entry in lost:
        print(f"NOT FOUND {entry['name']}: '{entry['find']}' in {entry['page']}")
    for nation, section, entry in missing:
        print(f"NOT FOUND {nation} {section} {entry['unit']}: '{entry['find']}' in {entry['page']}")
    print(f'{len(found) + len(seen)} entries found in their article, {len(missing) + len(lost)} not found.')
    if args.write:
        today = datetime.date.today().isoformat()
        for _, _, entry in found:
            entry['checked'] = today
        for _, _, entry in missing:
            entry.pop('checked', None)
        (HERE / 'forces.json').write_text(json.dumps(forces, indent=1, ensure_ascii=False) + '\n', encoding='utf-8')
    return 1 if missing or lost else 0


if __name__ == '__main__':
    sys.exit(main())
