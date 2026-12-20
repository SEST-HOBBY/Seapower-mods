# Optional add-ons: isolated candidate profiles (20261220a)

The 20 December capture confirms installed candidate DLLs, not successful in-game
activation. The optional test manifest records the captured native and plugin
hashes. A changed image or DLL inventory fails the preflight. The test catalog
does not certify data, assets, dependency versions, or in-game behaviour.

The standard 229-entry MNO 1.2 profile is unchanged. The generator appends one
isolated group at a time, never silently removes a conflicting baseline item,
and refuses the experimental XXL, the unverified Pacific fork/Extras substitution
and the external Flotilla app. It can produce a profile for the published
Loader, or a local candidate Loader folder in StreamingAssets, replacing only
the first entry without enabling both. AAR requires the local candidate until
the AAR adapter is released. Use the local profile on an isolated installation,
not on the currently running playtest. Confirm no second MNO Loader is enabled.

```sh
python tools/build_optional_profiles.py --candidate-loader \
  --workshop-root /path/to/workshop/content/1286220 \
  --native /path/to/Managed/Seapower-Scripts.dll
```

The preflight checks the selected optional DLL inventory and native DLL. It
does not attest the entire baseline or the presence of non-DLL assets; the
standard profile must already work. Without both path options the result is
offline-only. The tool never writes usersettings.ini.

## Acceptance order

- Baseline MNO on 261216: fresh scenario and GCO save, record Keel report.
- AAR: select the new local-loader AAR profile; restart; expect adapted AAR
  audit `aar-warning=1, locations=3`. Compare a stock tanker/receiver in a
  copied scenario; verify menu, fuel conservation, cancellation and save/reload.
  Do not enable the legacy AAR item. Avoid parallel native/port fuel transfers.
- True Squadron: use AAR KC10 only after AAR passes. The author's test aircraft
  is the stock KC-10; the separately installed McDonnell Douglas KC-10A
  Extender is a different aircraft per the True Squadron readme. Verify
  stock aircraft and independent third-party aircraft both remain present,
  select a serial, load/reload, check visuals and director lights. If the stock
  aircraft is overridden by another roster, stop and inspect its precedence.
- Reefwatch: author-provided Three-sizes, Standard-loadouts, Medium-depth-trial
  and Sprint-check missions first; verify editor, selection, persistence, FPS
  and the two plugins. No GCO purchase list until accepted. Alpha and experimental
  author content stays opt-in.
- Ground Forces (new GCO save): budget, map, save/reload and transition into/out
  of battle; record any regressions. Construction separately using Claude's
  baseline/no-generation/pre-generated sequence. Both only after independent
  passes; keep separate saves and compare economy and map performance.

Stop at exceptions, a held plugin, a second loader, a hash mismatch or unexpected
load order. Record exact profile, timestamps, Player.log and Keel report from
the same session. Return to MNO 1.2 profile (published Loader, optional items
off) before loading original campaign saves. If needed, remove only the local
candidate folder while the game is closed, and delete its test profiles in the
Mod Manager. No Workshop files are changed or shipped.

Pacific 2027 and Extras remain a separate existing feature/substitution review:
the capture's Extras explicitly conflicts with the enabled F-35C alternate
loadouts and subsumes standalone MALD-N and FAMM/MACE. A silent removal or
duplicate DLL suppression alone is not a valid campaign-content migration.
XXL still requires matching experimental XL and Echidna bridge. Flotilla is
an external Windows application and should not be enabled as a game mod.
