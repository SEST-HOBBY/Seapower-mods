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

1. Start from the verified Workshop installation. Compare it against this release record before carrying forward changes. Do not replace the release with the raw canonical dist. Move the final campaign data into the world builders and compare the output with all three stored JSON files and the grid sets from the verified install before retiring the overlay.
2. `python3 tools/build_all.py --from-scratch` builds 28 packs, computes specs after stat and cost inputs and consolidates. Check `python3 tools/build_encyclopedia_specs.py --check` and `python3 integration/edition/edition_gallery.py --check`. The canonical export had 5,089 units. The published one used the current release load order and available author captures through `tools/build_release_gallery.py RELEASE WORKSHOP --out OUTPUT`. TRAM and Controls & Settings lacked source exports. Recheck them on refresh.
3. Run pack fidelity, vanilla drift, alias bases, weapon employment and preflight --all. The earlier baseline was 8f4bbde9. Previous checks found an upstream missing stdm_base.ini for aces_aim-9m_stdm and 28 unresolved references in five older mission seeds outside the upload. The 29 Gallery and 24 profile, display and world tests passed during preparation. Check the installed Gallery via file URL, including real image rendering.
4. Preserve independent Keel and Loader versioning. AAR Keel, True Squadron, Reefwatch and Ghost Shark XXL remain separate review work. Pacific 2027 portrait reading remains distinct from the upstream full campaign's Extras requirement.

## Priorities for the next maintainer

1. Check DCMBuildings.dll and DCMGroundForces.dll in Keel with standard, each extension alone and both. Start new Theatre Commander careers with new rules. Record building queues, points, division purchases and assignments before and after a save, reload and battle. Investigate a Loader change only if startup evidence identifies a Loader issue.
2. Repeat Karlskrona versus Muharraq performance measurements at 1x and 5x, overlays on and off. Preserve game-clock and real-time deltas. The earlier multi-second fixed steps remain unattributed. Test second-monitor colours and independently pinned map lighting. Avoid changing simulation timing to hide stalls.
3. Retest deployment and timer-generated battles across more bases, saves and aircraft mixes. If the failure returns, preserve the generated mission, save, Player.log and Keel log before restarting. Recheck prior 052c_hull.obj and oto127.obj measurement warnings on the next author refresh.
4. Validate strategic city ownership, reinforcement behaviour, coastline placement and supply routes in play. Wider African, South American and Antarctic logistics, regional alerts and dynamic SAR remain subject to further validation or implementation.

## Follow-up from publication

- The 20 December Keel capture predates final release verification. It reported MNO Compat 1.0.0, Dynamic Campaign Mod 1.0.6, Expanded Ground Forces 2.7.1 and Buildings 0.9.2 running together. The earlier load order had both optional items enabled at 230 and 231. Recheck the live career and persistence before changing Loader.
- The publisher confirmed the measurement warning recurred during the 1.2.2 upload. The missing paths were `assets/ships/055/052c/052c_hull.obj` for `plan_type_055_2020.ini` and `assets/models/oto127/oto127.obj` for `rnn_ddg_zeven.ini`. The upstream vessel files from Modern PLAN Systems (3775128499) and Euromod Modern Dutch navy (3444379330) reference these meshes. Earlier captures show those providers enabled. The exports do not establish whether the OBJ files existed at upload time. Check installed filenames, case, paths, enabled providers and in-game visuals before changing references. Neither vessel was replaced by the 30-file update. Do not repeat publication for this warning.
- The later Gallery COMPLETE patch conflicts with 1.2.2 sources and contains older release records. Review its new programmatically drawn masthead and tests separately. It is outside the verified Steam release.
