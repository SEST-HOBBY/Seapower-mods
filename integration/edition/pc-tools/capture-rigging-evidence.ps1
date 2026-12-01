# Read-only diagnostic. Run AFTER quitting Sea Power. No game/Steam/marker changes.
# -RunSpec and -FixedSave are an optional pair; the save itself is never included.
param(
    [Parameter(Mandatory=$true)]
    [ValidatePattern('\A(?:standalone-on|standalone-off|[A-Za-z0-9]{1,32})\z')]
    [string]$Label,
    [string]$GameRoot='', [string]$WorkshopRoot='', [string]$PlayerRoot='',
    [string]$OutputDirectory='', [string]$RunSpec='', [string]$FixedSave='',
    [string]$MnoWorkshopItemId='3812461539'
)
$ErrorActionPreference='Stop'
[UInt64]$itemNumber=0
if ($MnoWorkshopItemId -cnotmatch '\A[1-9][0-9]{5,19}\z' -or -not [UInt64]::TryParse($MnoWorkshopItemId,[ref]$itemNumber)) { throw 'MnoWorkshopItemId must be a positive numeric Steam Workshop ID (6-20 digits within UInt64).' }
if ([bool]$RunSpec -ne [bool]$FixedSave) { throw 'Pass -RunSpec and -FixedSave together, or omit both.' }
if (@(Get-Process -Name 'Sea Power','SeaPower' -ErrorAction SilentlyContinue).Count) { throw 'Close Sea Power first.' }
if (!$OutputDirectory) { $OutputDirectory=Join-Path ([Environment]::GetFolderPath('UserProfile')) 'Downloads' }
if (!(Test-Path -LiteralPath $OutputDirectory -PathType Container)) { throw 'OutputDirectory must exist.' }

# Explicit roots are authoritative. Do not touch the registry or Steam VDF when
# both are supplied; this also permits read-only synthetic fixtures off Windows.
if (!$GameRoot -or !$WorkshopRoot) {
    if ($env:OS -ne 'Windows_NT') { throw 'Pass -GameRoot and -WorkshopRoot explicitly on this platform.' }
    $steam=(Get-ItemProperty -LiteralPath 'HKCU:\Software\Valve\Steam' -ErrorAction SilentlyContinue).SteamPath
    if (!$steam) { $steam=Join-Path ${env:ProgramFiles(x86)} 'Steam' }
    $libs=@($steam)
    $vdf=Join-Path $steam 'steamapps\libraryfolders.vdf'
    if (Test-Path -LiteralPath $vdf) {
        foreach ($m in [regex]::Matches([IO.File]::ReadAllText($vdf),'"path"\s*"([^"]+)"')) { $libs += $m.Groups[1].Value.Replace('\\','\') }
    }
    $libs=@($libs | Where-Object { ![string]::IsNullOrWhiteSpace($_) } | ForEach-Object {
        ([IO.Path]::GetFullPath($_.Replace('/','\'))).TrimEnd([char[]]'\/') + '\'
    } | Sort-Object -Unique)
    if (!$GameRoot) {
        $hits=@($libs | ForEach-Object { Join-Path $_ 'steamapps\common\Sea Power' } | Where-Object { Test-Path -LiteralPath (Join-Path $_ 'BepInEx') -PathType Container })
        if ($hits.Count -ne 1) { throw ('Found {0} Sea Power installs containing BepInEx. Steam libraries checked: {1}. Pass -GameRoot explicitly.' -f $hits.Count,($libs -join '; ')) }
        $GameRoot=$hits[0]
    }
    if (!$WorkshopRoot) {
        $hits=@($libs | ForEach-Object { Join-Path $_ 'steamapps\workshop\content\1286220' } | Where-Object { Test-Path -LiteralPath (Join-Path $_ '3826122523') -PathType Container })
        if ($hits.Count -ne 1) { throw ('Found {0} Workshop libraries containing item 3826122523. Steam libraries checked: {1}. Pass -WorkshopRoot explicitly.' -f $hits.Count,($libs -join '; ')) }
        $WorkshopRoot=$hits[0]
    }
}
if (!$PlayerRoot) {
    if (!$env:USERPROFILE) { throw 'Pass -PlayerRoot explicitly on this platform.' }
    $PlayerRoot=Join-Path $env:USERPROFILE 'AppData\LocalLow\Triassic Games\Sea Power'
}
foreach ($entry in @(@('GameRoot',$GameRoot),@('WorkshopRoot',$WorkshopRoot),@('PlayerRoot',$PlayerRoot))) {
    if (!(Test-Path -LiteralPath $entry[1] -PathType Container)) { throw ('Invalid '+$entry[0]+': '+$entry[1]) }
}
$GameRoot=(Get-Item -LiteralPath $GameRoot).FullName
$WorkshopRoot=(Get-Item -LiteralPath $WorkshopRoot).FullName
$PlayerRoot=(Get-Item -LiteralPath $PlayerRoot).FullName
$OutputDirectory=(Get-Item -LiteralPath $OutputDirectory).FullName
# Keep the only persistent write outside every protected input tree. Compare
# normalized directory paths with a separator boundary, case-insensitively
# for Windows; a sibling sharing a name prefix is not a descendant.
foreach ($protected in @($GameRoot,$WorkshopRoot,$PlayerRoot)) {
    $rootPath=$protected.TrimEnd([char[]]'\/')
    $outputPath=$OutputDirectory.TrimEnd([char[]]'\/')
    $prefix=$rootPath+[IO.Path]::DirectorySeparatorChar
    if ($outputPath.Equals($rootPath,[StringComparison]::OrdinalIgnoreCase) -or
        $outputPath.StartsWith($prefix,[StringComparison]::OrdinalIgnoreCase)) {
        throw 'OutputDirectory must be outside GameRoot, WorkshopRoot and PlayerRoot.'
    }
}

function Read-BoundedBytes([string]$Path,[long]$Limit) {
    $stream=[IO.File]::Open($Path,[IO.FileMode]::Open,[IO.FileAccess]::Read,[IO.FileShare]::Read)
    try {
        if ($stream.Length -gt $Limit) { throw ('File exceeds '+$Limit+' bytes: '+$Path) }
        $bytes=[byte[]]::new([int]$stream.Length)
        $offset=0
        while ($offset -lt $bytes.Length) {
            $count=$stream.Read($bytes,$offset,$bytes.Length-$offset)
            if ($count -eq 0) { throw ('File changed while reading: '+$Path) }
            $offset += $count
        }
        if ($stream.Length -ne $bytes.Length) { throw ('File changed while reading: '+$Path) }
        return ,$bytes
    } finally { $stream.Dispose() }
}
function Hash-Bytes([byte[]]$Bytes) {
    $sha=[Security.Cryptography.SHA256]::Create()
    try { return [BitConverter]::ToString($sha.ComputeHash($Bytes)).Replace('-','').ToLowerInvariant() }
    finally { $sha.Dispose() }
}
function Decode-Text([byte[]]$Bytes) {
    $memory=[IO.MemoryStream]::new($Bytes,$false)
    $reader=[IO.StreamReader]::new($memory,[Text.Encoding]::UTF8,$true)
    try { return $reader.ReadToEnd() }
    finally { $reader.Dispose(); $memory.Dispose() }
}

$specBytes=$null; $specRecord=$null; $saveRecord=$null
if ($RunSpec) {
    if (!(Test-Path -LiteralPath $RunSpec -PathType Leaf)) { throw 'RunSpec must name an existing JSON file.' }
    if (!(Test-Path -LiteralPath $FixedSave -PathType Leaf)) { throw 'FixedSave must name an existing file.' }
    $specInfo=Get-Item -LiteralPath $RunSpec
    $saveInfo=Get-Item -LiteralPath $FixedSave
    $RunSpec=$specInfo.FullName; $FixedSave=$saveInfo.FullName
    $specBytes=Read-BoundedBytes $RunSpec 1048576
    [string]$specText=Decode-Text $specBytes
    if (!$specText.TrimStart().StartsWith('{')) { throw 'RunSpec must contain a JSON object.' }
    $parsedSpec=ConvertFrom-Json -InputObject $specText -ErrorAction Stop
    if ($parsedSpec -isnot [pscustomobject]) { throw 'RunSpec must contain a JSON object.' }
    $specRecord=[ordered]@{file_name=$specInfo.Name;archive_member='run-spec.json';bytes=$specBytes.Length;sha256=(Hash-Bytes $specBytes);operator_declared=$true}
    $saveRecord=[ordered]@{file_name=$saveInfo.Name;bytes=$saveInfo.Length;sha256=(Get-FileHash -LiteralPath $FixedSave -Algorithm SHA256).Hash.ToLowerInvariant();last_write_utc=$saveInfo.LastWriteTimeUtc.ToString('o');actual_loaded_save_verified=$false}
}

$markerPath=Join-Path $PlayerRoot 'SEST\rigging-diagnostics-v1.txt'
$markerBytes=$null
$marker=[ordered]@{relative_path='SEST/rigging-diagnostics-v1.txt';present=$false;bytes=$null;sha256=$null;bytes_hex=$null;archive_member=$null;state='absent';parser_would_enable=$false;runtime_state_verified=$false;scope='File state at capture time only; verify the observer startup log for the state used by the run.'}
if (Test-Path -LiteralPath $markerPath -PathType Leaf) {
    $markerInfo=Get-Item -LiteralPath $markerPath
    $marker.present=$true; $marker.bytes=$markerInfo.Length
    if ($markerInfo.Length -gt 64) {
        $marker.state='oversize-disabled'
        $marker.scope='Marker exceeds 64 bytes; content and hash are unavailable because this capture does not read oversized markers. Runtime state remains unverified.'
    } else {
        $markerBytes=Read-BoundedBytes $markerPath 64
        $marker.bytes=$markerBytes.Length; $marker.sha256=Hash-Bytes $markerBytes
        $marker.bytes_hex=[BitConverter]::ToString($markerBytes).Replace('-','').ToLowerInvariant()
        $marker.archive_member='rigging-diagnostics-v1.txt'
        $marker.parser_would_enable=(Decode-Text $markerBytes).Trim() -ceq '1'
        $marker.state=if ($marker.parser_would_enable) { 'enabled-content' } else { 'disabled-content' }
    }
}

$stamp=Get-Date -Format 'yyyyMMdd-HHmmss'
$stage=Join-Path ([IO.Path]::GetTempPath()) ('MNO-Rigging-'+[Guid]::NewGuid().ToString('N'))
$out=Join-Path $OutputDirectory ('MNO-Rigging-'+$Label+'-'+$stamp+'-'+[Guid]::NewGuid().ToString('N')+'.zip')
[void][IO.Directory]::CreateDirectory($stage)
try {
    if ($null -ne $specBytes) { [IO.File]::WriteAllBytes((Join-Path $stage 'run-spec.json'),$specBytes) }
    if ($null -ne $markerBytes) { [IO.File]::WriteAllBytes((Join-Path $stage 'rigging-diagnostics-v1.txt'),$markerBytes) }
    $rows=@()
    foreach ($id in @('3843688859','3826122523','3826396311','3833019654')) {
        $folder=Join-Path $WorkshopRoot $id
        $exists=Test-Path -LiteralPath $folder -PathType Container
        $images=@()
        if ($exists) {
            foreach ($f in Get-ChildItem -LiteralPath $folder -Filter 'SeaPowerRigging.dll' -File -Recurse) {
                $images += [ordered]@{path=$f.FullName.Substring($folder.Length).TrimStart([char[]]'\/');bytes=$f.Length;sha256=(Get-FileHash -LiteralPath $f.FullName -Algorithm SHA256).Hash.ToLowerInvariant();file_version=$f.VersionInfo.FileVersion}
            }
        }
        $rows += [ordered]@{item=$id;folder_present=$exists;images=$images}
    }
    $payload=@()
    foreach ($rel in @('BepInEx\config\SEST-BetaAnchorChain\AnchorChain.dll','BepInEx\plugins\SEST.BetaSafeBootstrap.dll','Sea Power_Data\Managed\Seapower-Scripts.dll')) {
        $p=Join-Path $GameRoot $rel
        if (Test-Path -LiteralPath $p -PathType Leaf) { $payload += [ordered]@{path=$rel;sha256=(Get-FileHash -LiteralPath $p -Algorithm SHA256).Hash.ToLowerInvariant()} }
    }
    foreach ($rel in @('SEST.RuntimeFixes.dll','SEST.ContactsFix.dll','SEST.IdentifyDataPaths.dll')) {
        $p=Join-Path $WorkshopRoot ($MnoWorkshopItemId+'\plugins\'+$rel)
        if (Test-Path -LiteralPath $p -PathType Leaf) { $payload += [ordered]@{path=($MnoWorkshopItemId+'/plugins/'+$rel);sha256=(Get-FileHash -LiteralPath $p -Algorithm SHA256).Hash.ToLowerInvariant()} }
    }
    $logs=@(); $missingLogs=@(); $sourceLogs=@()
    foreach ($pair in @(@((Join-Path $GameRoot 'BepInEx\LogOutput.log'),'BepInEx.log'),@((Join-Path $PlayerRoot 'Player.log'),'Player.log'),@((Join-Path $PlayerRoot 'Player-prev.log'),'Player-prev.log'),@((Join-Path $PlayerRoot 'load-order.ini'),'load-order.ini'))) {
        $p=$pair[0]; $name=$pair[1]
        if (Test-Path -LiteralPath $p -PathType Leaf) {
            $f=Get-Item -LiteralPath $p; $hash=(Get-FileHash -LiteralPath $p -Algorithm SHA256).Hash.ToLowerInvariant()
            $dest=Join-Path $stage $name; [IO.File]::Copy($p,$dest)
            if ((Get-FileHash -LiteralPath $dest -Algorithm SHA256).Hash.ToLowerInvariant() -ne $hash) { throw ('Log changed during capture: '+$name) }
            $logs += [ordered]@{name=$name;last_write_utc=$f.LastWriteTimeUtc.ToString('o');sha256=$hash;bytes=$f.Length}
            $sourceLogs += [ordered]@{path=$p;name=$name;sha256=$hash}
        } else { $missingLogs += $name }
    }
    foreach ($source in $sourceLogs) {
        if ((Get-FileHash -LiteralPath $source.path -Algorithm SHA256).Hash.ToLowerInvariant() -ne $source.sha256) { throw ('Log changed during capture: '+$source.name) }
    }
    if ($RunSpec) {
        if ((Get-FileHash -LiteralPath $RunSpec -Algorithm SHA256).Hash.ToLowerInvariant() -ne $specRecord.sha256) { throw 'RunSpec changed during capture.' }
        if ((Get-FileHash -LiteralPath $FixedSave -Algorithm SHA256).Hash.ToLowerInvariant() -ne $saveRecord.sha256) { throw 'FixedSave changed during capture.' }
    }
    if ($null -ne $markerBytes) {
        $check=Read-BoundedBytes $markerPath 64
        if ((Hash-Bytes $check) -ne $marker.sha256) { throw 'Diagnostic marker changed during capture.' }
    } elseif (!$marker.present -and (Test-Path -LiteralPath $markerPath -PathType Leaf)) { throw 'Diagnostic marker appeared during capture.' }
    if (@(Get-Process -Name 'Sea Power','SeaPower' -ErrorAction SilentlyContinue).Count) { throw 'Game restarted during capture; quit and retry.' }
    [ordered]@{format='mno-rigging-evidence/1';label=$Label;mno_workshop_item_id=$MnoWorkshopItemId;created_utc=(Get-Date).ToUniversalTime().ToString('o');providers=$rows;payload=$payload;logs=$logs;missing_logs=$missingLogs;diagnostic_marker=$marker;run_spec=$specRecord;fixed_save=$saveRecord;scope='Read-only capture. Label and run specification are operator declarations, not proof of actual loaded save, selected provider, runtime marker state or gameplay controls. Fixed-save bytes and DLL binaries are not included. Logs may contain private information.'} | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $stage 'evidence.json') -Encoding UTF8
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [IO.Compression.ZipFile]::CreateFromDirectory($stage,$out)
    Write-Host ('Saved: '+$out)
    if ($missingLogs.Count) { Write-Host ('Not present: '+($missingLogs -join ', ')+'. Missing logs remain unavailable.') }
    Write-Host 'Review before sharing. No DLL/save binaries were included and no game files or marker were changed.'
} finally {
    if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
}
