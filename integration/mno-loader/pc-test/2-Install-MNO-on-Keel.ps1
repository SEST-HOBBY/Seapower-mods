<#
.SYNOPSIS
    MNO Keel PC test, step 2: switch this game from the R16 SEST loader to
    the local Keel test build with MNO Loader.
.DESCRIPTION
    Before it changes anything, it copies every file it will change to
    %LOCALAPPDATA%\MNO-Keel-Test\backup-<time>: usersettings.ini, the whole
    BepInEx\config folder (the R16 payload and Keel's settings), the whole
    BepInEx\plugins and BepInEx\patchers folders, and keel-setup.txt when
    there is one. Then, recording each change in
    %LOCALAPPDATA%\MNO-Keel-Test\install-receipt.json as it goes:

    1. opens KeelSetup.exe from Keel's Workshop folder (you click Install),
       which adds Keel's stub and patcher to BepInEx and sets Anchor Chain's
       preloader aside;
    2. switches the R16 SEST loader off the way R16's own Repair does:
       BepInEx\config\SEST-BetaAnchorChain\enable.flag is renamed to
       enable.flag.disabled. The payload stays where it is;
    3. copies MNO Loader to Sea Power_Data\StreamingAssets\MNO-Loader;
    4. copies the Keel build of SEST Runtime Fixes, SEST UI Follow-up and
       SEST Identify Data Paths to
       Sea Power_Data\StreamingAssets\MNO-SEST-Keel\plugins, with a copy of
       the SEST pack's plugins\sest_runtime.ini beside them. The mods find
       their pack as the folder above their own "plugins" folder, as in the
       SEST pack, so MNO-SEST-Keel is their pack in this test;
    5. puts MNO-Loader, MNO-SEST-Keel and SeaPowerKeel-MNO-Test at the top of
       the mod list, switched on. MNO-SEST-Keel is above the SEST pack, so
       Keel and MNO Loader both pick these copies and leave the pack's R16
       copies out (same plugin ids and versions: the higher folder wins);
    6. trusts this exact MNO.Preparer.dll in Keel's settings
       (BepInEx\config\dev.sewerlabs.seapowerkeel.cfg, [Loading]
       TrustedPreparers).

    It never changes a Steam Workshop item, an author's file, the game's
    own files or a save. Step 4 undoes all of it.
#>
[CmdletBinding()]
param(
    [string]$GameRoot = '',
    [string]$WorkshopContentRoot = '',
    [string]$PlayerDataRoot = '',
    [string]$WorkRoot = '',
    [string]$NotesFile = '',
    [switch]$SelfTest,
    [string]$TestSetupScript = ''
)
. (Join-Path $PSScriptRoot 'MNO-Keel-Common.ps1')

Say 'MNO Keel PC test (2 of 4): install MNO Loader on the Keel test build' 'Cyan'
$paths = Get-KeelTestPaths $GameRoot $WorkshopContentRoot $PlayerDataRoot $WorkRoot
$manifest = Read-PackManifest $PSScriptRoot
Assert-PackFiles $PSScriptRoot $manifest
Assert-GameClosed
Assert-GameBuild $paths
if (!$NotesFile) { $NotesFile = J ([Environment]::GetFolderPath('Desktop')) 'MNO-Keel-Notes.txt' }

# Step 1 must have run, and its folder must be as it left it.
if (!(Test-Path -LiteralPath $paths.BuildReceipt -PathType Leaf)) { throw 'Run 1-Build-Keel.cmd first. Nothing was changed.' }
$build = Read-Json $paths.BuildReceipt
foreach ($d in $build.deployed) {
    if ((Hash (J $paths.KeelTarget $d.path)) -ne $d.sha256) { throw "The Keel test build in $($paths.KeelTarget) changed or is missing ($($d.path)). Run 1-Build-Keel.cmd again. Nothing was changed." }
}
$keelDll = J $paths.KeelTarget 'SeaPowerKeel.dll'
$keelVersion = [Reflection.AssemblyName]::GetAssemblyName($keelDll).Version.ToString()
if ($keelVersion -ne ([string]$manifest.keel.test_version + '.0')) { throw "The Keel test build is version $keelVersion, not $($manifest.keel.test_version). Run 1-Build-Keel.cmd again." }

# Not twice: 4-Restore-R16.cmd first.
if (Test-Path -LiteralPath $paths.InstallReceipt -PathType Leaf) {
    $old = Read-Json $paths.InstallReceipt
    if ($old.phase -ne 'restored') {
        throw "2-Install-MNO-on-Keel.cmd already ran ($($old.created_local), state: $($old.phase)). Run 4-Restore-R16.cmd before you run 2-Install-MNO-on-Keel.cmd again. Nothing was changed."
    }
}

# What must be there.
$wsStub = J $paths.KeelWorkshop 'copy-to-BepInEx-plugins' 'SeaPowerKeel.Stub.dll'
$wsPatcher = J $paths.KeelWorkshop 'SeaPowerKeel.Patcher.dll'
$useTestSetup = [bool]($SelfTest -and $TestSetupScript)
if (!$useTestSetup -and !(Test-Path -LiteralPath $paths.KeelSetupExe -PathType Leaf)) {
    throw "KeelSetup.exe is not in Keel's Workshop folder ($($paths.KeelWorkshop)). Subscribe to R.A.T.S. Keel, let Steam finish, and run this step again."
}
foreach ($f in @($wsStub, $wsPatcher)) { if (!(Test-Path -LiteralPath $f -PathType Leaf)) { throw "Keel's Workshop folder is incomplete: $f is missing. Let Steam finish downloading R.A.T.S. Keel." } }
$acSha = Hash $paths.AnchorChainDll
if ($acSha -ne $AnchorChainSha256) {
    throw "Workshop Anchor Chain is not 1.3.0 (c92dd936); found $(Short $acSha). The Keel build of the SEST mods was made for 1.3.0. Nothing was changed."
}
if (!(Test-Path -LiteralPath $paths.Pack -PathType Container)) { throw "The SEST pack (Workshop $PackWorkshopId) is not downloaded. Nothing was changed." }
if (!(Test-Path -LiteralPath (J $paths.Core 'BepInEx.dll') -PathType Leaf)) { throw 'BepInEx is not installed in this game. Run R16 SETUP first. Nothing was changed.' }
if (!(Test-Path -LiteralPath $paths.UserSettings -PathType Leaf)) { throw "usersettings.ini was not found ($($paths.UserSettings)). Start Sea Power to the main menu once, quit, and run this step again." }
$settingsText = [IO.File]::ReadAllText($paths.UserSettings)
$addRows = @($LoaderFolderName, $SestFolderName, $KeelFolderName)
$null = Edit-LoadOrder $settingsText $addRows @()
$rowsBefore = Get-LoadOrderRows $settingsText
if (@($rowsBefore | Where-Object { $_ -match ('^\s*' + $PackWorkshopId + '\s*,') }).Count -eq 0) {
    throw "The SEST pack ($PackWorkshopId) is not in the game's mod list. Run R16 SETUP first. Nothing was changed."
}
foreach ($t in @($paths.LoaderTarget, $paths.SestTarget)) {
    if (Test-Path -LiteralPath $t) { throw "$t already exists, and this step did not make it. Move it somewhere else and run this step again. Nothing was changed." }
}
$packRuntimeIni = J $paths.Pack 'plugins' 'sest_runtime.ini'
if (!(Test-Path -LiteralPath $packRuntimeIni -PathType Leaf)) {
    throw "The SEST pack's plugins\sest_runtime.ini is missing ($packRuntimeIni). In Steam, verify the SEST pack's files, then run this step again. Nothing was changed."
}
$harmony = Hash (J $paths.Core '0Harmony.dll')
$preparerPack = J $PSScriptRoot ($manifest.preparer.file.Replace('/', [IO.Path]::DirectorySeparatorChar))
if ((Hash $preparerPack) -ne $manifest.preparer.sha256) { throw 'MNO.Preparer.dll in the test pack is not the one its manifest names. Extract the whole test pack again.' }

# Backup of everything this step can change, before anything changes.
New-Item -ItemType Directory -Path $paths.Work -Force | Out-Null
$stamp = Stamp
$backup = J $paths.Work ('backup-' + $stamp)
Say "Backing up to $backup ..."
New-Item -ItemType Directory -Path $backup -Force | Out-Null
$saved = [ordered]@{}
$saved['usersettings.ini'] = Copy-Verified $paths.UserSettings (J $backup 'usersettings.ini')
$saved['BepInEx-config'] = Copy-FolderVerified $paths.Config (J $backup 'BepInEx-config')
$saved['BepInEx-plugins'] = Copy-FolderVerified $paths.Plugins (J $backup 'BepInEx-plugins')
$saved['BepInEx-patchers'] = Copy-FolderVerified $paths.Patchers (J $backup 'BepInEx-patchers')
if (Test-Path -LiteralPath $paths.KeelSetupRecord -PathType Leaf) { $saved['keel-setup.txt'] = Copy-Verified $paths.KeelSetupRecord (J $backup 'keel-setup.txt') }
$gameRootFiles = [ordered]@{}
foreach ($n in @('winhttp.dll', 'doorstop_config.ini', '.doorstop_version', 'keel-setup.txt')) { $gameRootFiles[$n] = Hash (J $paths.Game $n) }
$streamingFolders = @(Get-ChildItem -LiteralPath $paths.StreamingAssets -Force -Directory -ErrorAction SilentlyContinue | ForEach-Object { $_.Name } | Sort-Object)
Save-Json (J $backup 'backup-manifest.json') ([ordered]@{
    format = 1; created_local = (Get-Date).ToString('s'); game_root = $paths.Game
    saved = $saved; game_root_files = $gameRootFiles; streaming_assets_folders = $streamingFolders
    load_order_before = $rowsBefore
})
Say 'Backup done and checked.' 'Green'

$receipt = [ordered]@{
    format = 1
    phase = 'started'
    created_local = (Get-Date).ToString('s')
    game_root = $paths.Game
    workshop_root = $paths.Workshop
    backup_folder = $backup
    keel_build_receipt_sha256 = (Hash $paths.BuildReceipt)
    pack_manifest_sha256 = (Hash (J $PSScriptRoot 'pack-manifest.json'))
    keel_setup = $null
    fork = $null
    added = @()
    usersettings = $null
    keel_cfg = $null
    notes_file = $null
}
function Save-Receipt { Save-Json $paths.InstallReceipt $receipt }
Save-Receipt

# 1. Keel's own setup: the stub into BepInEx\plugins, the patcher into
#    BepInEx\patchers, Anchor Chain's preloader set aside (.keel-off).
$before = [ordered]@{
    record = (Hash $paths.KeelSetupRecord); stub = (Hash $paths.Stub); patcher = (Hash $paths.Patcher)
    preloader = (Hash $paths.Preloader); preloader_aside = (Hash $paths.PreloaderAside); bootstrap = (Hash $paths.Bootstrap)
}
$ran = $false
if ($before.record) {
    Say 'Keel Setup has already been run on this game (keel-setup.txt is there). It is not run again, and 4-Restore-R16.cmd leaves it as it is.' 'Yellow'
} else {
    # Recorded before the window opens: if this step is cut off while Keel
    # Setup is open (window closed, Ctrl+C, restart), step 4 still knows to
    # run Keel Setup's Restore.
    $receipt.keel_setup = [ordered]@{ ran = $true; pending = $true; record_existed_before = $false; before = $before; after = $null }
    $receipt.phase = 'keel-setup-open'
    Save-Receipt
    Say ''
    Say 'Keel Setup opens now. In its window:' 'Cyan'
    Say '  1. Check that the folder box shows your Sea Power folder:'
    Say ("     " + $paths.Game)
    Say '  2. Click Install. Wait for the text that starts with "Done."'
    Say '  3. Click Close. This step then carries on by itself.'
    if ($useTestSetup) { & $TestSetupScript -GameRoot $paths.Game -KeelFolder $paths.KeelWorkshop -Action Install }
    else { Start-Process -FilePath $paths.KeelSetupExe -WorkingDirectory $paths.KeelWorkshop -Wait }
    $ran = $true
}
$after = [ordered]@{
    record = (Hash $paths.KeelSetupRecord); stub = (Hash $paths.Stub); patcher = (Hash $paths.Patcher)
    preloader = (Hash $paths.Preloader); preloader_aside = (Hash $paths.PreloaderAside)
}
$receipt.keel_setup = [ordered]@{ ran = $ran; pending = $false; record_existed_before = [bool]$before.record; before = $before; after = $after }
if ($ran -and !$after.record) {
    # Keel Setup writes keel-setup.txt with its first change: without it, it changed nothing.
    $receipt.phase = 'restored'
    $receipt.keel_setup.note = 'Keel Setup was closed without Install; nothing was changed.'
    Save-Receipt
    throw 'Keel Setup was closed without installing (no keel-setup.txt). Nothing else was changed. Run 2-Install-MNO-on-Keel.cmd again and click Install.'
}
$receipt.phase = 'keel-setup-done'
Save-Receipt
if ($after.stub -ne (Hash $wsStub)) { throw "Keel's stub is not in BepInEx\plugins as Keel Setup installs it. Run 4-Restore-R16.cmd to undo, then 2-Install-MNO-on-Keel.cmd again." }
if (!$after.patcher) { throw "Keel's patcher is not in BepInEx\patchers. Run 4-Restore-R16.cmd to undo, then 2-Install-MNO-on-Keel.cmd again." }
if ($before.preloader -and $after.preloader) { throw "Anchor Chain's preloader is still active (Keel Setup did not set it aside). Run 4-Restore-R16.cmd to undo." }
Say "Keel Setup done: stub $(Short $after.stub), patcher $(Short $after.patcher), Anchor Chain preloader set aside." 'Green'

# 2. The R16 SEST loader off, as R16's Repair -Action Disable does it.
$fork = [ordered]@{
    payload_present = (Test-Path -LiteralPath $paths.ForkPayload -PathType Container)
    enable_flag_sha256 = (Hash $paths.EnableFlag)
    enable_flag_text_ok = $false
    disabled_copy_before_sha256 = (Hash $paths.EnableFlagOff)
    renamed = $false
}
if ($fork.enable_flag_sha256) {
    $fork.enable_flag_text_ok = ([IO.File]::ReadAllText($paths.EnableFlag).Trim() -eq $EnableToken)
    if ($fork.disabled_copy_before_sha256) { Remove-Item -LiteralPath $paths.EnableFlagOff -Force }
    Move-Item -LiteralPath $paths.EnableFlag -Destination $paths.EnableFlagOff
    $fork.renamed = $true
    Say 'R16 SEST loader switched off: enable.flag renamed to enable.flag.disabled (the payload stays).' 'Green'
} else {
    Say 'R16 SEST loader was already off (no enable.flag).' 'Yellow'
}
$receipt.fork = $fork
$receipt.phase = 'fork-off'
Save-Receipt

# 3 and 4. MNO Loader and the Keel build of the SEST mods.
function Add-Recorded([string]$From, [string]$To) {
    $sha = Copy-Verified $From $To
    $script:receipt.added += [ordered]@{ path = $To.Substring($paths.Game.Length + 1); sha256 = $sha }
    Save-Receipt
}
# Each pack file keeps its place under payload/<folder>/.
function Add-PackFolder([string[]]$Files, [string]$Prefix, [string]$Target) {
    foreach ($rel in $Files) {
        if (!$rel.StartsWith($Prefix)) { throw "Pack manifest entry $rel is not under $Prefix." }
        $from = J $PSScriptRoot ($rel.Replace('/', [IO.Path]::DirectorySeparatorChar))
        $to = J $Target ($rel.Substring($Prefix.Length).Replace('/', [IO.Path]::DirectorySeparatorChar))
        Add-Recorded $from $to
    }
}
Add-PackFolder @($manifest.loader_files) ('payload/' + $LoaderFolderName + '/') $paths.LoaderTarget
Say "MNO Loader copied to Sea Power_Data\StreamingAssets\$LoaderFolderName." 'Green'
Add-PackFolder @($manifest.sest_files) ('payload/' + $SestFolderName + '/') $paths.SestTarget
Add-Recorded $packRuntimeIni (J $paths.SestTarget 'plugins' 'sest_runtime.ini')
Say "Keel build of the SEST mods copied to Sea Power_Data\StreamingAssets\$SestFolderName\plugins, with the SEST pack's sest_runtime.ini." 'Green'
$receipt.phase = 'files-added'
Save-Receipt

# 5. The mod list.
$newSettings = Edit-LoadOrder $settingsText $addRows @()
$receipt.usersettings = [ordered]@{ before_sha256 = (Hash $paths.UserSettings); rows_added = $addRows; rows_before = $rowsBefore; after_sha256 = '' }
Save-Receipt
Write-TextFile $paths.UserSettings $newSettings
$receipt.usersettings.after_sha256 = Hash $paths.UserSettings
$receipt.phase = 'mod-list-set'
Save-Receipt
Say "Mod list: $LoaderFolderName, $SestFolderName and $KeelFolderName added at the top, switched on." 'Green'

# 6. Trust this exact MNO.Preparer.dll.
$installedPreparer = J $paths.LoaderTarget 'MNO.Preparer.dll'
$preparerSha = Hash $installedPreparer
if ($preparerSha -ne $manifest.preparer.sha256) { throw 'The installed MNO.Preparer.dll is not the pack''s. Run 4-Restore-R16.cmd to undo.' }
$cfgExisted = Test-Path -LiteralPath $paths.KeelCfg -PathType Leaf
$cfgText = ''
if ($cfgExisted) { $cfgText = [IO.File]::ReadAllText($paths.KeelCfg) }
$pair = $manifest.preparer.id + '=' + $preparerSha
$receipt.keel_cfg = [ordered]@{ existed = $cfgExisted; before_sha256 = (Hash $paths.KeelCfg); value_before = (Get-TrustedPreparers $cfgText); pair = $pair; after_sha256 = '' }
Save-Receipt
Write-TextFile $paths.KeelCfg (Edit-TrustedPreparers $cfgText $manifest.preparer.id $preparerSha)
$receipt.keel_cfg.after_sha256 = Hash $paths.KeelCfg
Save-Receipt
$trusted = Get-TrustedPreparers ([IO.File]::ReadAllText($paths.KeelCfg))
Say "Keel trusts MNO Loader: [Loading] TrustedPreparers = $trusted" 'Green'

# The notes file for the play session.
if (!(Test-Path -LiteralPath $NotesFile)) {
    $null = Copy-Verified (J $PSScriptRoot 'PLAYTEST-NOTES-TEMPLATE.txt') $NotesFile
    $receipt.notes_file = [ordered]@{ path = $NotesFile; created = $true }
} else {
    $receipt.notes_file = [ordered]@{ path = $NotesFile; created = $false }
}
$receipt.phase = 'installed'
$receipt.installed_local = (Get-Date).ToString('s')
Save-Receipt
$null = Copy-Verified $paths.InstallReceipt (J $backup 'install-receipt.json')

Say ''
if ($harmony -ne $HarmonySha256) {
    Say "Note: BepInEx\core\0Harmony.dll is $(Short $harmony), not 1a21cc03. SEST Identify Data Paths checks for 1a21cc03 and may not start; write that down under K12." 'Yellow'
} else {
    Say 'BepInEx\core\0Harmony.dll is 1a21cc03, the copy SEST Identify Data Paths checks for.'
}
Say "Receipt of every change: $($paths.InstallReceipt)"
Say "Backup: $backup"
Say "Notes file for the play session: $NotesFile"
Say ("MNO ON KEEL INSTALLED: Keel $($manifest.keel.test_version) test build, MNO Loader trusted (" + (Short $preparerSha) + ').') 'Green'
Say 'Next: play through PLAYTEST-CHECKLIST-KEEL.txt and write in the notes file. Do not run R16 SETUP or Repair-PC.cmd until you have run 4-Restore-R16.cmd.'
