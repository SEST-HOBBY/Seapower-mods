# Modern Naval Operations 1.2.2

**Published and verified on Steam.** The publisher confirmed that R4 staged correctly, the complete staged Gallery displayed its photos, Steam publication succeeded and 3-Verify passed. The 21 December 2026 playtest also confirmed that a mission generated after a ship left port loaded without the previous aircraft initialisation error. This result covers one deployment. The original fault in SpeedState.UpdateMachLimit has no confirmed single cause.

[Player changes](STEAM-CHANGE-NOTE.txt) · [Steam page copy](STEAM-PAGES.md) · [Land setup](Optional-DCM-Land/DCM-ADDONS.txt) · [Standard profile](../../../integration/edition/overrides/LOAD-ORDER.txt) · [Land profiles](Optional-DCM-Land/DCM-LAND-PROFILES.ini)

## What shipped

- Item 3849057685 received 30 changed or new files on the installed 1.2.1 edition. R2 through R4 only changed publisher handling of stray Gallery files. Do not rerun Stage, Finish or publication on the completed installation.
- MNO Loader 1.2 (3857664985) remains first and MNO second. Keel 0.9.0 must be enabled. Loader starts the MNO plugins. Each optional extension is its own Workshop subscription. Standard has 229 entries. DCM Land appends Ground Forces and Construction at 230 and 231. No Loader binary release or dependency promotion accompanied this update.
- Global GCO has 218 bases, 328 forces, 59 patrols, 32 key cities and 1,733 purchase entries. Six ports and six airfields received supply links. The [campaign definitions](update/dynamic_campaigns) specify ownership and one initial front per campaign with six divisions. Korea has 26 contact cells and each northern campaign has 19 in High North. See [offline results](Land-check.txt). The northern mask uses the historical USSR region for Russia. The Wilkins field uses a generic model.
- Modern US Navy 690 Wasp deck alignment keeps the two MNO reload flags. The release removed the old measurement block for game rebaking. The publisher recognises the reviewed measurement variant. Keep author model assets external.
- Runtime source lives under [beta-feature-parity](../../../integration/beta-feature-parity). MapPreferences, MissionWeatherMap, StoresLinks and WorldOperations cover map lighting, weather, the ground filter, ship stores and DCM detection. F11 Overview reports assembly presence. Check Keel's running status separately.
- The offline Gallery 13.1 uses schema 6 and 747 credited images with 1,141 profile paths. Release data contains 5,084 units, 2,687 sensors, 185 Task Force prices and 1,733 GCO prices. It uses a CSS header. Do not restore horizon-1920.jpg without source and licence. Keep Weapon Ranges free of scratchpad and Cost-Exchange additions.

## Reproduce and compare before the next update

The branch began from 8f4bbde9. The [receipt](build-receipt.json) records compile-time inputs. Its original status predates the live test. The [R4 manifest](update.json) records the installed 1.2.1 paths and SHA-256 of the 30 update files. Use these records for comparison. The earlier 20261107 manifest is historical.

From the repository root run `python3 docs/releases/1.2.2/verify_release.py` at this release commit. Add `--payload /path/to/R4/update` to check all 30 original files. This command checks the pre-upload bytes. Use the original R4 3-Verify on Windows to allow the measured Wasp variant. A future source change should differ from this frozen receipt.

The [update directory](update) preserves the released campaign definitions, profiles and release telemetry. The canonical Gallery HTML, JavaScript, README and launcher are in [dist](../../../integration/dist/SEST_Integration). The nine land grid binaries, three compiled DLLs and upstream Wasp derivative are identified by hash and are available in the verified install. This archive is intentionally incomplete as a standalone uploader. Preserve the complete installed 1.2.2 item for the next baseline.

## Rebuild the published update

The standard 28-pack build produces the development tree. The Steam edition also carries forward files from the installed 1.2.1 item. Never publish the development tree or the 30-file update directory as a complete Workshop item.

Run these commands from a clean checkout on Linux using Python 3.13, the dependencies pinned in the release workflow and .NET SDK 8.0.428. Set WORKSHOP to the archived Sea Power Workshop exports directory containing the numbered item folders, including the MNO data and Modern US Navy revision 690. Set LOADER to the compatible MNO Loader build directory, REFS to the matching game and Keel references, GRIDS to the verified item or original R4 update folder containing dynamic_campaigns, and OUT to an existing scratch directory outside the checkout and inputs. Use fresh output names.

```bash
python3 tools/build_all.py --from-scratch
bash integration/mno-loader/build-keel-mods.sh "$OUT/plugins" "$LOADER" "$REFS"
python3 tools/tests/test_workshop_122.py
python3 docs/releases/1.2.2/rebuild.py --workshop "$WORKSHOP" --plugins "$OUT/plugins" --grids "$GRIDS" --out "$OUT/update"
```

[Rebuild](rebuild.py) applies the [campaign edits](campaign-edits.json) to the three generated campaigns and the global operations file. The edits include the changes carried forward from 1.2.1. A changed base stops the build before an array edit can target the wrong unit. For future releases, rebase those edits against the new world builder and review the results before updating any hashes.

The script also reapplies two reload flags to the upstream Wasp, drops its measurement section, imports nine hash-checked grid files, takes the three newly compiled plugins and uses the published profile to regenerate Gallery data. The release texts and profiles are frozen inputs. The output directory appears only after all 30 pre-upload SHA-256 checks pass. A fresh Workshop download with newer dependencies can fail these checks. Keep original captures private. Do not substitute a new hash to accept a mismatch.

### Check the whole installation

After Steam finishes downloading, save [Measure-MNO122.ps1](Measure-MNO122.ps1) outside the game and run it in PowerShell. For a different Steam library add `-Item` followed by the full path to folder `3849057685`. The script reads that item and writes one local JSON report beside the script containing relative names, sizes and hashes. It never publishes anything.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$HOME\Downloads\Measure-MNO122.ps1"
```

Run `python3 docs/releases/1.2.2/compare_install.py INVENTORY.json` against the report. Expect 5,893 paths including the 30 R4 files. The checker accepts the one reviewed post-upload Wasp measurement variant. It reports extra local files separately. Keep the inventory from a verified installation and supply it as `--reference REFERENCE.json` for a second comparison of all expected file hashes, including inherited files. The initial inventory alone cannot prove that all inherited bytes match Steam. Use a separate clean subscriber installation for independent confirmation.

### Reconcile the 5,863 inherited files

Run the following from the repository root, using the archived edition plan, the original pre-update capture and the new hash inventory. Omit the last two options for a coverage report without an installed item. The comparison ignores paths replaced by R4 and requires every other path in the edition plan.

```bash
python3 docs/releases/1.2.2/audit_inherited.py local-content-plan.json ARCHIVED_ITEM --installed INVENTORY.json --details
```

The archived capture covers 2,233 inherited files. Of these, 1,896 match the edition plan and 337 differ by SHA-256. The other 3,630 have no pre-update sample. These counts describe coverage, not confirmed defects. Check differences for measurements, local assembly and earlier release changes before altering any source. Keep captures and inventory reports private.

### Development checks

1. `python3 tools/build_all.py --from-scratch` builds 28 packs, computes specs after stat and cost inputs and consolidates. Check `python3 tools/build_encyclopedia_specs.py --check` and `python3 integration/edition/edition_gallery.py --check`. The canonical export had 5,089 units. The published one used the current release load order and available author captures through `tools/build_release_gallery.py RELEASE WORKSHOP --out OUTPUT`. TRAM and Controls & Settings lacked source exports. Recheck them on refresh.
2. Run pack fidelity, vanilla drift, alias bases, weapon employment and preflight --all. The earlier baseline was 8f4bbde9. Previous checks found an upstream missing stdm_base.ini for aces_aim-9m_stdm and 28 unresolved references in five older mission seeds outside the upload. The 29 Gallery and 24 profile, display and world tests passed during preparation. Check the installed Gallery via file URL, including real image rendering.
3. Preserve independent Keel and Loader versioning. AAR Keel, True Squadron, Reefwatch and Ghost Shark XXL remain separate review work. Pacific 2027 portrait reading remains distinct from the upstream full campaign's Extras requirement.

## Reconciliation status

The 21 December reconstruction matched the original R4 update on all 30 SHA-256 hashes using the archived Workshop inputs and grid set. The three rebuilt Keel plugins matched the receipt. The published Gallery has 5,084 units. The campaign copy of MenuBackground now uses the same existing binary as its source, consolidated output and the captured pre-update Workshop item.

All 28 development packs built from scratch. The release step then reproduced the original update byte for byte. Local checks passed for pack fidelity, game version, dependency order, vanilla drift (including the 22 October baseline), weapon employment, Gallery data and edition overrides. The 29 Gallery tests, six release tests and three preflight tests passed. These results cover the local checks listed here. The inventory and clean-output discrepancies below remain open.

The alias check reported a missing upstream `stdm_base.ini` for `aces_aim-9m_stdm.ini`. Preflight checked 13,161 references across 50 mission seeds and reported 28 dangling references in five older seeds. No editor-crash condition or unresolved pylon store was detected. The read-only command now caches repeated file lookups for one run. Its report matched the archived preflight report byte for byte.

The release profile test checks the 227 required IDs, the order of both MNO items, the land additions and the standard restore block. The separate historical export inventory still fails. Its manifest has 216 IDs, the source directory has 231 and the development catalogue has 232. Never use those totals as the subscriber count or rewrite the export manifest from an incomplete checkout. The published profile is the installation reference.

Before tagging, compare the carried-forward paths against a verified subscriber inventory. A fresh generic build changes two navy emblems and the battle briefing manifest input hashes. Preserve the existing release assets until compared. The briefing image containers themselves rebuilt identically.

## Priorities for the next maintainer

1. Check DCMBuildings.dll and DCMGroundForces.dll in Keel with standard, each extension alone and both. Start new Theatre Commander careers with new rules. Record building queues, points, division purchases and assignments before and after a save, reload and battle. Investigate a Loader change only if startup evidence identifies a Loader issue.
2. Repeat Karlskrona versus Muharraq performance measurements at 1x and 5x, overlays on and off. Preserve game-clock and real-time deltas. The earlier multi-second fixed steps remain unattributed. Test second-monitor colours and independently pinned map lighting. Avoid changing simulation timing to hide stalls.
3. Retest deployment and timer-generated battles across more bases, saves and aircraft mixes. If the failure returns, preserve the generated mission, save, Player.log and Keel log before restarting. Recheck prior 052c_hull.obj and oto127.obj measurement warnings on the next author refresh.
4. Validate strategic city ownership, reinforcement behaviour, coastline placement and supply routes in play. Wider African, South American and Antarctic logistics, regional alerts and dynamic SAR remain subject to further validation or implementation.

## Follow-up from publication

- The 20 December Keel capture predates final release verification. It reported MNO Compat 1.0.0, Dynamic Campaign Mod 1.0.6, Expanded Ground Forces 2.7.1 and Buildings 0.9.2 running together. The earlier load order had both optional items enabled at 230 and 231. Recheck the live career and persistence before changing Loader.
- The publisher confirmed the measurement warning recurred during the 1.2.2 upload. The missing paths were `assets/ships/055/052c/052c_hull.obj` for `plan_type_055_2020.ini` and `assets/models/oto127/oto127.obj` for `rnn_ddg_zeven.ini`. The upstream vessel files from Modern PLAN Systems (3775128499) and Euromod Modern Dutch navy (3444379330) reference these meshes. Earlier captures show those providers enabled. The exports do not establish whether the OBJ files existed at upload time. Check installed filenames, case, paths, enabled providers and in-game visuals before changing references. Neither vessel was replaced by the 30-file update. Do not repeat publication for this warning.
- The later Gallery COMPLETE patch conflicts with 1.2.2 sources and contains older release records. Review its new programmatically drawn masthead and tests separately. It is outside the verified Steam release.
