"""Check the R4 source snapshot and optionally the original publisher payload."""
import argparse
import hashlib
import json
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--payload', type=Path, help='Original R4 update folder, before Steam measures Wasp')
    args = parser.parse_args()
    manifest = json.loads((HERE / 'update.json').read_bytes())
    receipt = json.loads((HERE / 'build-receipt.json').read_bytes())
    errors = []

    def check(path, expected):
        if not path.is_file() or hashlib.sha256(path.read_bytes()).hexdigest() != expected:
            errors.append(str(path))

    for name, sha in receipt['source_files'].items():
        check(ROOT / name, sha)
    for entry in manifest['files']:
        name, digest = entry['path'], entry['sha256']
        if args.payload:
            check(args.payload / name, digest)
        if name.startswith('plugins/') and name.endswith('.dll'):
            if receipt['files'][Path(name).name] != digest:
                errors.append(name)
        elif name == 'vessels/usn_lhd_wasp.ini' or name.endswith('.bin'):
            continue  # the vessel and land grids come from the verified Workshop item
        elif name in ('Gallery/gallery.js', 'Gallery/gallery.html', 'Gallery/README.txt', 'Open MNO Encyclopedia.cmd'):
            check(ROOT / 'integration/dist/SEST_Integration' / name, digest)
        else:
            check(HERE / 'update' / name, digest)
    if errors:
        raise SystemExit('Missing or changed files\n' + '\n'.join(errors))
    print(len(receipt['source_files']), 'source hashes match. Tracked release files match. Provide --payload for the complete 30-file check.')
    if args.payload:
        print(len(manifest['files']), 'original R4 payload files verified.')


if __name__ == '__main__':
    main()
