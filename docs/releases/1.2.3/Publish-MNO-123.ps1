#Requires -Version 5.1
# Builds the 1.2.3 publishing copy from the installed MNO 1.2.2 Steam item: every 1.2.2
# file that 1.2.3 keeps, checked against published-1.2.2.sha256, plus the files in
# .\update, without the files 1.2.3 removes (update.json). It never uploads: the
# upload is the game's own "Update Existing" on item 3849057685.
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
$stage=Join-Path $stream 'MNO_123_Publish'
$receipt=Join-Path $PSScriptRoot 'staged-123.json'
$payload=Join-Path $PSScriptRoot 'update'
$manifest=Get-Content -LiteralPath (Join-Path $PSScriptRoot 'update.json') -Raw -Encoding UTF8 | ConvertFrom-Json
if($manifest.release -ne '1.2.3' -or $manifest.item -ne '3849057685' -or $manifest.format -ne 2){throw 'update.json is not the MNO 1.2.3 manifest.'}
function Digest([string]$file){ (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash }
# A unit file without the measurements the game writes into it when a mod is uploaded.
function Unmeasured([string]$file){
    $text=[IO.File]::ReadAllText($file)
    $at=$text.IndexOf('[Measured]')
    if($at -ge 0){$text=$text.Substring(0,$at)}
    return $text.TrimEnd()
}
# Every 1.2.3 file is in the folder and none of the removed ones. After an upload the game may
# have measured a unit file: with -Uploaded such a file passes when the rest of it is unchanged.
function Assert-Update([string]$folder,[switch]$Uploaded){
    $measured=0
    foreach($f in $manifest.files){
        if($f.path -match '(^|/)\.\.(/|$)|[:\\]|^/'){throw "Unexpected path $($f.path)"}
        $have=Join-Path $folder $f.path
        if(!(Test-Path -LiteralPath $have -PathType Leaf)){throw "Missing update file $($f.path)"}
        if((Digest $have) -eq $f.sha256){continue}
        if($Uploaded -and $f.path -like '*.ini' -and (Unmeasured $have) -ceq (Unmeasured (Join-Path $payload $f.path))){$measured++; continue}
        throw "Unexpected update file $($f.path)"
    }
    foreach($rel in $manifest.delete){
        if(Test-Path -LiteralPath (Join-Path $folder $rel)){throw "A file 1.2.3 removes is still there: $rel"}
    }
    if($measured){Write-Host "$measured unit file(s) carry the game's own measurements from the upload; the rest of each is unchanged."}
}
function Assert-Plain([string]$path){
    if(([IO.File]::GetAttributes($path) -band [IO.FileAttributes]::ReparsePoint) -ne 0){throw "Unexpected link at $path"}
}
if($Action -eq 'Finish'){
    $record=Get-Content -LiteralPath $receipt -Raw | ConvertFrom-Json
    if($record.folder -ne $stage -or $record.item -ne '3849057685'){throw 'No matching 1.2.3 staging receipt.'}
    Assert-Plain $stage
    Assert-Update $stage -Uploaded
    $archive=Join-Path $env:LOCALAPPDATA ('SEST/MNO-Publish/123-'+[guid]::NewGuid().ToString('N'))
    [IO.Directory]::CreateDirectory((Split-Path $archive)) | Out-Null
    Move-Item -LiteralPath $stage -Destination $archive -ErrorAction Stop
    if(Test-Path -LiteralPath $stage){throw 'Publishing folder still present. Check archive.'}
    Assert-Update $archive -Uploaded
    Write-Host "Temporary copy archived at $archive. Let Steam download item 3849057685."
    return
}
if((Split-Path $item -Leaf) -ne '3849057685' -or (Split-Path (Split-Path $item) -Leaf) -ne '1286220'){throw 'Expected the subscribed MNO Steam item 3849057685.'}
Assert-Plain $item
if($Action -eq 'Verify'){
    Assert-Update $item -Uploaded
    Write-Host 'Steam item 3849057685 contains all 1.2.3 changes. Start a fresh GCO campaign.'
    return
}
if((Test-Path -LiteralPath $stage) -or (Test-Path -LiteralPath $receipt)){throw 'A previous stage or receipt exists. Do not overwrite it.'}
Assert-Update $payload
# The installed item must be the published 1.2.2, as Steam delivered it. With the
# test files still in it, 5-Verify could not tell them from Steam's own download.
$updated=@{}
foreach($entry in $manifest.files){$updated[$entry.path]=$entry.sha256}
$replaced=@{}
foreach($entry in $manifest.baseline){
    $replaced[$entry.path]=$true
    $path=Join-Path $item $entry.path
    if(!(Test-Path -LiteralPath $path -PathType Leaf)){throw "The 1.2.3 test files are installed ($($entry.path) is gone). Run 2-Test-Restore.cmd first, then stage again."}
    $have=Digest $path
    if($updated.ContainsKey($entry.path) -and $have -eq $updated[$entry.path]){throw "The 1.2.3 test files are installed ($($entry.path)). Run 2-Test-Restore.cmd first, then stage again."}
    if($have -ne $entry.sha256){throw "This is not the published MNO 1.2.2 release. Check Steam downloads and $($entry.path)."}
}
foreach($entry in $manifest.files){
    if(!$replaced.ContainsKey($entry.path) -and (Test-Path -LiteralPath (Join-Path $item $entry.path))){throw "The 1.2.3 test files are installed ($($entry.path)). Run 2-Test-Restore.cmd first, then stage again."}
}
$old=Join-Path $item 'dynamic_campaigns/sest-world-regions-2028/campaign.json'
if((Get-Content -LiteralPath $old -Raw -Encoding UTF8 | ConvertFrom-Json).id -ne 'sest.world_sandbox_2028.regional'){throw 'Unrecognised GCO campaign.'}
$published=@{}
foreach($line in [IO.File]::ReadAllLines((Join-Path $PSScriptRoot 'published-1.2.2.sha256'))){
    if($line.Length -gt 66){$published[$line.Substring(66)]=$line.Substring(0,64)}
}
$allow=@{}
foreach($name in $manifest.known){$allow[$name]=$true}
$skip=@{}
foreach($entry in $manifest.files){$skip[$entry.path]=$true}
foreach($rel in $manifest.delete){$skip[$rel]=$true}
$files=[Collections.Generic.List[string]]::new()
$unknownFiles=[Collections.Generic.List[string]]::new()
function Walk-Item([string]$folder){
    foreach($path in [IO.Directory]::EnumerateFileSystemEntries($folder)){
        Assert-Plain $path
        if([IO.Directory]::Exists($path)){Walk-Item $path; continue}
        $rel=$path.Substring($item.Length+1).Replace('\','/')
        if($rel -eq 'portable-distribution.json'){continue}
        if($skip.ContainsKey($rel)){continue}
        if(!$allow.ContainsKey($rel)){
            # As for 1.2.2: Gallery 13.1 uses specs.js and a CSS header. Do not redistribute the uncredited photo.
            if($rel -in @('Gallery/horizon-1920.jpg','Gallery/specs.json')){
                Write-Host "Excluded unused Gallery file from upload: $rel"
                continue
            }
            if($rel -match '^Gallery/gallery_v[0-9]+([._-][0-9]+)*\.(html|js)$'){
                Write-Host "Excluded versioned Gallery copy from upload: $rel"
                continue
            }
            $unknownFiles.Add($rel)
            continue
        }
        $files.Add($rel)
    }
}
Walk-Item $item
if($unknownFiles.Count -gt 0){
    $report=Join-Path $PSScriptRoot 'Unknown-Workshop-Files.txt'
    $unknownFiles | Sort-Object | Tee-Object -Variable allUnknown | ForEach-Object {Write-Host "Unknown Workshop file: $_"}
    $allUnknown | Set-Content -LiteralPath $report -Encoding UTF8
    throw "Found $($unknownFiles.Count) unknown file(s). Staging stopped. Review $report"
}
if($files.Count+$updated.Count -ne @($manifest.known).Count){throw "Incomplete Steam installation: $($files.Count) of $(@($manifest.known).Count-$updated.Count) kept files found. Let Steam finish downloading and verify the item."}
foreach($path in $manifest.essential){
    if(!$updated.ContainsKey($path) -and ![IO.File]::Exists((Join-Path $item $path))){throw "Missing required content $path"}
}
foreach($rel in @($files.ToArray())+@($updated.Keys)){
    if((Join-Path $stage $rel).Length -gt 259){throw "Path too long for the game picker: $rel"}
}
Write-Host 'Checking every kept file against the published 1.2.2 list. This takes a minute or two.'
$changed=[Collections.Generic.List[string]]::new()
foreach($rel in $files){
    if(!$published.ContainsKey($rel) -or (Digest (Join-Path $item $rel)) -ne $published[$rel]){$changed.Add($rel)}
}
if($changed.Count -gt 0){
    $report=Join-Path $PSScriptRoot 'Changed-Workshop-Files.txt'
    $changed | Sort-Object | Set-Content -LiteralPath $report -Encoding UTF8
    $changed | Select-Object -First 12 | ForEach-Object {Write-Host "Not the published 1.2.2 file: $_"}
    throw "Found $($changed.Count) file(s) that are not the published 1.2.2. Nothing was staged. Let Steam verify the item, then stage again. List: $report"
}
$tmp=Join-Path $game ('MNO-prepare-'+[guid]::NewGuid().ToString('N').Substring(0,8))
if(Test-Path -LiteralPath $tmp){throw 'Temporary path exists.'}
[IO.Directory]::CreateDirectory($tmp)|Out-Null
Write-Host "Building a separate publishing copy from $item"
foreach($rel in @($files.ToArray())+@($updated.Keys)){
    $source=if($updated.ContainsKey($rel)){$payload}else{$item}
    $from=Join-Path $source $rel
    $to=Join-Path $tmp $rel
    [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($to))|Out-Null
    [IO.File]::Copy($from,$to,$false)
    if([IO.FileInfo]::new($to).Length -ne [IO.FileInfo]::new($from).Length){throw "Incomplete copy $rel"}
}
Assert-Update $tmp
[IO.Directory]::Move($tmp,$stage)
@{item='3849057685';folder=$stage;original=$item;files=($files.Count+$updated.Count)}|ConvertTo-Json|Set-Content -LiteralPath $receipt -Encoding UTF8
Write-Host "READY for Update Existing only. Item 3849057685. Choose $stage"
Write-Host "$($files.Count+$updated.Count) files. Keep the Local copy disabled. After upload close the game and run 4-Finish.cmd."
