#!/usr/bin/env python3
"""Build the MNO separate-distribution edition from the canonical pack.

The edition is what Workshop item 3849057685 carries: GPT's 30 Nov 2026
release-recovery variant of SEST_Integration (steam-prep/LOCAL-CONTENT.md in
the Recovery Kit), now rebuilt from this checkout instead of a fixed tree.
Its decisions come from GPT's own records in gpt-20261130/:

  omit       every path content-audit.json omits (the retired Greene F-35A
             component, the two AIM-424 overrides, 21 photos without recorded
             source, the legacy SETUP/beta-support files) under the names the
             published Gallery gives them, and the encyclopedia pictures that
             show one of those 21 photos (read from Gallery/encyclopedia.js;
             GPT listed 24 on 30 Nov 2026);
  override   every portable file GPT edited (instruction texts, Gallery data,
             RAAF native mission substitutions) ships as overrides/<path>.
             overrides/BASIS.json records the canonical bytes each one was
             reconciled against; a canonical change stops the build until the
             override is merged again;
  plugins    SEST.ContactsFix, SEST.IdentifyDataPaths and SEST.RuntimeFixes
             come from the current candidate (--candidate), not the pack;
  recipes    files that are mostly an author's or the game's text are not
             shipped; tools/mno_local_recipes.py derives their local-assembly
             recipes against the current sources (GPT's recipe paths, renames,
             and new canonical paths whose best donor covers most of the file).

Writes --output/content/ (portable files), portable-distribution.json,
local-content-plan.json, edition-audit.json. Never uploads or installs.
"""
import argparse
import hashlib
import json
import re
import shutil
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
sys.path.insert(0, str(ROOT / 'tools'))
sys.path.insert(0, str(ROOT / 'integration' / 'gallery'))
import mno_local_recipes as recipes  # noqa: E402
import build_optional_profiles as optional  # noqa: E402
import publish  # noqa: E402

GPT = HERE / 'gpt-20261130'
OVERRIDES = HERE / 'overrides'
PLUGINS = ('SEST.ContactsFix.dll', 'SEST.IdentifyDataPaths.dll', 'SEST.RuntimeFixes.dll')
# Canonical paths a capture renamed: GPT's recipe path -> current path.
RENAMES = {'vessels/usn_cvn_gerald_r_ford_easr.ini': 'vessels/usn_cvn_ford_easr.ini'}
# GPT's recipe paths MNO no longer ships. Collection Fixes restored the game's
# own copies of these rounds over stale ones in the Royal Navy mod (3491248180);
# that mod stopped shipping them, so the game's files load and MNO's go.
DROPS = ('ammunition/knm_terne_shell.ini', 'ammunition/rn_cal_113mm.ini',
         'ammunition/rn_squid_shell.ini', 'ammunition/usn_agm-12b.ini')


def sha(b):
    return hashlib.sha256(b).hexdigest()


def tree(root):
    return {p.relative_to(root).as_posix(): p for p in root.rglob('*') if p.is_file()}


def shipped_name(p):
    """A path content-audit names, as the published Gallery names it: the
    author's photos were *_sest.* and are *_author.* since December 2026."""
    if p.startswith('Gallery/'):
        out = publish.publish_path(p[len('Gallery/'):])
        return 'Gallery/' + out if out else p
    return p


def gallery_omissions(canon, omit):
    """The encyclopedia pictures (ui/profiles/<unit>.png) to leave out: those
    whose photograph the edition omits, read from Gallery/encyclopedia.js,
    instead of the 24 GPT listed on 30 Nov 2026: a unit that has since
    got a credited photograph keeps its picture, and a new picture of an
    omitted photograph is left out too. Returns (paths, restored)."""
    if 'Gallery/encyclopedia.js' not in canon:
        return {p for p in omit if p.startswith('ui/profiles/')}, []
    enc = publish.read_catalogue(canon['Gallery/encyclopedia.js'].read_text(encoding='utf-8'), 'ENCYCLOPEDIA')
    cat = publish.read_catalogue(canon['Gallery/catalogue.js'].read_text(encoding='utf-8'))
    gone_files = {p[len('Gallery/'):] for p in omit if p.startswith('Gallery/images/')}
    gone = {a['asset_id'] for a in cat['assets'] if a['file'] in gone_files}
    by_lower = {p.lower(): p for p in canon if p.startswith('ui/profiles/')}
    drop = set()
    for u in enc['units']:
        path = by_lower.get(f"ui/profiles/{u['unit_id']}.png".lower())
        if path and u['asset_id'] in gone:
            drop.add(path)
    listed = {p for p in omit if p.startswith('ui/profiles/')}
    pictured = {by_lower.get(f"ui/profiles/{u['unit_id']}.png".lower()) for u in enc['units']}
    restored = sorted(p for p in listed - drop if p in pictured)
    return drop | (listed - pictured), restored


def edition_requirements(plan):
    """Use the current player list, rejecting any donor outside that list."""
    base = optional.base
    part, _ = base.split(base.LOAD_ORDER.read_text(encoding="utf-8"))
    errors = base.problems(part)
    if errors:
        raise ValueError("; ".join(errors))
    ids = {wid for _, wid, _ in base.rows(part)} - {base.MNO, base.MNO_LOADER}
    donors = {s["workshop_id"] for s in plan["sources"].values() if s["root"] == "workshop"}
    if donors - ids:
        raise ValueError("Unlisted Workshop recipe sources: " + ", ".join(sorted(donors - ids)))
    return sorted(ids)


def optional_preview_files():
    """Only MNO-authored metadata, never author DLLs or Required Item changes."""
    spec = json.loads(optional.SPEC.read_text(encoding='utf-8'))
    baseline = optional.base.LOAD_ORDER.read_text(encoding='utf-8')
    profiles = optional.compile_profiles(baseline, spec)
    # Generate the combined profile from the same validated Workshop IDs.
    # Never copy the add-ons or their campaign settings into an MNO edition.
    expected = ["3847479552", "3849094699"]
    if spec["profiles"].get("DCM Both") != expected:
        raise ValueError("DCM Both must contain Ground and Construction, in that order")
    ids = [wid for _, wid, _ in optional.base.rows(optional.base.split(baseline)[0])]
    version = optional.base.version(baseline)
    combined = optional.base.block(ids + expected, version + " DCM Land")
    restore = optional.base.block(ids, version + " Standard")
    return {
        'DCM-LAND-PROFILES.ini': (combined + "\n" + restore).encode("utf-8"),
        'DCM-ADDONS.txt': (HERE / "DCM-ADDONS.txt").read_bytes(),
        'OPTIONAL-TEST-PROFILES.ini': '\n'.join(profiles.values()).encode('utf-8'),
        'OPTIONAL-MODS-READ-ME.txt': (HERE / 'OPTIONAL-MODS-READ-ME.txt').read_bytes(),
    }


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument('--canonical', type=Path, default=ROOT / 'integration/dist/SEST_Integration')
    ap.add_argument('--candidate', type=Path, required=True, help='folder holding the candidate SEST.*.dll')
    ap.add_argument('--game', type=Path, required=True, help='StreamingAssets/original export of the target build')
    ap.add_argument('--receipt', type=Path, required=True, help="the candidate's build-receipt.json")
    ap.add_argument('--output', type=Path, required=True)
    ap.add_argument('--preview', action='store_true',
                    help='use canonical bytes where an override is missing; the result is marked as a preview')
    a = ap.parse_args()
    if a.output.exists():
        sys.exit(f'{a.output} exists; choose a new folder')

    audit = json.loads((GPT / 'content-audit.json').read_text(encoding='utf-8'))
    old_plan = json.loads((GPT / 'local-content-plan.json').read_text(encoding='utf-8'))
    basis = json.loads((OVERRIDES / 'BASIS.json').read_text(encoding='utf-8'))
    canon = tree(a.canonical)
    decided = {f['path']: f for f in audit['files']}
    omit = {shipped_name(p) for p, f in decided.items() if f['action'] == 'omit'}
    profiles, restored = gallery_omissions(canon, omit)
    omit = {p for p in omit if not p.startswith('ui/profiles/')} | profiles
    decided = {shipped_name(p): f for p, f in decided.items()}
    edited = {p for p, f in decided.items() if f.get('changed') and not p.endswith('.dll')}
    old_recipes = {RENAMES.get(r['path'], r['path']) for r in old_plan['recipes']}

    problems, final, missing = [], {}, []
    for p, f in sorted(canon.items()):
        if p in omit:
            continue
        b = f.read_bytes()
        if p in edited:
            if basis.get(p) != sha(b):
                problems.append(f'{p}: canonical changed since its override was reconciled; merge overrides/{p} again')
                continue
            ov = OVERRIDES / p
            if not ov.is_file():
                if not a.preview:
                    problems.append(f'{p}: override missing')
                    continue
                missing.append(p)
            else:
                b = ov.read_bytes()
        if p.startswith('plugins/') and Path(p).name in PLUGINS:
            continue
        final[p] = b
    for name in PLUGINS:
        final[f'plugins/{name}'] = (a.candidate / name).read_bytes()
    for p in sorted(edited - set(canon)):            # GPT's additions (DISTRIBUTION-SCOPE.txt)
        if (OVERRIDES / p).is_file():
            final[p] = (OVERRIDES / p).read_bytes()
    # First-party opt-in profile preview, generated from the current baseline.
    # Do not silently replace a file introduced by an independent build.
    for p, b in optional_preview_files().items():
        if p in final:
            problems.append(f'{p}: optional preview output collides with canonical content')
        else:
            final[p] = b
    # The Gallery as shipped: no SEST name left in its text, and every unit
    # its Encyclopedia tab lists with a shipped photograph has its picture.
    for p, b in final.items():
        if p.startswith('Gallery/') and p.rsplit('.', 1)[-1].lower() in ('txt', 'html', 'js', 'csv'):
            left = publish.leftovers(b.decode('utf-8-sig', errors='replace'))
            if left:
                problems.append(f'{p}: SEST left in the shipped Gallery: {left[:3]}')
    if 'Gallery/encyclopedia.js' in final:
        enc = publish.read_catalogue(final['Gallery/encyclopedia.js'].decode('utf-8'), 'ENCYCLOPEDIA')
        shipped = {a['asset_id'] for a in publish.read_catalogue(final['Gallery/catalogue.js'].decode('utf-8'))['assets']}
        have = {p.lower() for p in final if p.startswith('ui/profiles/')}
        lost = [u['unit_id'] for u in enc['units'] if u['asset_id'] in shipped
                and f"ui/profiles/{u['unit_id']}.png".lower() not in have]
        if lost:
            problems.append(f'{len(lost)} encyclopedia picture(s) listed in Gallery/encyclopedia.js are missing: {lost[:5]}')
    # CREDITS.txt states how many encyclopedia pictures ship: it must be the
    # edition's own count, not the canonical pack's.
    pictures = sum(1 for p in final if p.startswith('ui/profiles/') and p.lower().endswith('.png'))
    said = re.search(rb'The (\d+) encyclopedia pictures', final.get('CREDITS.txt', b''))
    if said and int(said.group(1)) != pictures:
        problems.append(f'CREDITS.txt says {int(said.group(1))} encyclopedia pictures; the edition ships {pictures}')
    if problems:
        print('\n'.join('PROBLEM ' + x for x in problems))
        return 1

    # Local recipes: GPT's set, plus any new canonical text file absent from
    # GPT's audit whose best single donor covers at least half of it.
    new_paths = sorted(p for p in final if p not in decided and p not in RENAMES.values()
                       and p.endswith('.ini') and p not in ('OPTIONAL-TEST-PROFILES.ini', 'DCM-LAND-PROFILES.ini'))
    a.output.mkdir(parents=True)
    staged = a.output / 'staged-final'
    for p, b in final.items():
        d = staged / p
        d.parent.mkdir(parents=True, exist_ok=True)
        d.write_bytes(b)
    plan_path = a.output / 'local-content-plan.json'
    args = ['--plan', str(GPT / 'local-content-plan.json'), '--canonical', str(staged),
            '--mods', str(ROOT / 'mods-source'), '--game', str(a.game), '--output', str(plan_path),
            '--report', str(a.output / 'recipe-report.json')]
    for o, n in RENAMES.items():
        args += ['--rename', f'{o}={n}']
    for p in DROPS:
        args += ['--drop', p]
    for p in new_paths:
        args += ['--new', p]
    sys.argv = ['mno_local_recipes.py'] + args
    if recipes.main():
        return 1
    plan = json.loads(plan_path.read_text(encoding='utf-8'))
    plan['required_workshop_ids'] = edition_requirements(plan)
    local = {r['path'] for r in plan['recipes']}
    receipt = a.receipt.read_bytes()
    files = [{'path': p, 'bytes': len(b), 'sha256': sha(b)} for p, b in sorted(final.items())]
    portable = [x for x in files if x['path'] not in local]
    content = a.output / 'content'
    for x in portable:
        d = content / x['path']
        d.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(staged / x['path'], d)
    shutil.rmtree(staged)
    status = 'preview-missing-overrides' if missing else 'candidate-not-published'
    manifest = {'format': 'mno-portable-distribution/1', 'status': status,
                'files': portable, 'build_receipt_sha256': sha(receipt),
                'required_workshop_ids': plan['required_workshop_ids']}
    mbytes = (json.dumps(manifest, indent=1) + '\n').encode('utf-8')
    (a.output / 'portable-distribution.json').write_bytes(mbytes)
    plan['files'] = files
    plan['portable_manifest_sha256'] = sha(mbytes)
    plan['build_receipt_sha256'] = sha(receipt)
    plan['canonical_manifest_sha256'] = sha((ROOT / 'docs/releases/20261107/upload-manifest.json').read_bytes())
    plan_path.write_text(json.dumps(plan, indent=1, ensure_ascii=False) + '\n', encoding='utf-8')
    report = {'canonical': len(canon), 'omitted': len(omit & set(canon)), 'overrides': len(edited & set(final)),
              'final': len(files), 'portable': len(portable), 'local_recipes': len(local),
              'new_recipe_candidates': new_paths, 'status': status, 'missing_overrides': missing,
              'encyclopedia_pictures_omitted': len(profiles), 'encyclopedia_pictures_restored': restored}
    (a.output / 'edition-audit.json').write_text(json.dumps(report, indent=1) + '\n', encoding='utf-8')
    print(json.dumps(report))
    return 0


if __name__ == '__main__':
    sys.exit(main())
