import contextlib
import io
import json
import unittest

from pathlib import Path
import sys

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "docs/releases/1.2.2"))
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
                data = rebuild.campaign(rebuild.DIST / key, recipe)
                self.assertEqual(data, (rebuild.HERE / 'update' / key).read_bytes())
                rebuild.check(data, self.files[key], key)
                with self.assertRaises(ValueError):
                    rebuild.campaign(rebuild.DIST / key, dict(recipe, base='0'*64))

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

    def test_inherited_drift(self):
        previous = self.rows.copy()
        self.rows['credits.txt'] = {'sha256': 'b'*64}
        self.assertEqual(self.audit(), 0)
        self.assertEqual(self.audit(previous), 1)


if __name__ == '__main__':
    unittest.main()
