# MNO environment inputs (offline)

Python 3.9+, standard library. The converter never downloads anything or edits the game. The optional PowerShell helper is for manual build-time acquisition only. See `docs/mno/gpt/ENVIRONMENT-DATA.md` for the contract, limitations and follow-up work.

From the repo root, run:

```powershell
python -m unittest discover -s tools/environment/tests -v
```

## 1. Obtain private source data

```powershell
$inputDir = Join-Path $env:USERPROFILE 'Downloads\MNO-Weather-Inputs-01'
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tools\environment\download_ibtracs.ps1 -Destination $inputDir
```

The directory must not exist. Default is the global last-three-years CSV (about 12 MB at review time); for a larger historical sample use `-Subset since1980` (about 145 MB at review time). The helper records URL, access date, citation, hash and pending rights. If PowerShell cannot access NOAA, manually download from:

https://www.ncei.noaa.gov/data/international-best-track-archive-for-climate-stewardship-ibtracs/v04r01/access/csv/

Preserve the exact filename, SHA-256 and source metadata. See the helper for the expected JSON fields. Do not mark redistribution approved until rights and scope are checked.

## 2. Select candidate tracks

```powershell
$csv = Join-Path $inputDir 'ibtracs.last3years.list.v04r01.csv'
$source = Join-Path $inputDir 'ibtracs-source.json'
python tools/environment/environment.py list $csv --start 2025-01-01T00:00Z --end 2025-12-31T23:59Z
```

Inspect the returned SIDs, times and basin; a listing is not a promise that every row is convertible. Select an actual SID from the returned data, preferably with 2–64 complete tropical rows. Use `--start` and `--end` to explicitly select a shorter segment. The same window applies to all supplied SIDs. No missing observations are silently filled; no forecast is inferred.

## 3. Produce a private candidate, not a game install

```powershell
$sid = Read-Host 'Enter an actual SID from the list'
$out = Join-Path $env:USERPROFILE 'Downloads\MNO-Weather-Private-01'
$campaign = 'integration/dist/SEST_Integration/dynamic_campaigns/sest-world-regions-2028/campaign.json'
python tools/environment/environment.py convert $csv --source-record $source --sid $sid --out $out --replay-start 2028-10-15T00:00Z --campaign $campaign
```

The replay date shown is an illustrative fictional date, not a recommendation for the selected storm or a forecast. Select a seasonally sensible date yourself. Add `--start <original UTC>` and `--end <original UTC>` if needed. Omit `--replay-start` to preserve historical dates. Repeat `--sid` for additional distinct tracks (16 maximum). Multi-storm replay uses one common time offset, preserving their relative timing. If missing/undefined wind radii are the blocker and a model approximation is specifically wanted, add `--fallback-radius-nm 120` (illustrative only). Missing wind/position or out-of-range values still fail. Modelled values are noted in the receipt. The command uses the existing validator by default when installed at `tools/make_sest_weather.py`. Any actual campaign seam warnings are reported, not silently discarded. The generated folder contains only `sest-weather.json` and `environment-receipt.json`. Do not copy these over game or generated pack files.

After reviewing source rights, record `rights.status = redistribution-approved`, `reviewed_by`, `reviewed_on` and `scope` in the private source record, then use a *new* output path with `--release --campaign $campaign`. This requires the upstream validator to pass with no warnings. It does not authorise a public post.

## 4. Polar preflight

Use the already-downloaded 2016–2025 monthly polyline archive for each hemisphere; it may also be a directory containing monthly ZIPs or shapefiles, but do not include duplicate copies of the same month. These commands only read the source and print JSON:

```powershell
python tools/environment/environment.py ice-check "$env:USERPROFILE\Downloads\nsidc-edges-2016-2025.zip" --pole N
python tools/environment/environment.py ice-check "$env:USERPROFILE\Downloads\nsidc-south-2016-2025.zip" --pole S
```

For a pinned receipt, copy and fill `nsidc-source.template.json` outside the repo with the actual `builder_input_sha256` value (not outer ZIP hash), URL, access date and subset. Supply `--source-record <file>` and optionally `--release` after review. The existing Arctic/Antarctic builders perform the actual scientific geometry and generate tables. This tool does not run or edit them.

No Git pushes, no runtime changes, no extra mandatory dependencies. Source acquisition and real-data tests are still pending.
