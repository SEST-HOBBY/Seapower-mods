<#
.SYNOPSIS
    Write the canonical SEST mod order into Sea Power's usersettings.ini.

.DESCRIPTION
    Rewrites the [LoadOrder] section of usersettings.ini from
    data\load-order.tokens.txt (the canonical order). CLOSE THE GAME FIRST -
    it rewrites this file on exit and would clobber the change. The script
    checks and refuses if it finds Sea Power running.

    Safety: a timestamped backup is written next to the file every run (the
    newest three are kept, older ones removed); each
    entry's enabled/disabled flag is preserved from your current settings; the
    stale duplicate tail the game leaves beyond NumberOfModFiles is cleaned
    away.

    WHAT HAPPENS TO A MOD THE CANONICAL LIST DOES NOT KNOW depends on what
    kind of token it is, and this used to be described here as one rule when
    it is three:

      numeric (a workshop id)  DROPPED, with a warning. It is either freshly
                               subscribed - in which case the game re-adds it
                               on the next launch, at a position the game
                               picks - or an unsubscribed leftover, and
                               keeping a leftover enabled is what kept the
                               phantom KJ-500 alive as entry 144 and is
                               implicated in the duplicate-key crash on quit.
      SEST_*                   DROPPED, with a warning: the canonical list is
                               authoritative for our own packs, so one that is
                               not in it has been retired and the installer
                               has already deleted its folder.
      anything else            APPENDED at the end, with a warning.

    So a workshop mod you have just subscribed to and have NOT added to
    data\load-order.tokens.txt does not get a stable position: it is removed
    here and re-added by the game. Add it to the canonical list if you want it
    to stay where you put it.

    -AddMissing removes the one manual step left in the loop. A SEST pack you
    have just installed is not in usersettings.ini yet, because the game only
    learns about a folder by scanning at startup - so without this it gets
    skipped, and you have to launch the game, tick it in the Mod Manager, quit,
    and run this again. With -AddMissing, any canonical SEST_* pack that exists
    in StreamingAssets is inserted at its canonical position, enabled, and the
    game picks it up already in the right place.

    A workshop id is still never INVENTED - Steam owns those, and a made-up id
    would be a dead entry. But if Steam has actually downloaded the mod, the id
    is a fact rather than a guess, so -AddMissing now places any canonical
    workshop id it can see in the workshop content folder. That removes the
    launch-the-game-first step for a freshly subscribed mod. It also recovers a
    canonical mod the game has discovered but parked beyond NumberOfModFiles,
    where it was previously invisible.

    SEST'S OWN WORKSHOP ITEM, 3812461539 (lib\common.ps1, $SestOwnWorkshopIds),
    is the published copy of the SEST_Integration folder, and since 14 Oct
    2026 this PC can run it as a subscriber. The game lists it by its id
    where the local folder would be SEST_Integration, and the two must never
    load together. So the id is not a stale Workshop entry: with the local
    folder absent (-AddMissing checks StreamingAssets) it takes
    SEST_Integration's position, 1, enabled; with the local folder present,
    SEST_Integration keeps position 1 and the id is dropped with a warning
    that says to unsubscribe (the game lists it again at its next scan while
    the subscription stands). Never both. Without -AddMissing the disk is not
    read, so the settings decide: SEST_Integration when the game lists it,
    else the id when the game lists that.

.EXAMPLE
    # game CLOSED, from the repo root:
    powershell -ExecutionPolicy Bypass -File .\tools\set-mod-order.ps1 -DryRun         # preview
    powershell -ExecutionPolicy Bypass -File .\tools\set-mod-order.ps1 -AddMissing     # apply
#>
[CmdletBinding()]
param(
    [string]$SettingsPath = (Join-Path $env:USERPROFILE "AppData\LocalLow\Triassic Games\Sea Power\usersettings.ini"),
    [string]$StreamingAssetsDir,
    # Steam's workshop\content\1286220 folder, when auto-detection is not
    # wanted (a second library; the tests). Only read with -AddMissing.
    [string]$WorkshopContentDir,
    # The canonical order; the tests pass their own.
    [string]$TokensPath,
    [switch]$AddMissing,
    [switch]$Force,
    [switch]$DryRun
)

$ErrorActionPreference = "Stop"
$scriptDir = if ($PSScriptRoot) { $PSScriptRoot } else { Split-Path -Parent $MyInvocation.MyCommand.Path }
. (Join-Path $scriptDir "lib\common.ps1")

$tokensPath = if ($TokensPath) { $TokensPath } else { Join-Path (Split-Path -Parent $scriptDir) "data\load-order.tokens.txt" }

if (-not (Test-Path -LiteralPath $SettingsPath)) { throw "settings file not found: $SettingsPath" }
if (-not (Test-Path -LiteralPath $tokensPath)) { throw "canonical order not found (git pull?): $tokensPath" }

if ((Test-SeaPowerRunning) -and -not $DryRun -and -not $Force) {
    throw ("Sea Power is running. It rewrites usersettings.ini when it exits, " +
           "which would silently undo this. Quit the game and re-run (-Force to override).")
}

$canonical = Get-Content -LiteralPath $tokensPath | Where-Object { $_ -and $_ -notmatch "^#" }
$text = Get-Content -LiteralPath $SettingsPath -Raw

# --- carve out the [LoadOrder] section --------------------------------------
$m = [regex]::Match($text, "(?s)\[LoadOrder\]\r?\n(.*?)(?=\r?\n\[|$)")
if (-not $m.Success) { throw "[LoadOrder] section not found in $SettingsPath" }
$section = $m.Groups[1].Value

$numMatch = [regex]::Match($section, "NumberOfModFiles=(\d+)")
if (-not $numMatch.Success) { throw "NumberOfModFiles not found in [LoadOrder]" }
$activeCount = [int]$numMatch.Groups[1].Value

# current entries in listed order; only the first $activeCount are live.
# BEYOND that count the game leaves two different things: a stale duplicate
# tail (junk, cleaned away below) and, sometimes, a mod it has just discovered
# but parked as inactive. The second kind is real - a newly subscribed mod can
# land there - so a token the canonical order names is picked up wherever it
# sits, while unknown tokens outside the live range stay ignored as before.
$current = [ordered]@{}
$parked = [ordered]@{}
foreach ($em in [regex]::Matches($section, "Mod(\d+)Directory=([^,\r\n]+),(True|False)")) {
    $idx = [int]$em.Groups[1].Value
    $dir = $em.Groups[2].Value
    if ($idx -le $activeCount) {
        if (-not $current.Contains($dir)) { $current[$dir] = $em.Groups[3].Value }
    } elseif (($canonical -contains $dir) -and -not $parked.Contains($dir)) {
        $parked[$dir] = $em.Groups[3].Value
    }
}
foreach ($k in $parked.Keys) {
    if (-not $current.Contains($k)) {
        Write-Host ("found parked beyond NumberOfModFiles, bringing it in: {0}" -f $k) -ForegroundColor Green
        $current[$k] = "True"
    }
}
Write-Host ("current active entries : {0} (NumberOfModFiles={1})" -f $current.Count, $activeCount)
Write-Host ("canonical order        : {0} entries" -f $canonical.Count)

# --- which local packs are actually on disk ---------------------------------
# Only used by -AddMissing; a pack that is not installed must not be added.
$installed = @{}
if ($AddMissing) {
    if (-not $StreamingAssetsDir) { $StreamingAssetsDir = Find-StreamingAssets }
    if (-not $StreamingAssetsDir -or -not (Test-Path -LiteralPath $StreamingAssetsDir)) {
        throw ("-AddMissing needs StreamingAssets and it could not be found. " +
               "Re-run with -StreamingAssetsDir '<...>\Sea Power_Data\StreamingAssets'.")
    }
    foreach ($d in Get-ChildItem -LiteralPath $StreamingAssetsDir -Directory -ErrorAction SilentlyContinue) {
        $installed[$d.Name] = $true
    }
    Write-Host ("StreamingAssets        : {0}" -f $StreamingAssetsDir)
}

# Which workshop mods has Steam actually downloaded? Used to place a freshly
# subscribed mod without waiting for the game to scan it. The app id is not
# hardcoded: pick the content folder holding the ids this repo tracks.
$workshopIds = @{}
if ($AddMissing) {
    $numericTokens = @($canonical | Where-Object { $_ -match '^\d+$' })
    $bestCount = 0; $bestDir = $null
    if ($WorkshopContentDir) {
        if (-not (Test-Path -LiteralPath $WorkshopContentDir)) { throw "workshop content folder not found: $WorkshopContentDir" }
        $bestDir = $WorkshopContentDir
    }
    foreach ($lib in $(if ($bestDir) { @() } else { Get-SteamLibraries })) {
        $content = Join-Path $lib "workshop\content"
        if (-not (Test-Path -LiteralPath $content)) { continue }
        foreach ($app in Get-ChildItem -LiteralPath $content -Directory -ErrorAction SilentlyContinue) {
            $hits = @(Get-ChildItem -LiteralPath $app.FullName -Directory -ErrorAction SilentlyContinue |
                      Where-Object { $numericTokens -contains $_.Name }).Count
            if ($hits -gt $bestCount) { $bestCount = $hits; $bestDir = $app.FullName }
        }
    }
    if ($bestDir) {
        foreach ($d in Get-ChildItem -LiteralPath $bestDir -Directory -ErrorAction SilentlyContinue) {
            $workshopIds[$d.Name] = $true
        }
        Write-Host ("Workshop content       : {0} ({1} mods downloaded)" -f $bestDir, $workshopIds.Count)
    }
}

# --- SEST's own Workshop item -------------------------------------------------
# The published copy of SEST_Integration. The game lists it as 3812461539 where
# the local folder would be SEST_Integration; Steam's folder for it sits in the
# workshop content folder with the other mods. Known from the settings (the
# game has listed it) or, with -AddMissing, from the disk.
$sestWorkshopId = $null
foreach ($id in $SestOwnWorkshopIds) {
    if ($current.Contains($id) -or $workshopIds.ContainsKey($id)) { $sestWorkshopId = $id; break }
}

# --- build the final order ---------------------------------------------------
$final = New-Object System.Collections.Generic.List[string]
$flags = @{}
$added = @()
# MNO Loader goes above everything, MNO's own data pack included (lib\common.ps1,
# $MnoLoaderWorkshopId). Placed only when the game lists it or Steam has it on disk.
if ($current.Contains($MnoLoaderWorkshopId) -or ($AddMissing -and $workshopIds.ContainsKey($MnoLoaderWorkshopId))) {
    $final.Add($MnoLoaderWorkshopId)
    $flags[$MnoLoaderWorkshopId] = $(if ($current.Contains($MnoLoaderWorkshopId)) { $current[$MnoLoaderWorkshopId] } else { "True" })
    if (-not $current.Contains($MnoLoaderWorkshopId)) { $added += $MnoLoaderWorkshopId }
}
foreach ($tok in $canonical) {
    if ($tok -eq $SestDistToken) {
        # SEST's slot, position 1: the local folder, or SEST's own Workshop
        # item standing in for it. Never both - the game must not load two
        # copies of the pack. With -AddMissing the disk decides: a listed
        # SEST_Integration whose folder is gone is a dead entry (the state of
        # 13-14 Oct 2026, when the install was replaced by the subscription),
        # and the Workshop copy takes the slot instead.
        $localListed = $current.Contains($tok)
        $localOnDisk = $installed.ContainsKey($tok)
        if ($localListed -and -not ($AddMissing -and -not $localOnDisk -and $sestWorkshopId)) {
            $final.Add($tok); $flags[$tok] = $current[$tok]; continue
        }
        if ($AddMissing -and $localOnDisk) {
            $final.Add($tok); $flags[$tok] = "True"; $added += $tok; continue
        }
        if ($sestWorkshopId) {
            $final.Add($sestWorkshopId)
            $flags[$sestWorkshopId] = $(if ($current.Contains($sestWorkshopId)) { $current[$sestWorkshopId] } else { "True" })
            if (-not $current.Contains($sestWorkshopId)) { $added += $sestWorkshopId }
            Write-Host ("SEST loads from its Workshop item: {0} takes {1}'s position 1 (no local folder in StreamingAssets)" -f $sestWorkshopId, $tok) -ForegroundColor Green
            if ($localListed) { Write-Warning "dropped $tok - its folder is not in StreamingAssets; the Workshop copy $sestWorkshopId stands in for it" }
            continue
        }
        if ($AddMissing) {
            Write-Warning "canonical pack not installed in StreamingAssets, and no Workshop copy of it either (run install-sest-packs.ps1): $tok"
        } else {
            Write-Warning "in canonical order but not in your settings (skipped): $tok"
        }
        continue
    }
    if ($current.Contains($tok)) {
        $final.Add($tok)
        $flags[$tok] = $current[$tok]
        continue
    }
    # Not in your settings. Only a local pack that really exists on disk may be
    # invented here - a workshop id belongs to Steam, and fabricating one just
    # leaves a dead entry the game has to clean up.
    if ($AddMissing -and $tok -like "SEST_*" -and $installed.ContainsKey($tok)) {
        $final.Add($tok)
        $flags[$tok] = "True"
        $added += $tok
        continue
    }
    # A workshop id is Steam's to own, so it is never INVENTED - but if the mod
    # is sitting downloaded in the workshop content folder, the id is a fact
    # rather than a guess, and waiting for the game to notice it is a manual
    # step for nothing. Only ids we can see on disk are added.
    if ($AddMissing -and $tok -match '^\d+$' -and $workshopIds.ContainsKey($tok)) {
        $final.Add($tok)
        $flags[$tok] = "True"
        $added += $tok
        continue
    }
    if ($tok -like "SEST_*" -and $AddMissing) {
        Write-Warning "canonical pack not installed in StreamingAssets (run install-sest-packs.ps1): $tok"
    } elseif ($tok -match '^\d+$' -and $AddMissing) {
        # Interpolation, not -f: the format operator binds tighter than +, so
        # "a {0}" + "b {0}" -f $tok formats only the right-hand string and
        # leaves the left one's placeholder as it is (checked in pwsh 7.6:
        # "a {0}b x").
        Write-Warning ("workshop mod $tok is in the canonical order, but Steam has not " +
                       "downloaded it and the game has never listed it - so there is " +
                       "nothing to place. Subscribe in Steam, let it finish downloading, " +
                       "then re-run.")
    } else {
        Write-Warning "in canonical order but not in your settings (skipped): $tok"
    }
}
foreach ($tok in $current.Keys) {
    if ($final -notcontains $tok) {
        # A numeric token is a workshop id. If it is not in the canonical
        # order it is either freshly subscribed (the game re-adds it on the
        # next launch by itself) or an unsubscribed leftover - and keeping a
        # leftover ENABLED kept the phantom KJ-500 mod alive as entry 144,
        # implicated in the duplicate-key crash on quit. Drop numeric
        # unknowns; keep non-numeric ones (local packs we do not manage).
        # SEST's own item is the one numeric token that is not stale: it is
        # dropped only because the local folder holds SEST's slot, and the
        # warning says what to do about the subscription.
        if ($SestOwnWorkshopIds -contains $tok) {
            # Interpolation, not -f (see the note above on + and -f).
            Write-Warning ("dropped SEST's own Workshop item ${tok}: $SestDistToken holds SEST's position 1 and the game " +
                           "must never load both copies. Unsubscribe from $tok in Steam, or the game lists it again at its next scan.")
        } elseif ($tok -match '^\d+$') {
            Write-Warning "dropped stale workshop entry (game re-adds it if still subscribed): $tok"
        } elseif ($tok -like "SEST_*") {
            # Our own packs: the canonical list is authoritative for them, so a
            # SEST_* name that is not in it has been retired - the per-pack
            # folders superseded by SEST_Integration, for instance. The
            # installer deletes those folders; leaving their order entries
            # behind is exactly the phantom-entry state that kept the
            # unsubscribed KJ-500 mod alive.
            Write-Warning "dropped retired SEST pack entry (folder is removed by the installer): $tok"
        } else {
            Write-Warning "in your settings but not in canonical order (appended at end): $tok"
            $final.Add($tok)
            $flags[$tok] = $current[$tok]
        }
    }
}

$newLines = @("[LoadOrder]", "NumberOfModFiles=$($final.Count)")
for ($i = 0; $i -lt $final.Count; $i++) {
    $newLines += ("Mod{0}Directory={1},{2}" -f ($i + 1), $final[$i], $flags[$final[$i]])
}
$newSection = ($newLines -join "`r`n") + "`r`n"
$newText = $text.Substring(0, $m.Index) + $newSection + $text.Substring($m.Index + $m.Length)

Write-Host "`nfirst 25 of the new order:"
$final | Select-Object -First 25 | ForEach-Object -Begin { $i = 0 } -Process {
    $i++
    $mark = if ($added -contains $_) { " <- added, enabled" } elseif ($flags[$_] -eq "False") { " (disabled)" } else { "" }
    Write-Host ("  {0,3}. {1}{2}" -f $i, $_, $mark)
}
if ($added) { Write-Host "`nADDED and enabled: $($added -join ', ')" -ForegroundColor Green }

# A SEST pack sitting disabled is the usual reason "the patch did nothing".
$sestOff = $final | Where-Object { ($_ -like "SEST_*" -or $SestOwnWorkshopIds -contains $_) -and $flags[$_] -eq "False" }
if ($sestOff) { Write-Warning "SEST packs present but DISABLED: $($sestOff -join ', ')" }
$disabled = ($flags.GetEnumerator() | Where-Object { $_.Value -eq "False" }).Name
if ($disabled) { Write-Host "`npreserved as DISABLED: $($disabled -join ', ')" }

if ($DryRun) { Write-Host "`nDRY RUN - nothing written. Re-run without -DryRun to apply."; exit 0 }

$backup = "$SettingsPath.bak_$(Get-Date -Format yyyyMMdd_HHmmss)"
Copy-Item -LiteralPath $SettingsPath -Destination $backup
# Every sync writes one, and they piled up: keep the newest three. The stamp
# sorts by age; the copy keeps the original's write time, so that does not.
Get-ChildItem -LiteralPath (Split-Path -Parent $SettingsPath) -File -Filter ((Split-Path -Leaf $SettingsPath) + ".bak_*") |
    Sort-Object Name -Descending | Select-Object -Skip 3 | Remove-Item -Force
[System.IO.File]::WriteAllText($SettingsPath, $newText)
Write-Host "`nApplied ($($final.Count) entries). Backup: $backup"
Write-Host "Launch Sea Power and open the Mod Manager to verify the order."
