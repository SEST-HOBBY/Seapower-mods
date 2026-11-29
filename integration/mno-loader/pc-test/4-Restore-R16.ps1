<#
.SYNOPSIS
    MNO Keel PC test, step 4: undo steps 1 and 2 and switch the R16 SEST
    loader back on.
.DESCRIPTION
    Works from the receipts of steps 1 and 2 in %LOCALAPPDATA%\MNO-Keel-Test:

    1. opens KeelSetup.exe (you click Restore), which takes Keel's stub and
       patcher out of BepInEx and puts Anchor Chain's preloader back;
       whenever keel-setup.txt is there and was not there before step 2,
       also when step 2 was cut off while Keel Setup was open;
    2. deletes the files steps 1 and 2 added (the MNO-Loader, MNO-SEST-Keel
       and SeaPowerKeel-MNO-Test folders), each only when its SHA-256 is
       still the one recorded; any other file is left and named;
    3. takes those three rows out of the mod list; every other row that was
       in the list before step 2 gets back the on/off state it had then (for
       example after Keel's crash window switched a pack off), and rows or
       StreamingAssets folders that came or went during the test are named;
       takes the MNO Loader pair out of Keel's TrustedPreparers, or deletes
       Keel's settings file when there was none before step 2 (copies of both
       as they were before this step go to restore-<time>);
    4. renames enable.flag.disabled back to enable.flag, and puts back the
       older enable.flag.disabled from the backup when there was one.

    Then run R16's Repair-PC.cmd, which checks the R16 files and switches
    the SEST loader on as R16 installed it. The full backup from step 2
    stays in backup-<time> in case you need a file back by hand.
#>
[CmdletBinding()]
param(
    [string]$GameRoot = '',
    [string]$WorkshopContentRoot = '',
    [string]$PlayerDataRoot = '',
    [string]$WorkRoot = '',
    [switch]$SelfTest,
    [string]$TestSetupScript = ''
)
. (Join-Path $PSScriptRoot 'MNO-Keel-Common.ps1')

Say 'MNO Keel PC test (4 of 4): restore R16' 'Cyan'
$paths = Get-KeelTestPaths $GameRoot $WorkshopContentRoot $PlayerDataRoot $WorkRoot
Assert-GameClosed
if ((Hash $paths.ScriptsDll) -ne $TargetGameSha256) {
    Say "Note: the game is no longer Build 261123 (ea653e49). The restore still runs; R16's Repair will say whether R16 can run on this build." 'Yellow'
}
$hasInstall = Test-Path -LiteralPath $paths.InstallReceipt -PathType Leaf
$hasBuild = Test-Path -LiteralPath $paths.BuildReceipt -PathType Leaf
if (!$hasInstall -and !$hasBuild) { throw "No receipt of 1-Build-Keel.cmd or 2-Install-MNO-on-Keel.cmd was found in $($paths.Work). There is nothing for this step to undo." }
$r = $null
if ($hasInstall) { $r = Read-Json $paths.InstallReceipt }
$problems = New-Object 'System.Collections.Generic.List[string]'
$kept = New-Object 'System.Collections.Generic.HashSet[string]'
$stamp = Stamp
$keep = J $paths.Work ('restore-' + $stamp)
New-Item -ItemType Directory -Path $keep -Force | Out-Null
if (Test-Path -LiteralPath $paths.UserSettings -PathType Leaf) { $null = Copy-Verified $paths.UserSettings (J $keep 'usersettings.ini') }
if (Test-Path -LiteralPath $paths.KeelCfg -PathType Leaf) { $null = Copy-Verified $paths.KeelCfg (J $keep $KeelCfgName) }

$active = ($r -and $r.phase -ne 'restored')
if ($r -and !$active) { Say "The changes of 2-Install-MNO-on-Keel.cmd were already undone ($((Prop $r 'restored_local'))). Checking the Keel test build folder only." }

# 1. Keel's own Restore, first: if it is not clicked, nothing else changes.
#    It runs whenever keel-setup.txt is there now and was not there before
#    step 2, so also when step 2 was cut off while Keel Setup was open.
$ks = $null
$backupFolder = ''
$backupManifest = $null
if ($active) {
    $ks = Prop $r 'keel_setup'
    $backupFolder = [string](Prop $r 'backup_folder')
    if ($backupFolder -and (Test-Path -LiteralPath (J $backupFolder 'backup-manifest.json') -PathType Leaf)) { $backupManifest = Read-Json (J $backupFolder 'backup-manifest.json') }
}
$recordBefore = $false
if ($ks) { $recordBefore = [bool](Prop $ks 'record_existed_before') }
elseif ($backupFolder) { $recordBefore = (Test-Path -LiteralPath (J $backupFolder 'keel-setup.txt') -PathType Leaf) }
$runRestore = ($active -and !$recordBefore)
if ($runRestore) {
    if (Test-Path -LiteralPath $paths.KeelSetupRecord -PathType Leaf) {
        Say ''
        Say 'Keel Setup opens now. In its window:' 'Cyan'
        Say '  1. Check that the folder box shows your Sea Power folder:'
        Say ("     " + $paths.Game)
        Say '  2. Click Restore. Wait for "Everything Keel''s setup changed is back as it was."'
        Say '  3. Click Close. This step then carries on by itself.'
        $useTestSetup = [bool]($SelfTest -and $TestSetupScript)
        if (!$useTestSetup -and !(Test-Path -LiteralPath $paths.KeelSetupExe -PathType Leaf)) {
            throw "KeelSetup.exe is not in Keel's Workshop folder ($($paths.KeelWorkshop)). Let Steam download R.A.T.S. Keel again, then run this step again. Nothing was changed."
        }
        if ($useTestSetup) { & $TestSetupScript -GameRoot $paths.Game -KeelFolder $paths.KeelWorkshop -Action Restore }
        else { Start-Process -FilePath $paths.KeelSetupExe -WorkingDirectory $paths.KeelWorkshop -Wait }
        if (Test-Path -LiteralPath $paths.KeelSetupRecord -PathType Leaf) {
            throw 'Keel Setup was closed without Restore (keel-setup.txt is still there). Nothing else was changed. Run 4-Restore-R16.cmd again and click Restore.'
        }
        Say 'Keel Setup Restore done.' 'Green'
    } else {
        Say 'Keel Setup has already been restored (no keel-setup.txt).'
    }
} elseif ($active) {
    Say 'Keel Setup had been run before 2-Install-MNO-on-Keel.cmd, so it is left as it is.' 'Yellow'
}

# Returns the number of files that could not be deleted.
function Remove-Recorded([string]$Root, $Rows, [string]$Label) {
    $failed = 0
    foreach ($row in @($Rows)) {
        if ($null -eq $row) { continue }
        $full = J $Root $row.path
        if (!(Test-Path -LiteralPath $full -PathType Leaf)) { continue }
        if ((Hash $full) -eq $row.sha256) {
            try { Remove-Item -LiteralPath $full -Force }
            catch { $failed++; $problems.Add("Could not delete (in use?): $full. Close Keel's crash window and any program using it, then run 4-Restore-R16.cmd again."); $null = $kept.Add($full) }
        }
        else { $problems.Add("Changed since it was put there, so it was left: $full"); $null = $kept.Add($full) }
    }
    return $failed
}

# 2. The files steps 1 and 2 added, by hash.
if ($active) {
    $null = Remove-Recorded $paths.Game (Prop $r 'added') 'Game'
    foreach ($t in @($paths.LoaderTarget, $paths.SestTarget)) {
        Remove-EmptyFolders $t
        foreach ($left in (Get-Files $t)) { if (!$kept.Contains((J $t $left))) { $problems.Add("Left in place (not added by 2-Install-MNO-on-Keel.cmd): $(J $t $left)") } }
    }
    Say 'MNO Loader and the Keel build of the SEST mods removed from StreamingAssets.' 'Green'
}
if ($hasBuild) {
    $b = Read-Json $paths.BuildReceipt
    if (!(Prop $b 'removed_local')) {
        $failed = Remove-Recorded $paths.KeelTarget (Prop $b 'deployed') $KeelFolderName
        Remove-EmptyFolders $paths.KeelTarget
        foreach ($left in (Get-Files $paths.KeelTarget)) { if (!$kept.Contains((J $paths.KeelTarget $left))) { $problems.Add("Left in place (not added by 1-Build-Keel.cmd): $(J $paths.KeelTarget $left)") } }
        if ($failed -eq 0) {
            $b | Add-Member -NotePropertyName removed_local -NotePropertyValue ((Get-Date).ToString('s')) -Force
            Save-Json $paths.BuildReceipt $b
            Say "Keel test build removed from StreamingAssets\$KeelFolderName (Keel's source stays in $(J $paths.Work 'keel-src'))." 'Green'
        } else {
            Say "$failed file(s) of the Keel test build could not be deleted; the rest of this step goes on. Run 4-Restore-R16.cmd again afterwards." 'Yellow'
        }
    }
}

if ($active) {
    # 3. The mod list rows and the trust pair, and nothing else.
    $testRows = @($LoaderFolderName, $SestFolderName, $KeelFolderName)
    $us = Prop $r 'usersettings'
    $rowsBefore = $null
    if ($us -and (Prop $us 'rows_before')) { $rowsBefore = @($us.rows_before) }
    elseif ($backupManifest -and (Prop $backupManifest 'load_order_before')) { $rowsBefore = @($backupManifest.load_order_before) }
    if (Test-Path -LiteralPath $paths.UserSettings -PathType Leaf) {
        $text = [IO.File]::ReadAllText($paths.UserSettings)
        $new = Edit-LoadOrder $text @() $testRows
        Say "Mod list: $LoaderFolderName, $SestFolderName and $KeelFolderName taken out." 'Green'
        if ($null -ne $rowsBefore) {
            # Every other row: back to its state before step 2. Rows that came
            # or went are named, not changed.
            $was = ConvertTo-RowStates $rowsBefore
            $now = ConvertTo-RowStates (Get-LoadOrderRows $new)
            $putBack = @{}
            foreach ($name in $was.Keys) {
                if (@($testRows | Where-Object { $_ -ieq $name }).Count -gt 0) { continue }
                if (!$now.Contains($name)) { $problems.Add("Mod list: the row $name (was $($was[$name])) is gone since step 2; it was not added back. Check it in the game's Mods menu."); continue }
                if ($now[$name] -ne $was[$name]) { $putBack[$name] = $was[$name] }
            }
            foreach ($name in $now.Keys) {
                if (!$was.Contains($name)) { $problems.Add("Mod list: the row $name ($($now[$name])) is new since step 2; it was left as it is.") }
            }
            if ($putBack.Count -gt 0) {
                $new = Set-LoadOrderStates $new $putBack
                foreach ($name in $putBack.Keys) {
                    $what = 'switched off'; if ($putBack[$name] -eq 'True') { $what = 'switched on' }
                    $problems.Add("Mod list: $name was changed during the test (Keel's crash window or the Mods menu); it is $what again, as before step 2.")
                }
            } else {
                Say 'Mod list: every other row is on or off as before step 2.' 'Green'
            }
        } else {
            $problems.Add('Step 2 left no record of the mod list, so only the three test rows were taken out. Check the Mods menu against the list before the test.')
        }
        if ($new -ne $text) { Write-TextFile $paths.UserSettings $new }
    }
    # StreamingAssets folders that came or went during the test.
    if ($backupManifest -and $null -ne (Prop $backupManifest 'streaming_assets_folders')) {
        $foldersBefore = @($backupManifest.streaming_assets_folders)
        $foldersNow = @(Get-ChildItem -LiteralPath $paths.StreamingAssets -Force -Directory -ErrorAction SilentlyContinue | ForEach-Object { $_.Name })
        foreach ($n in $foldersNow) {
            if (@($testRows | Where-Object { $_ -ieq $n }).Count -gt 0) { continue }
            if (@($foldersBefore | Where-Object { $_ -ieq $n }).Count -eq 0) {
                if ($n -ieq 'IdentifyExpanded') {
                    $problems.Add("Sea Power_Data\StreamingAssets\IdentifyExpanded is new since step 2: Identify wrote its data there because SEST Identify Data Paths did not run. R16 keeps that data in %LOCALAPPDATA%\SEST\IdentifyExpanded. Leave the folder as it is and send this line.")
                } else {
                    $problems.Add("Sea Power_Data\StreamingAssets\$n is new since step 2; it was left as it is.")
                }
            }
        }
        foreach ($n in $foldersBefore) {
            if (@($testRows | Where-Object { $_ -ieq $n }).Count -gt 0) { continue }
            if (@($foldersNow | Where-Object { $_ -ieq $n }).Count -eq 0) { $problems.Add("Sea Power_Data\StreamingAssets\$n was there before step 2 and is gone now.") }
        }
    }
    $kc = Prop $r 'keel_cfg'
    if ($kc -and (Test-Path -LiteralPath $paths.KeelCfg -PathType Leaf)) {
        if (!$kc.existed) {
            # R16 had no Keel settings file: what is there now came from step 2 and Keel.
            Remove-Item -LiteralPath $paths.KeelCfg -Force
            Say "Keel's settings file deleted: there was none before step 2 (its copy is in $keep)." 'Green'
        } else {
            $text = [IO.File]::ReadAllText($paths.KeelCfg)
            $id = $kc.pair.Substring(0, $kc.pair.IndexOf('='))
            $new = Edit-TrustedPreparers $text $id '' -Remove
            if ($new -ne $text) { Write-TextFile $paths.KeelCfg $new }
            Say "Keel's TrustedPreparers: MNO Loader taken out (now: '$(Get-TrustedPreparers $new)')." 'Green'
        }
    }

    # 4. The R16 SEST loader back on.
    $f = Prop $r 'fork'
    if ($f -and $f.renamed) {
        if (Test-Path -LiteralPath $paths.EnableFlag -PathType Leaf) {
            Say 'enable.flag is already back (R16 Repair or SETUP ran); enable.flag.disabled is left for R16 Repair.' 'Yellow'
        } elseif (Test-Path -LiteralPath $paths.EnableFlagOff -PathType Leaf) {
            Move-Item -LiteralPath $paths.EnableFlagOff -Destination $paths.EnableFlag
            if ((Hash $paths.EnableFlag) -ne $f.enable_flag_sha256) { $problems.Add('enable.flag is back but is not the file 2-Install-MNO-on-Keel.cmd renamed; R16 Repair writes it again.') }
            Say 'R16 SEST loader switched back on: enable.flag.disabled renamed to enable.flag.' 'Green'
        } else {
            $problems.Add('enable.flag.disabled is gone, so enable.flag could not be put back; R16 Repair writes it again.')
        }
        $off = Prop $f 'disabled_copy_before_sha256'
        if ($off -and !(Test-Path -LiteralPath $paths.EnableFlagOff -PathType Leaf)) {
            # R16 Repair leaves both files; step 2 replaced the older one.
            $offCopy = J $backupFolder 'BepInEx-config' 'SEST-BetaAnchorChain' 'enable.flag.disabled'
            if ($backupFolder -and (Hash $offCopy) -eq $off) {
                $null = Copy-Verified $offCopy $paths.EnableFlagOff
                Say 'The older enable.flag.disabled is back from the backup.' 'Green'
            } else {
                $problems.Add("The older enable.flag.disabled could not be put back: its backup copy is missing or changed ($offCopy).")
            }
        }
    }

    # What Keel Setup changed should be back as before step 2.
    if ($runRestore -and $ks -and $ks.before) {
        $bf = $ks.before
        if ($bf.preloader -and (Hash $paths.Preloader) -ne $bf.preloader) { $problems.Add("BepInEx\plugins\AnchorChain.Preloader.dll is not back as it was ($(Short $bf.preloader)).") }
        if (!$bf.stub -and (Test-Path -LiteralPath $paths.Stub)) { $problems.Add('Keel''s stub is still in BepInEx\plugins.') }
        if (!$bf.patcher -and (Test-Path -LiteralPath $paths.Patcher)) { $problems.Add('Keel''s patcher is still in BepInEx\patchers.') }
    }
    if ($ks -and $ks.before.bootstrap -and (Hash $paths.Bootstrap) -ne $ks.before.bootstrap) { $problems.Add('BepInEx\plugins\SEST.BetaSafeBootstrap.dll is not the file it was before 2-Install-MNO-on-Keel.cmd.') }
    if ((Hash $paths.Preloader) -ne $PreloaderSha256) { $problems.Add("BepInEx\plugins\AnchorChain.Preloader.dll is not the reviewed 1ee1570f; R16's loader stays inactive until it is.") }

    $r.phase = 'restored'
    $r | Add-Member -NotePropertyName restored_local -NotePropertyValue ((Get-Date).ToString('s')) -Force
    $r | Add-Member -NotePropertyName restore_problems -NotePropertyValue @($problems) -Force
    Save-Json $paths.InstallReceipt $r
}

Say ''
if ($problems.Count -gt 0) {
    Say 'Look at these before you go on:' 'Yellow'
    foreach ($p in $problems) { Say ('  - ' + $p) 'Yellow' }
    Say ''
}
Say "Copies of usersettings.ini and Keel's settings as they were before this step: $keep"
if ($r) { Say "The full backup made by 2-Install-MNO-on-Keel.cmd: $(Prop $r 'backup_folder')" }
Say "Left on purpose (Keel's own files, unused without Keel): BepInEx\cache\Keel-prepared and BepInEx\Keel-*.txt."
Say 'RESTORE DONE. Next: run R16 Repair-PC.cmd, then start Sea Power once (README-FIRST-KEEL.txt steps 9 and 10).' 'Green'
