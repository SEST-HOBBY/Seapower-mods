# GPT-02 — Offline environmental data, first integration candidate

**Baseline:** GitHub `feature/mno-r16` at `0aefbad21f3f2211a18ff94d6eda8cd91daaf41d` (30 November 2026 Brisbane). GPT-06 is local on Claude's side and is not included in this baseline. Proposed neutral branch: `sest-dev/environment-data`. No branch, push, merge, toolkit change or Steam publication authorised by this package.

## What this package delivers

- `tools/environment/environment.py`: standard-library Python 3.9+ converter for NOAA IBTrACS v04r01 tropical cyclone CSVs into the existing `sest-weather/1` JSON format, with a separate deterministic provenance receipt. It can retain original historical UTC dates or replay selected historical tracks at explicitly chosen scenario dates.
- `tools/environment/tests/test_environment.py`: isolated synthetic fixtures; all test data are invented and never to be treated as weather observations.
- `tools/environment/download_ibtracs.ps1`: optional manual build-time acquisition from NOAA. Intended for Windows PowerShell 5.1; not run here. Never invoked by SETUP or the game.
- `tools/environment/nsidc-source.template.json`: provenance template for the existing polar edge inputs.
- This document and the tool README. No existing files modified, no raw third-party data redistributed, and no game-time network access.

The first adapter is **not** a full weather engine. It does not ingest ERA5/GFS grids, simulate cloud cells, derive extratropical low tracks, predict sea ice or ice-shelf drift, or replace the current DCM environmental model. Those are distinct future work packages. The purpose is a conservative, testable data boundary that can later support the private global explorer and MNO.

## Current R16 contract (verified from source)

`tools/make_sest_weather.py` and `integration/beta-feature-parity/runtime/StormSidecar.cs` accept `format: sest-weather/1`, `storms`, and an optional `note`; no extra fields. Each storm has a unique lowercase ID, printable name, one of Cyclone/Typhoon/Hurricane/Storm, and waypoints, with optional notes. Waypoints accept UTC, latitude, longitude, wind, radius and optional RMW. Limits: 1–16 storms; 2–64 points each; up to 30 days; UTC 1901–2099; latitude -80..85; longitude -180..360; wind 10–185 kt; radius 30–600 nautical miles; optional RMW 5–80 nm and smaller than radius. RMW is all-or-nothing per storm. DCM interpolates tracks to six-hourly points; a campaign seam can truncate the bins' coverage even when a track is structurally accepted. The converter calls the existing validator from the checkout if available, and uses `check_campaign` if a campaign path is supplied. `--release` requires both the campaign and validator, and rejects warnings. The runtime is unchanged.

**Data fidelity decision:** use one agency family (`USA_LAT`, `USA_LON`, `USA_WIND` in one-minute mean knots) rather than silently combine wind averaging periods across agencies. Use only main tropical segments; provisional and spur rows are excluded. Do not invent missing positions/winds, truncate tracks to the cap, clip extreme values, or bridge gaps longer than six hours. Explicit selection of SIDs/time windows is necessary. Coverage includes seven IBTrACS basins where US-agency fields exist; it is not complete coverage of every historical cyclone. A basin selects the display term, not a meteorological intensity assessment. A transition across basins keeps the selected segment's first label.

Reported 34-knot quadrant radii are not DCM's exact definition of the outer edge. The maximum of four reported nonnegative quadrant radii is a deliberately conservative circular gale-extent approximation. If the four radii are incomplete or not meaningful (winds below 34 kt), conversion rejects the row by default. A user may explicitly supply a modelled fixed radius for missing/undefined values only; the receipt identifies every affected point. Reported radii outside runtime limits are rejected rather than clamped. RMW is included only if every point has a valid value; otherwise the entire track uses the existing runtime default, disclosed in the receipt. Track replay changes only timestamps. It is a fictional, time-shifted historical replay, not a forecast, climate projection or evidence of future conditions. No new data are silently inserted into the game.

## Provenance and data lifecycle

A source record pins dataset ID/version, exact source URL, acquisition date, citation, SHA-256, rights status, terms URL and notice. `pending` and `private-only` allow private conversion; `--release` requires `redistribution-approved` plus the reviewer's name, date and scope. These fields record a human decision, not legal verification. The NOAA data are publicly accessible; the multi-agency contribution terms must be reviewed before redistribution. All source data stay outside the repo until the owner decides which derived files to ship. Source receipt and generated sidecar bytes are deterministic for identical input/code/arguments. The receipt records converter hash, source hash, source UTC dates, data transformation, model approximations, and the existing validator's hash/status/warnings. It does not store machine-specific absolute paths. Verify source file hash before and after conversion. The output directory must be new and outside a Git checkout. No archive extraction by the preflight tool.

### State semantics for subsequent adapters

| State | Meaning | Provenance that must travel with the data |
|---|---|---|
| observed | Instrument measurement or observation-derived product at valid time | instrument, provider, processing level, time, units, uncertainty |
| historical-best-track | Retrospective cyclone analysis (implemented here) | IBTrACS version, agencies, original UTC, interpolation/coverage limitations |
| reanalysis | Retrospective model analysis with assimilated observations | model version, valid time, grid and field metadata |
| forecast | Model prediction for a stated future valid time | model, run/initialisation UTC, lead time, grid, valid time |
| climatological | Statistical historical distribution or median | reference period, aggregation and percentile/method |
| historical-replay | Explicitly time-shifted data for a fictional date (implemented here) | original times and replay offset, no claim of future observation |
| extrapolated | Explicit scenario projection beyond data/forecast range | algorithm, base period, assumptions and uncertainty |

Do not collapse these into a single `live` status. Store provenance alongside each layer, not just the world map. Existing NSIDC tables are climatological, even though based on real monthly satellite-derived extent edges.

## Polar sea ice

Current Arctic and Antarctic builders ingest 120 monthly polyline shapefiles per hemisphere (2016–2025) from G02135 v4.0. `ice-check` validates exact monthly completeness, duplicate detection, nested ZIP/single shapefile structure, ESRI header and length. It returns individual SHA-256s and the same aggregate digest definition used by the existing builders: chronological `YYYYMM` ASCII concatenated with the binary SHA-256 of that month's `.shp`, all hashed together. No generated JSON/C# is written. This is an input preflight, not validation of actual polylines, projections or derived ice distribution. Claude runs the existing builders/fixtures and compares the output digest in the accepted checkout. The source-record template uses the **aggregate shapefile digest**, not the outer ZIP's SHA. For south change URL path `north` to `south`, citation subset to southern, and hash accordingly. The NSIDC source citation is mandatory. The 15% extent line describes monthly mean sea ice extent and does not measure shelf boundaries, floe drift, local thickness or a future ice field.

## Next environmental stage: globally uniform, offline field snapshots

Use a provider-neutral cache instead of making Brisbane a special case. Recommended data sources, verified through their official dataset descriptions (30 November 2026):

| Provider/product | Use | Availability and rights |
|---|---|---|
| NOAA NCEI IBTrACS v04r01 | Global tropical storm track histories | Source: https://www.ncei.noaa.gov/products/international-best-track-archive ; DOI https://doi.org/10.25921/82ty-9e16 ; source terms/citation review required before redistribution |
| Copernicus Climate Data Store ERA5 single levels | Historical global atmospheric/wave grids; SLP, 10-m wind vectors, total cloud cover, precipitation, significant wave height, period/direction and SST | Atmosphere 0.25 degree, waves 0.5 degree; hourly; catalogue lists CC BY 4.0. Request only needed fields/time ranges; retain attribution and derived-product notice. https://cds.climate.copernicus.eu/datasets/reanalysis-era5-single-levels ; DOI https://doi.org/10.24381/cds.adbb2d47 |
| NOAA GFS | Captured forecast and analysis grids | NOAA Open Data Dissemination 0.25/0.5 degree recent grids, four cycles/day; retain run time and lead. Check exact product terms. https://www.ncei.noaa.gov/products/weather-climate-models/global-forecast |
| NOAA/NSIDC Sea Ice Index v4 | Historical monthly polar extent inputs, later separate gridded concentration | 25 km source product; cite DOI https://doi.org/10.7265/a98x-0f50 and subset; review dataset conditions. https://nsidc.org/data/g02135/versions/4 |

ERA5 0.25-degree atmosphere is roughly 28 km north/south at the equator, not street-scale cloud detail. Resolution is data resolution, not screen resolution; never imply higher measured precision by upsampling. Globally uniform data first; regional finer resolution only when comparable licensed sources exist for that region and clearly labelled. Separate sea ice from grounded Antarctic/Greenland ice and floating shelves. Shelf geometry and drift need separately sourced products and models; do not derive them from a monthly sea-ice extent line.

Proposed offline architecture: provider adapter -> pinned immutable raw data manifest -> canonical UTC grid/track normalisation -> validation and quality masks -> compressed time/space tiles -> private explorer and runtime-specific exporter. Use signed degrees [-180,180) in canonical storage, explicit UTC and units, and missing-data masks rather than zeros. For forecast grids keep initialisation and lead separately. Ingest numerical vector winds before computing scalar speeds; treat accumulated precipitation correctly using interval and accumulation metadata; circular wave directions require circular interpolation. Avoid temporal interpolation across missing frames. Preserve model-native resolutions and polar masks. No API calls in game. A separate build-time tool can generate field snapshots for the browser; `sest-weather/1` remains a lossy, bounded runtime projection. A front-end rendering the full grids must never represent cyclone-only sidecars as the entire atmosphere.

**Suggested next acceptance**: one 24–72 h global ERA5 window, a captured GFS run, and both historical polar subsets. First verify uniform global coverage, dateline and poles, exact times and field units, missing-value masks, correct precipitation conversion, frame interpolation and repeatability. Use licensed data only. No conversion of gridded fields to extra DCM weather systems until a robust storm tracking method is independently tested. Claude owns runtime integration.

## Integration and evidence

1. Extract the package preserving paths, outside the generated directories. Review the new files; copy them into the checkout without replacing existing files. Use `python -m unittest discover -s tools/environment/tests -v`; the tests live in their own directory and do not add a failing `tools/check_*.py` gate.
2. Acquire an actual NOAA CSV on the owner's PC using the optional PowerShell helper or manual download. Retain the input and receipt privately. See the tool README for exact commands.
3. List candidate SIDs, select a suitable complete tropical segment, then generate a private sidecar into a fresh folder outside the checkout. Run the real `make_sest_weather.py` validator with the actual campaign. In the fictional 2028 campaign use `--replay-start` only when intentionally replaying historical weather. Preserve campaign seam warnings. Do not install or replace an existing sidecar until Claude decides how to combine authored and imported weather within the 16-storm cap.
4. Run the polar preflight on both existing NSIDC input archives. Compare the builder input digests and then run the existing builders/checks in the owner-controlled workflow. Do not copy outputs over generated files manually.
5. Review redistribution rights, confirm campaign warnings resolved, and repeat using `--release` only after authorisation is recorded. This is a data-quality gate, not permission to push or publish.

**Local verification:** 37 Python fixture tests passed; the actual NOAA CSV download failed in this environment (DNS/download unavailable). No real NOAA/NSIDC files, actual checkout execution, PowerShell run, or in-game weather verification here. Existing runtime source was inspected remotely. The first real-data run and existing-validator check are mandatory before integration. No licence rights have been assumed and no generated assets are included.
