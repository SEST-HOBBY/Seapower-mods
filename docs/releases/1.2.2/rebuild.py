"""Reconstruct the 30 original Workshop update files without touching an installation."""
import argparse
import hashlib
import json
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
DIST = ROOT / 'integration/dist/SEST_Integration'
# The 1.2 campaign files the recipes start from (base/README.txt).
BASE = HERE / 'base'
WASP = 'vessels/usn_lhd_wasp.ini'
GALLERY = {'Gallery/gallery.js', 'Gallery/gallery.html', 'Gallery/README.txt',
           'Open MNO Encyclopedia.cmd'}


def check(data, digest, label):
    if hashlib.sha256(data).hexdigest() != digest:
        raise ValueError(f'Unexpected SHA-256 for {label}')


def campaign(source, recipe):
    data = json.loads(source.read_bytes())
    check(json.dumps(data, sort_keys=True).encode(), recipe['base'], source)
    for operation in recipe['edits']:
        path, *args = operation
        target = data
        if len(args) == 1:
            for key in path[:-1]:
                target = target[key]
            target[path[-1]] = args[0]
        else:
            # Splices for each array run backwards, retaining the original indices.
            for key in path:
                target = target[key]
            start, end, values = args
            target[start:end] = values
    if source.name == "sest_operations.json":
        geo = data["geography"]
        geo["terrain_validation"] = geo.pop("terrain_validation")
    suffix = '\n' if source.name == 'sest_operations.json' else ''
    return (json.dumps(data, indent=2) + suffix).encode()


def wasp(source):
    body = source.read_text(encoding='utf-8-sig').partition('[Measured]')[0].rstrip() + '\n'
    anchor = '\nAmmunition=usn_mk214_chaff\n#Effects\n'
    if body.count(anchor) != 2:
        raise ValueError('Expected two Navy 690 chaff launchers')
    flag = 'ReloadableWithoutMagazine=True  // SEST RAS: without this a launcher with no magazine can never be reloaded'
    return body.replace(anchor, anchor.replace('#Effects', flag + '\n#Effects')).encode()


def rebuild(args):
    manifest = json.loads((HERE / 'update.json').read_bytes())
    recipes = json.loads((HERE / 'campaign-edits.json').read_bytes())
    digests = {entry['path']: entry['sha256'] for entry in manifest['files']}
    if len(digests) != 30 or set(recipes) != {k for k in digests if k.endswith('.json')}:
        raise ValueError('Incomplete R4 manifest or campaign recipes')
    subprocess.run([sys.executable, str(HERE / 'verify_release.py')], check=True)
    if args.out.exists() or args.out.is_symlink():
        raise FileExistsError(args.out)
    for root in (args.workshop, args.grids, args.plugins, ROOT):
        if args.out.resolve().is_relative_to(root.resolve()):
            raise ValueError('Use a new output outside the checkout and all inputs')
    with tempfile.TemporaryDirectory(dir=args.out.parent) as tmp:
        stage = Path(tmp) / 'update'
        for name, digest in digests.items():
            if name == 'Gallery/specs.js':
                continue
            if name in recipes:
                data = campaign(BASE / name, recipes[name])
            elif name == WASP:
                data = wasp(args.workshop / '3390330875' / name)
            elif name.endswith('.bin'):
                data = (args.grids / name).read_bytes()
            elif name.endswith('.dll'):
                data = (args.plugins / Path(name).name).read_bytes()
            elif name in GALLERY:
                data = (DIST / name).read_bytes()
            else:
                data = (HERE / 'update' / name).read_bytes()
            check(data, digest, name)
            dest = stage / name
            dest.parent.mkdir(parents=True, exist_ok=True)
            dest.write_bytes(data)
        merged = Path(tmp) / 'merged'
        item = args.workshop / '3849057685'
        if not item.is_dir():
            raise FileNotFoundError(item)
        for name in manifest['known']:
            if name not in digests and name.lower().endswith(('.ini', '.json', '.txt')) and (item / name).is_file():
                (merged / name).parent.mkdir(parents=True, exist_ok=True)
                shutil.copyfile(item / name, merged / name)
        shutil.copytree(stage, merged, dirs_exist_ok=True)
        subprocess.run([sys.executable, str(ROOT / 'tools/build_release_gallery.py'),
                        str(merged), str(args.workshop), '--out', str(stage / 'Gallery/specs.js')], check=True)
        subprocess.run([sys.executable, str(HERE / 'verify_release.py'), '--payload', str(stage)], check=True)
        stage.rename(args.out)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ('workshop', 'plugins', 'grids', 'out'):
        parser.add_argument('--' + name, type=Path, required=True)
    rebuild(parser.parse_args())
