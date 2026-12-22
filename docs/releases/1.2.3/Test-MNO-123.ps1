#Requires -Version 5.1
# Puts the MNO 1.2.3 update into the installed MNO Steam item for a play test, and
# takes it out again. 1.2.3 adds files, replaces files and removes files (update.json).
# Install keeps the 1.2.2 originals in a backup folder; Restore puts them back and
# moves the added files out. Nothing is uploaded and nothing is erased: a file that
# leaves the item is moved into a holding folder beside the backup.
[CmdletBinding()]
param([ValidateSet('Status','Install','Restore')][string]$Action='Status',
      [string]$GameRoot='C:\Program Files (x86)\Steam\steamapps\common\Sea Power',
      [string]$ItemRoot='')
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$game=[IO.Path]::GetFullPath($GameRoot)
if(!(Test-Path -LiteralPath (Join-Path $game 'Sea Power.exe') -PathType Leaf)){throw "Check GameRoot. Sea Power was not found at $game"}
if(!$ItemRoot){$ItemRoot=Join-Path (Split-Path (Split-Path $game)) 'workshop/content/1286220/3849057685'}
$item=[IO.Path]::GetFullPath($ItemRoot)
if((Split-Path $item -Leaf) -ne '3849057685' -or (Split-Path (Split-Path $item) -Leaf) -ne '1286220'){throw 'Expected the subscribed MNO Steam item 3849057685.'}
$manifest=Get-Content -LiteralPath (Join-Path $PSScriptRoot 'update.json') -Raw -Encoding UTF8 | ConvertFrom-Json
if($manifest.release -ne '1.2.3' -or $manifest.item -ne '3849057685' -or $manifest.format -ne 2){throw 'update.json is not the MNO 1.2.3 manifest.'}
$payload=Join-Path $PSScriptRoot 'update'
$work=Join-Path $env:LOCALAPPDATA 'SEST/MNO-Test'
$backup=Join-Path $work '123-backup-of-122-full'
function Digest([string]$file){ (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash }
function Check-Path([string]$rel){ if($rel -match '(^|/)\.\.(/|$)|[:\\]|^/'){throw "Unexpected path $rel"} }
$old=@{}
foreach($entry in $manifest.baseline){Check-Path $entry.path; $old[$entry.path]=$entry.sha256}
$new=@{}
foreach($entry in $manifest.files){Check-Path $entry.path; $new[$entry.path]=$entry.sha256}
$gone=@($manifest.delete)
foreach($rel in $gone){Check-Path $rel; if(!$old.ContainsKey($rel)){throw "No 1.2.2 record of $rel"}}
$added=@($new.Keys | Where-Object {!$old.ContainsKey($_)})
# How many of the update's paths in the item are as 1.2.3 has them, as 1.2.2 has them, or neither.
function Read-State{
    $is123=0; $is122=0; $other=[Collections.Generic.List[string]]::new()
    foreach($rel in $new.Keys){
        $path=Join-Path $item $rel
        if(!(Test-Path -LiteralPath $path -PathType Leaf)){
            if($old.ContainsKey($rel)){$other.Add($rel)}else{$is122++}
            continue
        }
        $have=Digest $path
        if($have -eq $new[$rel]){$is123++}
        elseif($old.ContainsKey($rel) -and $have -eq $old[$rel]){$is122++}
        else{$other.Add($rel)}
    }
    foreach($rel in $gone){
        $path=Join-Path $item $rel
        if(!(Test-Path -LiteralPath $path -PathType Leaf)){$is123++}
        elseif((Digest $path) -eq $old[$rel]){$is122++}
        else{$other.Add($rel)}
    }
    return [pscustomobject]@{New=$is123; Old=$is122; Other=$other}
}
function Assert-Set([string]$folder,$expected,[string]$what){
    foreach($rel in $expected.Keys){
        $path=Join-Path $folder $rel
        if(!(Test-Path -LiteralPath $path -PathType Leaf) -or (Digest $path) -ne $expected[$rel]){throw "$what is incomplete or changed: $rel"}
    }
}
function Copy-File([string]$from,[string]$to){
    [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($to))|Out-Null
    [IO.File]::Copy($from,$to,$true)
}
# Take files out of the item without erasing them, then drop the folders that are left empty.
function Move-Out($paths,[string]$label){
    $hold=Join-Path $work ("123-$label-"+[guid]::NewGuid().ToString('N').Substring(0,8))
    $folders=@{}
    foreach($rel in $paths){
        $from=Join-Path $item $rel
        if(!(Test-Path -LiteralPath $from -PathType Leaf)){continue}
        $to=Join-Path $hold $rel
        [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($to))|Out-Null
        [IO.File]::Move($from,$to)
        $folder=[IO.Path]::GetDirectoryName($from)
        while($folder.Length -gt $item.Length){$folders[$folder]=$true; $folder=[IO.Path]::GetDirectoryName($folder)}
    }
    foreach($folder in ($folders.Keys | Sort-Object Length -Descending)){
        if([IO.Directory]::Exists($folder) -and @([IO.Directory]::EnumerateFileSystemEntries($folder)).Count -eq 0){[IO.Directory]::Delete($folder,$false)}
    }
    return $hold
}
$total=$new.Count+$gone.Count
$now=Read-State
if($Action -eq 'Status'){
    Write-Host "MNO 1.2.3 adds $($added.Count) files, replaces $($new.Count-$added.Count) and removes $($gone.Count)."
    Write-Host "Of those $total paths the installed item has $($now.New) as 1.2.3, $($now.Old) as 1.2.2 and $($now.Other.Count) as neither."
    $now.Other | Select-Object -First 12 | ForEach-Object {Write-Host "neither: $_"}
    if($now.New -eq $total){Write-Host 'The installed item holds the whole 1.2.3 update.'}
    elseif($now.Old -eq $total){Write-Host 'The installed item is the published 1.2.2.'}
    else{Write-Host 'Mixed or unexpected files. Run 2-Test-Restore.cmd, or let Steam verify the item.'}
    return
}
if(Get-Process -Name 'Sea Power','SeaPower' -ErrorAction SilentlyContinue){throw 'Close Sea Power before continuing.'}
if($Action -eq 'Install'){
    if($now.New -eq $total){Write-Host 'Already installed: the item holds the whole 1.2.3 update.'; return}
    if($now.Old -ne $total){throw 'The installed item is not the published 1.2.2. Run with -Action Status, and let Steam verify the item.'}
    Assert-Set $payload $new 'The update folder beside this script'
    if(!(Test-Path -LiteralPath $backup)){
        foreach($rel in $old.Keys){Copy-File (Join-Path $item $rel) (Join-Path $backup $rel)}
    }
    Assert-Set $backup $old "The backup at $backup"
    foreach($rel in $new.Keys){Copy-File (Join-Path $payload $rel) (Join-Path $item $rel)}
    $hold=Move-Out $gone 'removed-by-123'
    $after=Read-State
    if($after.New -ne $total){throw 'Install incomplete. Run with -Action Restore.'}
    Write-Host "MNO 1.2.3 test files installed: $($new.Count) written, $($gone.Count) moved to $hold"
    Write-Host "The 1.2.2 originals are in $backup"
    return
}
if($now.Old -eq $total){Write-Host 'Nothing to restore: the item is the published 1.2.2.'; return}
if(!(Test-Path -LiteralPath $backup)){throw "No 1.2.2 backup at $backup. Let Steam verify the item instead (Properties, Installed Files)."}
Assert-Set $backup $old "The backup at $backup"
foreach($rel in $old.Keys){Copy-File (Join-Path $backup $rel) (Join-Path $item $rel)}
$hold=Move-Out $added 'test-files'
$after=Read-State
if($after.Old -ne $total){throw 'Restore incomplete. Let Steam verify the item.'}
Write-Host "The installed item is the published 1.2.2 again. The 1.2.3 test files were moved to $hold and the backup was kept."
