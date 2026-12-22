param([ValidateSet('Enable','Collect')][string]$Action='Collect',[string]$GameRoot='C:\Program Files (x86)\Steam\steamapps\common\Sea Power',[string]$PlayerFolder=(Join-Path $env:USERPROFILE 'AppData\LocalLow\Triassic Games\Sea Power'))
$ErrorActionPreference='Stop'
if(Get-Process -Name 'Sea Power','SeaPower' -ErrorAction SilentlyContinue){throw 'Close Sea Power first.'}
$dir=Join-Path $PlayerFolder 'SEST'
$flag=Join-Path $dir 'step-probe-v1.txt'
$mark=Join-Path $PSScriptRoot 'probe-owned.txt'
$log=Join-Path $GameRoot 'BepInEx/Keel-log.txt'
if(!(Test-Path -LiteralPath $log)){throw 'Keel-log.txt missing. Check GameRoot.'}
if($Action -eq 'Enable'){
 if(Test-Path -LiteralPath $flag){throw 'Probe file already exists. Left unchanged.'}
 [IO.Directory]::CreateDirectory($dir)|Out-Null
 New-Item -Path $flag -ItemType File -Value '1'|Out-Null
 (Get-Item $flag).LastWriteTimeUtc.Ticks|Set-Content $mark
 Write-Host 'Probe enabled. Play a battle, quit and run Collect.'
 return
}
$out=Join-Path $PSScriptRoot ('MNO-Performance-'+(Get-Date -Format yyyyMMdd-HHmmss)+'.txt')
Select-String -LiteralPath $log -Pattern 'Simulation clock:|Long step:|Steps >=250ms|Step probe |Frame pacing \(|Perf \(30 s; nested|DCM Buildings ready|musters at|Land fronts on the map|UpdateMachLimit|initAircraft|NullReferenceException' | ForEach-Object {$_.Line -replace '(?i)[A-Z]:\\Users\\[^\\]+','<user>'} | Set-Content -Encoding UTF8 $out
if((Test-Path $mark) -and (Test-Path $flag) -and ((Get-Item $flag).LastWriteTimeUtc.Ticks.ToString() -eq (Get-Content $mark -First 1)) -and ((Get-Content $flag -Raw) -eq '1')){
 Remove-Item -LiteralPath $flag
 Remove-Item -LiteralPath $mark
}
Write-Host "Review and send $out"
