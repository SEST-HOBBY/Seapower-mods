#Requires -Version 5.1
<# SEST-DEV. Owner continuation for permanent MNO item 3849057685 on Sea Power
0.9.3 Build 261130 (Seapower-Scripts d3efd98f).

Run from the extracted edition kit folder (the one holding content, pc-tools,
candidate, receipts). Close Sea Power first.

  -Step Stage   copies the kit's portable content into a temporary picker
                folder so the owner can update item 3849057685 by hand. No
                Steam action is taken by this script. Run Finish afterwards.
  -Step Finish  moves that temporary folder back out after the upload.
  -Step Plan    after Steam has downloaded the updated item: checks it against
                the kit's portable manifest, assembles the local configuration
                files from the subscribed author items and the game, binds the
                migration manifest, and runs the read-only migration Plan.
                Nothing installed is changed.
Migrate is a separate, explicit command the Plan step prints. It is not run here.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][ValidateSet('Stage','Finish','Plan')][string]$Step,
    [string]$Kit = $PSScriptRoot
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$game = 'C:\Program Files (x86)\Steam\steamapps\common\Sea Power'
$workshop = 'C:\Program Files (x86)\Steam\steamapps\workshop\content\1286220'
$player = Join-Path $env:USERPROFILE 'AppData\LocalLow\Triassic Games\Sea Power'
$mnoAppData = Join-Path $env:LOCALAPPDATA 'SEST'
$mnoId = '3849057685'
$publishReceipt = Join-Path $env:LOCALAPPDATA 'SEST\MNO-Publish\publish-edition-20261202.json'

foreach ($need in @('content', 'pc-tools', 'candidate\payload\build-receipt.json', 'portable-distribution.json', 'local-content-plan.json', 'receipts\installed-baseline-prev37.json')) {
    if (-not (Test-Path -LiteralPath (Join-Path $Kit $need))) { throw ('Kit is incomplete; missing ' + $need + ' in ' + $Kit) }
}
if (@(Get-Process -Name 'Sea Power','SeaPower' -ErrorAction SilentlyContinue).Count) { throw 'Close Sea Power first.' }

function Invoke-MnoTool {
    param([string]$Name, [string[]]$ToolArguments)
    $toolPath = Join-Path $Kit ('pc-tools\' + $Name)
    Write-Host ('Running: ' + $Name)
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -File $toolPath @ToolArguments
    if ($LASTEXITCODE -ne 0) { throw ($Name + ' stopped with exit code ' + $LASTEXITCODE + '. Keep the whole output. No later step was run.') }
}

$portableManifest = Join-Path $Kit 'portable-distribution.json'
$localPlan = Join-Path $Kit 'local-content-plan.json'
$payloadRoot = Join-Path $Kit 'candidate\payload'
$candidateReceipt = Join-Path $payloadRoot 'build-receipt.json'
$previousReceipt = Join-Path $Kit 'receipts\installed-baseline-prev37.json'

if ($Step -eq 'Stage') {
    $null = New-Item -ItemType Directory -Force -Path (Split-Path -Parent $publishReceipt)
    Invoke-MnoTool 'stage-mno-portable-publication.ps1' @('-Action','Stage','-GameRoot',$game,'-StatePath',$publishReceipt,'-PortableRoot',(Join-Path $Kit 'content'),'-PortableManifest',$portableManifest)
    Write-Host ''
    Write-Host ('Update EXISTING item ' + $mnoId + ' from the folder named above. Do not create a new item. Keep it private.')
    Write-Host 'Then close Sea Power and run this script again with -Step Finish.'
    return
}
if ($Step -eq 'Finish') {
    Invoke-MnoTool 'stage-mno-portable-publication.ps1' @('-Action','Finish','-GameRoot',$game,'-StatePath',$publishReceipt)
    Write-Host ('Now let Steam download the updated item ' + $mnoId + ', then run this script with -Step Plan.')
    return
}

$portableRoot = Join-Path $workshop $mnoId
if (-not (Test-Path -LiteralPath $portableRoot -PathType Container)) { throw ('Steam has not downloaded item ' + $mnoId + ' to ' + $portableRoot) }
$work = Join-Path (Join-Path $env:USERPROFILE 'Downloads') ('MNO-Install-' + [guid]::NewGuid().ToString('N').Substring(0,8))
$null = New-Item -ItemType Directory -Path $work
$assembled = Join-Path $work 'item'
$localReceipt = Join-Path $work 'local-content-receipt.json'
$migrationManifest = Join-Path $work 'migration-manifest.json'
Write-Host ('Work folder: ' + $work)

Invoke-MnoTool 'Build-MNO-LocalContent.ps1' @('-Plan',$localPlan,'-PortableRoot',$portableRoot,'-PortableManifest',$portableManifest,'-GameRoot',$game,'-WorkshopRoot',$workshop,'-OutputRoot',$assembled,'-ReceiptPath',$localReceipt)
Invoke-MnoTool 'Prepare-MNO-Migration.ps1' @('-PortableManifest',$portableManifest,'-MaterializedReceipt',$localReceipt,'-Receipt',$candidateReceipt,'-Output',$migrationManifest,'-DestinationWorkshopId',$mnoId)
$migrationArgs = @('-Manifest',$migrationManifest,'-DestinationWorkshopId',$mnoId,'-MaterializedRoot',$assembled,'-PayloadRoot',$payloadRoot,'-Receipt',$candidateReceipt,'-RepairReceipt',$previousReceipt,'-GameRoot',$game,'-WorkshopRoot',$workshop,'-PlayerRoot',$player,'-AppDataRoot',$mnoAppData)
Invoke-MnoTool 'migrate-mno-workshop-item.ps1' (@('-Action','Plan') + $migrationArgs)

$q = { param($s) "'" + ($s -replace "'","''") + "'" }
$cmd = '& powershell.exe -NoProfile -ExecutionPolicy Bypass -File ' + (& $q (Join-Path $Kit 'pc-tools\migrate-mno-workshop-item.ps1')) + ' -Action Migrate ' + (($migrationArgs | ForEach-Object { if ($_ -like '-*') { $_ } else { & $q $_ } }) -join ' ')
Set-Content -LiteralPath (Join-Path $work 'MIGRATE-COMMAND.txt') -Value $cmd -Encoding UTF8
Write-Host ''
Write-Host 'Plan passed. Nothing installed was changed. Share this output.'
Write-Host ('The Migrate command (only when told to go ahead) is saved in ' + (Join-Path $work 'MIGRATE-COMMAND.txt'))
