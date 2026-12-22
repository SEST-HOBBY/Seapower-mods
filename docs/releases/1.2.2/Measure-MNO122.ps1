#Requires -Version 5.1
# Local, read-only inventory of the installed item. No registry or network access.
param([string]$Item='C:\Program Files (x86)\Steam\steamapps\workshop\content\1286220\3849057685')
$ErrorActionPreference='Stop'
$root=(Get-Item -LiteralPath $Item).FullName
if ((Split-Path $root -Leaf) -ne '3849057685' -or !(Test-Path -LiteralPath (Join-Path $root '_info.ini'))) {
    throw 'Pass -Item with the installed MNO Workshop folder ending in 3849057685.'
}
if (($PSScriptRoot+'/').StartsWith($root+'/',[StringComparison]::OrdinalIgnoreCase) -or
    $PSScriptRoot.StartsWith($root+'\',[StringComparison]::OrdinalIgnoreCase)) {throw 'Run from Downloads.'}
$dest=Join-Path $PSScriptRoot ('MNO-122-hashes-'+(Get-Date -Format yyyyMMdd-HHmmss)+'.json')
$sha=[Security.Cryptography.SHA256]::Create()
function Measure-Tree([string]$folder) {
    foreach($f in Get-ChildItem -Force -LiteralPath $folder) {
        if($f.Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Unexpected link in item'}
        if($f.PSIsContainer){Measure-Tree $f.FullName; continue}
        $rel=$f.FullName.Substring($root.Length+1).Replace('\','/')
        $stream=$f.OpenRead()
        try {$digest=[BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-','').ToLowerInvariant()}
        finally {$stream.Dispose()}
        $row=[ordered]@{path=$rel; bytes=$f.Length; sha256=$digest}
        if($rel -eq 'vessels/usn_lhd_wasp.ini'){
            $txt=[Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes($f.FullName)).Replace("`r`n","`n").TrimEnd([char]10)
            $txt=$txt -creplace '\n+\[Measured\]\n',"`n`n[Measured]`n"
            $row.normalized=[BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::ASCII.GetBytes($txt))).Replace('-','').ToLowerInvariant()
        }
        $row
    }
}
try {$files=@(Measure-Tree $root)} finally {$sha.Dispose()}
$result=[ordered]@{item='3849057685';files=$files}
$result | ConvertTo-Json -Depth 4 -Compress | Out-File -LiteralPath $dest -Encoding utf8 -NoClobber
Write-Host "Measured $($files.Count) files. Attach $dest"
