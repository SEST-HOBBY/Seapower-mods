"""Exercise shell runner exit status with synthetic commands, never release gates.

The fake Python/Mono executables only record arguments and return chosen statuses.
Only the gate runner's small identity-reading Python block uses real Python.
Fixture DLLs and packages are deliberately invalid: no game or compiler runs.
"""
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import unittest


ROOT = Path(__file__).resolve().parents[2]
SCRIPTS = ROOT / 'docs/mno/handoff-20261125/scripts'
BASH = shutil.which('bash') if os.name == 'posix' else None


# These tests came with GPT's recovered SOURCE-CHANGES.patch (c3107ccc), which
# did not carry the runner-script changes they exercise (SEST_R16_SCRATCH and
# the per-group exit reporting); docs/mno/handoff-20261125/scripts/gates_r16.sh
# is still the 25 Nov scratch runner. Kept, off, until those scripts are recovered.
@unittest.skip('GPT runner-script changes were not in the recovered patch')
@unittest.skipUnless(BASH, 'The POSIX runner fixtures require bash; Windows tests run separately.')
class R16RunnerTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory(prefix='mno runner fixture ')
        self.addCleanup(self.temp.cleanup)
        self.base = Path(self.temp.name)
        self.repo = self.base / 'repo with spaces'
        self.scratch = self.base / 'log directory'
        self.out = self.base / 'compiled fixture'
        self.workshop = self.base / 'workshop fixture'
        self.flat = self.base / 'flat fixture'
        self.deps = self.base / 'dependency fixture'
        self.bin = self.base / 'bin'
        for path in (self.repo, self.scratch, self.out, self.workshop, self.flat, self.deps, self.bin):
            path.mkdir(parents=True)
        self.calls = self.base / 'calls.jsonl'
        self.env = {k: v for k, v in os.environ.items() if not k.startswith('SEST_R16_')}
        self.env.update(PATH=str(self.bin) + os.pathsep + os.environ.get('PATH', ''),
                        R16_FIXTURE_CALLS=str(self.calls), R16_FIXTURE_FAIL='',
                        SEST_R16_SCRATCH=str(self.scratch), SEST_R16_LOG_LINES='4')
        fake = f'#!{sys.executable}\n' + '''import json, os, sys
from pathlib import Path
args = sys.argv[1:]
with Path(os.environ['R16_FIXTURE_CALLS']).open('a', encoding='utf-8') as stream:
    stream.write(json.dumps(args) + '\\n')
if args and args[0] == '-':
    os.execv(sys.executable, [sys.executable] + args)
failure = os.environ.get('R16_FIXTURE_FAIL', '')
if failure and failure in ' '.join(args):
    print('fixture failure: ' + failure, file=sys.stderr)
    sys.exit(7)
print('fixture command passed')
'''
        for name in ('python3', 'mono'):
            path = self.bin / name
            path.write_text(fake, encoding='utf-8')
            path.chmod(0o755)

        self.write(self.repo / 'docs/releases/20261107/upload-manifest.json', '{"file_count": 1}')
        self.write(self.repo / 'docs/releases/20261107/README-FIRST.txt',
                   'VERIFIED: all 1 canonical upload files match the release manifest.\n')
        self.write(self.repo / 'integration/dist/SEST_Integration/beta-support/SEST-Beta-Features.zip')
        for path in ('integration/runtime-fixes/SEST.RuntimeFixes.dll',
                     'integration/beta-feature-parity/tests/check_runtime_contract.py',
                     'integration/beta-anchorchain/test_source_contract.py',
                     'tools/tests/test_make_sest_weather.py', 'tools/tests/test_sea_ice_model.py',
                     'integration/campaign/test_build_pack.py',
                     'integration/campaign/test_playtest_revision.py',
                     'integration/campaign/test_red_line_pacing.py'):
            self.write(self.repo / path)
        for name in ('SEST.RuntimeFixes.dll', 'SEST.ContactsFix.dll'):
            self.write(self.out / name)
        for name in ('NativeBindingTests', 'HookTests', 'RuntimeParityTests',
                     'CatalogueRuntimeTests', 'PathTests', 'LoaderTests', 'AssemblyPolicyTests',
                     'BetaApiTests', 'CostRowsTests', 'WorldOperationsTests', 'WorldBattleFlowTests',
                     'MissionAwardsTests', 'CampaignIntelTests', 'WorldStormsTests', 'LocalWeatherTests', 'SeaIceTests',
                     'IceFeaturesTests', 'CampaignIceTests'):
            self.write(self.out / (name + '.exe'))
        self.write(self.flat / 'Seapower-Scripts.dll')
        self.write(self.workshop / '3790594162/IdentifyExpanded.dll')
        self.write(self.workshop / '3813157776/DynamicCampaignMod.dll')

    @staticmethod
    def write(path, content='fixture only\n'):
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(content, encoding='utf-8')

    def run_script(self, name, args, fail='', env=None):
        self.calls.unlink(missing_ok=True)
        settings = dict(self.env, R16_FIXTURE_FAIL=fail)
        settings.update(env or {})
        result = subprocess.run([BASH, str(SCRIPTS / name), *map(str, args)],
                                env=settings, cwd=self.base, text=True,
                                capture_output=True, timeout=30)
        calls = [json.loads(line) for line in self.calls.read_text().splitlines()] if self.calls.exists() else []
        return result, calls

    def gates(self, fail='', env=None):
        return self.run_script('gates_r16.sh', [self.repo, self.scratch], fail, env)

    def managed(self, fail='', env=None):
        return self.run_script('run-tests-r16.sh',
                               [self.out, self.repo, self.workshop, self.flat, self.deps], fail, env)

    def test_gates_success_checks_records_read_only_and_preserves_each_log(self):
        result, calls = self.gates()
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertIn(['tools/update_release_records.py', '--check'], calls)
        self.assertIn(['tools/check_release_consistency.py', '--strict', '--full-dist'], calls)
        self.assertNotIn('update_validation_r16.py', json.dumps(calls))
        self.assertTrue(list(self.scratch.glob('gates.*/*-upload-manifest.log')))
        self.assertTrue(list(self.scratch.glob('gates.*/*-release-consistency.log')))
        self.assertTrue(list(self.scratch.glob('gates.*/*campaign-tests.log')))

    def test_failed_gate_does_not_become_success_after_later_checks(self):
        result, calls = self.gates(fail='tools/check_dependencies.py')
        self.assertEqual(result.returncode, 1, result.stdout + result.stderr)
        self.assertIn('dependencies (exit 7)', result.stderr)
        self.assertTrue(any('integration/campaign/test_build_pack.py' in call for call in calls))
        self.assertNotIn('PASS: all', result.stdout)
        log = next(self.scratch.glob('gates.*/*-dependencies.log'))
        self.assertIn('fixture failure', log.read_text())

    def test_either_unittest_suite_failure_fails_runner(self):
        for failure in ('-m unittest discover', 'integration/campaign/test_build_pack.py'):
            with self.subTest(failure=failure):
                result, calls = self.gates(fail=failure)
                self.assertEqual(result.returncode, 1, result.stdout + result.stderr)
                self.assertTrue(any('integration/campaign/test_build_pack.py' in call for call in calls))

    def test_missing_package_stops_before_gate_commands(self):
        (self.repo / 'integration/dist/SEST_Integration/beta-support/SEST-Beta-Features.zip').unlink()
        result, calls = self.gates()
        self.assertEqual(result.returncode, 2)
        self.assertIn('release inputs', result.stderr)
        self.assertFalse(any(call and call[0].startswith('tools/') for call in calls))

    def test_stale_readme_count_is_not_a_pass(self):
        self.write(self.repo / 'docs/releases/20261107/README-FIRST.txt', 'VERIFIED: all 2 canonical files')
        result, _ = self.gates()
        self.assertEqual(result.returncode, 1)
        self.assertIn('README canonical count', result.stderr)

    def test_missing_test_suite_is_not_reported_as_pass(self):
        shutil.rmtree(self.repo / 'tools/tests')
        result, _ = self.gates()
        self.assertEqual(result.returncode, 1)
        self.assertIn('test-suite-inputs (exit 2)', result.stderr)
        self.assertNotIn('PASS tools-tests', result.stdout)

    def test_managed_success_preserves_arguments_with_spaces(self):
        result, calls = self.managed()
        self.assertEqual(result.returncode, 0, result.stderr)
        native = next(call for call in calls if call and call[0].endswith('NativeBindingTests.exe'))
        self.assertEqual(native, [str(self.out / 'NativeBindingTests.exe'), str(self.flat),
                                  str(self.out / 'SEST.RuntimeFixes.dll'), str(self.workshop)])
        self.assertIn('full candidate and repair suite', result.stdout)

    def test_first_and_last_managed_failures_propagate(self):
        for failure in ('NativeBindingTests.exe', 'CampaignIceTests.exe'):
            with self.subTest(failure=failure):
                result, calls = self.managed(fail=failure)
                self.assertEqual(result.returncode, 1, result.stdout + result.stderr)
                self.assertTrue(any(call and call[0].endswith('CampaignIceTests.exe') for call in calls))
                self.assertIn('(exit 7)', result.stderr)
                self.assertNotIn('PASS: all', result.stdout)

    def test_managed_python_group_failure_propagates(self):
        result, _ = self.managed(fail='test_make_sest_weather.py')
        self.assertEqual(result.returncode, 1)
        self.assertIn('storm-sidecar-builder (exit 7)', result.stderr)

    def test_missing_executable_fails_before_any_group_runs(self):
        (self.out / 'NativeBindingTests.exe').unlink()
        result, calls = self.managed()
        self.assertEqual(result.returncode, 2)
        self.assertIn('NativeBindingTests.exe', result.stderr)
        self.assertEqual(calls, [])

    def test_original_two_argument_usage_accepts_reference_environment(self):
        result, _ = self.run_script('run-tests-r16.sh', [self.out, self.repo], env={
            'SEST_R16_WORKSHOP_REFERENCES': str(self.workshop),
            'SEST_R16_FLAT_REFERENCES': str(self.flat),
            'SEST_R16_DEPENDENCIES': str(self.deps),
        })
        self.assertEqual(result.returncode, 0, result.stderr)

    def test_missing_reference_directory_fails_before_any_group_runs(self):
        shutil.rmtree(self.flat)
        result, calls = self.managed()
        self.assertEqual(result.returncode, 2)
        self.assertIn('Missing flat directory', result.stderr)
        self.assertEqual(calls, [])

    def test_log_limit_must_not_hide_failures(self):
        for runner in (self.gates, self.managed):
            with self.subTest(runner=runner.__name__):
                result, calls = runner(env={'SEST_R16_LOG_LINES': 'invalid'})
                self.assertEqual(result.returncode, 2)
                self.assertIn('positive integer', result.stderr)
                self.assertEqual(calls, [])


if __name__ == '__main__':
    unittest.main()
