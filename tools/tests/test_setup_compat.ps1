<#
.SYNOPSIS
    The pack's SETUP (integration\campaign\setup\sest-setup.ps1), run end to
    end on a stand-in PC: step 3 marks exactly the mods the game rejects as
    made for an older game version (a value the game cannot read judged by
    the two or three numbers it starts with) and the reviewed REDFOR, names
    and leaves the rest, judges its own marks again after a game update (up
    a version, and back down again), gives REDFOR's kept file back once it
    holds a .dll (with none kept, names it and leaves it marked), and turns
    a mod file it cannot read, or cannot keep, into one warning (its [ok]
    line then does not speak for the mods it warns about), and raises the
    upper bound of Coordinated Strike Tool's reviewed range only on the game
    version and with the .dll of its review, taking the mark off again when
    either changes, while a mod it does not list with the same range and
    .dll is named and left;
    -RestoreModFiles puts every file back byte for byte, and one that stops
    part-way says changes were made; -KeepDir moves the kept files, a
    relative one read against the folder PowerShell is in (also when
    PowerShell is at Env:) and passed to the administrator relaunch as that
    full path, and one that is not a folder path stops SETUP; step 4
    runs sest-ui-keys.ps1 only when it and Contact Log's settings exist, a
    failure there is a warning, not a stop, and Contact Log downloaded with
    no settings yet is one note; step 1's sest-profile.ps1 names Sea Power
    0.9.3 Build 261130 (the build the bundled R16 features are for), Build
    261021, a beta or another game file by Seapower-Scripts.dll's SHA-256
    (and, for another file, the version the game's changelog gives and the
    one the pack's data declares), makes the discontinued PR #53
    SEST.BetaAnchorBootstrap.dll and a last launch whose LogOutput.log shows
    Anchor Chain did not load one [!!] warning each, never a stop (a launch
    in which SEST's bundled loader started Anchor Chain and returned is one
    [ok] line, whatever Anchor Chain's own preloader logged), and a failing
    one is one warning.

.DESCRIPTION
    Builds a synthetic Steam folder (game, Workshop items, the pack with
    this repository's SETUP files in it) and settings file under the temp
    folder, points SETUP at them through SEST_STEAM_ROOT, SEST_SETTINGS and
    LOCALAPPDATA, and runs it in a child PowerShell (the same executable as
    this one). Also checks that the setup folder's scripts are ASCII with
    CRLF line endings and use no PowerShell 7-only operator, since players
    run them in Windows PowerShell 5.1 (a .txt there, which the build
    rewrites to LF, is checked for LF instead). Exit code 1 on any failed
    check.

        pwsh -File tools/tests/test_setup_compat.ps1
    (Windows PowerShell 5.1 runs it too.)
#>
[CmdletBinding()]
param()

$ErrorActionPreference = "Stop"
$repo = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$src = Join-Path (Join-Path (Join-Path $repo "integration") "campaign") "setup"
$root = Join-Path ([IO.Path]::GetTempPath()) ("sest-setup-test-" + [Guid]::NewGuid().ToString("N").Substring(0, 8))
$exe = (Get-Process -Id $PID).Path
# Process.Path can be blank in containers whose process metadata is hidden.
if (!$exe) {
    $name = if ([Environment]::OSVersion.Platform -eq 'Win32NT') {
        if ($PSVersionTable.PSEdition -eq 'Desktop') { 'powershell.exe' } else { 'pwsh.exe' }
    } else { 'pwsh' }
    $exe = Join-Path $PSHOME $name
}
$failed = 0
$enc = New-Object Text.UTF8Encoding($false)
$marker = '; SEST marked this mod compatible'

function Check([bool]$ok, [string]$what) {
    if ($ok) { Write-Host "  ok     $what" } else { Write-Host "  FAILED $what"; $script:failed++ }
}
function J { $p = [string]$args[0]; for ($k = 1; $k -lt $args.Count; $k++) { $p = [IO.Path]::Combine($p, [string]$args[$k]) }; $p }
function Put([string]$path, [byte[]]$bytes) {
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $path) | Out-Null
    [IO.File]::WriteAllBytes($path, $bytes)
}
function Bytes([string]$s) { return ,$enc.GetBytes($s) }
function Hex([byte[]]$b) { if ($null -eq $b) { return '<none>' }; return [BitConverter]::ToString($b) }

# --- the setup folder's own bytes --------------------------------------------
foreach ($f in @(Get-ChildItem -LiteralPath $src -File)) {
    $b = [IO.File]::ReadAllBytes($f.FullName)
    $bad = 0; $lf = 0
    for ($i = 0; $i -lt $b.Length; $i++) {
        if ($b[$i] -gt 0x7E -or ($b[$i] -lt 0x20 -and $b[$i] -ne 0x0D -and $b[$i] -ne 0x0A -and $b[$i] -ne 0x09)) { $bad++ }
        if ($b[$i] -eq 0x0A -and ($i -eq 0 -or $b[$i - 1] -ne 0x0D)) { $lf++ }
        if ($b[$i] -eq 0x0D -and ($i + 1 -ge $b.Length -or $b[$i + 1] -ne 0x0A)) { $lf++ }
    }
    Check ($bad -eq 0) "$($f.Name) is plain ASCII"
    if ($f.Extension -eq '.txt') {
        # tools/build_all.py rewrites every built .txt to LF, so a .txt here
        # is kept LF to ship byte for byte as it is in the repository.
        $cr = @($b | Where-Object { $_ -eq 0x0D }).Count
        Check ($cr -eq 0 -and $b.Length -gt 0 -and $b[$b.Length - 1] -eq 0x0A) "$($f.Name) has LF line endings throughout (the build makes every .txt LF)"
    } else {
        Check ($lf -eq 0 -and $b.Length -gt 0 -and $b[$b.Length - 1] -eq 0x0A) "$($f.Name) has CRLF line endings throughout"
    }
    if ($f.Extension -eq '.ps1') {
        $tokens = $null; $errors = $null
        [System.Management.Automation.Language.Parser]::ParseFile($f.FullName, [ref]$tokens, [ref]$errors) | Out-Null
        Check (-not $errors -or $errors.Count -eq 0) "$($f.Name) parses"
        $ps7 = @($tokens | Where-Object { @('AndAnd', 'OrOr', 'QuestionQuestion', 'QuestionQuestionEquals', 'QuestionDot', 'QuestionLBracket', 'QuestionMark') -contains [string]$_.Kind })
        Check ($ps7.Count -eq 0) "$($f.Name) uses no PowerShell 7-only operator ($(($ps7 | ForEach-Object { $_.Text + ' line ' + $_.Extent.StartLineNumber }) -join ', '))"
    }
}

# --- a stand-in PC ------------------------------------------------------------
$steam = J $root "Steam"
$apps = J $steam "steamapps"
$game = J $apps "common" "Sea Power"
$content = J $apps "workshop" "content" "1286220"
$pack = J $content "3812461539"
$settings = J $root "LocalLow" "usersettings.ini"
$keep = J $root "appdata" "SEST" "compat-originals"
$cl = J $game "BepInEx" "config" "com.seapower.contactlog.cfg"
Put (J $apps "appmanifest_1286220.acf") (Bytes "`"AppState`"`n{`n`t`"installdir`"`t`t`"Sea Power`"`n}`n")
Put (J $game "Sea Power.exe") (Bytes "x")
Put (J $game "winhttp.dll") (Bytes "x")
Put (J $game "BepInEx" "plugins" "AnchorChain.dll") (Bytes "x")
function GameVersion([string]$line) { Put (J $game "changelog.txt") (Bytes "Change log`r`n----------`r`n`r`n$line`r`n----`r`n") }
GameVersion "21-Oct-2026: 0.8.7 Build 261021 Public Release"
Put (J $pack "campaigns" "sest-southern-watch" "campaign.ini") (Bytes "x")
foreach ($n in 'sest-setup.ps1', 'sest-ui-keys.ps1', 'sest-profile.ps1') { Put (J $pack $n) ([IO.File]::ReadAllBytes((J $src $n))) }
# Coordinated Strike Tool's reviewed range is pinned to its .dll's SHA-256.
# The stand-in PC has a stand-in .dll, so the pack's copy of SETUP here is
# given that file's hash in place of the real one.
$cstDll = Bytes 'MZ stand-in CoordinatedStrikeTool 1.3.1'
$cstSha = '093b8ad6478641948b0eaca720427e5cef3c8b4440142f6c33b16339dc2fc941'
$sha = [Security.Cryptography.SHA256]::Create()
$cstStandIn = ([BitConverter]::ToString($sha.ComputeHash($cstDll)) -replace '-', '').ToLowerInvariant()
$sha.Dispose()
$setupText = [IO.File]::ReadAllText((J $src 'sest-setup.ps1'))
Check ([regex]::Matches($setupText, $cstSha).Count -eq 1 -and $setupText -match "'3806686336' = @\{ Game = '0\.9\.3'; Low = '0\.8\.2'; High = '0\.9\.0'; Below = '0\.9\.4'; Dll = 'CoordinatedStrikeTool\.dll'\r\n\s+Sha256 = '$cstSha' \}") "SETUP's one reviewed range is Coordinated Strike Tool 1.3.1's, on 0.9.3, pinned to its .dll's SHA-256"
Check ($setupText -match "(?m)^function CompatRanges \{\r\n    return @\{ '3806686336' = [^\r\n]*\r\n[^\r\n]*\} \}\r\n\}") "and it lists no other mod"
Put (J $pack 'sest-setup.ps1') (Bytes $setupText.Replace($cstSha, $cstStandIn))
$clBefore = Bytes "[Input]`r`n# Default value: F6`r`nToggleWindow = F6`r`n`r`n# Default value: F8`r`nRunProbe = F8`r`n`r`n[Window]`r`nRect = [100, 100, 400, 300]`r`n"
Put $cl $clBefore

$redfor = "[Language_en]`r`nName=THE REDFOR MOD`r`nDescription=by SKIBIDI RIZZLER`r`n`r`n`r`n`r`n[Compatibility]`r`n" +
          ";ApproximateVersion is the second check and will override all statements below. This checks MAJOR and MINOR match but will accept higher PATCH.`r`n" +
          ";Would recommend this as a default case for starters.`r`nApproximateVersion=0.8.8`r`n"
# id, name, _info.ini bytes, what step 3 does on 0.8.7: 'mark' (old line -> new line, declared) or 'keep'
$mods = New-Object System.Collections.Generic.List[object]
function Mod([string]$id, [string]$name, [byte[]]$info, [string]$old, [string]$new, [string]$was) { $mods.Add(@{ Id = $id; Name = $name; Info = $info; Old = $old; New = $new; Was = $was }) }
Mod '9000001' 'Old LF' (Bytes "[Language_en]`nName=Old LF`n`n[Compatibility]`nApproximateVersion=0.7.2`n") "ApproximateVersion=0.7.2`n" "ApproximateVersion=0.8.0`n" '0.7.2'
Mod '9000002' 'Partial CRLF' (Bytes "[Language_en]`r`nName=Partial CRLF`r`n`r`n[Compatibility]`r`nApproximateVersion=0.4`r`n") "ApproximateVersion=0.4`r`n" "ApproximateVersion=0.8.0`r`n" '0.4'
Mod '9000003' 'Old BOM' ([byte[]](@(0xEF, 0xBB, 0xBF) + (Bytes "[Compatibility]`nApproximateVersion=0.6.1`n[Other]`nX=1`n"))) "ApproximateVersion=0.6.1`n" "ApproximateVersion=0.8.0`n" '0.6.1'
Mod '9000004' 'Old Spaced' (Bytes "[Compatibility] ; c`r`n`tapproximateversion =  0.7.10  // old`r`n") "`tapproximateversion =  0.7.10  // old`r`n" "`tapproximateversion =  0.8.0  // old`r`n" '0.7.10'
Mod '9000005' 'Odd Older' (Bytes "[Compatibility]`r`nApproximateVersion=0.8.07`r`n") "ApproximateVersion=0.8.07`r`n" "ApproximateVersion=0.8.0`r`n" '0.8.07'
Mod '9000006' 'Four Part Older' (Bytes "[Compatibility]`nApproximateVersion=0.8.7.1`n") "ApproximateVersion=0.8.7.1`n" "ApproximateVersion=0.8.0`n" '0.8.7.1'
$p = 0
foreach ($v in '0.8.0', '0.8.1', '0.8.2', '0.8.3 // fine', '0.8.4', '0.8.5', '0.8.6', '0.8.7') { Mod ('900010' + $p) ('Current ' + $v) (Bytes "[Compatibility]`nApproximateVersion=$v`n") $null $null $null; $p++ }
Mod '9000201' 'Newer Patch' (Bytes "[Compatibility]`nApproximateVersion=0.8.8`n") $null $null $null
Mod '9000202' 'Newer Minor' (Bytes "[Compatibility]`r`nApproximateVersion=0.9.0`r`n") $null $null $null
Mod '9000203' 'Huge Patch' (Bytes "[Compatibility]`nApproximateVersion=0.8.99999999999`n") "ApproximateVersion=0.8.99999999999`n" "ApproximateVersion=0.8.0`n" '0.8.99999999999'
Mod '9000204' 'Partial Newer' (Bytes "[Compatibility]`nApproximateVersion=0.9`n") $null $null $null
Mod '9000205' 'Odd Newer' (Bytes "[Compatibility]`nApproximateVersion=0.8.08`n") $null $null $null
Mod '9000206' 'Four Part Newer' (Bytes "[Compatibility]`r`nApproximateVersion=0.8.8.1`r`n") $null $null $null
Mod '9000301' 'Exact' (Bytes "[Compatibility]`nExactVersion=0.8.6`nApproximateVersion=0.7.0`n") $null $null $null
Mod '9000302' 'Unreadable' (Bytes "[Compatibility]`nApproximateVersion=v-next`n") $null $null $null
Mod '9000303' 'Not UTF8' ([byte[]]((Bytes "[Language_en]`r`nName=Caf") + [byte[]](0xE9) + (Bytes "`r`n[Compatibility]`r`nApproximateVersion=0.6.0`r`n"))) $null $null $null
Mod '9000304' 'Range Out' (Bytes "[Compatibility]`nGreaterThanEqualToVersion=0.9.0`n") $null $null $null
Mod '9000305' 'Range In' (Bytes "[Compatibility]`nGreaterThanEqualToVersion=0.8.3`nLessThanVersion=0.9.0`n") $null $null $null
Mod '9000306' 'Empty Value' (Bytes "[Compatibility]`nApproximateVersion=   `n") $null $null $null
Mod '9000307' 'No Section' (Bytes "[Language_en]`nName=No Section`n") $null $null $null
Mod '3732654992' 'THE REDFOR MOD' (Bytes $redfor) "ApproximateVersion=0.8.8`r`n" "ApproximateVersion=0.8.0`r`n" '0.8.8'
# Coordinated Strike Tool's _info.ini as its author ships it, and a mod the
# pack lists but SETUP does not review, with the same range and the same .dll.
$cstInfo = "[Language_en]`nName=Coordinated Strike Tool`nDescription=Time-on-target planner. Press F8 in a mission. Requires BepInEx and AnchorChain.`n`n[Compatibility]`nGreaterThanEqualToVersion=0.8.2`nLessThanVersion=0.9.0`n"
Mod '3806686336' 'Coordinated Strike Tool' (Bytes $cstInfo) $null $null $null
Mod '9000308' 'Range Twin' (Bytes "[Compatibility]`nGreaterThanEqualToVersion=0.8.2`nLessThanVersion=0.9.0`n") $null $null $null
for ($k = 0; $k -lt 40; $k++) { Mod ('95000' + $k.ToString('00')) ('Filler ' + $k) (Bytes "[Language_en]`nName=Filler`n") $null $null $null }
$lo = New-Object System.Collections.Generic.List[string]
$lo.Add('   #  workshop id   mod'); $lo.Add(''); $lo.Add('   1. (this pack)   SEST_Integration')
for ($k = 0; $k -lt $mods.Count; $k++) {
    $m = $mods[$k]
    $lo.Add(('{0,4}. {1,-13} {2}' -f ($k + 2), $m.Id, $m.Name))
    Put (J $content $m.Id '_info.ini') $m.Info
    Put (J $content $m.Id 'units' 'x.ini') (Bytes "[General]`n")
}
Put (J $content '3806686336' 'CoordinatedStrikeTool.dll') $cstDll
Put (J $content '9000308' 'CoordinatedStrikeTool.dll') $cstDll
Put (J $pack "LOAD-ORDER.txt") (Bytes (($lo -join "`r`n") + "`r`n"))
Put $settings (Bytes "[General]`r`nX=1`r`n[LoadOrder]`r`nNumberOfModFiles=1`r`nMod1Directory=9000001,True`r`n`r`n[Other]`r`nY=2`r`n")

function Live([string]$id) { return ,[IO.File]::ReadAllBytes((J $content $id '_info.ini')) }
function Kept([string]$id) { $k = J $keep ($id + '._info.ini'); if (Test-Path -LiteralPath $k) { return ,[IO.File]::ReadAllBytes($k) }; return $null }
function Text([byte[]]$b) { $o = 0; if ($b.Length -ge 3 -and $b[0] -eq 0xEF) { $o = 3 }; return $enc.GetString($b, $o, $b.Length - $o) }
function Expected($m, [string]$value) {
    # The author's file with the marker above the version line and the value replaced.
    $eol = "`n"; if ($m.Old.EndsWith("`r`n")) { $eol = "`r`n" }
    $t = (Text $m.Info).Replace($m.Old, $marker + " (its author's ApproximateVersion was " + $m.Was + "); SETUP -RestoreModFiles puts it back" + $eol + $m.New.Replace('0.8.0', $value))
    $b = Bytes $t
    if ($m.Info[0] -eq 0xEF) { $b = [byte[]](@(0xEF, 0xBB, 0xBF) + $b) }
    return ,$b
}
function Setup([string[]]$more) {
    $a = @('-NoProfile', '-NonInteractive', '-ExecutionPolicy', 'Bypass', '-File', (J $pack 'sest-setup.ps1')) + $more
    $o = (& $exe @a 2>&1 | Out-String) -replace ([string][char]27 + '\[[0-9;]*m'), ''
    return @{ Out = $o; Code = $LASTEXITCODE }
}
function SetupAt([string]$dir, [string]$more, [string]$first, [string]$then = '') {
    # SETUP run from a PowerShell prompt in $dir, after the PowerShell text
    # $first, with the PowerShell text $more after it ($then runs just
    # before SETUP, after the move to $dir). .NET's current folder stays the
    # temp root, so a path read against it lands in another folder.
    $cmd = $first + "Set-Location -LiteralPath '" + $dir + "'; " + $then + "& '" + (J $pack 'sest-setup.ps1') + "' " + $more + "; exit `$LASTEXITCODE"
    Push-Location -LiteralPath $root
    try { $o = (& $exe -NoProfile -NonInteractive -ExecutionPolicy Bypass -Command $cmd 2>&1 | Out-String) -replace ([string][char]27 + '\[[0-9;]*m'), ''; $code = $LASTEXITCODE }
    finally { Pop-Location }
    return @{ Out = $o; Code = $code }
}
function AllAsShipped {
    foreach ($m in $mods) { if ((Hex (Live $m.Id)) -ne (Hex $m.Info)) { return $m.Id } }
    return ''
}

$saved = @{ SEST_STEAM_ROOT = $env:SEST_STEAM_ROOT; SEST_SETTINGS = $env:SEST_SETTINGS; LOCALAPPDATA = $env:LOCALAPPDATA; SEST_FEATURE_TEST = $env:SEST_FEATURE_TEST; SEST_FEATURE_MODE = $env:SEST_FEATURE_MODE }
try {
    $env:SEST_STEAM_ROOT = $steam; $env:SEST_SETTINGS = $settings; $env:LOCALAPPDATA = J $root "appdata"

    # 1. First run on 0.8.7.
    $r = Setup @()
    Check ($r.Code -eq 0 -and $r.Out -match 'All done') "run 1 on 0.8.7 finishes with no warning (exit $($r.Code))"
    Check ($r.Out -match '\[done\] 7 mod\(s\) made for an older game version marked compatible with 0\.8\.7 \(the start-up warning about them stops\)') "run 1 marks the seven older mods (0.8.07 and 0.8.7.1, which the game cannot read, and an 11-digit patch its pattern takes but cannot hold, among them)"
    Check ($r.Out -match '\[done\] made for a newer game version but reviewed, so marked compatible with 0\.8\.7: THE REDFOR MOD') "run 1 marks the reviewed REDFOR"
    Check ($r.Out -match 'Not marked, made for a newer game version than 0\.8\.7 \(listed as not compatible until the game catches up\): Newer Patch \(0\.8\.8\), Newer Minor \(0\.9\.0\), Partial Newer \(0\.9\), Odd Newer \(0\.8\.08\), Four Part Newer \(0\.8\.8\.1\)\r?\n') "run 1 names the newer mods in one line, 0.8.08 and 0.8.8.1 among them"
    Check ($r.Out -match 'Not marked, declared in a way SETUP does not change \(listed as not compatible\): Exact \(ExactVersion=0\.8\.6\), Unreadable \(ApproximateVersion=v-next\), Not UTF8 \(0\.6\.0, not UTF-8 text\), Range Out \(GreaterThanEqualToVersion=0\.9\.0\)') "run 1 names the ExactVersion, unreadable, non-UTF-8 and range mods"
    $bad = @()
    foreach ($m in $mods) {
        if ($m.Old) {
            if ((Hex (Live $m.Id)) -ne (Hex (Expected $m '0.8.0')) -or (Hex (Kept $m.Id)) -ne (Hex $m.Info)) { $bad += $m.Id }
        } elseif ((Hex (Live $m.Id)) -ne (Hex $m.Info) -or $null -ne (Kept $m.Id)) { $bad += $m.Id }
    }
    Check ($bad.Count -eq 0) "run 1: marked files are the author's with one comment line and the value 0.8.0, authors' files kept, every other file untouched ($($bad -join ', '))"
    Check ((Text ([IO.File]::ReadAllBytes($cl))) -ceq (Text $clBefore).Replace('ToggleWindow = F6', 'ToggleWindow = None').Replace('RunProbe = F8', 'RunProbe = None')) "run 1 unbinds Contact Log's F6 and F8"
    Check ((Hex ([IO.File]::ReadAllBytes($cl + '.sest-ui-keys.bak'))) -eq (Hex $clBefore)) "run 1 keeps Contact Log's settings as they were"
    Check ($r.Out -match "\[done\] Contact Log's default keys unbound") "run 1 says so"
    $order = Text ([IO.File]::ReadAllBytes($settings))
    Check ($order -match "NumberOfModFiles=$($mods.Count + 1)" -and $order -match 'Mod1Directory=3812461539,True' -and $order -match '\[Other\]\r\nY=2') "run 1 still writes the mod order"

    # 2. Second run: nothing changes.
    $snap = @{}; foreach ($m in $mods) { $snap[$m.Id] = Hex (Live $m.Id) }
    $clSnap = Hex ([IO.File]::ReadAllBytes($cl))
    $r = Setup @()
    $same = $true; foreach ($m in $mods) { if ((Hex (Live $m.Id)) -ne $snap[$m.Id]) { $same = $false } }
    Check ($r.Code -eq 0 -and $same -and (Hex ([IO.File]::ReadAllBytes($cl))) -eq $clSnap) "run 2 changes no mod file and no key"
    Check ($r.Out -match '\[ok\]   8 mod\(s\) already marked compatible with 0\.8\.7; no other mod that SETUP can change is made for an older game version') "run 2 counts the eight as already marked (the one not UTF-8 is named below, not counted)"
    Check ($r.Out -match "\[ok\]   Contact Log's keys: neither holds its clashing default") "run 2 finds Contact Log's keys done"

    # 3. -RestoreModFiles puts every author's file back.
    $r = Setup @('-RestoreModFiles')
    $wrong = AllAsShipped
    Check ($r.Code -eq 0 -and -not $wrong -and @(Get-ChildItem -LiteralPath $keep -File).Count -eq 0) "-RestoreModFiles puts every file back byte for byte and empties the kept folder ($wrong)"
    Check ($r.Out -match '\[done\] 8 mod file\(s\) put back') "-RestoreModFiles counts eight"

    # 4. REDFOR as GPT's reviewed-compat script left it on the owner's PC.
    $redforMod = $mods | Where-Object { $_.Id -eq '3732654992' }
    $gpt = Bytes ($redfor.Replace('ApproximateVersion=0.8.8', $marker + " (reviewed REDFOR 0.8.8 declaration on native 0.8.7); SETUP -RestoreModFiles puts it back`r`nApproximateVersion=0.8.7"))
    Put (J $content '3732654992' '_info.ini') $gpt
    Put (J $keep '3732654992._info.ini') $redforMod.Info
    $r = Setup @()
    Check ($r.Code -eq 0 -and (Hex (Live '3732654992')) -eq (Hex $gpt) -and (Hex (Kept '3732654992')) -eq (Hex $redforMod.Info)) "GPT's REDFOR mark is accepted as it is, its kept file untouched"
    Check ($r.Out -match '\[done\] 7 mod\(s\) made for an older game version' -and $r.Out -notmatch 'but reviewed') "the seven older mods are marked; REDFOR counts as already marked"

    # 5. The game moves to 0.9.0: SETUP's marks and GPT's are judged again.
    GameVersion "01-Jan-2027: 0.9.0 Build 270101 Public Release"
    $r = Setup @()
    Check ($r.Code -eq 0) "run on 0.9.0 finishes (exit $($r.Code))"
    Check ($r.Out -match '\[done\] 20 mod\(s\) made for an older game version marked compatible with 0\.9\.0 \(the start-up warning about them stops; 8 of them marked before, for another game version\)') "on 0.9.0: 20 marked, the 8 marked before among them"
    $bad = @()
    foreach ($m in $mods | Where-Object { $_.Old -and $_.Id -ne '3732654992' }) {
        if ((Hex (Live $m.Id)) -ne (Hex (Expected $m '0.9.0')) -or (Hex (Kept $m.Id)) -ne (Hex $m.Info)) { $bad += $m.Id }
    }
    Check ($bad.Count -eq 0) "on 0.9.0: a file marked before gets only its value rewritten, one comment line, the author's file still kept ($($bad -join ', '))"
    Check ((Hex (Live '3732654992')) -eq (Hex (Bytes ((Text $gpt).Replace('ApproximateVersion=0.8.7', 'ApproximateVersion=0.9.0')))) -and (Hex (Kept '3732654992')) -eq (Hex $redforMod.Info)) "on 0.9.0: GPT's REDFOR mark is re-marked, the author's file still kept"
    $m87 = $mods | Where-Object { $_.Id -eq '9000107' }
    Check ((Text (Live '9000107')) -ceq ("[Compatibility]`n" + $marker + " (its author's ApproximateVersion was 0.8.7); SETUP -RestoreModFiles puts it back`nApproximateVersion=0.9.0`n") -and (Hex (Kept '9000107')) -eq (Hex $m87.Info)) "on 0.9.0: a 0.8.7 mod is older now and marked"
    Check ($r.Out -match 'Not marked, declared in a way SETUP does not change \(listed as not compatible\): Exact \(ExactVersion=0\.8\.6\), Unreadable \(ApproximateVersion=v-next\), Not UTF8 \(0\.6\.0, not UTF-8 text\), Range In \(GreaterThanEqualToVersion=0\.8\.3, LessThanVersion=0\.9\.0\)') "on 0.9.0: the range that now excludes the game is named"

    # 6. The game goes back to 0.8.7 (a player leaving a beta, say): every
    # mark is now ahead of it, so the author's kept file decides. The older
    # mods and REDFOR are marked 0.8.0 again, value only; the ones the game
    # accepts as shipped, or made for a newer game version, go back as their
    # authors shipped them. None of SETUP's marks is named as newer.
    GameVersion "21-Oct-2026: 0.8.7 Build 261021 Public Release"
    $r = Setup @()
    Check ($r.Code -eq 0 -and $r.Out -match 'All done') "back on 0.8.7: finishes with no warning (exit $($r.Code))"
    Check ($r.Out -match '\[done\] 7 mod\(s\) made for an older game version marked compatible with 0\.8\.7 \(the start-up warning about them stops; 7 of them marked before, for another game version\)') "back on 0.8.7: the seven older mods are marked again"
    Check ($r.Out -match '\[done\] made for a newer game version but reviewed, so marked compatible with 0\.8\.7: THE REDFOR MOD') "back on 0.8.7: REDFOR is marked again as a reviewed one"
    Check ($r.Out -match '\[done\] 12 mod file\(s\) SETUP had marked for a later game version than 0\.8\.7 put back as their authors shipped them') "back on 0.8.7: twelve put back (the eight 0.8.x, Newer Patch, Partial Newer, Odd Newer and Four Part Newer)"
    Check ($r.Out -match 'Not marked, made for a newer game version than 0\.8\.7 \(listed as not compatible until the game catches up\): Newer Patch \(0\.8\.8\), Newer Minor \(0\.9\.0\), Partial Newer \(0\.9\), Odd Newer \(0\.8\.08\), Four Part Newer \(0\.8\.8\.1\)\r?\n') "back on 0.8.7: only the mods whose authors declared a newer version are named as newer"
    $bad = @()
    foreach ($m in $mods) {
        if ($m.Old -and $m.Id -ne '3732654992') {
            if ((Hex (Live $m.Id)) -ne (Hex (Expected $m '0.8.0')) -or (Hex (Kept $m.Id)) -ne (Hex $m.Info)) { $bad += $m.Id }
        } elseif ($m.Id -ne '3732654992' -and ((Hex (Live $m.Id)) -ne (Hex $m.Info) -or $null -ne (Kept $m.Id))) { $bad += $m.Id }
    }
    Check ($bad.Count -eq 0) "back on 0.8.7: the older mods hold 0.8.0 with one comment line and their kept files; every other mod is its author's file with nothing kept ($($bad -join ', '))"
    Check ((Hex (Live '3732654992')) -eq (Hex (Bytes ((Text $gpt).Replace('ApproximateVersion=0.8.7', 'ApproximateVersion=0.8.0')))) -and (Hex (Kept '3732654992')) -eq (Hex $redforMod.Info)) "back on 0.8.7: REDFOR holds 0.8.0, the author's file still kept"
    $snap = @{}; foreach ($m in $mods) { $snap[$m.Id] = Hex (Live $m.Id) }
    $r = Setup @()
    $same = $true; foreach ($m in $mods) { if ((Hex (Live $m.Id)) -ne $snap[$m.Id]) { $same = $false } }
    Check ($r.Code -eq 0 -and $same -and $r.Out -match '\[ok\]   8 mod\(s\) already marked compatible with 0\.8\.7' -and $r.Out -notmatch 'put back') "back on 0.8.7, run again: nothing changes, eight already marked"
    $r = Setup @('-RestoreModFiles')
    $wrong = AllAsShipped
    Check ($r.Code -eq 0 -and -not $wrong -and @(Get-ChildItem -LiteralPath $keep -File).Count -eq 0) "-RestoreModFiles after the game moved up and back puts every file back byte for byte, REDFOR's as its author shipped it ($wrong)"

    # 6b. -RestoreModFiles straight after a game update.
    GameVersion "01-Jan-2027: 0.9.0 Build 270101 Public Release"
    $r = Setup @()
    Check ($r.Out -match '\[done\] 20 mod\(s\) made for an older game version marked compatible with 0\.9\.0 \(the start-up warning about them stops\)') "fresh on 0.9.0: 20 marked, REDFOR's 0.8.8 among them as an older one"
    $r = Setup @('-RestoreModFiles')
    $wrong = AllAsShipped
    Check ($r.Code -eq 0 -and -not $wrong -and $r.Out -match '\[done\] 20 mod file\(s\) put back') "-RestoreModFiles on 0.9.0 puts every file back byte for byte ($wrong)"

    # 7. A reviewed mod that now holds a .dll is not marked.
    GameVersion "21-Oct-2026: 0.8.7 Build 261021 Public Release"
    Put (J $content '3732654992' 'plugins' 'Code.dll') (Bytes 'MZ')
    $r = Setup @()
    Check ((Hex (Live '3732654992')) -eq (Hex $redforMod.Info) -and $r.Out -match 'THE REDFOR MOD \(0\.8\.8, now holds a \.dll\)') "REDFOR with a .dll is named and left alone"
    # 7b. Marked as a reviewed mod before the .dll came: the author's file
    # goes back and is named; REDFOR is not counted as already marked.
    Remove-Item -LiteralPath (J $content '3732654992' 'plugins') -Recurse -Force
    $r = Setup @()
    Check ($r.Out -match '\[done\] made for a newer game version but reviewed, so marked compatible with 0\.8\.7: THE REDFOR MOD' -and (Hex (Kept '3732654992')) -eq (Hex $redforMod.Info)) "without the .dll REDFOR is marked again"
    Put (J $content '3732654992' 'plugins' 'Code.dll') (Bytes 'MZ')
    $r = Setup @()
    Check ($r.Code -eq 0 -and (Hex (Live '3732654992')) -eq (Hex $redforMod.Info) -and $null -eq (Kept '3732654992') -and $r.Out -match '\[done\] reviewed mod\(s\) whose folder now holds a \.dll put back as their authors shipped them: THE REDFOR MOD \(0\.8\.8, now holds a \.dll\)' -and $r.Out -match '\[ok\]   7 mod\(s\) already marked compatible') "REDFOR marked before its .dll came: its author's file is back and named, not counted as already marked"
    # 7c. GPT's mark and no kept file: named and left as it is.
    Put (J $content '3732654992' '_info.ini') $gpt
    $r = Setup @()
    Check ($r.Code -eq 0 -and (Hex (Live '3732654992')) -eq (Hex $gpt) -and $r.Out -match "Left as marked before, reviewed mod\(s\) whose folder now holds a \.dll, with no author's file kept to put back: THE REDFOR MOD" -and $r.Out -match '\[ok\]   7 mod\(s\) already marked compatible') "GPT's REDFOR mark with a .dll and no kept file: named and left, not counted as already marked"
    Put (J $content '3732654992' '_info.ini') $redforMod.Info
    Remove-Item -LiteralPath (J $content '3732654992' 'plugins') -Recurse -Force
    Setup @('-RestoreModFiles') | Out-Null

    # 7d. Coordinated Strike Tool declares 0.8.2 <= game < 0.9.0. On 0.8.7
    # and 0.9.0 every run above left it as shipped. On 0.9.3, the game
    # version its review is for, with the reviewed .dll, its LessThanVersion
    # is raised to 0.9.4 under one comment line, its lower bound untouched
    # and the author's file kept. Range Twin, which SETUP does not review, is
    # named and left with the same range and the same .dll.
    $cstLf = "LessThanVersion=0.9.0`n"
    $cstMarked = Bytes ($cstInfo.Replace($cstLf, $marker + " (its author's LessThanVersion was 0.9.0; reviewed on game version 0.9.3); SETUP -RestoreModFiles puts it back`nLessThanVersion=0.9.4`n"))
    $cstAuthor = Bytes $cstInfo
    $twinInfo = ($mods | Where-Object { $_.Id -eq '9000308' }).Info
    $cstRange = 'GreaterThanEqualToVersion=0\.8\.2, LessThanVersion=0\.9\.0'
    $notMarked = 'Not marked, declared in a way SETUP does not change \(listed as not compatible\): '
    $cstDllPath = J $content '3806686336' 'CoordinatedStrikeTool.dll'
    GameVersion "23-Nov-2026: 0.9.3 Build 261130 Public Beta"
    $r = Setup @()
    $n93 = [int]([regex]::Match($r.Out, '\[done\] (\d+) mod\(s\) made for an older game version marked compatible with 0\.9\.3').Groups[1].Value)
    Check ($r.Code -eq 0 -and $r.Out -match 'All done' -and $r.Out -match '\[done\] declared for a range of game versions that ends before 0\.9\.3 but reviewed on it, so marked compatible with 0\.9\.3: Coordinated Strike Tool\r?\n') "on 0.9.3: Coordinated Strike Tool's reviewed range is marked, and only it"
    Check ((Hex (Live '3806686336')) -eq (Hex $cstMarked) -and (Hex (Kept '3806686336')) -eq (Hex $cstAuthor)) "on 0.9.3: its file is the author's with one comment line and LessThanVersion=0.9.4, the lower bound as written, the author's file kept"
    Check ((Hex (Live '9000308')) -eq (Hex $twinInfo) -and $null -eq (Kept '9000308') -and $r.Out -match ($notMarked + "[^\r\n]*Range Twin \(" + $cstRange + "\)") -and $r.Out -notmatch ($notMarked + '[^\r\n]*Coordinated Strike Tool')) "on 0.9.3: a mod SETUP does not review, with the same range and .dll, is untouched and still named; Coordinated Strike Tool is not named"
    # Run again: nothing changes, and it counts as already marked.
    $snap = @{}; foreach ($m in $mods) { $snap[$m.Id] = Hex (Live $m.Id) }
    $r = Setup @()
    $same = $true; foreach ($m in $mods) { if ((Hex (Live $m.Id)) -ne $snap[$m.Id]) { $same = $false } }
    Check ($r.Code -eq 0 -and $same -and $n93 -gt 0 -and $r.Out -match ('\[ok\]   ' + ($n93 + 1) + ' mod\(s\) already marked compatible with 0\.9\.3') -and $r.Out -notmatch 'declared for a range|put back|Left as marked' -and (Hex (Kept '3806686336')) -eq (Hex $cstAuthor)) "on 0.9.3, run again: no file changes, Coordinated Strike Tool counts as already marked ($($n93 + 1))"
    # Its .dll is no longer the reviewed file (the mod updated, say): the
    # author's file goes back and is named, and stays as shipped after that.
    Put $cstDllPath (Bytes 'MZ another build')
    $r = Setup @()
    Check ($r.Code -eq 0 -and (Hex (Live '3806686336')) -eq (Hex $cstAuthor) -and $null -eq (Kept '3806686336') -and $r.Out -match ('\[done\] reviewed mod\(s\) marked before, on a game version or with a \.dll their review does not cover now, put back as their authors shipped them: Coordinated Strike Tool \(' + $cstRange + ', its \.dll is not the one reviewed\)\r?\n') -and $r.Out -match ('\[ok\]   ' + $n93 + ' mod\(s\) already marked')) "another .dll than the reviewed one: the author's file is back and named, not counted as already marked"
    $r = Setup @()
    Check ($r.Code -eq 0 -and (Hex (Live '3806686336')) -eq (Hex $cstAuthor) -and $null -eq (Kept '3806686336') -and $r.Out -match ($notMarked + "[^\r\n]*Coordinated Strike Tool \(" + $cstRange + ", its \.dll is not the one reviewed\)")) "and run again: left as its author shipped it, named with the reason"
    Put (J $content '3806686336' 'plugins' 'Extra.dll') $cstDll
    Put $cstDllPath $cstDll
    $r = Setup @()
    Check ((Hex (Live '3806686336')) -eq (Hex $cstAuthor) -and $r.Out -match 'Coordinated Strike Tool \([^)]*its \.dll is not the one reviewed\)') "a second .dll beside the reviewed one: not marked"
    Remove-Item -LiteralPath (J $content '3806686336' 'plugins') -Recurse -Force
    # A declaration that is not the reviewed one, on the reviewed id.
    Put (J $content '3806686336' '_info.ini') (Bytes $cstInfo.Replace('LessThanVersion=0.9.0', 'LessThanVersion=0.9.1'))
    $r = Setup @()
    Check ($null -eq (Kept '3806686336') -and $r.Out -match 'Coordinated Strike Tool \(GreaterThanEqualToVersion=0\.8\.2, LessThanVersion=0\.9\.1, not the declaration reviewed\)') "another range than the reviewed one on that mod: not marked"
    Put (J $content '3806686336' '_info.ini') $cstAuthor
    $r = Setup @()
    Check ((Hex (Live '3806686336')) -eq (Hex $cstMarked) -and (Hex (Kept '3806686336')) -eq (Hex $cstAuthor) -and $r.Out -match 'so marked compatible with 0\.9\.3: Coordinated Strike Tool') "with the reviewed .dll and declaration again it is marked again"
    # -RestoreModFiles takes the mark off like any other.
    $r = Setup @('-RestoreModFiles')
    $wrong = AllAsShipped
    Check ($r.Code -eq 0 -and -not $wrong -and @(Get-ChildItem -LiteralPath $keep -File).Count -eq 0 -and $r.Out -match ('\[done\] ' + ($n93 + 1) + ' mod file\(s\) put back')) "-RestoreModFiles on 0.9.3 puts every file back byte for byte, Coordinated Strike Tool's author's lines among them ($wrong)"
    # The game moves on to 0.9.4, which the review does not cover: the mark
    # (which 0.9.4 no longer accepts anyway) comes off, and stays off.
    Setup @() | Out-Null
    Check ((Hex (Live '3806686336')) -eq (Hex $cstMarked)) "marked on 0.9.3 once more"
    GameVersion "01-Dec-2026: 0.9.4 Build 261201 Public Release"
    $r = Setup @()
    Check ($r.Code -eq 0 -and (Hex (Live '3806686336')) -eq (Hex $cstAuthor) -and $null -eq (Kept '3806686336') -and $r.Out -match ('put back as their authors shipped them: Coordinated Strike Tool \(' + $cstRange + ', reviewed on game version 0\.9\.3 only\)')) "on 0.9.4: the author's file is back and named"
    $r = Setup @()
    Check ($r.Code -eq 0 -and (Hex (Live '3806686336')) -eq (Hex $cstAuthor) -and $null -eq (Kept '3806686336') -and $r.Out -match ($notMarked + "[^\r\n]*Coordinated Strike Tool \(" + $cstRange + ", reviewed on game version 0\.9\.3 only\)")) "on 0.9.4, run again: not marked, named with the reason"
    # Back from 0.9.3 to 0.8.7, where the author's own range admits the
    # game: the author's file goes back there too.
    GameVersion "23-Nov-2026: 0.9.3 Build 261130 Public Beta"
    Setup @() | Out-Null
    GameVersion "21-Oct-2026: 0.8.7 Build 261021 Public Release"
    $r = Setup @()
    Check ($r.Code -eq 0 -and (Hex (Live '3806686336')) -eq (Hex $cstAuthor) -and $null -eq (Kept '3806686336') -and $r.Out -notmatch ($notMarked + '[^\r\n]*Coordinated Strike Tool')) "back on 0.8.7: the author's file, which that game accepts, is back"
    # Marked, and the author's kept file lost: on 0.9.3 the mark stands; on
    # 0.9.4 it is named and left, with nothing to put back.
    GameVersion "23-Nov-2026: 0.9.3 Build 261130 Public Beta"
    Setup @() | Out-Null
    Remove-Item -LiteralPath (J $keep '3806686336._info.ini') -Force
    $r = Setup @()
    Check ($r.Code -eq 0 -and (Hex (Live '3806686336')) -eq (Hex $cstMarked) -and $r.Out -notmatch 'Left as marked before') "marked and its kept file lost, on 0.9.3: the mark stands"
    GameVersion "01-Dec-2026: 0.9.4 Build 261201 Public Release"
    $r = Setup @()
    Check ($r.Code -eq 0 -and (Hex (Live '3806686336')) -eq (Hex $cstMarked) -and $r.Out -match "Left as marked before, reviewed mod\(s\) on a game version or with a \.dll their review does not cover now, with no author's file kept to put back: Coordinated Strike Tool\r?\n") "marked and its kept file lost, on 0.9.4: named and left as it is"
    Put (J $content '3806686336' '_info.ini') $cstAuthor
    GameVersion "21-Oct-2026: 0.8.7 Build 261021 Public Release"
    Setup @('-RestoreModFiles') | Out-Null
    $wrong = AllAsShipped
    Check (-not $wrong -and @(Get-ChildItem -LiteralPath $keep -File -ErrorAction SilentlyContinue).Count -eq 0) "after all that every mod file is as shipped again ($wrong)"

    # 8. The key helper fails: one warning, the rest of SETUP still runs.
    Put (J $pack 'sest-ui-keys.ps1') (Bytes "param([string]`$GameDir)`r`nthrow 'simulated failure'`r`n")
    Put $settings (Bytes "[General]`r`nX=1`r`n[LoadOrder]`r`nNumberOfModFiles=1`r`nMod1Directory=9000001,True`r`n")
    $r = Setup @()
    Check ($r.Code -eq 0 -and $r.Out -match "\[!!\]   Contact Log's keys were not changed: simulated failure" -and $r.Out -match 'read the 1 \[!!\] warning') "a failing key helper is one warning, not a stop"
    Check ((Text ([IO.File]::ReadAllBytes($settings))) -match 'Mod1Directory=3812461539,True') "and the mod order is still written"

    # 9. No helper beside SETUP, or no Contact Log: step 4 is skipped quietly.
    Remove-Item -LiteralPath (J $pack 'sest-ui-keys.ps1') -Force
    $r = Setup @()
    Check ($r.Code -eq 0 -and $r.Out -notmatch 'Contact Log' -and $r.Out -match 'All done') "no sest-ui-keys.ps1: nothing said, no warning"
    Put (J $pack 'sest-ui-keys.ps1') ([IO.File]::ReadAllBytes((J $src 'sest-ui-keys.ps1')))
    Remove-Item -LiteralPath (J $game 'BepInEx' 'config') -Recurse -Force
    $r = Setup @()
    Check ($r.Code -eq 0 -and $r.Out -notmatch 'Contact Log' -and -not (Test-Path -LiteralPath (J $game 'BepInEx' 'config'))) "no Contact Log settings: nothing said, nothing created"
    Setup @('-RestoreModFiles') | Out-Null

    # 10. A mod file SETUP cannot read: one warning for that mod; the other
    # mods are still checked and the mod order is still written.
    $hp = J $content '9000203' '_info.ini'
    $hpInfo = ($mods | Where-Object { $_.Id -eq '9000203' }).Info
    Remove-Item -LiteralPath $hp -Force
    New-Item -ItemType Directory -Path $hp | Out-Null
    Put $settings (Bytes "[General]`r`nX=1`r`n[LoadOrder]`r`nNumberOfModFiles=1`r`nMod1Directory=9000001,True`r`n")
    $r = Setup @()
    Check ($r.Code -eq 0 -and $r.Out -match '\[!!\]   Could not check or mark Huge Patch: ' -and $r.Out -match 'read the 1 \[!!\] warning' -and $r.Out -match '\[done\] 6 mod\(s\) made for an older game version marked compatible' -and $r.Out -match 'but reviewed, so marked compatible with 0\.8\.7: THE REDFOR MOD') "a mod file that cannot be read is one warning; the other older mods and REDFOR are still marked"
    Check ((Text ([IO.File]::ReadAllBytes($settings))) -match 'Mod1Directory=3812461539,True') "and the mod order is still written"
    # 10b. Run again with that file still unreadable: nothing is left to
    # mark, and the [ok] line does not speak for the mod it warns about.
    $r = Setup @()
    Check ($r.Code -eq 0 -and $r.Out -match '\[ok\]   7 mod\(s\) already marked compatible with 0\.8\.7; no other mod that SETUP can change is made for an older game version \(not counting the 1 with a \[!!\] warning below\)\r?\n' -and @([regex]::Matches($r.Out, '(?m)^  \[!!\]')).Count -eq 1 -and $r.Out -match '\[!!\]   Could not check or mark Huge Patch: ' -and $r.Out -match 'read the 1 \[!!\] warning') "run again with that file unreadable: the [ok] line leaves out the mod it warns about, and it is still one warning"

    # 11. -RestoreModFiles stopped part-way, after putting files back, does
    # not say that nothing was changed.
    Put (J $keep '9000203._info.ini') $hpInfo
    $order = @(Get-ChildItem -LiteralPath $keep -Filter '*._info.ini' -File | ForEach-Object { $_.Name })
    $r = Setup @('-RestoreModFiles')
    Check ($order[-1] -eq '9000203._info.ini' -and $r.Code -ne 0 -and $r.Out -match 'Some changes above were already made' -and $r.Out -notmatch 'Nothing was changed' -and (Hex (Live '9000001')) -eq (Hex ($mods | Where-Object { $_.Id -eq '9000001' }).Info)) "-RestoreModFiles stopped by a file it cannot read, after putting others back, says changes were made"
    Remove-Item -LiteralPath $hp -Recurse -Force
    Put $hp $hpInfo
    $r = Setup @('-RestoreModFiles')
    $wrong = AllAsShipped
    Check ($r.Code -eq 0 -and -not $wrong -and @(Get-ChildItem -LiteralPath $keep -File).Count -eq 0) "run again, it finishes: every file as shipped, nothing kept ($wrong)"

    # 12. -KeepDir (the administrator relaunch passes the player's own): the
    # authors' files are kept there, and -RestoreModFiles takes them back.
    $alt = J $root 'player' 'compat-originals'
    $r = Setup @('-KeepDir', $alt)
    Check ($r.Code -eq 0 -and @(Get-ChildItem -LiteralPath $alt -File).Count -eq 8 -and @(Get-ChildItem -LiteralPath $keep -File -ErrorAction SilentlyContinue).Count -eq 0 -and (Hex ([IO.File]::ReadAllBytes((J $alt '9000001._info.ini')))) -eq (Hex ($mods | Where-Object { $_.Id -eq '9000001' }).Info)) "-KeepDir: the authors' files are kept in that folder, none in the default one"
    $r = Setup @('-RestoreModFiles', '-KeepDir', $alt)
    $wrong = AllAsShipped
    Check ($r.Code -eq 0 -and -not $wrong -and @(Get-ChildItem -LiteralPath $alt -File).Count -eq 0 -and $r.Out -match '\[done\] 8 mod file\(s\) put back') "-RestoreModFiles -KeepDir puts them back from that folder ($wrong)"
    Check ([IO.File]::ReadAllText((J $src 'sest-setup.ps1')).Contains("'-KeepDir', ('" + '"' + "' + `$kd + '" + '"' + "')")) "the administrator relaunch passes -KeepDir"
    # 12b. A relative -KeepDir is read once, against the folder PowerShell
    # is in (here not .NET's current folder), and the administrator relaunch,
    # which starts in another folder, is passed it as that full path.
    $prompt = J $root 'prompt'
    New-Item -ItemType Directory -Force -Path $prompt | Out-Null
    $rel = J 'kept' 'compat-originals'
    $full = J $prompt $rel
    $r = SetupAt $prompt ("-KeepDir '" + $rel + "'") ''
    Check ($r.Code -eq 0 -and $r.Out -match 'All done' -and @(Get-ChildItem -LiteralPath $full -File -ErrorAction SilentlyContinue).Count -eq 8 -and -not (Test-Path -LiteralPath (J $root 'kept')) -and @(Get-ChildItem -LiteralPath $keep -File -ErrorAction SilentlyContinue).Count -eq 0) "a relative -KeepDir keeps the authors' files under the folder PowerShell is in, not .NET's current folder"
    $r = SetupAt $prompt ("-RestoreModFiles -KeepDir '" + $rel + "'") ''
    $wrong = AllAsShipped
    Check ($r.Code -eq 0 -and -not $wrong -and @(Get-ChildItem -LiteralPath $full -File).Count -eq 0 -and $r.Out -match '\[done\] 8 mod file\(s\) put back') "-RestoreModFiles with the same relative -KeepDir puts them back from there ($wrong)"
    # The relaunch: no preloader, a game folder SETUP may not write, and
    # Start-Process stood in for by one that records what it is passed.
    $argFile = J $root 'relaunch-args.txt'
    $stub = "`$env:SEST_FORCE_NOADMIN = '1'; function global:Start-Process { param([string]`$FilePath, [string[]]`$ArgumentList, [string]`$Verb, [switch]`$Wait, [switch]`$PassThru) [IO.File]::WriteAllText('" + $argFile + "', (`$ArgumentList -join ' ')); [pscustomobject]@{ ExitCode = 0 } }; "
    Rename-Item -LiteralPath (J $game 'winhttp.dll') -NewName 'winhttp.dll.off'
    Rename-Item -LiteralPath (J $game 'BepInEx') -NewName 'BepInEx.off'
    try { $r = SetupAt $prompt ("-KeepDir '" + $rel + "'") $stub }
    finally {
        Rename-Item -LiteralPath (J $game 'winhttp.dll.off') -NewName 'winhttp.dll'
        Rename-Item -LiteralPath (J $game 'BepInEx.off') -NewName 'BepInEx'
    }
    $passed = ''; if (Test-Path -LiteralPath $argFile) { $passed = [IO.File]::ReadAllText($argFile) }
    Check ($r.Code -eq 0 -and $r.Out -match 'Finished in the administrator window' -and $passed.Contains('-KeepDir "' + $full + '"') -and @(Get-ChildItem -LiteralPath $full -File).Count -eq 0) "the administrator relaunch is passed a relative -KeepDir as that full path ($passed)"
    # 12c. Started with PowerShell at Env: (not a folder), a relative
    # -KeepDir is still read against the folder PowerShell was last in.
    $r = SetupAt $prompt ("-KeepDir '" + $rel + "'") '' 'Set-Location Env:; '
    Check ($r.Code -eq 0 -and $r.Out -match 'All done' -and @(Get-ChildItem -LiteralPath $full -File -ErrorAction SilentlyContinue).Count -eq 8 -and -not (Test-Path -LiteralPath (J $root 'kept')) -and @(Get-ChildItem -LiteralPath $keep -File -ErrorAction SilentlyContinue).Count -eq 0) "started at Env:, a relative -KeepDir keeps the authors' files under the folder PowerShell was in"
    $r = SetupAt $prompt ("-RestoreModFiles -KeepDir '" + $rel + "'") '' 'Set-Location Env:; '
    $wrong = AllAsShipped
    Check ($r.Code -eq 0 -and -not $wrong -and @(Get-ChildItem -LiteralPath $full -File).Count -eq 0 -and $r.Out -match '\[done\] 8 mod file\(s\) put back') "started at Env:, -RestoreModFiles with that relative -KeepDir puts them back from there ($wrong)"
    # 12d. A -KeepDir that is not a folder path stops SETUP before it
    # changes anything (run in the temp root, where a SETUP that took it for
    # a relative folder would put it).
    $r = SetupAt $root "-KeepDir 'Env:\SEST_KEEP_TEST'" ''
    $wrong = AllAsShipped
    Check ($r.Code -ne 0 -and $r.Out -match "STOPPED: -KeepDir Env:\\SEST_KEEP_TEST is not a folder SETUP can use: it is a path in PowerShell's Environment provider, not a folder" -and $r.Out -match 'Nothing was changed' -and -not $wrong -and -not (Test-Path -LiteralPath (J $root 'SEST_KEEP_TEST'))) "a -KeepDir in another PowerShell provider stops SETUP, nothing changed ($wrong)"
    # 12e. A -KeepDir SETUP cannot write to (here a file): each older mod
    # and REDFOR is one warning, no file changes, and the [ok] line does not
    # speak for the mods it warns about.
    $blocker = J $root 'blocker'
    Put $blocker (Bytes 'x')
    $r = Setup @('-KeepDir', $blocker)
    $wrong = AllAsShipped
    Check ($r.Code -eq 0 -and -not $wrong -and @(Get-ChildItem -LiteralPath $keep -File -ErrorAction SilentlyContinue).Count -eq 0 -and $r.Out -match '\[ok\]   no mod that SETUP can change is made for an older game version \(not counting the 8 with a \[!!\] warning below\)\r?\n' -and @([regex]::Matches($r.Out, '\[!!\]   Could not check or mark ')).Count -eq 8 -and @([regex]::Matches($r.Out, '(?m)^  \[!!\]')).Count -eq 8 -and $r.Out -match 'Could not check or mark THE REDFOR MOD: ' -and $r.Out -match 'read the 8 \[!!\] warning') "a -KeepDir SETUP cannot write: eight warnings, no file changed, the [ok] line leaves those eight out ($wrong)"
    Remove-Item -LiteralPath $blocker -Force

    # 13. Contact Log downloaded but no settings file yet: one note, not a
    # warning, and nothing created.
    Put (J $content '3819427362' 'ContactLog.dll') (Bytes 'MZ')
    $r = Setup @()
    Check ($r.Code -eq 0 -and $r.Out -match "\[note\] Contact Log has no settings file yet\. Start Sea Power once with it, quit, then run SETUP again to free its default F6 \(Topographic Map's F6\) and F8 \(Coordinated Strike Tool's F8 planner\)\." -and $r.Out -match 'All done' -and -not (Test-Path -LiteralPath (J $game 'BepInEx' 'config'))) "Contact Log downloaded with no settings file: one note, no warning, nothing created"
    Remove-Item -LiteralPath (J $content '3819427362') -Recurse -Force
    Setup @('-RestoreModFiles') | Out-Null

    # 14. Step 1's game build check (sest-profile.ps1). The stand-in game
    # has no Seapower-Scripts.dll until here: every run above named the
    # build as not identified, with no warning.
    $scriptsDll = J $game 'Sea Power_Data' 'Managed' 'Seapower-Scripts.dll'
    $profileTool = J $src 'sest-profile.ps1'
    $toolText = [IO.File]::ReadAllText($profileTool)
    Check ($toolText.Contains("'eab2297ba92c6013958bdb2cf16d5794a4731330818ce353f89dc2241e16a3bd'") -and $toolText.Contains("'3005bc6d4221a921008778a18dec06515d98c63d3afb6a3a2835b985ab2e7d62'")) "sest-profile.ps1 knows the stable Build 261021 and beta Build 261026 Seapower-Scripts.dll hashes"
    Check ($toolText.Contains("[string]`$ReleaseSha256 = 'd3efd98fa563a48c669ce1d2cf83ca87998fd3721abed48df32f62bf8d25a928'")) "sest-profile.ps1 knows the Sea Power 0.9.3 Build 261130 Seapower-Scripts.dll hash"
    Check ($toolText -notmatch '(?m)^\s*exit\b') "sest-profile.ps1 never exits with a code of its own"
    function BuildCheck([string[]]$more) {
        $a = @('-NoProfile', '-NonInteractive', '-ExecutionPolicy', 'Bypass', '-File', $profileTool, '-GameDir', $game, '-PassThru') + $more
        $o = (& $exe @a 2>&1 | Out-String) -replace ([string][char]27 + '\[[0-9;]*m'), ''
        return @{ Out = $o; Code = $LASTEXITCODE; Count = ([regex]::Match($o, '(\d+)\s*$')).Groups[1].Value }
    }
    Put $scriptsDll (Bytes 'stand-in Seapower-Scripts')
    $h = (Get-FileHash -LiteralPath $scriptsDll -Algorithm SHA256).Hash.ToLowerInvariant()
    # 14a. The known builds, the tool on its own (a stand-in file's hash
    # passed for the one under test).
    $r = BuildCheck @('-ReleaseSha256', $h)
    Check ($r.Code -eq 0 -and $r.Count -eq '0' -and $r.Out -match '\[ok\]   game code: Sea Power 0\.9\.3 Build 261130 public beta, the build SEST''s bundled R16 features were reviewed for' -and $r.Out -notmatch '261116|R15' -and $r.Out -match 'SETUP''s last step installs or updates them on this build, unless you switched them off\.' -and $r.Out -match 'SEST Runtime Fixes 1\.5\.0 and SEST UI Follow-up, matched to Build 261021, stay off on it under their own SHA-256 checks' -and $r.Out -notmatch 'can start, each only') "0.9.3 public beta hash: Build 261130, the build the bundled R16 features are for; Runtime Fixes 1.5.0 and UI Follow-up off; no warning"
    $r = BuildCheck @('-StableSha256', $h)
    Check ($r.Code -eq 0 -and $r.Count -eq '0' -and $r.Out -match '\[ok\]   game code: Sea Power 0\.8\.7 Build 261021, the build SEST Runtime Fixes 1\.5\.0 and SEST UI Follow-up are matched to' -and $r.Out -notmatch 'this pack targets' -and $r.Out -match 'SEST Runtime Fixes 1\.5\.0 and SEST UI Follow-up can start, each only if its own SHA-256 checks pass') "stable hash: Build 261021, the plugins may start under their own checks, no warning"
    $r = BuildCheck @('-CurrentBetaSha256', $h)
    Check ($r.Count -eq '0' -and $r.Out -match '0\.8\.7-261107 \(499675cd\.\.\.\)' -and $r.Out -match '9 November 2026' -and $r.Out -match 'R13' -and $r.Out -match 'R16, for the Sea Power 0\.9\.3 Build 261130 public beta only: SETUP installs none of them on this build' -and $r.Out -match 'puts the\s+normal SEST plugins back' -and $r.Out -notmatch 'SETUP installs them on this build') '0.8.7-261107 beta: named as the build R13 was for; the bundled R16 features are not installed there; no warning'
    $r = BuildCheck @('-PreviousBetaSha256', $h)
    Check ($r.Count -eq '0' -and $r.Out -match '7 November 2026' -and $r.Out -match 'R7') 'previous captured assembly: R7 profile retained'
    $r = BuildCheck @('-BetaSha256', $h)
    Check ($r.Code -eq 0 -and $r.Count -eq '0' -and $r.Out -match '\[note\] game code: Sea Power 0\.8\.7 Build 261026, a beta build of October 2026\.' -and $r.Out -notmatch 'This pack targets' -and $r.Out -match 'stay off under their SHA-256 checks' -and $r.Out -match 'Anchor Chain preloader finds no chainloader, so no Anchor Chain mod loads' -and $r.Out -match 'test candidate only; nothing installs it') "beta hash: Build 261026, plugins off under their SHA checks, no chainloader, the fork a test candidate, a note not a warning"
    $r = BuildCheck @()
    Check ($r.Code -eq 0 -and $r.Count -eq '0' -and $r.Out -match ('\[note\] game code: Seapower-Scripts\.dll SHA-256 ' + $h.Substring(0, 16) + '\.\.\. is not a file SEST''s own code plugins are matched to\.') -and $r.Out -match 'stay off on it\. The pack''s campaigns and data files do not depend on it\.' -and $r.Out -match 'SEST''s bundled R16 features are for the Sea Power 0\.9\.3 Build 261130 public beta file \(d3efd98f\.\.\.\) only; SETUP does not install them on this one\.' -and $r.Out -match 'The 0\.9\.3 Build 261116 public beta \(aae79728\.\.\., R15''s build\) and the 0\.9\.3 Build 261116 public release are different files from it\.' -and $r.Out -notmatch 'not recognised|data only|neither Build') "unknown hash: named by its first 16 digits as a file no SEST plugin is matched to, the bundled R16 features not for it, no warning"
    # The game's own changelog names the version, and the pack's _info.ini
    # (beside the script in a built pack, not in the source folder) what its
    # data is built for.
    $logWas = [IO.File]::ReadAllBytes((J $game 'changelog.txt'))
    GameVersion '11-Nov-2026: 0.9.0 Build 261111 Public Release'
    $r = BuildCheck @()
    Check ($r.Count -eq '0' -and $r.Out -match 'are matched to\. The game''s changelog says Sea Power 0\.9\.0 Build 261111\.' -and $r.Out -notmatch 'data files are built for') "unknown hash: the note gives the version the game's changelog names; no pack beside the source script, so no built-for line"
    Put (J $game 'changelog.txt') $logWas
    $packTool = J $pack 'sest-profile.ps1'
    $packInfoWas = $null; if (Test-Path -LiteralPath (J $pack '_info.ini')) { $packInfoWas = [IO.File]::ReadAllBytes((J $pack '_info.ini')) }
    Put (J $pack '_info.ini') (Bytes "[Language_en]`r`nName=SEST`r`n[Compatibility]`r`nApproximateVersion=0.9.0`r`n")
    $o = (& $exe -NoProfile -NonInteractive -ExecutionPolicy Bypass -File $packTool -GameDir $game -PassThru 2>&1 | Out-String) -replace ([string][char]27 + '\[[0-9;]*m'), ''
    Check ($o -match 'do not depend on it\. The pack''s data files are built for Sea Power 0\.9\.0\.') "unknown hash, run from a pack: the note says which game version the pack's data is built for"
    if ($null -ne $packInfoWas) { Put (J $pack '_info.ini') $packInfoWas } else { Remove-Item -LiteralPath (J $pack '_info.ini') -Force }
    # 14b. SETUP on that unknown build: a note, no warning, the order written.
    Put $settings (Bytes "[General]`r`nX=1`r`n[LoadOrder]`r`nNumberOfModFiles=1`r`nMod1Directory=9000001,True`r`n")
    $r = Setup @()
    Check ($r.Code -eq 0 -and $r.Out -match 'All done' -and $r.Out -match '\[note\] game code: Seapower-Scripts\.dll SHA-256' -and (Text ([IO.File]::ReadAllBytes($settings))) -match 'Mod1Directory=3812461539,True') "SETUP on an unknown build: one note, no warning, the mod order written"
    # 14c. The discontinued PR #53 plugin: one warning that names the file
    # to delete, left in place, and SETUP still writes the mod order.
    $old53 = J $game 'BepInEx' 'plugins' 'SEST.BetaAnchorBootstrap.dll'
    Put $old53 (Bytes 'MZ')
    Put $settings (Bytes "[General]`r`nX=1`r`n[LoadOrder]`r`nNumberOfModFiles=1`r`nMod1Directory=9000001,True`r`n")
    $r = Setup @()
    Check ($r.Code -eq 0 -and $r.Out -match '\[!!\]   SEST\.BetaAnchorBootstrap\.dll, the discontinued PR #53 beta test plugin, is installed' -and $r.Out -match ('Close the game and delete ' + [regex]::Escape($old53)) -and $r.Out -match 'read the 1 \[!!\] warning' -and $r.Out -notmatch 'STOPPED' -and (Test-Path -LiteralPath $old53) -and (Text ([IO.File]::ReadAllBytes($settings))) -match 'Mod1Directory=3812461539,True') "the PR #53 DLL is one warning naming its removal, not a stop; left alone; the mod order written"
    Remove-Item -LiteralPath $old53 -Force
    $safeBoot = J $game 'BepInEx' 'plugins' 'SEST.BetaSafeBootstrap.dll'
    Put $safeBoot (Bytes 'MZ')
    $r = Setup @()
    Check ($r.Code -eq 0 -and $r.Out -match 'All done' -and $r.Out -match '\[note\] SEST\.BetaSafeBootstrap\.dll, the beta Anchor Chain test bootstrap, is installed') "the inert beta test bootstrap is a note, not a warning"
    Remove-Item -LiteralPath $safeBoot -Force
    # 14d. The last launch, from BepInEx\LogOutput.log.
    $bepLog = J $game 'BepInEx' 'LogOutput.log'
    $started = "[Info   :   BepInEx] Loading [AnchorChain Preloader 1.0.0]`r`n[Info   :AnchorChain Preloader] AnchorChain Preloader started!`r`n"
    $loaded = "[Info   :AnchorChain Preloader] Loaded assembly AnchorChain, Version=1.1.0.0, Culture=neutral, PublicKeyToken=null`r`n[Info   :AnchorChain] Loaded assembly SEST.RuntimeFixes, Version=0.0.0.0, Culture=neutral, PublicKeyToken=null`r`n"
    Put $bepLog (Bytes ($started + "[Error  :AnchorChain Preloader] Could not find AnchorChain chainloader`r`n[Message:   BepInEx] Chainloader startup complete`r`n"))
    Put $settings (Bytes "[General]`r`nX=1`r`n[LoadOrder]`r`nNumberOfModFiles=1`r`nMod1Directory=9000001,True`r`n")
    $r = Setup @()
    Check ($r.Code -eq 0 -and $r.Out -match "\[!!\]   The code mods did not load at the last launch: BepInEx\\LogOutput\.log says 'Could not find AnchorChain chainloader'\." -and $r.Out -match 'read the 1 \[!!\] warning' -and (Text ([IO.File]::ReadAllBytes($settings))) -match 'Mod1Directory=3812461539,True') "a last launch with 'Could not find AnchorChain chainloader' is one warning; the mod order written"
    Put $bepLog (Bytes ($started + "[Message:   BepInEx] Chainloader startup complete`r`n"))
    $r = Setup @()
    Check ($r.Code -eq 0 -and $r.Out -match '\[!!\]   The code mods did not load at the last launch: BepInEx\\LogOutput\.log says the Anchor Chain preloader started but never loaded Anchor Chain\.' -and $r.Out -match 'read the 1 \[!!\] warning') "a last launch with no 'Loaded assembly AnchorChain' after the preloader started is one warning"
    Put $bepLog (Bytes ($started + "[Error  :AnchorChain Preloader] Could not find AnchorChain chainloader`r`n" + $started + $loaded))
    $r = Setup @()
    Check ($r.Code -eq 0 -and $r.Out -match 'All done' -and $r.Out -notmatch 'did not load at the last launch') "a log whose last run loaded Anchor Chain: no warning"
    Put $bepLog (Bytes ($started + "[Error  :AnchorChain Preloader] Could not find AnchorChain chainloader`r`n"))
    $r = BuildCheck @('-BetaSha256', $h)
    Check ($r.Count -eq '1' -and $r.Out -match 'This is known on the beta Build 261026') "on the beta the last-launch warning says it is known there, and counts one"
    $r = BuildCheck @('-StableSha256', $h)
    Check ($r.Count -eq '1' -and $r.Out -match 'reinstall the preloader from Anchor Chain''s Workshop page') "on Build 261021 the last-launch warning still advises reinstalling the preloader"
    $r = BuildCheck @()
    Check ($r.Count -eq '1' -and $r.Out -match 'SEST has no record of Anchor Chain loading on this game build' -and $r.Out -match 'campaigns and data files play without it' -and $r.Out -notmatch 'reinstall the preloader') "on a file no SEST plugin is matched to the last-launch warning says what is known and does not send the player to reinstall"
    $r = BuildCheck @('-CurrentBetaSha256', $h)
    Check ($r.Count -eq '1' -and $r.Out -match 'now for the Sea Power 0\.9\.3 Build 261130 public beta only, do not start it here' -and $r.Out -notmatch 'installs the bundled') "on the 0.8.7-261107 beta the last-launch warning says the bundled features no longer start Anchor Chain there"
    # 14e. SEST's bundled loader (SEST.BetaSafeBootstrap.dll, its log lines
    # as integration\beta-anchorchain\SEST.BetaSafeBootstrap.cs writes them).
    # On 0.9.3 Anchor Chain's own preloader always finds no chainloader; the
    # bootstrap waits for the Workshop folders and starts Anchor Chain itself.
    $notFound = "[Error  :AnchorChain Preloader] Could not find AnchorChain chainloader`r`n"
    $boot = "[Info   :   BepInEx] Loading [SEST Beta Safe Anchor Chain 0.7.0]`r`n[Info   :SEST Beta Safe Anchor Chain] Sea Power 0.9.3-261130 verified (d3efd98f). Startup probe only until explicit enable.flag is present.`r`n"
    $readyOff = "[Info   :SEST Beta Safe Anchor Chain] BETA SAFE BOOTSTRAP READY; enable=False roots=3 workshopRegistered=True`r`n"
    $readyOn = "[Info   :SEST Beta Safe Anchor Chain] BETA SAFE BOOTSTRAP READY; enable=True roots=3 workshopRegistered=True`r`n[Info   :SEST Beta Safe Anchor Chain] Starting bounded Anchor Chain 1.1.0 fork once.`r`n"
    $chained = "[Info   :AnchorChain] Loaded assembly SEST.RuntimeFixes, Version=0.0.0.0, Culture=neutral, PublicKeyToken=null`r`n[Info   :AnchorChain] Loaded AnchorChain V1.1.0!`r`n"
    $chainedOnly = "[Info   :AnchorChain] Loaded assembly SEST.RuntimeFixes, Version=0.0.0.0, Culture=neutral, PublicKeyToken=null`r`n"
    $returned = "[Info   :SEST Beta Safe Anchor Chain] Bounded Anchor Chain loader returned to bootstrap.`r`n"
    # Staged, not yet switched on (the menu probe): one warning that says
    # SEST's loader starts Anchor Chain once SETUP has switched it on.
    Put $bepLog (Bytes ($started + $notFound + $boot + $readyOff))
    $r = BuildCheck @('-ReleaseSha256', $h)
    Check ($r.Count -eq '1' -and $r.Out -match "BepInEx\\LogOutput\.log says 'Could not find AnchorChain chainloader'" -and $r.Out -match 'SEST''s bundled loader is installed but was not switched on at that launch' -and $r.Out -notmatch '\[ok\]   last launch') "on 0.9.3 with SEST's loader not switched on (enable=False), the preloader's line is one warning that says the loader was installed but off"
    # No SEST bootstrap line at all on 0.9.3: SEST's loader is not installed yet.
    Put $bepLog (Bytes ($started + $notFound))
    $r = BuildCheck @('-ReleaseSha256', $h)
    Check ($r.Count -eq '1' -and $r.Out -match 'once SETUP''s last step has installed and switched on the bundled features' -and $r.Out -notmatch '\[ok\]   last launch') "on 0.9.3 with no SEST loader in the log: one warning that says SETUP's last step installs it"
    # The loader timed out, or stopped before it started: its own reason.
    Put $bepLog (Bytes ($started + $notFound + $boot + "[Warning:SEST Beta Safe Anchor Chain] Safe bootstrap never observed a stable, registered Workshop directory. Not loading any plugin.`r`n"))
    $r = BuildCheck @('-ReleaseSha256', $h)
    Check ($r.Count -eq '1' -and $r.Out -match 'gave up after 60 seconds' -and $r.Out -notmatch 'once SETUP''s last step has installed') "on 0.9.3, the loader's 60-second limit: one warning naming it, not 'not switched on'"
    Put $bepLog (Bytes ($started + $notFound + "[Error  :SEST Beta Safe Anchor Chain] Beta safe loader failed closed during probe setup: System.IO.IOException: simulated`r`n"))
    $r = BuildCheck @('-ReleaseSha256', $h)
    Check ($r.Count -eq '1' -and $r.Out -match 'SEST''s bundled loader stopped before it started' -and $r.Out -notmatch 'once SETUP''s last step has installed') "on 0.9.3, a probe-setup failure: one warning naming the loader's own line"
    # Switched on and run to the end: one [ok], no warning, on any build.
    Put $bepLog (Bytes ($started + $notFound + $boot + $readyOn + $chained + $returned + "[Message:   BepInEx] Chainloader startup complete`r`n"))
    $r = BuildCheck @('-ReleaseSha256', $h)
    Check ($r.Code -eq 0 -and $r.Count -eq '0' -and $r.Out -match '\[ok\]   last launch: SEST''s bundled loader started Anchor Chain and ran its mod loading to the end \(BepInEx\\LogOutput\.log\)\.' -and $r.Out -match "Before it, the log says 'Could not find AnchorChain chainloader': that is Anchor Chain's own preloader" -and $r.Out -notmatch 'did not load at the last launch') "on 0.9.3, SEST's bundled loader returned after the preloader found no chainloader: one [ok], no warning"
    $r = BuildCheck @()
    Check ($r.Count -eq '0' -and $r.Out -match '\[ok\]   last launch: SEST''s bundled loader started Anchor Chain' -and $r.Out -notmatch 'SEST has no record of Anchor Chain loading') "the bounded loader's [ok] does not depend on the game build"
    Put $settings (Bytes "[General]`r`nX=1`r`n[LoadOrder]`r`nNumberOfModFiles=1`r`nMod1Directory=9000001,True`r`n")
    $r = Setup @()
    Check ($r.Code -eq 0 -and $r.Out -match 'All done' -and $r.Out -match '\[ok\]   last launch: SEST''s bundled loader started Anchor Chain' -and $r.Out -notmatch 'did not load at the last launch') "SETUP with that log: the [ok] line, no warning, All done"
    # With no preloader line at all, the loader's run is still the one [ok].
    Put $bepLog (Bytes ($boot + $readyOn + $chained + $returned))
    $r = BuildCheck @('-ReleaseSha256', $h)
    Check ($r.Count -eq '0' -and $r.Out -match '\[ok\]   last launch: SEST''s bundled loader started Anchor Chain' -and $r.Out -notmatch 'Before it, the log says') "SEST's loader with no preloader line: one [ok] and nothing about the preloader"
    # Failed closed: one warning that points to the loader's own reason.
    Put $bepLog (Bytes ($started + $notFound + $boot + $readyOn + "[Error  :SEST Beta Safe Anchor Chain] Bounded loader failed closed: System.InvalidOperationException: simulated`r`n"))
    $r = BuildCheck @('-ReleaseSha256', $h)
    Check ($r.Count -eq '1' -and $r.Out -match 'did not load at the last launch' -and $r.Out -match "SEST's bundled loader then stopped too: the log's 'Bounded loader failed closed' line gives the reason" -and $r.Out -notmatch '\[ok\]   last launch' -and $r.Out -notmatch 'once SETUP''s last step has switched') "SEST's loader failed closed: one warning naming its own reason, no [ok]"
    # Returned, but Anchor Chain stopped inside (no 'Loaded AnchorChain V' or
    # an abort line): one warning, not the [ok].
    Put $bepLog (Bytes ($started + $notFound + $boot + $readyOn + $chainedOnly + "[Error  :AnchorChain] Anchor Chain loader aborted safely: System.IO.IOException: simulated`r`n" + $returned))
    $r = BuildCheck @('-ReleaseSha256', $h)
    Check ($r.Count -eq '1' -and $r.Out -match 'Anchor Chain stopped before it finished loading its mods' -and $r.Out -notmatch '\[ok\]   last launch') "SEST's loader returned after Anchor Chain aborted: one warning, no [ok]"
    Put $bepLog (Bytes ($boot + $readyOn + $chained + "[Error  :AnchorChain] Aborting chainload: bounded progress budget exhausted.`r`n" + $returned))
    $r = BuildCheck @('-ReleaseSha256', $h)
    Check ($r.Count -eq '1' -and $r.Out -match 'Anchor Chain stopped before it finished loading its mods' -and $r.Out -notmatch '\[ok\]   last launch') "an 'Aborting chainload' line after Anchor Chain's completion line still warns"
    # Switched on but never back from Anchor Chain (the game closed while
    # starting): one warning.
    Put $bepLog (Bytes ($started + $notFound + $boot + $readyOn + $chained))
    $r = BuildCheck @('-ReleaseSha256', $h)
    Check ($r.Count -eq '1' -and $r.Out -match 'SEST''s bundled loader was on but never got back from Anchor Chain' -and $r.Out -notmatch '\[ok\]   last launch') "SEST's loader on but never returned: one warning, no [ok]"
    # The loader's run counts only in the launch the last preloader start
    # belongs to.
    Put $bepLog (Bytes ($started + $notFound + $boot + $readyOn + $chained + $returned + $started + $notFound))
    $r = BuildCheck @('-ReleaseSha256', $h)
    Check ($r.Count -eq '1' -and $r.Out -match 'did not load at the last launch' -and $r.Out -notmatch '\[ok\]   last launch') "a bounded run before the last preloader start does not speak for the last launch"
    Remove-Item -LiteralPath $bepLog -Force
    # 14f. A failing build check is one warning, not a stop; with none
    # beside SETUP nothing is said.
    Put (J $pack 'sest-profile.ps1') (Bytes "param([string]`$GameDir, [switch]`$PassThru)`r`nthrow 'simulated failure'`r`n")
    Put $settings (Bytes "[General]`r`nX=1`r`n[LoadOrder]`r`nNumberOfModFiles=1`r`nMod1Directory=9000001,True`r`n")
    $r = Setup @()
    Check ($r.Code -eq 0 -and $r.Out -match '\[!!\]   Could not check the game build: simulated failure' -and $r.Out -match 'read the 1 \[!!\] warning' -and (Text ([IO.File]::ReadAllBytes($settings))) -match 'Mod1Directory=3812461539,True') "a failing build check is one warning; the mod order still written"
    Remove-Item -LiteralPath (J $pack 'sest-profile.ps1') -Force
    $r = Setup @()
    Check ($r.Code -eq 0 -and $r.Out -match 'All done' -and $r.Out -notmatch 'game code|game build') "no sest-profile.ps1: nothing said, no warning"
    Put (J $pack 'sest-profile.ps1') ([IO.File]::ReadAllBytes($profileTool))
    # 15. The beta feature step (sest-workshop-features.ps1, a stand-in
    # here that logs each call): normal SETUP hands it the resolved game and
    # invoking-player paths (kept through an elevated relaunch) and counts
    # the warnings it returns; anything it throws is one warning and SETUP
    # still finishes; -BetaFeatures Off and Remove run only it; On clears the
    # choice first and then runs the normal SETUP.
    $env:SEST_FEATURE_TEST = J $root 'feature-calls.txt'
    $featureStub = @'
param([string]$GameRoot,[string]$WorkshopContentRoot,[string]$PlayerDataRoot,[string]$AppDataRoot,[string]$Action='Setup',[switch]$PassThru)
Add-Content -LiteralPath $env:SEST_FEATURE_TEST -Value (@($Action,[string][bool]$PassThru,$GameRoot,$WorkshopContentRoot,$PlayerDataRoot,$AppDataRoot) -join '|')
if ($env:SEST_FEATURE_MODE -eq 'throw') { throw 'simulated feature refusal' }
if ($PassThru) { if ($env:SEST_FEATURE_MODE -eq 'warn') { Write-Host '  [!!]   simulated feature warning'; 1 } else { 0 } }
'@
    Put (J $pack 'sest-workshop-features.ps1') (Bytes $featureStub)
    function FeatureCalls {
        if (-not (Test-Path -LiteralPath $env:SEST_FEATURE_TEST)) { return ,@() }
        $c = @(Get-Content -LiteralPath $env:SEST_FEATURE_TEST | ForEach-Object { ,($_ -split '\|') })
        Remove-Item -LiteralPath $env:SEST_FEATURE_TEST
        return ,$c
    }
    $r = Setup @()
    $calls = FeatureCalls
    Check ($r.Code -eq 0 -and $r.Out -match 'All done' -and $calls.Count -eq 1 -and $calls[0][0] -eq 'Setup' -and $calls[0][1] -eq 'True' -and $calls[0][2] -eq $game -and $calls[0][3] -eq $content) 'normal SETUP routes to the bundled feature installer with the discovered Steam paths, counting its warnings'
    Check ($calls.Count -eq 1 -and $calls[0][4] -eq (Split-Path -Parent $settings) -and $calls[0][5] -notlike ($game+'*')) 'feature setup receives the invoking player settings and external cache paths'
    $env:SEST_FEATURE_MODE = 'warn'
    $r = Setup @()
    Check ($r.Code -eq 0 -and $r.Out -match 'simulated feature warning' -and $r.Out -match 'read the 1 \[!!\] warning') 'a warning from the feature step is counted in SETUP''s total'
    $env:SEST_FEATURE_MODE = 'throw'
    $r = Setup @()
    Check ($r.Code -eq 0 -and $r.Out -match '\[!!\]   SEST beta features were not installed or updated: simulated feature refusal' -and $r.Out -match 'read the 1 \[!!\] warning' -and $r.Out -notmatch 'STOPPED' -and $r.Out -notmatch 'Unexpected error' -and (Text ([IO.File]::ReadAllBytes($settings))) -match 'Mod1Directory=3812461539,True') 'a feature step that throws is one warning; SETUP still finishes with the mod order written'
    Remove-Item -Path 'Env:SEST_FEATURE_MODE'
    [void](FeatureCalls)
    Put $settings (Bytes "[General]`r`nX=1`r`n[LoadOrder]`r`nNumberOfModFiles=1`r`nMod1Directory=9000001,True`r`n")
    $settingsBefore = Hex ([IO.File]::ReadAllBytes($settings))
    $r = Setup @('-BetaFeatures', 'Off')
    $calls = FeatureCalls
    Check ($r.Code -eq 0 -and $calls.Count -eq 1 -and $calls[0][0] -eq 'Disable' -and $calls[0][1] -eq 'False' -and $calls[0][2] -eq $game -and (Hex ([IO.File]::ReadAllBytes($settings))) -eq $settingsBefore -and $r.Out -notmatch 'mod order set') '-BetaFeatures Off runs only the feature step''s Disable; the mod order is left alone'
    $r = Setup @('-BetaFeatures', 'remove')
    $calls = FeatureCalls
    Check ($r.Code -eq 0 -and $calls.Count -eq 1 -and $calls[0][0] -eq 'Restore' -and (Hex ([IO.File]::ReadAllBytes($settings))) -eq $settingsBefore) '-BetaFeatures Remove runs only the feature step''s Restore'
    $r = Setup @('-BetaFeatures', 'On')
    $calls = FeatureCalls
    Check ($r.Code -eq 0 -and $r.Out -match 'All done' -and $calls.Count -eq 2 -and $calls[0][0] -eq 'Enable' -and $calls[1][0] -eq 'Setup' -and $calls[1][1] -eq 'True' -and (Text ([IO.File]::ReadAllBytes($settings))) -match 'Mod1Directory=3812461539,True') '-BetaFeatures On clears the choice, then runs the normal SETUP and its feature step'
    $r = Setup @('-BetaFeatures', 'Sideways')
    Check ($r.Code -eq 1 -and $r.Out -match 'STOPPED: -BetaFeatures Sideways is not Off, Remove or On' -and (FeatureCalls).Count -eq 0) 'an unknown -BetaFeatures value stops before anything runs'
    $env:SEST_FEATURE_MODE = 'throw'
    $r = Setup @('-BetaFeatures', 'Off')
    Check ($r.Code -eq 1 -and $r.Out -match 'STOPPED: SEST beta features: simulated feature refusal') 'a failing -BetaFeatures Off says so and stops'
    Remove-Item -Path 'Env:SEST_FEATURE_MODE'
    [void](FeatureCalls)
    Remove-Item -LiteralPath (J $pack 'sest-workshop-features.ps1')
    Remove-Item -Path 'Env:SEST_FEATURE_TEST'
    # The three launchers at the pack root, and the names the feature step
    # tells players to run.
    $featureText = [IO.File]::ReadAllText((J $src 'sest-workshop-features.ps1'))
    foreach ($pair in @(@('SEST beta features - turn off.cmd', 'Off'), @('SEST beta features - remove.cmd', 'Remove'), @('SEST beta features - turn on.cmd', 'On'))) {
        $launcher = J $src $pair[0]
        $t = ''; if (Test-Path -LiteralPath $launcher) { $t = [IO.File]::ReadAllText($launcher) }
        Check ($t -match ('"%~dp0sest-setup\.ps1" -FromCmd -BetaFeatures ' + $pair[1] + '\r\n')) ($pair[0] + ' runs SETUP with -BetaFeatures ' + $pair[1])
    }
    Check ($featureText.Contains('"SEST beta features - turn on.cmd"') -and $featureText.Contains('"SEST beta features - remove.cmd"')) 'the feature step names the launchers that ship beside it'
    # The real feature step takes the parameters SETUP passes the stand-in.
    $ast = [System.Management.Automation.Language.Parser]::ParseFile((J $src 'sest-workshop-features.ps1'), [ref]$null, [ref]$null)
    $declared = @($ast.ParamBlock.Parameters | ForEach-Object { $_.Name.VariablePath.UserPath })
    $actionSet = @($ast.ParamBlock.Parameters | Where-Object { $_.Name.VariablePath.UserPath -eq 'Action' } | ForEach-Object { $_.Attributes } | Where-Object { $_.TypeName.Name -eq 'ValidateSet' } | ForEach-Object { $_.PositionalArguments } | ForEach-Object { $_.Value })
    $missingParams = @('GameRoot', 'WorkshopContentRoot', 'PlayerDataRoot', 'AppDataRoot', 'Action', 'PassThru') | Where-Object { $declared -notcontains $_ }
    $missingActions = @('Setup', 'Disable', 'Restore', 'Enable') | Where-Object { $actionSet -notcontains $_ }
    Check (@($missingParams).Count -eq 0 -and @($missingActions).Count -eq 0) ('sest-workshop-features.ps1 takes every parameter and action SETUP passes (missing: ' + ((@($missingParams) + @($missingActions)) -join ', ') + ')')
    Remove-Item -LiteralPath $scriptsDll -Force
    Setup @('-RestoreModFiles') | Out-Null
} finally {
    foreach ($k in $saved.Keys) { Set-Item -Path ("env:" + $k) -Value $saved[$k] -ErrorAction SilentlyContinue; if ($null -eq $saved[$k]) { Remove-Item -Path ("env:" + $k) -ErrorAction SilentlyContinue } }
    if (Test-Path -LiteralPath $root) { Remove-Item -LiteralPath $root -Recurse -Force }
}

if ($failed) { Write-Host "$failed check(s) failed"; exit 1 }
Write-Host "all checks passed"
