# Offline self-test of the MNO Keel PC test pack on a made-up game folder
# (PowerShell 7 on Linux). It builds a fake Sea Power install, Workshop
# folder and LocalLow folder under -Work from the captured references (the
# real Seapower-Scripts.dll ea653e49, BepInEx core, Anchor Chain 1.3.0, the
# captured Keel Workshop files and SEST pack plugins), then runs the four
# steps as the owner would, plus the refusals, and checks the result after
# each one. Keel's source is cloned from -KeelSource (a local checkout) and
# built with the .NET SDK here, without its global.json (this SDK is not the
# 8.0.4xx band Keel pins). KeelSetup.exe is replaced by Fake-KeelSetup.ps1.
#
#   pwsh -NoProfile -File SelfTest.ps1 -Pack <built pack folder> [-Refs <references>] [-KeelSource <Keel checkout>] [-Work <scratch>]
param(
    [Parameter(Mandatory = $true)][string]$Pack,
    [string]$Refs = '/tmp/claude-0/refs/references',
    [string]$KeelSource = '/tmp/claude-0/keel-src/SeaPowerKeel',
    [string]$Work = '/tmp/claude-0/work/fakegame'
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
function J { $p = [string]$args[0]; for ($i = 1; $i -lt $args.Count; $i++) { $p = [IO.Path]::Combine($p, [string]$args[$i]) }; return $p }
function FileSha([string]$p) { if (Test-Path -LiteralPath $p -PathType Leaf) { return (Get-FileHash -LiteralPath $p -Algorithm SHA256).Hash.ToLowerInvariant() }; return '' }
$script:checks = 0; $script:fails = 0
function Check([bool]$ok, [string]$what) { $script:checks++; if (!$ok) { $script:fails++; Write-Host "FAIL $what" -ForegroundColor Red } else { Write-Host "ok   $what" } }
$fakeSetup = J $PSScriptRoot 'Fake-KeelSetup.ps1'
$logs = J $Work 'logs'

function New-FakeGame([string]$Base, [switch]$OtherBuild, [switch]$WithKeelCfg) {
    if (Test-Path $Base) { Remove-Item $Base -Recurse -Force }
    $game = J $Base 'steam' 'steamapps' 'common' 'Sea Power'
    $ws = J $Base 'steam' 'steamapps' 'workshop' 'content' '1286220'
    $pd = J $Base 'LocalLow' 'Triassic Games' 'Sea Power'
    foreach ($d in @((J $game 'Sea Power_Data' 'Managed'), (J $game 'Sea Power_Data' 'StreamingAssets' 'original'), (J $game 'Sea Power_Data' 'StreamingAssets' 'SomeLocal'),
            (J $game 'BepInEx' 'core'), (J $game 'BepInEx' 'plugins'), (J $game 'BepInEx' 'config' 'SEST-BetaAnchorChain'), $pd, (J $ws '3835527459' 'copy-to-BepInEx-plugins'),
            (J $ws '3380210757'), (J $ws '3812461539' 'plugins'))) { New-Item -ItemType Directory -Path $d -Force | Out-Null }
    Set-Content -LiteralPath (J $game 'Sea Power.exe') -Value 'fake game' -NoNewline
    Set-Content -LiteralPath (J $game 'winhttp.dll') -Value 'fake doorstop' -NoNewline
    foreach ($f in Get-ChildItem (J $Refs 'managed') -File) { New-Item -ItemType SymbolicLink -Path (J $game 'Sea Power_Data' 'Managed' $f.Name) -Target $f.FullName | Out-Null }
    if ($OtherBuild) {
        Remove-Item (J $game 'Sea Power_Data' 'Managed' 'Seapower-Scripts.dll')
        Set-Content -LiteralPath (J $game 'Sea Power_Data' 'Managed' 'Seapower-Scripts.dll') -Value 'another build' -NoNewline
    }
    foreach ($f in Get-ChildItem (J $Refs 'bepinex' 'core') -File) { New-Item -ItemType SymbolicLink -Path (J $game 'BepInEx' 'core' $f.Name) -Target $f.FullName | Out-Null }
    Copy-Item (J $Refs 'bepinex' 'plugins' 'AnchorChain.Preloader.dll') (J $game 'BepInEx' 'plugins')
    Set-Content -LiteralPath (J $game 'BepInEx' 'plugins' 'SEST.BetaSafeBootstrap.dll') -Value 'fake R16 bootstrap' -NoNewline
    $payload = J $game 'BepInEx' 'config' 'SEST-BetaAnchorChain'
    Set-Content -LiteralPath (J $payload 'AnchorChain.dll') -Value 'fake R16 fork' -NoNewline
    Set-Content -LiteralPath (J $payload 'AnchorChain.sha256') -Value 'fake' -NoNewline
    Set-Content -LiteralPath (J $payload 'probe-token.txt') -Value '0123456789abcdef0123456789abcdef' -NoNewline
    # As R16 Repair leaves it: enable.flag renamed to .disabled, then written again.
    Set-Content -LiteralPath (J $payload 'enable.flag') -Value 'enable-093-261123-ea653e49' -NoNewline
    Set-Content -LiteralPath (J $payload 'enable.flag.disabled') -Value 'enable-093-261123-ea653e49' -NoNewline
    [IO.File]::SetLastWriteTimeUtc((J $payload 'enable.flag.disabled'), [DateTime]::new(2026, 11, 20, 10, 0, 0, [DateTimeKind]::Utc))
    New-Item -ItemType Directory -Path (J $game 'BepInEx' 'cache') -Force | Out-Null
    [IO.File]::WriteAllBytes((J $game 'BepInEx' 'cache' 'chainloader_typeloader.dat'), [byte[]](1, 2, 3, 4))
    [IO.File]::WriteAllBytes((J $game 'BepInEx' 'cache' 'harmony_interop_cache.dat'), [byte[]](5, 6, 7))
    [IO.File]::WriteAllText((J $game 'BepInEx' 'config' 'BepInEx.cfg'), "[Logging]`r`nX = 1`r`n")
    if ($WithKeelCfg) {
        [IO.File]::WriteAllText((J $game 'BepInEx' 'config' 'dev.sewerlabs.seapowerkeel.cfg'),
            "## Settings file was created by plugin Keel`r`n`r`n[Loading]`r`n`r`n## Start Anchor Chain mods.`r`nAnchorChainMods = true`r`n`r`nTrustedPreparers = other.preparer=abc123`r`n`r`n[Report]`r`n`r`nHotkey = Ctrl+Shift+K`r`n")
    }
    [IO.File]::WriteAllText((J $game 'BepInEx' 'LogOutput.log'), "[Info   :   BepInEx] fake log`r`n")
    [IO.File]::WriteAllText((J $game 'BepInEx' 'Keel-report.txt'), "fake Keel report`r`n")
    $wsKeel = Get-ChildItem (J $Refs 'workshop') -Recurse -Directory | Where-Object { $_.Name -eq '3835527459' } | Select-Object -First 1
    Copy-Item (J $wsKeel.FullName 'SeaPowerKeel.dll'), (J $wsKeel.FullName 'SeaPowerKeel.Patcher.dll') (J $ws '3835527459')
    Copy-Item (J $wsKeel.FullName 'copy-to-BepInEx-plugins' 'SeaPowerKeel.Stub.dll') (J $ws '3835527459' 'copy-to-BepInEx-plugins')
    Set-Content -LiteralPath (J $ws '3835527459' 'KeelSetup.exe') -Value 'fake KeelSetup' -NoNewline
    Set-Content -LiteralPath (J $ws '3835527459' 'KeelWatcher.exe') -Value 'fake KeelWatcher' -NoNewline
    $wsAc = Get-ChildItem (J $Refs 'workshop') -Recurse -Directory | Where-Object { $_.Name -eq '3380210757' } | Select-Object -First 1
    Copy-Item (J $wsAc.FullName 'AnchorChain.dll') (J $ws '3380210757')
    $wsPack = Get-ChildItem (J $Refs 'workshop') -Recurse -Directory | Where-Object { $_.Name -eq '3812461539' } | Select-Object -First 1
    Copy-Item (J $wsPack.FullName 'plugins' '*.dll') (J $ws '3812461539' 'plugins')
    [IO.File]::WriteAllText((J $ws '3812461539' 'plugins' 'sest_runtime.ini'), "[Runtime]`r`nWorldStorms=1`r`nMissionAwards=1`r`n")
    [IO.File]::WriteAllText((J $pd 'usersettings.ini'),
        "[Graphics]`r`nQuality=3`r`n[LoadOrder]`r`nNumberOfModFiles=4`r`nMod1Directory=3380210757,True,3380210757`r`nMod2Directory=3812461539,True,3812461539`r`nMod3Directory=3835527459,False,3835527459`r`nMod4Directory=SomeLocal,False,0`r`n[Audio]`r`nVolume=7`r`n")
    [IO.File]::WriteAllText((J $pd 'Player.log'), "fake Player.log`r`n")
    # A Desktop folder name with a non-ASCII letter: the receipts carry it.
    return [pscustomobject]@{ Base = $Base; Game = $game; Workshop = $ws; PlayerData = $pd; Work = (J $Base 'work'); Desktop = (J $Base ('desktop-J' + [char]0x00FC + 'rgen')) }
}

function Snapshot($g) {
    $h = [ordered]@{}
    foreach ($root in @($g.Game, $g.Workshop, $g.PlayerData)) {
        foreach ($f in Get-ChildItem -LiteralPath $root -Recurse -Force -File) { $h[$f.FullName] = FileSha $f.FullName }
        foreach ($d in Get-ChildItem -LiteralPath $root -Recurse -Force -Directory) { $h[$d.FullName + '/'] = 'dir' }
    }
    return $h
}

function Compare-Snap($a, $b, [string[]]$Allowed) {
    $diff = @()
    foreach ($k in $a.Keys) { if (!$b.Contains($k)) { $diff += "gone: $k" } elseif ($a[$k] -ne $b[$k] -and $Allowed -notcontains $k) { $diff += "changed: $k" } }
    foreach ($k in $b.Keys) { if (!$a.Contains($k)) { $diff += "new: $k" } }
    return $diff
}

$script:runNo = 0
function Step([string]$Script, [hashtable]$Params, [int]$Expect, [string]$What, [string]$Says = '') {
    $script:runNo++
    New-Item -ItemType Directory -Path $logs -Force | Out-Null
    $log = J $logs ('{0:00}-{1}.log' -f $script:runNo, [IO.Path]::GetFileNameWithoutExtension($Script))
    $argList = @('-NoProfile', '-File', (J $Pack $Script))
    foreach ($k in $Params.Keys) {
        if ($Params[$k] -is [bool]) { if ($Params[$k]) { $argList += "-$k" } } else { $argList += "-$k"; $argList += [string]$Params[$k] }
    }
    & pwsh @argList *> $log
    $code = $LASTEXITCODE
    $text = Get-Content -LiteralPath $log -Raw
    $ok = ($Expect -eq 0 -and $code -eq 0) -or ($Expect -ne 0 -and $code -ne 0)
    if ($Says) { $ok = $ok -and $text.Contains($Says) }
    Check $ok "$What (exit $code$(if ($Says) { ", says '$Says'" }))"
    if (!$ok) { Write-Host ((Get-Content -LiteralPath $log -Tail 25) -join "`n") }
    return $text
}

New-Item -ItemType Directory -Path $Work -Force | Out-Null
if (Test-Path $logs) { Remove-Item $logs -Recurse -Force }

# ---- Unit checks of the shared edits ---------------------------------------
. (J $Pack 'MNO-Keel-Common.ps1')
$s3 = "[A]`r`nx=1`r`n[LoadOrder]`r`nNumberOfModFiles=2`r`nMod1Directory=111,True,111`r`nMod2Directory=Local,False,0`r`n[B]`r`ny=2`r`n"
$added = Edit-LoadOrder $s3 @('MNO-Loader', 'MNO-SEST-Keel') @()
Check ((Get-LoadOrderRows $added) -join '|' -eq 'MNO-Loader,True,0|MNO-SEST-Keel,True,0|111,True,111|Local,False,0') 'load order: rows added on top with the Steam id field, others kept in order'
Check ($added.StartsWith("[A]`r`nx=1`r`n[LoadOrder]`r`nNumberOfModFiles=4`r`n") -and $added.EndsWith("[B]`r`ny=2`r`n")) 'load order: other sections and CRLF kept'
Check ((Edit-LoadOrder $added @() @('MNO-Loader', 'MNO-SEST-Keel')) -eq $s3) 'load order: removing the rows gives the original bytes back'
$s2 = "[LoadOrder]`nNumberOfModFiles=1`nMod1Directory=111,True`n"
Check ((Get-LoadOrderRows (Edit-LoadOrder $s2 @('MNO-Loader') @())) -join '|' -eq 'MNO-Loader,True|111,True') 'load order: two-field format kept'
$again = Edit-LoadOrder $added @('MNO-Loader', 'MNO-SEST-Keel') @()
Check (((Get-LoadOrderRows $again) -join '|') -eq ((Get-LoadOrderRows $added) -join '|')) 'load order: adding twice gives one row each'
$threw = $false; try { $null = Edit-LoadOrder "[LoadOrder]`r`nNumberOfModFiles=3`r`nMod1Directory=111,True,111`r`n" @('X') @() } catch { $threw = $true }
Check $threw 'load order: an inconsistent count is refused'
$threw = $false; try { $null = Edit-LoadOrder "[General]`r`nx=1`r`n" @('X') @() } catch { $threw = $true }
Check $threw 'load order: no [LoadOrder] section is refused'
$sha = 'a' * 64
$c0 = Edit-TrustedPreparers '' 'io.mno' $sha
Check ($c0 -eq "[Loading]`r`n`r`nTrustedPreparers = io.mno=$sha`r`n") 'trust: a new settings file gets [Loading] TrustedPreparers'
$c1 = Edit-TrustedPreparers "[Report]`r`nHotkey = K`r`n" 'io.mno' $sha
Check ((Get-TrustedPreparers $c1) -eq "io.mno=$sha" -and $c1.StartsWith("[Report]`r`nHotkey = K`r`n")) 'trust: a file without [Loading] gets the section added'
$orig = "[Loading]`r`n`r`nAnchorChainMods = true`r`nTrustedPreparers = other=1, io.mno=old`r`n`r`n[Report]`r`n"
$c2 = Edit-TrustedPreparers $orig 'io.mno' $sha
Check ((Get-TrustedPreparers $c2) -eq "other=1, io.mno=$sha") 'trust: an old pair for the id is replaced, other pairs kept'
Check ((Get-TrustedPreparers (Edit-TrustedPreparers $c2 'io.mno' '' -Remove)) -eq 'other=1') 'trust: remove takes out only that id'
$c3 = Edit-TrustedPreparers "[Loading]`r`nAnchorChainMods = true`r`n[Report]`r`nX = 1`r`n" 'io.mno' $sha
Check ($c3 -eq "[Loading]`r`n`r`nTrustedPreparers = io.mno=$sha`r`nAnchorChainMods = true`r`n[Report]`r`nX = 1`r`n") 'trust: a [Loading] without the key gets it right under the header'
# Keel's own parsing of the value (Keel.cs TrustedPreparers: split at commas, then at the first "=", ids case-insensitive).
$keel = @{}; foreach ($p in ((Get-TrustedPreparers $c2).Split(',') | ForEach-Object { $_.Trim() } | Where-Object { $_ })) { $eq = $p.IndexOf('='); if ($eq -gt 0) { $keel[$p.Substring(0, $eq).Trim()] = $p.Substring($eq + 1).Trim() } }
Check ($keel['io.mno'] -eq $sha -and $keel['other'] -eq '1') 'trust: the value reads back as Keel splits it'

$m4 = "[LoadOrder]`r`nNumberOfModFiles=3`r`nMod1Directory=111,True,111`r`nMod2Directory=3812461539,False,3812461539`r`nMod3Directory=Local,False,0`r`n[B]`r`ny=2`r`n"
$m4b = Set-LoadOrderStates $m4 @{ '3812461539' = 'True' }
Check ($m4b -eq $m4.Replace('Mod2Directory=3812461539,False', 'Mod2Directory=3812461539,True')) 'mod list states: only the state field of the named row changes'
Check ((Set-LoadOrderStates $m4 @{ 'nothere' = 'True' }) -eq $m4) 'mod list states: an unknown row changes nothing'
$st = ConvertTo-RowStates @('111,True,111', '3812461539,False,3812461539', 'Local,False')
Check ($st['111'] -eq 'True' -and $st['3812461539'] -eq 'False' -and $st['Local'] -eq 'False' -and $st.Count -eq 3) 'mod list states: rows read as name and state'
$jt = J $Work ('json-' + [char]0x00E9 + '.json')
Save-Json $jt ([ordered]@{ path = ('C:\Users\J' + [char]0x00FC + 'rgen\Desktop') })
Check ((Read-Json $jt).path -eq ('C:\Users\J' + [char]0x00FC + 'rgen\Desktop')) 'receipts: a non-ASCII path reads back as written (UTF-8 both ways)'
Remove-Item -LiteralPath $jt

# Emulation of the SEST mods' own pack lookup (RuntimeFixesMod, ContactsFix,
# IdentifyDataPaths): the folder above the DLL's folder must be an enabled
# mod-list row (Policy.PackEnabled), and RuntimeFixes reads
# <pack>\plugins\sest_runtime.ini.
function Test-SestPack([string]$Dll, [string]$Settings) {
    $pack = (Get-Item -LiteralPath $Dll).Directory.Parent
    $on = $false
    foreach ($row in (Get-LoadOrderRows ([IO.File]::ReadAllText($Settings)))) {
        $parts = $row.Split(',')
        if (($parts.Count -eq 2 -or $parts.Count -eq 3) -and $parts[0].Trim() -ieq $pack.Name) { $on = ($parts[1].Trim() -eq 'True'); break }
    }
    return [pscustomobject]@{ Pack = $pack.Name; Enabled = $on; Ini = (Test-Path -LiteralPath (J $pack.FullName 'plugins' 'sest_runtime.ini') -PathType Leaf) }
}

# ---- The four steps on a fake game ------------------------------------------
$g = New-FakeGame (J $Work 'pc')
$common = @{ GameRoot = $g.Game; WorkshopContentRoot = $g.Workshop; WorkRoot = $g.Work }
$withPd = @{ GameRoot = $g.Game; WorkshopContentRoot = $g.Workshop; WorkRoot = $g.Work; PlayerDataRoot = $g.PlayerData }
$start = Snapshot $g
$manifest = Get-Content (J $Pack 'pack-manifest.json') -Raw | ConvertFrom-Json

# A game on another build: steps 1 and 2 refuse and change nothing.
$other = New-FakeGame (J $Work 'otherbuild') -OtherBuild
$o0 = Snapshot $other
$null = Step '1-Build-Keel.ps1' @{ GameRoot = $other.Game; WorkshopContentRoot = $other.Workshop; WorkRoot = $other.Work } 1 'step 1 refuses another game build' 'This test is for Sea Power 0.9.3 Build 261123'
$null = Step '2-Install-MNO-on-Keel.ps1' @{ GameRoot = $other.Game; WorkshopContentRoot = $other.Workshop; WorkRoot = $other.Work; PlayerDataRoot = $other.PlayerData } 1 'step 2 refuses another game build' 'This test is for Sea Power 0.9.3 Build 261123'
Check (@(Compare-Snap $o0 (Snapshot $other) @()).Count -eq 0) 'another build: nothing changed'
Check (!(Test-Path (J $other.Work 'keel-build-receipt.json'))) 'another build: no receipt written'

# The game running: refused. A process named "Sea Power" (a copy of sleep).
$sleep = (Get-Command sleep).Source
$fakeExe = J $Work 'Sea Power'
Copy-Item $sleep $fakeExe -Force
$proc = Start-Process -FilePath $fakeExe -ArgumentList '60' -PassThru
Start-Sleep -Milliseconds 500
$null = Step '2-Install-MNO-on-Keel.ps1' $withPd 1 'step 2 refuses while Sea Power runs' 'Sea Power is running'
$null = Step '4-Restore-R16.ps1' $withPd 1 'step 4 refuses while Sea Power runs' 'Sea Power is running'
Stop-Process -Id $proc.Id -Force
Start-Sleep -Milliseconds 300

# Step 2 before step 1: refused.
$null = Step '2-Install-MNO-on-Keel.ps1' $withPd 1 'step 2 refuses before step 1' 'Run 1-Build-Keel.cmd'

# Step 1.
$p1 = $common.Clone(); $p1.SelfTest = $true; $p1.TestKeelRepo = $KeelSource; $p1.TestNoGlobalJson = $true
$out1 = Step '1-Build-Keel.ps1' $p1 0 'step 1 clones, patches, checks the tree, builds and deploys' 'KEEL TEST BUILD READY'
$keelTarget = J $g.Game 'Sea Power_Data' 'StreamingAssets' 'SeaPowerKeel-MNO-Test'
$br = Get-Content (J $g.Work 'keel-build-receipt.json') -Raw | ConvertFrom-Json
Check ($br.source.patched_tree -eq $manifest.keel.patched_tree -and $br.source.base_commit -eq $manifest.keel.base_commit) 'step 1: receipt names the reviewed base commit and patched tree'
Check ([Reflection.AssemblyName]::GetAssemblyName((J $keelTarget 'SeaPowerKeel.dll')).Version.ToString() -eq '0.8.900.0') 'step 1: deployed SeaPowerKeel.dll is version 0.8.900.0'
$infoVersion = [Diagnostics.FileVersionInfo]::GetVersionInfo((J $keelTarget 'SeaPowerKeel.dll')).ProductVersion
Check ($infoVersion -eq '0.8.900-local-mno-test') "step 1: informational version marks the local test build ($infoVersion)"
Check ((FileSha (J $keelTarget 'SeaPowerKeel.Patcher.dll')) -eq (FileSha (J $g.Workshop '3835527459' 'SeaPowerKeel.Patcher.dll'))) 'step 1: the test folder carries the Workshop patcher (KeelSetup''s copy)'
Check ((Test-Path (J $keelTarget 'lib' 'AnchorChain.keel.bin')) -and (Test-Path (J $keelTarget 'KeelWatcher.exe')) -and (Test-Path (J $keelTarget '_info.ini'))) 'step 1: lib\AnchorChain.keel.bin, KeelWatcher.exe and _info.ini are there'
Check ((Get-Content (J $keelTarget '_info.ini') -Raw) -match '(?m)^Name=Keel 0\.8\.900 local test build \(MNO preparer hook\)\s*$') 'step 1: _info.ini names the local test build'
Check ((FileSha (J $keelTarget 'SeaPowerKeel.dll')) -ne (FileSha (J $g.Workshop '3835527459' 'SeaPowerKeel.dll'))) 'step 1: the loader is not the Workshop copy'
Check (@(Compare-Snap $start (Snapshot $g) @() | Where-Object { $_ -notlike "new: $keelTarget*" }).Count -eq 0) 'step 1: nothing changed outside StreamingAssets\SeaPowerKeel-MNO-Test'
Check ((Get-LoadOrderRows ([IO.File]::ReadAllText((J $g.PlayerData 'usersettings.ini')))) -notcontains 'SeaPowerKeel-MNO-Test,True,0') 'step 1: the test folder is not switched on yet'
$out1b = Step '1-Build-Keel.ps1' $p1 0 'step 1 runs again over its own folder' 'KEEL TEST BUILD READY'

# Keel Setup closed without Install: step 2 stops, nothing else changes, and step 2 can run again.
$before2 = Snapshot $g
$env:MNO_FAKE_SETUP = 'noop'
$p2 = $withPd.Clone(); $p2.SelfTest = $true; $p2.TestSetupScript = $fakeSetup; $p2.NotesFile = (J $g.Desktop 'MNO-Keel-Notes.txt')
$null = Step '2-Install-MNO-on-Keel.ps1' $p2 1 'step 2 stops when Keel Setup was closed without Install' 'closed without installing'
Remove-Item Env:\MNO_FAKE_SETUP
Check (@(Compare-Snap $before2 (Snapshot $g) @()).Count -eq 0) 'Keel Setup not clicked: the game is unchanged'

# Step 2.
$out2 = Step '2-Install-MNO-on-Keel.ps1' $p2 0 'step 2 installs' 'MNO ON KEEL INSTALLED'
$sa = J $g.Game 'Sea Power_Data' 'StreamingAssets'
$rows = Get-LoadOrderRows ([IO.File]::ReadAllText((J $g.PlayerData 'usersettings.ini')))
Check (($rows -join '|') -eq 'MNO-Loader,True,0|MNO-SEST-Keel,True,0|SeaPowerKeel-MNO-Test,True,0|3380210757,True,3380210757|3812461539,True,3812461539|3835527459,False,3835527459|SomeLocal,False,0') "step 2: mod list ($($rows -join ' | '))"
$cfg = [IO.File]::ReadAllText((J $g.Game 'BepInEx' 'config' 'dev.sewerlabs.seapowerkeel.cfg'))
$prepSha = FileSha (J $sa 'MNO-Loader' 'MNO.Preparer.dll')
Check ((Get-TrustedPreparers $cfg) -eq "io.github.sest-hobby.mno-loader=$prepSha") 'step 2: a new Keel cfg has TrustedPreparers with the installed MNO.Preparer.dll hash'
Check ($prepSha -eq $manifest.preparer.sha256) 'step 2: installed MNO.Preparer.dll is the pack''s'
Check (!(Test-Path (J $g.Game 'BepInEx' 'config' 'SEST-BetaAnchorChain' 'enable.flag')) -and (Get-Content (J $g.Game 'BepInEx' 'config' 'SEST-BetaAnchorChain' 'enable.flag.disabled') -Raw) -eq 'enable-093-261123-ea653e49') 'step 2: enable.flag renamed to enable.flag.disabled'
Check ((Test-Path (J $g.Game 'BepInEx' 'config' 'SEST-BetaAnchorChain' 'AnchorChain.dll')) -and (Test-Path (J $g.Game 'BepInEx' 'plugins' 'SEST.BetaSafeBootstrap.dll'))) 'step 2: R16 payload and bootstrap stay'
Check ((Test-Path (J $g.Game 'BepInEx' 'plugins' 'SeaPowerKeel.Stub.dll')) -and (Test-Path (J $g.Game 'BepInEx' 'plugins' 'AnchorChain.Preloader.dll.keel-off')) -and !(Test-Path (J $g.Game 'BepInEx' 'plugins' 'AnchorChain.Preloader.dll'))) 'step 2: (fake) Keel Setup ran: stub in, preloader set aside'
$names = @(Get-ChildItem (J $sa 'MNO-Loader') | ForEach-Object Name | Sort-Object) -join ','
Check ($names -eq '_info.ini,LICENSE-beta-anchorchain.md,LICENSE.md,MNO.Compat.dll,MNO.Preparer.dll') "step 2: MNO-Loader holds $names"
$sestRoot = J $sa 'MNO-SEST-Keel'
$names = @(Get-ChildItem $sestRoot -Recurse -File | ForEach-Object { $_.FullName.Substring($sestRoot.Length + 1).Replace('\', '/') } | Sort-Object) -join ','
Check ($names -eq '_info.ini,plugins/sest_runtime.ini,plugins/SEST.ContactsFix.dll,plugins/SEST.IdentifyDataPaths.dll,plugins/SEST.RuntimeFixes.dll') "step 2: MNO-SEST-Keel holds $names"
Check ((FileSha (J $sestRoot 'plugins' 'sest_runtime.ini')) -eq (FileSha (J $g.Workshop '3812461539' 'plugins' 'sest_runtime.ini'))) 'step 2: sest_runtime.ini is the SEST pack''s own'
foreach ($n in @('SEST.RuntimeFixes.dll', 'SEST.ContactsFix.dll', 'SEST.IdentifyDataPaths.dll')) {
    Check ((FileSha (J $sestRoot 'plugins' $n)) -ne (FileSha (J $g.Workshop '3812461539' 'plugins' $n))) "step 2: $n in MNO-SEST-Keel is the Keel build, not the pack's R16 copy"
    $sp = Test-SestPack (J $sestRoot 'plugins' $n) (J $g.PlayerData 'usersettings.ini')
    Check ($sp.Pack -eq 'MNO-SEST-Keel' -and $sp.Enabled -and $sp.Ini) "step 2: $n finds its pack as R16's code does: '$($sp.Pack)', enabled=$($sp.Enabled), sest_runtime.ini=$($sp.Ini)"
    $rp = Test-SestPack (J $g.Workshop '3812461539' 'plugins' $n) (J $g.PlayerData 'usersettings.ini')
    Check ($rp.Pack -eq '3812461539' -and $rp.Enabled) "step 2: control, the pack's R16 copy finds '$($rp.Pack)'"
}
# The flat layout of the first pack would fail this check.
$flat = J $Work 'flat-layout' 'StreamingAssets' 'MNO-SEST-Keel'
New-Item -ItemType Directory -Path $flat -Force | Out-Null
Copy-Item (J $sestRoot 'plugins' 'SEST.RuntimeFixes.dll') $flat
$fp = Test-SestPack (J $flat 'SEST.RuntimeFixes.dll') (J $g.PlayerData 'usersettings.ini')
Check ($fp.Pack -eq 'StreamingAssets' -and !$fp.Enabled) "control: a flat MNO-SEST-Keel would make the mods see '$($fp.Pack)', not enabled"
Remove-Item (J $Work 'flat-layout') -Recurse -Force
$wsChanged = @(Compare-Snap $start (Snapshot $g) @() | Where-Object { $_ -like "*$($g.Workshop)*" })
Check ($wsChanged.Count -eq 0) "step 2: nothing in the Workshop folders changed ($($wsChanged -join '; '))"
$rc = Get-Content (J $g.Work 'install-receipt.json') -Raw | ConvertFrom-Json
Check ($rc.phase -eq 'installed' -and $rc.added.Count -eq 10 -and $rc.fork.renamed -and $rc.keel_setup.ran -and !$rc.keel_setup.pending -and !$rc.keel_cfg.existed) 'step 2: receipt records phase, 10 added files, the flag, Keel Setup and that there was no Keel cfg'
Check ($rc.notes_file.path -eq (J $g.Desktop 'MNO-Keel-Notes.txt')) 'step 2: the notes path with a non-ASCII letter is in the receipt as it is'
$bk = $rc.backup_folder
Check ((Test-Path (J $bk 'usersettings.ini')) -and (Test-Path (J $bk 'BepInEx-config' 'SEST-BetaAnchorChain' 'enable.flag')) -and (Test-Path (J $bk 'BepInEx-config' 'SEST-BetaAnchorChain' 'enable.flag.disabled')) -and (Test-Path (J $bk 'BepInEx-plugins' 'AnchorChain.Preloader.dll'))) 'step 2: backup holds usersettings, config (payload, both flag files) and plugins'
Check ((FileSha (J $bk 'usersettings.ini')) -eq $start[(J $g.PlayerData 'usersettings.ini')]) 'step 2: backed-up usersettings.ini is the original'
Check (Test-Path (J $g.Desktop 'MNO-Keel-Notes.txt')) 'step 2: notes file created from the template'
$null = Step '2-Install-MNO-on-Keel.ps1' $p2 1 'step 2 refuses a second run' '2-Install-MNO-on-Keel.cmd already ran'

# During play the game and Keel rewrite their files.
$us = J $g.PlayerData 'usersettings.ini'
[IO.File]::WriteAllText($us, ([IO.File]::ReadAllText($us).Replace('Quality=3', 'Quality=4')))
$kc = J $g.Game 'BepInEx' 'config' 'dev.sewerlabs.seapowerkeel.cfg'
[IO.File]::WriteAllText($kc, [IO.File]::ReadAllText($kc) + "`r`n[Logging]`r`n`r`nKeepSessions = 3`r`n")
[IO.File]::WriteAllText((J $g.Game 'BepInEx' 'Keel-takeover.txt'), "fake takeover record`r`n")
# Keel's crash window "keep this pack off" (ModList.ApplyPackOff) switches the SEST pack off.
[IO.File]::WriteAllText($us, ([IO.File]::ReadAllText($us).Replace('3812461539,True,3812461539', '3812461539,False,3812461539')))
New-Item -ItemType Directory -Path (J $g.Game 'BepInEx' 'cache' 'Keel-prepared' 'io.github.sest-hobby.mno-loader' ('c' * 64)) -Force | Out-Null
[IO.File]::WriteAllText((J $g.Game 'BepInEx' 'cache' 'Keel-prepared' 'io.github.sest-hobby.mno-loader' ('c' * 64) 'mno-cache.txt'), "source=ccc`r`n")
[IO.File]::WriteAllText((J $g.Game 'BepInEx' 'Keel-log.txt'), "fake Keel log`r`n")
Add-Content (J $g.Desktop 'MNO-Keel-Notes.txt') "K1 pass"

# Step 3.
$p3 = $withPd.Clone(); $p3.OutDirectory = $g.Desktop
$out3 = Step '3-Collect-Keel-Results.ps1' $p3 0 'step 3 collects' 'RESULTS COLLECTED'
$zip = @(Get-ChildItem $g.Desktop -Filter 'MNO-Keel-Results-*.zip')
Check ($zip.Count -eq 1) 'step 3: one results ZIP on the Desktop'
if ($zip.Count -eq 1) {
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $z = [IO.Compression.ZipFile]::OpenRead($zip[0].FullName)
    $entries = @($z.Entries | ForEach-Object { $_.FullName.Replace('\', '/') } | Sort-Object)
    $z.Dispose()
    Write-Host ('     ZIP: ' + ($entries -join ', '))
    foreach ($e in @('BepInEx/LogOutput.log', 'BepInEx/Keel-report.txt', 'BepInEx/Keel-log.txt', 'Player/Player.log', 'receipts/install-receipt.json', 'receipts/keel-build-receipt.json',
            'notes/MNO-Keel-Notes.txt', 'cache-listing.txt', 'installed-files.txt', 'mod-list.txt', 'SUMMARY.txt', ('cache-records/io.github.sest-hobby.mno-loader/' + ('c' * 64) + '/mno-cache.txt'))) {
        Check ($entries -contains $e) "step 3: ZIP has $e"
    }
    Check (@($entries | Where-Object { $_ -like '*usersettings*' -or $_ -like '*.cfg' }).Count -eq 0) 'step 3: ZIP has no usersettings.ini or settings file'
}

# A file changed after step 2: step 4 leaves it and says so.
Add-Content (J $sa 'MNO-SEST-Keel' '_info.ini') '; edited'
# Keel's crash window is open: step 4 refuses before it changes anything.
$fakeWatcher = J $Work 'KeelWatcher'
Copy-Item $sleep $fakeWatcher -Force
$wproc = Start-Process -FilePath $fakeWatcher -ArgumentList '60' -PassThru
Start-Sleep -Milliseconds 500
$beforeW = Snapshot $g
$p4w = $withPd.Clone(); $p4w.SelfTest = $true; $p4w.TestSetupScript = $fakeSetup
$null = Step '4-Restore-R16.ps1' $p4w 1 'step 4 refuses while KeelWatcher runs' 'crash window (KeelWatcher) is still open'
Check (@(Compare-Snap $beforeW (Snapshot $g) @()).Count -eq 0) 'KeelWatcher running: nothing changed'
Stop-Process -Id $wproc.Id -Force
Start-Sleep -Milliseconds 300

# Step 4.
$p4 = $withPd.Clone(); $p4.SelfTest = $true; $p4.TestSetupScript = $fakeSetup
$out4 = Step '4-Restore-R16.ps1' $p4 0 'step 4 restores' 'RESTORE DONE'
Check ($out4.Contains('Changed since it was put there, so it was left:') -and !$out4.Contains('Left in place') -and !$out4.Contains('is gone now')) 'step 4: names the changed _info.ini it left'
Check ($out4.Contains('Mod list: 3812461539 was changed during the test') -and $out4.Contains('it is switched on again')) 'step 4: names the SEST pack row Keel switched off and switches it on again'
Check ($out4.Contains("Keel's settings file deleted: there was none before step 2")) 'step 4: deletes the Keel cfg that R16 did not have'
Check ($out4.Contains('The older enable.flag.disabled is back from the backup.')) 'step 4: puts the older enable.flag.disabled back'
Remove-Item (J $sa 'MNO-SEST-Keel') -Recurse -Force
$end = Snapshot $g
$cacheDir = J $g.Game 'BepInEx' 'cache'
# Expected, and nothing else: the game's own change to usersettings.ini
# (checked byte for byte below); BepInEx's plugin cache, which Keel Setup's
# Restore deletes so that BepInEx scans afresh; Keel's own files.
$expected = @(
    ('changed: ' + $us),
    ('gone: ' + (J $cacheDir 'chainloader_typeloader.dat')),
    ('new: ' + (J $g.Game 'BepInEx' 'Keel-log.txt')),
    ('new: ' + (J $g.Game 'BepInEx' 'Keel-takeover.txt')))
$diff = @(Compare-Snap $start $end @() | Where-Object { $expected -notcontains $_ -and $_ -notlike ('new: ' + (J $cacheDir 'Keel-prepared') + '*') })
Check ($diff.Count -eq 0) "step 4: the game, Workshop and LocalLow folders are as before step 1, apart from what the game and Keel wrote ($($diff -join '; '))"
$usText = [IO.File]::ReadAllText($us)
Check ($usText -eq ([IO.File]::ReadAllText((J $bk 'usersettings.ini')).Replace('Quality=3', 'Quality=4'))) 'step 4: usersettings.ini is the original plus the game''s own change, the SEST pack row on again'
Check (!(Test-Path -LiteralPath $kc)) 'step 4: no Keel cfg, as before step 2'
$flagDir = J $g.Game 'BepInEx' 'config' 'SEST-BetaAnchorChain'
Check ((Get-Content (J $flagDir 'enable.flag') -Raw) -eq 'enable-093-261123-ea653e49' -and (FileSha (J $flagDir 'enable.flag.disabled')) -eq $start[(J $flagDir 'enable.flag.disabled')]) 'step 4: enable.flag and the older enable.flag.disabled are back'
Check ((FileSha (J $g.Game 'BepInEx' 'plugins' 'AnchorChain.Preloader.dll')) -eq '1ee1570f1e7f457ffa63c24ee4085b2cdea8069ea8cebf146de5ef027eaa3984') 'step 4: Anchor Chain preloader 1ee1570f is back'
$rc = Get-Content (J $g.Work 'install-receipt.json') -Raw | ConvertFrom-Json
Check ($rc.phase -eq 'restored') 'step 4: receipt says restored'
$null = Step '4-Restore-R16.ps1' $p4 0 'step 4 runs again without changing anything' 'RESTORE DONE'
Check (@(Compare-Snap $end (Snapshot $g) @()).Count -eq 0) 'step 4 again: nothing changed'
$null = Step '2-Install-MNO-on-Keel.ps1' $p2 1 'step 2 after step 4 needs step 1 again (its folder was removed)' 'changed or is missing'

# ---- Second PC: a Keel cfg with another pair, step 2 cut off while Keel
# Setup is open, a local IdentifyExpanded folder made during the test.
$h = New-FakeGame (J $Work 'pc2') -WithKeelCfg
# Keel's Workshop folder with method-history snapshots (stand-in bytes).
New-Item -ItemType Directory -Path (J $h.Workshop '3835527459' 'lib' 'method-history-v1' 'sub') -Force | Out-Null
[IO.File]::WriteAllBytes((J $h.Workshop '3835527459' 'lib' 'method-history-v1' 'a.kh.gz'), [byte[]](31, 139, 1))
[IO.File]::WriteAllBytes((J $h.Workshop '3835527459' 'lib' 'method-history-v1' 'sub' 'b.kh.gz'), [byte[]](31, 139, 2))
$hStart = Snapshot $h
$hp = @{ GameRoot = $h.Game; WorkshopContentRoot = $h.Workshop; WorkRoot = $h.Work; PlayerDataRoot = $h.PlayerData; SelfTest = $true; TestSetupScript = $fakeSetup; NotesFile = (J $h.Desktop 'MNO-Keel-Notes.txt') }
$null = Step '1-Build-Keel.ps1' @{ GameRoot = $h.Game; WorkshopContentRoot = $h.Workshop; WorkRoot = $h.Work; SelfTest = $true; TestKeelRepo = $KeelSource; TestNoGlobalJson = $true } 0 'second PC: step 1' 'KEEL TEST BUILD READY'
$hk = J $h.Game 'Sea Power_Data' 'StreamingAssets' 'SeaPowerKeel-MNO-Test' 'lib' 'method-history-v1'
Check ((FileSha (J $hk 'a.kh.gz')) -eq (FileSha (J $h.Workshop '3835527459' 'lib' 'method-history-v1' 'a.kh.gz')) -and (FileSha (J $hk 'sub' 'b.kh.gz')) -eq (FileSha (J $h.Workshop '3835527459' 'lib' 'method-history-v1' 'sub' 'b.kh.gz'))) 'second PC: step 1 copies lib\method-history-v1 from Keel''s Workshop folder'
$env:MNO_FAKE_SETUP = 'abort'
$null = Step '2-Install-MNO-on-Keel.ps1' $hp 1 'second PC: step 2 cut off while Keel Setup is open, after Install' ''
Remove-Item Env:\MNO_FAKE_SETUP
$hr = Get-Content (J $h.Work 'install-receipt.json') -Raw | ConvertFrom-Json
Check ($hr.phase -eq 'keel-setup-open' -and $hr.keel_setup.ran -and $hr.keel_setup.pending) "second PC: the receipt says Keel Setup was open ($($hr.phase))"
Check ((Test-Path (J $h.Game 'keel-setup.txt')) -and (Test-Path (J $h.Game 'BepInEx' 'plugins' 'AnchorChain.Preloader.dll.keel-off'))) 'second PC: Keel Setup had installed'
$null = Step '2-Install-MNO-on-Keel.ps1' $hp 1 'second PC: step 2 again is refused' 'Run 4-Restore-R16.cmd'
# During the test Identify made a local folder and the game listed it.
New-Item -ItemType Directory -Path (J $h.Game 'Sea Power_Data' 'StreamingAssets' 'IdentifyExpanded') -Force | Out-Null
[IO.File]::WriteAllText((J $h.Game 'Sea Power_Data' 'StreamingAssets' 'IdentifyExpanded' 'settings.json'), '{}')
$hus = J $h.PlayerData 'usersettings.ini'
[IO.File]::WriteAllText($hus, ([IO.File]::ReadAllText($hus).Replace('NumberOfModFiles=4', 'NumberOfModFiles=5').Replace("Mod4Directory=SomeLocal,False,0`r`n", "Mod4Directory=SomeLocal,False,0`r`nMod5Directory=IdentifyExpanded,True,0`r`n")))
$hp4 = $hp.Clone(); $hp4.Remove('NotesFile')
$h4 = Step '4-Restore-R16.ps1' $hp4 0 'second PC: step 4 restores after the cut-off step 2' 'RESTORE DONE'
Check ($h4.Contains('Keel Setup Restore done.')) 'second PC: step 4 ran Keel Setup''s Restore although step 2 never recorded its result'
Check (!(Test-Path (J $h.Game 'keel-setup.txt')) -and !(Test-Path (J $h.Game 'BepInEx' 'plugins' 'SeaPowerKeel.Stub.dll')) -and (FileSha (J $h.Game 'BepInEx' 'plugins' 'AnchorChain.Preloader.dll')) -eq '1ee1570f1e7f457ffa63c24ee4085b2cdea8069ea8cebf146de5ef027eaa3984') 'second PC: stub gone, Anchor Chain preloader back'
Check ($h4.Contains('StreamingAssets\IdentifyExpanded is new since step 2') -and $h4.Contains('Mod list: the row IdentifyExpanded (True) is new since step 2')) 'second PC: names the new IdentifyExpanded folder and row'
$hkc = [IO.File]::ReadAllText((J $h.Game 'BepInEx' 'config' 'dev.sewerlabs.seapowerkeel.cfg'))
Check ((Get-TrustedPreparers $hkc) -eq 'other.preparer=abc123') 'second PC: the Keel cfg that was there keeps its other pair'
$hEnd = Snapshot $h
$hExpected = @(
    ('changed: ' + $hus),
    ('gone: ' + (J $h.Game 'BepInEx' 'cache' 'chainloader_typeloader.dat')),
    ('new: ' + (J $h.Game 'Sea Power_Data' 'StreamingAssets' 'IdentifyExpanded') + '/'),
    ('new: ' + (J $h.Game 'Sea Power_Data' 'StreamingAssets' 'IdentifyExpanded' 'settings.json')))
$hDiff = @(Compare-Snap $hStart $hEnd @() | Where-Object { $hExpected -notcontains $_ })
Check ($hDiff.Count -eq 0) "second PC: after step 4 only the expected differences ($($hDiff -join '; '))"

# A changed pack file is refused.
$tam = J $Work 'tampered-pack'
if (Test-Path $tam) { Remove-Item $tam -Recurse -Force }
Copy-Item $Pack $tam -Recurse
Add-Content (J $tam 'payload' 'MNO-Loader' '_info.ini') '; x'
$savedPack = $Pack; $Pack = $tam
$null = Step '2-Install-MNO-on-Keel.ps1' $p2 1 'a changed pack file is refused' 'is missing or changed'
$Pack = $savedPack

Write-Host ''
Write-Host "Self-test: $script:checks checks, $script:fails failed. Logs: $logs"
if ($script:fails) { exit 1 }
