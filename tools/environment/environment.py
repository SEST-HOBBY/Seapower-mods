#!/usr/bin/env python3
"""Offline IBTrACS v04r01 to sest-weather/1, plus NSIDC input preflight.
No downloads, game files, generated tables, or runtime changes. Python 3.9+.
"""
import argparse
import csv
import hashlib
import importlib.util
import io
import json
import math
import re
import struct
import sys
import tempfile
import zipfile
from collections import defaultdict
from datetime import date, datetime, timedelta, timezone
from pathlib import Path

UTC = timezone.utc
TIME = '%Y-%m-%dT%H:%M:%SZ'
FIELDS = {'SID', 'NAME', 'BASIN', 'ISO_TIME', 'TRACK_TYPE', 'USA_AGENCY',
          'USA_LAT', 'USA_LON', 'USA_STATUS', 'USA_WIND', 'USA_RMW',
          'USA_R34_NE', 'USA_R34_SE', 'USA_R34_SW', 'USA_R34_NW'}
QUADS = ['USA_R34_' + x for x in ('NE', 'SE', 'SW', 'NW')]
TROPICAL = {'TD', 'TS', 'TC', 'HU', 'HR', 'TY', 'ST'}
KINDS = {'NA': 'Hurricane', 'EP': 'Hurricane', 'WP': 'Typhoon',
         'NI': 'Cyclone', 'SI': 'Cyclone', 'SP': 'Cyclone', 'SA': 'Cyclone'}
MAX_MONTH_BYTES = 64 * 1024 * 1024

class InputError(ValueError):
    pass


def require(condition, message):
    if not condition:
        raise InputError(message)


def sha(data):
    return hashlib.sha256(data).hexdigest()


def file_hash(path):
    with Path(path).open('rb') as f:
        h = hashlib.sha256()
        for chunk in iter(lambda: f.read(1024 * 1024), b''):
            h.update(chunk)
    return h.hexdigest()


def json_bytes(value):
    return (json.dumps(value, ensure_ascii=True, indent=2, sort_keys=True, allow_nan=False) + '\n').encode('ascii')


def unique_pairs(pairs):
    out = {}
    for key, value in pairs:
        require(key not in out, 'duplicate JSON key: ' + key)
        out[key] = value
    return out


def read_json(path):
    return json.loads(Path(path).read_text(encoding='utf-8-sig'), object_pairs_hook=unique_pairs)


def timestamp(value, source=False):
    formats = ['%Y-%m-%d %H:%M:%S'] if source else [TIME, '%Y-%m-%dT%H:%MZ']
    for fmt in formats:
        try:
            t = datetime.strptime(value, fmt).replace(tzinfo=UTC)
            require(1901 <= t.year <= 2099, 'timestamp outside 1901-2099: ' + value)
            return t
        except ValueError:
            continue
    raise InputError('invalid UTC timestamp: ' + repr(value))


def validate_source(record, actual_hash, dataset, release=False):
    require(isinstance(record, dict), 'source record must be an object')
    for key in ('dataset', 'version', 'source_url', 'accessed', 'citation', 'sha256'):
        require(isinstance(record.get(key), str) and record[key].strip(), 'source record missing ' + key)
    require(record['dataset'] == dataset, 'incorrect dataset ID')
    require(record['version'] == {'IBTrACS': 'v04r01', 'NSIDC-G02135': '4.0'}[dataset], 'incorrect dataset version')
    require(record['sha256'] == actual_hash, 'source SHA-256 mismatch')
    require(record['source_url'].startswith('https://'), 'source URL must use HTTPS')
    date.fromisoformat(record['accessed'])
    rights = record.get('rights')
    require(isinstance(rights, dict), 'source rights record missing')
    for key in ('status', 'terms_url', 'notice'):
        require(isinstance(rights.get(key), str) and rights[key].strip(), 'rights record missing ' + key)
    require(rights['status'] in ('pending', 'private-only', 'redistribution-approved'), 'invalid rights status')
    require(rights['terms_url'].startswith('https://'), 'rights terms URL must use HTTPS')
    if rights['status'] == 'redistribution-approved':
        for key in ('reviewed_by', 'reviewed_on', 'scope'):
            require(isinstance(rights.get(key), str) and rights[key].strip(), 'approved rights missing ' + key)
        date.fromisoformat(rights['reviewed_on'])
    if release:
        require(rights['status'] == 'redistribution-approved', 'release blocked: source redistribution not approved')
    return record


def number(row, key, optional=False):
    val = row[key].strip()
    if val in ('', '-9999', '-9999.0'):
        if optional:
            return None
        raise InputError('missing ' + key)
    try:
        n = float(val)
    except ValueError:
        raise InputError('invalid ' + key + ': ' + val) from None
    require(math.isfinite(n), 'non-finite ' + key)
    return n


def bounded(n, low, high, label):
    require(low <= n <= high, f'{label} outside {low}..{high}: {n}')
    return n


def rows(path, sids=None, start=None, end=None):
    """Stream CSV; a units row with no SID is ignored, spurs/provisional excluded."""
    groups = defaultdict(list)
    excluded = defaultdict(int)
    with Path(path).open(encoding='utf-8-sig', newline='') as f:
        reader = csv.DictReader(f)
        require(reader.fieldnames and len(set(reader.fieldnames)) == len(reader.fieldnames), 'missing or duplicate CSV headers')
        require(FIELDS <= set(reader.fieldnames), 'missing CSV columns: ' + ', '.join(sorted(FIELDS - set(reader.fieldnames))))
        for r in reader:
            require(None not in r and all(r[k] is not None for k in FIELDS), 'malformed CSV row ' + str(reader.line_num))
            sid = r['SID'].strip().upper()
            if not sid or (sids is not None and sid not in sids):
                continue
            require(re.fullmatch(r'[A-Z0-9-]{1,32}', sid), 'invalid SID: ' + sid)
            if r['TRACK_TYPE'].strip().lower() != 'main':
                excluded[sid] += 1
                continue
            t = timestamp(r['ISO_TIME'].strip(), source=True)
            if (start and t < start) or (end and t > end):
                continue
            groups[sid].append((t, r))
    return groups, dict(excluded)


def convert_track(sid, group, radius_fallback=None):
    require(2 <= len(group) <= 64, f'{sid}: select a time window with 2..64 main-track rows (got {len(group)})')
    group = sorted(group, key=lambda x: x[0])
    require(group[-1][0] - group[0][0] <= timedelta(days=30), sid + ': track longer than 30 days')
    basin = group[0][1]['BASIN'].strip().upper()
    require(basin in KINDS, sid + ': unknown basin ' + basin)
    name = group[0][1]['NAME'].strip()
    if not name or name.upper() in ('NOT_NAMED', 'UNNAMED') or not all(' ' <= c <= '~' for c in name) or len(name) > 24:
        name = sid
    points, evidence = [], []
    previous = None
    for t, row in group:
        try:
            if previous is not None:
                require(t > previous, 'duplicate time in main track')
                require(t - previous <= timedelta(hours=6), 'main-track gap exceeds six hours; select another window')
            previous = t
            require(row['USA_STATUS'].strip().upper() in TROPICAL, 'not a tropical USA_STATUS; select a tropical interval')
            lat = bounded(number(row, 'USA_LAT'), -80, 85, 'latitude')
            lon = number(row, 'USA_LON')
            bounded(lon, -180, 360, 'longitude')
            lon = (lon + 180) % 360 - 180
            wind = bounded(number(row, 'USA_WIND'), 10, 185, 'wind')
            quadrants = [number(row, k, optional=True) for k in QUADS]
            require(all(v is None or v >= 0 for v in quadrants), 'negative 34-kt radius')
            if wind >= 34 and all(v is not None for v in quadrants) and max(quadrants) > 0:
                radius = bounded(max(quadrants), 30, 600, 'maximum 34-kt quadrant radius')
                radius_method = 'maximum-USA-R34-quadrant; circular approximation of reported gale extent'
            else:
                require(radius_fallback is not None, 'missing/undefined 34-kt radius; choose another interval or explicitly model a fallback')
                radius = bounded(radius_fallback, 30, 600, 'modelled radius fallback')
                radius_method = 'modelled-fixed-radius; not observed'
            rmw = number(row, 'USA_RMW', optional=True)
            point = {'utc': t.strftime(TIME), 'lat': lat, 'lon': lon, 'wind': wind, 'radius': radius}
            if rmw is not None and 5 <= rmw <= 80 and rmw < radius:
                point['rmw'] = rmw
            points.append(point)
            evidence.append({'source_utc': t.strftime(TIME), 'agency': row['USA_AGENCY'].strip(),
                             'basin': row['BASIN'].strip(), 'usa_status': row['USA_STATUS'].strip(),
                             'reported_quadrant_nm': quadrants, 'reported_rmw_nm': rmw,
                             'radius_method': radius_method})
        except InputError as e:
            raise InputError(f'{sid} {t.strftime(TIME)}: {e}') from None
    rmw_complete = all('rmw' in p for p in points)
    if not rmw_complete:
        for p in points:
            p.pop('rmw', None)
    return ({'id': sid.lower(), 'name': name, 'kind': KINDS[basin], 'waypoints': points},
            {'sid': sid, 'points': evidence, 'rmw_method': 'reported USA_RMW' if rmw_complete else 'runtime default for entire track; missing or incompatible RMW',
             'wind_method': 'USA_WIND, 1-minute mean knots; no mixing with WMO averaging periods',
             'coordinate_method': 'USA_LAT/USA_LON; normalised to [-180,180)',
             'classification_method': 'kind from first selected basin; tropical segment only'})


def validate_document(doc):
    """Independent defensive subset of the runtime contract; no extra fields."""
    require(set(doc) == {'format', 'note', 'storms'} and doc['format'] == 'sest-weather/1', 'bad sidecar format')
    require(1 <= len(doc['storms']) <= 16, 'runtime accepts 1..16 storms')
    ids = set()
    for s in doc['storms']:
        require(set(s) == {'id', 'name', 'kind', 'waypoints'}, 'unexpected storm fields')
        require(re.fullmatch(r'[a-z0-9-]{1,32}', s['id']) and s['id'] not in ids, 'bad or duplicate storm id')
        ids.add(s['id'])
        require(1 <= len(s['name']) <= 24 and all(' ' <= c <= '~' for c in s['name']), 'invalid name')
        require(s['kind'] in (*set(KINDS.values()), 'Storm'), 'invalid kind')
        pts = s['waypoints']
        require(2 <= len(pts) <= 64, 'bad waypoint count')
        times = []
        for p in pts:
            require(set(p) in ({'utc','lat','lon','wind','radius'}, {'utc','lat','lon','wind','radius','rmw'}), 'bad waypoint fields')
            times.append(timestamp(p['utc']))
            for k, lo, hi in (('lat', -80, 85), ('lon', -180, 360), ('wind', 10, 185), ('radius', 30, 600), ('rmw', 5, 80)):
                if k in p:
                    n = p[k]
                    require(type(n) in (int, float) and math.isfinite(n), 'invalid number ' + k)
                    bounded(n, lo, hi, k)
            require('rmw' not in p or p['rmw'] < p['radius'], 'RMW not smaller than radius')
        require(all(b > a for a,b in zip(times, times[1:])), 'times not increasing')
        require(times[-1] - times[0] <= timedelta(days=30), 'track exceeds 30 days')
        require(sum('rmw' in p for p in pts) in (0, len(pts)), 'partial RMW')


def make_weather(path, source, sids, start=None, end=None, replay_start=None, fallback=None, release=False):
    ids = [s.upper() for s in sids]
    require(1 <= len(ids) <= 16 and len(set(ids)) == len(ids), 'select 1..16 distinct SIDs')
    require(not (start and end and start > end), 'start is after end')
    if fallback is not None:
        bounded(fallback, 30, 600, 'modelled radius fallback')
    digest = file_hash(path)
    validate_source(source, digest, 'IBTrACS', release)
    groups, excluded = rows(path, set(ids), start, end)
    require(all(sid in groups for sid in ids), 'selected main track not found: ' + ', '.join(s for s in ids if s not in groups))
    pairs = [convert_track(sid, groups[sid], fallback) for sid in sorted(ids)]
    doc = {'format': 'sest-weather/1', 'note': 'IBTrACS historical best-track approximation; not operational weather.', 'storms': [p[0] for p in pairs]}
    delta = timedelta(0)
    state = 'historical-best-track'
    if replay_start is not None:
        first = min(timestamp(s['waypoints'][0]['utc']) for s in doc['storms'])
        delta = replay_start - first
        state = 'historical-replay'
        doc['note'] = 'Time-shifted historical IBTrACS replay; modelled scenario weather, not observation or forecast.'
        for s in doc['storms']:
            for p in s['waypoints']:
                t = timestamp(p['utc']) + delta
                require(1901 <= t.year <= 2099, 'replay date outside runtime years')
                p['utc'] = t.strftime(TIME)
    if fallback is not None:
        doc['note'] += ' Missing gale extents may use an explicitly modelled radius.'
    validate_document(doc)
    require(file_hash(path) == digest, 'source changed while being read')
    receipt = {'format': 'mno-environment-receipt/1', 'data_state': state, 'source': source,
               'source_sha256': digest, 'source_filename': Path(path).name,
               'converter_sha256': file_hash(__file__), 'excluded_non_main_rows_by_sid': excluded,
               'selection': {'sids': sorted(ids), 'start_utc': start.strftime(TIME) if start else None,
                             'end_utc': end.strftime(TIME) if end else None,
                             'replay_offset_seconds': int(delta.total_seconds()), 'fallback_radius_nm': fallback},
               'storms': [p[1] for p in pairs], 'limitations': ['Historical best tracks are analysed estimates, not direct observations.',
                   'R34 maximum quadrant approximates a circular gale extent, not a measured outer storm radius.',
                   'No rain, clouds, extratropical systems, live weather, or future forecast generated.',
                   'Local game wind and sea response are determined by DCM, not validated by this tool.'],
               'output_sha256': sha(json_bytes(doc))}
    return doc, receipt


def check_existing_validator(doc, path, campaign=None):
    spec = importlib.util.spec_from_file_location('mno_existing_weather_validator', path)
    require(spec is not None and spec.loader is not None, 'cannot load existing weather validator')
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    errors = module.check_bytes(json_bytes(doc))
    require(not errors, 'existing validator rejected sidecar: ' + '; '.join(errors))
    warnings = module.check_campaign(doc, read_json(campaign)) if campaign else []
    return {'sha256': file_hash(path), 'campaign_sha256': file_hash(campaign) if campaign else None,
            'warnings': warnings, 'status': 'passed'}


def safe_zip_read(z, info):
    require(info.file_size <= MAX_MONTH_BYTES, 'ice member exceeds 64 MiB: ' + info.filename)
    return z.read(info)


def ice_preflight(path, pole):
    """Match the existing builders' monthly .shp hash, without regenerating anything."""
    path = Path(path)
    pattern = re.compile(r'extent_' + pole + r'_(\d{6})_polyline.*v4\.0\.(?:zip|shp)$', re.I)
    months = {f'{y}{m:02d}' for y in range(2016, 2026) for m in range(1, 13)}
    seen = {}
    def take(name, raw):
        match = pattern.fullmatch(name.replace('\\', '/').rsplit('/', 1)[-1])
        if not match or match.group(1) not in months:
            return
        month = match.group(1)
        require(month not in seen, 'duplicate ice month ' + month)
        if name.lower().endswith('.zip'):
            with zipfile.ZipFile(io.BytesIO(raw)) as inner:
                shp = [i for i in inner.infolist() if not i.is_dir() and i.filename.lower().endswith('.shp')]
                require(len(shp) == 1, month + ': expected exactly one shapefile')
                raw = safe_zip_read(inner, shp[0])
        require(len(raw) >= 100, month + ': incomplete shapefile header')
        require(struct.unpack_from('>i', raw, 0)[0] == 9994 and struct.unpack_from('<i', raw, 28)[0] == 1000,
                month + ': invalid shapefile header')
        require(struct.unpack_from('<i', raw, 32)[0] == 3, month + ': not a polyline shapefile')
        require(struct.unpack_from('>i', raw, 24)[0] * 2 == len(raw), month + ': shapefile length mismatch')
        seen[month] = sha(raw)
    if path.is_dir():
        for p in sorted(path.rglob('*')):
            if p.is_file() and pattern.fullmatch(p.name):
                require(p.stat().st_size <= MAX_MONTH_BYTES, 'ice file exceeds 64 MiB: ' + p.name)
                take(p.name, p.read_bytes())
    else:
        with zipfile.ZipFile(path) as outer:
            for info in outer.infolist():
                if not info.is_dir() and pattern.fullmatch(info.filename.replace('\\', '/').rsplit('/',1)[-1]):
                    take(info.filename, safe_zip_read(outer, info))
    missing = sorted(months - set(seen))
    require(not missing, f'{pole}: {len(missing)} monthly files missing: ' + ', '.join(missing[:10]))
    combined = hashlib.sha256()
    for month in sorted(seen):
        combined.update(month.encode('ascii') + bytes.fromhex(seen[month]))
    return {'pole': pole, 'months': seen, 'builder_input_sha256': combined.hexdigest(),
            'data_state': 'historical-monthly-extent-input', 'coverage': '2016-2025',
            'note': 'File/header/completeness checks only; existing builder validates geometry and creates the climatological median. Not an ice chart or shelf model.'}


def write_bundle(out, doc, receipt):
    out = Path(out).resolve()
    repo = Path(__file__).resolve().parents[2]
    if (repo / '.git').exists():
        require(not out.is_relative_to(repo), 'stage output outside the repository; never write generated pack files')
    require(not out.exists(), 'output directory already exists; use a new path')
    out.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=out.parent) as tmp:
        folder = Path(tmp) / 'result'
        folder.mkdir()
        (folder / 'sest-weather.json').write_bytes(json_bytes(doc))
        (folder / 'environment-receipt.json').write_bytes(json_bytes(receipt))
        require(not out.exists(), 'output directory appeared during conversion')
        folder.rename(out)


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    sub = parser.add_subparsers(dest='command', required=True)
    ls = sub.add_parser('list', help='list main-track SIDs in optional UTC interval')
    ls.add_argument('csv', type=Path)
    cv = sub.add_parser('convert', help='create new offline sidecar and provenance receipt')
    cv.add_argument('csv', type=Path)
    cv.add_argument('--source-record', required=True, type=Path)
    cv.add_argument('--sid', action='append', required=True)
    cv.add_argument('--replay-start', type=timestamp)
    cv.add_argument('--fallback-radius-nm', type=float)
    cv.add_argument('--out', required=True, type=Path)
    cv.add_argument('--validator', type=Path, default=Path(__file__).resolve().parents[1] / 'make_sest_weather.py')
    cv.add_argument('--campaign', type=Path)
    cv.add_argument('--release', action='store_true', help='require recorded redistribution approval and existing contract check; not publication approval')
    for p in (ls, cv):
        p.add_argument('--start', type=timestamp)
        p.add_argument('--end', type=timestamp)
    ic = sub.add_parser('ice-check', help='read-only NSIDC 120-month input check')
    ic.add_argument('source', type=Path)
    ic.add_argument('--pole', required=True, choices=('N','S'))
    ic.add_argument('--source-record', type=Path, help='optional source record pinned to builder-input SHA-256')
    ic.add_argument('--release', action='store_true', help='require recorded redistribution approval')
    a = parser.parse_args(argv)
    try:
        if a.command == 'ice-check':
            report = ice_preflight(a.source, a.pole)
            require(not a.release or a.source_record, 'release requires an NSIDC source record')
            if a.source_record:
                report['source'] = validate_source(read_json(a.source_record), report['builder_input_sha256'], 'NSIDC-G02135', a.release)
            print(json_bytes(report).decode('ascii'), end='')
        elif a.command == 'list':
            require(not (a.start and a.end and a.start > a.end), 'start is after end')
            groups, excluded = rows(a.csv, start=a.start, end=a.end)
            results = []
            for sid, group in sorted(groups.items()):
                ts = sorted(t for t,_ in group)
                results.append({'sid': sid, 'name': group[0][1]['NAME'].strip(), 'basin': group[0][1]['BASIN'].strip(),
                                'rows': len(group), 'first': ts[0].strftime(TIME), 'last': ts[-1].strftime(TIME),
                                'excluded_non_main_rows': excluded.get(sid, 0)})
            print(json_bytes(results).decode('ascii'), end='')
        else:
            require(not a.release or a.campaign, 'release requires a campaign contract check')
            doc, receipt = make_weather(a.csv, read_json(a.source_record), a.sid, a.start, a.end, a.replay_start,
                                        a.fallback_radius_nm, a.release)
            if a.validator.is_file():
                receipt['existing_contract_check'] = check_existing_validator(doc, a.validator, a.campaign)
                for w in receipt['existing_contract_check']['warnings']:
                    print('WARNING: ' + w, file=sys.stderr)
            else:
                require(not a.release and not a.campaign, 'existing validator required for release/campaign checks')
                receipt['existing_contract_check'] = {'status': 'not-run; validator unavailable'}
            if a.release:
                require(not receipt['existing_contract_check']['warnings'], 'resolve campaign warnings before release')
            write_bundle(a.out, doc, receipt)
            print(f'Wrote {len(doc["storms"])} storms to {a.out}; state {receipt["data_state"]}; rights {receipt["source"]["rights"]["status"]}')
        return 0
    except (InputError, ValueError, OSError, zipfile.BadZipFile, csv.Error, KeyError, TypeError, OverflowError) as e:
        print('ERROR: ' + str(e), file=sys.stderr)
        return 1


if __name__ == '__main__':
    sys.exit(main())
