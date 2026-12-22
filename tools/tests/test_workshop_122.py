import contextlib
import io
import json
import re
import unittest
from tempfile import TemporaryDirectory

from pathlib import Path
import sys

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "docs/releases/1.2.2"))
import audit_inherited
import compare_install
import rebuild
sys.path.pop(0)


class ReleaseTests(unittest.TestCase):
    def setUp(self):
        manifest = json.loads((rebuild.HERE / 'update.json').read_bytes())
        self.files = {x['path']: x['sha256'] for x in manifest['files']}
        self.rows = {key.casefold(): {'sha256': self.files.get(key, 'a' * 64)}
                     for key in set(manifest['known']) | self.files.keys()}

    def audit(self, reference=None):
        with contextlib.redirect_stdout(io.StringIO()):
            return compare_install.audit(self.rows, reference)

    def test_campaign_bytes(self):
        recipes = json.loads((rebuild.HERE / 'campaign-edits.json').read_bytes())
        self.assertEqual(len(recipes), 4)
        for key, recipe in recipes.items():
            with self.subTest(key=key):
                data = rebuild.campaign(rebuild.BASE / key, recipe)
                self.assertEqual(data, (rebuild.HERE / 'update' / key).read_bytes())
                rebuild.check(data, self.files[key], key)
                with self.assertRaises(ValueError):
                    rebuild.campaign(rebuild.BASE / key, dict(recipe, base='0'*64))

    def test_published_profiles(self):
        root = rebuild.HERE / 'update'
        def read(name):
            return (root / name).read_text(encoding='utf-8-sig')

        def profile(text):
            rows = re.findall(r'^Mod(\d+)Directory=(\d+)$', text, re.M)
            self.assertEqual([int(i) for i, _ in rows], list(range(1, len(rows)+1)))
            self.assertIn(f'NumberOfModFiles={len(rows)}\n', text)
            return [item for _, item in rows]

        standard = profile(read('LOAD-ORDER.txt'))
        self.assertEqual(standard[:2], ['3857664985', '3849057685'])
        required = re.findall(r'^(\d{10})\s+', read('REQUIRED-MODS.txt'), re.M)
        self.assertEqual(len(set(required)), 227)
        self.assertCountEqual(standard[2:], required)
        _, land, restore = read('DCM-LAND-PROFILES.ini').split('[LoadOrderProfile_')
        self.assertEqual(profile(land), standard + ['3847479552', '3849094699'])
        self.assertEqual(profile(restore), standard)

    def test_inventory(self):
        self.assertEqual(len(self.rows), 5893)
        self.assertEqual(self.audit(), 0)
        self.rows['gallery/gallery_v9.js'] = {'sha256': 'b'*64}
        self.assertEqual(self.audit(), 1)
        del self.rows['gallery/gallery_v9.js'], self.rows['gallery/gallery.js']
        self.assertEqual(self.audit(), 1)

    def test_measured_exception_is_scoped(self):
        self.rows[rebuild.WASP] = {'sha256': 'b'*64, 'normalized': compare_install.MEASURED}
        self.assertEqual(self.audit(), 0)
        self.rows['gallery/gallery.js'] = self.rows[rebuild.WASP]
        self.assertEqual(self.audit(), 1)

    def test_inherited_plan(self):
        manifest = json.loads((rebuild.HERE / 'update.json').read_bytes())
        plan = {'format': 'mno-local-content-plan/1',
                'files': [{'path': key, 'sha256': 'a'*64} for key in manifest['known']
                          if key not in self.files]}
        with TemporaryDirectory() as folder:
            root = Path(folder)
            (root / '_info.ini').touch()
            rows = dict(audit_inherited.compare(plan, root, self.rows))
            self.assertEqual(len(rows), 5863)
            self.assertEqual(set(rows.values()), {'matches plan'})
            self.assertNotIn(rebuild.WASP, rows)
            plan['files'].pop()
            with self.assertRaises(ValueError):
                list(audit_inherited.compare(plan, root, self.rows))

    def test_inherited_drift(self):
        previous = self.rows.copy()
        self.rows['credits.txt'] = {'sha256': 'b'*64}
        self.assertEqual(self.audit(), 0)
        self.assertEqual(self.audit(previous), 1)


if __name__ == '__main__':
    unittest.main()
