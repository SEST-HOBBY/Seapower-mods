#!/usr/bin/env python3
"""Read-only MNO R16 release consistency audit (standard library only).

Default: metadata findings are advisory; corrupt/missing payload evidence is
an error. --strict makes unresolved metadata findings fail as well. No file
is written, no network/game/git operation is performed, and no acceptance or
publication is inferred. Historical releases are not scanned for stale text.
"""
import argparse
import hashlib
import json
import re
import sys
import zipfile
from pathlib import Path, PurePosixPath
from datetime import datetime

ROOT = Path(__file__).resolve().parents[1]
RELEASE = Path('docs/releases/20261107')
DIST = Path('integration/dist/SEST_Integration')
PARITY = Path('integration/beta-feature-parity')
WORLD = 'dynamic_campaigns/sest-world-regions-2028/campaign.json'
RUNTIME = 'SEST.RuntimeFixes.dll'
UI = 'SEST.ContactsFix.dll'
HASH = re.compile(r'[0-9a-f]{64}\Z')
VERSION = r'\d+\.\d+\.\d+(?:\.\d+)?'


def digest(data):
    return hashlib.sha256(data).hexdigest()


def file_digest(path):
    h = hashlib.sha256()
    with path.open('rb') as stream:
        for block in iter(lambda: stream.read(1024 * 1024), b''):
            h.update(block)
    return h.hexdigest()


def is_hash(value):
    return isinstance(value, str) and HASH.fullmatch(value) is not None


def safe_rel(name):
    if not isinstance(name, str) or not name or '\\' in name or ':' in name:
        return False
    p = PurePosixPath(name)
    return not p.is_absolute() and '..' not in p.parts and str(p) == name and name != '.'


def json_bytes(data):
    def pairs(items):
        result = {}
        for k, v in items:
            if k in result:
                raise ValueError('duplicate JSON key: ' + k)
            result[k] = v
        return result
    def reject(value):
        raise ValueError('invalid JSON number: ' + value)
    result = json.loads(data.decode('utf-8-sig'), object_pairs_hook=pairs, parse_constant=reject)
    if not isinstance(result, dict):
        raise ValueError('expected a JSON object')
    return result


def read_json(path):
    return json_bytes(path.read_bytes())


def groups(validation):
    rows = validation['results']
    if not isinstance(rows, list) or not rows:
        raise ValueError('empty or invalid validation results')
    out = {}
    for row in rows:
        name, code = row['name'], row['exit_code']
        if not isinstance(name, str) or not name or name in out or type(code) is not int:
            raise ValueError('invalid or duplicate validation result')
        out[name] = 'passed' if code == 0 else 'FAILED'
    return out


def capture_stamp(name):
    match = re.fullmatch(r'SEST-Workshop-Capture-(\d{8})-(\d{6})\.zip', name or '')
    if not match:
        return None
    return datetime.strptime(''.join(match.groups()), '%Y%m%d%H%M%S')


def guide_stamp(guide):
    # Only the current title line, not historical capture names later in the guide.
    for line in guide.splitlines()[:8]:
        match = re.search(r'\b(\d{1,2})\s+([A-Za-z]+)\s+(\d{4})\s*-\s*Workshop data from the (\d{1,2})\s+([A-Za-z]+)\s+(\d{2}:\d{2}) capture', line)
        if match:
            day, month, year, cd, cm, time = match.groups()
            for fmt in ('%d %B %Y %H:%M', '%d %b %Y %H:%M'):
                try:
                    return datetime.strptime(f'{cd} {cm} {year} {time}', fmt)
                except ValueError:
                    pass
    return None


class Audit:
    def __init__(self):
        self.findings = []
        self.facts = {}
        self.skipped = False

    def add(self, level, code, field, actual, expected):
        self.findings.append(dict(level=level, code=code, field=field, actual=actual, expected=expected))

    def compare(self, level, code, field, actual, expected):
        if actual != expected:
            self.add(level, code, field, actual, expected)

    def error(self, code, field, actual, expected):
        self.compare('error', code, field, actual, expected)

    def drift(self, code, field, actual, expected):
        self.compare('advisory', code, field, actual, expected)

    def exit_code(self, strict=False):
        if any(f['level'] == 'error' for f in self.findings):
            return 2
        if strict and (self.skipped or self.findings):
            return 1
        return 0

    def report(self):
        return dict(schema=1, scope='MNO R16 release consistency; not gameplay acceptance',
                    skipped=self.skipped, facts=self.facts, findings=self.findings,
                    errors=sum(f['level'] == 'error' for f in self.findings),
                    advisories=sum(f['level'] == 'advisory' for f in self.findings))


def manifest_entries(upload):
    entries = {}
    seen = set()
    for row in upload['files']:
        name = row['path']
        if not safe_rel(name) or name.casefold() in seen or not is_hash(row['sha256']) or type(row['bytes']) is not int or row['bytes'] < 0:
            raise ValueError('unsafe, duplicate or invalid upload-manifest entry: ' + str(name))
        entries[name] = row
        seen.add(name.casefold())
    if not entries:
        raise ValueError('empty upload manifest')
    return entries


def check_file(a, root, entries, name):
    path = root / DIST / name
    row = entries.get(name)
    if row is None:
        a.add('error', 'DIST_ENTRY_MISSING', name, None, 'canonical manifest entry')
        return
    if not path.is_file():
        a.add('error', 'DIST_FILE_MISSING', name, None, 'file on disk')
        return
    a.error('DIST_SIZE', name, path.stat().st_size, row['bytes'])
    a.error('DIST_HASH', name, file_digest(path), row['sha256'])


def edition_omits(root, name):
    """True when the Steam edition's content audit leaves `name` (a dist path) out of the upload."""
    path = Path(root) / 'integration/edition/gpt-20261130/content-audit.json'
    if not path.is_file():
        return False

    def rows(o):
        if isinstance(o, dict):
            if o.get('path') == name and 'action' in o:
                yield o
            for v in o.values():
                yield from rows(v)
        elif isinstance(o, list):
            for v in o:
                yield from rows(v)
    return any(r['action'] == 'omit' for r in rows(read_json(path)))


def check_archive(a, root, support, receipt, validation, candidate):
    archive = support['archive']
    # The Keel edition on Steam (MNO 1.0 onwards) leaves the old SETUP installer's archive out of the upload,
    # so a payload that lags the current candidate DLLs is reported, not a release error.
    legacy = edition_omits(root, 'beta-support/' + archive)
    a.facts['beta_support_in_steam_edition'] = not legacy
    payload_level = 'advisory' if legacy else 'error'
    if archive != 'SEST-Beta-Features.zip':
        raise ValueError('unrecognised beta-support archive')
    path = root / DIST / 'beta-support' / archive
    a.error('ARCHIVE_HASH', 'beta-support archive', file_digest(path), support['archive_sha256'])
    declared = support['files']
    if not isinstance(declared, dict) or not declared:
        raise ValueError('empty beta-support file map')
    with zipfile.ZipFile(path) as z:
        names = [i.filename for i in z.infolist() if not i.is_dir()]
        if len(names) != len({n.casefold() for n in names}) or any(not safe_rel(n) for n in names):
            raise ValueError('unsafe or duplicate archive member')
        a.error('ARCHIVE_MEMBERS', 'beta-support member set', sorted(names), sorted(declared))
        for name in sorted(set(names) & set(declared)):
            a.error('ARCHIVE_MEMBER_HASH', name, digest(z.read(name)), declared[name])
        for name, expected in receipt['files'].items():
            if not safe_rel(name) or '/' in name or not is_hash(expected):
                raise ValueError('invalid candidate filename or digest')
            a.error('CANDIDATE_HASH', name, file_digest(candidate / name), expected)
            a.compare(payload_level, 'SUPPORT_PAYLOAD_HASH', 'payload/' + name, declared.get('payload/' + name), expected)
        for member, expected in [('payload/build-receipt.json', receipt), ('VALIDATION.json', validation)]:
            if member not in names:
                a.add('error', 'ARCHIVE_RECORD_MISSING', member, None, 'packaged record')
            else:
                a.compare(payload_level, 'ARCHIVE_RECORD_MISMATCH', member, json_bytes(z.read(member)) == expected, True)
    # The setup and campaign copies are generated mirrors, not separate profiles.
    for folder in ('integration/campaign/setup/beta-support', 'integration/campaign/SEST_Campaign/beta-support'):
        for name in ('manifest.json', archive):
            mirror = root / folder / name
            original = path.parent / name
            if not mirror.is_file():
                a.add('error', 'SUPPORT_MIRROR_MISSING', folder + '/' + name, None, 'generated mirror')
            else:
                a.error('SUPPORT_MIRROR_HASH', folder + '/' + name, file_digest(mirror), file_digest(original))


def audit(root=ROOT, full_dist=False, toolkit=None, expected_capture=None, expected_commit=None):
    a = Audit()
    root = Path(root)
    try:
        upload = read_json(root / RELEASE / 'upload-manifest.json')
        if upload.get('release_revision') != 'R16':
            a.skipped = True
            a.add('advisory', 'UNSUPPORTED_RELEASE', 'upload.release_revision', upload.get('release_revision'), 'R16')
            return a
        release = read_json(root / RELEASE / 'validation.json')
        guide = (root / RELEASE / 'README-FIRST.txt').read_text(encoding='utf-8-sig')
        support = read_json(root / DIST / 'beta-support/manifest.json')
        rev = support['revision']
        match = re.fullmatch(r'(R16-\d{8})-[A-Za-z0-9._-]+', rev)
        if not match:
            raise ValueError('unsupported candidate revision: ' + str(rev))
        candidate = root / PARITY / 'candidates' / match.group(1)
        receipt = read_json(candidate / 'build-receipt.json')
        validation = read_json(candidate / 'validation.json')
        world = read_json(root / DIST / WORLD)
        entries = manifest_entries(upload)
        files = receipt['files']
        if not isinstance(files, dict) or {RUNTIME, UI, 'SEST.IdentifyDataPaths.dll', 'AnchorChain.dll', 'SEST.BetaSafeBootstrap.dll'} != set(files):
            raise ValueError('candidate receipt DLL set differs from R16 package allowlist')
        current_groups = groups(validation)
        a.facts.update(revision=rev, target_game_sha256=support['target_game_sha256'],
                       canonical_files=len(entries), original_runtime=upload.get('runtime_sha256'),
                       beta_runtime=files[RUNTIME], beta_ui=files[UI], beta_archive=support['archive_sha256'],
                       managed_groups=len(current_groups), world_catalogue=len(world['catalogue']),
                       gameplay_acceptance_evaluated=False, full_dist_requested=full_dist, toolkit_receipt_requested=toolkit is not None)
        a.facts['managed_native_warning_groups'] = [row['name'] for row in validation['results']
            if re.search(r'out of sync|cant resolve internal call|cannot resolve internal call',
                         str(row.get('stdout', '')) + '\n' + str(row.get('stderr', '')), re.IGNORECASE)]
        a.error('CANONICAL_COUNT', 'upload.file_count', upload.get('file_count'), len(entries))
        a.error('CANDIDATE_REVISION', 'candidate receipt revision', receipt['candidate_revision'], rev)
        a.error('CANDIDATE_GAME', 'candidate target hash', receipt['target_game_sha256'], support['target_game_sha256'])
        a.error('CANDIDATE_TESTED_FILES', 'candidate validation tested_files', validation['tested_files'], files)
        a.error('CANDIDATE_FAILED_GROUPS', 'candidate failed groups', sorted(k for k,v in current_groups.items() if v != 'passed'), [])
        a.error('CANDIDATE_STATUS', 'candidate validation status', validation.get('status'), 'managed-and-fixture-checks-passed-needs-pc-gameplay')
        # These fields identify the ORIGINAL distribution plugins, not beta replacements.
        for key, name in [('runtime_sha256', RUNTIME), ('ui_sha256', UI)]:
            row = entries.get('plugins/' + name)
            if row:
                a.error('ORIGINAL_PLUGIN_METADATA', 'upload.' + key, upload.get(key), row['sha256'])
            else:
                a.add('error', 'ORIGINAL_PLUGIN_MISSING', 'plugins/' + name, None, 'canonical original plugin')
        required = {'plugins/' + RUNTIME, 'plugins/' + UI, 'beta-support/manifest.json', 'beta-support/' + support['archive'], WORLD}
        if full_dist:
            present = {p.relative_to(root / DIST).as_posix() for p in (root / DIST).rglob('*') if p.is_file()}
            a.error('DIST_FILE_SET', 'unlisted / missing files', {'unlisted': sorted(present - set(entries)), 'missing': sorted(set(entries) - present)}, {'unlisted': [], 'missing': []})
            required |= set(entries)
        for name in sorted(required):
            check_file(a, root, entries, name)
        check_archive(a, root, support, receipt, validation, candidate)
        # The retired SETUP package retains the ID it actually targeted.
        if a.facts['beta_support_in_steam_edition']:
            expected_item = support['workshop_item_id']
        else:
            expected_item = read_json(root / 'data/workshop-watch.json')['mno_item']
            a.error('LEGACY_ITEM_ID', 'retired beta-support item', str(support['workshop_item_id']), '3812461539')
        a.error('ITEM_ID', 'upload.workshop_item_id', str(upload['workshop_item_id']), str(expected_item))

        # Current summary only; never rewrite or inspect historical nested releases.
        a.drift('RELEASE_REVISION', 'validation.revision', release.get('revision'), rev)
        a.drift('RELEASE_GAME', 'validation.target_game_sha256', release.get('target_game_sha256'), support['target_game_sha256'])
        a.drift('RELEASE_ARCHIVE', 'validation.beta_package_sha256', release.get('beta_package_sha256'), support['archive_sha256'])
        embedded = release.get('managed_and_installer', {})
        a.drift('RELEASE_TESTED_FILES', 'validation.managed_and_installer.tested_files', embedded.get('tested_files'), files)
        try:
            summary_groups = groups(embedded)
        except (ValueError, KeyError, TypeError):
            summary_groups = None
        a.drift('RELEASE_TEST_GROUPS', 'validation.managed_and_installer results', summary_groups, current_groups)
        a.drift('RELEASE_TEST_LIMITATIONS', 'validation.managed_and_installer.limitations', embedded.get('limitations'), validation.get('limitations'))
        a.drift('RELEASE_CANONICAL_COUNT', 'validation.canonical_upload.file_count', release.get('canonical_upload', {}).get('file_count'), len(entries))
        canonical_message = release.get('canonical_upload', {}).get('verify', {}).get('message', '')
        if canonical_message:
            message_count = re.search(r'VERIFIED:\s+all\s+(\d+)\s+canonical upload files', canonical_message)
            a.drift('RELEASE_CANONICAL_MESSAGE', 'validation.canonical_upload.verify.message', int(message_count.group(1)) if message_count else None, len(entries))
        a.drift('RELEASE_RUNTIME_VERSION', 'validation.runtime_version', release.get('runtime_version'), upload.get('beta_runtime_version'))
        a.drift('RELEASE_UI_VERSION', 'validation.ui_version', release.get('ui_version'), upload.get('beta_ui_version'))
        # Existing named active R16 block, matched by candidate revision rather than date guessing.
        active = [(k,v) for k,v in release.items() if k.startswith('r16_') and isinstance(v, dict) and v.get('revision') == rev]
        if len(active) != 1:
            a.add('advisory', 'ACTIVE_RECORD', 'validation current R16 block', [k for k,v in active], 'one matching block')
        else:
            key, block = active[0]
            a.drift('ACTIVE_TEST_GROUPS', key + '.verify_py', block.get('verify_py'), current_groups)
            package_hash = re.search(r'\b[0-9a-f]{64}\b', block.get('package', ''))
            a.drift('ACTIVE_ARCHIVE', key + '.package SHA-256', package_hash.group() if package_hash else None, support['archive_sha256'])
            count = re.search(r'\b(\d+) files match the manifest', block.get('canonical_upload', ''))
            a.drift('ACTIVE_CANONICAL_COUNT', key + '.canonical_upload', int(count.group(1)) if count else None, len(entries))
        count = re.search(r'VERIFIED:\s+all\s+(\d+)\s+canonical upload files', guide)
        a.drift('GUIDE_COUNT', 'README-FIRST canonical count', int(count.group(1)) if count else None, len(entries))
        for field in ('bases', 'forces', 'patrols', 'catalogue'):
            if not isinstance(world[field], list):
                raise ValueError('invalid world field ' + field)
            a.drift('WORLD_COUNT', 'validation.world.' + field, release.get('world', {}).get(field), len(world[field]))
        a.drift('WORLD_NAME', 'validation.world.name', release.get('world', {}).get('name'), world['name'])
        a.drift('WORLD_BASES', 'upload.world_bases', upload.get('world_bases'), len(world['bases']))
        a.drift('WORLD_UPLOAD_NAME', 'upload.world_scenario', upload.get('world_scenario'), world['name'])
        ranks = world.get('ranks', {})
        if isinstance(ranks.get('blue'), list) and isinstance(ranks.get('red'), list):
            for side in ('blue', 'red'):
                a.drift('WORLD_RANKS', 'validation.world.command_stages (' + side + ')', release.get('world', {}).get('command_stages'), len(ranks[side]))
                a.drift('WORLD_RANKS', 'upload.command_stages (' + side + ')', upload.get('command_stages'), len(ranks[side]))

        # Capture provenance: the guide is a newer CLAIM, not proof of a source ZIP.
        # An explicit expected archive name supplied by the release owner is stronger.
        stamp = guide_stamp(guide)
        old = capture_stamp(upload.get('source_capture'))
        a.facts['capture_claim_guide'] = stamp.isoformat(timespec='minutes') if stamp else None
        a.facts['capture_claim_manifest'] = upload.get('source_capture')
        a.facts['capture_archive_bytes_verified'] = False
        if expected_capture:
            requested = capture_stamp(expected_capture)
            if requested is None:
                raise ValueError('--expected-capture must be an exact SEST-Workshop-Capture-YYYYMMDD-HHMMSS.zip name')
            a.drift('CAPTURE_NAME', 'upload.source_capture', upload.get('source_capture'), expected_capture)
            a.drift('CAPTURE_DATE', 'upload.source_capture_date', upload.get('source_capture_date'), requested.date().isoformat())
            a.drift('GUIDE_CAPTURE', 'README-FIRST capture claim', stamp.isoformat(timespec='minutes') if stamp else None, requested.isoformat(timespec='minutes'))
        elif stamp:
            a.drift('CAPTURE_CLAIMS', 'upload.source_capture minute vs guide (claim only)', old.isoformat(timespec='minutes') if old else None, stamp.isoformat(timespec='minutes'))
            a.drift('CAPTURE_DATE', 'upload.source_capture_date vs guide (claim only)', upload.get('source_capture_date'), stamp.date().isoformat())
        else:
            a.add('advisory', 'CAPTURE_UNRESOLVED', 'README-FIRST capture claim', None, 'recognised title or --expected-capture')
        # DCM current runtime documentation and pin, not a stale PC snapshot.
        runtime_readme = (root / PARITY / 'README.md').read_text(encoding='utf-8-sig')
        dcm = re.search(r'Dynamic Campaign Mod now reports (' + VERSION + r') .*?SHA-256 `([0-9a-f]{64})`', runtime_readme)
        if dcm:
            version, pin = dcm.groups()
            a.facts['dcm_runtime_documented_version'] = version
            a.facts['dcm_runtime_documented_hash'] = pin
            # The plugins are generated from data/dcm-images.json (tools/sync_game_builds.py),
            # so the documented image must be one of the reviewed images listed there.
            images = root / 'data/dcm-images.json'
            listed = sorted(row.get('sha256') for row in read_json(images).get('images', [])) if images.is_file() else []
            a.drift('DCM_PIN', 'data/dcm-images.json reviewed images', pin if pin in listed else listed, pin)
            for field, description in [('README-FIRST', guide.split('WHAT IS NEW',1)[0]), ('upload.code_follow_up_capture', upload.get('code_follow_up_capture',''))]:
                found = re.search(r'Dynamic Campaign Mod\s+(' + VERSION + r')', description)
                a.drift('DCM_VERSION', field, found.group(1) if found else None, version)
            if len(active) == 1:
                key, block = active[0]
                found = re.match(VERSION, block.get('dynamic_campaign_mod',''))
                a.drift('DCM_VERSION', key + '.dynamic_campaign_mod', found.group() if found else None, version)
        else:
            a.add('advisory', 'DCM_UNRESOLVED', 'runtime README current DCM version/pin', None, 'recognised current version and SHA-256')

        if toolkit:
            t = read_json(Path(toolkit) / 'SOURCE-RECEIPT.json')
            for field, expected in [('beta_revision', rev), ('beta_package_sha256', support['archive_sha256']), ('target_game_sha256', support['target_game_sha256']), ('canonical_files', len(entries)), ('beta_files', files), ('runtime_version', upload.get('beta_runtime_version')), ('ui_version', upload.get('beta_ui_version'))]:
                a.error('TOOLKIT_RECEIPT', 'toolkit.' + field, t.get(field), expected)
            if expected_commit:
                a.error('TOOLKIT_COMMIT', 'toolkit.release_commit', t.get('release_commit'), expected_commit)
            else:
                a.facts['toolkit_commit_unverified'] = t.get('release_commit')
    except (OSError, ValueError, KeyError, TypeError, AttributeError, zipfile.BadZipFile, RuntimeError) as exc:
        a.add('error', 'INVALID_EVIDENCE', 'release inputs', str(exc), 'complete readable R16 records')
    return a


def brief(value):
    if isinstance(value, (dict, list)):
        s = json.dumps(value, ensure_ascii=True, sort_keys=True)
    else:
        s = str(value)
    return s if len(s) <= 280 else s[:277] + '...'


def main(argv=None):
    p = argparse.ArgumentParser(description=__doc__.split('\n')[0])
    p.add_argument('--root', type=Path, default=ROOT)
    p.add_argument('--strict', action='store_true', help='fail on unresolved metadata or unsupported release')
    p.add_argument('--full-dist', action='store_true', help='also hash every canonical file and compare the complete file set')
    p.add_argument('--toolkit', type=Path, help='optional extracted toolkit directory; checks SOURCE-RECEIPT only')
    p.add_argument('--expected-commit', help='owner-supplied exact toolkit release commit (requires --toolkit)')
    p.add_argument('--expected-capture', help='owner-supplied exact Workshop capture archive filename')
    p.add_argument('--json', action='store_true', help='machine-readable report to stdout')
    args = p.parse_args(argv)
    if args.expected_commit and (not args.toolkit or not re.fullmatch(r'[0-9a-f]{40}', args.expected_commit)):
        p.error('--expected-commit requires --toolkit and a full lowercase 40-character Git SHA')
    result = audit(args.root, args.full_dist, args.toolkit, args.expected_capture, args.expected_commit)
    report = result.report()
    if args.json:
        print(json.dumps(report, indent=2, sort_keys=True))
    else:
        print('MNO R16 release consistency (read-only; not gameplay acceptance)')
        for key, value in result.facts.items():
            print(f'  {key}: {brief(value)}')
        for f in result.findings:
            print(f"{f['level'].upper()} {f['code']}: {f['field']}\n  recorded: {brief(f['actual'])}\n  expected: {brief(f['expected'])}")
        print(f"Release consistency: {report['errors']} error(s), {report['advisories']} advisory finding(s); {'strict' if args.strict else 'advisory metadata'} mode")
    return result.exit_code(args.strict)


if __name__ == '__main__':
    sys.exit(main())
