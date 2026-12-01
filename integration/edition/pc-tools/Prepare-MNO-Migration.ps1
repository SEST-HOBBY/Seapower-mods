#Requires -Version 5.1
<# SEST-DEV. Bind exact portable/local assembly receipts to the actual candidate.
Writes one new manifest at the explicit output path; choose a path outside content
and game roots. It performs no Steam or installation action.
The ID may remain unbound until Steam has assigned the real owner-selected item ID.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][string]$PortableManifest,
    [Parameter(Mandatory=$true)][string]$MaterializedReceipt,
    [Parameter(Mandatory=$true)][string]$Receipt,
    [Parameter(Mandatory=$true)][string]$Output,
    [string]$DestinationWorkshopId=''
)
$ErrorActionPreference='Stop';Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot 'MNO-Migration.Common.ps1')
$portableInput=MRead $PortableManifest -Bound;$assembledInput=MRead $MaterializedReceipt -Bound;$candidateInput=MRead $Receipt -Bound
$portable=$portableInput.document;$assembled=$assembledInput.document;$candidate=$candidateInput.document
$receiptHash=$candidateInput.sha256;$portableHash=$portableInput.sha256;MFormat1 $candidate.format
if($portable.format -cne 'mno-portable-distribution/1' -or $assembled.format -cne 'mno-local-content-receipt/1'){throw 'Use actual portable/local-content and format1 candidate receipts.'}
if($portable.build_receipt_sha256 -cne $receiptHash -or $assembled.build_receipt_sha256 -cne $receiptHash){throw 'Portable/local content declares a different candidate receipt.'}
if($assembled.portable_manifest_sha256 -cne $portableHash){throw 'Local assembly receipt does not bind this exact portable manifest.'}
$own=MOwnMap $candidate.files;$null=MSha $assembled.plan_sha256
if($candidate.target_game_sha256 -cne 'd3efd98fa563a48c669ce1d2cf83ca87998fd3721abed48df32f62bf8d25a928'){throw 'This migration release supports reviewed beta Build 261130 only.'}
$before=@(MRows $portable.files);$after=@(MRows $assembled.files);$afterMap=@{};$beforeMap=@{}
foreach($row in $after){$afterMap[$row.path]=$row};foreach($row in $before){$beforeMap[$row.path]=$row}
foreach($row in $before){if(!$afterMap.ContainsKey($row.path) -or $afterMap[$row.path].path -cne $row.path -or $afterMap[$row.path].sha256 -cne $row.sha256 -or $afterMap[$row.path].bytes -ne $row.bytes){throw "Portable file changed or disappeared during assembly: $($row.path)"}}
foreach($name in @('SEST.RuntimeFixes.dll','SEST.ContactsFix.dll','SEST.IdentifyDataPaths.dll')){
    $path='plugins/'+$name
    if(!$beforeMap.ContainsKey($path) -or !$afterMap.ContainsKey($path) -or $afterMap[$path].sha256 -cne $own[$name]){throw "Both trees must carry the current receipt-matched plugin: $name"}
}
foreach($row in $after){$parts=$row.path.ToLowerInvariant().Split('/');if($parts[-1] -in @('sest-setup.ps1','sest-workshop-features.ps1','install-sest-beta.ps1','repair-sest-beta-startup.ps1','setup - double-click me.cmd') -or $parts -contains 'beta-support'){throw "Legacy setup/repair entrypoint must not be included: $($row.path)"}}
$reserved=[Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
foreach($id in @('3812461539','3380210757','3790594162','3807187341','3819427362','3818251045','3826396311','3826122523','3833019654','3843688859')){$null=$reserved.Add($id)}
$requirements=[Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
if(@($portable.required_workshop_ids).Count -eq 0){throw 'Portable manifest must declare its required Workshop IDs.'}
foreach($id in $portable.required_workshop_ids){$null=MId $id;if(!$requirements.Add($id)){throw 'Duplicate required Workshop ID.'};$null=$reserved.Add($id)}
$binding='awaiting-real-workshop-id';$bound=$null
if($DestinationWorkshopId){$null=MId $DestinationWorkshopId;if($reserved.Contains($DestinationWorkshopId)){throw 'Destination must be the NEW MNO item, not a legacy/dependency item.'};$binding='owner-supplied-real-id';$bound=$DestinationWorkshopId}
$result=[ordered]@{format='mno-item-migration/1';author='SEST-DEV';steam_app_id='1286220';legacy_workshop_id='3812461539';destination_workshop_id=$bound;binding=$binding;candidate_revision=$candidate.candidate_revision;candidate_receipt_sha256=$receiptHash;target_game_sha256=$candidate.target_game_sha256;activation_flag='enable-093-261130-d3efd98f';previous_target_game_sha256='ea653e49632dbaaad16d33b9c51d79b3eec420e7c41954dbcd09d19157beb65a';previous_activation_flag='enable-093-261123-ea653e49';portable_manifest_sha256=$portableHash;materialized_manifest_sha256=$assembledInput.sha256;local_content_plan_sha256=$assembled.plan_sha256;portable_files=$before;materialized_files=$after;reserved_workshop_ids=@($reserved | Sort-Object);scope='Local installation transaction only. Publish the separate portable tree, never the assembled installed tree.'}
$Output=[IO.Path]::GetFullPath($Output);MNoLink $Output;MLength $Output
if(!(Test-Path -LiteralPath (Split-Path -Parent $Output) -PathType Container)){throw 'Output parent must already exist.'}
$bytes=[Text.UTF8Encoding]::new($false).GetBytes(($result | ConvertTo-Json -Depth 16)+"`n")
$stream=[IO.File]::Open($Output,[IO.FileMode]::CreateNew,[IO.FileAccess]::Write,[IO.FileShare]::None)
try{$stream.Write($bytes,0,$bytes.Length)}finally{$stream.Dispose()}
Write-Host "Saved: $Output"
if($bound){Write-Host "Destination: $bound"}else{Write-Host 'Destination unbound; supply the actual Steam-created ID to migration.'}
Write-Host 'Only the new manifest was written. No Steam action was performed.'
