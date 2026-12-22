"""Write the three GCO campaign definitions of MNO 1.2.3 from the published 1.2.2 ones.

    python3 docs/releases/1.2.3/campaigns.py --check
    python3 docs/releases/1.2.3/campaigns.py --out NEW_FOLDER

1.2.3 changes one thing in them: a purchase-list unit the default public game
build does not have is left out (campaigns.json, drop_units). Dynamic Campaign
Mod checks every non-ground catalogue unit when a campaign starts and refuses
the whole campaign ("this game has no ...") when the game lacks one.

The source is the frozen 1.2.2 copy in ../1.2.2/update, not the world builder's
output: the builders still write the 1.2 world. Each file is checked against
the SHA-256 of the published 1.2.2 file before the edit and against the
recorded result after it. Nothing is installed or published.
"""
import argparse
import hashlib
import json
from pathlib import Path

HERE = Path(__file__).resolve().parent
BASE = HERE.parent / '1.2.2' / 'update'


def recipe():
    return json.loads((HERE / 'campaigns.json').read_bytes())


def uses(node, unit, path=''):
    """Every place a campaign still names the unit, as key or inside a value."""
    if isinstance(node, dict):
        for key, value in node.items():
            if unit in key:
                yield f'{path}/{key}'
            yield from uses(value, unit, f'{path}/{key}')
    elif isinstance(node, list):
        for index, value in enumerate(node):
            yield from uses(value, unit, f'{path}/{index}')
    elif isinstance(node, str) and unit in node:
        yield path


def fixed(source, base, drop):
    """The 1.2.3 bytes of one published 1.2.2 campaign.json."""
    if hashlib.sha256(source).hexdigest() != base:
        raise ValueError('not the published 1.2.2 campaign: rebase campaigns.json before editing')
    data = json.loads(source)
    for unit in drop:
        entries = [i for i, entry in enumerate(data['catalogue']) if entry['unit'] == unit]
        if len(entries) != 1 or unit not in data['values']:
            raise ValueError(f'{unit}: expected one catalogue entry and one value')
        del data['catalogue'][entries[0]]
        del data['values'][unit]
        # A unit a force, yard or wing still names would fail later, in play.
        left = list(uses(data, unit))
        if left:
            raise ValueError(f'{unit} is still used at {left[0]}: replace it there first')
    return json.dumps(data, indent=2).encode()


def build(name):
    rules = recipe()
    entry = rules['campaigns'][name]
    data = fixed((BASE / name).read_bytes(), entry['base'], rules['drop_units'])
    if hashlib.sha256(data).hexdigest() != entry['sha256']:
        raise ValueError(f'Unexpected SHA-256 for {name}')
    return data


def main():
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    group = parser.add_mutually_exclusive_group(required=True)
    group.add_argument('--check', action='store_true', help='rebuild in memory and compare the hashes')
    group.add_argument('--out', type=Path, help='a new folder outside the checkout for the three files')
    args = parser.parse_args()
    files = {name: build(name) for name in recipe()['campaigns']}
    if args.out:
        if args.out.exists() or args.out.is_symlink():
            raise FileExistsError(args.out)
        if args.out.resolve().is_relative_to(HERE.parents[2]):
            raise ValueError('Use a new output folder outside the checkout')
        for name, data in files.items():
            target = args.out / name
            target.parent.mkdir(parents=True)
            target.write_bytes(data)
    for name, data in files.items():
        print(hashlib.sha256(data).hexdigest(), name)
    print(f'PASS: {len(files)} campaign definitions' + (f' written to {args.out}' if args.out else ' match campaigns.json'))


if __name__ == '__main__':
    main()
