# Modern Naval Operations (MNO)

The source of **Modern Naval Operations (MNO)**, a modernisation and integration mod for
**Sea Power: Naval Combat in the Missile Age**: custom loadouts, upgrade variants,
cross-mod fixes, corrected unit and weapon figures, campaigns and missions, built over
**227 Workshop mods** and shipped as one Workshop item.

**Published: MNO 1.2** (19 Dec 2026), Steam Workshop item **3849057685** (public, 5,878
files, SEST Runtime 1.14.0). Its Required Items are the 227 Workshop mods in
`integration/edition/overrides/REQUIRED-MODS.txt` plus **MNO Loader** (3857664985), whose
own Required Item is **R.A.T.S. Keel** (3835527459). The collection *Modern Naval
Operations | Required Mods* (3812390790) holds the same items plus MNO, for Subscribe to all.

The load order is the one players are given in `integration/edition/overrides/LOAD-ORDER.txt`:
**MNO Loader at the very top, MNO directly below it, then every other mod.** MNO's unit and
campaign files are whole-file replacements, so anything above it wins instead; MNO Loader
has no data files and must sit above MNO, or Keel reports load-order warnings. SEST's code
(Runtime Fixes, Contacts Fix, Identify Data Paths) loads through Keel and MNO Loader; no
SETUP step is needed. The retired *SEST Integration Pack* item (3812461539) is never
updated again.

Built and tested on both current Sea Power builds with Keel 0.9.0: the default public
version 0.9.3-261116 and the stable public beta 0.9.3-261216b. A few features need the
beta's game code (weather along each line of sight, the topographic map on planning maps,
F11 totals, UI Follow-up) and stay off on 261116. Every SEST plugin checks the game build
it runs on, so on an unreviewed build the data and campaigns load while SEST's code holds
back what it cannot do.

## Downloads and current status

- [Modern Naval Operations — Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3849057685)
- [MNO Loader — companion item](https://steamcommunity.com/sharedfiles/filedetails/?id=3857664985)
- [Required Mods collection](https://steamcommunity.com/sharedfiles/filedetails/?id=3812390790)
- [Player manual](docs/mno/manual/MNO-MANUAL.md) · [Current feature overview](docs/FEATURES.md) · [Playtest guide](docs/play-test-guide.md) · [Load order and paste-in profile](integration/edition/overrides/LOAD-ORDER.txt)

**Release branch:** `feature/mno-r16` (the repository default). The public Steam release remains **1.2**. The 1.2.1 candidate adds an optional [DCM Land profile](integration/edition/DCM-ADDONS.txt) for Expanded Ground Forces and Construction. Live campaign validation is pending; do not treat unreleased branch changes as published features.

**Standard GCO in the 1.2.1 candidate** includes 206 bases and 15 civilian shipping lanes. The additions cover Auckland, Sydney, Townsville and Whenuapai, Tasman shipping, Brazilian and African waters, Cape Horn and Southern Ocean map labels. Start a fresh campaign for these changes. The regional expansion works independently of DCM Land. F11 highlights recent friendly dispatches. Casey and McMurdo are reference labels. Research missions and automated crossing alerts remain design work. See the [regional scope and tests](docs/mno/reviews/gco-regional-scope.md).

**Optional integration review (20 Dec 2026):** the candidate AAR Keel adapter, True Squadron KC-10A, Reefwatch and both DCM extensions passed initial offline checks. They are not new Required Items and are not yet accepted for public gameplay. Pacific 2027 commander portraits are already implemented in 1.2 when its campaign assembly is loaded; Extras is an upstream Required Item for playing the full Pacific 2027 campaign, but not a portrait-file dependency in MNO. See [Pacific 2027: portrait-only testing vs. the full campaign](docs/mno/PACIFIC-2027-PORTRAITS.md). Ghost Shark XXL remains experimental and requires a verified matching XL/bridge version.

## Build and developer reference

How a release is put together:

* `tools/build_all.py --from-scratch` builds every SEST pack and `tools/consolidate_packs.py`
  merges them into `integration/dist/SEST_Integration/` (the canonical pack).
* `integration/edition/build_edition.py` composes the Steam upload from it: the canonical
  files minus what the content audit leaves out, plus `integration/edition/overrides/` and
  the three Keel DLLs (`integration/mno-loader/build-keel-mods.sh`).
* The game's own uploader (Mod Manager, Create Mod, Update Existing) publishes it; it
  measures unit silhouettes on the way. Nothing in this repository uploads to Steam.
* `tools/workshop_watch.py` (and the daily *Workshop watch* Action) reports Required Items
  that were removed, renamed or updated, and which MNO units, campaigns and loadouts
  depend on each, before players find out.
* `integration/stat-fixes/` holds **SEST Stat Fixes**: published figures, each with its
  source, for the unit and weapon values the 18 Dec 2026 audit
  (`integration/references/`) found wrong.
* `docs/mno/` holds the 1.1 integration review, owner decisions, GPT's review notes and
  the permission records.

**[docs/FEATURES.md](docs/FEATURES.md)** describes current features and preserves the earlier detailed feature reference; **[docs/play-test-guide.md](docs/play-test-guide.md)** covers current release playtesting. Combat Cost Tracker compatibility is documented in **[docs/combat-costs/README.md](docs/combat-costs/README.md)**. The private fleet, weapons and forward-UAV revision is documented in **[docs/playtest-20261020.md](docs/playtest-20261020.md)**.

Everything here is built around interoperability: a mod is known by three names — a
catalog slug (`us-naval-aviation`), a Steam Workshop id (`3737267013`, which names its
`mods-source/` export and its load-order token), and the display name the Mod Manager
shows — and `data/mod-catalog.json` is the table that joins them, including the
`local_packs` registry of the 27 SEST source packs.

## Layout

> Developer commands and older campaign notes below document the source tree and earlier builds. For installation of the current Workshop release, follow the player manual and load-order profile above; do not use legacy SETUP or sync instructions.

| Path | Contents |
|---|---|
| `data/mod-catalog.json` | **The registry.** Per mod: slug, `workshop_id`, faction, type, status, dependencies, overlap facts. Plus `local_packs`, the SEST pack roster with build order |
| `data/load-order.tokens.txt` | **The load order.** One token per line; what `set-mod-order.ps1` writes into `usersettings.ini`. The consolidated pack is the single tier-0 entry |
| `data/active-mission.txt` | The mission the tooling works on when you do not name one |
| `data/raw-workshop-list.txt` | The raw subscription list as pasted on 23 Aug 2026 (109 items); the catalog and the load order are current |
| `docs/` | Generated catalog and load-order docs, conflict watchlist, design notes, setup runbook |
| `docs/campaigns/<campaign>/` | One folder per campaign (`southern-watch/`, `southern-reach/`, `red-line/`, `sulu-line/`, `makran-line/`): the design bible, the build notes — including what the campaign has **not** been shown to do — the play-test card and, for `southern-watch/` and `southern-reach/`, the procedure that lines the gaming PC up with the branch; `southern-watch/` also holds the Workshop publishing procedure |
| `integration/<pack>/` | One SEST pack per topic: a builder plus its generated `SEST_*` output |
| `integration/dist/SEST_Integration/` | **The deployable** — all packs merged by `tools/consolidate_packs.py`; the only thing the installer copies into the game |
| `integration/mission-seeds/` | The early scenarios, editor saves and sandboxes the side operations are refined from, and the scripts that refine them. Never installed: every mission SEST ships is in the campaign pack |
| `integration/campaign/` | **Five native Task Force Mode campaigns in one pack.** *SEST Southern Watch* (twelve main missions, ten optional operations, two contingencies, eleven dispatches), *SEST Southern Reach* (two chapters, 26 missions, 20 story pages; its data lives in `southern_reach/`) *SEST Red Line* (six missions from the other side, two optional operations and a contingency; `red_line/`) *SEST Sulu Line* (seven Philippine Navy missions with no free rearm and three optional side operations; `sulu_line/`) and *SEST Makran Line* (four Pakistan Navy missions against Meridian's armed merchants and trawlers; `makran_line/`), built so that every enabled mod is reached by something one of them places or prices |
| `mods-source/` | Byte-faithful export of every subscribed mod's text configs, plus `_vanilla/` |
| `tools/` | Builders, checkers, generators, and the PowerShell scripts that talk to the game |

The 27 packs, as `local_packs` lists them: `SEST_A10C_Plus`, `SEST_ADF_Persistent_ISR`,
`SEST_Allied_Fixes`, `SEST_B52_ARRW`, `SEST_Collection_Fixes`, `SEST_F-15EX_Revamp`,
`SEST_F-35C_JATM`, `SEST_F16CM_JATM`, `SEST_Growler_NGJ_MALICE`, `SEST_Intercept_Model`,
`SEST_JMSDF_Mogami`, `SEST_RAAF_Bases`, `SEST_RAAF_F-35A_JATM`, `SEST_RAAF_Wedgetail`,
`SEST_RAN_Fleet`, `SEST_Rafale_F5`, `SEST_Raptor_Squadrons`, `SEST_Replenishment`,
`SEST_TacMap_Colors`, `SEST_Cross_Deck` (allied decks operate the similar allied
aircraft), `SEST_Gallery`, `SEST_Name_Fixes`, `SEST_World_Campaign` (the Dynamic Campaign
Mod's world campaign), `SEST_Modern_Aircraft` (the modern aircraft review: hidden
loadouts restored, altitude presets, F-15E/EX flight data, new loadouts), `SEST_Combat_Costs` (documented USD catalog compatibility),
`SEST_Stat_Fixes` (sourced unit and weapon figures from the 18 Dec 2026 stat audit, one `#!extend` each),
`SEST_Aerial_Refuelling` (tankers that give fuel from where their models put the hose or boom, at published
rates, with booms that move, and every aircraft that carries a probe or receptacle able to receive; one `#!extend` each)
and `SEST_Campaign` (the five campaigns; from a window their story names - Weapons Free
and Tasman Crossing in the two RAN campaigns, the first in Red Line - every force
allocation offers the whole roster with the allied fleet - carriers, amphibious and supply
ships, escorts, and the allied aircraft a mission can fly - or in Red Line the PLAN's Type
901 and 903A supply ships; the windows before it keep the story's own lists. The Open
Allocation twins that sold each campaign's whole roster from the first window were retired
from the pack on 21 Oct 2026, the standard campaigns took on what they did, and the
builder keeps them as an opt-in for a world-wide campaign). Consolidated, they are 4,591 files in `integration/dist/SEST_Integration/` (14 Nov 2026, on the game's 0.9.0 files); `tools/refresh_upload_manifest.py` lists them in the release's upload manifest.
`SEST_Zumwalt_CPS` was retired on 20 Sep 2026, when Modern US Navy fixed what it patched. `SEST_Rafale_F5` was retired for one build on
3 Oct 2026, the Rafale mod it patched having left the collection, and rebuilt the same
evening on the French Air Force mod, which ships the same Rafales (`docs/packaging-and-recovery.md`).

## Commands

Linux / repo side:

```bash
python3 tools/build_all.py --from-scratch   # rebuild all 27 packs + the consolidated dist;
                                            # a clean `git status` after = the regression gate
python3 tools/preflight.py                  # resolve every reference the active mission makes
python3 tools/preflight.py --all            # every deployed mission: fails on the editor crash, lists the rest
python3 integration/mission-seeds/fix_loadout_variants.py --all --write   # sweep that crash out of them
python3 integration/mission-seeds/restore_roe.py --mission "<name>" --write  # put back the Hold/Tight an editor save turned Free
python3 -m unittest discover -s tools/tests -p 'test_*.py'             # the tools' regression tests; runs the PowerShell ones below too when pwsh is installed
pwsh -File tools/tests/test_scan_ui_assets.ps1  # the UI-asset scan's name extraction, on synthetic files (Windows PowerShell runs it too)
pwsh -File tools/tests/test_set_mod_order.ps1   # SEST's Workshop item against the local folder in the mod order, on a stand-in settings file
pwsh -File tools/tests/test_sync_sest_guard.ps1 # the sync stops while the Workshop copy of SEST is on disk, and goes on with -SkipInstall
pwsh -File tools/tests/test_common_helpers.ps1  # Steam's acf record read, a log kept whole or head-and-tail, the Workshop copy found
pwsh -File tools/tests/test_export_check_updates.ps1  # -CheckUpdates skips SEST's item and writes its report as UTF-8
python3 tools/check_inventory.py            # mods-source agrees with its export manifest (red on four line-ending mods until renormalised)
python3 tools/check_alias_bases.py          # every #!alias / #!extend base resolves (after each export)
python3 tools/check_vanilla_drift.py        # what changed in the game's own files since the last export, and what here depends on it
python3 tools/check_game_version.py         # every SEST pack declares the installed game's version; which mods' ranges exclude it (reviewed ones reported, new ones failed)
python3 tools/check_load_order.py           # every SEST override still outranks its target, in the canonical order and the captured live one
python3 tools/check_dependencies.py         # every pack's upstreams exported and ordered (stores, rosters, system names)
python3 tools/check_scenarios.py            # the carved NF3 scenarios' counts, formations and section numbers
python3 tools/check_stale_phrases.py        # retired claims (the pre-reveal AIM-424) stay out of builders and packs
python3 tools/check_mod_conflicts.py <id>   # what a newly added mod would collide with
python3 tools/audit_beta_map_geometry.py    # read-only globe-beta screen: positions by latitude, 180 crossings, map-centre distance (docs/beta-globe-readiness-20261027.md)
python3 tools/check_system_names.py         # pack-added SystemName refs a rival mod's definition could win (report)
python3 tools/check_weapon_employment.py    # every mount can fire what it carries (inherited upstream defects reported)
python3 tools/check_pack_fidelity.py        # every SEST_Replenishment file is its upstream plus only the intended lines
python3 tools/check_reloadable.py           # what still cannot be reloaded at sea, and why (report)
python3 tools/check_campaign_coverage.py    # every enabled mod still reached by the campaigns (the pack union)
python3 tools/survey_attack_altitudes.py    # anti-air altitude bands against the 5% out-of-band ceiling (after each export)
python3 tools/make_intercept_ab_builds.py   # two deployables differing only in damage.ini, for the in-game intercept test
python3 integration/campaign/build_pack.py --dry-run --campaign southern-reach --only TS09   # one mission through every gate, nothing written
python3 tools/generate_catalog.py           # docs/mod-catalog.md      <- data/mod-catalog.json
python3 tools/generate_load_order.py        # docs/load-order-full.md  <- catalog + tiers
```

Gaming PC (PowerShell, from the repo root, `-ExecutionPolicy Bypass` because a default
Windows install refuses unsigned local scripts):

```powershell
powershell -ExecutionPolicy Bypass -File .\tools\install-sest-packs.ps1        # deploy SEST_Integration
powershell -ExecutionPolicy Bypass -File .\tools\set-mod-order.ps1 -AddMissing # game CLOSED: apply order
powershell -ExecutionPolicy Bypass -File .\tools\export-mod-configs.ps1 -IncludeVanilla  # refresh mods-source/
```

The installer no longer copies missions into `user_missions`: every SEST mission is in the pack,
and the seeds under `integration/mission-seeds/` stay in the repo (it moves the copies it made
before 17 Oct 2026 into `Documents\SEST-retired-missions`, once). A seed edited in game comes back
with `tools\import-mission.ps1`, which also puts back the `Hold`/`Tight` weapon status the editor
turns into `Free` on save, and goes back in with `refresh-mission.ps1 -Install`;
`install-sest-packs.ps1 -PurgeBackups` clears the
old `* backup-*.ini` copies out of the game once, and `tools\clean-backups.ps1` (preview with
`-WhatIfOnly`) clears every other backup copy, orphaned `_briefing` folder and all but the newest
three `usersettings.ini.bak_*` files. `set-mod-order.ps1` itself now keeps only the newest three. The exporter mirrors deletions inside each
mod, so a file an author removed leaves `mods-source/` too: review its deletions in
`git status` before committing. The mirrored 27 Sep export cleared the leftover
files, but `check_inventory.py` stays red on four mods whose committed files lost their CRs,
until each is renormalised (`git add --renormalize mods-source/<id>`):
`docs/packaging-and-recovery.md` (Known red) lists them and the one campaign unit that had
been resolving only through a leftover file.

`tools\quiet-mod-debug.ps1` turns off debug switches that Workshop mods ship switched on -
so far the PLA & PLAN & PLAAF AEP's `debug.ini`, whose logging on every physics tick froze
Steel Highway once BepInEx was installed. A mod update puts the author's file back, so
`sync-sest.ps1` runs it on every sync. `capture-context.ps1` also copies BepInEx's own
`LogOutput.log`, where the code mods write, whole (head and tail with a marker line over 50 MB).

`tools\mark-mods-compatible.ps1` stops the Mod Manager's start-up warning that mods are not
compatible with this game version, on this PC only. It applies the players' SETUP's own rule,
the `Compat*` functions in `integration/campaign/setup/sest-setup.ps1`, which follow Sea Power
0.8.7's `ModCompatibility.Matches`: an `ExactVersion` must equal the game's version; otherwise an
`ApproximateVersion` must be MAJOR.MINOR.PATCH with the game's MAJOR and MINOR and a PATCH no
higher than the game's. A mod made for an older game version (68 on 18 Oct 2026, last set for 0.4
to 0.7) has that one value set to the game's MAJOR.MINOR.0. Marks are renewed after a game update;
if the game goes back a version, the author's kept file decides. A mod made for a newer game
version is named and left alone, unless SETUP's reviewed list names it (THE REDFOR MOD, data
only). The authors' own files are kept under `%LOCALAPPDATA%\SEST\compat-originals`,
`export-mod-configs.ps1` exports those, so `mods-source/` and the update check still see the
authors' files, and `-Restore` puts them all back. `sync-sest.ps1` runs it on every sync, since a
mod update puts the author's file back. Players get the same from the pack's SETUP.

`docs/setup-runbook.md` is the full walkthrough.

## The campaigns

`integration/campaign/` builds five campaigns into one `SEST_Campaign` pack. The
first is **SEST Southern Watch — The Northern Lifeline**:
twelve connected missions in October–November 2028 in which Australia and its
regional partners keep the northern sea routes open, ten optional operations
(six of them the side operations in `docs/campaigns/side-operations.md`)
and two contingencies that the core reads back, plus eleven dispatches
(allied rotations, an opposing-force passage, a weapons range, an openly
speculative 2034 branch and a 1988 exercise). `docs/campaigns/southern-watch/`
holds the design bible it was built from and the build notes.

The second is **SEST Southern Reach — Tasman Shield**: 26 missions in two
chapters, December 2028 to March 2029. *Southern Reach* (SR01–SR12) escorts the
Antarctic resupply season from Storm Bay to the ice edge at 60°S against a
"fisheries protection" group and a Russian boat; *Tasman Shield* (TS01–TS12,
with an optional pair and an optional defector escort, TS11A) fights the same
group through Fiordland, Cook Strait, the Tasman, Bass Strait and the Bight to a
ceasefire. Twenty campaign variables carry the consequences forward — a boat
sunk under the Tasman is absent from the Southern Convoy, an approach not held
reinforces the group off Sydney. Every position was proved against a Natural
Earth coastline (`integration/campaign/geo/`), because nothing in this repo had
sailed that water before. `docs/campaigns/southern-reach/` holds its bible,
build notes, test card and the review that was run on it before it was committed.

The third is **SEST Red Line — The Other Watch**: six missions and an epilogue, November
2028 to February 2029, played by the Chinese carrier group commander both of the others
only hear on the radio. He puts a class on the submarine trailing his carrier,
escorts fuel into the Biak enclave, builds the picture of a convoy, stops the
one ship in his company that wants the war back in the first hours of the
ceasefire, and in the south passes a Poseidon barrier and meets a tender off
Fiordland without being classified. Three side operations (20 Oct 2026) put a
class on the boat nobody has claimed, name the Japanese escorts coming south
and race an Australian patrol vessel to a J-15 pilot in the water; the first
changes what the next mission shows (the second's carry-over is held until
it is proven in game). Every mission is won by restraint,
escort or evasion, and each victory is written to fit the other two
campaigns' story whatever happens in it. `docs/campaigns/red-line/` holds its
bible (with the timeline against both), build notes and test card.

The fourth is **SEST Sulu Line — The Island Road**: seven missions, October to
November 2028, the same six weeks as Southern Watch at the other end of the
archipelago. A Philippine-led task group, with a Royal Thai Navy detachment and
later one RAN frigate, escorts convoys down the Sulu side of Palawan, fires for
the Marines on Jolo, runs the resupply boat into Ayungin Shoal without a shot,
hunts a gun-runner in the Celebes Sea, silences a Silkworm battery on the
Aborlan coast and holds the Balabac Strait against the PLAN southern surface
group on 23 November. **There is no free rearm**: what a ship fires comes back
only from a supply ship the player bought and kept afloat (BRP Tarlac or Davao
del Sur, HTMS Chula, or an MSC C8 charter, all working suppliers in SEST
Replenishment At Sea), alongside at sea, or from the escorted charter in
Service at Sea. Supply ships are sold in three windows only.
`docs/campaigns/sulu-line/` holds its notes and test card.

The fifth is **SEST Makran Line — The Fuel Road** (11 Nov 2026, not yet run in
game): four missions, 24 October to 14 November 2028, in the North Arabian Sea
inside Southern Watch's six weeks. A Pakistan Navy task group, Task Force 88,
keeps the tanker road from the Gulf to Karachi open against the Meridian
network's armed merchants and trawlers - the only opponent; no Indian or
Iranian state unit is placed. It escorts two tankers to the Karachi pilot
station, clears the Gwadar anchorage of three armed trawlers and an armed
freighter hidden among the merchants, trails Meridian's mothership with the
submarine PNS Hangor, and brings the last convoy into Port Qasim while the
mothership is sunk or made to heave to. The roster is the Pakistani Pack's
(the Tughril class, PNS Alamgir, the Z-9CE and the pack's Sea King, the
JF-17 and ZDK-03); there is no Pakistani supply ship in the collection, so every force
allocation rearms. `docs/campaigns/makran-line/` holds its bible and test card.

All five run on the game's **native Task Force Mode**, the same system the stock
Pacific Strike campaign uses: you requisition a task force from a priced
roster (`player_task_force_roster.ini`), and losses, damage, magazines and
crew experience carry forward. Every key was read out of the exported stock
campaign before it was used, and every price is checked against the variant or
squadron the winning file actually offers — a price naming a fit the hull no
longer has fails the build. None of the economy has been exercised in game;
each campaign's `build-notes.md` says so in detail.

Its point is coverage. 200 Workshop mods are a lot of content to own and never
see, so the campaigns are built so that **every mod in the canonical load
order, and every SEST pack, is reached by something one of them places** — and
"reached" is
computed the way the game resolves files, not from the folder list:

| class | what it means |
|---|---|
| `unit` | the mod's copy of the placed unit's file wins the load order |
| `variant` / `squadron` | it wins the `_variants` / `_squadrons` file a placed or sold unit uses |
| `store` | it wins an ammunition file a placed or sold unit's loadout hangs |
| `roster` | the requisition roster prices it, so the player can buy it |
| `asset` | it wins a file in a model folder a placed or sold unit's file loads |
| `library` | it wins nothing a mission can name — UI, effects, a bare dependency marker — and applies install-wide |
| `shadowed` | everything it ships is outranked; nothing it contains can load |

`docs/campaign-coverage.md` is the generated table, one row per mod.
`tools/check_campaign_coverage.py` re-derives the whole thing from the **built**
mission files, so it keeps telling the truth after a mod update the builder's
roster has not caught up with. Positions are never invented: every sea and land
station snaps to a point some already-loading mission put a unit of that kind
on. What none of this proves — that the missions load, that helicopters
recover, that a replenishment transfer moves what it is tuned to — is listed in
`docs/campaigns/southern-watch/build-notes.md`.

## Keeping the gaming PC in line

The PC deploys from the branch `data/deploy-branch.txt` names, `beta`;
`sync-sest.ps1` refuses any other. Work lands on `dev` and moves to `beta` for
the PC check and the Workshop upload; `steam` is what is live
(`docs/BRANCHES.md`). The whole update loop is one command with the game closed:

```powershell
powershell -ExecutionPolicy Bypass -File .\tools\sync-sest.ps1
```

It pulls, builds nothing (the committed packs are the builders' own output),
copies `integration\dist\SEST_Integration` into StreamingAssets, rewrites the
load order, and hashes every deployed file back against the commit. The
step-by-step, with what each line of its output means and how to bring another
session's branch in first, is `docs/campaigns/southern-reach/install-alignment.md`.
Its *When something is wrong* table covers the usual faults, including code mods
that do not load (Coordinated Strike Tool's planner not opening on F8 means Anchor
Chain's preloader needs its manual install).

## Why one pack

A SEST patch is a whole-file replacement that must sit **above** the mod it patches; if
anything outranks it, the patch silently does nothing. Separate packs meant
one chance per pack for a reshuffle to break one — which is exactly how a pack once went
inert unnoticed. Consolidated, tier 0 is a single entry and that failure class is gone
by construction. The per-pack sources remain the build units; `tools/consolidate_packs.py`
merges them with hard errors on any conflict (identical files dedupe, language and
systems files merge key-by-key the way the game itself merges them across mods).

## Adding a pack

1. Create `integration/<name>/` with a builder that writes `SEST_<Name>/`.
2. Register it in `local_packs` in `data/mod-catalog.json` (add `build_after` if it reads
   sibling pack output). That alone consolidates it into `SEST_Integration` on the next
   `build_all` and deploys it with the installer — the load order does not change.
3. Loadout-name keys are global across mods: prefix yours (`SEST_...`) or the
   consolidator will fail the build on the first clash — that check exists because two
   unprefixed keys were silently fighting over display strings in-game.
4. `python3 tools/build_all.py --from-scratch` then the four checkers must be green.

## Rebuild after every export

A pack forks the upstream file it patches, so it freezes everything else in
that file at the export it was built from: an update to the mod underneath is
masked until the pack is rebuilt. Most packs fork a handful of files. **SEST
Replenishment At Sea forks about three hundred** — every modern hull with a
magazine-less launcher across Red Storm Arsenal, Modern US Navy, U.S. Navy
2027, the PLAN packs, Russian Navy 21, the Euromod navies and the submarine
packs, to add one `ReloadableWithoutMagazine=True` line per launcher. So after
every `export-mod-configs.ps1` run, rebuild (`build_all.py --from-scratch`),
commit the output with the export, and redeploy; a stale pack puts last
month's hull above this month's mod. `check_pack_fidelity.py` proves the
rebuilt forks differ from their upstream only by the lines the pack inserts.
`docs/packaging-and-recovery.md` has the details. A game update is the same loop
with the game's own files as the export that moved, and two more gates in front of
the rebuild (`check_vanilla_drift.py`, `check_game_version.py`); *After a Sea Power
update* in the same file is the checklist.
