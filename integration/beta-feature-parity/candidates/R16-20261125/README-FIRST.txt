MNO PRIVATE CODE / DIAGNOSTICS CANDIDATE — R16-20261125-reconciled-20261201-093-261130-d3efd98f

Sea Power 0.9.3 Build 261130 public beta only (Seapower-Scripts.dll d3efd98f).
This package has managed/fixture validation; PC gameplay acceptance is pending.
Publication is held. The new Rigging observer is a measurement probe; no
performance improvement is claimed.

This is source-incomplete development work. The unrecovered Claude continuation
is not included. Keep the existing Claude/source checkout intact and extract
this package into a fresh folder in Downloads, outside that checkout.

START HERE — REPAIR THE EXISTING ENABLED CANDIDATE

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

powershell -NoProfile -ExecutionPolicy Bypass -File .\Repair-SEST-Beta-Startup.ps1 -Action Repair -GameRoot "<verified game folder>" -WorkshopContentRoot "<verified steamapps\workshop\content\1286220 folder>"

For collection, use Repair-SEST-Beta-Startup.ps1 -Action Collect with the same
paths. For restoration, use Install-SEST-Beta.ps1 -Action Restore or
Restore-Previous-SEST.cmd, retaining those same root arguments.
If the existing installation used a custom -AppDataRoot or -PlayerDataRoot,
retain those values too so the same restore journal and player data are used.

FRESH INSTALLATION ONLY — NO EXISTING CANDIDATE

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
migration; new/migrated data remains under %LOCALAPPDATA%\SEST\IdentifyExpanded.
Backups remain under %LOCALAPPDATA%\SEST\BetaCompatibility\backups.
Settings restore byte for byte if unchanged since Enable; later edits are kept.
Retain custom installation-root arguments when restoring.

SCOPE AND EVIDENCE

The five owned DLLs are listed in payload\build-receipt.json. Repair changes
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

history\R11-PC-TESTS.txt preserves the older test notes unchanged for reference.
Its dated versions, adapter/skip lists and walkthroughs are historical. Use
this README and the current payload receipt for the present private candidate.
