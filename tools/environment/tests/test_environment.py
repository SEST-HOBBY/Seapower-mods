"""Synthetic fixtures only. No NOAA or NSIDC data is redistributed in these tests."""
import csv
import contextlib
import hashlib
import importlib.util
import io
import json
import struct
import sys
import tempfile
import unittest
import zipfile
from pathlib import Path

HERE = Path(__file__).resolve().parents[1]
spec = importlib.util.spec_from_file_location('environment', HERE / 'environment.py')
e = importlib.util.module_from_spec(spec)
spec.loader.exec_module(e)


class TestStorms(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.root = Path(self.tmp.name)
        self.csv = self.root / 'fixture.csv'

    def record(self, data, sid='2024001S10149', **kw):
        row = {k: '' for k in e.FIELDS}
        row.update(SID=sid, NAME='FIXTURE', BASIN='SP', ISO_TIME=data, TRACK_TYPE='main', USA_AGENCY='fixture',
                   USA_LAT='-20', USA_LON='179', USA_STATUS='TS', USA_WIND='50', USA_RMW='12',
                   USA_R34_NE='50', USA_R34_SE='60', USA_R34_SW='70', USA_R34_NW='40')
        row.update(kw)
        return row

    def make_csv(self, records):
        with self.csv.open('w', newline='', encoding='utf-8') as f:
            w = csv.DictWriter(f, sorted(e.FIELDS))
            w.writeheader()
            w.writerow({k: 'unit' if k != 'SID' else '' for k in e.FIELDS})
            w.writerows(records)
        return {'dataset':'IBTrACS', 'version':'v04r01', 'source_url':'https://example.invalid/synthetic',
                'accessed':'2026-11-30', 'citation':'Synthetic test fixture; not weather', 'sha256':e.file_hash(self.csv),
                'rights':{'status':'pending', 'notice':'Fixture only', 'terms_url':'https://example.invalid/terms'}}

    def points(self, **second):
        return [self.record('2024-01-01 00:00:00'), self.record('2024-01-01 06:00:00', **second)]

    def convert(self, records=None, **opts):
        rec = self.make_csv(records if records is not None else self.points())
        return e.make_weather(self.csv, rec, ['2024001S10149'], **opts)

    def test_exact_contract_fields_and_units(self):
        doc, r = self.convert()
        self.assertEqual(doc['format'], 'sest-weather/1')
        self.assertEqual(doc['storms'][0]['kind'], 'Cyclone')
        self.assertEqual(doc['storms'][0]['waypoints'][0], {'utc':'2024-01-01T00:00:00Z','lat':-20.,'lon':179.,'wind':50.,'radius':70.,'rmw':12.})
        self.assertEqual(r['output_sha256'], e.sha(e.json_bytes(doc)))
        self.assertEqual(r['data_state'], 'historical-best-track')
        self.assertNotIn('source', doc)

    def test_replay_keeps_spacing_and_original_time(self):
        doc, r = self.convert(replay_start=e.timestamp('2028-10-01T00:00Z'))
        self.assertEqual(r['data_state'], 'historical-replay')
        self.assertEqual(doc['storms'][0]['waypoints'][1]['utc'], '2028-10-01T06:00:00Z')
        self.assertEqual(r['storms'][0]['points'][1]['source_utc'], '2024-01-01T06:00:00Z')
        self.assertIn('not observation or forecast', doc['note'])

    def test_dateline_not_clamped(self):
        doc, r = self.convert(self.points(USA_LON='181'))
        self.assertEqual([p['lon'] for p in doc['storms'][0]['waypoints']], [179.,-179.])

    def test_missing_radius_strict(self):
        with self.assertRaisesRegex(e.InputError, 'missing/undefined'):
            self.convert(self.points(USA_R34_NW=''))

    def test_missing_radius_explicit_and_labelled(self):
        doc,r = self.convert(self.points(USA_R34_NW=''), fallback=120.)
        self.assertEqual(doc['storms'][0]['waypoints'][1]['radius'],120.)
        self.assertIn('not observed', r['storms'][0]['points'][1]['radius_method'])
        self.assertEqual(doc['storms'][0]['waypoints'][0]['radius'],70.)

    def test_zero_radius_fallback(self):
        doc,r = self.convert(self.points(USA_R34_NE='0',USA_R34_SE='0',USA_R34_SW='0',USA_R34_NW='0'), fallback=90.)
        self.assertEqual(doc['storms'][0]['waypoints'][1]['radius'],90.)

    def test_rmw_all_or_none(self):
        doc,r = self.convert(self.points(USA_RMW=''))
        self.assertTrue(all('rmw' not in p for p in doc['storms'][0]['waypoints']))
        self.assertIn('runtime default',r['storms'][0]['rmw_method'])

    def test_rmw_invalid_dropped(self):
        doc,r = self.convert(self.points(USA_RMW='70'))
        self.assertTrue(all('rmw' not in p for p in doc['storms'][0]['waypoints']))

    def test_missing_wind_never_invented(self):
        with self.assertRaisesRegex(e.InputError,'missing USA_WIND'):
            self.convert(self.points(USA_WIND=''), fallback=90.)

    def test_out_of_range_wind_not_clipped(self):
        with self.assertRaisesRegex(e.InputError,'wind outside'):
            self.convert(self.points(USA_WIND='186'))

    def test_latitude_limits(self):
        for lat in ('85.1','-80.1'):
            with self.subTest(lat=lat), self.assertRaisesRegex(e.InputError,'latitude outside'):
                self.convert(self.points(USA_LAT=lat))

    def test_out_of_range_radius_not_clipped(self):
        with self.assertRaisesRegex(e.InputError,'radius outside'):
            self.convert(self.points(USA_R34_SW='601'), fallback=90.)

    def test_nonfinite_values(self):
        with self.assertRaisesRegex(e.InputError,'non-finite'):
            self.convert(self.points(USA_WIND='NaN'))

    def test_excludes_provisional_and_spur(self):
        recs = self.points()+[self.record('2024-01-01 03:00:00',TRACK_TYPE='PROVISIONAL'),self.record('2024-01-01 04:00:00',TRACK_TYPE='spur')]
        doc,r = self.convert(recs)
        self.assertEqual(len(doc['storms'][0]['waypoints']),2)
        self.assertEqual(r['excluded_non_main_rows_by_sid']['2024001S10149'],2)

    def test_post_tropical_not_mislabeled(self):
        with self.assertRaisesRegex(e.InputError,'not a tropical'):
            self.convert(self.points(USA_STATUS='EX'))

    def test_duplicate_timestamp_fails(self):
        with self.assertRaisesRegex(e.InputError,'duplicate time'):
            self.convert(self.points()+[self.record('2024-01-01 00:00:00')])

    def test_long_gap_fails(self):
        with self.assertRaisesRegex(e.InputError,'gap exceeds'):
            self.convert([self.record('2024-01-01 00:00:00'),self.record('2024-01-01 12:00:00')])

    def test_window_and_sorted_rows(self):
        rows = self.points()[::-1]+[self.record('2024-01-01 12:00:00',USA_STATUS='EX')]
        doc,r = self.convert(rows, end=e.timestamp('2024-01-01T06:00Z'))
        self.assertEqual(doc['storms'][0]['waypoints'][0]['utc'],'2024-01-01T00:00:00Z')

    def test_waypoint_cap(self):
        group = [(e.timestamp('2024-01-01T00:00Z'),{})]*65
        with self.assertRaisesRegex(e.InputError,'2..64'):
            e.convert_track('X',group)

    def test_max_storms_and_duplicate_sids(self):
        r = self.make_csv(self.points())
        for ids in (['X']*17,['X','x'],[]):
            with self.assertRaisesRegex(e.InputError,'distinct SIDs'):
                e.make_weather(self.csv,r,ids)

    def test_hash_mismatch(self):
        r = self.make_csv(self.points())
        r['sha256']='0'*64
        with self.assertRaisesRegex(e.InputError,'SHA-256 mismatch'):
            e.make_weather(self.csv,r,['2024001S10149'])

    def test_pending_rights_block_release(self):
        with self.assertRaisesRegex(e.InputError,'redistribution not approved'):
            self.convert(release=True)

    def test_approved_rights_need_evidence(self):
        r = self.make_csv(self.points()); r['rights']['status']='redistribution-approved'
        with self.assertRaisesRegex(e.InputError,'approved rights missing'):
            e.make_weather(self.csv,r,['2024001S10149'],release=True)
        r['rights'].update(reviewed_by='fixture',reviewed_on='2026-11-30',scope='synthetic tests only')
        doc,receipt=e.make_weather(self.csv,r,['2024001S10149'],release=True)
        self.assertEqual(receipt['source']['rights']['status'],'redistribution-approved')

    def test_determinism_and_no_overwrite(self):
        doc,r=self.convert(); doc2,r2=self.convert()
        self.assertEqual(e.json_bytes(doc),e.json_bytes(doc2))
        self.assertEqual(e.json_bytes(r),e.json_bytes(r2))
        out=self.root/'out'; e.write_bundle(out,doc,r)
        self.assertEqual(e.file_hash(out/'sest-weather.json'),r['output_sha256'])
        with self.assertRaisesRegex(e.InputError,'already exists'):
            e.write_bundle(out,doc,r)

    def test_validator_failure_blocks(self):
        doc,r=self.convert(); p=self.root/'validator.py'
        p.write_text('def check_bytes(data):\n    return ["fixture rejection"]\n')
        with self.assertRaisesRegex(e.InputError,'existing validator rejected'):
            e.check_existing_validator(doc,p)

    def test_validator_and_campaign_warning_receipt(self):
        doc,r=self.convert(); p=self.root/'validator.py'; c=self.root/'campaign.json'
        p.write_text('def check_bytes(data):\n    return []\ndef check_campaign(doc,campaign):\n    return ["fixture seam warning"]\n')
        c.write_text('{}')
        v=e.check_existing_validator(doc,p,c)
        self.assertEqual(v['warnings'],['fixture seam warning'])
        self.assertEqual(v['campaign_sha256'],e.file_hash(c))

    def test_unknown_basin_fails(self):
        with self.assertRaisesRegex(e.InputError,'unknown basin'):
            self.convert([self.record('2024-01-01 00:00:00',BASIN='XX'),self.record('2024-01-01 06:00:00')])

    def test_cli_creates_private_bundle(self):
        rec = self.make_csv(self.points()); source = self.root/'source.json'
        source.write_bytes(e.json_bytes(rec)); out = self.root/'bundle'
        with contextlib.redirect_stdout(io.StringIO()):
            result = e.main(['convert',str(self.csv),'--source-record',str(source),'--sid','2024001S10149',
                             '--out',str(out),'--validator',str(self.root/'absent.py')])
        self.assertEqual(result,0)
        receipt=e.read_json(out/'environment-receipt.json')
        self.assertEqual(receipt['existing_contract_check']['status'],'not-run; validator unavailable')

    def test_cli_release_requires_campaign(self):
        rec = self.make_csv(self.points()); source = self.root/'source.json';source.write_bytes(e.json_bytes(rec))
        out = self.root/'bundle'
        with contextlib.redirect_stderr(io.StringIO()) as err:
            result = e.main(['convert',str(self.csv),'--source-record',str(source),'--sid','2024001S10149',
                             '--out',str(out),'--release'])
        self.assertEqual(result,1);self.assertIn('requires a campaign',err.getvalue());self.assertFalse(out.exists())

    def test_cli_release_rejects_campaign_warning(self):
        rec = self.make_csv(self.points());rec['rights'].update(status='redistribution-approved',reviewed_by='fixture',reviewed_on='2026-11-30',scope='fixture')
        source = self.root/'source.json';source.write_bytes(e.json_bytes(rec));out=self.root/'bundle'
        v=self.root/'validator.py';v.write_text('def check_bytes(data):\n    return []\ndef check_campaign(doc,campaign):\n    return ["seam"]\n')
        c=self.root/'campaign.json';c.write_text('{}')
        with contextlib.redirect_stderr(io.StringIO()) as err:
            result=e.main(['convert',str(self.csv),'--source-record',str(source),'--sid','2024001S10149','--out',str(out),
                           '--release','--validator',str(v),'--campaign',str(c)])
        self.assertEqual(result,1);self.assertIn('resolve campaign warnings',err.getvalue());self.assertFalse(out.exists())

    def test_global_basins(self):
        recs=[]; sids=[]
        for i, basin in enumerate(e.KINDS):
            sid=f'FIXTURE-{i}'; sids.append(sid)
            recs.extend([self.record('2024-01-01 00:00:00',sid=sid,BASIN=basin),self.record('2024-01-01 06:00:00',sid=sid,BASIN=basin)])
        r=self.make_csv(recs); doc,receipt=e.make_weather(self.csv,r,sids)
        self.assertEqual(len(doc['storms']),7)
        self.assertEqual({s['kind'] for s in doc['storms']},{'Cyclone','Typhoon','Hurricane'})


class TestIce(unittest.TestCase):
    def setUp(self):
        self.tmp=tempfile.TemporaryDirectory(); self.addCleanup(self.tmp.cleanup)
        self.root=Path(self.tmp.name)
    @staticmethod
    def header(shape_type=3):
        data=bytearray(100)
        struct.pack_into('>i',data,0,9994);struct.pack_into('>i',data,24,50)
        struct.pack_into('<i',data,28,1000);struct.pack_into('<i',data,32,shape_type)
        return bytes(data)
    def month(self,pole,ym,shape_type=3):
        return f'extent_{pole}_{ym}_polyline_v4.0.shp',self.header(shape_type)
    def write_set(self,pole='N',missing=None,bad=None):
        for y in range(2016,2026):
            for m in range(1,13):
                ym=f'{y}{m:02d}'
                if ym==missing:continue
                name,raw=self.month(pole,ym,1 if ym==bad else 3)
                (self.root/name).write_bytes(raw)
    def test_complete_both_poles(self):
        for pole in ('N','S'):
            self.write_set(pole)
            report=e.ice_preflight(self.root,pole)
            self.assertEqual(len(report['months']),120)
            h=hashlib.sha256()
            for month,digest in sorted(report['months'].items()):h.update(month.encode()+bytes.fromhex(digest))
            self.assertEqual(report['builder_input_sha256'],h.hexdigest())
    def test_missing_month(self):
        self.write_set(missing='201602')
        with self.assertRaisesRegex(e.InputError,'1 monthly files missing: 201602'):
            e.ice_preflight(self.root,'N')
    def test_duplicate_month(self):
        self.write_set(); p=self.root/'dup';p.mkdir();name,raw=self.month('N','201601');(p/name).write_bytes(raw)
        with self.assertRaisesRegex(e.InputError,'duplicate ice month'):
            e.ice_preflight(self.root,'N')
    def test_wrong_shape(self):
        self.write_set(bad='201601')
        with self.assertRaisesRegex(e.InputError,'not a polyline'):
            e.ice_preflight(self.root,'N')
    def test_nested_zip(self):
        target=self.root/'outer.zip'
        with zipfile.ZipFile(target,'w') as outer:
            for y in range(2016,2026):
                for m in range(1,13):
                    name,raw=self.month('S',f'{y}{m:02d}');buf=io.BytesIO()
                    with zipfile.ZipFile(buf,'w') as inner:inner.writestr(name,raw)
                    outer.writestr('monthly/'+name.replace('.shp','.zip'),buf.getvalue())
        self.assertEqual(len(e.ice_preflight(target,'S')['months']),120)
    def test_bad_length(self):
        self.write_set(); name,raw=self.month('N','201601');(self.root/name).write_bytes(raw+b'X')
        with self.assertRaisesRegex(e.InputError,'length mismatch'):
            e.ice_preflight(self.root,'N')


if __name__ == '__main__':
    unittest.main()
