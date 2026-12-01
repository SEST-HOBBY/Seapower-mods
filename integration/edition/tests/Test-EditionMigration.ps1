[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][string]$OldRepo,        # checkout whose Install-SEST-Beta.ps1 made the PC's Build 261123 profile
    [Parameter(Mandatory=$true)][string]$OldCapture,     # beta references of Build 261123
    [Parameter(Mandatory=$true)][string]$OldCandidate,   # a Build 261123 candidate (payload + build-receipt.json)
    [Parameter(Mandatory=$true)][string]$NewCapture,     # beta references of Build 261130
    [Parameter(Mandatory=$true)][string]$NewCandidate,   # the Build 261130 candidate
    [Parameter(Mandatory=$true)][string]$Edition,        # build_edition.py output (content/, portable-distribution.json, local-content-plan.json)
    [Parameter(Mandatory=$true)][string]$GameOriginal,   # StreamingAssets/original export of Build 261130
    [Parameter(Mandatory=$true)][string]$ModsSource
)
# Installed-byte fixture for the edition's PC continuation: a real Build 261123
# R16 profile made by the old installer, the game then updated to Build 261130,
# then local assembly, manifest preparation, Plan, Migrate and Restore with the
# edition tools. No game runs; this is not gameplay acceptance.
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$tools = Join-Path (Split-Path -Parent $PSScriptRoot) 'pc-tools'
$temp = Join-Path ([IO.Path]::GetTempPath()) ('m' + [guid]::NewGuid().ToString('N').Substring(0,6))
$checks = 0
function J { $p = [string]$args[0]; for ($i=1; $i -lt $args.Count; $i++) { $p = [IO.Path]::Combine($p,[string]$args[$i]) }; $p }
function Assert([bool]$Ok, [string]$Why) { if (!$Ok) { throw $Why }; $script:checks++ }
function Hash([string]$Path) { if (Test-Path -LiteralPath $Path -PathType Leaf) { (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant() } else { '' } }
function Put([string]$Path, [string]$Text) { New-Item -ItemType Directory -Path (Split-Path -Parent $Path) -Force | Out-Null; [IO.File]::WriteAllText($Path,$Text) }
function Seed([string]$From, [string]$To) { New-Item -ItemType Directory -Path (Split-Path -Parent $To) -Force | Out-Null; Copy-Item -LiteralPath $From -Destination $To -Force }
function Tree([string]$From, [string]$To) {
    New-Item -ItemType Directory -Path (Split-Path -Parent $To) -Force | Out-Null
    if ($IsLinux) { & cp -a --reflink=auto $From $To; if ($LASTEXITCODE) { throw "copy failed: $From" } } else { Copy-Item -LiteralPath $From -Destination $To -Recurse }
}
function Tool([string]$Name, [string[]]$ToolArgs) {
    # A child shell, as the PC continuation runs them (powershell.exe -File).
    & ([Diagnostics.Process]::GetCurrentProcess().MainModule.FileName) -NoProfile -File (J $tools $Name) @ToolArgs
    if ($LASTEXITCODE) { throw "$Name exited $LASTEXITCODE" }
}
$managed = @('Seapower-Scripts.dll','Noesis.NoesisGUI.dll','UnityEngine.CoreModule.dll','UnityEngine.InputLegacyModule.dll','UnityEngine.IMGUIModule.dll')
$ids = [ordered]@{ '3380210757'='AnchorChain.dll'; '3790594162'='IdentifyExpanded.dll'; '3807187341'='CombatCosts.dll'
                   '3819427362'='ContactLog.dll'; '3818251045'='SeaPowerSquadPanel.dll'; '3826396311'='SeaPowerPopOut.dll' }
function Seed-Capture([string]$Capture) {
    foreach ($name in $managed) { Seed (J $Capture 'references' 'managed' $name) (J $game 'Sea Power_Data' 'Managed' $name) }
    foreach ($name in @('0Harmony.dll','BepInEx.dll','Mono.Cecil.dll')) { Seed (J $Capture 'references' 'bepinex' 'core' $name) (J $game 'BepInEx' 'core' $name) }
    Seed (J $Capture 'references' 'bepinex' 'plugins' 'AnchorChain.Preloader.dll') (J $game 'BepInEx' 'plugins' 'AnchorChain.Preloader.dll')
    foreach ($id in $ids.Keys) { Seed (J $Capture 'references' 'workshop' 'library-1' $id $ids[$id]) (J $workshop $id $ids[$id]) }
}
try {
    $game = J $temp 'steamapps' 'common' 'Sea Power'
    $workshop = J $temp 'steamapps' 'workshop' 'content' '1286220'
    $player = J $temp 'player'; $app = J $temp 'app-data' 'SEST'
    $mno = '3849057685'
    $plan = Get-Content -LiteralPath (J $Edition 'local-content-plan.json') -Raw | ConvertFrom-Json
    foreach ($id in $plan.required_workshop_ids) { if (Test-Path -LiteralPath (J $ModsSource $id)) { Tree (J $ModsSource $id) (J $workshop $id) } }
    Seed-Capture $OldCapture
    Tree (J $GameOriginal) (J $game 'Sea Power_Data' 'StreamingAssets' 'original')
    $plugins = J $workshop '3812461539' 'plugins'
    Seed (J $OldRepo 'integration' 'runtime-fixes' 'SEST.RuntimeFixes.dll') (J $plugins 'SEST.RuntimeFixes.dll')
    Seed (J $OldRepo 'integration' 'ui-followup' 'SEST.ContactsFix.dll') (J $plugins 'SEST.ContactsFix.dll')
    Put (J $workshop '3812461539' 'missions' 'test.ini') 'LEGACY ITEM DATA'
    $settings = J $player 'usersettings.ini'
    $oldText = "[Options]`r`nMusic=0.5`r`n[LoadOrder]`r`nMod1Directory=3812461539,True,3812461539`r`nMod2Directory=3380210757,True,3380210757`r`nMod3Directory=3790594162,True,3790594162`r`nMod4Directory=BrandNewMod,False,0`r`nNumberOfModFiles=4`r`n[Other]`r`nValue=untouched`r`n"
    Put $settings $oldText

    # 1. The PC's starting point: the old installer's enabled Build 261123 profile.
    $package = J $temp 'old-package'
    Seed (J $OldRepo 'integration' 'beta-feature-parity' 'Install-SEST-Beta.ps1') (J $package 'Install-SEST-Beta.ps1')
    $oldReceipt = Get-Content -LiteralPath (J $OldCandidate 'build-receipt.json') -Raw | ConvertFrom-Json
    foreach ($f in @($oldReceipt.files.PSObject.Properties.Name) + @('build-receipt.json')) { Seed (J $OldCandidate $f) (J $package 'payload' $f) }
    $opt = @{ GameRoot=$game; WorkshopContentRoot=$workshop; PlayerDataRoot=$player; AppDataRoot=$app }
    & (J $package 'Install-SEST-Beta.ps1') @opt -Action Stage
    $journalPath = J $app 'BetaCompatibility' 'current.json'
    $journal = Get-Content -LiteralPath $journalPath -Raw | ConvertFrom-Json
    $loader = J $game 'BepInEx' 'config' 'SEST-BetaAnchorChain'
    Put (J $loader 'probe-ready.json') ([ordered]@{format=1;token=$journal.token;enabled=$false;native_sha256=$oldReceipt.target_game_sha256;created_utc=[DateTime]::UtcNow.ToString('o')} | ConvertTo-Json)
    & (J $package 'Install-SEST-Beta.ps1') @opt -Action Enable
    $journal = Get-Content -LiteralPath $journalPath -Raw | ConvertFrom-Json
    Assert ($journal.phase -eq 'enabled') 'old installer did not enable'
    Assert ([IO.File]::ReadAllText((J $loader 'enable.flag')) -ceq 'enable-093-261123-ea653e49') 'old profile flag'
    $settingsEnabled = [IO.File]::ReadAllText($settings)

    # 2. Steam updates the game and author DLLs to the Build 261130 capture.
    Seed-Capture $NewCapture
    Assert ((Hash (J $game 'Sea Power_Data' 'Managed' 'Seapower-Scripts.dll')) -eq 'd3efd98fa563a48c669ce1d2cf83ca87998fd3721abed48df32f62bf8d25a928') 'game update'

    # 3. Steam downloads the updated portable item.
    Tree (J $Edition 'content') (J $workshop $mno)
    Seed (J $Edition 'portable-distribution.json') (J $workshop $mno 'portable-distribution.json')
    $portableBefore = @{}; foreach ($f in Get-ChildItem -LiteralPath (J $workshop $mno) -Recurse -File) { $portableBefore[$f.FullName] = Hash $f.FullName }

    # 4. Continuation: local assembly, manifest, Plan.
    $work = J $temp 'work'; New-Item -ItemType Directory -Path $work | Out-Null
    $item = J $work 'item'; $localReceipt = J $work 'local-content-receipt.json'; $manifest = J $work 'migration-manifest.json'
    Tool 'Build-MNO-LocalContent.ps1' @('-Plan',(J $Edition 'local-content-plan.json'),'-PortableRoot',(J $workshop $mno),'-PortableManifest',(J $Edition 'portable-distribution.json'),'-GameRoot',$game,'-WorkshopRoot',$workshop,'-OutputRoot',$item,'-ReceiptPath',$localReceipt)
    Tool 'Prepare-MNO-Migration.ps1' @('-PortableManifest',(J $Edition 'portable-distribution.json'),'-MaterializedReceipt',$localReceipt,'-Receipt',(J $NewCandidate 'build-receipt.json'),'-Output',$manifest,'-DestinationWorkshopId',$mno)
    $payload = J $temp 'new-payload'
    $newReceipt = Get-Content -LiteralPath (J $NewCandidate 'build-receipt.json') -Raw | ConvertFrom-Json
    foreach ($f in @($newReceipt.files.PSObject.Properties.Name) + @('build-receipt.json')) { Seed (J $NewCandidate $f) (J $payload $f) }
    $margs = @('-DestinationWorkshopId',$mno,'-Manifest',$manifest,'-MaterializedRoot',$item,'-PayloadRoot',$payload,'-Receipt',(J $payload 'build-receipt.json'),'-RepairReceipt',(J $OldCandidate 'build-receipt.json'),'-GameRoot',$game,'-WorkshopRoot',$workshop,'-PlayerRoot',$player,'-AppDataRoot',$app)
    $before = @{}; foreach ($p in @((J $loader 'enable.flag'),(J $loader 'AnchorChain.dll'),(J $game 'BepInEx' 'plugins' 'SEST.BetaSafeBootstrap.dll'),$journalPath,$settings)) { $before[$p] = Hash $p }
    Tool 'migrate-mno-workshop-item.ps1' (@('-Action','Plan') + $margs)
    foreach ($p in $before.Keys) { Assert ((Hash $p) -eq $before[$p]) "Plan changed $p" }

    # 5. Migrate: the new candidate and activation token, the assembled item, the MNO row.
    Tool 'migrate-mno-workshop-item.ps1' (@('-Action','Migrate') + $margs)
    Assert ([IO.File]::ReadAllText((J $loader 'enable.flag')) -ceq 'enable-093-261130-d3efd98f') 'migrated flag is not the Build 261130 token'
    Assert ((Hash (J $loader 'AnchorChain.dll')) -eq $newReceipt.files.'AnchorChain.dll') 'migrated AnchorChain'
    Assert ((Hash (J $game 'BepInEx' 'plugins' 'SEST.BetaSafeBootstrap.dll')) -eq $newReceipt.files.'SEST.BetaSafeBootstrap.dll') 'migrated bootstrap'
    foreach ($n in @('SEST.RuntimeFixes.dll','SEST.ContactsFix.dll','SEST.IdentifyDataPaths.dll')) { Assert ((Hash (J $workshop $mno 'plugins' $n)) -eq $newReceipt.files.$n) "migrated item plugin $n" }
    $receiptDoc = Get-Content -LiteralPath $localReceipt -Raw | ConvertFrom-Json
    foreach ($row in $receiptDoc.files) { Assert ((Hash (J $workshop $mno $row.path)) -eq $row.sha256) "assembled file $($row.path)" }
    $text = [IO.File]::ReadAllText($settings)
    Assert ($text -match "Mod1Directory=$mno,True,$mno" -and $text -match '3812461539,False' -and $text -match 'Value=untouched') 'load order not switched to the MNO item'
    Tool 'migrate-mno-workshop-item.ps1' (@('-Action','Plan') + $margs)   # idempotent: already migrated

    # 6. Restore: the Build 261123 profile, its flag, and the downloaded portable item come back.
    Tool 'migrate-mno-workshop-item.ps1' (@('-Action','Restore') + $margs)
    foreach ($p in $before.Keys) { if ($p -ne $settings) { Assert ((Hash $p) -eq $before[$p]) "Restore did not return $p" } }
    Assert ([IO.File]::ReadAllText($settings) -ceq $settingsEnabled) 'Restore did not return the load order'
    foreach ($p in $portableBefore.Keys) { Assert ((Hash $p) -eq $portableBefore[$p]) "Restore did not return portable $p" }
    Assert ([IO.File]::ReadAllText((J $loader 'enable.flag')) -ceq 'enable-093-261123-ea653e49') 'restored flag'

    # 7. Migrate again after Restore.
    Tool 'migrate-mno-workshop-item.ps1' (@('-Action','Migrate') + $margs)
    Assert ([IO.File]::ReadAllText((J $loader 'enable.flag')) -ceq 'enable-093-261130-d3efd98f') 'reapplied flag'
    Write-Host "Edition migration fixture passed: $checks assertions. Installed bytes only; no game ran."
} finally {
    if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp -Recurse -Force }
}
