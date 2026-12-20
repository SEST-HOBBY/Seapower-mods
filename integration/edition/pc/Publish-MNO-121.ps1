#Requires -Version 5.1
[CmdletBinding()]
param([ValidateSet('Stage','Finish','Verify')][string]$Action='Stage',
      [string]$GameRoot='C:\Program Files (x86)\Steam\steamapps\common\Sea Power',
      [string]$ItemRoot='')
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
if(Get-Process -Name 'Sea Power','SeaPower' -ErrorAction SilentlyContinue){throw 'Close Sea Power before continuing.'}
$game=[IO.Path]::GetFullPath($GameRoot)
$stream=Join-Path $game 'Sea Power_Data/StreamingAssets'
if(!(Test-Path -LiteralPath (Join-Path $game 'Sea Power.exe') -PathType Leaf) -or !(Test-Path -LiteralPath $stream -PathType Container)){throw "Check GameRoot. Sea Power was not found at $game"}
if(!$ItemRoot){$ItemRoot=Join-Path (Split-Path (Split-Path $game)) 'workshop/content/1286220/3849057685'}
$item=[IO.Path]::GetFullPath($ItemRoot)
$stage=Join-Path $stream 'MNO_121_Publish'
$receipt=Join-Path $PSScriptRoot 'staged-121.json'
$manifest=Get-Content -LiteralPath (Join-Path $PSScriptRoot 'update.json') -Raw -Encoding UTF8 | ConvertFrom-Json
function Digest([string]$file){ (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash }
function Assert-Update([string]$folder){
    foreach($f in $manifest.files){
        if($f.path -match '(^|/)\.\.(/|$)|[:\\]|^/' -or (Digest (Join-Path $folder $f.path)) -ne $f.sha256){throw "Unexpected update file $($f.path)"}
    }
}
function Assert-Plain([string]$path){
    if(([IO.File]::GetAttributes($path) -band [IO.FileAttributes]::ReparsePoint) -ne 0){throw "Unexpected link at $path"}
}
if($Action -eq 'Finish'){
    $record=Get-Content -LiteralPath $receipt -Raw | ConvertFrom-Json
    if($record.folder -ne $stage -or $record.item -ne '3849057685'){throw 'No matching 1.2.1 staging receipt.'}
    Assert-Plain $stage
    Assert-Update $stage
    $archive=Join-Path $env:LOCALAPPDATA ('SEST/MNO-Publish/121-'+[guid]::NewGuid().ToString('N'))
    [IO.Directory]::CreateDirectory((Split-Path $archive)) | Out-Null
    Move-Item -LiteralPath $stage -Destination $archive -ErrorAction Stop
    if(Test-Path -LiteralPath $stage){throw 'Publishing folder still present. Check archive.'}
    Assert-Update $archive
    Write-Host "Temporary copy archived at $archive. Let Steam download item 3849057685."
    return
}
if((Split-Path $item -Leaf) -ne '3849057685' -or (Split-Path (Split-Path $item) -Leaf) -ne '1286220'){throw 'Expected the subscribed MNO Steam item 3849057685.'}
Assert-Plain $item
if($Action -eq 'Verify'){
    Assert-Update $item
    Write-Host 'Steam item 3849057685 contains all 1.2.1 changes. Start a fresh GCO campaign.'
    return
}
if((Test-Path -LiteralPath $stage) -or (Test-Path -LiteralPath $receipt)){throw 'A previous stage or receipt exists. Do not overwrite it.'}
$payload=Join-Path $PSScriptRoot 'update'
Assert-Update $payload
foreach($entry in $manifest.baseline){
    if((Digest (Join-Path $item $entry.path)) -ne $entry.sha256){throw "This is not the captured MNO 1.2 release. Check Steam downloads and $($entry.path)."}
}
$old=Join-Path $item 'dynamic_campaigns/sest-world-regions-2028/campaign.json'
if((Get-Content -LiteralPath $old -Raw -Encoding UTF8 | ConvertFrom-Json).id -ne 'sest.world_sandbox_2028.regional'){throw 'Unrecognised GCO campaign.'}
$allow=@{}
foreach($name in $manifest.known){$allow[$name]=$true}
$replace=@{}
foreach($entry in $manifest.files){$replace[$entry.path]=$true}
$files=[Collections.Generic.List[string]]::new()
function Walk-Item([string]$folder){
    foreach($path in [IO.Directory]::EnumerateFileSystemEntries($folder)){
        Assert-Plain $path
        if([IO.Directory]::Exists($path)){Walk-Item $path; continue}
        $rel=$path.Substring($item.Length+1).Replace('\','/')
        if($rel -eq 'portable-distribution.json'){continue}
        if(!$allow.ContainsKey($rel)){throw "Unknown Workshop file. Inspect before posting: $rel"}
        if(!$replace.ContainsKey($rel)){ $files.Add($rel) }
    }
}
Walk-Item $item
if($files.Count -lt 5000){throw 'Incomplete Steam installation. Let Steam finish downloading and verify the item.'}
foreach($path in $manifest.essential){if(![IO.File]::Exists((Join-Path $item $path))){throw "Missing required content $path"}}
foreach($rel in @($files.ToArray())+@($replace.Keys)){
    if((Join-Path $stage $rel).Length -gt 259){throw "Path too long for the game picker: $rel"}
}
$tmp=Join-Path $game ('MNO-prepare-'+[guid]::NewGuid().ToString('N').Substring(0,8))
if(Test-Path -LiteralPath $tmp){throw 'Temporary path exists.'}
[IO.Directory]::CreateDirectory($tmp)|Out-Null
Write-Host "Building a separate publishing copy from $item"
foreach($rel in @($files.ToArray())+@($replace.Keys)){
    $source=if($replace.ContainsKey($rel)){$payload}else{$item}
    $from=Join-Path $source $rel
    $to=Join-Path $tmp $rel
    [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($to))|Out-Null
    [IO.File]::Copy($from,$to,$false)
    if([IO.FileInfo]::new($to).Length -ne [IO.FileInfo]::new($from).Length){throw "Incomplete copy $rel"}
}
Assert-Update $tmp
[IO.Directory]::Move($tmp,$stage)
@{item='3849057685';folder=$stage;original=$item;files=($files.Count+$replace.Count)}|ConvertTo-Json|Set-Content -LiteralPath $receipt -Encoding UTF8
Write-Host "READY for Update Existing only. Item 3849057685. Choose $stage"
Write-Host 'Keep the Local copy disabled. After upload close the game and run 2-Finish.cmd.'
