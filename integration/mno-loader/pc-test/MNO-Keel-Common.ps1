# MNO Keel PC test: helpers shared by the four step scripts, which
# dot-source this file. It defines functions and fixed values only and
# changes nothing by itself. Windows PowerShell 5.1 and PowerShell 7.
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# The game build, Anchor Chain and BepInEx files R16 was reviewed with.
$TargetGameSha256 = 'ea653e49632dbaaad16d33b9c51d79b3eec420e7c41954dbcd09d19157beb65a'
$PreloaderSha256 = '1ee1570f1e7f457ffa63c24ee4085b2cdea8069ea8cebf146de5ef027eaa3984'
$AnchorChainSha256 = 'c92dd936146933dc9bd31f86a2eb263b3686ac9dc9d3d5e4cb597dcf6b3940e4'
$HarmonySha256 = '1a21cc03424fc82c3dd1346905d16494536b9595ae4162228d99fb7c285c1031'
$EnableToken = 'enable-093-261123-ea653e49'
$KeelWorkshopId = '3835527459'
$AnchorChainWorkshopId = '3380210757'
$PackWorkshopId = '3812461539'
# The three StreamingAssets folders this test adds. None may end in "user",
# "original" or "EntityScenes" (the game and Keel skip those names).
$LoaderFolderName = 'MNO-Loader'
$SestFolderName = 'MNO-SEST-Keel'
$KeelFolderName = 'SeaPowerKeel-MNO-Test'
$KeelCfgName = 'dev.sewerlabs.seapowerkeel.cfg'

function J { $p = [string]$args[0]; for ($i = 1; $i -lt $args.Count; $i++) { $p = [IO.Path]::Combine($p, [string]$args[$i]) }; return $p }

function Hash([string]$Path) {
    if (!(Test-Path -LiteralPath $Path -PathType Leaf)) { return '' }
    return (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant()
}

function Short([string]$Sha) { if ($Sha.Length -gt 8) { return $Sha.Substring(0, 8) }; if ($Sha) { return $Sha }; return '(none)' }

function Say([string]$Text, [string]$Color = '') {
    if ($Color) { Write-Host $Text -ForegroundColor $Color } else { Write-Host $Text }
}

function Prop($Object, [string]$Name) {
    if ($null -eq $Object) { return $null }
    $p = $Object.PSObject.Properties[$Name]
    if ($p) { return $p.Value }
    return $null
}

function Stamp { return (Get-Date).ToString('yyyyMMdd-HHmmss') }

function Write-TextFile([string]$Path, [string]$Text) {
    New-Item -ItemType Directory -Path (Split-Path -Parent $Path) -Force | Out-Null
    $tmp = $Path + '.mno-' + [guid]::NewGuid().ToString('N')
    try {
        [IO.File]::WriteAllText($tmp, $Text, (New-Object Text.UTF8Encoding($false)))
        Move-Item -LiteralPath $tmp -Destination $Path -Force
    } finally { if (Test-Path -LiteralPath $tmp) { Remove-Item -LiteralPath $tmp -Force } }
}

function Save-Json([string]$Path, $Object) { Write-TextFile $Path (($Object | ConvertTo-Json -Depth 12) + "`r`n") }

# UTF-8 on purpose: Windows PowerShell 5.1 reads a file without a BOM as ANSI,
# and Save-Json writes UTF-8 without one.
function Read-Json([string]$Path) { return ([IO.File]::ReadAllText($Path, [Text.Encoding]::UTF8) | ConvertFrom-Json) }

function Copy-Verified([string]$From, [string]$To) {
    $expected = Hash $From
    if (!$expected) { throw "File to copy is missing: $From" }
    New-Item -ItemType Directory -Path (Split-Path -Parent $To) -Force | Out-Null
    $tmp = $To + '.mno-' + [guid]::NewGuid().ToString('N')
    try {
        Copy-Item -LiteralPath $From -Destination $tmp -Force
        if ((Hash $tmp) -ne $expected) { throw "Copy check failed: $From" }
        Move-Item -LiteralPath $tmp -Destination $To -Force
    } finally { if (Test-Path -LiteralPath $tmp) { Remove-Item -LiteralPath $tmp -Force } }
    return $expected
}

# Every file under a folder, as paths relative to it, sorted.
function Get-Files([string]$Root) {
    if (!(Test-Path -LiteralPath $Root -PathType Container)) { return @() }
    $base = (Get-Item -LiteralPath $Root).FullName.TrimEnd([char[]]'\/')
    $list = @(Get-ChildItem -LiteralPath $Root -Recurse -Force -File | ForEach-Object { $_.FullName.Substring($base.Length + 1) } | Sort-Object)
    return $list
}

# A copy of a whole folder, every file checked by hash. Returns the listing.
function Copy-FolderVerified([string]$From, [string]$To) {
    $rows = @()
    New-Item -ItemType Directory -Path $To -Force | Out-Null
    foreach ($rel in (Get-Files $From)) {
        $sha = Copy-Verified (J $From $rel) (J $To $rel)
        $rows += [ordered]@{ path = $rel; sha256 = $sha; bytes = (Get-Item -LiteralPath (J $From $rel)).Length }
    }
    return ,$rows
}

function Get-Listing([string]$Root) {
    $rows = @()
    foreach ($rel in (Get-Files $Root)) {
        $full = J $Root $rel
        $rows += [ordered]@{ path = $rel; sha256 = (Hash $full); bytes = (Get-Item -LiteralPath $full).Length }
    }
    return ,$rows
}

function Remove-EmptyFolders([string]$Root) {
    if (!(Test-Path -LiteralPath $Root -PathType Container)) { return }
    $dirs = @(Get-ChildItem -LiteralPath $Root -Recurse -Force -Directory | Sort-Object { $_.FullName.Length } -Descending)
    foreach ($d in $dirs) { if (@(Get-ChildItem -LiteralPath $d.FullName -Force).Count -eq 0) { Remove-Item -LiteralPath $d.FullName -Force } }
    if (@(Get-ChildItem -LiteralPath $Root -Force).Count -eq 0) { Remove-Item -LiteralPath $Root -Force }
}

function Test-GameRunning { return (@(Get-Process -Name 'Sea Power', 'SeaPower' -ErrorAction SilentlyContinue).Count -gt 0) }

# Keel's crash window runs from the Keel folder and keeps KeelWatcher.exe in use.
function Test-WatcherRunning { return (@(Get-Process -Name 'KeelWatcher' -ErrorAction SilentlyContinue).Count -gt 0) }

function Assert-GameClosed {
    if (Test-GameRunning) { throw 'Sea Power is running. Quit the game and run this step again. Nothing was changed.' }
    if (Test-WatcherRunning) { throw 'Keel''s crash window (KeelWatcher) is still open. Close it (or end KeelWatcher in Task Manager) and run this step again. Nothing was changed.' }
}

# A native program; its output goes to the screen. Stops on a non-zero exit.
function Invoke-Native([string]$Exe, [string[]]$Arguments, [string]$What) {
    $old = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try { & $Exe @Arguments | Out-Host; $code = $LASTEXITCODE } finally { $ErrorActionPreference = $old }
    if ($code -ne 0) { throw "$What failed (exit code $code). Keep the lines above." }
}

# A native program's standard output, as trimmed lines. Stops on a non-zero exit.
function Get-NativeLines([string]$Exe, [string[]]$Arguments, [string]$What) {
    $old = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try { $out = @(& $Exe @Arguments); $code = $LASTEXITCODE } finally { $ErrorActionPreference = $old }
    if ($code -ne 0) { throw "$What failed (exit code $code). Keep the lines above." }
    return @($out | ForEach-Object { ([string]$_).Trim() })
}

function Get-KeelTestPaths([string]$GameRoot, [string]$WorkshopContentRoot, [string]$PlayerDataRoot, [string]$WorkRoot) {
    if (!$GameRoot) {
        $programs = [Environment]::GetEnvironmentVariable('ProgramFiles(x86)')
        if (!$programs) { throw 'Sea Power was not found. Run again with -GameRoot "your Sea Power folder".' }
        $GameRoot = J $programs 'Steam' 'steamapps' 'common' 'Sea Power'
    }
    if (!(Test-Path -LiteralPath (J $GameRoot 'Sea Power.exe') -PathType Leaf)) {
        throw "Sea Power.exe is not in $GameRoot. Run again with -GameRoot ""your Sea Power folder"". Nothing was changed."
    }
    $GameRoot = (Resolve-Path -LiteralPath $GameRoot).ProviderPath.TrimEnd([char[]]'\/')
    if (!$WorkshopContentRoot) { $WorkshopContentRoot = J (Split-Path -Parent (Split-Path -Parent $GameRoot)) 'workshop' 'content' '1286220' }
    if (!(Test-Path -LiteralPath $WorkshopContentRoot -PathType Container)) { throw "The Steam Workshop folder for Sea Power was not found: $WorkshopContentRoot" }
    $WorkshopContentRoot = (Resolve-Path -LiteralPath $WorkshopContentRoot).ProviderPath.TrimEnd([char[]]'\/')
    if (!$PlayerDataRoot) { $PlayerDataRoot = J ([Environment]::GetFolderPath('UserProfile')) 'AppData' 'LocalLow' 'Triassic Games' 'Sea Power' }
    if (!$WorkRoot) { $WorkRoot = J ([Environment]::GetFolderPath('LocalApplicationData')) 'MNO-Keel-Test' }
    $WorkRoot = [IO.Path]::GetFullPath($WorkRoot).TrimEnd([char[]]'\/')
    foreach ($root in @($GameRoot, $WorkshopContentRoot)) {
        if ($WorkRoot.Equals($root, [StringComparison]::OrdinalIgnoreCase) -or
            $WorkRoot.StartsWith($root + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) {
            throw 'The test working folder must be outside the Sea Power and Workshop folders.'
        }
    }
    $bepinex = J $GameRoot 'BepInEx'
    $streaming = J $GameRoot 'Sea Power_Data' 'StreamingAssets'
    $payload = J $bepinex 'config' 'SEST-BetaAnchorChain'
    $keelWorkshop = J $WorkshopContentRoot $KeelWorkshopId
    return [pscustomobject]@{
        Game = $GameRoot
        Workshop = $WorkshopContentRoot
        PlayerData = $PlayerDataRoot
        Work = $WorkRoot
        Managed = (J $GameRoot 'Sea Power_Data' 'Managed')
        ScriptsDll = (J $GameRoot 'Sea Power_Data' 'Managed' 'Seapower-Scripts.dll')
        StreamingAssets = $streaming
        BepInEx = $bepinex
        Core = (J $bepinex 'core')
        Plugins = (J $bepinex 'plugins')
        Patchers = (J $bepinex 'patchers')
        Config = (J $bepinex 'config')
        Cache = (J $bepinex 'cache' 'Keel-prepared')
        ForkPayload = $payload
        EnableFlag = (J $payload 'enable.flag')
        EnableFlagOff = (J $payload 'enable.flag.disabled')
        Bootstrap = (J $bepinex 'plugins' 'SEST.BetaSafeBootstrap.dll')
        Preloader = (J $bepinex 'plugins' 'AnchorChain.Preloader.dll')
        PreloaderAside = (J $bepinex 'plugins' 'AnchorChain.Preloader.dll.keel-off')
        Stub = (J $bepinex 'plugins' 'SeaPowerKeel.Stub.dll')
        Patcher = (J $bepinex 'patchers' 'SeaPowerKeel.Patcher.dll')
        KeelCfg = (J $bepinex 'config' $KeelCfgName)
        KeelSetupRecord = (J $GameRoot 'keel-setup.txt')
        UserSettings = (J $PlayerDataRoot 'usersettings.ini')
        KeelWorkshop = $keelWorkshop
        KeelSetupExe = (J $keelWorkshop 'KeelSetup.exe')
        AnchorChainDll = (J $WorkshopContentRoot $AnchorChainWorkshopId 'AnchorChain.dll')
        Pack = (J $WorkshopContentRoot $PackWorkshopId)
        LoaderTarget = (J $streaming $LoaderFolderName)
        SestTarget = (J $streaming $SestFolderName)
        KeelTarget = (J $streaming $KeelFolderName)
        BuildReceipt = (J $WorkRoot 'keel-build-receipt.json')
        InstallReceipt = (J $WorkRoot 'install-receipt.json')
    }
}

function Assert-GameBuild($Paths) {
    $found = Hash $Paths.ScriptsDll
    if ($found -ne $TargetGameSha256) {
        throw ("This test is for Sea Power 0.9.3 Build 261123 (Seapower-Scripts.dll ea653e49). This game has " + (Short $found) +
            ". In Steam, check Sea Power > Properties > Betas. Nothing was changed.")
    }
}

function Read-PackManifest([string]$PackRoot) {
    $path = J $PackRoot 'pack-manifest.json'
    if (!(Test-Path -LiteralPath $path -PathType Leaf)) { throw "pack-manifest.json is missing from $PackRoot. Extract the whole test pack again." }
    return (Read-Json $path)
}

# Every pack file the manifest names, checked by hash.
function Assert-PackFiles([string]$PackRoot, $Manifest) {
    foreach ($p in $Manifest.files.PSObject.Properties) {
        $rel = $p.Name.Replace('/', [IO.Path]::DirectorySeparatorChar)
        if ((Hash (J $PackRoot $rel)) -ne $p.Value) { throw "The test pack file $($p.Name) is missing or changed. Extract the whole test pack again." }
    }
}

# usersettings.ini [LoadOrder]: the rows named in Add go to the top, switched
# on; rows named in Add or Remove are taken out of their old place. Every
# other row keeps its order, state and Steam id. Nothing else in the file
# changes.
function Edit-LoadOrder([string]$Text, [string[]]$Add, [string[]]$Remove) {
    if ($null -eq $Add) { $Add = @() }
    if ($null -eq $Remove) { $Remove = @() }
    $nl = "`n"; if ($Text.Contains("`r`n")) { $nl = "`r`n" }
    $section = [regex]::Match($Text, '(?ims)^\[LoadOrder\][^\r\n]*\r?\n(.*?)(?=^\[|\z)')
    if (!$section.Success) { throw 'usersettings.ini has no [LoadOrder] section. Start Sea Power to the main menu once, quit, and run this step again. Nothing was changed.' }
    $body = $section.Groups[1].Value
    $count = [regex]::Match($body, '(?im)^\s*NumberOfModFiles\s*=\s*(\d+)')
    if (!$count.Success) { throw 'NumberOfModFiles is missing from usersettings.ini. Nothing was changed.' }
    $entries = @([regex]::Matches($body, '(?im)^\s*Mod(\d+)Directory\s*=\s*([^,\r\n]+?)\s*,\s*(True|False)\s*(?:,\s*(\d+)\s*)?$') |
        Sort-Object { [int]$_.Groups[1].Value })
    $rowLines = @([regex]::Matches($body, '(?im)^\s*Mod\d+Directory\s*='))
    if ($entries.Count -ne [int]$count.Groups[1].Value -or $rowLines.Count -ne $entries.Count) {
        throw 'The mod list in usersettings.ini does not add up (NumberOfModFiles and the rows differ). Nothing was changed.'
    }
    $others = @()
    foreach ($line in ($body -split '\r?\n')) {
        $t = $line.Trim()
        if ($t.Length -eq 0 -or $t -match '^(?i)NumberOfModFiles\s*=' -or $t -match '^(?i)Mod\d+Directory\s*=') { continue }
        $others += $line
    }
    $three = $false
    foreach ($e in $entries) { if ($e.Groups[4].Success) { $three = $true } }
    $drop = @($Add) + @($Remove)
    $keep = New-Object 'System.Collections.Generic.List[string]'
    foreach ($name in $Add) { if ($three) { $keep.Add($name + ',True,0') } else { $keep.Add($name + ',True') } }
    foreach ($e in $entries) {
        $token = $e.Groups[2].Value.Trim()
        if (@($drop | Where-Object { $_ -ieq $token }).Count -gt 0) { continue }
        $suffix = ''
        if ($e.Groups[4].Success) { $suffix = ',' + $e.Groups[4].Value }
        $keep.Add($token + ',' + $e.Groups[3].Value + $suffix)
    }
    $lines = @('[LoadOrder]', ('NumberOfModFiles=' + $keep.Count))
    $i = 0
    foreach ($k in $keep) { $i++; $lines += "Mod${i}Directory=$k" }
    $lines += $others
    $replacement = ($lines -join $nl) + $nl
    return $Text.Substring(0, $section.Index) + $replacement + $Text.Substring($section.Index + $section.Length)
}

# The rows of [LoadOrder] as "name,state[,id]" strings, top first.
function Get-LoadOrderRows([string]$Text) {
    $section = [regex]::Match($Text, '(?ims)^\[LoadOrder\][^\r\n]*\r?\n(.*?)(?=^\[|\z)')
    if (!$section.Success) { return @() }
    $entries = @([regex]::Matches($section.Groups[1].Value, '(?im)^\s*Mod(\d+)Directory\s*=\s*([^\r\n]+?)\s*$') | Sort-Object { [int]$_.Groups[1].Value })
    return @($entries | ForEach-Object { $_.Groups[2].Value })
}

# usersettings.ini [LoadOrder]: switch the named rows to the given state
# ('True' or 'False'). Only the state field of those rows changes; order,
# Steam ids and every other byte stay as they are.
function Set-LoadOrderStates([string]$Text, [hashtable]$States) {
    $section = [regex]::Match($Text, '(?ims)^\[LoadOrder\][^\r\n]*\r?\n(.*?)(?=^\[|\z)')
    if (!$section.Success -or $States.Count -eq 0) { return $Text }
    $body = $section.Groups[1].Value
    $rx = [regex]'(?im)^(\s*Mod\d+Directory\s*=\s*)([^,\r\n]+?)(\s*,\s*)(True|False)'
    $sb = New-Object Text.StringBuilder
    $at = 0
    foreach ($m in $rx.Matches($body)) {
        $name = $m.Groups[2].Value.Trim()
        $state = $null
        foreach ($k in $States.Keys) { if ($k -ieq $name) { $state = [string]$States[$k] } }
        if ($null -eq $state) { continue }
        $null = $sb.Append($body.Substring($at, $m.Groups[4].Index - $at)).Append($state)
        $at = $m.Groups[4].Index + $m.Groups[4].Length
    }
    $null = $sb.Append($body.Substring($at))
    $newBody = $sb.ToString()
    return $Text.Substring(0, $section.Groups[1].Index) + $newBody + $Text.Substring($section.Groups[1].Index + $section.Groups[1].Length)
}

# "name,state[,id]" rows as an ordered map name -> 'True'/'False'.
function ConvertTo-RowStates($Rows) {
    $map = [ordered]@{}
    foreach ($row in @($Rows)) {
        if (!$row) { continue }
        $parts = ([string]$row).Split(',')
        if ($parts.Count -lt 2) { continue }
        $name = $parts[0].Trim()
        if (!$map.Contains($name)) { $map[$name] = $parts[1].Trim() }
    }
    return $map
}

# Keel's settings file: [Loading] TrustedPreparers is a comma separated list
# of PreparerId=SHA-256 pairs (Keel splits at commas, then at the first "=").
# This sets or removes the pair for one preparer id and keeps every other
# pair and line as it was.
function Edit-TrustedPreparers([string]$Text, [string]$Id, [string]$Sha256, [switch]$Remove) {
    if ($null -eq $Text) { $Text = '' }
    $nl = "`r`n"
    if ($Text.Length -gt 0 -and !$Text.Contains("`r`n") -and $Text.Contains("`n")) { $nl = "`n" }
    $lines = New-Object 'System.Collections.Generic.List[string]'
    if ($Text.Length -gt 0) { foreach ($l in ($Text -split '\r?\n')) { $lines.Add($l) } }
    if ($lines.Count -gt 0 -and $lines[$lines.Count - 1].Length -eq 0) { $lines.RemoveAt($lines.Count - 1) }
    $pair = $Id + '=' + $Sha256
    $header = -1
    for ($i = 0; $i -lt $lines.Count; $i++) { if ($lines[$i].Trim() -ieq '[Loading]') { $header = $i; break } }
    if ($header -lt 0) {
        if ($Remove) { return $Text }
        if ($lines.Count -gt 0 -and $lines[$lines.Count - 1].Trim().Length -gt 0) { $lines.Add('') }
        $lines.Add('[Loading]'); $lines.Add(''); $lines.Add('TrustedPreparers = ' + $pair)
        return ($lines -join $nl) + $nl
    }
    $end = $lines.Count
    for ($i = $header + 1; $i -lt $lines.Count; $i++) { if ($lines[$i].TrimStart().StartsWith('[')) { $end = $i; break } }
    $at = -1
    for ($i = $header + 1; $i -lt $end; $i++) { if ($lines[$i] -match '^\s*TrustedPreparers\s*=') { $at = $i; break } }
    if ($at -lt 0) {
        if ($Remove) { return $Text }
        $lines.Insert($header + 1, '')
        $lines.Insert($header + 2, 'TrustedPreparers = ' + $pair)
        return ($lines -join $nl) + $nl
    }
    $value = $lines[$at].Substring($lines[$at].IndexOf('=') + 1)
    $pairs = New-Object 'System.Collections.Generic.List[string]'
    foreach ($p in $value.Split(',')) {
        $p = $p.Trim()
        if ($p.Length -eq 0) { continue }
        $key = $p
        $eq = $p.IndexOf('=')
        if ($eq -gt 0) { $key = $p.Substring(0, $eq).Trim() }
        if ($key -ieq $Id) { continue }
        $pairs.Add($p)
    }
    if (!$Remove) { $pairs.Add($pair) }
    $lines[$at] = 'TrustedPreparers = ' + ($pairs -join ', ')
    return ($lines -join $nl) + $nl
}

# The TrustedPreparers value of a settings text, or '' when there is none.
function Get-TrustedPreparers([string]$Text) {
    if (!$Text) { return '' }
    $m = [regex]::Match($Text, '(?ims)^\[Loading\][^\r\n]*\r?\n(.*?)(?=^\[|\z)')
    if (!$m.Success) { return '' }
    $line = [regex]::Match($m.Groups[1].Value, '(?im)^\s*TrustedPreparers\s*=([^\r\n]*)')
    if (!$line.Success) { return '' }
    return $line.Groups[1].Value.Trim()
}
