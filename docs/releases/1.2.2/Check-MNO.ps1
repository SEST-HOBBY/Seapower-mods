#Requires -Version 5.1
[CmdletBinding()]
param([string]$GameRoot='C:\Program Files (x86)\Steam\steamapps\common\Sea Power',
[string]$PlayerFolder=(Join-Path $env:USERPROFILE 'AppData\LocalLow\Triassic Games\Sea Power'))
$ErrorActionPreference='Stop'
$base=Join-Path (Split-Path (Split-Path $GameRoot)) 'workshop/content/1286220'
if(!(Test-Path -LiteralPath $base)){throw 'Pass -GameRoot with the Sea Power game folder.'}
$out=Join-Path $PSScriptRoot ('MNO-Check-'+(Get-Date -Format yyyyMMdd-HHmmss)+'.txt')
$report=Join-Path $GameRoot 'BepInEx/Keel-report.txt'
$settings=Join-Path $PlayerFolder 'usersettings.ini'
$items=[ordered]@{'3849057685'='MNO';'3857664985'='MNO Loader';'3813157776'='DCM';'3847479552'='Ground';'3849094699'='Construction';'3818251045'='Group Manager';'3826122523'='Topo';'3775128499'='PLAN';'3444379330'='Dutch Navy';'3817593145'='UNREP';'3814016483'='JMSDF';'3804868806'='Drone Control'}
$active='';$keel=''
if(Test-Path -LiteralPath $settings){
 $ini=Get-Content -LiteralPath $settings -Raw
 if($ini -match '(?ims)^\[LoadOrder\][ \t]*\r?$(.*?)(?=^\[|\z)'){$active=$Matches[1]}
}
if(Test-Path -LiteralPath $report){$keel=Get-Content -LiteralPath $report -Raw -Encoding UTF8}
$lines=[Collections.Generic.List[string]]::new()
$lines.Add("MNO diagnostic at $(Get-Date -Format s) | selected Steam library only")
$lines.Add(($keel -split '\r?\n'|Select-Object -First 3) -join ' ')
if($active -match '(?im)^NumberOfModFiles=(\d+)'){$lines.Add("Declared active list count $($Matches[1])")}
foreach($id in $items.Keys){
 $dir=Join-Path $base $id
 $slot='not listed'
 if(!$active){$slot='unknown'}
 elseif($active -match "(?im)^Mod(\d+)Directory[ \t]*=[ \t]*$id[ \t]*(?:,[ \t]*(True|False))?(?:,.*)?[ \t]*\r?$"){$slot="$($Matches[1]) enabled=$($Matches[2] -ne 'False')"}
 $lines.Add("$($items[$id]) $id | installed=$(Test-Path -LiteralPath $dir) | slot=$slot")
 $hits=@($keel -split '\r?\n' | Where-Object {$_ -match "^\[.+?\].*Workshop $id\)"})
 if(!$hits.Count){$lines.Add("  No Keel plugin entry (normal for data-only items)")}
 foreach($h in $hits){$lines.Add(($h -split ', [A-Z]:\\')[0])}
 if(Test-Path -LiteralPath $dir){
 foreach($dll in Get-ChildItem -LiteralPath $dir -File -Recurse -Filter '*.dll'){
 $lines.Add("  $($dll.Name) $((Get-FileHash -LiteralPath $dll.FullName).Hash) $($dll.LastWriteTimeUtc.ToString('s'))Z")
 }}
}
foreach($asset in 'assets/ships/055/052c/052c_hull.obj','assets/models/oto127/oto127.obj'){
 $matchesFound=@(foreach($folder in Get-ChildItem -LiteralPath $base -Directory){if(Test-Path -LiteralPath (Join-Path $folder.FullName $asset)){$folder.Name}})
 $lines.Add("$asset | providers in selected library = $($matchesFound -join ',')")
}
foreach($file in (Join-Path $GameRoot 'BepInEx/Keel-log.txt'),(Join-Path $PlayerFolder 'Player.log'),(Join-Path $PlayerFolder 'Player-prev.log')){
 if(!(Test-Path -LiteralPath $file)){continue}
 $lines.Add("$(Split-Path $file -Leaf) modified $((Get-Item -LiteralPath $file).LastWriteTime.ToString('s'))")
 $hits=Select-String -LiteralPath $file -Pattern 'DCMBuildings|DCMGroundForces|3849094699|3847479552|UpdateMachLimit|Aircraft telegraph fault|battle air sections|initAircraft|MissionWriter|NullReferenceException|Ground Forces|Construction Options|map shortcuts|Ground filter|Topo style|Store link' | Where-Object {$_.Line -notmatch 'Subscribed Items ='} | Select-Object -Last 110
 foreach($hit in $hits){$t=$hit.Line -replace '(?i)[A-Z]:\\Users\\[^\\]+','<user>'; $lines.Add("$($hit.LineNumber) "+$t.Substring(0,[Math]::Min(500,$t.Length)))}
}
$lines | Set-Content -LiteralPath $out -Encoding UTF8
Write-Host "Review and attach $out"
