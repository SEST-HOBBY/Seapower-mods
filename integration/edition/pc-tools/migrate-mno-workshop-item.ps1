#Requires -Version 5.1
<#
SEST-DEV. Explicit, reversible migration of an ENABLED journalled R16 profile.
Plan is read-only. Migrate installs to an already downloaded real NEW item ID.
Restore returns to the observed pre-migration profile and original portable item.
Recover rolls back an interrupted known transaction. This is not a fresh installer,
Steam item creator, uploader, game launcher, or proof of gameplay acceptance.
#>
[CmdletBinding()]
param(
    [ValidateSet('Plan','Migrate','Restore','Recover','Status')][string]$Action='Plan',
    [Parameter(Mandatory=$true)][string]$DestinationWorkshopId,
    [Parameter(Mandatory=$true)][string]$GameRoot,
    [Parameter(Mandatory=$true)][string]$WorkshopRoot,
    [Parameter(Mandatory=$true)][string]$PlayerRoot,
    [Parameter(Mandatory=$true)][string]$AppDataRoot,
    [string]$Manifest='', [string]$MaterializedRoot='', [string]$PayloadRoot='',
    [string]$Receipt='', [string]$RepairReceipt='', [string]$MigrationRoot=''
)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot 'MNO-Migration.Common.ps1')
. (Join-Path $PSScriptRoot 'MNO-Migration.Paths.ps1')
$null=MId $DestinationWorkshopId
$fixedReserved=@('3812461539','3380210757','3790594162','3807187341','3819427362','3818251045','3826396311','3826122523','3833019654','3843688859')
if($DestinationWorkshopId -in $fixedReserved){throw 'Destination must be the owner-selected NEW MNO item, not a legacy or author dependency item.'}
$GameRoot=MRoot $GameRoot; $WorkshopRoot=MRoot $WorkshopRoot; $PlayerRoot=MRoot $PlayerRoot; $AppDataRoot=MRoot $AppDataRoot
$roots=@($GameRoot,$WorkshopRoot,$PlayerRoot,$AppDataRoot)
for($i=0;$i -lt $roots.Count;$i++){for($j=$i+1;$j -lt $roots.Count;$j++){if((MWithin $roots[$i] $roots[$j]) -or (MWithin $roots[$j] $roots[$i])){throw 'Game, Workshop, Player and AppData roots must be separate non-overlapping directories.'}}}
if(!$MigrationRoot){$MigrationRoot=MJoin $AppDataRoot 'MNO-Migrations'}
$MigrationRoot=MRoot $MigrationRoot $false
foreach($root in @($GameRoot,$WorkshopRoot,$PlayerRoot,(MJoin $AppDataRoot 'BetaCompatibility'),(MJoin $AppDataRoot 'IdentifyExpanded'))){if((MWithin $MigrationRoot $root) -or (MWithin $root $MigrationRoot)){throw 'MigrationRoot must be outside game/Workshop/player and legacy journal/data paths.'}}
$target=MJoin $WorkshopRoot $DestinationWorkshopId; $legacy=MJoin $WorkshopRoot '3812461539'
$loader=MJoin $GameRoot 'BepInEx/config/SEST-BetaAnchorChain'; $legacyState=MJoin $AppDataRoot 'BetaCompatibility/current.json'
$native=MJoin $GameRoot 'Sea Power_Data/Managed/Seapower-Scripts.dll'
$owner=[ordered]@{format='mno-migration-root/1';game_root=$GameRoot;workshop_root=$WorkshopRoot;player_root=$PlayerRoot;app_data_root=$AppDataRoot}
$shared=[ordered]@{
    anchor=(MJoin $loader 'AnchorChain.dll'); bootstrap=(MJoin $GameRoot 'BepInEx/plugins/SEST.BetaSafeBootstrap.dll')
    sidecar=(MJoin $loader 'AnchorChain.sha256'); flag=(MJoin $loader 'enable.flag'); journal=$legacyState
    optout=(MJoin $AppDataRoot 'BetaCompatibility/features-off.json'); settings=(MJoin $PlayerRoot 'usersettings.ini')
}
$oldCode=[ordered]@{'AnchorChain.dll'=$shared.anchor;'SEST.BetaSafeBootstrap.dll'=$shared.bootstrap
    'SEST.RuntimeFixes.dll'=(MJoin $legacy 'plugins/SEST.RuntimeFixes.dll');'SEST.ContactsFix.dll'=(MJoin $legacy 'plugins/SEST.ContactsFix.dll');'SEST.IdentifyDataPaths.dll'=(MJoin $legacy 'plugins/SEST.IdentifyDataPaths.dll')}
$external=[ordered]@{
    'Seapower-Scripts.dll'=$native;'Noesis.NoesisGUI.dll'=(MJoin $GameRoot 'Sea Power_Data/Managed/Noesis.NoesisGUI.dll')
    'UnityEngine.CoreModule.dll'=(MJoin $GameRoot 'Sea Power_Data/Managed/UnityEngine.CoreModule.dll');'UnityEngine.InputLegacyModule.dll'=(MJoin $GameRoot 'Sea Power_Data/Managed/UnityEngine.InputLegacyModule.dll');'UnityEngine.IMGUIModule.dll'=(MJoin $GameRoot 'Sea Power_Data/Managed/UnityEngine.IMGUIModule.dll')
    'BepInEx.dll'=(MJoin $GameRoot 'BepInEx/core/BepInEx.dll');'Mono.Cecil.dll'=(MJoin $GameRoot 'BepInEx/core/Mono.Cecil.dll');'0Harmony.dll'=(MJoin $GameRoot 'BepInEx/core/0Harmony.dll')
    'AnchorChain.Preloader.dll'=(MJoin $GameRoot 'BepInEx/plugins/AnchorChain.Preloader.dll');'AnchorChain.dll'=(MJoin $WorkshopRoot '3380210757/AnchorChain.dll')
    'IdentifyExpanded.dll'=(MJoin $WorkshopRoot '3790594162/IdentifyExpanded.dll');'CombatCosts.dll'=(MJoin $WorkshopRoot '3807187341/CombatCosts.dll');'ContactLog.dll'=(MJoin $WorkshopRoot '3819427362/ContactLog.dll');'SeaPowerSquadPanel.dll'=(MJoin $WorkshopRoot '3818251045/SeaPowerSquadPanel.dll');'SeaPowerPopOut.dll'=(MJoin $WorkshopRoot '3826396311/SeaPowerPopOut.dll')
}
function Same-Roots($Data) {
    foreach($key in @('game_root','workshop_root','player_root','app_data_root')){if([string]$Data.$key -ine [string]$owner[$key]){throw "Migration state belongs to another installation: $key"}}
}
function Check-Owner {
    if(Test-Path -LiteralPath $MigrationRoot){
        $p=MJoin $MigrationRoot 'owner.json'
        if(!(Test-Path -LiteralPath $p -PathType Leaf)){if(@(Get-ChildItem -LiteralPath $MigrationRoot -Force | Where-Object {$_.Name -ne '.lock' -or $_.PSIsContainer -or $_.Length -ne 0}).Count){throw 'Nonempty MigrationRoot has no recognised owner file.'};return}
        $o=MRead $p; if($o.format -cne $owner.format){throw 'Unknown MigrationRoot owner format.'}; Same-Roots $o
    }
}
function Load-Active {
    $path=MJoin $MigrationRoot 'active.json'; if(!(Test-Path -LiteralPath $path)){return $null}
    $active=MRead $path
    if($active.format -cne 'mno-migration-active/1' -or $active.token -cnotmatch '\A[0-9a-f]{32}\z' -or $active.destination_workshop_id -cne $DestinationWorkshopId){throw 'Active migration belongs to a different destination or has invalid metadata.'}
    $script:tx=MJoin $MigrationRoot $active.token; $script:statePath=MJoin $tx 'state.json';$s=MRead $statePath
    if($s.format -cne 'mno-item-migration-state/1' -or $s.token -cne $active.token -or $s.destination_workshop_id -cne $DestinationWorkshopId -or $s.legacy_token -cnotmatch '\A[0-9a-f]{32}\z'){throw 'Invalid migration transaction identity.'}
    Same-Roots $s
    $null=MSha $s.target_game_sha256; $null=MSha $s.manifest_sha256
    foreach($field in @('restore_settings_sha256','restore_input_settings_sha256')){if($s.$field -cne ''){$null=MSha $s.$field}}
    if([bool]$s.restore_settings_sha256 -ne [bool]$s.restore_input_settings_sha256){throw 'Incomplete restore snapshot binding.'}
    if($s.phase -eq 'restoring' -and !$s.restore_settings_sha256){throw 'Restoring state has no bound settings snapshots.'}
    if($s.phase -notin @('prepared','applying','migrated','restoring','restored','rolled_back','rollback_failed')){throw 'Unknown migration phase.'}
    $s.portable_files=@(MRows $s.portable_files);$s.materialized_files=@(MRows $s.materialized_files);$s.legacy_files=@(MRows $s.legacy_files);$s.legacy_backup_files=@(MRows $s.legacy_backup_files -AllowEmpty)
    if(@($s.snapshots).Count -ne $shared.Count){throw 'Wrong shared-file snapshot count.'}
    $seen=@{};foreach($entry in $s.snapshots){if(@($shared.Keys) -cnotcontains $entry.name -or $seen.ContainsKey($entry.name) -or $entry.existed -isnot [bool]){throw 'Invalid shared-file snapshot.'};$seen[$entry.name]=$true;$null=MSha $entry.after_sha256;if($entry.existed){$null=MSha $entry.before_sha256}elseif($entry.before_sha256 -cne ''){throw 'Unexpected original hash.'}}
    $s
}
function Save-State([string]$Phase){$script:state.phase=$Phase;$script:state.updated_utc=[DateTime]::UtcNow.ToString('o');MJson $statePath $state}
function Paths-ForTransaction {
    # Short same-parent names leave room for Windows' existing item-relative paths.
    $swap=MSwapPaths $WorkshopRoot $state.token
    $script:ready=$swap.ready;$script:parked=$swap.parked;$script:retired=$swap.retired
    $script:originalBackup=MJoin $AppDataRoot ('BetaCompatibility/backups/'+$state.legacy_token)
}
function Check-Backups {
    MExactTree (MJoin $tx 'original-item') $state.portable_files
    MExactTree $originalBackup $state.legacy_backup_files
    MExactTree $legacy $state.legacy_files
    if($state.restore_settings_sha256){
        if((MHash (MJoin $tx 'restore-settings')) -ne $state.restore_settings_sha256 -or (MHash (MJoin $tx 'restore-input-settings')) -ne $state.restore_input_settings_sha256){throw 'Retained restore settings snapshot changed.'}
    }
    foreach($entry in $state.snapshots){
        $before=MJoin $tx ('before/'+$entry.name);$after=MJoin $tx ('after/'+$entry.name)
        if($entry.existed -and (MHash $before) -ne $entry.before_sha256){throw "Original migration backup changed: $($entry.name)"}
        if(!$entry.existed -and (Test-Path -LiteralPath $before)){throw 'Unexpected original backup file.'}
        if((MHash $after) -ne $entry.after_sha256){throw "Prepared migration file changed: $($entry.name)"}
    }
}
function Check-Shared([string]$Which,[switch]$FlexibleSettings,[switch]$AllowLegacyDisabledFlag) {
    foreach($entry in $state.snapshots){
        if($FlexibleSettings -and $entry.name -eq 'settings'){
            if((MSettingsRows $shared.settings) -cne (MSettingsRows (MJoin $tx 'after/settings'))){throw 'LoadOrder changed after migration; restore refuses to overwrite it.'};continue
        }
        $expected=$entry.after_sha256;if($Which -eq 'before'){$expected=$entry.before_sha256}
        if($AllowLegacyDisabledFlag -and $entry.name -eq 'flag' -and !(Test-Path -LiteralPath $shared.flag) -and (MHash ($shared.flag+'.disabled')) -eq $entry.after_sha256){continue}
        if((MHash $shared[$entry.name]) -ne $expected){throw "Shared installed file differs from $Which snapshot: $($entry.name)"}
    }
}
function Check-Applied([switch]$AllowLegacyDisabledFlag) {
    Check-Backups; MExactTree $target $state.materialized_files; Check-Shared 'after' -FlexibleSettings -AllowLegacyDisabledFlag:$AllowLegacyDisabledFlag
    if((MHash $native) -ne $state.target_game_sha256){throw 'Native game build changed; this transaction supports only the build its receipt targets.'}
}
function Remove-KnownTree([string]$Path,$Rows){if(Test-Path -LiteralPath $Path){MExactTree $Path $Rows;Remove-Item -LiteralPath $Path -Recurse -Force}}
function Check-RollbackSafe {
    Check-Backups
    if((MHash $native) -ne $state.target_game_sha256){throw 'Native game changed during the transaction; automatic recovery will not reactivate another build.'}
    foreach($entry in $state.snapshots){
        $actual=MHash $shared[$entry.name]
        $known=@($entry.before_sha256,$entry.after_sha256)
        if($entry.name -eq 'flag'){$known+=@('')}
        if($entry.name -eq 'settings' -and $state.restore_settings_sha256){$known+=@($state.restore_settings_sha256,$state.restore_input_settings_sha256)}
        if($actual -notin $known){throw "Unknown shared bytes prevent automatic rollback: $($entry.name)"}
    }
    foreach($path in @($target,$ready,$parked,$retired)){
        if(!(Test-Path -LiteralPath $path)){continue}
        try {MExactTree $path $state.portable_files} catch {MExactTree $path $state.materialized_files}
    }
}
function Rollback-Before([string]$FinalPhase='rolled_back') {
    Check-RollbackSafe
    if(Test-Path -LiteralPath $shared.flag){Remove-Item -LiteralPath $shared.flag -Force}
    if(Test-Path -LiteralPath $target){
        $already=$true;try{MExactTree $target $state.portable_files}catch{$already=$false}
        if(!$already){Remove-KnownTree $target $state.materialized_files}
    }
    if(!(Test-Path -LiteralPath $target)){
        if(Test-Path -LiteralPath $parked){MExactTree $parked $state.portable_files;Move-Item -LiteralPath $parked -Destination $target}
        else{MCopyTree (MJoin $tx 'original-item') $target $state.portable_files}
    }
    foreach($entry in $state.snapshots | Where-Object {$_.name -ne 'flag'}){
        $dest=$shared[$entry.name]
        if($entry.name -eq 'settings' -and $FinalPhase -eq 'restored' -and $state.restore_settings_sha256){MCopy (MJoin $tx 'restore-settings') $dest}
        elseif($entry.existed){MCopy (MJoin $tx ('before/'+$entry.name)) $dest}elseif(Test-Path -LiteralPath $dest){Remove-Item -LiteralPath $dest -Force}
    }
    MExactTree $target $state.portable_files;Check-Backups
    $flag=@($state.snapshots | Where-Object {$_.name -eq 'flag'})[0]
    if($flag.existed){MCopy (MJoin $tx 'before/flag') $shared.flag}
    foreach($entry in $state.snapshots){$expected=$entry.before_sha256;if($entry.name -eq 'settings' -and $FinalPhase -eq 'restored' -and $state.restore_settings_sha256){$expected=$state.restore_settings_sha256};if((MHash $shared[$entry.name]) -ne $expected){throw 'Rollback file verification failed.'}}
    Remove-KnownTree $ready $state.materialized_files;Remove-KnownTree $parked $state.portable_files;Remove-KnownTree $retired $state.materialized_files
    Save-State $FinalPhase
}
function Receipt-And-Manifest {
    foreach($value in @($Manifest,$MaterializedRoot,$PayloadRoot,$Receipt,$RepairReceipt)){if(!$value){throw 'Plan/Migrate require -Manifest, -MaterializedRoot, -PayloadRoot, -Receipt and -RepairReceipt.'}}
    $script:MaterializedRoot=MRoot $MaterializedRoot;$script:PayloadRoot=MRoot $PayloadRoot
    foreach($inputRoot in @($MaterializedRoot,$PayloadRoot)){foreach($installedRoot in @($GameRoot,$WorkshopRoot,$PlayerRoot,$AppDataRoot,$MigrationRoot)){if((MWithin $inputRoot $installedRoot) -or (MWithin $installedRoot $inputRoot)){throw 'Source staging/payload roots must be separate from installed and backup trees.'}}}
    $manifestInput=MRead $Manifest -Bound;$receiptInput=MRead $Receipt -Bound
    $script:manifestData=$manifestInput.document;$script:receiptData=$receiptInput.document;$script:manifestSha=$manifestInput.sha256;$script:receiptSha=$receiptInput.sha256;$script:candidate=MOwnMap $receiptData.files
    MFormat1 $receiptData.format
    if($manifestData.format -cne 'mno-item-migration/1' -or $manifestData.steam_app_id -cne '1286220' -or $manifestData.legacy_workshop_id -cne '3812461539'){throw 'Unsupported candidate or migration manifest format.'}
    if($manifestData.destination_workshop_id -and $manifestData.destination_workshop_id -cne $DestinationWorkshopId){throw 'Manifest is bound to another real Workshop ID.'}
    foreach($id in $manifestData.reserved_workshop_ids){$null=MId $id;if($DestinationWorkshopId -ceq $id){throw 'Destination is a declared dependency, not the new item.'}}
    if($receiptSha -ne (MSha $manifestData.candidate_receipt_sha256)){throw 'Candidate receipt does not match migration manifest.'}
    if($receiptData.target_game_sha256 -cne 'd3efd98fa563a48c669ce1d2cf83ca87998fd3721abed48df32f62bf8d25a928' -or $manifestData.target_game_sha256 -cne $receiptData.target_game_sha256 -or $manifestData.activation_flag -cne 'enable-093-261130-d3efd98f' -or $manifestData.previous_target_game_sha256 -cne 'ea653e49632dbaaad16d33b9c51d79b3eec420e7c41954dbcd09d19157beb65a' -or $manifestData.previous_activation_flag -cne 'enable-093-261123-ea653e49'){throw 'Only the reviewed beta Build 261130 target/activation, migrating from the Build 261123 profile, is supported.'}
    foreach($name in $candidate.Keys){if((MHash (MJoin $PayloadRoot $name)) -ne $candidate[$name]){throw "Candidate payload does not match receipt: $name"}}
    foreach($name in $external.Keys){if((MHash $external[$name]) -ne (MSha $receiptData.captured_references.PSObject.Properties[$name].Value)){throw "External/native reference differs from candidate receipt: $name"}}
    $script:portableDeclared=@(MRows $manifestData.portable_files);$script:materializedDeclared=@(MRows $manifestData.materialized_files)
    $m=@{};foreach($row in $materializedDeclared){$m[$row.path]=$row}
    foreach($row in $portableDeclared){if(!$m.ContainsKey($row.path) -or $m[$row.path].path -cne $row.path -or $m[$row.path].sha256 -ne $row.sha256 -or $m[$row.path].bytes -ne $row.bytes){throw "Portable file differs in materialized list: $($row.path)"}}
    foreach($name in @('SEST.RuntimeFixes.dll','SEST.ContactsFix.dll','SEST.IdentifyDataPaths.dll')){$path='plugins/'+$name;if(!$m.ContainsKey($path) -or $m[$path].sha256 -ne $candidate[$name]){throw "Materialized plugin differs from candidate: $name"};if(@($portableDeclared | Where-Object {$_.path -ceq $path -and $_.sha256 -eq $candidate[$name]}).Count -ne 1){throw 'Portable tree must carry the same three candidate plugins.'}}
    foreach($row in $materializedDeclared){$parts=$row.path.ToLowerInvariant().Split('/');if($parts[-1] -in @('sest-setup.ps1','sest-workshop-features.ps1','install-sest-beta.ps1','repair-sest-beta-startup.ps1','setup - double-click me.cmd') -or $parts -contains 'beta-support'){throw 'New item contains a legacy fixed-item setup/repair entrypoint.'}}
    $script:materializedFiles=@(MDeclaredTree $MaterializedRoot $materializedDeclared @{'portable-distribution.json'=$manifestData.portable_manifest_sha256;'local-content-receipt.json'=$manifestData.materialized_manifest_sha256})
}
function Check-OriginalJournal {
    if(!(Test-Path -LiteralPath $legacyState -PathType Leaf)){throw 'This first migration supports an existing enabled R16 journal only; fresh installation is not implemented.'}
    $startHashes=@{};foreach($key in $shared.Keys){$startHashes[$key]=MHash $shared[$key]}
    $journalInput=MRead $legacyState -Bound;$script:journal=$journalInput.document
    if($journalInput.sha256 -ne $startHashes.journal){throw 'Original journal changed while being read.'}
    MFormat1 $journal.format
    if($journal.phase -cne 'enabled' -or $journal.token -cnotmatch '\A[0-9a-f]{32}\z' -or $journal.game_root -ine $GameRoot -or $journal.workshop_root -ine $WorkshopRoot){throw 'Expected the enabled original format1 R16 journal for these exact game/Workshop roots.'}
    if(Test-Path -LiteralPath $shared.optout){throw 'Existing beta opt-out marker found; migration will not override an off choice.'}
    if(!(Test-Path -LiteralPath $shared.flag -PathType Leaf) -or [IO.File]::ReadAllText($shared.flag) -cne $manifestData.previous_activation_flag){throw 'Expected the enabled Build 261123 R16 activation token.'}
    $backup=MJoin $AppDataRoot ('BetaCompatibility/backups/'+$journal.token)
    $names=@($oldCode.Keys)+@('AnchorChain.sha256','probe-token.txt','probe-ready.json','enable.flag');$seen=@{};$installed=@{}
    if(@($journal.files).Count -ne 9){throw 'Original journal must contain exactly the nine known file entries.'}
    foreach($entry in $journal.files){
        if($names -cnotcontains $entry.name -or $seen.ContainsKey($entry.name) -or $entry.existed -isnot [bool] -or $entry.is_code -isnot [bool]){throw 'Original journal has an invalid/duplicate file entry.'};$seen[$entry.name]=$true
        if($entry.is_code -ne $oldCode.Contains($entry.name)){throw 'Original journal code ownership is inconsistent.'}
        if($entry.existed){if((MHash (MJoin $backup 'files' $entry.name)) -ne (MSha $entry.original_sha256)){throw "Original Stage backup is missing or changed: $($entry.name)"}}
        elseif($entry.original_sha256 -cne ''){throw 'Original journal records a hash for a file that did not exist.'}
        if($entry.is_code){$installed[$entry.name]=MSha $entry.installed_sha256;if((MHash $oldCode[$entry.name]) -ne $installed[$entry.name]){throw "Installed legacy code differs from original journal: $($entry.name)"}}
    }
    $admissionInput=MRead $RepairReceipt -Bound;$admission=$admissionInput.document;$script:admissionSha=$admissionInput.sha256;MFormat1 $admission.format
    $maps=[Collections.Generic.List[object]]::new();$maps.Add($candidate)
    if($admission.PSObject.Properties['files']){
        if($admission.target_game_sha256 -cne $receiptData.target_game_sha256 -and $admission.target_game_sha256 -cne $manifestData.previous_target_game_sha256){throw 'Previous receipt targets another native game.'};$maps.Add((MOwnMap $admission.files))
    }elseif($admission.PSObject.Properties['base_files']){
        $maps.Add((MOwnMap $admission.base_files));foreach($prior in @($admission.previous_files)){$maps.Add((MOwnMap $prior))}
    }else{throw 'Unrecognised prior payload admission receipt.'}
    $accepted=$false;foreach($map in $maps){$matches=$true;foreach($name in $oldCode.Keys){if($installed[$name] -ne $map[$name]){$matches=$false}};if($matches){$accepted=$true;break}}
    if(!$accepted){throw 'The complete installed five-DLL set is not a reviewed prior or current payload.'}
    if([IO.File]::ReadAllText($shared.sidecar) -cne $installed['AnchorChain.dll']){throw 'Existing loader sidecar does not match the journalled fork.'}
    $script:beforeItem=@(MDeclaredTree $target $portableDeclared @{'portable-distribution.json'=$manifestData.portable_manifest_sha256})
    $script:newSettings=MNewSettings $shared.settings $DestinationWorkshopId
    $script:originalLegacyFiles=@(MTree $legacy);$script:originalBackupFiles=@(MTree $backup)
    foreach($name in @('SEST.RuntimeFixes.dll','SEST.ContactsFix.dll','SEST.IdentifyDataPaths.dll')){if(@($originalLegacyFiles | Where-Object {$_.path -ceq ('plugins/'+$name) -and $_.sha256 -eq $installed[$name]}).Count -ne 1){throw 'Legacy plugin changed during preflight.'}}
    foreach($entry in $journal.files){if($entry.existed -and @($originalBackupFiles | Where-Object {$_.path -ceq ('files/'+$entry.name) -and $_.sha256 -eq $entry.original_sha256}).Count -ne 1){throw 'Original Stage backup changed during preflight.'}}
    foreach($key in $shared.Keys){if((MHash $shared[$key]) -ne $startHashes[$key]){throw 'Shared profile files changed during preflight.'}}
    $script:originalSharedHashes=$startHashes
}
function Prepare-Transaction {
    $token=$plannedToken;$script:tx=MJoin $MigrationRoot $token;$script:statePath=MJoin $tx 'state.json'
    $script:state=[ordered]@{format='mno-item-migration-state/1';author='SEST-DEV';token=$token;destination_workshop_id=$DestinationWorkshopId;legacy_token=$journal.token;phase='prepared';created_utc=[DateTime]::UtcNow.ToString('o');updated_utc=[DateTime]::UtcNow.ToString('o');game_root=$GameRoot;workshop_root=$WorkshopRoot;player_root=$PlayerRoot;app_data_root=$AppDataRoot;manifest_sha256=$manifestSha;candidate_receipt_sha256=$receiptSha;previous_admission_sha256=$admissionSha;target_game_sha256=$receiptData.target_game_sha256;portable_files=$beforeItem;materialized_files=$materializedFiles;legacy_files=$originalLegacyFiles;legacy_backup_files=$originalBackupFiles;snapshots=@();restore_settings_sha256='';restore_input_settings_sha256='';loaded_state='not_assessed';gameplay_acceptance='not_assessed'}
    Paths-ForTransaction
    foreach($path in @($ready,$parked,$retired)){if(Test-Path -LiteralPath $path){throw 'New transaction path unexpectedly exists.'}}
    [IO.Directory]::CreateDirectory($tx) | Out-Null
    MCopyTree $target (MJoin $tx 'original-item') $beforeItem
    foreach($key in $shared.Keys){
        $hash=$originalSharedHashes[$key];if((MHash $shared[$key]) -ne $hash){throw 'Shared profile changed before backup.'}
        if($hash){MCopy $shared[$key] (MJoin $tx ('before/'+$key));if((MHash (MJoin $tx ('before/'+$key))) -ne $hash){throw 'Shared profile changed during backup.'}}
        $state.snapshots+=@([ordered]@{name=$key;existed=[bool]$hash;before_sha256=$hash;after_sha256=''})
    }
    MCopy (MJoin $PayloadRoot 'AnchorChain.dll') (MJoin $tx 'after/anchor');MCopy (MJoin $PayloadRoot 'SEST.BetaSafeBootstrap.dll') (MJoin $tx 'after/bootstrap')
    if((MHash (MJoin $tx 'after/anchor')) -ne $candidate['AnchorChain.dll'] -or (MHash (MJoin $tx 'after/bootstrap')) -ne $candidate['SEST.BetaSafeBootstrap.dll']){throw 'Candidate common DLL changed during preparation.'}
    MWrite (MJoin $tx 'after/sidecar') $candidate['AnchorChain.dll'];MWrite (MJoin $tx 'after/flag') $manifestData.activation_flag;MWrite (MJoin $tx 'after/settings') $newSettings
    $guard=[ordered]@{format='mno-migration-handover/1';phase='migrated';author='SEST-DEV';token=$journal.token;migration_token=$token;destination_workshop_id=$DestinationWorkshopId;game_root=$GameRoot;workshop_root=$WorkshopRoot;original_journal_sha256=(MHash (MJoin $tx 'before/journal'));restore='Use tools/migrate-mno-workshop-item.ps1 -Action Restore with the same explicit ID and roots before any legacy setup/repair/restore.'}
    MJson (MJoin $tx 'after/journal') $guard
    MJson (MJoin $tx 'after/optout') ([ordered]@{format=1;action='mno-new-item-migration';migration_token=$token;destination_workshop_id=$DestinationWorkshopId;created_utc=[DateTime]::UtcNow.ToString('o');note='Legacy SETUP must remain disabled until MNO migration Restore completes.'})
    foreach($entry in $state.snapshots){$entry.after_sha256=MHash (MJoin $tx ('after/'+$entry.name))}
    Save-State 'prepared';Check-Backups;Check-Shared 'before'
    try { MCopyTree $MaterializedRoot $ready $materializedFiles }
    catch {
        $failure=$_
        # Preparation has not touched any installed file. Remove only the known
        # partial staging files this transaction successfully copied.
        if(Test-Path -LiteralPath $ready){
            $map=@{};foreach($row in $materializedFiles){$map[$row.path]=$row}
            foreach($row in @(MTree $ready)){if(!$map.ContainsKey($row.path) -or $map[$row.path].sha256 -ne $row.sha256 -or $map[$row.path].bytes -ne $row.bytes){throw 'Unknown bytes in partial staging tree; retained for review.'}}
            Remove-Item -LiteralPath $ready -Recurse -Force
        }
        throw $failure
    }
    MJson (MJoin $MigrationRoot 'active.json') ([ordered]@{format='mno-migration-active/1';token=$token;destination_workshop_id=$DestinationWorkshopId})
}
Check-Owner
$state=Load-Active
if($Action -eq 'Status'){
    if(!$state){Write-Host 'No migration transaction exists for this ID and installation.'}else{Write-Host ("Migration {0}; destination {1}; retained journal {2}" -f $state.phase,$DestinationWorkshopId,$statePath)}
    return
}
if(@(Get-Process -Name 'Sea Power','SeaPower' -ErrorAction SilentlyContinue).Count){throw 'Close Sea Power before planning or changing its profile.'}
if($Action -eq 'Plan' -or $Action -eq 'Migrate'){
    Receipt-And-Manifest
    if($state -and $state.phase -eq 'migrated'){
        Paths-ForTransaction
        if($state.manifest_sha256 -ne $manifestSha){throw 'Another manifest is already migrated; Restore it before planning another release.'}
        Check-Applied;Write-Host 'Already migrated: verified files, legacy lineage and load order match. No changes.';return
    }
    if($state -and $state.phase -notin @('restored','rolled_back')){throw 'An unfinished transaction exists. Run -Action Recover with the same ID and roots first.'}
    Check-OriginalJournal
    # Choose the real transaction token and check EVERY destination and atomic
    # copy/write temporary path before owner/lock/journal/backup output exists.
    $plannedToken=[guid]::NewGuid().ToString('N')
    $pathPlan=New-MnoMigrationPathPlan -WorkshopRoot $WorkshopRoot -DestinationWorkshopId $DestinationWorkshopId -MigrationRoot $MigrationRoot -Token $plannedToken -SharedPaths $shared -PortableFiles $beforeItem -MaterializedFiles $materializedFiles
    $pathSummary=Assert-MnoMigrationPathPlan $pathPlan
    foreach($path in @($pathPlan.swap.ready,$pathPlan.swap.parked,$pathPlan.swap.retired)){if(Test-Path -LiteralPath $path){throw 'New transaction path unexpectedly exists.'}}
    if($Action -eq 'Plan'){
        Write-Host "Plan verified: legacy3812461539 -> NEW item $DestinationWorkshopId; $($materializedFiles.Count) exact target files."
        Write-Host "Windows path preflight: $($pathSummary.maximum_file_characters) maximum file characters; $($pathSummary.maximum_directory_characters) maximum directory characters."
        Write-Host 'Will preserve legacy item bytes and original Stage backups, update common fork/bootstrap, switch only the two MNO load-order rows, and install a reversible legacy-tool guard.'
        Write-Host 'This Plan changed no files. Loaded state and gameplay acceptance were not assessed.';return
    }
} elseif(!$state){throw 'No retained migration transaction exists. Restore/Recover cannot infer ownership.'}
if($Action -eq 'Restore' -and $state.phase -eq 'restored'){
    Paths-ForTransaction;Check-Backups;MExactTree $target $state.portable_files
    # A successful restore may preserve unrelated settings edited after migration.
    foreach($entry in $state.snapshots | Where-Object {$_.name -ne 'settings'}){if((MHash $shared[$entry.name]) -ne $entry.before_sha256){throw 'Restored profile has since changed; no files changed.'}}
    Write-Host 'Already restored; original journal and portable item are retained. No changes.';return
}
if($Action -eq 'Recover' -and $state.phase -in @('restored','rolled_back')){Write-Host 'Transaction already restored/rolled back. No changes.';return}
if($Action -in @('Restore','Recover')){
    $pathPlan=New-MnoMigrationPathPlan -WorkshopRoot $WorkshopRoot -DestinationWorkshopId $DestinationWorkshopId -MigrationRoot $MigrationRoot -Token $state.token -SharedPaths $shared -PortableFiles $state.portable_files -MaterializedFiles $state.materialized_files
    $null=Assert-MnoMigrationPathPlan $pathPlan
}
[IO.Directory]::CreateDirectory($MigrationRoot) | Out-Null
MNoLink (MJoin $MigrationRoot '.lock')
$lock=[IO.File]::Open((MJoin $MigrationRoot '.lock'),[IO.FileMode]::OpenOrCreate,[IO.FileAccess]::ReadWrite,[IO.FileShare]::None)
try {
    # Recheck ownership after taking the per-installation lock.
    Check-Owner
    if(!(Test-Path -LiteralPath (MJoin $MigrationRoot 'owner.json'))){MJson (MJoin $MigrationRoot 'owner.json') $owner}
    if($Action -eq 'Migrate'){
        $current=Load-Active;if($current -and $current.phase -notin @('restored','rolled_back')){throw 'Migration state changed while waiting for the lock.'}
        Check-OriginalJournal;Prepare-Transaction
        try {
            Save-State 'applying';Check-Shared 'before';MExactTree $target $beforeItem;MExactTree $ready $materializedFiles
            Remove-Item -LiteralPath $shared.flag -Force
            Move-Item -LiteralPath $target -Destination $parked
            Move-Item -LiteralPath $ready -Destination $target
            foreach($key in @('anchor','bootstrap','sidecar','optout','journal','settings')){MCopy (MJoin $tx ('after/'+$key)) $shared[$key]}
            MExactTree $target $state.materialized_files;Check-Backups
            foreach($entry in $state.snapshots | Where-Object {$_.name -ne 'flag'}){if((MHash $shared[$entry.name]) -ne $entry.after_sha256){throw 'Post-copy validation failed.'}}
            MCopy (MJoin $tx 'after/flag') $shared.flag;Save-State 'migrated';Check-Applied
            Remove-KnownTree $parked $state.portable_files
        } catch {
            $failure=$_
            try {Rollback-Before 'rolled_back'} catch {try{if(Test-Path -LiteralPath $shared.flag){Remove-Item -LiteralPath $shared.flag -Force};Save-State 'rollback_failed'}catch{};throw ("Migration failed and rollback stopped safely: "+$failure.Exception.Message+'; '+$_.Exception.Message+'. Keep the retained transaction; use Recover after resolving the reported unknown state.')}
            throw ("Migration failed; verified pre-migration files and original journal were restored: "+$failure.Exception.Message)
        }
        Write-Host "Migrated to Workshop item $DestinationWorkshopId. Legacy item and original Stage backups are unchanged."
    } elseif($Action -eq 'Recover') {
        $state=Load-Active;Paths-ForTransaction
        if($state.phase -eq 'migrated'){throw 'Completed migration requires Restore, not Recover.'}
        if((MHash $native) -ne $state.target_game_sha256){throw 'Native target changed; recovery refuses to reactivate another build.'}
        $recoveredPhase='rolled_back';if($state.restore_settings_sha256){$recoveredPhase='restored'}
        Rollback-Before $recoveredPhase;Write-Host 'Recovered the verified pre-migration files and original journal.'
    } else {
        $state=Load-Active;Paths-ForTransaction
        if($state.phase -ne 'migrated'){throw 'Restore requires a completed migration; interrupted transactions use Recover.'}
        Check-Applied -AllowLegacyDisabledFlag
        $settingsNow=MSettings $shared.settings;$originalSettings=MSettings (MJoin $tx 'before/settings')
        MCopy $shared.settings (MJoin $tx 'restore-input-settings')
        $restoreText=$settingsNow.text.Substring(0,$settingsNow.index)+$originalSettings.section+$settingsNow.text.Substring($settingsNow.index+$settingsNow.length)
        if($settingsNow.bom){$restoreText=([char]0xfeff)+$restoreText}
        # If unrelated options are unchanged, restore the exact original raw bytes.
        if((MHash $shared.settings) -eq (MHash (MJoin $tx 'after/settings'))){MCopy (MJoin $tx 'before/settings') (MJoin $tx 'restore-settings')}else{MWrite (MJoin $tx 'restore-settings') $restoreText}
        $state.restore_settings_sha256=MHash (MJoin $tx 'restore-settings');$state.restore_input_settings_sha256=MHash (MJoin $tx 'restore-input-settings')
        Save-State 'restoring'
        try {
            if(Test-Path -LiteralPath $shared.flag){Remove-Item -LiteralPath $shared.flag -Force}
            MCopyTree (MJoin $tx 'original-item') $parked $state.portable_files
            Move-Item -LiteralPath $target -Destination $retired
            Move-Item -LiteralPath $parked -Destination $target
            foreach($entry in $state.snapshots | Where-Object {$_.name -notin @('flag','settings')}){
                if($entry.existed){MCopy (MJoin $tx ('before/'+$entry.name)) $shared[$entry.name]}elseif(Test-Path -LiteralPath $shared[$entry.name]){Remove-Item -LiteralPath $shared[$entry.name] -Force}
            }
            MCopy (MJoin $tx 'restore-settings') $shared.settings
            MExactTree $target $state.portable_files;Check-Backups
            foreach($entry in $state.snapshots | Where-Object {$_.name -notin @('flag','settings')}){if((MHash $shared[$entry.name]) -ne $entry.before_sha256){throw 'Restore file validation failed.'}}
            if((MHash $shared.settings) -ne (MHash (MJoin $tx 'restore-settings'))){throw 'Restore settings verification failed.'}
            MCopy (MJoin $tx 'before/flag') $shared.flag;Save-State 'restored';Remove-KnownTree $retired $state.materialized_files
        } catch {
            $failure=$_
            # The safe recovery goal is the observed original profile, not a half-active new item.
            try {Rollback-Before 'restored'} catch {try{if(Test-Path -LiteralPath $shared.flag){Remove-Item -LiteralPath $shared.flag -Force};Save-State 'rollback_failed'}catch{};throw ("Restore interrupted; activation is off and backups retained: "+$failure.Exception.Message+'; '+$_.Exception.Message)}
            throw ("Restore encountered an error but recovered the original profile: "+$failure.Exception.Message)
        }
        Write-Host 'Restored the observed pre-migration profile, original journal and portable destination item. Original Stage restore lineage remains available.'
    }
    Write-Host "Retained transaction: $statePath"
    Write-Host 'Installed-byte transaction only. No game was run; loaded state and gameplay acceptance were not assessed.'
} finally { $lock.Dispose() }
