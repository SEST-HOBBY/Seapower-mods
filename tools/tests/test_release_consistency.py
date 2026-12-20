"""Isolated R16 fixtures; no live checkout changes, no game or network."""
import contextlib
import importlib.util
import io
import json
import tempfile
import unittest
import zipfile
from pathlib import Path

SPEC = importlib.util.spec_from_file_location('release_consistency', Path(__file__).resolve().parents[1] / 'check_release_consistency.py')
C = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(C)
REV = 'R16-20261125-sea-power-093-261130-d3efd98f'
GAME = 'd3efd98f' + '0' * 56
DCM = 'b816459d' + '0' * 56
CAPTURE = 'SEST-Workshop-Capture-20261129-144328.zip'  # synthetic seconds
OLD_CAPTURE = 'SEST-Workshop-Capture-20261124-235336.zip'
NAMES = ['AnchorChain.dll', 'SEST.BetaSafeBootstrap.dll', C.RUNTIME, C.UI, 'SEST.IdentifyDataPaths.dll']


class Fixture:
    def __init__(self, root):
        self.root = root
        self.release = root / C.RELEASE
        self.dist = root / C.DIST
        self.candidate = root / C.PARITY / 'candidates/R16-20261125'
        self.support_dir = self.dist / 'beta-support'
        for n in NAMES:
            self.write(self.candidate / n, ('beta:' + n).encode())
        self.files = {n: C.file_digest(self.candidate / n) for n in NAMES}
        self.receipt = {'candidate_revision': REV, 'target_game_sha256': GAME, 'files': self.files}
        self.validation = {'status': 'managed-and-fixture-checks-passed-needs-pc-gameplay', 'tested_files': self.files.copy(), 'limitations': ['No Unity/game launch'], 'results': [{'name': 'paired-runtime-images', 'exit_code': 0}, {'name': 'world-battle-briefing', 'exit_code': 0}]}
        self.record(self.candidate / 'build-receipt.json', self.receipt)
        self.record(self.candidate / 'validation.json', self.validation)
        self.world = {'name': 'Global Command Operations (GCO)', 'bases': [1,2], 'forces': [1,2,3], 'patrols': [1], 'catalogue': [1,2,3,4], 'ranks': {'blue': [1,2], 'red': [1,2]}}
        self.record(self.dist / C.WORLD, self.world)
        for n in (C.RUNTIME, C.UI):
            self.write(self.dist / 'plugins' / n, ('original:' + n).encode())
        self.package()
        self.upload = {'release_revision':'R16', 'world_scenario':self.world['name'], 'world_bases':2, 'command_stages':2, 'workshop_item_id':'3812461539', 'beta_runtime_version':'1.8.0', 'beta_ui_version':'1.6.0', 'runtime_sha256':C.file_digest(self.dist/'plugins'/C.RUNTIME), 'ui_sha256':C.file_digest(self.dist/'plugins'/C.UI), 'source_capture':CAPTURE, 'source_capture_date':'2026-11-29', 'code_follow_up_capture':'Dynamic Campaign Mod 1.0.4 bridged onto the 261123 map'}
        self.refresh()
        self.summary = {'revision':REV, 'target_game_sha256':GAME, 'beta_package_sha256':self.support['archive_sha256'], 'managed_and_installer':self.validation, 'canonical_upload':{'file_count':self.upload['file_count']}, 'runtime_version':'1.8.0', 'ui_version':'1.6.0', 'world':{'name':self.world['name'], 'bases':2,'forces':3,'patrols':1,'catalogue':4,'command_stages':2}, 'r16_active':{'revision':REV,'verify_py':C.groups(self.validation),'package':'beta-support/SEST-Beta-Features.zip '+self.support['archive_sha256'],'canonical_upload':f"{self.upload['file_count']} files match the manifest",'dynamic_campaign_mod':'1.0.4 (b816459d)'}}
        self.save_summary()
        self.guide()
        self.write(root / C.PARITY / 'README.md', f'Dynamic Campaign Mod now reports 1.0.4 (1.0.4+abcdef), with SHA-256 `{DCM}`.\n'.encode())
        self.record(root / 'data/dcm-images.json', {'format': 1, 'images': [{'version': '1.0.4', 'sha256': DCM}, {'version': '1.0.5', 'sha256': 'c6b7b7b1' + '0' * 56}]})

    @staticmethod
    def write(path, data):
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(data)

    def record(self, path, obj):
        self.write(path, (json.dumps(obj, sort_keys=True)+'\n').encode())

    def package(self, extra=None):
        self.support_dir.mkdir(parents=True, exist_ok=True)
        payload = {'payload/'+n:(self.candidate/n).read_bytes() for n in NAMES}
        payload.update({'payload/build-receipt.json':(self.candidate/'build-receipt.json').read_bytes(),'VALIDATION.json':(self.candidate/'validation.json').read_bytes()})
        if extra:
            payload.update(extra)
        archive = self.support_dir / 'SEST-Beta-Features.zip'
        with zipfile.ZipFile(archive, 'w') as z:
            for n,b in payload.items(): z.writestr(n,b)
        self.support = {'revision':REV,'target_game_sha256':GAME,'workshop_item_id':'3812461539','archive':archive.name,'archive_sha256':C.file_digest(archive),'files':{n:C.digest(b) for n,b in payload.items()}}
        self.record(self.support_dir / 'manifest.json', self.support)
        for path in ('integration/campaign/setup/beta-support','integration/campaign/SEST_Campaign/beta-support'):
            for n in (archive.name,'manifest.json'):
                self.write(self.root / path / n,(self.support_dir / n).read_bytes())

    def refresh(self):
        files = []
        for p in sorted(self.dist.rglob('*')):
            if p.is_file(): files.append({'path':p.relative_to(self.dist).as_posix(),'bytes':p.stat().st_size,'sha256':C.file_digest(p)})
        self.upload.update(files=files,file_count=len(files))
        self.save_upload()

    def save_upload(self): self.record(self.release/'upload-manifest.json',self.upload)
    def save_summary(self): self.record(self.release/'validation.json',self.summary)
    def guide(self, count=None):
        if count is None: count = self.upload['file_count']
        self.write(self.release/'README-FIRST.txt', f'MNO\nR16 - 29 November 2026 - Workshop data from the 29 Nov 14:43 capture\nGame target: Sea Power 0.9.3 Build 261130 public beta. Dynamic Campaign Mod 1.0.4.\nWHAT IS NEW\nVERIFIED: all {count} canonical upload files match the release manifest.\n'.encode())

    def state(self): return {p.relative_to(self.root).as_posix():C.file_digest(p) for p in self.root.rglob('*') if p.is_file()}


class ReleaseConsistency(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name)
        self.f = Fixture(self.root)

    def result(self, **kwargs): return C.audit(self.root, **kwargs)
    def codes(self, **kwargs): return {x['code'] for x in self.result(**kwargs).findings}

    def test_clean_strict(self):
        a = self.result(full_dist=True,expected_capture=CAPTURE)
        self.assertEqual(a.findings, [])
        self.assertEqual(a.exit_code(True),0)
        self.assertFalse(a.facts['gameplay_acceptance_evaluated'])

    def test_workshop_id_follows_the_edition(self):
        self.f.upload['workshop_item_id'] = '3849057685'
        self.f.save_upload()
        self.assertIn('ITEM_ID', self.codes())  # Installer still included.
        self.f.record(self.root / 'integration/edition/gpt-20261130/content-audit.json',
                      {'files': [{'path': 'beta-support/SEST-Beta-Features.zip', 'action': 'omit'}]})
        self.f.record(self.root / 'data/workshop-watch.json', {'mno_item': '3849057685'})
        self.assertEqual(self.result().findings, [])
        self.f.upload['workshop_item_id'] = '3812461539'
        self.f.save_upload()
        self.assertIn('ITEM_ID', self.codes())

    def test_read_only(self):
        before=self.f.state(); self.result(full_dist=True); self.assertEqual(before,self.f.state())

    def test_original_hash_is_not_beta_hash(self):
        self.assertNotEqual(self.f.upload['runtime_sha256'],self.f.files[C.RUNTIME])
        self.assertEqual(self.result().findings,[])

    def test_incorrectly_replacing_original_hash_fails(self):
        self.f.upload['runtime_sha256']=self.f.files[C.RUNTIME]; self.f.save_upload()
        self.assertIn('ORIGINAL_PLUGIN_METADATA',self.codes()); self.assertEqual(self.result().exit_code(),2)

    def test_stale_summary_is_advisory(self):
        self.f.summary['beta_package_sha256']='a'*64
        self.f.summary['canonical_upload']['file_count']=4623
        self.f.summary['world']['catalogue']=1668
        self.f.summary['managed_and_installer']=dict(self.f.validation,tested_files={C.RUNTIME:'b'*64},results=[{'name':'old','exit_code':0}])
        self.f.save_summary()
        a=self.result(); self.assertTrue({'RELEASE_ARCHIVE','RELEASE_CANONICAL_COUNT','WORLD_COUNT','RELEASE_TESTED_FILES','RELEASE_TEST_GROUPS'} <= {x['code'] for x in a.findings})
        self.assertEqual(a.exit_code(),0); self.assertEqual(a.exit_code(True),1)

    def test_stale_capture_and_dcm(self):
        self.f.upload.update(source_capture=OLD_CAPTURE,source_capture_date='2026-11-24',code_follow_up_capture='Dynamic Campaign Mod 1.0.2')
        self.f.save_upload(); self.f.summary['r16_active']['dynamic_campaign_mod']='1.0.2 (18a2416e)'; self.f.save_summary()
        self.assertTrue({'CAPTURE_CLAIMS','CAPTURE_DATE','DCM_VERSION'} <= self.codes())
        self.assertIn('CAPTURE_NAME',self.codes(expected_capture=CAPTURE))
        self.assertEqual(self.result().exit_code(),0)

    def test_documented_dcm_must_be_a_reviewed_image(self):
        self.f.write(self.f.root / C.PARITY / 'README.md', ('Dynamic Campaign Mod now reports 1.0.4 (1.0.4+abcdef), with SHA-256 `' + 'd' * 64 + '`.\n').encode())
        self.assertIn('DCM_PIN', self.codes())
        (self.f.root / 'data/dcm-images.json').unlink()
        self.assertIn('DCM_PIN', self.codes())

    def test_old_history_is_not_a_current_error(self):
        self.f.summary['r15_historical']={'runtime':'old','catalogue':1668,'status':'old'}; self.f.save_summary()
        self.assertEqual(self.result().findings,[])

    def test_guide_count(self):
        self.f.guide(99); self.assertIn('GUIDE_COUNT',self.codes())

    def test_candidate_bytes_changed(self):
        self.f.write(self.f.candidate/C.RUNTIME,b'wrong'); self.assertIn('CANDIDATE_HASH',self.codes())

    def test_candidate_failed_group(self):
        self.f.validation['results'][0]['exit_code']=1; self.f.record(self.f.candidate/'validation.json',self.f.validation)
        self.assertIn('CANDIDATE_FAILED_GROUPS',self.codes())

    def test_candidate_validation_wrong_payload(self):
        self.f.validation['tested_files']={C.RUNTIME:'b'*64}; self.f.record(self.f.candidate/'validation.json',self.f.validation)
        self.assertIn('CANDIDATE_TESTED_FILES',self.codes())

    def test_archive_corruption(self):
        path=self.f.support_dir/'SEST-Beta-Features.zip'; path.write_bytes(path.read_bytes()+b'junk')
        self.assertIn('ARCHIVE_HASH',self.codes())

    def test_archive_traversal(self):
        self.f.package({'../wrong':b'bad'}); self.f.refresh()
        self.assertIn('INVALID_EVIDENCE',self.codes())

    def test_archive_member_not_in_support_manifest(self):
        self.f.package({'extra.txt':b'extra'}); del self.f.support['files']['extra.txt']; self.f.record(self.f.support_dir/'manifest.json',self.f.support); self.f.refresh()
        self.assertIn('ARCHIVE_MEMBERS',self.codes())

    def test_archive_record_differs(self):
        self.f.package({'VALIDATION.json':b'{"wrong":true}'}); self.f.refresh(); self.assertIn('ARCHIVE_RECORD_MISMATCH',self.codes())

    def test_wrong_mirror(self):
        self.f.write(self.root/'integration/campaign/setup/beta-support/manifest.json',b'{}'); self.assertIn('SUPPORT_MIRROR_HASH',self.codes())

    def test_duplicate_manifest_entry(self):
        self.f.upload['files'].append(self.f.upload['files'][0]); self.f.save_upload(); self.assertIn('INVALID_EVIDENCE',self.codes())

    def test_extra_dist_file_only_full_mode(self):
        self.f.write(self.f.dist/'extra.txt',b'extra'); self.assertNotIn('DIST_FILE_SET',self.codes()); self.assertIn('DIST_FILE_SET',self.codes(full_dist=True))

    def test_toolkit_receipt_and_commit(self):
        toolkit=self.root/'toolkit'; commit='a'*40
        self.f.record(toolkit/'SOURCE-RECEIPT.json', {'beta_revision':REV,'beta_package_sha256':self.f.support['archive_sha256'],'target_game_sha256':GAME,'canonical_files':self.f.upload['file_count'],'beta_files':self.f.files,'runtime_version':'1.8.0','ui_version':'1.6.0','release_commit':commit})
        self.assertEqual(self.result(toolkit=toolkit,expected_commit=commit).findings,[])
        self.assertIn('TOOLKIT_COMMIT',self.codes(toolkit=toolkit,expected_commit='b'*40))

    def test_missing_input(self):
        (self.f.candidate/'build-receipt.json').unlink(); self.assertIn('INVALID_EVIDENCE',self.codes())

    def test_unsupported_release(self):
        self.f.upload['release_revision']='R15'; self.f.save_upload()
        a=self.result(); self.assertTrue(a.skipped); self.assertEqual(a.exit_code(),0); self.assertEqual(a.exit_code(True),1)

    def test_cli_json(self):
        out=io.StringIO()
        with contextlib.redirect_stdout(out): self.assertEqual(C.main(['--root',str(self.root),'--json','--strict']),0)
        self.assertEqual(json.loads(out.getvalue())['errors'],0)

    def test_duplicate_json_key(self):
        self.f.write(self.f.release/'validation.json',b'{"revision":1,"revision":2}')
        self.assertIn('INVALID_EVIDENCE',self.codes())


if __name__=='__main__': unittest.main()
