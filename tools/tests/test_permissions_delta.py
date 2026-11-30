"""Fixture-only tests for the advisory permissions delta."""
import hashlib
import importlib.util
from pathlib import Path
import unittest

spec = importlib.util.spec_from_file_location('permissions_delta', Path(__file__).resolve().parents[1] / 'permissions_delta.py')
m = importlib.util.module_from_spec(spec)
spec.loader.exec_module(m)


def manifest(**files):
    return {'file_count': len(files), 'files': [dict(path=p, bytes=len(b), sha256=hashlib.sha256(b).hexdigest()) for p, b in files.items()]}


def row(p):
    return dict(shipped_path=p, author_group='a', workshop_id='123', author_source='source', **{'class': 'close adaptation'})


class DeltaTests(unittest.TestCase):
    def test_delta_and_author_totals(self):
        r = m.audit(manifest(a=b'a', b=b'b', c=b'c', d=b'd'), manifest(a=b'a', b=b'B', d=b'd', e=b'e'), [row('a'), row('b'), row('c')])
        self.assertEqual(r['counts'], dict(added=1, removed=1, changed=1, unchanged=2))
        self.assertEqual(r['inventory_states'], dict(changed=1, removed=1, unchanged=1))
        self.assertEqual(r['authors']['a'], r['inventory_states'])
        self.assertEqual(r['added'][0]['path'], 'e')
        self.assertFalse(r['added'][0]['in_baseline_inventory'])
    def test_unmatched_inventory_is_not_silently_accepted(self):
        r = m.audit(manifest(a=b'a'), manifest(a=b'a'), [row('x')])
        self.assertEqual(r['inventory_states'], {'baseline_missing': 1})
    def test_non_inventory_changes_remain_visible(self):
        r = m.audit(manifest(a=b'a', z=b'z'), manifest(a=b'a', z=b'Z'), [row('a')])
        self.assertFalse(r['changed'][0]['in_baseline_inventory'])
    def test_count_mismatch(self):
        d = manifest(a=b'a'); d['file_count'] = 2
        with self.assertRaises(ValueError): m.manifest_index(d)
    def test_case_collision(self):
        with self.assertRaises(ValueError): m.manifest_index(manifest(a=b'a', A=b'A'))
    def test_unsafe_paths(self):
        for p in ('../a', '/a', 'C:/a', 'a\\b', 'a//b', 'a/./b'):
            with self.subTest(p=p), self.assertRaises(ValueError): m.manifest_index(manifest(**{p:b'a'}))
    def test_bad_hash(self):
        d = manifest(a=b'a'); d['files'][0]['sha256'] = 'bad'
        with self.assertRaises(ValueError): m.manifest_index(d)
    def test_csv_bom_quoted_fields(self):
        rows=m.inventory_rows('\ufeffshipped_path,author_group,workshop_id,class,author_source\r\na,"A, B",123,close adaptation,source\r\n')
        self.assertEqual(rows[0]['author_group'], 'A, B')
    def test_duplicate_inventory(self):
        with self.assertRaises(ValueError): m.inventory_rows('shipped_path,author_group,workshop_id,class,author_source\na,A,1,close,x\nA,B,2,close,y\n')
    def test_bad_baseline(self):
        with self.assertRaises(ValueError): m.git_read(Path('.'), 'HEAD', 'x')

if __name__ == '__main__': unittest.main()
