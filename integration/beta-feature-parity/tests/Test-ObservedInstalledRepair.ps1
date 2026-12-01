<#
Create a real temporary installer journal with the current references, then
seed a receipt-verified observed prior payload. This tests repair after external
references have changed without running an old installer against newer pins.
The journal is synthetic fixture state, not a recovered historical PC journal.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][string]$Capture,
    [Parameter(Mandatory=$true)][string]$Candidate,
    [Parameter(Mandatory=$true)][string]$RepairPackage,
    [Parameter(Mandatory=$true)][string]$PreviousPayload,
    [Parameter(Mandatory=$true)][string]$PreviousReceipt
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$source = Split-Path -Parent $PSScriptRoot
$repo = Split-Path -Parent (Split-Path -Parent $source)
$temp = Join-Path ([IO.Path]::GetTempPath()) ('SEST-Observed-Repair-Test-' + [guid]::NewGuid().ToString('N'))
$checks = 0
$names = @('AnchorChain.dll', 'SEST.BetaSafeBootstrap.dll', 'SEST.RuntimeFixes.dll', 'SEST.ContactsFix.dll', 'SEST.IdentifyDataPaths.dll')
function J { $p = [string]$args[0]; for ($i=1; $i -lt $args.Count; $i++) { $p = [IO.Path]::Combine($p,[string]$args[$i]) }; return $p }
function Assert([bool]$Ok, [string]$Why) { if (!$Ok) { throw $Why }; $script:checks++ }
function Hash([string]$Path) { if (Test-Path -LiteralPath $Path -PathType Leaf) { return (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant() }; return '' }
function Put([string]$Path, [string]$Text) { New-Item -ItemType Directory -Path (Split-Path -Parent $Path) -Force | Out-Null; [IO.File]::WriteAllText($Path,$Text) }
function Seed-File([string]$From, [string]$To) { New-Item -ItemType Directory -Path (Split-Path -Parent $To) -Force | Out-Null; Copy-Item -LiteralPath $From -Destination $To -Force }
function Read-Receipt([string]$Path, [string]$Payload) {
    $receipt = Get-Content -LiteralPath $Path -Raw | ConvertFrom-Json
    Assert ($receipt.format -eq 1) "Unsupported receipt: $Path"
    $keys = @($receipt.files.PSObject.Properties.Name)
    Assert ($keys.Count -eq $names.Count) "Receipt must contain exactly the five owned DLLs: $Path"
    foreach ($name in $names) {
        Assert ($keys -ccontains $name) "Receipt omits the exact owned name $name"
        $expected = [string]$receipt.files.PSObject.Properties[$name].Value
        Assert ($expected -cmatch '\A[0-9a-f]{64}\z') "Invalid receipt hash for $name"
        Assert ((Hash (J $Payload $name)) -eq $expected) "Receipt does not match supplied payload: $name"
    }
    Assert ([string]$receipt.target_game_sha256 -cmatch '\A[0-9a-f]{64}\z') 'Receipt has no valid native target hash'
    return $receipt
}
function Journal-Invariants($Journal) {
    $copy = $Journal | ConvertTo-Json -Depth 8 | ConvertFrom-Json
    foreach ($entry in $copy.files) { if ($entry.is_code) { $entry.installed_sha256 = '' } }
    return ($copy | ConvertTo-Json -Depth 8 -Compress)
}
function Tree-Hashes([string]$Path) {
    $manifest = @{}
    foreach ($file in @(Get-ChildItem -LiteralPath $Path -File -Recurse -Force)) {
        $manifest[$file.FullName.Substring($Path.Length)] = Hash $file.FullName
    }
    return $manifest
}
function Assert-Retained {
    $current = Get-Content -LiteralPath $stateFile -Raw | ConvertFrom-Json
    Assert ((Journal-Invariants $current) -ceq $journalInvariant) 'Repair changed original journal fields, token, or backup metadata'
    $now = Tree-Hashes $backup
    Assert ($now.Count -eq $backupHashes.Count) 'Repair added or removed original backup files'
    foreach ($key in $backupHashes.Keys) { Assert ($now.ContainsKey($key) -and $now[$key] -eq $backupHashes[$key]) "Original backup changed: $key" }
    Assert ((Hash $settings) -eq $enabledSettingsHash) 'Repair changed user settings'
    Assert (!(Test-Path -LiteralPath $local)) 'Repair recreated the migrated local Identify folder'
    foreach ($path in $frozen.Keys) { Assert ((Hash $path) -eq $frozen[$path]) "Repair changed a native, author, content, save, or Identify data file: $path" }
}
function Assert-NewPayload {
    $repaired = Get-Content -LiteralPath $stateFile -Raw | ConvertFrom-Json
    foreach ($name in $names) {
        Assert ((Hash $codePaths[$name]) -eq $new.files.PSObject.Properties[$name].Value) "Successful repair has wrong payload: $name"
        Assert (@($repaired.files | Where-Object { $_.name -ceq $name -and $_.installed_sha256 -eq $new.files.PSObject.Properties[$name].Value }).Count -eq 1) "Successful repair has wrong journal hash: $name"
    }
    Assert ([IO.File]::ReadAllText((J $loader 'AnchorChain.sha256')) -ceq $new.files.PSObject.Properties['AnchorChain.dll'].Value) 'Successful repair has wrong loader hash'
    Assert ([IO.File]::ReadAllText((J $loader 'enable.flag')) -ceq $enabledFlagText) 'Successful repair has wrong activation token'
}
try {
    $Capture = (Resolve-Path -LiteralPath $Capture).ProviderPath
    $Candidate = (Resolve-Path -LiteralPath $Candidate).ProviderPath
    $RepairPackage = (Resolve-Path -LiteralPath $RepairPackage).ProviderPath
    $PreviousPayload = (Resolve-Path -LiteralPath $PreviousPayload).ProviderPath
    $PreviousReceipt = (Resolve-Path -LiteralPath $PreviousReceipt).ProviderPath
    $receipt = Read-Receipt (J $Candidate 'build-receipt.json') $Candidate
    $previous = Read-Receipt $PreviousReceipt $PreviousPayload
    $new = Read-Receipt (J $RepairPackage 'payload' 'build-receipt.json') (J $RepairPackage 'payload')
    Assert ($previous.target_game_sha256 -eq $receipt.target_game_sha256) 'Observed prior payload targets a different native game build'
    Assert ($new.target_game_sha256 -eq $receipt.target_game_sha256) 'Repair package targets a different native game build'
    foreach ($name in $names) { Assert ($receipt.files.PSObject.Properties[$name].Value -eq $new.files.PSObject.Properties[$name].Value) "Repair package differs from candidate: $name" }
    $package = J $temp 'package'
    $installer = J $package 'Install-SEST-Beta.ps1'
    Seed-File (J $source 'Install-SEST-Beta.ps1') $installer
    foreach ($name in $names + @('build-receipt.json')) { Seed-File (J $Candidate $name) (J $package 'payload' $name) }
    $game = J $temp 'steamapps' 'common' 'Sea Power'
    $workshop = J $temp 'steamapps' 'workshop' 'content' '1286220'
    $frozen = @{}
    foreach ($name in @('Seapower-Scripts.dll','Noesis.NoesisGUI.dll','UnityEngine.CoreModule.dll','UnityEngine.InputLegacyModule.dll','UnityEngine.IMGUIModule.dll')) {
        $dest = J $game 'Sea Power_Data' 'Managed' $name
        Seed-File (J $Capture 'references' 'managed' $name) $dest; $frozen[$dest] = Hash $dest
    }
    foreach ($name in @('0Harmony.dll','BepInEx.dll','Mono.Cecil.dll')) {
        $dest = J $game 'BepInEx' 'core' $name
        Seed-File (J $Capture 'references' 'bepinex' 'core' $name) $dest; $frozen[$dest] = Hash $dest
    }
    $dest = J $game 'BepInEx' 'plugins' 'AnchorChain.Preloader.dll'
    Seed-File (J $Capture 'references' 'bepinex' 'plugins' 'AnchorChain.Preloader.dll') $dest; $frozen[$dest] = Hash $dest
    $ids = [ordered]@{
        '3380210757'='AnchorChain.dll'; '3790594162'='IdentifyExpanded.dll'; '3807187341'='CombatCosts.dll'
        '3819427362'='ContactLog.dll'; '3818251045'='SeaPowerSquadPanel.dll'; '3826396311'='SeaPowerPopOut.dll'
    }
    foreach ($id in $ids.Keys) {
        $dest = J $workshop $id $ids[$id]
        Seed-File (J $Capture 'references' 'workshop' 'library-1' $id $ids[$id]) $dest; $frozen[$dest] = Hash $dest
    }
    $plugins = J $workshop '3812461539' 'plugins'
    Seed-File (J $repo 'integration' 'runtime-fixes' 'SEST.RuntimeFixes.dll') (J $plugins 'SEST.RuntimeFixes.dll')
    Seed-File (J $repo 'integration' 'ui-followup' 'SEST.ContactsFix.dll') (J $plugins 'SEST.ContactsFix.dll')
    $originalRuntime = Hash (J $plugins 'SEST.RuntimeFixes.dll')
    $originalUi = Hash (J $plugins 'SEST.ContactsFix.dll')
    $mission = J $workshop '3812461539' 'missions' 'test.ini'; Put $mission 'MISSION DATA MUST STAY'; $frozen[$mission] = Hash $mission
    $saves = J $temp 'player' 'saves' 'campaign.sav'; Put $saves 'SAVE MUST STAY'; $frozen[$saves] = Hash $saves
    $settings = J $temp 'player' 'usersettings.ini'
    $oldText = "[Options]`r`nMusic=0.5`r`n[LoadOrder]`r`nMod1Directory=3812461539,True,3812461539`r`nMod2Directory=3380210757,True,3380210757`r`nMod3Directory=3790594162,True,3790594162`r`nMod4Directory=IdentifyExpanded,False,0`r`nNumberOfModFiles=4`r`n[Other]`r`nValue=untouched`r`n"
    Put $settings $oldText
    $local = J $game 'Sea Power_Data' 'StreamingAssets' 'IdentifyExpanded'
    $localAudio = J $local 'audio' 'broadcast' 'track.mp3'; Put $localAudio 'LOCAL AUDIO'
    Put (J $local '_info.ini') '[Language_en]'
    $appRoot = J $temp 'app-data' 'SEST'
    $redirected = J $appRoot 'IdentifyExpanded' 'audio' 'broadcast' 'track.mp3'; Put $redirected 'OLDER REDIRECTED AUDIO'
    $options = @{ GameRoot=$game; WorkshopContentRoot=$workshop; PlayerDataRoot=(J $temp 'player'); AppDataRoot=$appRoot }
    & $installer @options -Action Stage -Quiet
    $stateFile = J $appRoot 'BetaCompatibility' 'current.json'
    $state = Get-Content -LiteralPath $stateFile -Raw | ConvertFrom-Json
    Assert ($state.phase -eq 'staged') 'Fixture installer did not stage'
    $loader = J $game 'BepInEx' 'config' 'SEST-BetaAnchorChain'
    # This menu proof is fixture input. No game or bootstrap is executed.
    $proof = [ordered]@{ format=1; token=$state.token; enabled=$false; native_sha256=$receipt.target_game_sha256; created_utc=[DateTime]::UtcNow.ToString('o') }
    Put (J $loader 'probe-ready.json') ($proof | ConvertTo-Json)
    & $installer @options -Action Enable -Quiet
    $state = Get-Content -LiteralPath $stateFile -Raw | ConvertFrom-Json
    Assert ($state.phase -eq 'enabled') 'Fixture installer did not enable'
    $backup = J $appRoot 'BetaCompatibility' 'backups' $state.token
    $backupHashes = Tree-Hashes $backup
    $journalInvariant = Journal-Invariants $state
    $enabledSettingsHash = Hash $settings
    $enabledFlagText = [IO.File]::ReadAllText((J $loader 'enable.flag'))
    Assert ([IO.File]::ReadAllText($redirected) -ceq 'LOCAL AUDIO') 'Fixture did not perform the real Identify migration'
    $frozen[$redirected] = Hash $redirected
    $frozen[(J $loader 'probe-token.txt')] = Hash (J $loader 'probe-token.txt')
    $frozen[(J $loader 'probe-ready.json')] = Hash (J $loader 'probe-ready.json')
    $codePaths = [ordered]@{
        'AnchorChain.dll'=(J $loader 'AnchorChain.dll')
        'SEST.BetaSafeBootstrap.dll'=(J $game 'BepInEx' 'plugins' 'SEST.BetaSafeBootstrap.dll')
        'SEST.RuntimeFixes.dll'=(J $plugins 'SEST.RuntimeFixes.dll')
        'SEST.ContactsFix.dll'=(J $plugins 'SEST.ContactsFix.dll')
        'SEST.IdentifyDataPaths.dll'=(J $plugins 'SEST.IdentifyDataPaths.dll')
    }
    # Seed only exact prior owned bytes plus their installed hash fields and
    # loader hash sidecar. Preserve the real fixture's restore lineage.
    foreach ($name in $names) {
        $entries = @($state.files | Where-Object { $_.name -ceq $name -and $_.is_code })
        Assert ($entries.Count -eq 1) "Fixture journal lacks one owned entry: $name"
        Seed-File (J $PreviousPayload $name) $codePaths[$name]
        $entries[0].installed_sha256 = $previous.files.PSObject.Properties[$name].Value
    }
    Put $stateFile ($state | ConvertTo-Json -Depth 8)
    Put (J $loader 'AnchorChain.sha256') $previous.files.PSObject.Properties['AnchorChain.dll'].Value
    $seededJournalHash = Hash $stateFile
    Assert-Retained
    $repairScript = J $RepairPackage 'Repair-SEST-Beta-Startup.ps1'
    $fault = [pscustomobject]@{ Fired=$false; CopiesBeforeFailure=0; PayloadRoot=(J $RepairPackage 'payload'); PayloadPath=(J $RepairPackage 'payload' 'SEST.RuntimeFixes.dll') }
    try {
        function Copy-Item {
            [CmdletBinding()]param([string]$LiteralPath,[string]$Destination,[switch]$Force)
            if (!$fault.Fired -and $LiteralPath -eq $fault.PayloadPath) { $fault.Fired=$true; throw 'Synthetic observed-repair copy failure' }
            if (!$fault.Fired -and (Split-Path -Parent $LiteralPath) -eq $fault.PayloadRoot) { $fault.CopiesBeforeFailure++ }
            Microsoft.PowerShell.Management\Copy-Item @PSBoundParameters
        }
        $blocked = $false
        try { & $repairScript @options } catch { $blocked = $_.Exception.Message -match 'Synthetic observed-repair copy failure' }
        Assert ($blocked -and $fault.Fired -and $fault.CopiesBeforeFailure -eq 2) 'Repair did not fail after the first two owned replacements'
    } finally { Remove-Item -LiteralPath 'Function:\Copy-Item' }
    foreach ($name in $names) { Assert ((Hash $codePaths[$name]) -eq $previous.files.PSObject.Properties[$name].Value) "Failed repair did not restore the observed prior $name" }
    Assert ((Hash $stateFile) -eq $seededJournalHash) 'Failed repair did not restore the exact seeded journal bytes'
    Assert ([IO.File]::ReadAllText((J $loader 'AnchorChain.sha256')) -ceq $previous.files.PSObject.Properties['AnchorChain.dll'].Value) 'Failed repair changed the previous loader hash'
    Assert (!(Test-Path -LiteralPath (J $loader 'enable.flag'))) 'Failed repair left activation enabled'
    Assert-Retained
    & $repairScript @options
    Assert-NewPayload
    Assert-Retained
    & $repairScript @options
    Assert-NewPayload
    Assert-Retained
    $beforeRejectedJournal = Hash $stateFile
    Put $codePaths['AnchorChain.dll'] 'UNREVIEWED OBSERVED-REPAIR FIXTURE BYTES'
    $blocked = $false
    try { & $repairScript @options } catch { $blocked = $_.Exception.Message -match 'not a reviewed beta candidate' }
    Assert $blocked 'Repair accepted unknown installed bytes'
    Assert ([IO.File]::ReadAllText($codePaths['AnchorChain.dll']) -ceq 'UNREVIEWED OBSERVED-REPAIR FIXTURE BYTES') 'Rejected repair overwrote unknown installed bytes'
    Assert (!(Test-Path -LiteralPath (J $loader 'enable.flag'))) 'Rejected repair left activation enabled'
    Assert ((Hash $stateFile) -eq $beforeRejectedJournal) 'Rejected repair changed the journal'
    foreach ($name in $names | Where-Object { $_ -ne 'AnchorChain.dll' }) { Assert ((Hash $codePaths[$name]) -eq $new.files.PSObject.Properties[$name].Value) "Rejected repair changed $name" }
    Assert-Retained
    Seed-File (J $RepairPackage 'payload' 'AnchorChain.dll') $codePaths['AnchorChain.dll']
    & $installer @options -Action Restore -Quiet
    Assert ((Hash (J $plugins 'SEST.RuntimeFixes.dll')) -eq $originalRuntime) 'Restore lost the original runtime'
    Assert ((Hash (J $plugins 'SEST.ContactsFix.dll')) -eq $originalUi) 'Restore lost the original UI'
    foreach ($name in @('AnchorChain.dll','SEST.BetaSafeBootstrap.dll','SEST.IdentifyDataPaths.dll')) { Assert (!(Test-Path -LiteralPath $codePaths[$name])) "Restore retained an added owned file: $name" }
    Assert ([IO.File]::ReadAllText($settings) -ceq $oldText) 'Restore lost original settings'
    Assert ([IO.File]::ReadAllText($localAudio) -ceq 'LOCAL AUDIO') 'Restore lost original local Identify data'
    foreach ($path in $frozen.Keys | Where-Object { $_ -notin @((J $loader 'probe-token.txt'), (J $loader 'probe-ready.json')) }) { Assert ((Hash $path) -eq $frozen[$path]) "Restore changed a retained file: $path" }
    Write-Host "Observed prior payload repair fixture passed: $checks assertions; five receipt-verified prior DLLs, current references, temporary installer-created journal."
    Write-Host ('Previous receipt SHA256: ' + (Hash $PreviousReceipt))
    Write-Host 'This fixture did not recover a historical journal, inspect a live PC, run the game, or establish gameplay acceptance.'
} finally { if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp -Recurse -Force } }
