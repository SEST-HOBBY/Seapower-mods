#Requires -Version 5.1
<#
.SYNOPSIS
Prepares or removes an exact portable publishing copy for Sea Power's picker.
.DESCRIPTION
Copies only the reviewed portable file list plus its identical manifest into a
new, short folder under StreamingAssets. Does not call Steam, select an item,
upload anything, change visibility, or edit the active load order. Finish moves
the owned temporary copy out after verifying every retained byte.
#>
[CmdletBinding()]
param(
    [ValidateSet('Stage','Finish','Status')][string]$Action = 'Stage',
    [Parameter(Mandatory=$true)][string]$GameRoot,
    [Parameter(Mandatory=$true)][string]$StatePath,
    [string]$PortableRoot = '',
    [string]$PortableManifest = ''
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'MNO-Migration.Common.ps1')

$GameRoot = MRoot $GameRoot
$stream = MRoot (MJoin $GameRoot 'Sea Power_Data/StreamingAssets')
$StatePath = [IO.Path]::GetFullPath($StatePath)
MNoLink $StatePath
MLength $StatePath
$work = MRoot ([IO.Path]::GetDirectoryName($StatePath)) $false
if ((MWithin $work $GameRoot) -or (MWithin $GameRoot $work)) {
    throw 'The publishing receipt/archive folder must be separate from the game.'
}

function Known-Subset([string]$Root, $Expected) {
    $map = @{}; foreach ($row in @(MRows $Expected)) { $map[$row.path] = $row }
    $actual = @(MTree $Root)
    foreach ($row in $actual) {
        if (!$map.ContainsKey($row.path) -or $map[$row.path].path -cne $row.path -or
            $map[$row.path].bytes -ne $row.bytes -or $map[$row.path].sha256 -cne $row.sha256) {
            throw "Temporary publishing copy contains unknown/changed bytes; retain it for review: $($row.path)"
        }
    }
    $actual
}
function Save-PublishingState([string]$Phase) {
    $script:record.phase = $Phase
    $script:record.updated_utc = [DateTime]::UtcNow.ToString('o')
    MJson $StatePath $record
}
function Show-PublishingState {
    Write-Host ('Publishing copy: ' + $record.phase)
    Write-Host ('Folder: ' + $folder)
    Write-Host ('Receipt: ' + $StatePath)
    Write-Host 'No Steam upload or visibility change has been performed by this tool.'
}

if ($Action -ne 'Stage') {
    $record = MRead $StatePath
    if ($record.format -cne 'mno-portable-publishing-stage/1' -or
        $record.token -cnotmatch '\A[0-9a-f]{8}\z' -or $record.game_root -ine $GameRoot -or
        $record.phase -notin @('prepared','copying','staged','finished')) {
        throw 'Unknown publishing receipt or a receipt for another game installation.'
    }
    $folder = MJoin $stream ('SEST_MP_' + $record.token)
    $archive = MJoin $work ('P-' + $record.token)
    if ($record.folder -ine $folder -or $record.archive -ine $archive) {
        throw 'Publishing receipt paths do not match the owned temporary paths.'
    }
    $record.files = @(MRows $record.files)
    $null = MSha $record.portable_manifest_sha256
    if ($Action -eq 'Status') { Show-PublishingState; return }
    if (@(Get-Process -Name 'Sea Power','SeaPower' -ErrorAction SilentlyContinue).Count) {
        throw 'Close Sea Power before moving its temporary publishing copy out.'
    }
    if ($record.phase -eq 'finished') {
        if (Test-Path -LiteralPath $folder) { throw 'A new folder now occupies the old publishing path; it was not removed.' }
        MExactTree $archive $record.archived_files
        Show-PublishingState; return
    }
    # A stopped Stage may leave a proper subset. It can be archived only if all
    # present files still match the original portable manifest exactly.
    if (!(Test-Path -LiteralPath $folder -PathType Container)) {
        if (Test-Path -LiteralPath $archive -PathType Container) {
            $present = @(Known-Subset $archive $record.files)
            $record | Add-Member -NotePropertyName archived_files -NotePropertyValue $present -Force
            Save-PublishingState 'finished'
            Show-PublishingState
            Write-Host ('Verified archived copy retained: ' + $archive)
            return
        }
        throw 'The publishing folder is absent. Retain this receipt for review.'
    }
    $present = @(Known-Subset $folder $record.files)
    if (Test-Path -LiteralPath $archive) {
        MExactTree $archive $present
    } else { MCopyTree $folder $archive $present }
    MExactTree $folder $present
    MExactTree $archive $present
    Remove-Item -LiteralPath $folder -Recurse -Force
    $record | Add-Member -NotePropertyName archived_files -NotePropertyValue $present -Force
    Save-PublishingState 'finished'
    Show-PublishingState
    Write-Host ('Verified copy retained outside the game: ' + $archive)
    return
}

if (@(Get-Process -Name 'Sea Power','SeaPower' -ErrorAction SilentlyContinue).Count) {
    throw 'Close Sea Power before staging its temporary publishing copy.'
}
if (Test-Path -LiteralPath $StatePath) { throw 'Use a new publishing receipt path; existing receipts are preserved.' }
$PortableRoot = MRoot $PortableRoot
if (!$PortableManifest) { throw 'Supply the exact portable-distribution.json path.' }
$PortableManifest = [IO.Path]::GetFullPath($PortableManifest)
MNoLink $PortableManifest
foreach ($protected in @($GameRoot,$PortableRoot)) {
    if ((MWithin $work $protected) -or (MWithin $protected $work)) {
        throw 'The receipt/archive folder must be separate from game and portable content.'
    }
}
if ((MWithin $PortableRoot $GameRoot) -or (MWithin $GameRoot $PortableRoot)) {
    throw 'Portable source must be outside the game tree.'
}
$manifestInput = MRead $PortableManifest -Bound
$manifest = $manifestInput.document
$manifestHash = $manifestInput.sha256
if ($manifest.format -cne 'mno-portable-distribution/1') { throw 'Expected the reviewed portable distribution manifest.' }
$null = MSha $manifest.build_receipt_sha256
$rows = @(MRows $manifest.files)
$dlls = @('plugins/SEST.MenuBackground.dll','plugins/SEST.RuntimeFixes.dll',
          'plugins/SEST.ContactsFix.dll','plugins/SEST.IdentifyDataPaths.dll')
foreach ($row in $rows) {
    $lower = $row.path.ToLowerInvariant()
    if ($lower -match '\.(dll|exe|zip|patch)$' -and $dlls -cnotcontains $row.path) {
        throw "Unexpected binary, embedded archive or source patch in public portable list: $($row.path)"
    }
    if ($lower -in @('portable-distribution.json','local-content-receipt.json') -or
        $lower -match '(^|/)beta-support(/|$)' -or
        $lower -match '(^|/)(sest-setup\.ps1|sest-workshop-features\.ps1|install-sest-beta\.ps1|repair-sest-beta-startup\.ps1|setup - double-click me\.cmd)$') {
        throw "A control receipt or legacy installer is not public content: $($row.path)"
    }
}
if (@($rows | Where-Object {$_.path -ceq '_info.ini'}).Count -ne 1) {
    throw 'The portable content must include its own _info.ini for the picker.'
}
MExactTree $PortableRoot $rows
$manifestRow = [pscustomobject]@{path='portable-distribution.json';bytes=[long](Get-Item -LiteralPath $PortableManifest).Length;sha256=$manifestHash}
$allRows = @($rows) + @($manifestRow)
$token = [guid]::NewGuid().ToString('N').Substring(0,8)
$folder = MJoin $stream ('SEST_MP_' + $token)
$archive = MJoin $work ('P-' + $token)
foreach ($destination in @($folder,$archive)) {
    if (Test-Path -LiteralPath $destination) { throw 'Temporary publishing destination already exists; nothing was replaced.' }
    foreach ($row in $allRows) {
        $path = MJoin $destination $row.path
        MLength $path
        MLength ([IO.Path]::GetDirectoryName($path)) $true
    }
}
$record = [ordered]@{
    format='mno-portable-publishing-stage/1';author='SEST-DEV';token=$token
    phase='prepared';created_utc=[DateTime]::UtcNow.ToString('o');updated_utc=[DateTime]::UtcNow.ToString('o')
    game_root=$GameRoot;folder=$folder;archive=$archive;portable_source=$PortableRoot
    portable_manifest_sha256=$manifestHash;build_receipt_sha256=$manifest.build_receipt_sha256;files=$allRows
    steam_action='none';gameplay_acceptance='not_assessed'
}
Save-PublishingState 'prepared'
Save-PublishingState 'copying'
MCopyTree $PortableRoot $folder $rows
MCopy $PortableManifest (MJoin $folder 'portable-distribution.json')
MExactTree $folder $allRows
Save-PublishingState 'staged'
Show-PublishingState
Write-Host 'Keep this temporary Local mod disabled. Select this folder only for the owner-approved upload of the MNO item.'
Write-Host 'Select and verify private visibility before submitting the acceptance item. The tool does not assume a UI default.'
Write-Host 'After the upload, close Sea Power and run this tool with -Action Finish and the same roots/receipt.'
