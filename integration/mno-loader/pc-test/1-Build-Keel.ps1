<#
.SYNOPSIS
    MNO Keel PC test, step 1: build R.A.T.S. Keel on this PC from its public
    source with the MNO preparer hook patch, and put the build into its own
    test folder in the game.
.DESCRIPTION
    Downloads Keel's source from GitHub at exactly the commit the patch was
    written for, applies keel-preparer-hook.patch with git am, checks that
    the result is exactly the reviewed source tree, builds the loader, the
    stub, the patcher and the crash window with the .NET 8 SDK against this
    game's own files, and copies the loader into
    Sea Power_Data\StreamingAssets\SeaPowerKeel-MNO-Test. That folder stays
    switched off in the mod list until 2-Install-MNO-on-Keel.cmd.

    The loader is built as version 0.8.900 (marked "local-mno-test"), above
    the Workshop's 0.8.0, so Keel's stub starts it instead of the Workshop
    copy once its folder is switched on. The build is for this PC only: do
    not share it (Keel's licence allows building and running your own build
    on your own computer, and nothing else).

    Keel's source and build stay in %LOCALAPPDATA%\MNO-Keel-Test\keel-src,
    outside the game. Nothing in the Steam Workshop folders is changed.
#>
[CmdletBinding()]
param(
    [string]$GameRoot = '',
    [string]$WorkshopContentRoot = '',
    [string]$WorkRoot = '',
    [switch]$SelfTest,
    [string]$TestKeelRepo = '',
    [switch]$TestNoGlobalJson
)
. (Join-Path $PSScriptRoot 'MNO-Keel-Common.ps1')

Say 'MNO Keel PC test (1 of 4): build Keel with the MNO preparer hook' 'Cyan'
$paths = Get-KeelTestPaths $GameRoot $WorkshopContentRoot '' $WorkRoot
$manifest = Read-PackManifest $PSScriptRoot
Assert-PackFiles $PSScriptRoot $manifest
Assert-GameClosed
Assert-GameBuild $paths
Say ("Game: Sea Power 0.9.3 Build 261123 (ea653e49) in " + $paths.Game)

$k = $manifest.keel
$patch = J $PSScriptRoot ($k.patch.Replace('/', [IO.Path]::DirectorySeparatorChar))
if ((Hash $patch) -ne $k.patch_sha256) { throw 'keel-preparer-hook.patch is missing or changed. Extract the whole test pack again.' }

# The game and BepInEx files Keel's projects compile against (Keel's
# src\Directory.Build.props: GameDir, ManagedDir, BepInExCore).
$needed = @(
    (J $paths.Core 'BepInEx.dll'), (J $paths.Core '0Harmony.dll'), (J $paths.Core 'Mono.Cecil.dll'),
    (J $paths.Managed 'UnityEngine.dll'), (J $paths.Managed 'UnityEngine.CoreModule.dll'),
    (J $paths.Managed 'UnityEngine.IMGUIModule.dll'), (J $paths.Managed 'UnityEngine.TextRenderingModule.dll'),
    (J $paths.Managed 'Noesis.NoesisGUI.dll'))
foreach ($f in $needed) {
    if (!(Test-Path -LiteralPath $f -PathType Leaf)) { throw "Missing $f. BepInEx must be installed (R16 SETUP does this). Nothing was changed." }
}
if (!(Test-Path -LiteralPath $paths.KeelWorkshop -PathType Container)) {
    throw "R.A.T.S. Keel (Workshop $KeelWorkshopId) is not downloaded. Subscribe to it in Steam, let Steam finish, and run this step again."
}

# Tools: Git and the .NET 8 SDK that Keel's global.json asks for.
if (!(Get-Command git -ErrorAction SilentlyContinue)) {
    throw 'Git is not installed. Run:  winget install --id Git.Git -e --source winget  then close PowerShell, open a new one and run this step again.'
}
if (!(Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw 'The .NET 8 SDK is not installed. Run:  winget install --id Microsoft.DotNet.SDK.8 -e --source winget  then close PowerShell, open a new one and run this step again.'
}
$sdkLines = Get-NativeLines 'dotnet' @('--list-sdks') 'dotnet --list-sdks'
$want = [version]$k.sdk
$sdkOk = $false
foreach ($line in $sdkLines) {
    $m = [regex]::Match($line, '^(\d+)\.(\d+)\.(\d+)')
    if (!$m.Success) { continue }
    $maj = [int]$m.Groups[1].Value; $min = [int]$m.Groups[2].Value; $pat = [int]$m.Groups[3].Value
    # global.json rollForward latestPatch: same feature band (the hundreds), same or later patch.
    if ($maj -eq $want.Major -and $min -eq $want.Minor -and [math]::Floor($pat / 100) -eq [math]::Floor($want.Build / 100) -and $pat -ge $want.Build) { $sdkOk = $true }
}
if (!$sdkOk -and !($SelfTest -and $TestNoGlobalJson)) {
    throw ("Keel needs the .NET SDK $($k.sdk) or a later 8.0.$([math]::Floor($want.Build / 100))xx patch; this PC has: " + (($sdkLines | Where-Object { $_ }) -join '; ') +
        '. Run:  winget install --id Microsoft.DotNet.SDK.8 -e --source winget  then close PowerShell, open a new one and run this step again.')
}
$gitVersion = @(Get-NativeLines 'git' @('--version') 'git --version')[0]
Say "Tools: $gitVersion; .NET SDKs: $(($sdkLines | Where-Object { $_ }) -join '; ')"

# Keel's own folder in the game, from an earlier run of this step only.
$target = $paths.KeelTarget
$previous = $null
if (Test-Path -LiteralPath $paths.BuildReceipt -PathType Leaf) { $previous = Read-Json $paths.BuildReceipt }
if (Test-Path -LiteralPath $target) {
    $known = @{}
    if ($previous -and (Prop $previous 'deployed')) { foreach ($d in $previous.deployed) { $known[$d.path] = $d.sha256 } }
    foreach ($rel in (Get-Files $target)) {
        if (!$known.ContainsKey($rel) -or (Hash (J $target $rel)) -ne $known[$rel]) {
            throw "$target holds a file this step did not put there ($rel). Move that folder somewhere else and run this step again. Nothing was changed."
        }
    }
}

# 1. The source at exactly the commit the patch was written for.
New-Item -ItemType Directory -Path $paths.Work -Force | Out-Null
$src = J $paths.Work 'keel-src'
if (Test-Path -LiteralPath $src) {
    Say 'Removing the Keel source folder of an earlier run...'
    Remove-Item -LiteralPath $src -Recurse -Force
}
$url = $k.repository
if ($SelfTest -and $TestKeelRepo) { $url = $TestKeelRepo }
Say "Downloading Keel's source from $($k.repository) ..."
Invoke-Native 'git' @('clone', '--no-checkout', $url, $src) 'Downloading Keel''s source (git clone)'
Invoke-Native 'git' @('-C', $src, '-c', 'advice.detachedHead=false', 'checkout', '--quiet', '--detach', $k.base_commit) "Checking out Keel commit $($k.base_commit)"
$head = @(Get-NativeLines 'git' @('-C', $src, 'rev-parse', 'HEAD') 'git rev-parse')[0]
$tree = @(Get-NativeLines 'git' @('-C', $src, 'rev-parse', 'HEAD^{tree}') 'git rev-parse')[0]
if ($head -ne $k.base_commit -or $tree -ne $k.base_tree) {
    throw "The downloaded source is not Keel commit $($k.base_commit) (got $head, tree $tree). Nothing in the game was changed."
}
Say "Keel source at commit $head (tree $tree)" 'Green'

# 2. The MNO preparer hook patch: three commits, applied with git am.
Say 'Applying keel-preparer-hook.patch ...'
try {
    Invoke-Native 'git' @('-C', $src, '-c', 'user.name=MNO Keel test', '-c', 'user.email=mno-keel-test@localhost', '-c', 'commit.gpgsign=false',
        'am', '--quiet', $patch) 'Applying the patch (git am)'
} catch {
    $failure = $_
    $old = $ErrorActionPreference; $ErrorActionPreference = 'Continue'
    try { & git -C $src am --abort 2>$null | Out-Null } catch { } finally { $ErrorActionPreference = $old }
    throw $failure
}
$patched = @(Get-NativeLines 'git' @('-C', $src, 'rev-parse', 'HEAD^{tree}') 'git rev-parse')[0]
$commits = [int](@(Get-NativeLines 'git' @('-C', $src, 'rev-list', '--count', ($k.base_commit + '..HEAD')) 'git rev-list')[0])
$dirty = @(Get-NativeLines 'git' @('-C', $src, 'status', '--porcelain') 'git status' | Where-Object { $_ })
if ($patched -ne $k.patched_tree -or $commits -ne [int]$k.patch_commits -or $dirty.Count -ne 0) {
    throw "The patched source is not the reviewed one: tree $patched (expected $($k.patched_tree)), $commits commits (expected $($k.patch_commits)), $($dirty.Count) changed files. Nothing in the game was changed."
}
$patchedHead = @(Get-NativeLines 'git' @('-C', $src, 'rev-parse', 'HEAD') 'git rev-parse')[0]
Say "Patched source tree $patched matches the reviewed tree." 'Green'
if ($SelfTest -and $TestNoGlobalJson) { Remove-Item -LiteralPath (J $src 'global.json') -Force }

# 3. Build. dotnet reads global.json from the current folder, so it runs
#    from the source folder. Paths are given explicitly, the same values
#    Directory.Build.props would derive from GameDir.
$v = [string]$k.test_version
$iv = [string]$k.informational_version
$props = @('-c', 'Release', '-nologo', "-p:GameDir=$($paths.Game)", "-p:ManagedDir=$($paths.Managed)", "-p:BepInExCore=$($paths.Core)")
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'
$watcherBuilt = $true
Push-Location -LiteralPath $src
try {
    Say "Building the Keel loader as version $v ($iv) ..."
    Invoke-Native 'dotnet' (@('build', (J $src 'src' 'SeaPowerKeel' 'SeaPowerKeel.csproj')) + $props +
        @("-p:Version=$v", "-p:AssemblyVersion=$v.0", "-p:FileVersion=$v.0", "-p:InformationalVersion=$iv")) 'Building the Keel loader'
    Say 'Building the Keel stub ...'
    Invoke-Native 'dotnet' (@('build', (J $src 'src' 'SeaPowerKeel.Stub' 'SeaPowerKeel.Stub.csproj')) + $props) 'Building the Keel stub'
    Say 'Building the Keel patcher ...'
    Invoke-Native 'dotnet' (@('build', (J $src 'src' 'SeaPowerKeel.Patcher' 'SeaPowerKeel.Patcher.csproj')) + $props) 'Building the Keel patcher'
    Say 'Building the Keel crash window (KeelWatcher.exe) ...'
    try { Invoke-Native 'dotnet' (@('build', (J $src 'src' 'SeaPowerKeel.Watcher' 'SeaPowerKeel.Watcher.csproj')) + $props) 'Building KeelWatcher' }
    catch { $watcherBuilt = $false; Say "KeelWatcher did not build ($($_.Exception.Message)). The Workshop copy is used instead; only the crash window's preparer line is missing." 'Yellow' }
} finally { Pop-Location }

$out = J $src 'src' 'SeaPowerKeel' 'bin' 'Release' 'netstandard2.1' 'SeaPowerKeel.dll'
$stubOut = J $src 'src' 'SeaPowerKeel.Stub' 'bin' 'Release' 'netstandard2.1' 'SeaPowerKeel.Stub.dll'
$patcherOut = J $src 'src' 'SeaPowerKeel.Patcher' 'bin' 'Release' 'netstandard2.1' 'SeaPowerKeel.Patcher.dll'
$watcherOut = J $src 'src' 'SeaPowerKeel.Watcher' 'bin' 'Release' 'net48' 'KeelWatcher.exe'
foreach ($f in @($out, $stubOut, $patcherOut)) { if (!(Test-Path -LiteralPath $f -PathType Leaf)) { throw "The build did not produce $f." } }
$built = [Reflection.AssemblyName]::GetAssemblyName($out).Version.ToString()
if ($built -ne "$v.0") { throw "The loader was built as $built, not $v.0." }

# 4. The test folder in the game, laid out as Keel's own Workshop folder:
#    the loader, its takeover patcher (the Workshop copy, which KeelSetup
#    installs, so Keel leaves BepInEx\patchers as KeelSetup made it), the
#    crash window, Keel's bundled Anchor Chain 1.1.0 and its notices.
$wsLoader = J $paths.KeelWorkshop 'SeaPowerKeel.dll'
$wsPatcher = J $paths.KeelWorkshop 'SeaPowerKeel.Patcher.dll'
$wsStub = J $paths.KeelWorkshop 'copy-to-BepInEx-plugins' 'SeaPowerKeel.Stub.dll'
$wsWatcher = J $paths.KeelWorkshop 'KeelWatcher.exe'
$patcherFrom = $wsPatcher
if (!(Test-Path -LiteralPath $wsPatcher -PathType Leaf)) { $patcherFrom = $patcherOut }
$watcherFrom = $watcherOut
if (!$watcherBuilt -or !(Test-Path -LiteralPath $watcherOut -PathType Leaf)) { $watcherFrom = $wsWatcher }
$files = [ordered]@{
    'SeaPowerKeel.dll' = $out
    'SeaPowerKeel.Patcher.dll' = $patcherFrom
    'KeelWatcher.exe' = $watcherFrom
    'LICENSE.txt' = (J $src 'LICENSE')
    'CHANGELOG.md' = (J $src 'CHANGELOG.md')
    (J 'lib' 'AnchorChain.keel.bin') = (J $src 'lib' 'AnchorChain.keel.bin')
    (J 'lib' 'THIRD-PARTY.txt') = (J $src 'lib' 'THIRD-PARTY.txt')
}
# Keel's method-history snapshots (lib\method-history-v1): Keel's Deploy
# target and its release package carry them, from a Git submodule this
# clone does not fetch. The copy in Keel's Workshop folder is used, so the
# test build warns about changed game methods as the Workshop Keel does.
$wsHistory = J $paths.KeelWorkshop 'lib' 'method-history-v1'
$historyFiles = @(Get-Files $wsHistory)
foreach ($rel in $historyFiles) { $files[(J 'lib' 'method-history-v1' $rel)] = (J $wsHistory $rel) }
if ($historyFiles.Count -eq 0) {
    Say "Keel's Workshop folder has no lib\method-history-v1, so the test build has no method history: Keel's report will not name game methods that changed under older Harmony mods. Write that down in the notes." 'Yellow'
} else {
    Say "Method history: $($historyFiles.Count) snapshot file(s) from Keel's Workshop folder."
}
if ($previous -and (Prop $previous 'deployed') -and (Test-Path -LiteralPath $target)) {
    foreach ($d in $previous.deployed) {
        $full = J $target $d.path
        if ((Hash $full) -eq $d.sha256) { Remove-Item -LiteralPath $full -Force }
    }
}
$deployed = @()
foreach ($name in $files.Keys) {
    $from = $files[$name]
    if (!(Test-Path -LiteralPath $from -PathType Leaf)) { Say "Not found, left out: $from" 'Yellow'; continue }
    $sha = Copy-Verified $from (J $target $name)
    $deployed += [ordered]@{ path = $name; sha256 = $sha; from = $from }
}
# Keel's mod _info.ini, with a name that shows in the Mods menu that this is the local test build.
$info = [IO.File]::ReadAllText((J $src 'src' 'SeaPowerKeel' 'mod' '_info.ini'))
$info = ([regex]'(?m)^Name=Keel[ \t]*(?=\r?$)').Replace($info, "Name=Keel $v local test build (MNO preparer hook)", 1)
Write-TextFile (J $target '_info.ini') $info
$deployed += [ordered]@{ path = '_info.ini'; sha256 = (Hash (J $target '_info.ini')); from = 'mod\_info.ini, Name line changed' }

$receipt = [ordered]@{
    format = 1
    created_local = (Get-Date).ToString('s')
    game_root = $paths.Game
    source = [ordered]@{ repository = $k.repository; base_commit = $k.base_commit; base_tree = $k.base_tree; patched_head = $patchedHead; patched_tree = $patched; patch_sha256 = $k.patch_sha256 }
    tools = [ordered]@{ git = $gitVersion; dotnet_sdks = @($sdkLines | Where-Object { $_ }) }
    version = "$v.0"
    informational_version = $iv
    built = [ordered]@{
        'SeaPowerKeel.dll' = (Hash $out)
        'SeaPowerKeel.Stub.dll' = (Hash $stubOut)
        'SeaPowerKeel.Patcher.dll' = (Hash $patcherOut)
        'KeelWatcher.exe' = (Hash $watcherOut)
    }
    workshop = [ordered]@{
        'SeaPowerKeel.dll' = (Hash $wsLoader)
        'SeaPowerKeel.Stub.dll' = (Hash $wsStub)
        'SeaPowerKeel.Patcher.dll' = (Hash $wsPatcher)
        'KeelWatcher.exe' = (Hash $wsWatcher)
    }
    deployed_folder = $target
    method_history_files = $historyFiles.Count
    deployed = $deployed
}
Save-Json $paths.BuildReceipt $receipt

Say ''
Say 'SHA-256 of the build (first 12 characters):'
foreach ($n in @('SeaPowerKeel.dll', 'SeaPowerKeel.Stub.dll', 'SeaPowerKeel.Patcher.dll', 'KeelWatcher.exe')) {
    $b = $receipt.built[$n]; $w = $receipt.workshop[$n]
    $same = 'differs from the Workshop copy'
    if ($b -and $b -eq $w) { $same = 'same bytes as the Workshop copy' }
    if (!$b) { $same = 'not built' }
    Say ('  {0,-26} built {1}  Workshop {2}  ({3})' -f $n, $(if ($b) { $b.Substring(0, 12) } else { '(none)      ' }), $(if ($w) { $w.Substring(0, 12) } else { '(none)' }), $same)
}
Say ''
Say "Full hashes and the file list: $($paths.BuildReceipt)"
Say "KEEL TEST BUILD READY: SeaPowerKeel $v (patched tree $(Short $patched)) in Sea Power_Data\StreamingAssets\$KeelFolderName." 'Green'
Say 'It stays switched off until 2-Install-MNO-on-Keel.cmd. Next: README-FIRST-KEEL.txt step 4.'
