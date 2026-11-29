<#
.SYNOPSIS
    MNO Keel PC test, step 3: collect the logs of the play session into one
    ZIP on the Desktop.
.DESCRIPTION
    Takes only these files, when they are there:
      BepInEx\LogOutput.log, Keel-report.txt, Keel-log.txt, Keel-log.1.txt,
      Keel-held.txt, Keel-takeover.txt, Keel-watcher.txt, Keel-crash.txt;
      Player.log and Player-prev.log from the game's LocalLow folder;
      the receipts of steps 1 and 2;
      your notes file (Desktop\MNO-Keel-Notes.txt);
    and writes these lists:
      the files in Keel's cache folder for MNO Loader, with SHA-256 (and the
      small mno-cache.txt record of each cached image);
      the files this test added, with SHA-256;
      the game's mod list ([LoadOrder] of usersettings.ini, mod folder
      names only) and Keel's TrustedPreparers line.
    Nothing else is read, and nothing in the game is changed.
#>
[CmdletBinding()]
param(
    [string]$GameRoot = '',
    [string]$WorkshopContentRoot = '',
    [string]$PlayerDataRoot = '',
    [string]$WorkRoot = '',
    [string]$NotesFile = '',
    [string]$OutDirectory = ''
)
. (Join-Path $PSScriptRoot 'MNO-Keel-Common.ps1')

Say 'MNO Keel PC test (3 of 4): collect the results' 'Cyan'
$paths = Get-KeelTestPaths $GameRoot $WorkshopContentRoot $PlayerDataRoot $WorkRoot
Assert-GameClosed
if (!$OutDirectory) { $OutDirectory = [Environment]::GetFolderPath('Desktop') }
if (!$NotesFile) { $NotesFile = J ([Environment]::GetFolderPath('Desktop')) 'MNO-Keel-Notes.txt' }
$receipt = $null
if (Test-Path -LiteralPath $paths.InstallReceipt -PathType Leaf) {
    $receipt = Read-Json $paths.InstallReceipt
    $n = Prop $receipt 'notes_file'
    if ($n -and !$PSBoundParameters.ContainsKey('NotesFile')) { $NotesFile = $n.path }
}

$stamp = Stamp
$stage = J $paths.Work ('results-' + $stamp)
New-Item -ItemType Directory -Path $stage -Force | Out-Null
$summary = New-Object 'System.Collections.Generic.List[string]'
$summary.Add("MNO Keel PC test results, collected $((Get-Date).ToString('s'))")
$summary.Add('')

function Take([string]$From, [string]$To) {
    if (Test-Path -LiteralPath $From -PathType Leaf) {
        $item = Get-Item -LiteralPath $From
        $null = Copy-Verified $From (J $stage $To)
        $summary.Add(('{0,-34} {1,10} bytes, last written {2}' -f $To, $item.Length, $item.LastWriteTime.ToString('s')))
    } else {
        $summary.Add(('{0,-34} not there' -f $To))
    }
}

foreach ($n in @('LogOutput.log', 'Keel-report.txt', 'Keel-log.txt', 'Keel-log.1.txt', 'Keel-held.txt', 'Keel-takeover.txt', 'Keel-watcher.txt', 'Keel-crash.txt')) {
    Take (J $paths.BepInEx $n) (J 'BepInEx' $n)
}
foreach ($n in @('Player.log', 'Player-prev.log')) { Take (J $paths.PlayerData $n) (J 'Player' $n) }
Take $paths.InstallReceipt (J 'receipts' 'install-receipt.json')
Take $paths.BuildReceipt (J 'receipts' 'keel-build-receipt.json')
Take $NotesFile (J 'notes' 'MNO-Keel-Notes.txt')
if (!(Test-Path -LiteralPath $NotesFile -PathType Leaf)) { Say "Your notes file was not found ($NotesFile). Results are collected without it." 'Yellow' }

# Keel's cache for MNO Loader: what was adapted, by hash.
$lines = New-Object 'System.Collections.Generic.List[string]'
$lines.Add("Keel's cache folder (BepInEx\cache\Keel-prepared), every file with SHA-256 and size")
foreach ($row in (Get-Listing $paths.Cache)) {
    $lines.Add(('{0}  {1,10}  {2}' -f $row.sha256, $row.bytes, $row.path))
    if ((Split-Path -Leaf $row.path) -eq 'mno-cache.txt') { $null = Copy-Verified (J $paths.Cache $row.path) (J $stage 'cache-records' $row.path) }
}
if ($lines.Count -eq 1) { $lines.Add('(empty or not there)') }
Write-TextFile (J $stage 'cache-listing.txt') (($lines -join "`r`n") + "`r`n")

# What this test put into the game, by hash.
$lines = New-Object 'System.Collections.Generic.List[string]'
$folders = [ordered]@{}
$folders['Sea Power_Data\StreamingAssets\' + $LoaderFolderName] = $paths.LoaderTarget
$folders['Sea Power_Data\StreamingAssets\' + $SestFolderName] = $paths.SestTarget
$folders['Sea Power_Data\StreamingAssets\' + $KeelFolderName] = $paths.KeelTarget
$folders['BepInEx\plugins'] = $paths.Plugins
$folders['BepInEx\patchers'] = $paths.Patchers
foreach ($label in $folders.Keys) {
    $lines.Add($label)
    $rows = Get-Listing $folders[$label]
    if ($rows.Count -eq 0) { $lines.Add('  (empty or not there)') }
    foreach ($row in $rows) { $lines.Add(('  {0}  {1,10}  {2}' -f $row.sha256, $row.bytes, $row.path)) }
}
$lines.Add('R16 SEST loader switch')
$lines.Add('  enable.flag: ' + (Short (Hash $paths.EnableFlag)) + '; enable.flag.disabled: ' + (Short (Hash $paths.EnableFlagOff)))
$lines.Add('Keel Setup record (keel-setup.txt): ' + (Short (Hash $paths.KeelSetupRecord)))
Write-TextFile (J $stage 'installed-files.txt') (($lines -join "`r`n") + "`r`n")

# The mod list (folder names and on/off only) and Keel's trust line.
$lines = New-Object 'System.Collections.Generic.List[string]'
$lines.Add('[LoadOrder] of usersettings.ini, top first')
if (Test-Path -LiteralPath $paths.UserSettings -PathType Leaf) {
    foreach ($row in (Get-LoadOrderRows ([IO.File]::ReadAllText($paths.UserSettings)))) { $lines.Add('  ' + $row) }
} else { $lines.Add('  (usersettings.ini not found)') }
$lines.Add('')
$cfg = ''
if (Test-Path -LiteralPath $paths.KeelCfg -PathType Leaf) { $cfg = [IO.File]::ReadAllText($paths.KeelCfg) }
$lines.Add('[Loading] TrustedPreparers = ' + (Get-TrustedPreparers $cfg))
Write-TextFile (J $stage 'mod-list.txt') (($lines -join "`r`n") + "`r`n")
Write-TextFile (J $stage 'SUMMARY.txt') (($summary -join "`r`n") + "`r`n")

New-Item -ItemType Directory -Path $OutDirectory -Force | Out-Null
$zip = J $OutDirectory ('MNO-Keel-Results-' + $stamp + '.zip')
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::CreateFromDirectory($stage, $zip, [IO.Compression.CompressionLevel]::Optimal, $false)
Remove-Item -LiteralPath $stage -Recurse -Force

Say ''
foreach ($l in $summary) { Say $l }
Say ''
Say "RESULTS COLLECTED: $zip" 'Green'
Say "Upload this one file: $(Split-Path -Leaf $zip) (SHA-256 $(Short (Hash $zip)))."
