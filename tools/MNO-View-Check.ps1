# Windows PowerShell 5.1 or PowerShell 7. Reads game files and creates one local text report.
param(
    [string]$PlayerFolder = (Join-Path $env:USERPROFILE 'AppData\LocalLow\Triassic Games\Sea Power'),
    [string]$GameRoot, [string]$WorkshopRoot,
    [string]$OutputDirectory = $PSScriptRoot
)
$ErrorActionPreference = 'Stop'
$log = Join-Path $PlayerFolder 'Player.log'
$lines = New-Object 'System.Collections.Generic.List[string]'
$lines.Add('MNO display and DCM review. Times are UTC at the end of each window.')
$lines.Add('A compass move is a routing clue. A running plugin does not establish overlay visibility.')
$lines.Add('Numbers from settings, logs and disk may describe different sessions. Compare timestamps.')
$first = Get-Content -LiteralPath $log -TotalCount 1
if (!$GameRoot -and $first -match "^Mono path\[0\] = '(.+)[\\/]Sea Power_Data[\\/]Managed'") {
    if (Test-Path -LiteralPath $Matches[1] -PathType Container) { $GameRoot = $Matches[1] }
}
$lines.Add('Player.log last written (UTC) ' + (Get-Item -LiteralPath $log).LastWriteTimeUtc.ToString('s'))
$ini = Join-Path $PlayerFolder 'usersettings.ini'
if (Test-Path -LiteralPath $ini -PathType Leaf) {
    foreach ($entry in (Get-Content -LiteralPath $ini)) {
        if ($entry -match '^(ScreenWidth|ScreenHeight|FullscreenMode|WorldViewMonitor|BrightNightMode|SSMSEnabled|SunShaftsEnabled|PipRenderRate|TargetFrameRate|VSync|OceanDetail|VegetationDetail|ShadowQuality|AntiAliasing|RefreshRateNumerator|RefreshRateDenominator)=[a-z0-9.]+$') { $lines.Add($entry) }
    }
}
if ($GameRoot) {
    $be = Join-Path $GameRoot 'BepInEx'
    if (!$WorkshopRoot) {
        $WorkshopRoot = Join-Path (Split-Path (Split-Path $GameRoot -Parent) -Parent) 'workshop\content\1286220'
    }
    foreach ($name in @('Keel-report.txt','Keel-log.txt')) {
        $file = Join-Path $be $name
        if (!(Test-Path -LiteralPath $file -PathType Leaf)) { continue }
        $lines.Add($name + ' last written (UTC) ' + (Get-Item -LiteralPath $file).LastWriteTimeUtc.ToString('s'))
        foreach ($entry in (Get-Content -LiteralPath $file -Encoding UTF8)) {
            if ($entry -match '^\[(RUNNING|FAILED|SKIPPED)\] (.{1,80}?) \([^)]+\).*?\(Workshop (3813157776|3847479552|3849094699|3820272150|3833019654|3826396311|3843688859|3784474738)\), ([\w.-]+\.dll)' -and $name -eq 'Keel-report.txt') {
                $lines.Add(('{0} {1} {2} {3}' -f $Matches[1],$Matches[3],$Matches[2],$Matches[4]))
            } elseif ($entry -match '(Detected Sea Power game version: [0-9a-z.-]+|MISSING AI\.ShipAntiShipMissileAutoEngagementBlocked|DCM Buildings ready: \d+ hooks placed|Installations saved: \d+|Buildings saved for \d+ base\(s\) \([\d,]+ characters\)|Starting power grid: \d+ substations and \d+ power lines placed)') {
                $lines.Add($Matches[1])
            }
        }
    }
}
$spec = Join-Path $PSScriptRoot 'optional-mod-profiles.json'
if (!$WorkshopRoot -or !(Test-Path -LiteralPath $spec -PathType Leaf)) {
    $lines.Add('DCM file comparison unavailable. Supply WorkshopRoot and keep optional-mod-profiles.json beside this script.')
} else {
    $manifest = Get-Content -LiteralPath $spec -Raw | ConvertFrom-Json
    function Compare-MnoInput([string]$File,[string]$Hash,[string]$Name) {
        if (!(Test-Path -LiteralPath $File -PathType Leaf)) { $lines.Add("Missing $Name"); return }
        if ((Get-FileHash -LiteralPath $File -Algorithm SHA256).Hash -ne $Hash) { $lines.Add("Changed $Name"); return }
        $lines.Add("Matched $Name")
    }
    if ($GameRoot) { Compare-MnoInput (Join-Path $GameRoot 'Sea Power_Data\Managed\Seapower-Scripts.dll') $manifest.native_sha256 'beta game assembly' }
    Compare-MnoInput (Join-Path $WorkshopRoot '3813157776\DynamicCampaignMod.dll') $manifest.dcm_core_sha256 'DCM core'
    foreach ($id in @('3847479552','3849094699')) {
        $item = $manifest.items.$id
        $base = Join-Path $WorkshopRoot $id
        if (!(Test-Path -LiteralPath $base -PathType Container)) { $lines.Add("Optional item absent $id"); continue }
        foreach ($group in @($item.dlls,$item.data_files)) {
            if (!$group) { continue }
            foreach ($prop in $group.PSObject.Properties) { Compare-MnoInput (Join-Path $base $prop.Name) $prop.Value "$id/$($prop.Name)" }
        }
        foreach ($f in (Get-ChildItem -LiteralPath $base -Recurse -File)) {
            $rel = $f.FullName.Substring((Get-Item -LiteralPath $base).FullName.Length+1).Replace('\','/')
            if ($rel -in @('settings.json','_info.ini')) { continue }
            if (($f.Extension -eq '.dll' -and !$item.dlls.$rel) -or ($item.data_files -and $f.Extension -in @('.json','.ini') -and !$item.data_files.$rel)) { $lines.Add("Unreviewed $id/$rel") }
        }
    }
}
$lines.Add('Timing lines are nested. Do not add them. Only compare steady focused windows in the same scene at the same simulation speed.')
$windows = 0
foreach ($entry in (Get-Content -LiteralPath $log -Encoding UTF8 -ReadCount 1)) {
    if ($entry -match '\[SEST UI Follow-up\] (Frame pacing \(|Display sample:|Camera compass moved to |Stutter UI methods \(|Perf \(30 s|Stutter memory \()') {
        if ($Matches[1] -eq 'Frame pacing (') { $windows++ }
        $lines.Add($entry.Substring($entry.IndexOf('[SEST UI Follow-up]')))
    } elseif ($entry -match '^\[HighAltitudeSkyFix\] (Camera audit Main Camera |World camera .Main Camera.)') {
        $lines.Add($entry)
    }
}
if (!$windows) { $lines.Add('No tactical frame reports found. A campaign map or failed battle can have no samples.') }
$path = Join-Path $OutputDirectory ('MNO-View-' + (Get-Date -Format 'yyyyMMdd-HHmmss') + '-' + [guid]::NewGuid().ToString('N').Substring(0,6) + '.txt')
$stream = [IO.File]::Open($path,[IO.FileMode]::CreateNew,[IO.FileAccess]::Write)
try { $writer = [IO.StreamWriter]::new($stream); try { foreach ($line in $lines) { $writer.WriteLine($line) } } finally { $writer.Dispose() } } finally { $stream.Dispose() }
Write-Output "$windows frame reports. Attach $path"
