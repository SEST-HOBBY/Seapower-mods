"""Package a validated beta PC candidate without any captured reference DLLs."""
import argparse
import hashlib
import json
from pathlib import Path
import zipfile

from runtime_pairing import require_runtime_pairing

p = argparse.ArgumentParser(description=__doc__)
p.add_argument('--candidate', type=Path, required=True)
p.add_argument('--output', type=Path, required=True)
p.add_argument('--source-patch', type=Path)
p.add_argument('--repair-base', type=Path, help='Original Nov 1 candidate build-receipt.json')
p.add_argument('--repair-previous', type=Path, action='append', default=[], help='Additional reviewed candidate build-receipt.json')
a = p.parse_args()
here = Path(__file__).resolve().parent
root = here.parents[1]
candidate = a.candidate.resolve()
receipt = json.loads((candidate / 'build-receipt.json').read_text())
validation = json.loads((candidate / 'validation.json').read_text())
assert validation['status'] == 'managed-and-fixture-checks-passed-needs-pc-gameplay'
assert all(x['exit_code'] == 0 for x in validation['results'])
expected = {'AnchorChain.dll', 'SEST.BetaSafeBootstrap.dll', 'SEST.RuntimeFixes.dll',
            'SEST.ContactsFix.dll', 'SEST.IdentifyDataPaths.dll'}
assert set(receipt['files']) == expected
assert validation['tested_files'] == receipt['files'], 'Validation belongs to different payload bytes'
require_runtime_pairing(lambda name: (candidate / name).read_bytes())
for name, expected_hash in receipt['files'].items():
    assert hashlib.sha256((candidate / name).read_bytes()).hexdigest() == expected_hash, name
for name, expected_hash in receipt['source_files'].items():
    assert hashlib.sha256((root / name).read_bytes()).hexdigest() == expected_hash, 'Source changed after verification: ' + name
readme = 'MNO PRIVATE CODE / DIAGNOSTICS CANDIDATE — ' + receipt['candidate_revision'] + """

Sea Power 0.9.3 Build 261130 public beta only (Seapower-Scripts.dll d3efd98f).
This package has managed/fixture validation; PC gameplay acceptance is pending.
Publication is held. The new Rigging observer is a measurement probe; no
performance improvement is claimed.

This is source-incomplete development work. The unrecovered Claude continuation
is not included. Keep the existing Claude/source checkout intact and extract
this package into a fresh folder in Downloads, outside that checkout.

"""
if a.repair_base:
    readme += """START HERE — REPAIR THE EXISTING ENABLED CANDIDATE

Use this path for the reviewed candidate already installed on the owner's PC.
The existing restore journal must be readable and its phase must be enabled.

1. Close Sea Power and let Steam finish its downloads. Extract this ZIP into
   a fresh folder in Downloads.
2. Double-click Repair-Beta-Startup.cmd. It verifies the installed five-DLL
   candidate and current references, preserves the original restore journal
   and backups, then installs this package's code. A successful repair ends
   with "Reviewed beta code installed:" and this package's candidate revision.
3. Start Sea Power normally. An already-enabled installation does not need a
   new Stage/menu-probe/Enable sequence. Check startup and the specific feature
   under review, then quit before collecting evidence.
4. Run Capture-Repair-Results.cmd and retain its complete ZIP and any errors.
   Use the separately supplied Rigging capture/protocol for a controlled run.

If Repair stops, retain its complete message and run Capture-Repair-Results.cmd
with the game closed. Activation remains disabled on refusal. Do not run Stage
over the existing candidate, edit the journal, copy individual DLLs, or create
an enable flag to get past the check. A missing or incomplete journal needs
review before changing the installation.

This is a code repair. Campaign/data-pack installation and any future new-item
migration are separate work. Use this repair path for the diagnostic comparison.

NONSTANDARD INSTALLATION — SAME REPAIR, EXPLICIT PATHS

Open PowerShell in this extracted folder and use the already verified paths:

powershell -NoProfile -ExecutionPolicy Bypass -File .\\Repair-SEST-Beta-Startup.ps1 -Action Repair -GameRoot "<verified game folder>" -WorkshopContentRoot "<verified steamapps\\workshop\\content\\1286220 folder>"

For collection, use Repair-SEST-Beta-Startup.ps1 -Action Collect with the same
paths. For restoration, use Install-SEST-Beta.ps1 -Action Restore or
Restore-Previous-SEST.cmd, retaining those same root arguments.
If the existing installation used a custom -AppDataRoot or -PlayerDataRoot,
retain those values too so the same restore journal and player data are used.

"""
else:
    readme += """INSTALLATION PATH

This archive has no existing-candidate repair receipt. Use the fresh-install
steps below only when no candidate is installed. An existing candidate needs
the reviewed repair package and its original restore journal.

"""
readme += """FRESH INSTALLATION ONLY — NO EXISTING CANDIDATE

These steps are secondary and do not apply to the already-enabled PC candidate.
For a genuinely fresh installation with no existing candidate, close Sea Power
before each command and use the same verified game/Workshop/player/app-data
roots throughout:

1. Run 1-Stage-Beta.cmd. This verifies references and creates the original
   restore backups and journal while leaving plugins inactive.
2. Start Sea Power to the MAIN MENU, wait about ten seconds, then quit.
3. Run 2-Enable-Beta.cmd. It requires the matching successful menu probe,
   migrates local Identify data and enables the loader.
4. Start Sea Power for the agreed checks, quit, then run
   3-Capture-Test-Results.cmd.

The launchers use the standard Steam paths by default and accept explicit
-GameRoot, -WorkshopContentRoot, -PlayerDataRoot and -AppDataRoot arguments.
If Stage or Enable stops, retain the error and collect evidence; a manually
created flag is not a successful menu probe.

CHECK THIS CANDIDATE

- Confirm the intended game build and candidate revision from the logs and
  receipt. Preserve both BepInEx and Player logs, including startup failures.
- Check F11, Contacts input, Formation pop-out/return and Identify settings/audio
  before the focused scenario. Record pass, fail or not tried for each check.
- Rigging detail is off by default. With it off, startup should report
  "Rigging detail observations disabled". Use the controlled-comparison
  protocol to enable it, restart and keep the workload fixed across ABBA runs.
- Observer counts describe intercepted calls and weak managed references.
  They do not prove duplicate plugins, original-body execution or a stutter
  cause. Any overhead is part of the measurement and needs its own comparison.

DISABLE OR RESTORE

With the game closed, a repair package's Disable-Beta-Test.cmd switches the
candidate off and records the opt-out respected by SETUP.

Restore-Previous-SEST.cmd uses the ORIGINAL Stage journal and backups to restore
the pre-stage SEST code. It is not a one-click rollback to the immediately
preceding beta candidate. Original local Identify data is backed up before
migration; new/migrated data remains under %LOCALAPPDATA%\\SEST\\IdentifyExpanded.
Backups remain under %LOCALAPPDATA%\\SEST\\BetaCompatibility\\backups.
Settings restore byte for byte if unchanged since Enable; later edits are kept.
Retain custom installation-root arguments when restoring.

SCOPE AND EVIDENCE

The five owned DLLs are listed in payload\\build-receipt.json. Repair changes
their installed copies and the matching journal/hash/activation records; it
preserves the original restore lineage. The code still uses the existing
Workshop item 3812461539. The owner's planned new MNO item and its migration
are not implemented by this package.

Missing source: Claude continuation commits c8b7aea1e and b294909b7, and the
external reviewed Keel preparer patch. Keep that local work intact for later
reconciliation. This package does not establish a completed Keel migration.

VALIDATION.json records the checks actually run against these payload bytes.
In-game rendering, second-monitor behavior, campaign progression and measured
performance remain PC checks. BETA-FEATURE-PARITY.md contains implementation
notes; it is not a completed PC acceptance record.
"""
commands = {
    '1-Stage-Beta.cmd': 'Stage', '2-Enable-Beta.cmd': 'Enable',
    '3-Capture-Test-Results.cmd': 'Collect', 'Restore-Previous-SEST.cmd': 'Restore',
}
repair_commands = {}
if a.repair_base:
    readme += """
history\\R11-PC-TESTS.txt preserves the older test notes unchanged for reference.
Its dated versions, adapter/skip lists and walkthroughs are historical. Use
this README and the current payload receipt for the present private candidate.
"""
    repair_commands = {'Repair-Beta-Startup.cmd':'Repair', 'Disable-Beta-Test.cmd':'Disable',
                       'Capture-Repair-Results.cmd':'Collect'}
a.output.parent.mkdir(parents=True, exist_ok=True)
with zipfile.ZipFile(a.output, 'w', compression=zipfile.ZIP_DEFLATED, compresslevel=9) as z:
    for name in sorted(expected):
        z.write(candidate / name, 'payload/' + name)
    z.write(candidate / 'build-receipt.json', 'payload/build-receipt.json')
    z.write(candidate / 'validation.json', 'VALIDATION.json')
    z.write(here / 'Install-SEST-Beta.ps1', 'Install-SEST-Beta.ps1')
    z.write(root / 'tools/capture-beta-references.ps1', 'capture-beta-references.ps1')
    z.write(here / 'README.md', 'BETA-FEATURE-PARITY.md')
    z.write(here.parent / 'beta-anchorchain/LICENSE.md', 'AnchorChain-LICENSE.md')
    # The retained MIT notice belongs to earlier author releases. The current
    # 1.8.1 export carries the author's newer source licence; do not label the
    # current adapter target as MIT or treat either notice as permission.
    z.write(here / 'third-party/SeaPowerTopo-LICENSE.txt', 'Topography-LEGACY-MIT-LICENSE.txt')
    z.write(root / 'mods-source/3826122523/LICENSE.txt', 'Topography-CURRENT-LICENSE.txt')
    z.writestr('Topography-NOTICE.txt',
        'Topographic Map 1.8.1 is the current reviewed adapter target.\n'
        'Topography-CURRENT-LICENSE.txt preserves its exported author notice.\n'
        'Topography-LEGACY-MIT-LICENSE.txt applies only to the earlier releases\n'
        'covered by that notice. It does not relicense current author releases.\n'
        'No Topographic Map DLL is included in this package. The release owner\n'
        'must reconcile the recorded author-permission hold before public posting.\n')
    if a.repair_base:
        base = json.loads(a.repair_base.read_text())
        z.write(here / 'Repair-SEST-Beta-Startup.ps1', 'Repair-SEST-Beta-Startup.ps1')
        z.write(here / 'R11-PC-TESTS.txt', 'history/R11-PC-TESTS.txt')
        previous = [json.loads(path.read_text())['files'] for path in a.repair_previous]
        canonical = root / 'integration/dist/SEST_Integration/plugins'
        refresh = {name: hashlib.sha256((canonical / name).read_bytes()).hexdigest()
                   for name in ['SEST.RuntimeFixes.dll', 'SEST.ContactsFix.dll']}
        z.writestr('repair-receipt.json', json.dumps({'format':1,'base_files':base['files'],'previous_files':previous,
                    'workshop_refresh_files':refresh},indent=2))
    z.writestr('README-FIRST.txt', readme.replace('\n', '\r\n').encode('utf-8-sig'))
    for name, action in commands.items():
        text = '@echo off\r\nsetlocal\r\npowershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Install-SEST-Beta.ps1" -Action ' + action + ' %*'
        text += '\r\nset "sestExitCode=%ERRORLEVEL%"\r\nif not "%sestExitCode%"=="0" echo Script stopped. Copy the error above into the chat.\r\npause\r\nexit /b %sestExitCode%\r\n'
        z.writestr(name, text)
    for name, action in repair_commands.items():
        text = '@echo off\r\nsetlocal\r\npowershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Repair-SEST-Beta-Startup.ps1" -Action ' + action + ' %*'
        text += '\r\nset "sestExitCode=%ERRORLEVEL%"\r\nif not "%sestExitCode%"=="0" echo Repair stopped. Copy the error above into chat.\r\npause\r\nexit /b %sestExitCode%\r\n'
        z.writestr(name, text)
    if a.source_patch:
        z.write(a.source_patch, 'SOURCE-CHANGES.patch')
with zipfile.ZipFile(a.output) as z:
    assert z.testzip() is None
    assert {Path(n).name for n in z.namelist() if n.lower().endswith('.dll')} == expected
    for name, expected_hash in receipt['files'].items():
        assert hashlib.sha256(z.read('payload/' + name)).hexdigest() == expected_hash
print(a.output.name, a.output.stat().st_size, 'bytes; payload allowlist/hashes and ZIP verified')
