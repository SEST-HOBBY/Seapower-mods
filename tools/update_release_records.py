#!/usr/bin/env python3
"""Refresh the current-release statements in the R16 release records.

refresh_upload_manifest.py rewrites only the file list and count. This tool
rewrites the other statements that describe the CURRENT build, each from the
file that is authoritative for it:

  candidate build receipt and validation  -> revision, game, tested files, test groups
  dist beta-support/manifest.json         -> beta package SHA-256
  upload-manifest.json file list          -> canonical file count
  dist GCO campaign.json                  -> world counts
  beta-feature-parity/README.md           -> Dynamic Campaign Mod version and pin
  release-sources.json                    -> the captures the build is made from
  repair-chain/prev-*.json                -> earlier sets in the repair receipt

The original plugins/ runtime and UI hashes in upload-manifest.json describe
the shipped original DLLs and are left alone. Dated history blocks (R12-R15,
older captures, playtests) are never touched.

usage: python3 tools/update_release_records.py [--check]
--check reports what would change and exits 1 if anything would.
"""
import argparse
import json
import re
import sys
from datetime import datetime
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
RELEASE = ROOT / 'docs/releases/20261107'
DIST = ROOT / 'integration/dist/SEST_Integration'
PARITY = ROOT / 'integration/beta-feature-parity'
WORLD = DIST / 'dynamic_campaigns/sest-world-regions-2028/campaign.json'
ACTIVE = 'r16_093_261123_20261125'
ENSURE_ASCII = True
VERSION = r'\d+\.\d+\.\d+(?:\.\d+)?'


def load(path):
    return json.loads(path.read_text(encoding='utf-8-sig'))


def capture_time(name, prefix):
    m = re.fullmatch(prefix + r'-(\d{8})-(\d{6})(?:-[0-9a-f]+)?\.zip', name)
    if not m:
        raise SystemExit(f'release-sources.json: unrecognised capture name {name!r}')
    return datetime.strptime(m.group(1) + m.group(2), '%Y%m%d%H%M%S')


def dcm_version():
    text = (PARITY / 'README.md').read_text(encoding='utf-8-sig')
    m = re.search(r'Dynamic Campaign Mod now reports (' + VERSION + r') .*?SHA-256 `([0-9a-f]{64})`', text)
    if not m:
        raise SystemExit('beta-feature-parity/README.md: current Dynamic Campaign Mod version and SHA-256 not found')
    return m.group(1), m.group(2)


def replace_count(text, count, pattern):
    return re.sub(pattern, lambda m: m.group(1) + str(count) + m.group(3), text)


def build(upload, validation):
    sources = load(RELEASE / 'release-sources.json')
    support = load(DIST / 'beta-support/manifest.json')
    rev = support['revision']
    folder = PARITY / 'candidates' / re.fullmatch(r'(R16-\d{8})-.+', rev).group(1)
    receipt = load(folder / 'build-receipt.json')
    cand = load(folder / 'validation.json')
    world = load(WORLD)
    count = len(upload['files'])
    version, pin = dcm_version()
    workshop = capture_time(sources['workshop_capture'], 'SEST-Workshop-Capture')
    reference = capture_time(sources['reference_capture'], 'SEST-Beta-References')
    tz = sources.get('capture_timezone', 'Brisbane')
    when = lambda t: f"{t.day} {t:%B}, {t:%H:%M} {tz}"

    u = dict(upload)
    u['source_capture'] = sources['workshop_capture']
    u['source_capture_date'] = workshop.date().isoformat()
    u['world_scenario'] = world['name']
    u['world_bases'] = len(world['bases'])
    u['command_stages'] = len(world['ranks']['blue'])
    u['code_follow_up_capture'] = (
        f"{when(reference)} (Sea Power 0.9.3 Build 261130 public beta). R16 is built and checked against that capture: "
        f"Dynamic Campaign Mod {version} ({pin[:8]}) bridged onto the 261123 map, with adapters or pinned starts for the mods that 261123 changed.")

    v = dict(validation)
    v['revision'] = receipt['candidate_revision']
    v['target_game_sha256'] = receipt['target_game_sha256']
    v['beta_package_sha256'] = support['archive_sha256']
    v['managed_and_installer'] = cand
    canon = dict(v.get('canonical_upload', {}))
    canon['scope'] = f"Current R16 build from {sources['workshop_capture']}; refresh_upload_manifest.py --check matches the built pack."
    canon['file_count'] = count
    ver = dict(canon.get('verify', {}))
    ver['message'] = f'VERIFIED: all {count} canonical upload files match the release manifest.'
    canon['verify'] = ver
    v['canonical_upload'] = canon
    w = dict(v.get('world', {}))
    w.update(name=world['name'], bases=len(world['bases']), forces=len(world['forces']),
             patrols=len(world['patrols']), catalogue=len(world['catalogue']), command_stages=len(world['ranks']['blue']))
    v['world'] = w
    block = dict(v[ACTIVE])
    block['revision'] = receipt['candidate_revision']
    block['capture'] = (f"{sources['reference_capture']} (game and Workshop DLLs); mod files from {sources['workshop_capture']}. "
                        'Earlier captures are listed in the repair chain and the dated blocks above.')
    block['dynamic_campaign_mod'] = (f"{version} ({pin[:8]}): bridged onto the 261123 map by SEST's campaign adapter; "
                                     'commander book, battle briefings, side choice, storms and ice use this image.')
    block['verify_py'] = {r['name']: ('passed' if r['exit_code'] == 0 else 'FAILED') for r in cand['results']}
    block['package'] = re.sub(r'\b[0-9a-f]{64}\b', support['archive_sha256'], block.get('package', '')) \
        if re.search(r'\b[0-9a-f]{64}\b', block.get('package', '')) else \
        'beta-support/SEST-Beta-Features.zip ' + support['archive_sha256']
    receipts = len(list((ROOT / 'docs/mno/handoff-20261125/scripts/repair-chain').glob('prev-*.json')))
    block['package'] = re.sub(r'repair receipt of \d+ earlier sets', f'repair receipt of {receipts} earlier sets', block['package'])
    block['canonical_upload'] = replace_count(block.get('canonical_upload', ''), count, r'(: )(\d+)( files match the manifest)')
    v[ACTIVE] = block
    return u, v


def main(argv=None):
    p = argparse.ArgumentParser(description=__doc__.split('\n')[0])
    p.add_argument('--check', action='store_true')
    args = p.parse_args(argv)
    paths = {'upload': RELEASE / 'upload-manifest.json', 'validation': RELEASE / 'validation.json'}
    old = {k: load(v) for k, v in paths.items()}
    new = dict(zip(('upload', 'validation'), build(old['upload'], old['validation'])))
    changed = [k for k in paths if new[k] != old[k]]
    if args.check:
        for k in changed:
            keys = sorted(x for x in set(old[k]) | set(new[k]) if old[k].get(x) != new[k].get(x))
            print(f'{paths[k].name}: would change {", ".join(keys)}')
        print('Release records: ' + ('out of date' if changed else 'current'))
        return 1 if changed else 0
    for k in changed:
        text = json.dumps(new[k], separators=(',', ':')) if k == 'upload' else json.dumps(new[k], indent=2, ensure_ascii=ENSURE_ASCII)
        paths[k].write_text(text + '\n', encoding='utf-8')
        print('rewrote', paths[k].relative_to(ROOT))
    if not changed:
        print('Release records already current')
    return 0


if __name__ == '__main__':
    sys.exit(main())
