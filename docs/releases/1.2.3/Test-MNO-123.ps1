#Requires -Version 5.1
# Puts the nine MNO 1.2.3 files into the installed MNO Steam item for a play test,
# and takes them out again. Install keeps the 1.2.2 originals in a backup folder;
# Restore puts them back. Nothing is uploaded and no other file is touched.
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
if($manifest.release -ne '1.2.3' -or $manifest.item -ne '3849057685'){throw 'update.json is not the MNO 1.2.3 manifest.'}
$payload=Join-Path $PSScriptRoot 'update'
$backup=Join-Path $env:LOCALAPPDATA 'SEST/MNO-Test/123-backup-of-122'
function Digest([string]$file){ (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash }
$old=@{}
foreach($entry in $manifest.baseline){$old[$entry.path]=$entry.sha256}
# Which release each of the nine files in a folder is: 1.2.2, 1.2.3, missing or other.
function Read-State([string]$folder){
    $state=[ordered]@{}
    foreach($f in $manifest.files){
        if($f.path -match '(^|/)\.\.(/|$)|[:\\]|^/'){throw "Unexpected path $($f.path)"}
        $path=Join-Path $folder $f.path
        if(!(Test-Path -LiteralPath $path -PathType Leaf)){$state[$f.path]='missing'; continue}
        $have=Digest $path
        if($have -eq $f.sha256){$state[$f.path]='1.2.3'}
        elseif($have -eq $old[$f.path]){$state[$f.path]='1.2.2'}
        else{$state[$f.path]='other'}
    }
    return $state
}
function Count-State($state,[string]$value){ @($state.Values | Where-Object {$_ -eq $value}).Count }
function Copy-Set([string]$from,[string]$to){
    foreach($f in $manifest.files){
        $target=Join-Path $to $f.path
        [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target))|Out-Null
        [IO.File]::Copy((Join-Path $from $f.path),$target,$true)
    }
}
$total=@($manifest.files).Count
$now=Read-State $item
if($Action -eq 'Status'){
    foreach($name in $now.Keys){Write-Host ("{0,-6} {1}" -f $now[$name],$name)}
    if((Count-State $now '1.2.3') -eq $total){Write-Host 'The installed item holds all nine 1.2.3 files.'}
    elseif((Count-State $now '1.2.2') -eq $total){Write-Host 'The installed item is the published 1.2.2.'}
    else{Write-Host 'Mixed or unexpected files. Let Steam verify the item before installing.'}
    return
}
if(Get-Process -Name 'Sea Power','SeaPower' -ErrorAction SilentlyContinue){throw 'Close Sea Power before continuing.'}
if($Action -eq 'Install'){
    if((Count-State $now '1.2.3') -eq $total){Write-Host 'Already installed: all nine files are 1.2.3.'; return}
    if((Count-State $now '1.2.2') -ne $total){throw 'The installed item is not the published 1.2.2. Run with -Action Status, and let Steam verify the item.'}
    if((Count-State (Read-State $payload) '1.2.3') -ne $total){throw 'The update folder beside this script is incomplete or changed.'}
    if(Test-Path -LiteralPath $backup){
        if((Count-State (Read-State $backup) '1.2.2') -ne $total){throw "An unexpected backup exists at $backup. Move it away first."}
    } else {
        Copy-Set $item $backup
        if((Count-State (Read-State $backup) '1.2.2') -ne $total){throw "Backup incomplete at $backup. Nothing was changed."}
    }
    Copy-Set $payload $item
    if((Count-State (Read-State $item) '1.2.3') -ne $total){throw 'Install incomplete. Run with -Action Restore.'}
    Write-Host "MNO 1.2.3 test files installed. The 1.2.2 originals are in $backup"
    return
}
if((Count-State $now '1.2.2') -eq $total){Write-Host 'Nothing to restore: all nine files are 1.2.2.'; return}
if(!(Test-Path -LiteralPath $backup) -or (Count-State (Read-State $backup) '1.2.2') -ne $total){throw "No complete 1.2.2 backup at $backup. Let Steam verify the item instead (Properties, Installed Files)."}
Copy-Set $backup $item
if((Count-State (Read-State $item) '1.2.2') -ne $total){throw 'Restore incomplete. Let Steam verify the item.'}
Write-Host 'The installed item is the published 1.2.2 again. The backup was kept.'
