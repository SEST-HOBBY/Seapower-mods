<#
.SYNOPSIS
    Harvest the text/config portion of your Sea Power Workshop mods into this repo.

.DESCRIPTION
    Finds your Sea Power install by scanning Steam library manifests (no hardcoded
    app ID), then copies only small text-based files (.ini, .txt, .json, .cfg, .xml,
    .md, .yaml) from each subscribed Workshop mod into mods-source/<workshop-id>/,
    preserving folder structure. Heavy binaries (models, textures, asset bundles)
    are skipped so the repo stays light — the configs are what loadout/integration
    work needs.

    Each mod's folder is mirrored, not overlaid: a file the author has removed
    is deleted from mods-source/<workshop-id>/ too, so checkers stop resolving
    against it. A mod that would lose more than half of its exported files
    (and more than 20) is left alone with a warning. Review the deletions in
    git status before committing.

    Also writes mods-source/_export-manifest.csv mapping each workshop ID to a
    guessed mod name, file count, and copied bytes.

.EXAMPLE
    # From the repo root, in PowerShell:
    .\tools\export-mod-configs.ps1

    # If auto-detection fails, point it at the workshop content folder directly:
    .\tools\export-mod-configs.ps1 -WorkshopContentDir "D:\SteamLibrary\steamapps\workshop\content\<seapower-appid>"

    # Also export the vanilla game definitions (very useful as reference data):
    .\tools\export-mod-configs.ps1 -IncludeVanilla

    # Read-only: which mods have their authors updated since our last export,
    # and what have I subscribed to that is not exported yet?
    .\tools\export-mod-configs.ps1 -CheckUpdates

    # The same, with the report written by the script as UTF-8 (the refresh
    # procedure's workshop-updates.txt). Piping the console output through
    # Out-File instead sends every name through the console code page: the
    # 13 Oct 2026 report shows 3731931836 as "??????" (its name is Chinese)
    # and starts with a byte-order mark, which Out-File -Encoding utf8 adds
    # under Windows PowerShell 5.1.
    .\tools\export-mod-configs.ps1 -CheckUpdates -ReportPath data\install-snapshot\workshop-updates.txt

    Then commit and push (PowerShell has no && - use semicolons):
      git add -A mods-source; git commit -m "Export mod configs"; git push
#>
[CmdletBinding()]
param(
    [string]$WorkshopContentDir,
    [string]$DestDir,
    [switch]$IncludeVanilla,
    # With -IncludeVanilla: the game folder (the one holding Sea Power.exe)
    # to export from; found through Steam when omitted. tools\export-game.ps1
    # passes the folder it has just read the changelog of.
    [string]$GameDir,
    [switch]$NoPrune,
    [switch]$CheckUpdates,
    # With -CheckUpdates: write the report here, UTF-8 without a byte-order
    # mark, exactly the lines shown on the console.
    [string]$ReportPath,
    [string[]]$TextExtensions = @(".ini", ".txt", ".json", ".cfg", ".xml", ".md", ".yaml", ".yml", ".csv"),
    [long]$MaxFileBytes = 2MB
)

# Files a mod's own code writes into its Workshop folder when it runs. They are
# not the author's configuration, so they are neither exported nor fingerprinted.
# Must match RUNTIME_FILES in tools/fingerprint_mods.py.
$RuntimeFiles = @('helicopterdoorgunnerreport.txt')

$ErrorActionPreference = "Stop"

# $PSScriptRoot can be empty inside param() defaults on Windows PowerShell,
# so paths are resolved here in the body instead.
$scriptDir = if ($PSScriptRoot) { $PSScriptRoot } else { Split-Path -Parent $MyInvocation.MyCommand.Path }
if (-not $DestDir) { $DestDir = Join-Path $scriptDir "..\mods-source" }
# Normalised, absolute: the deletion mirror below compares this against
# FullName, and a "..\" left in here made every comparison miss (19 Sep 2026:
# 7,876 files wiped from a healthy export).
$DestDir = [IO.Path]::GetFullPath($DestDir)

. (Join-Path $scriptDir "lib\common.ps1")

function Find-SeaPower {
    foreach ($lib in Get-SteamLibraries) {
        foreach ($acf in Get-ChildItem -LiteralPath $lib -Filter "appmanifest_*.acf" -ErrorAction SilentlyContinue) {
            $raw = Get-Content -LiteralPath $acf.FullName -Raw
            if ($raw -match '"name"\s+"([^"]*Sea Power[^"]*)"') {
                $appId = [regex]::Match($acf.Name, '\d+').Value
                $installDir = [regex]::Match($raw, '"installdir"\s+"([^"]+)"').Groups[1].Value
                [pscustomobject]@{
                    AppId      = $appId
                    Library    = $lib
                    GameDir    = Join-Path $lib "common\$installDir"
                    Workshop   = Join-Path $lib "workshop\content\$appId"
                }
                return
            }
        }
    }
}

# --- Locate the game ---------------------------------------------------------
$game = $null
if (-not $WorkshopContentDir) {
    $game = Find-SeaPower
    if (-not $game) {
        throw "Could not auto-detect Sea Power. Re-run with -WorkshopContentDir '<...>\steamapps\workshop\content\<seapower-appid>'"
    }
    $WorkshopContentDir = $game.Workshop
    Write-Host "Found Sea Power (app $($game.AppId))"
    Write-Host "  game dir : $($game.GameDir)"
    Write-Host "  workshop : $WorkshopContentDir"
}
if (-not (Test-Path $WorkshopContentDir)) {
    throw "Workshop content dir not found: $WorkshopContentDir"
}

New-Item -ItemType Directory -Force -Path $DestDir | Out-Null
$manifest = @()

# --- Which mods have the authors updated? ------------------------------------
# Steam gives no version we can see from the repo, so the check is content
# based: hash each live mod's text files exactly the way tools/fingerprint_mods.py
# hashed the exported copies, and compare. A mod whose hash moved has been
# updated on the Workshop since our export; a mod with no baseline is a fresh
# subscription. Nothing under mods-source is touched in this mode; the only
# file written is the report, and only with -ReportPath. SEST's own Workshop
# item is skipped: it is this project's output, never in the baseline, and
# was listed as a NEW subscription on 14 Oct 2026.
if ($CheckUpdates) {
    $baselinePath = Join-Path $scriptDir "..\data\mod-fingerprints.json"
    if (-not (Test-Path -LiteralPath $baselinePath)) {
        throw "No fingerprint baseline. git pull, or run: python3 tools/fingerprint_mods.py"
    }
    $baseline = (Get-Content -LiteralPath $baselinePath -Raw | ConvertFrom-Json).mods
    $sha = [System.Security.Cryptography.SHA256]::Create()
    # The report: shown on the console line by line, and written whole with
    # -ReportPath. Built as a list so the file and the console cannot differ.
    $report = New-Object System.Collections.Generic.List[string]
    function Say([string]$line, [string]$color = $null) {
        $script:report.Add($line)
        if ($color) { Write-Host $line -ForegroundColor $color } else { Write-Host $line }
    }
    # The locate lines above went to the console already; the report gets them too.
    if ($game) {
        $report.Add("Found Sea Power (app $($game.AppId))")
        $report.Add("  game dir : $($game.GameDir)")
    }
    $report.Add("  workshop : $WorkshopContentDir")

    function Get-ModFingerprint([string]$dir) {
        $parts = New-Object System.Collections.Generic.List[string]
        foreach ($f in Get-ChildItem -LiteralPath $dir -Recurse -File -Force -ErrorAction SilentlyContinue) {
            if ($TextExtensions -notcontains $f.Extension.ToLower()) { continue }
            if ($RuntimeFiles -contains $f.Name.ToLower()) { continue }
            if ($f.Length -gt $MaxFileBytes) { continue }
            $rel = $f.FullName.Substring($dir.Length).TrimStart('\', '/').Replace('\', '/').ToLower()
            # The author's bytes: a _info.ini mark-mods-compatible.ps1 rewrote
            # hashes as the kept original, so marking a mod is not an update.
            $authorBytes = Get-AuthorModFileBytes -ModId (Split-Path -Leaf $dir) -Path $f.FullName -Rel $rel
            $hash = [BitConverter]::ToString($sha.ComputeHash($authorBytes)).Replace('-', '').ToLower()
            $parts.Add("${rel}:${hash}")
        }
        if ($parts.Count -eq 0) { return $null }
        # ORDINAL sort, to match Python's sorted(). Sort-Object is culture-aware
        # even with -CaseSensitive, and would order '-', '_' and '/' differently,
        # which silently changes the hash and reports every mod as updated.
        $arr = $parts.ToArray()
        [Array]::Sort($arr, [StringComparer]::Ordinal)
        $joined = ($arr -join "`n")
        return [BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($joined))).Replace('-', '').ToLower()
    }

    $updated = @(); $fresh = @(); $same = 0; $own = @()
    foreach ($mod in (Get-ChildItem -LiteralPath $WorkshopContentDir -Directory | Sort-Object Name)) {
        if ($SestOwnWorkshopIds -contains $mod.Name) { $own += $mod.Name; continue }
        $fp = Get-ModFingerprint $mod.FullName
        if (-not $fp) { continue }
        $name = Get-ModDisplayName -ModDir $mod.FullName
        # PowerShell 5.1 StrictMode throws when a newly subscribed ID is
        # absent from the previous JSON object. Access the property collection
        # directly so an unknown ID is treated as a NEW mod, not an error.
        $record = $baseline.PSObject.Properties[$mod.Name]
        $known = if ($null -ne $record) { $record.Value } else { $null }
        if (-not $known) {
            $fresh += [pscustomobject]@{ Id = $mod.Name; Name = $name }
        } elseif ($known.fingerprint -ne $fp) {
            $updated += [pscustomobject]@{ Id = $mod.Name; Name = $name }
        } else { $same++ }
    }
    $live = (Get-ChildItem -LiteralPath $WorkshopContentDir -Directory).Name
    $gone = @($baseline.PSObject.Properties.Name | Where-Object { $live -notcontains $_ })

    Say ""
    Say ("unchanged since the last export : {0}" -f $same)
    if ($own) { Say ("skipped, SEST's own Workshop item: {0}" -f ($own -join ', ')) }
    if ($updated) {
        Say ""; Say "UPDATED by their authors (re-export to pick the changes up):" Yellow
        $updated | ForEach-Object { Say ("  {0}  {1}" -f $_.Id, $_.Name) }
    }
    if ($fresh) {
        Say ""; Say "NEW subscriptions (not exported yet):" Green
        $fresh | ForEach-Object { Say ("  {0}  {1}" -f $_.Id, $_.Name) }
    }
    if ($gone) {
        Say ""; Say "EXPORTED but no longer subscribed:" DarkGray
        $gone | ForEach-Object { Say ("  {0}" -f $_) }
    }
    if (-not ($updated -or $fresh -or $gone)) { Say ""; Say "Nothing has changed upstream." }
    else { Say ""; Say "To capture: re-run this script without -CheckUpdates, then commit and push." }
    if ($ReportPath) {
        # Relative to where the user stands, not to the process working
        # directory, which .NET keeps separately from PowerShell's location.
        if (-not [IO.Path]::IsPathRooted($ReportPath)) { $ReportPath = Join-Path (Get-Location).ProviderPath $ReportPath }
        [IO.File]::WriteAllText($ReportPath, (($report -join "`r`n") + "`r`n"), (New-Object Text.UTF8Encoding($false)))
        Write-Host "report written: $ReportPath (UTF-8, no byte-order mark)"
    }
    exit 0
}

# --- Export each subscribed mod ---------------------------------------------
# SEST's own published Workshop items are NOT upstream mods and must never be
# exported into mods-source. The 9 Oct 2026 export pulled 3812461539 - the
# published SEST Integration Pack - back into the repo as if it were a third
# party's mod: 1172 files of this project's own build output, which every
# tool here then treated as a competing provider. check_dependencies started
# reporting that SEST packs "need SEST Integration Pack", a dependency on
# themselves, and every who-wins calculation silently counted the pack twice.
# Re-exporting output into the input is circular; the folder is skipped here
# so it cannot come back on the next run. The ids are $SestOwnWorkshopIds in
# lib\common.ps1, shared with sync-sest.ps1 and set-mod-order.ps1.
$modDirs = @(Get-ChildItem -LiteralPath $WorkshopContentDir -Directory |
    Where-Object { $SestOwnWorkshopIds -notcontains $_.Name })
$skipped = @(Get-ChildItem -LiteralPath $WorkshopContentDir -Directory |
    Where-Object { $SestOwnWorkshopIds -contains $_.Name }).Count
if ($skipped) { Write-Host "Skipping $skipped SEST-published item(s) - this project's own output." }
Write-Host "Exporting text configs from $($modDirs.Count) workshop items..."
foreach ($mod in $modDirs) {
    $files = @(Get-ChildItem -LiteralPath $mod.FullName -Recurse -File -Force |
        Where-Object { $TextExtensions -contains $_.Extension.ToLower() -and $RuntimeFiles -notcontains $_.Name.ToLower() -and $_.Length -le $MaxFileBytes })
    $copied = 0; $bytes = 0
    $kept = @{}
    foreach ($f in $files) {
        $rel = $f.FullName.Substring($mod.FullName.Length).TrimStart('\', '/')
        $target = Join-Path (Join-Path $DestDir $mod.Name) $rel
        New-Item -ItemType Directory -Force -Path (Split-Path $target) | Out-Null
        # A _info.ini mark-mods-compatible.ps1 rewrote on this PC exports as
        # its author's own copy, so mods-source stays the authors' files.
        $authorBytes = Get-AuthorModFileBytes -ModId $mod.Name -Path $f.FullName -Rel $rel
        if ($rel -ieq '_info.ini') {
            [IO.File]::WriteAllBytes($target, $authorBytes)
        } else {
            Copy-Item -LiteralPath $f.FullName -Destination $target -Force
        }
        $kept[$rel.ToLower()] = $true
        $copied++; $bytes += $authorBytes.Length
    }
    # Mirror deletions INSIDE the mod too. This loop only ever added and
    # overwrote, so a file the author removed in an update stayed in the repo
    # forever - and every checker kept resolving against it. That is how the
    # repo showed Modern US Navy's usn_ddg_burke_f3.ini and U.S. Navy 2027's
    # usn_rim-162e.ini as present for a whole day after Steam had deleted them,
    # while the game crashed on exactly those two files (19 Sep 2026).
    $modDest = Join-Path $DestDir $mod.Name
    if ($copied -gt 0 -and (Test-Path -LiteralPath $modDest)) {
        $modDest = (Get-Item -LiteralPath $modDest).FullName
        $existing = @(Get-ChildItem -LiteralPath $modDest -Recurse -File -Force)
        $stale = @($existing | Where-Object {
            $relOld = $_.FullName.Substring($modDest.Length).TrimStart('\', '/')
            -not $kept.ContainsKey($relOld.ToLower())
        })
        # A mod's update retires a handful of files, never most of them. Losing
        # more than that means the paths are not lining up (see above) - keep
        # the files and say so rather than destroy the export.
        if ($stale.Count -gt 20 -and $stale.Count -gt $existing.Count / 2) {
            Write-Warning ("  {0}  would remove {1} of {2} exported files - refusing; the copy and the repo are not lining up" -f $mod.Name, $stale.Count, $existing.Count)
        } else {
            foreach ($old in $stale) { Remove-Item -LiteralPath $old.FullName -Force }
            if ($stale.Count) { Write-Host ("  {0}  removed {1} file(s) the mod no longer ships" -f $mod.Name, $stale.Count) }
        }
    }
    # Display name straight from the mod's own _info.ini, read as UTF-8.
    $name = Get-ModDisplayName -ModDir $mod.FullName
    $manifest += [pscustomobject]@{
        WorkshopId = $mod.Name
        DisplayName = $name
        FilesCopied = $copied
        Bytes = $bytes
    }
    Write-Host ("  {0}  {1,4} files  {2,10:N0} B  {3}" -f $mod.Name, $copied, $bytes, $name)
}

# --- Optionally export vanilla definitions -----------------------------------
if ($IncludeVanilla) {
    if ($GameDir) { $game = [pscustomobject]@{ GameDir = $GameDir } }
    if (-not $game) { $game = Find-SeaPower }
    if (-not $game) { Write-Warning "Could not locate the Sea Power game dir; vanilla export skipped." }
    else {
        $sa = Get-ChildItem -LiteralPath $game.GameDir -Directory -Recurse -Depth 2 -ErrorAction SilentlyContinue |
            Where-Object { $_.Name -eq "StreamingAssets" } | Select-Object -First 1
        if ($sa) {
            $vanillaDest = Join-Path $DestDir "_vanilla"
            $files = @(Get-ChildItem -LiteralPath $sa.FullName -Recurse -File |
                Where-Object { $TextExtensions -contains $_.Extension.ToLower() -and $_.Length -le $MaxFileBytes })
            foreach ($f in $files) {
                $rel = $f.FullName.Substring($sa.FullName.Length).TrimStart('\', '/')
                # Skip the installed SEST packs - they are generated from this
                # repo, so exporting them back just duplicates them in git.
                if ($rel -match '^SEST_') { continue }
                $target = Join-Path $vanillaDest $rel
                New-Item -ItemType Directory -Force -Path (Split-Path $target) | Out-Null
                Copy-Item -LiteralPath $f.FullName -Destination $target -Force
            }
            Write-Host "Vanilla definitions exported to $vanillaDest ($($files.Count) files)"
            # The game's own changelog lives beside the executable, not under
            # StreamingAssets, so the loop above never sees it. Copy it in as
            # mods-source\_vanilla\changelog.txt: its first "Build #" line is the
            # game version tools\check_vanilla_drift.py and check_game_version.py
            # read, and the one the repo's baseline (0.8.3 Build 261001) came from.
            $gameRoot = Split-Path -Parent $sa.FullName
            $chg = Join-Path $gameRoot "changelog.txt"
            if (-not (Test-Path -LiteralPath $chg)) { $chg = Join-Path (Split-Path -Parent $gameRoot) "changelog.txt" }
            if (Test-Path -LiteralPath $chg) {
                Copy-Item -LiteralPath $chg -Destination (Join-Path $vanillaDest "changelog.txt") -Force
                # The build line read "0.8.2 Build #358 (23444)" until 28 Sep 2026 and
                # "0.8.3 Build 261001" since; match either, and never call a method
                # on a line that was not found (the 3 Oct export died on exactly that).
                $buildLine = Get-Content -LiteralPath $chg -TotalCount 12 | Where-Object { $_ -match 'Build\s+#?\w+' } | Select-Object -First 1
                if ($buildLine) { Write-Host "Game changelog copied to _vanilla\changelog.txt ($($buildLine.Trim()))" }
                else { Write-Host "Game changelog copied to _vanilla\changelog.txt (no Build line in its first 12 lines)" }
            } else { Write-Warning "changelog.txt not found beside the install; _vanilla\changelog.txt left as it was." }
        } else { Write-Warning "StreamingAssets not found under $($game.GameDir); vanilla export skipped." }
    }
}

# --- Prune mods that are no longer subscribed --------------------------------
# This export only ever ADDED directories. Unsubscribing a mod in Steam left its
# files sitting here forever, and every conflict check kept treating it as
# installed - reporting fights with mods that are not in the game any more. The
# manifest lists exactly what exists right now, so anything numeric that is not
# in it has been unsubscribed. Skip with -NoPrune.
if (-not $NoPrune) {
    $exported = @{}
    foreach ($row in $manifest) { $exported[[string]$row.WorkshopId] = $true }
    $stale = @(Get-ChildItem -LiteralPath $DestDir -Directory -ErrorAction SilentlyContinue |
        Where-Object { $_.Name -match '^\d+$' -and -not $exported.ContainsKey($_.Name) })
    if ($stale.Count) {
        Write-Host ("`nPruning {0} mod(s) no longer subscribed:" -f $stale.Count)
        foreach ($d in $stale) {
            Write-Host ("  - {0}" -f $d.Name)
            Remove-Item -LiteralPath $d.FullName -Recurse -Force
        }
        Write-Host "  (git will show these as deletions - commit them)"
    }
}

$manifestPath = Join-Path $DestDir "_export-manifest.csv"
$manifest | Sort-Object WorkshopId | Export-Csv -Path $manifestPath -NoTypeInformation -Encoding UTF8
Write-Host "`nDone. Manifest: $manifestPath"
Write-Host "Next: git add -A mods-source; git commit -m `"Export mod configs`"; git push"
